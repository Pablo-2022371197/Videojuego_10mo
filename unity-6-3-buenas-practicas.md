---
name: unity-6-3-buenas-practicas
description: Guía de estructura, legibilidad y optimización para proyectos Unity 6.3 LTS (6000.3) con URP, pensada para equipos con gráficos integrados. Úsala al escribir o revisar scripts C#, organizar carpetas y assets, configurar URP o diagnosticar bajo rendimiento. Cada concepto se define antes de aplicarse.
---

# Unity 6.3 LTS — Buenas prácticas de estructura, legibilidad y optimización

**Versión objetivo:** Unity 6.3 LTS (6000.3), con soporte LTS hasta diciembre de 2027 [F14].
**Pipeline de render:** URP (Universal Render Pipeline). No se usa HDRP.
**Hardware objetivo:** laptop con gráficos integrados (iGPU), sin GPU dedicada.
**Última verificación de fuentes:** 6 de octubre de 2026. Las referencias `[F#]` apuntan a la sección "Fuentes" al final.

---

## 0. Cómo usar este archivo

### Para quien lo lea (tú)
Las secciones están ordenadas de lo más rentable a lo menos: primero **medir**, luego **estructura**, luego **código**, **memoria**, **física** y **render**. Cada sección empieza con las definiciones que necesita, para que no tengas que adivinar qué significa cada término.

### Para un asistente de IA (Claude, Cursor, etc.)
Si este archivo se usa como regla o skill, el asistente debe seguir estas instrucciones:

1. **Definir antes de aplicar.** Antes de usar un concepto que el usuario no haya mencionado (por ejemplo "SRP Batcher" o "hot path"), explicarlo en una o dos frases.
2. **No optimizar sin medir.** Si el usuario reporta lentitud, pedir primero una captura del Profiler (sección 2) antes de proponer cambios.
3. **Un cambio a la vez.** Proponer una sola optimización, medir, comparar y luego seguir.
4. **Usar APIs de Unity 6.3.** Nunca sugerir las APIs obsoletas de la sección 12.
5. **Respetar la arquitectura existente.** Si el proyecto ya usa ScriptableObjects para configuración y un lector de Input System, extender ese patrón en lugar de reemplazarlo.
6. **Declarar incertidumbre.** Si una recomendación depende del hardware (por ejemplo, si Forward+ conviene en una iGPU), decir que hay que medirla y no afirmarla como regla.

---

## 1. Glosario mínimo (léelo una vez)

| Término | Qué significa | Por qué te importa |
|---|---|---|
| **Frame** | Una "foto" completa del juego: Unity actualiza la lógica, la física y dibuja la imagen. A 60 FPS se producen 60 por segundo. | Todo el rendimiento se mide en tiempo por frame. |
| **Frame time / presupuesto de frame** | Cuántos milisegundos tienes para completar un frame. A 60 FPS son **16,67 ms**; a 30 FPS son **33,33 ms**. | Si lógica + física + render suman más que esto, bajan los FPS. |
| **CPU-bound / GPU-bound** | El frame es lento porque el **procesador** (scripts, física, preparar el dibujado) o la **tarjeta gráfica** (pintar píxeles, sombras, efectos) tarda demasiado. | Optimizar lo equivocado no sirve de nada. Primero se identifica cuál es. |
| **iGPU (gráficos integrados)** | GPU dentro del mismo chip que la CPU, que comparte la memoria RAM con ella. | Tiene menos potencia y menos ancho de banda de memoria que una GPU dedicada, así que los efectos de pantalla completa cuestan más. |
| **GameObject / Component** | Un GameObject es un objeto vacío de la escena; los Components (Transform, Rigidbody, tus scripts) le dan comportamiento. | Es el modelo de composición de Unity. |
| **MonoBehaviour** | Clase base de los scripts que se pueden colgar de un GameObject. Unity llama a sus métodos (`Awake`, `Update`...) en momentos fijos. | Tú no controlas el bucle principal; el motor te llama. |
| **Hot path (ruta caliente)** | Código que se ejecuta muchas veces por segundo: `Update`, `FixedUpdate`, `LateUpdate`, callbacks de colisión. | Aquí cada micro-coste se multiplica por 60 o más. |
| **Draw call** | Una orden de la CPU a la GPU para dibujar algo. Muchas órdenes pequeñas saturan a la CPU. | Reducirlas es una de las optimizaciones de render más comunes. |
| **Batch / batching** | Agrupar varios objetos en una sola orden de dibujado. | Menos draw calls con el mismo resultado visual. |
| **SRP Batcher** | Función de URP que reduce el trabajo entre draw calls y mantiene los datos de los materiales en la memoria de la GPU [F2]. | Funciona con shaders compatibles, incluidos los de Shader Graph. |
| **GPU Instancing** | Dibujar muchas copias de la misma malla con el mismo material en una sola orden. | Ideal para árboles, rocas, props repetidos. |
| **GPU Resident Drawer** | Función de URP que usa la API `BatchRendererGroup` para dibujar GameObjects con instancing en la GPU y liberar tiempo de CPU [F1]. | Gran ayuda con muchos objetos repetidos, pero tiene requisitos (sección 10.3). |
| **Render Graph** | Sistema interno de URP 17+ que organiza los pasos de render. Está activado por defecto en proyectos nuevos [F4]. | El camino sin Render Graph ya no se mejora [F3]. |
| **Forward / Forward+** | Dos "rutas de render" (formas de calcular la iluminación). Forward+ gestiona más luces por objeto de forma distinta. | El GPU Resident Drawer exige Forward+ en 6.3 [F1]. |
| **Allocation (asignación)** | Cuando tu código pide memoria nueva al *managed heap* (por ejemplo `new List<int>()` o concatenar strings). | Acumular basura obliga al recolector a trabajar. |
| **Garbage Collector (GC)** | Mecanismo que libera la memoria que ya nadie usa. Unity usa el recolector Boehm; en modo incremental reparte el trabajo en varios frames para reducir tirones [F5]. | Las asignaciones constantes provocan *hitches* (microtirones). |
| **Object pooling** | Reutilizar objetos (balas, partículas, enemigos) en lugar de crearlos y destruirlos continuamente. | Evita asignaciones y picos de CPU. |
| **Rigidbody / Collider** | El Rigidbody permite que un objeto sea simulado por la física. El Collider define su forma de colisión. | Cada Rigidbody activo cuesta CPU en cada paso de física. |
| **FixedUpdate / timestep fijo** | Método que corre a intervalos de tiempo constantes, sincronizado con la física, independientemente de los FPS. | Las fuerzas físicas se aplican aquí. |
| **ScriptableObject** | Un asset de datos (no vive en la escena) donde guardas configuración o estado compartido. | Separa datos de lógica y permite crear variantes sin tocar código. |
| **Assembly Definition (.asmdef)** | Archivo que agrupa scripts en un ensamblado independiente. | Compila solo lo que cambió, y obliga a declarar dependencias. |
| **Profiler** | Herramienta de Unity que registra cuánto tarda cada parte del frame. Es un perfilador por instrumentación basado en marcadores en el código [F11]. | Es tu fuente de verdad. |
| **Frame Debugger** | Congela un frame y te deja ver cada draw call en orden [F11]. | Sirve para entender por qué hay tantos draw calls. |
| **Lightmap / luz horneada (baked)** | Iluminación calculada de antemano y guardada en texturas. | Casi gratis en tiempo de ejecución, ideal para escenarios estáticos low-poly. |
| **LOD** | Level Of Detail: versiones más simples de un modelo que se usan a distancia. | Reduce triángulos; en escenas low-poly suele ser innecesario. |
| **Occlusion culling** | No dibujar lo que la cámara no puede ver porque otro objeto lo tapa. | Menos trabajo de render. |
| **Shader / Shader Graph** | Un shader es el programa de la GPU que decide cómo se pinta un material. Shader Graph permite crearlos con nodos, sin escribir HLSL. | Efectos vistosos con control del coste. |

---

## 2. Regla 0: medir antes de optimizar

> **Definición.** *Optimizar* es cambiar el código o la configuración para reducir el coste. *Medir* es registrar ese coste con una herramienta antes y después. Sin medición no sabes si mejoraste, empeoraste o cambiaste algo irrelevante.

### Flujo obligatorio

```text
1. Reproducir el problema en una escena controlada (benchmark)
2. Medir con el Profiler
3. Identificar si es CPU o GPU, y qué función o pase es el culpable
4. Cambiar UNA sola cosa
5. Medir de nuevo, en las mismas condiciones
6. Conservar el cambio solo si mejora
```

### Herramientas y qué responde cada una

| Herramienta | Dónde está | Qué responde |
|---|---|---|
| **Profiler (CPU Usage)** | `Window > Analysis > Profiler` | ¿Qué script o sistema consume tiempo de CPU? |
| **Profiler (GPU Usage)** | Módulo opcional, desactivado por defecto | ¿Cuántos ms tarda la GPU y en qué? Solo funciona en Play Mode o en builds, y no es compatible si *Graphics Jobs* está activado [F11b]. |
| **Frame Debugger** | `Window > Analysis > Frame Debugger` | ¿Qué draw calls forman el frame y por qué no se agrupan? |
| **Memory Profiler** | Paquete `com.unity.memoryprofiler` | ¿Qué ocupa memoria y qué se filtra entre escenas? |
| **Project Auditor** | Paquete de análisis de proyecto | Detecta patrones problemáticos comunes en el código [F9]. |
| **Highlights module** | Dentro del Profiler | Indica si el frame está limitado por CPU o por GPU [F11c]. |

### Reglas de medición
- **Mide en un build, no solo en el editor.** El editor añade carga propia y distorsiona los números. En Windows, el Profiler de GPU en el editor solo funciona con Direct3D 11/12 y con menor precisión por esa sobrecarga [F11b].
- **Mide siempre en tu iGPU**, no en otra máquina.
- **Anota los números** (antes / después) en un archivo. Una escena `Benchmarks/` permanente evita regresiones.
- **No compares versiones del editor entre sí sin cuidado.** Hay reportes de la comunidad de cambios de rendimiento entre 6.0 y 6.3 en ciertos proyectos [F15]; si actualizas, vuelve a medir.

---

## 3. Estructura del proyecto

### Carpetas recomendadas

```text
Assets/
├── _Project/                  ← todo lo que TÚ creas (lo de terceros queda fuera)
│   ├── Art/
│   │   ├── Models/
│   │   ├── Materials/
│   │   ├── Textures/
│   │   ├── Shaders/           ← Shader Graphs
│   │   └── VFX/
│   ├── Audio/
│   ├── Config/                ← ScriptableObjects de datos (MovementConfig, etc.)
│   ├── Prefabs/
│   ├── Scenes/
│   │   └── Benchmarks/        ← PhysicsBenchmark, RenderingBenchmark, AIBenchmark
│   ├── Scripts/
│   │   ├── Core/              ← utilidades, eventos, servicios compartidos
│   │   ├── Player/
│   │   ├── Enemies/
│   │   ├── UI/
│   │   └── Tests/
│   └── Settings/              ← URP Asset, Volume Profiles, Input Actions
└── ThirdParty/                ← paquetes y assets externos
```

### Este repo (`proyecto_10mo`)

La carpeta real no usa el prefijo `_Project/` (el código está en `Assets/Scripts/`, los datos en `Assets/Data/`). Cómo partir escenas entre jugador / mapa / jefes: [`docs/guia-colaboracion.md`](docs/guia-colaboracion.md).

### Reglas
- **Una carpeta por responsabilidad**, no por tipo de archivo en todo el proyecto.
- **Nombres en inglés para código y assets** (consistencia con la API de Unity); la documentación y comentarios pueden ir en español.
- **Prefabs en carpeta propia** y escenas ligeras: lo reutilizable vive en prefabs.
- **No guardes assets pesados sin usar.** Todo lo que está en `Assets/` y se referencia puede acabar en el build.

### Assembly Definitions
Crea un `.asmdef` por módulo grande (`Game.Core`, `Game.Player`, `Game.Enemies`).

- **Beneficio:** al editar un script solo se recompila su ensamblado, no todo el proyecto.
- **Beneficio de diseño:** si `Game.Player` no puede ver a `Game.Enemies`, no puedes crear dependencias circulares por accidente.
- **Regla:** las dependencias van en una sola dirección (`Player → Core`, nunca `Core → Player`).

---

## 4. Legibilidad del código C#

### Convenciones

| Elemento | Convención | Ejemplo |
|---|---|---|
| Clases, structs, métodos, propiedades | PascalCase | `PlayerMotor`, `ApplyMovement()` |
| Campos privados | `_camelCase` | `_rigidbody` |
| Parámetros y variables locales | camelCase | `moveInput` |
| Constantes | PascalCase | `MaxProjectiles` |
| Campos serializados privados | `[SerializeField] private` + camelCase | `[SerializeField] private float moveSpeed;` |
| Interfaces | prefijo `I` | `IDamageable` |

### Principios
1. **Una clase, una responsabilidad.** Si describes la clase con "y", probablemente son dos clases.
2. **Campos públicos solo cuando es inevitable.** Usa `[SerializeField] private` para exponer al Inspector sin abrir la API.
3. **Sin números mágicos.** Un valor repetido o con significado va en una constante o en un ScriptableObject de configuración.
4. **Métodos cortos y con nombre de verbo.** `HandleDash()`, no `DoStuff()`.
5. **Comentarios que expliquen el porqué**, no el qué. El qué ya lo dice el código.
6. **Atributos de Inspector** para que el diseñador entienda cada campo: `[Header]`, `[Tooltip]`, `[Min]`, `[Range]`.
7. **`[RequireComponent]`** cuando un script necesita otro componente. Evita errores silenciosos.
8. **Evita singletons por defecto.** Prefiere referencias serializadas o ScriptableObjects. Un singleton solo se justifica para servicios verdaderamente globales (audio, guardado).
9. **Comunica con eventos o ScriptableObjects, no con búsquedas globales.** Un sistema que busca a otro con `Find...` en el arranque se rompe al renombrar o mover cosas.

### Separar datos de lógica con ScriptableObject

> **Definición.** Un *ScriptableObject* es un asset que guarda datos y vive en el proyecto, no en la escena. Varios objetos pueden apuntar al mismo asset.

```csharp
using UnityEngine;

/// <summary>
/// Parámetros de movimiento. Se crean varios assets (jugador, jefe, aliado)
/// con valores distintos sin duplicar código.
/// </summary>
[CreateAssetMenu(fileName = "MovementConfig", menuName = "Config/Movement")]
public sealed class MovementConfig : ScriptableObject
{
    [field: SerializeField, Min(0f)] public float MoveSpeed { get; private set; } = 6f;
    [field: SerializeField, Min(0f)] public float DashSpeed { get; private set; } = 18f;
    [field: SerializeField, Min(0f)] public float DashDuration { get; private set; } = 0.2f;
}
```

> **Regla:** un ScriptableObject de configuración se trata como **solo lectura** en runtime. Si necesitas estado mutable por instancia, guárdalo en el MonoBehaviour. Si no, un cambio en el asset afecta a todos los que lo usan.

### Plantilla de MonoBehaviour bien ordenado

```csharp
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class PlayerMotor : MonoBehaviour
{
    // 1) Campos serializados (lo que ve el Inspector)
    [Header("Configuración")]
    [SerializeField] private MovementConfig config;

    // 2) Estado privado
    private Rigidbody _rigidbody;
    private Vector2 _moveInput;

    // 3) Ciclo de vida de Unity, en el orden en que se ejecuta
    private void Awake() => _rigidbody = GetComponent<Rigidbody>();
    private void OnEnable()  { /* suscribir eventos */ }
    private void OnDisable() { /* desuscribir eventos */ }
    private void FixedUpdate() => ApplyMovement();

    // 4) API pública mínima
    public void SetMoveInput(Vector2 input) => _moveInput = input;

    // 5) Métodos privados
    private void ApplyMovement()
    {
        Vector3 velocity = _rigidbody.linearVelocity;
        velocity.x = _moveInput.x * config.MoveSpeed;
        velocity.z = _moveInput.y * config.MoveSpeed;
        _rigidbody.linearVelocity = velocity;
    }
}
```

---

## 5. Ciclo de vida de MonoBehaviour: qué hacer en cada método

> **Definición.** Unity llama a ciertos métodos de tu script en un orden fijo. Poner cada cosa en el método correcto evita errores y trabajo repetido.

| Método | Cuándo lo llama Unity | Úsalo para |
|---|---|---|
| `Awake` | Al crear el objeto, aunque el script esté desactivado | Cachear referencias a componentes propios (`GetComponent`) |
| `OnEnable` | Cada vez que el script se activa | Suscribirse a eventos, activar Input Actions |
| `Start` | Antes del primer `Update`, una sola vez | Inicializar lo que depende de **otros** objetos ya creados |
| `Update` | Una vez por frame | Leer input, UI, lógica que depende del frame |
| `FixedUpdate` | A intervalos fijos, sincronizado con la física | Aplicar fuerzas y velocidades a Rigidbody |
| `LateUpdate` | Después de todos los `Update` | Cámaras y ajustes finales |
| `OnDisable` | Al desactivarse | Desuscribir eventos, desactivar Input Actions |
| `OnDestroy` | Al destruirse | Liberar recursos no gestionados |

### Reglas de oro del bucle
1. **Si no necesitas `Update`, no lo escribas.** Un `Update` vacío igualmente es invocado por el motor [F9-comunidad].
2. **Mueve fuera de `Update` lo que no necesita ejecutarse cada frame.** Si debe correr periódicamente, hazlo cada *n* frames o con un temporizador [F10].
3. **Cachea referencias en `Awake` o `Start`.** Llamar `GetComponent` repetidamente desde `Update` es un coste evitable; Unity lo recomienda explícitamente [F9].
4. **Evita `Debug.Log` en rutas calientes.** Los logs dentro de `Update`, `LateUpdate` y `FixedUpdate` castigan el rendimiento, también en builds [F10]. Envuélvelos con `[Conditional("UNITY_EDITOR")]` o `#if UNITY_EDITOR` si son solo de depuración.
5. **No dupliques cálculos** entre `Update` y `FixedUpdate`.
6. **Usa `CompareTag("Enemy")` en lugar de `obj.tag == "Enemy"`.** La segunda forma crea una copia del string en el heap y es más lenta [F10b-comunidad].

### Qué ya NO es un problema
`Camera.main`, `GameObject.Find` y `GetComponent` eran muy costosos en versiones anteriores a Unity 2020.2; esto dejó de ser así [F10]. Aun así, **cachear sigue siendo la práctica recomendada** en `Update` porque elimina trabajo innecesario.

### Distribuir consultas costosas entre frames (escalonar)

```csharp
using UnityEngine;

public sealed class EnemySensor : MonoBehaviour
{
    private const int ScanEveryNFrames = 6;   // ~10 consultas por segundo a 60 FPS
    private static int s_nextSlot;

    private int _slot;

    private void Awake() => _slot = s_nextSlot++ % ScanEveryNFrames;

    private void Update()
    {
        // Cada enemigo escanea en un frame distinto del ciclo,
        // así no se acumulan todas las consultas en el mismo frame.
        if ((Time.frameCount + _slot) % ScanEveryNFrames != 0) return;
        Scan();
    }

    private void Scan() { /* Raycast / OverlapSphere acotado */ }
}
```

---

## 6. Memoria y Garbage Collector

> **Definición.** C# libera la memoria automáticamente con el *Garbage Collector*. Eso es cómodo, pero cada objeto temporal que creas deja "basura" que el recolector debe limpiar más tarde. Si generas basura en cada frame, el recolector se activa con frecuencia y causa tirones.

### Qué hace Unity por defecto
Unity usa el recolector **Boehm** en Mono e IL2CPP, y el modo **incremental** viene activado de forma predeterminada. Este modo reparte la recolección en varios frames para reducir tirones. Unity recomienda mantenerlo [F5].

Importante: según un análisis de la comunidad, el modo incremental puede **aumentar** la frecuencia de recolecciones mientras reduce los picos; la solución real sigue siendo **eliminar las asignaciones innecesarias** [F15b].

### Asignaciones típicas que debes evitar en rutas calientes

| Patrón problemático | Alternativa |
|---|---|
| `new List<T>()`, `new T[]` dentro de `Update` | Crear una vez y reutilizar con `Clear()` |
| Concatenar strings (`"HP: " + hp`) cada frame | Actualizar el texto solo cuando cambia el valor; usar `StringBuilder` si es necesario |
| LINQ (`.Where`, `.Select`, `.ToList`) en `Update` | Bucles `for` y buffers reutilizables |
| `GetComponents<T>()` que devuelve arrays nuevos | Versión con lista reutilizable: `GetComponents(list)` |
| Lambdas y *closures* creados en cada frame | Métodos con nombre o delegados cacheados |
| `new WaitForSeconds(x)` dentro de una corrutina | Guardarlo en un campo `static readonly` |
| `Physics.RaycastAll` / `OverlapSphere` que devuelven arrays | Versiones `NonAlloc` con un buffer reutilizable |
| `renderer.material` en `Update` | Crea una **copia** del material en cada acceso; usa `sharedMaterial` o un `MaterialPropertyBlock` si es realmente necesario |

Unity recomienda usar versiones sin asignación de los métodos y cachear las referencias costosas [F9].

### Ejemplo: consulta de física sin basura

```csharp
using UnityEngine;

public sealed class AreaScanner : MonoBehaviour
{
    [SerializeField] private LayerMask targetMask;
    [SerializeField, Min(0.1f)] private float radius = 8f;

    // Buffer creado una sola vez. Su tamaño es el máximo de objetivos que nos importan.
    private static readonly Collider[] HitBuffer = new Collider[16];

    public int ScanTargets()
    {
        int count = Physics.OverlapSphereNonAlloc(
            transform.position, radius, HitBuffer, targetMask);

        for (int i = 0; i < count; i++)
        {
            // procesar HitBuffer[i] ...
        }
        return count;
    }
}
```

### Object pooling con la API oficial

Unity incluye `UnityEngine.Pool` con `ObjectPool<T>`, que cubre el patrón de reutilización. Se obtiene un objeto con `Get` y se devuelve con `Release`. Es una API no segura entre hilos: úsala solo desde el hilo principal [F6].

```csharp
using UnityEngine;
using UnityEngine.Pool;

[RequireComponent(typeof(Rigidbody))]
public sealed class Projectile : MonoBehaviour
{
    private IObjectPool<Projectile> _pool;
    private Rigidbody _rigidbody;

    private void Awake() => _rigidbody = GetComponent<Rigidbody>();

    public void Init(IObjectPool<Projectile> pool) => _pool = pool;

    public void ReturnToPool()
    {
        // Resetear el estado físico antes de reutilizar.
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _pool.Release(this);
    }
}

public sealed class ProjectileSpawner : MonoBehaviour
{
    [SerializeField] private Projectile prefab;
    [SerializeField, Min(1)] private int defaultCapacity = 20;
    [SerializeField, Min(1)] private int maxSize = 100;   // límite duro de proyectiles

    private ObjectPool<Projectile> _pool;

    private void Awake()
    {
        _pool = new ObjectPool<Projectile>(
            createFunc: CreateProjectile,
            actionOnGet: p => p.gameObject.SetActive(true),
            actionOnRelease: p => p.gameObject.SetActive(false),
            actionOnDestroy: p => Destroy(p.gameObject),
            collectionCheck: true,            // detecta liberar dos veces el mismo objeto
            defaultCapacity: defaultCapacity,
            maxSize: maxSize);
    }

    public void Fire(Vector3 position, Quaternion rotation)
    {
        Projectile p = _pool.Get();
        p.transform.SetPositionAndRotation(position, rotation);
    }

    private Projectile CreateProjectile()
    {
        Projectile p = Instantiate(prefab);
        p.Init(_pool);
        return p;
    }
}
```

> **Nota de diseño:** `maxSize` te da un límite de proyectiles activos reutilizables, alineado con la regla de "establecer límites" de tu plan de físicas. Cuando el pool supera ese tamaño, los objetos devueltos se destruyen en lugar de almacenarse.

### Cuándo NO desactivar el GC
Unity permite desactivar el recolector en runtime (`GarbageCollector.GCMode`), pero solo se recomienda para asignaciones de larga duración, cuando ya reservaste toda la memoria necesaria antes de desactivarlo [F5b]. Para un proyecto en aprendizaje: **no lo toques**; elimina las asignaciones primero.

---

## 7. Corrutinas y código asíncrono (Awaitable)

> **Definición.** Una *corrutina* es un método que puede pausarse (`yield return`) y continuar en un frame posterior, sin bloquear el juego. No es un hilo: corre en el hilo principal [F8]. `Awaitable` es la clase de Unity que permite usar `async/await` con esperas propias del motor (siguiente frame, segundos, `FixedUpdate`...) y usa pooling interno para reducir asignaciones [F9].

### Comparación rápida

| Aspecto | Corrutina | `async Awaitable` |
|---|---|---|
| Devuelve un valor | No | Sí (`Awaitable<T>`) |
| Cancelación | Manual (guardar referencia y `StopCoroutine`) | Con `CancellationToken` |
| Manejo de errores | No se puede capturar desde quien la inicia | `try/catch` normal |
| Se detiene al destruir el objeto | **Sí** | **No** automáticamente |
| Se detiene al desactivar el script | **No** | No |

Fuentes: [F8] y análisis de la comunidad [F16].

### Regla clave de seguridad
Una corrutina se detiene sola cuando el MonoBehaviour se destruye; un método `async` **no**. Si no cancelas, el código puede seguir ejecutándose sobre un objeto ya destruido. Cada MonoBehaviour tiene `destroyCancellationToken`, que se cancela al destruirse [F16].

```csharp
using System;
using UnityEngine;

public sealed class DelayedExplosion : MonoBehaviour
{
    [SerializeField, Min(0f)] private float delaySeconds = 2f;

    private async Awaitable Start()
    {
        try
        {
            await Awaitable.WaitForSecondsAsync(delaySeconds, destroyCancellationToken);
            Explode();
        }
        catch (OperationCanceledException)
        {
            // El objeto fue destruido antes de terminar la espera: no hacer nada.
        }
    }

    private void Explode() { /* ... */ }
}
```

### Reglas para corrutinas
- Prefiere **una corrutina larga con bucle** que arrancar muchas cortas; Unity advierte de asignaciones ocultas y picos de GC con corrutinas mal usadas [F8].
- **Cachea** el objeto de espera:

```csharp
private static readonly WaitForSeconds ScanInterval = new(0.2f);

private IEnumerator ScanLoop()
{
    while (true)
    {
        Scan();
        yield return ScanInterval;
    }
}
```

- Las corrutinas retienen referencias a su dueño y a las variables capturadas. Detenlas cuando ya no hagan falta [F8].
- Evita `async void` salvo en callbacks de evento. Prefiere `async Awaitable` para poder esperar y propagar errores.

---

## 8. Input System

> **Definición.** El *Input System* es el paquete moderno de Unity para leer teclado, mouse y gamepad. En lugar de preguntar "¿se pulsó la tecla W?", defines **acciones** ("Mover", "Saltar") en un asset `.inputactions` y asignas qué teclas o botones las activan. El mismo código funciona con teclado o con mando.

### Reglas
1. **Define las acciones en un asset `.inputactions`.** No escribas teclas fijas en el código.
2. **Activa y desactiva las acciones tú mismo** cuando las usas desde un MonoBehaviour: `Enable()` en `OnEnable` y `Disable()` en `OnDisable`. Unity indica que las acciones embebidas en MonoBehaviour deben habilitarse y deshabilitarse manualmente [F13].
3. **Lee el input en `Update`, guarda la intención y aplícala en `FixedUpdate`** (patrón: "leer ≠ aplicar").
4. **Aísla la lectura de input** en una clase (por ejemplo un `InputReader`) para que el resto del juego no dependa de teclas concretas.
5. El componente **`PlayerInput`** gestiona por ti la activación y los callbacks; es útil para prototipos o multijugador local [F13b].

```csharp
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public sealed class SimpleMover : MonoBehaviour
{
    [SerializeField] private InputActionReference moveAction;
    [SerializeField, Min(0f)] private float moveSpeed = 5f;

    private Rigidbody _rigidbody;
    private Vector2 _moveInput;

    private void Awake() => _rigidbody = GetComponent<Rigidbody>();

    private void OnEnable()  => moveAction.action.Enable();
    private void OnDisable() => moveAction.action.Disable();

    // Leer input: una vez por frame
    private void Update() => _moveInput = moveAction.action.ReadValue<Vector2>();

    // Aplicar física: en el paso fijo
    private void FixedUpdate()
    {
        Vector3 v = _rigidbody.linearVelocity;
        v.x = _moveInput.x * moveSpeed;
        v.z = _moveInput.y * moveSpeed;
        _rigidbody.linearVelocity = v;
    }
}
```

---

## 9. Física: reglas de código y configuración

> Este apartado resume y actualiza a Unity 6.3 lo que ya tienes en `plan_optimizacion_fisicas_unity.md`. Para el detalle completo (presupuestos, benchmarks, límites), ese documento sigue siendo la referencia.

### Definiciones
- **Rigidbody dinámico:** el motor de física controla su movimiento (gravedad, fuerzas, choques).
- **Rigidbody cinemático (`isKinematic`):** tú lo mueves por código; la física solo lo usa para empujar a otros.
- **Collider estático:** collider sin Rigidbody que nunca se mueve (suelo, paredes).
- **Layer Collision Matrix:** tabla en `Project Settings > Physics` que dice qué capas pueden colisionar con cuáles.
- **Transform sync:** momento en que la física se entera de que cambiaste la posición de un objeto.

### Reglas
1. **Rigidbody solo donde haga falta.** Suelo, paredes y decoración no lo necesitan.
2. **Colliders primitivos primero** (Box, Sphere, Capsule). `MeshCollider` solo si es imprescindible.
3. **Nunca muevas con `transform.position` un Rigidbody dinámico.** Usa fuerzas, `linearVelocity` o `MovePosition`; asignar la posición lo teletransporta y rompe la resolución de colisiones.
4. **Aplica fuerzas en `FixedUpdate`, lee input en `Update`.**
5. **Configura la Layer Collision Matrix** desde el inicio.
6. **No muevas colliders estáticos en runtime.** Si algo se mueve, necesita Rigidbody (cinemático al menos).
7. **Mantén `Auto Sync Transforms` desactivado.** Unity lo recomienda; está desactivado por defecto. Si activas esta opción añades puntos de sincronización implícitos antes de cada consulta física, y puede perjudicar el rendimiento. Si modificas un `Transform` y necesitas una consulta física en el mismo frame, llama a `Physics.SyncTransforms()` justo antes [F7].
8. **Consultas físicas con moderación:** escalona los `Raycast`, usa `NonAlloc` y acota el radio (sección 5 y 6).
9. **Donde baste matemática, no uses física.** Un rango de detección puede ser `Vector3.SqrMagnitude`; una trayectoria con efecto Magnus puede ser una fórmula de aceleración lateral, sin Rigidbody.

### Renombres de la API de Rigidbody en Unity 6

| Antes | Ahora (Unity 6.x) |
|---|---|
| `rb.velocity` | `rb.linearVelocity` |
| `rb.drag` | `rb.linearDamping` |
| `rb.angularDrag` | `rb.angularDamping` |

Los ejemplos oficiales de Unity ya usan `linearVelocity` [F6]; la guía de migración de la comunidad lista los tres cambios [F12b].

---

## 10. Render con URP para gráficos integrados

> **Idea central.** En una iGPU la GPU compite con la CPU por la misma memoria. Lo que más cuesta no son los triángulos (en low-poly hay pocos), sino: **sombras en tiempo real, efectos de pantalla completa, resolución alta y demasiadas luces**. La estrategia es: luz horneada + materiales simples + sombras acotadas + post-procesado mínimo.

### 10.1 Render Graph y modo de compatibilidad

- Render Graph está activado por defecto en proyectos nuevos de URP [F4]. Déjalo así.
- Existe un *Compatibility Mode (Render Graph Disabled)* en `Project Settings > Graphics`, pero Unity ya no desarrolla ni mejora ese camino [F3].
- Si escribes un **Renderer Feature** o `ScriptableRenderPass` propio, hazlo con la API de Render Graph.
- Si abres un proyecto antiguo en Unity 6, el modo de compatibilidad puede activarse automáticamente [F4]. Revísalo.

### 10.2 Ajustes de URP que reducen coste de GPU

Esta lista sale de la guía oficial de rendimiento de URP [F2]. Cuando la documentación dice "plataformas móviles de gama baja", esa lógica (poco ancho de banda, poca potencia) se parece a una iGPU, pero **debes medir en tu hardware**.

| Ajuste | Dónde | Efecto |
|---|---|---|
| **SRP Batcher activado** | URP Asset | Menos trabajo de CPU/GPU entre draw calls |
| **Shadows > Max Distance bajo** | URP Asset | Se procesan menos objetos en el pase de sombras |
| **Shadows > Cascade Count bajo** | URP Asset | Menos pases de render de sombras |
| **Additional Lights > Cast Shadows desactivado** | URP Asset | Menos GPU y menos memoria |
| **Intermediate Texture: Auto** | Universal Renderer | Solo usa texturas intermedias cuando es necesario; reduce ancho de banda |
| **Minimizar el número de cámaras** | Escena | Cada cámara requiere culling y render propios |
| **Minimizar el Decal Renderer Feature** | Universal Renderer | URP crea pases extra para los decals |
| **Shaders *Baked Lit* en objetos estáticos y *Simple Lit* en dinámicos** | Materiales | Shaders más baratos que *Lit* |

Reglas propias de este proyecto (no son una lista oficial; confírmalas con el Profiler):
- **MSAA:** empieza en Disabled o 2x. Subirlo cuesta GPU y memoria.
- **Render Scale:** valores como 0,8–0,9 en el perfil de calidad bajo son una palanca simple si el cuello de botella son los píxeles.
- **Perfiles de calidad:** crea al menos uno "Low" (el de tu iGPU) y otro "Medium".
- **Post-procesado:** solo Bloom suave y Color Grading. Evita SSAO, motion blur y reflexiones en espacio de pantalla.
- **Iluminación:** una luz direccional principal + luz horneada para el resto. Las luces en tiempo real adicionales cuestan.

### 10.3 Reducir draw calls

Hay tres mecanismos; se aplican en este orden de simplicidad:

1. **SRP Batcher** (ya viene en URP): requiere shaders compatibles. Los de Shader Graph lo son.
2. **GPU Instancing / combinar mallas estáticas:** para muchos objetos repetidos.
3. **GPU Resident Drawer:** el más potente, pero con requisitos.

#### GPU Resident Drawer en Unity 6.3: requisitos

Según la documentación de 6.3 [F1]:
- **Funciona solo con la ruta de render Forward+**; en otro caso Unity dibuja sin instancing.
- Debes poner `Project Settings > Graphics > Shader Stripping > BatchRendererGroup Variants` en **Keep All**.
- Debes poner **GPU Resident Drawer** en **Instanced Drawing** en el URP Asset.
- **Los tiempos de build aumentan**, porque Unity compila todas las variantes de shader de BatchRendererGroup.
- Sus ventajas dependen de la escena; es más efectivo con muchos objetos repetidos.
- Usa su propio sistema de *GPU occlusion culling*.

> **Decisión para iGPU: mide.** El Resident Drawer ahorra CPU, pero exige Forward+ y no está verificado cómo se comporta Forward+ en tu iGPU concreta. Prueba tu escena con y sin él en el benchmark de render y quédate con la opción que baje el frame time total, no solo los draw calls.

Un artículo de la comunidad advierte que los shaders HLSL escritos a mano necesitan bloques de instancing declarados y que el material debe tener *GPU Instancing* activado, o el objeto vuelve silenciosamente a la ruta lenta [F15c]. Si usas solo Shader Graph, esto lo gestiona la herramienta.

### 10.4 Texturas, mallas y materiales
- **Atlas de texturas:** varias texturas pequeñas en una sola, para compartir material y agrupar draw calls.
- **Tamaño máximo razonable:** no importes texturas de 4K para props pequeños. En low-poly, 256–1024 px suele bastar.
- **Compresión activada** en todas las texturas de juego.
- **Malla:** pocos triángulos, sin vértices ocultos, escala correcta (1 unidad = 1 metro) y pivote correcto al exportar.
- **Marca los objetos inmóviles como `Static`** para permitir baking de luz, batching y culling.
- **Menos materiales distintos = menos coste.** Reutiliza materiales entre objetos.
- **LOD:** en objetos low-poly suele no compensar; úsalo solo si el Profiler lo justifica.

### 10.5 Shader Graph con coste controlado
- Prefiere **toon / cel shading** con pocos nodos: se ve bien con low-poly y es barato.
- **Fresnel** para contornos o brillos baratos.
- Evita muestrear la misma textura muchas veces en un shader.
- Evita bucles, ruido procedural pesado y *pases de pantalla completa* personalizados salvo que midas el coste.
- **Reutiliza el mismo material** en todos los objetos que compartan estilo.

---

## 11. Presupuesto de frame y planificación

Tu límite a 60 FPS son 16,67 ms por frame, repartidos entre scripts, física, render, animación, audio y GC. No existe un reparto universal correcto: define uno como **hipótesis inicial** para tu juego, mídelo y ajústalo. Esta tabla te dice dónde mirar cuando un sistema se pasa de su parte.

| Sistema | Pregunta de diagnóstico | Herramienta |
|---|---|---|
| Scripts de gameplay | ¿Algún `Update` destaca? | Profiler → CPU Usage |
| Física | ¿Cuánto tarda el paso de física? ¿Cuántos Rigidbody activos? | Profiler → Physics |
| Render CPU | ¿Cuántos draw calls y batches? | Profiler → Rendering / Frame Debugger |
| Render GPU | ¿Qué pases tardan más (sombras, post-procesado)? | Profiler → GPU Usage (en build) |
| Memoria / GC | ¿Hay picos de `GC.Alloc` por frame? | Profiler → Memory / CPU Usage |

### Orden de diagnóstico ante un frame lento
1. ¿Es **CPU** o **GPU**? (módulo Highlights o comparar tiempos de CPU y GPU)
2. Si es CPU: ¿scripts, física, preparación de render o GC?
3. Si es GPU: ¿sombras, post-procesado, resolución o materiales?
4. Cambia una cosa. Mide. Compara.

---

## 12. APIs obsoletas y equivalentes en Unity 6.3

| No uses | Usa | Notas |
|---|---|---|
| `rb.velocity` | `rb.linearVelocity` | Renombrado en Unity 6 [F6][F12b] |
| `rb.drag` | `rb.linearDamping` | Idem |
| `rb.angularDrag` | `rb.angularDamping` | Idem |
| `FindObjectOfType<T>()` | `FindAnyObjectByType<T>()` (más rápido si te vale cualquier instancia) o `FindFirstObjectByType<T>()` (reemplazo directo) | Unity marca `FindObjectOfType` como obsoleto [F12]. |
| `FindFirstObjectByType` en versiones posteriores | `FindAnyObjectByType` | En builds 6000.4+ un reporte oficial indica que `FindFirstObjectByType` queda marcado como obsoleto porque depende del orden de instance ID [F12c]. En 6.3 funciona; para código a prueba de futuro, prefiere `FindAnyObjectByType`. |
| `Input.GetKey(...)` / `Input.GetAxis(...)` (Input Manager clásico) | Input System con acciones | Estándar de este proyecto |
| Modo de compatibilidad de URP | Render Graph | Unity ya no mejora el otro camino [F3] |
| `obj.tag == "X"` | `obj.CompareTag("X")` | Evita asignación de string |

> **Regla práctica:** si el Console muestra un warning de tipo "obsolete", el propio mensaje casi siempre nombra el reemplazo. Léelo antes de buscar en foros: muchos tutoriales antiguos (y respuestas de IA) usan APIs ya obsoletas [F12b].

---

## 13. Checklists

### Antes de hacer commit de un script
- [ ] ¿Tiene una sola responsabilidad?
- [ ] ¿Los campos del Inspector son `[SerializeField] private`?
- [ ] ¿Cacheé los `GetComponent` en `Awake`?
- [ ] ¿Hay algún `new`, LINQ, concatenación de strings o lambda dentro de `Update`/`FixedUpdate`?
- [ ] ¿Suscribí eventos en `OnEnable` y los desuscribí en `OnDisable`?
- [ ] ¿Las operaciones `async` usan `destroyCancellationToken`?
- [ ] ¿Quité los `Debug.Log` de rutas calientes?
- [ ] ¿Usé APIs actuales (sección 12)?
- [ ] ¿Los números mágicos viven en constantes o en un ScriptableObject?

### Antes de añadir una mecánica con física
- [ ] ¿Realmente necesita Rigidbody o basta una fórmula?
- [ ] ¿Collider primitivo en lugar de `MeshCollider`?
- [ ] ¿Layer Collision Matrix actualizada?
- [ ] ¿Límite máximo de objetos activos definido?
- [ ] ¿Pooling para objetos que se crean y destruyen a menudo?
- [ ] ¿Probé 5 veces la cantidad normal en el benchmark?

### Antes de cada build de prueba
- [ ] ¿Medí en **build**, no solo en el editor?
- [ ] ¿Perfilé en la iGPU objetivo?
- [ ] ¿Comparé con la medición anterior (baseline)?
- [ ] ¿Revisé GC Alloc por frame, draw calls y tiempo de sombras?
- [ ] ¿El perfil de calidad "Low" está configurado y probado?

---

## 14. Límites de este documento

- Los valores numéricos de ejemplo (0,8–0,9 de Render Scale, 2x de MSAA, 256–1024 px de textura, 10 consultas por segundo) son **puntos de partida**, no resultados verificados en tu hardware.
- La documentación oficial de URP orientada a bajo rendimiento habla de **plataformas móviles de gama baja**; se usa aquí por analogía con una iGPU.
- No se verificó cómo rinde Forward+ en gráficos integrados concretos. Por eso el Resident Drawer se presenta como "mide y decide".
- Algunas fuentes son **de la comunidad** (marcadas) y no de Unity. Ante duda, prevalece la documentación oficial de Unity 6.3 (`docs.unity3d.com/6000.3`).
- Las versiones 6.4 y posteriores existen en la documentación; este archivo **solo garantiza** lo que aplica a 6.3 LTS.

---

## Fuentes

Documentación oficial de Unity:
- [F1] GPU Resident Drawer (6.3 LTS): https://docs.unity3d.com/6000.3/Documentation/Manual/urp/gpu-resident-drawer.html
- [F2] Ajustes de URP para mejor rendimiento: https://docs.unity3d.com/Manual/urp/configure-for-better-performance.html
- [F3] Compatibility Mode en URP (6.3): https://docs.unity3d.com/6000.3/Documentation/Manual/urp/compatibility-mode.html
- [F4] Actualizar a URP 17 / Render Graph (6.3): https://docs.unity.cn/6000.3/Documentation/Manual/urp/upgrade-guide-unity-6.html
- [F5] Garbage collection en Unity (modo incremental): https://docs.unity.cn/Manual/dotnetGarbageCollection.html
- [F5b] Desactivar el GC: https://docs.unity.cn/Manual/performance-disabling-garbage-collection.html
- [F6] Pooling y reutilización de objetos: https://docs.unity3d.com/Manual/performance-reusable-code.html
- [F7] Sincronización de Transform con la física: https://docs.unity3d.com/Manual/physics-optimization-cpu-transform-sync.html
- [F8] Corrutinas: https://docs.unity.com/en-us/engine/6000.6/manual/scripting/coroutines-section/coroutines
- [F9] Buenas prácticas de programación (6.3 LTS): https://docs.unity.cn/Manual/programming-best-practices.html
- [F10] Guía de optimización de rendimiento: https://unity.com/how-to/best-practices-performance-optimization-unity
- [F11] Introducción al Profiler: https://docs.unity3d.com/Manual/profiler-introduction.html
- [F11b] Módulo GPU Usage: https://docs.unity3d.com/Manual/ProfilerGPU.html
- [F11c] Frame Timing Manager: https://docs.unity3d.com/Manual/frame-timing-manager-get-timing-data.html
- [F12] `FindObjectOfType` obsoleto: https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/object/findobjectoftype
- [F12c] Reporte de la issue tracker sobre `FindFirstObjectByType`: https://issuetracker.unity3d.com/issues/object-dot-findobjectoftype-is-obsolete-object-dot-findobjectoftype-has-been-deprecated-warning-displays-incorrect-deprecated-method-replacement
- [F13] Input System, Actions: https://docs.unity3d.com/Packages/com.unity.inputsystem@1.4/manual/Actions.html
- [F13b] Input System, PlayerInput: https://docs.unity3d.com/Packages/com.unity.inputsystem@1.7/manual/PlayerInput.html
- [F14] Versiones y soporte de Unity 6: https://unity.com/unity-6-release

Fuentes de la comunidad (útiles, pero no oficiales):
- [F9-comunidad] Optimización de `Update` y cacheo: https://smithery.ai/skills/neversight/unity-performance
- [F10b-comunidad] `CompareTag` vs `tag`: https://discussions.unity.com/t/is-comparetag-better-than-gameobject-tag-performance-wise/33954
- [F12b] Guía de migración de APIs de Unity 6: https://uhiyama-lab.com/en/notes/unity/unity6-api-migration-guide/
- [F15] Reportes de regresión de rendimiento 6.2 → 6.3: https://discussions.unity.com/t/hdrp-performance-regression-after-upgrading-from-unity-6-2-to-6-3/1691742
- [F15b] GC frecuente y GC incremental: https://dev.to/gameoptim/why-does-unity-gc-run-frequently-even-without-calling-gccollect-a-practical-debugging-guide-j56
- [F15c] Consejos de rendimiento de Unity 6 con URP: https://gtstu.com/?p=4748
- [F16] Corrutinas vs async/await y `destroyCancellationToken`: https://uhiyama-lab.com/en/notes/unity/unity-coroutine-vs-async-await/
