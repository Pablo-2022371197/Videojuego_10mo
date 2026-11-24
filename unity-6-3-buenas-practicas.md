---
name: unity-6-3-buenas-practicas
description: Guía de estructura, legibilidad y optimización para proyectos Unity 6.3 LTS (6000.3) con URP, pensada para equipos con gráficos integrados. Incluye iluminación horneada, Volumes, occlusion/portales, build/carga, animación y audio. No cambiar shaders ni paleta sin que el usuario lo pida. Cada concepto se define antes de aplicarse.
---

# Unity 6.3 LTS — Buenas prácticas de estructura, legibilidad y optimización

**Versión objetivo:** Unity 6.3 LTS (6000.3), con soporte LTS hasta diciembre de 2027 [F14].
**Pipeline de render:** URP (Universal Render Pipeline). No se usa HDRP.
**Hardware objetivo:** laptop con gráficos integrados (iGPU), sin GPU dedicada.
**Última verificación de fuentes:** 24 de noviembre de 2026. Las referencias `[F#]` apuntan a la sección "Fuentes" al final.

---

## 0. Cómo usar este archivo

### Para quien lo lea (tú)
Las secciones están ordenadas de lo más rentable a lo menos: primero **medir**, luego **estructura**, luego **código**, **memoria**, **física** y **render**. El look del escenario low-poly depende sobre todo de la **iluminación horneada**, los **Volumes** y una **dirección de arte coherente** (secciones 10.6–10.9), no de más triángulos. Cada sección empieza con las definiciones que necesita, para que no tengas que adivinar qué significa cada término.

### Para un asistente de IA (Claude, Cursor, etc.)
Si este archivo se usa como regla o skill, el asistente debe seguir estas instrucciones:

1. **Definir antes de aplicar.** Antes de usar un concepto que el usuario no haya mencionado (por ejemplo "SRP Batcher" o "hot path"), explicarlo en una o dos frases.
2. **No optimizar sin medir.** Si el usuario reporta lentitud, pedir primero una captura del Profiler (sección 2) antes de proponer cambios.
3. **Un cambio a la vez.** Proponer una sola optimización, medir, comparar y luego seguir.
4. **Usar APIs de Unity 6.3.** Nunca sugerir las APIs obsoletas de la sección 15.
5. **Respetar la arquitectura existente.** Si el proyecto ya usa ScriptableObjects para configuración y un lector de Input System, extender ese patrón en lugar de reemplazarlo.
6. **Declarar incertidumbre.** Si una recomendación depende del hardware (por ejemplo, si Forward+ conviene en una iGPU), decir que hay que medirla y no afirmarla como regla.
7. **No cambiar shaders, paleta, colores ni materiales del juego** salvo que el usuario lo pida de forma explícita. La sección 10.9 es un checklist de criterios; no es una licencia para retocar el look.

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
| **Lightmap / luz horneada (baked)** | Iluminación calculada de antemano y guardada en texturas. | Casi gratis en tiempo de ejecución, ideal para escenarios estáticos low-poly. Cómo hornearla: sección 10.6. |
| **Luz Mixed** | La luz calcula sombras/directo en tiempo real sobre dinámicos e indirecto horneado en estáticos. | El sol del escenario: se ve bien y no enciende diez point lights realtime. |
| **Light Probe Group** | Esferas que muestrean la luz horneada para que **objetos dinámicos** (jugador, enemigos) no queden planos. | Sin probes, el Arcángel no recibe el GI del escenario. |
| **Adaptive Probe Volumes (APV)** | Sustituto moderno de los Light Probe Group: un volumen que coloca probes solo. En URP 17 / Unity 6. | Mejor cuando hay muchas salas; en una arena pequeña un Light Probe Group basta. |
| **Reflection Probe** | Captura el entorno en un cubemap para reflejos (suelo pulido, metal, ojos). | Una por sala, **Baked**, con *Box Projection* en interiores. |
| **Volume (URP)** | Caja o volumen global que aplica post-procesado (Bloom, Color Grading, Vignette). | No hace nada si la cámara no tiene *Post Processing* activado. Cómo montarlo: sección 10.7. |
| **LOD** | Level Of Detail: versiones más simples de un modelo que se usan a distancia. | Reduce triángulos; en escenas low-poly suele ser innecesario. |
| **Occlusion culling** | No dibujar lo que la cámara no puede ver porque otro objeto lo tapa. | Menos trabajo de render. Cómo hornearlo y usarlo con pasillos: sección 10.10. |
| **Occlusion Portal** | Hueco (puerta) que el occlusion culling trata como abierto o cerrado. | Cierra el portal y Unity deja de dibujar la sala de detrás. |
| **Shader / Shader Graph** | Un shader es el programa de la GPU que decide cómo se pinta un material. Shader Graph permite crearlos con nodos, sin escribir HLSL. | Efectos vistosos con control del coste. No introducir shaders nuevos sin preguntar (10.9). |
| **IL2CPP** | Backend de scripting que convierte C# a C++ al hacer el build. | Más lento de compilar, suele ir mejor en runtime que Mono. |
| **Burst / Jobs** | Burst compila un subconjunto de C# a código SIMD. Jobs reparte trabajo en hilos. | Solo para bucles masivos medidos (muchas entidades iguales), no para un souls-like de pocos actores. |
| **Addressables** | Sistema de carga asíncrona de assets por dirección, con grupos y empaquetado. | Útil cuando el juego ya no cabe en memoria de golpe; este prototipo carga escenas aditivas. |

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
- **Post-procesado:** solo Bloom suave y Color Grading / Color Adjustments. Evita SSAO, motion blur y reflexiones en espacio de pantalla. Cómo montar el Volume: sección 10.7.
- **Iluminación:** una luz direccional principal Mixed + luz horneada para el resto. Las luces en tiempo real adicionales cuestan. Cómo hornear: sección 10.6.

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

### 10.6 Iluminación horneada (lo que más se nota en un low-poly)

> **Definición.** *Hornear* (bake) es calcular la luz de objetos que no se mueven **en el editor** y guardarla en texturas (lightmaps) y probes. En runtime Unity solo *lee* esas texturas: casi no cuesta GPU, a diferencia de las luces realtime.

Un escenario low-poly se ve barato si todo es una Directional Light realtime sobre un albedo plano. Se ve creíble cuando hay **sombra suave en las esquinas, color rebotado en las paredes y el personaje se ilumina con el mismo ambiente**. Eso es GI horneada + probes, no más polígonos.

#### Qué pieza hace qué

| Pieza | Para qué | En este proyecto |
|---|---|---|
| **Lightmaps** | Suelo, paredes, props **estáticos** | `Level_Arena` (GroundPlatform, cubos, pads) |
| **Light Probe Group** | Jugador, dummy, pickups **dinámicos** | Arena pequeña: un grupo en el volumen jugable |
| **Adaptive Probe Volumes** | Interiores con muchas salas, en lugar del grupo manual | URP Asset de PC tiene `Light Probe System = Legacy` (0). No lo cambies hasta que el mapa tenga pasillos/salas de verdad |
| **Reflection Probes** | Reflejos baratos (suelo, metal, ojos) | Una sonda Baked que cubra la arena; más adelante una por sala |

#### Cómo hornear (paso a paso, Unity 6.3 + URP)

1. **Marca estáticos.** En cada malla que no se mueve (suelo, paredes, decoración): Inspector → *Static* (al menos **Contribute GI** y **Occluder/Occludee Static** si vas a usar occlusion). El jugador, enemigos, pickups y partículas **no** son estáticos.
2. **Una luz de sol Mixed.** La Directional Light de `SampleScene`: Mode **Mixed** (no Realtime). Intensity y color se quedan; el indirecto se hornea, las sombras del personaje siguen en tiempo real.
3. **Luces de relleno Baked.** Lámparas, antorchas, tintes de sala: Mode **Baked**, sin sombras realtime. En iGPU, **cero point lights realtime** salvo una que el diseño pida de verdad (y entonces mídala).
4. **Ventana Lighting.** `Window > Rendering > Lighting`.
   - *Lightmapper:* Progressive GPU si tu iGPU lo aguanta en editor; si el bake falla o tarda de más, Progressive CPU.
   - *Lighting Mode:* **Baked Indirect** (el más simple y el que mejor encaja con URP Mixed).
   - *Directional Mode:* Directional.
   - *Lightmap Resolution:* empieza en **20–40** texels/unidad en un mapa de 24 m. Subir de 40 rara vez se nota en low-poly y infla memoria.
   - *Max Lightmap Size:* **1024** en iGPU (2048 solo si mides VRAM de sobra).
   - *Compress Lightmaps:* activado.
   - *Ambient Occlusion* del bake: suave (Max Distance baja). Es AO **horneada**, no SSAO de pantalla (esa sí cuesta GPU cada frame).
5. **Environment.** En la misma ventana, *Environment*: skybox o color ambiente. El color ambiente tiñe los lightmaps; un ambiente gris-frío o cálido según la dirección de arte (10.9). No lo cambies “porque queda más cine” sin preguntar.
6. **Light Probe Group.** `GameObject > Light > Light Probe Group`. Coloca probes a la altura del pecho (~1,5 m) y cerca del suelo, **dentro** del volumen donde camina el jugador. En huecos (debajo de un techo, junto a una pared de color) hace falta un probe; si no, el personaje se ilumina como si estuviera al sol.
7. **Reflection Probe.** `GameObject > Light > Reflection Probe`. Type **Baked**, Box Projection **On** si es interior, resolución **128**. El recuadro Gizmo debe envolver la sala. `Generate Lighting` también hornea las probes.
8. **Generate Lighting.** Botón abajo de la ventana Lighting. El resultado se guarda en una carpeta `NombreDeEscena/` junto a la escena (Lightmap data). **Hay que volver a hornear** cada vez que mueves un estático, cambias un material de albedo o retocas una luz baked.
9. **Revisa.** En Scene view, modo *Baked Lightmap* / *Baked Indirect*. Si hay manchas: sube un poco la resolución o marca *Generate Lightmap UVs* en el import del mesh (segunda UV). Si el personaje está negro: faltan Light Probes o el Mesh Renderer no tiene *Light Probes = Blend Probes*.

#### Adaptive Probe Volumes (cuándo sí)

En el URP Asset (`PC_RPAsset`): *Lighting > Light Probe System*. Hoy está en **Legacy Light Probes**. Pasa a **Probe Volumes** solo cuando el mapa tenga **varias salas** y colocar grupos a mano sea un infierno. Entonces:

1. URP Asset → Probe Volumes (memoria: el asset ya reserva `Probe Volume Memory Budget = 1024`).
2. En la escena, un volumen que cubra el interior (`GameObject` de Probe Volume / APV según el menú de 6.3).
3. Hornea otra vez desde Lighting.
4. Mide. APV usa más memoria que un grupo de 20 probes; en una arena 24×24 no compensa.

#### Luces que no debes añadir “para que se vea mejor”

- Point / Spot **Realtime** extra: cada una suma trabajo de GPU (sección 10.2).
- Luces con *Cookies* realtime y sombras de additional lights en el perfil Low.
- SSAO, Screen Space Reflections: el bake ya da oclusión y rebotes. El Volume del proyecto no debe activarlos.

### 10.7 Volume y post-procesado (cómo se configura)

> **Definición.** Un *Volume* de URP es un componente que aplica un **Profile** (lista de efectos: Bloom, Tonemapping, Color Adjustments…). Puede ser **Global** (toda la cámara) o **local** (un Box Collider: al entrar, el efecto hace blend).

El post-procesado **no se ve** si la cámara no lo pide. En URP: componente *Universal Additional Camera Data* → **Post Processing** activado. En este repo, `PlayerCamera` ya lo tiene; `TestCamera` no (la preview de mapa no necesita Bloom).

#### Cómo montar o editar el Volume de este proyecto

1. En `SampleScene` ya existe **Global Volume** con el profile `Assets/Settings/SampleSceneProfile.asset`. No dupliques un Volume global en `Level_Arena`.
2. Selecciona el Volume → *Profile* (el asset, no un override anónimo, para que Git lo vea).
3. *Add Override* solo de lo que uses. Estado actual del profile:
   - **Bloom** on: Threshold **1**, Intensity **0,25**, Scatter **0,5**. Es el brillo de las partículas additive y de las emisiones. Si subes Intensity por encima de ~0,4 en iGPU, el frame GPU sube y el look se lava.
   - **Tonemapping** on, modo **ACES** (`mode = 1`). Es la “curva de cine” que comprime highlights. No lo cambies a Neutral sin preguntar: altera toda la paleta.
   - **Vignette** on, Intensity **0,2**. Viñeta suave; por encima de 0,35 parece filtro de móvil.
   - **Motion Blur** está en el asset pero **active = 0**. Déjalo apagado: en iGPU cuesta y marea en tercera persona.
4. Para un tinte **por sala** (más adelante): Volume **local**, Box Collider en la sala, *Is Global* off, *Blend Distance* 1–2 m, Weight 1. Profile aparte (`SalaFuego.asset`) con solo Color Adjustments (Temperature / Tint). El Global sigue llevando Bloom y ACES.

#### Color Grading (el override que falta y sí quieres)

*Add Override > Post-processing > Color Adjustments* (y, si hace falta, White Balance):

| Campo | Para qué | Punto de partida (no copiar a ciegas) |
|---|---|---|
| Post Exposure | Brillo global en EV | 0 |
| Contrast | Separar sombras/luces | 0 a +15 |
| Saturation | Intensidad de color | −5 a +10; el teal de cura ya es saturado |
| Color Filter | Tinte de toda la imagen | Blanco; un filtro fuerte pisa la dirección de arte |

Cualquier cambio aquí **cambia el color del juego**. Pregunta antes (regla 7 de la sección 0 y 10.9).

#### Efectos que no entran en el presupuesto iGPU

SSAO, Depth of Field agresivo, Motion Blur, Screen Space Reflections, Lens Distortion fuerte, Film Grain a pantalla completa, varios Volumes locales anidados. Si el Profiler GPU (en build) muestra el pase de post-process por encima de ~1,5 ms, recorta: primero Motion Blur/DoF, luego Bloom iterations / *High Quality Filtering*.

### 10.8 Partículas y VFX (baratas)

> **Definición.** Un *Particle System* simula muchos sprites o mallas pequeñas. El coste es CPU (simular) + GPU (overdraw: pintar el mismo píxel varias veces). En iGPU el overdraw duele más que el número de triángulos.

Este repo ya tiene `Assets/Scripts/VFX/SoftParticleFactory.cs`: billboards con textura radial, additive para brillo/cura/chispas y alpha para sangre/polvo/rocas. **No instales VFX Graph** para feedback de gameplay de este tamaño; el Particle System built-in basta y el paquete no está en el `manifest.json`.

#### Presupuestos (este proyecto)

| Efecto | Recuento de burst | Blend |
|---|---|---|
| Cura | ~28 | Additive |
| Pickup | ~20 | Additive |
| Sangre | ~12 | Alpha |
| Pared (chispas + polvo + rocas) | ~8 + ~8 + ~4 | Additive / Alpha |
| Dodge | ~10 | Alpha |

`maxParticles` del sistema no debe ir muy por encima de esos números. Luces por partícula (**Lights module**): **no**. Collision module: **no**, salvo un efecto que lo justifique y se mida.

#### Reglas
1. **Billboard + textura suave**, no mallas esféricas (las esferas multiplican draw calls y overdraw).
2. **World space** y sistemas en un host que **no se destruye** con el pickup (como hace ya la factory).
3. **Tiempo escalado:** al pausar (`timeScale = 0`) se congelan con el mundo. Correcto.
4. *Soft Particles* del QualitySettings pide depth texture; el URP PC ya tiene `Require Depth Texture`. Aun así, en iGPU déjalo off hasta que el overdraw de bordes se vea mal.
5. Pooling: la factory reutiliza sistemas por nombre. No hagas `Instantiate` de un prefab de partículas en cada golpe.
6. El Bloom del Volume (10.7) es el que hace “glow” del additive. No subas el emission del material a 10 para compensar un Bloom apagado.

### 10.9 Dirección de arte (criterios; no se aplica sola)

Ninguna guía de URP sustituye una paleta. Un low-poly se ve bien cuando **pocos colores**, **materiales de la misma familia** y **la luz horneada** hacen el trabajo. Se ve mal cuando cada prop tiene un material distinto, un unlit chillón y un Lit PBR a la vez.

**Regla para asistentes y para el equipo:** no cambies shaders, paleta, `_BaseColor`, texturas de albedo ni el Tonemapping sin que el dueño del look lo pida. Esta sección es un checklist para **revisar** y **preguntar**, no para “mejorar” el juego por iniciativa propia.

#### Checklist de coherencia

- [ ] **Paleta corta.** 4–6 colores de escenario + 1 acento de gameplay (hoy el acento de cura/orbe es el teal `0.18, 0.91, 0.765`). No añadas un segundo acento (naranja neón, púrpura magia) sin decidirlo.
- [ ] **Un modelo de sombreado por capa.** Escenario: Lit o Baked Lit con lightmaps. Personajes: Lit. Feedback de VFX: Unlit additive/alpha. Props de debug (`DamagePad`) pueden ser Unlit, pero no los copies como estilo final del mapa.
- [ ] **Menos materiales.** Varios props comparten el mismo material y cambian por lightmap, no por un `.mat` nuevo.
- [ ] **Albedo mate, no “PBR de catálogo”.** Metallic alto en un cubo low-poly se ve a plástico. Roughness alta en piedra/suelo. El Character ya usa Lit + emission; no le copies ese emission al suelo.
- [ ] **Texel density parecida.** Un muro a 512 px y un cubo a 4K se pelean. 256–1024 px (10.4).
- [ ] **La luz tiñe, el material no grita.** Si quieres una sala cálida, hornea una luz baked naranja (10.6) o un Volume local de White Balance (10.7) — y **pregunta** antes de tocar el albedo verde del suelo.
- [ ] **Referencia fija.** Una captura o un moodboard en `docs/` (cuando exista) manda más que “que parezca Dark Souls”.

Estado actual (para no “corregirlo” sin pedirlo): personaje `Archangel_Light_body` (URP Lit, normal + emission); props de combate Unlit de runtime; Volume global ACES + Bloom suave + Vignette.

### 10.10 Occlusion culling, portales y salas

> **Definición.** *Frustum culling* (gratis, siempre activo): no dibuja lo que está fuera del cono de la cámara. *Occlusion culling*: no dibuja lo que está **dentro** del cono pero **detrás de un muro**. Un *portal* es el hueco de la puerta: si está cerrado, la sala de detrás no existe para el render.

El glosario no basta: en un souls-like de **pasillo → sala** esto es el truco barato. Unity **no** lo activa solo; hay que hornearlo, y la cámara tiene que tener *Occlusion Culling* on (las cámaras lo traen on por defecto).

#### Cómo hornear occlusion (Unity 6.3)

1. Estáticos con **Occluder Static** (muros que tapan) y **Occludee Static** (props que se pueden ocultar). El jugador no.
2. `Window > Rendering > Occlusion Culling`.
3. Pestaña *Bake*: *Smallest Occluder* ~1 m en un dungeon de pasillos (más bajo = más preciso y bake más lento). *Smallest Hole* un poco menor que el ancho de puerta.
4. **Bake.** Genera un asset de datos referenciado por la escena (`m_OcclusionCullingData` hoy es `{fileID: 0}` en `Level_Arena`: **no hay bake**).
5. Pestaña *Visualization* en Play: mueve la cámara; lo azul/oculto no se dibuja. Si se oculta de más, sube *Smallest Hole* o revisa que un prop no esté marcado solo como occluder.

El bake de occlusion **no se comparte entre escenas aditivas** de forma mágica: hornea en la escena que **posee la geometría** (`Level_Arena`). Las otras escenas no necesitan un bake vacío.

#### Portales (la puerta del pasillo)

1. En el hueco de la puerta: `GameObject` con componente **Occlusion Portal**, del tamaño del vano. Ese objeto **no** se marca Occluder/Occludee Static [F25].
2. `open = true` cuando la puerta está abierta (o no hay puerta). Unity trata el hueco como transparente al occlusion.
3. Cuando cierres la puerta en gameplay: `portal.open = false`. La sala de detrás deja de renderizarse **aunque siga activa en jerarquía**, si los muros la tapan.
4. Anima la puerta **después** de poner el portal; el portal no es la malla, es el volumen del hueco.

#### Activar y desactivar salas (además del occlusion)

El occlusion evita **dibujar**. Los scripts, animators y luces de una sala inactiva **siguen costando** si el GameObject está activo. Para un mapa con varias salas:

| Técnica | Cuándo | Cómo |
|---|---|---|
| **`SetActive(false)` en la raíz de la sala** | La sala no se ve ni se oye (otro piso, otra ala) | Un trigger en el umbral activa la sala destino y, un segundo después, desactiva la anterior. No `Destroy`. |
| **Escena aditiva** | La sala es un nivel entero (arena de jefe) | `SceneManager.LoadSceneAsync(..., Additive)` / `UnloadSceneAsync`. Este repo ya carga `PlayerSandbox` + `Level_Arena` + `BossSandbox` al boot (`AdditiveSceneLoader`). Cuando el mapa crezca: **no** dejes las tres cargadas si el jugador nunca está en el boss; carga `BossSandbox` al cruzar el umbral. |
| **Solo occlusion** | Salas contiguas, siempre “en juego” (enemigos aguantan) | No desactives; el portal y el bake recortan el render. |

Patrón recomendado para **pasillo + sala** de este juego:

```text
1. Geometría de ambas salas en Level_Arena, estáticos + occlusion bake + portal en la puerta.
2. Enemigos / VFX / audio de la sala lejana bajo un root Room_X.
3. Trigger en el pasillo: Room_X.SetActive(true) al acercarte; false al alejarte
   (margen de 1 sala de distancia para que no pops).
4. Si Room_X es la arena de jefe: en lugar de SetActive, Load/Unload BossSandbox.
```

No desactives `Level_Arena` entero: ahí viven suelo, spawns y colliders. No uses `FindObjectOfType` para cablear salas; un `SpawnPoint` / root serializado (como el loader actual).

---

## 11. Presupuesto de frame y planificación

Tu límite a 60 FPS son 16,67 ms por frame, repartidos entre scripts, física, render, animación, audio y GC. No existe un reparto universal correcto: define uno como **hipótesis inicial** para tu juego, mídelo y ajústalo. Esta tabla te dice dónde mirar cuando un sistema se pasa de su parte.

| Sistema | Pregunta de diagnóstico | Herramienta |
|---|---|---|
| Scripts de gameplay | ¿Algún `Update` destaca? | Profiler → CPU Usage |
| Física | ¿Cuánto tarda el paso de física? ¿Cuántos Rigidbody activos? | Profiler → Physics |
| Render CPU | ¿Cuántos draw calls y batches? | Profiler → Rendering / Frame Debugger |
| Render GPU | ¿Qué pases tardan más (sombras, post-procesado)? | Profiler → GPU Usage (en build) |
| Animación | ¿Cuántos Animator se evalúan off-screen? | Profiler → CPU Usage → Animators |
| Audio | ¿Voces concurrentes, DSP, clips en Decompress On Load? | Profiler → Audio |
| UI | ¿Rebuilds de Canvas por frame? | Profiler → CPU Usage → Canvas.BuildBatch |
| Memoria / GC | ¿Hay picos de `GC.Alloc` por frame? | Profiler → Memory / CPU Usage |

### Orden de diagnóstico ante un frame lento
1. ¿Es **CPU** o **GPU**? (módulo Highlights o comparar tiempos de CPU y GPU)
2. Si es CPU: ¿scripts, física, preparación de render, animación, UI o GC?
3. Si es GPU: ¿sombras, post-procesado, resolución, overdraw de partículas o materiales?
4. Cambia una cosa. Mide. Compara.

---

## 12. Animación

> **Definición.** El *Animator* evalúa un grafo de estados (clips, transiciones, layers, blend trees) **cada frame** en los objetos activos. Un clip es un asset; el coste es muestrear huesos y, si hay *Skinned Mesh*, deformar la malla.

Este juego es un souls-like con **pocos** personajes en pantalla (Arcángel + dummy + un jefe). El Animator no es el enemigo; lo es tener layers de más, *Animate Physics* en todo o skinned meshes que se actualizan aunque no se vean.

### Reglas
1. **Culling Mode** del Animator: `Cull Update Transforms` o `Cull Completely` en NPCs que no se oyen fuera de cámara. El jugador: `Always Animate` (la cámara le sigue; si culls, el idle se congela al mirar atrás).
2. **Update Mode:** `Normal` (Update). `Animate Physics` solo si el root motion debe ir con el FixedUpdate del Rigidbody. El dodge/motor de este repo **no** usa root motion; no lo actives “por si acaso”.
3. **Layers:** cada layer extra evalúa el grafo otra vez. Máscara de avatar (brazos vs piernas) solo si hay un upper-body overlay real. Un layer de “respiración” permanente en el dummy es coste regalado.
4. **Skinned Mesh Renderer → Update When Offscreen:** off en enemigos. On solo si su sombra o un efecto debe seguir aunque no se vea (casi nunca en iGPU).
5. **CrossFade** (~0,15 s) como ya hace el proyecto, no transiciones con *Has Exit Time* de 1 s que impiden cancelar.
6. No muestrees `Animator.GetCurrentAnimatorStateInfo` en *todos* los NPC cada frame si con un evento de clip basta.
7. Clips: *Resample Curves* y quitar *Root Transform Position (XZ)* si el movimiento lo lleva el Rigidbody (este repo). Menos curvas = menos CPU.

No migres a Animation Graph / Playable Graph ni a DOTS animation sin un cuello de botella medido. El Animator Controller actual (`Archangel_Preview`) es el adecuado.

---

## 13. Audio

> **Definición.** Un *AudioClip* es el asset. Un *AudioSource* lo reproduce. El *Audio Mixer* agrupa volúmenes (Master, SFX, Música). El motor de audio mezcla **voces** concurrentes en CPU; cada clip también ocupa RAM según cómo se cargue.

`Assets/Audio/` está vacío. Cuando entren pasos, golpes y música, estas reglas evitan que el audio se coma el presupuesto de CPU/RAM que ya usa el render.

### Carga del clip (Importer)

| Load Type | RAM | CPU al reproducir | Úsalo para |
|---|---|---|---|
| **Decompress On Load** | Alta (PCM en RAM) | Baja | SFX cortos que se disparan mucho (golpe, dodge, UI) |
| **Compressed In Memory** | Media | Más CPU al decodificar | SFX medianos poco frecuentes |
| **Streaming** | Baja | I/O + decode | Música y ambients largos |

Compresión **Vorbis** en música; **ADPCM** o Vorbis de calidad baja en SFX de impacto. *Preload Audio Data* on en SFX de combate (no quieres un hitch al primer golpe).

### Voces y 3D
- *Priority* y un tope de voces en `Project Settings > Audio` (incluso 32 es mucho para este juego).
- Pasos y ambiente: **Spatial Blend = 1**, *Max Distance* corta (12–20 m), curva logarítmica. Fuera de rango, no suenan: no hace falta desactivar el source a mano.
- Un OneShot (`PlayOneShot`) por impacto de espada está bien; **no** clones un AudioSource por chispa de partícula.
- Música: un solo source, Streaming, no 3D.

### Mixer
Grupos Master → SFX / Música / UI. El slider de volumen (cuando exista) escribe en un exposed parameter, no en `AudioListener.volume` suelto. No pongas efectos de mixer (reverb, EQ) en **cada** source; un *Sfx Reverb* global basta, y en iGPU/CPU déjalo off hasta que el diseño lo pida.

---

## 14. Build, carga y UI

### 14.1 IL2CPP, Mono y stripping

> **Definición.** *Mono* interpreta/JITea C#; el editor y los builds de desarrollo rápidos lo usan. *IL2CPP* traduce C# a C++ en el build: tarda más en compilar y suele ejecutar mejor, con un stripping de código que puede romper reflexión.

- **Editor y prototipo:** Mono.
- **Build de prueba de rendimiento y el build que enseñas:** **IL2CPP** + `Player Settings > Other Settings > Managed Stripping Level` Medium. Si algo “desaparece” (JSON, SerializeField raro), baja a Low o añade `link.xml`.
- API Compatibility: `.NET Standard 2.1` / el default de 6.3. No subas a APIs experimentales.
- *Script Debugging* off en el build de perfilado.

### 14.2 Burst y Jobs

> **Definición.** El *Job System* parte un trabajo en hilos. *Burst* compila ese job a código vectorizado. Solo opera sobre structs blittable (`float`, `int`, `NativeArray`), no sobre `MonoBehaviour`.

En un souls-like con un jugador y un jefe **no** reescribas el motor ni el lock-on en Jobs. Úsalos si un día hay cientos de proyectiles o un grid de queries. Añadir `com.unity.burst` “por si acaso” no baja el frame time del Animator.

Regla: un Job solo después de que el Profiler muestre un bucle tuyo en >1 ms. Entonces un único sistema, medir, y si no gana, revertir.

### 14.3 Addressables y escenas aditivas

Este prototipo **no necesita Addressables**. Las tres escenas caben en memoria y `AdditiveSceneLoader` ya hace:

```text
SampleScene (luz, Volume, loader)
  + PlayerSandbox  (Arcángel + cámara)
  + Level_Arena    (suelo, props, spawns)
  + BossSandbox    (vacía / jefe)
```

Eso **es** carga aditiva (`LoadSceneMode.Additive`). Cómo usarla bien:

1. **No recargues SampleScene** para “resetear” al jugador; mueve al spawn (`SpawnPoint`).
2. **LoadSceneAsync** cuando el contenido sea opcional (jefe). El loader actual carga las tres en `Start` de forma síncrona: correcto mientras BossSandbox esté vacío. Cuando el jefe pese, cambia esa escena a async y un umbral.
3. **UnloadSceneAsync** la escena que no se usa. No descargues `Level_Arena` si el suelo es compartido.
4. **Una escena activa** (`SetActiveScene`) para que los `Instantiate` caigan donde toca. El loader ya pone `PlayerSandbox` activa.
5. Addressables entra cuando haya **variantes** (skins, otro capítulo) o un tamaño de build que no quieras meter en el player data. Hasta entonces, `Resources.Load` tampoco: los prefabs ya están referenciados en escenas.

### 14.4 UI (Canvas): lo que realmente cuesta

> **Definición.** Un *Canvas* agrupa UI. Cuando **cualquier** Graphic hijo se marca dirty (un `Text.text`, un fill de vida), Unity puede **reconstruir el batch de todo el canvas**. Por eso un HP bar que late cada frame no debe vivir en el mismo canvas que un fondo estático enorme.

Este repo ya va bien encaminado: HUD de combate (`LockOnCanvas`) y menú de pausa (`PauseCanvas`, sort order 100) son canvas distintos.

Reglas:
1. **Un canvas por frecuencia de cambio.** HUD (vida, cargas) ≠ menú de pausa ≠ posibles números flotantes de daño.
2. **`raycastTarget = false`** en imágenes que no se clican (el HUD ya lo hace). El menú sí necesita raycast + `GraphicRaycaster` + EventSystem.
3. **No anides Layout Groups** en el HUD que se actualiza cada frame. El pause menu puede usar VerticalLayoutGroup: se abre una vez.
4. `CanvasScaler` *Scale With Screen Size* (el de pausa ya usa 1920×1080). Un scaler por canvas, no por botón.
5. World Space canvas para barras sobre enemigos: una sola, no un canvas por dummy. La barra de enemigo actual es overlay; está bien.
6. Evita `RegisterDirtyLayout` / cambiar `sizeDelta` en `Update` si el valor no cambió. La barra de vida ya debería escribir solo cuando `Health` dispara evento (comprueba que no asigna `text` idéntico cada frame).
7. Font: una atlas/fuente builtin (`LegacyRuntime`) para prototipo. TMP cuando haya textos de verdad; entonces un solo *Font Asset*.

---

## 15. APIs obsoletas y equivalentes en Unity 6.3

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

## 16. Checklists

### Antes de hacer commit de un script
- [ ] ¿Tiene una sola responsabilidad?
- [ ] ¿Los campos del Inspector son `[SerializeField] private`?
- [ ] ¿Cacheé los `GetComponent` en `Awake`?
- [ ] ¿Hay algún `new`, LINQ, concatenación de strings o lambda dentro de `Update`/`FixedUpdate`?
- [ ] ¿Suscribí eventos en `OnEnable` y los desuscribí en `OnDisable`?
- [ ] ¿Las operaciones `async` usan `destroyCancellationToken`?
- [ ] ¿Quité los `Debug.Log` de rutas calientes?
- [ ] ¿Usé APIs actuales (sección 15)?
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
- [ ] ¿Backend IL2CPP en el build que vas a perfilar (sección 14.1)?

### Antes de dar por “visto” un escenario
- [ ] ¿Estáticos con Contribute GI y un bake de Lighting reciente (10.6)?
- [ ] ¿Light Probes donde camina el jugador (o APV si ya hay muchas salas)?
- [ ] ¿Al menos un Reflection Probe Baked que cubra el interior?
- [ ] ¿La cámara de juego tiene Post Processing y el Volume global es el de `SampleSceneProfile` (10.7)?
- [ ] ¿Motion Blur / SSAO siguen off?
- [ ] ¿Occlusion bake en `Level_Arena` si ya hay pasillos, y portal en la puerta (10.10)?
- [ ] ¿No toqué albedo, shaders ni Tonemapping “para que quede mejor” sin preguntar (10.9)?

### Antes de añadir audio o una animación extra
- [ ] ¿Load Type del clip correcto (SFX corto = Decompress On Load; música = Streaming)?
- [ ] ¿Tope de voces y Max Distance en 3D?
- [ ] ¿Animator culling en NPCs y Update When Offscreen off (sección 12)?

---

## 17. Límites de este documento

- Los valores numéricos de ejemplo (0,8–0,9 de Render Scale, 2x de MSAA, 256–1024 px de textura, 10 consultas por segundo, Bloom 0,25, lightmap 20–40 texels/u) son **puntos de partida**, no resultados verificados en tu hardware.
- La documentación oficial de URP orientada a bajo rendimiento habla de **plataformas móviles de gama baja**; se usa aquí por analogía con una iGPU.
- No se verificó cómo rinde Forward+ en gráficos integrados concretos. Por eso el Resident Drawer se presenta como "mide y decide".
- Adaptive Probe Volumes vs Light Probe Group: el URP Asset de PC de este repo sigue en Legacy Light Probes. La sección 10.6 no te pide activar APV en la arena actual.
- Algunas fuentes son **de la comunidad** (marcadas) y no de Unity. Ante duda, prevalece la documentación oficial de Unity 6.3 (`docs.unity3d.com/6000.3`).
- Las versiones 6.4 y posteriores existen en la documentación; este archivo **solo garantiza** lo que aplica a 6.3 LTS.
- La dirección de arte (10.9) no autoriza a un asistente a retocar materiales o el Volume.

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
- [F17] Lightmapping y Progressive Lightmapper (6.3): https://docs.unity3d.com/6000.3/Documentation/Manual/Lightmappers.html
- [F18] Mixed lighting: https://docs.unity3d.com/6000.3/Documentation/Manual/LightMode-Mixed.html
- [F19] Light Probes: https://docs.unity3d.com/6000.3/Documentation/Manual/LightProbes.html
- [F20] Probe Volumes / APV en URP: https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/manual/probevolumes-concept.html
- [F21] Reflection Probes: https://docs.unity3d.com/6000.3/Documentation/Manual/class-ReflectionProbe.html
- [F22] Set up a Volume (URP, 6.3): https://docs.unity3d.com/6000.3/Documentation/Manual/urp/set-up-a-volume.html
- [F23] Add post-processing in URP (6.3): https://docs.unity3d.com/6000.3/Documentation/Manual/urp/add-post-processing.html
- [F24] Occlusion culling: https://docs.unity3d.com/6000.3/Documentation/Manual/occlusion-culling.html
- [F25] Occlusion portal: https://docs.unity3d.com/6000.3/Documentation/Manual/class-OcclusionPortal.html
- [F26] Additive scene loading: https://docs.unity3d.com/6000.3/Documentation/Manual/loading-additive-scenes.html
- [F27] IL2CPP: https://docs.unity3d.com/6000.3/Documentation/Manual/IL2CPP.html
- [F28] Job System: https://docs.unity3d.com/6000.3/Documentation/Manual/job-system.html
- [F29] Burst: https://docs.unity3d.com/Packages/com.unity.burst@1.8/manual/index.html
- [F30] Addressables: https://docs.unity3d.com/Packages/com.unity.addressables@2.2/manual/index.html
- [F31] Optimización de UI (Canvas): https://unity.com/how-to/unity-ui-optimization-tips
- [F32] Animator culling: https://docs.unity3d.com/6000.3/Documentation/Manual/class-Animator.html
- [F33] Audio clip importer (load type): https://docs.unity3d.com/6000.3/Documentation/Manual/class-AudioClip.html

Fuentes de la comunidad (útiles, pero no oficiales):
- [F9-comunidad] Optimización de `Update` y cacheo: https://smithery.ai/skills/neversight/unity-performance
- [F10b-comunidad] `CompareTag` vs `tag`: https://discussions.unity.com/t/is-comparetag-better-than-gameobject-tag-performance-wise/33954
- [F12b] Guía de migración de APIs de Unity 6: https://uhiyama-lab.com/en/notes/unity/unity6-api-migration-guide/
- [F15] Reportes de regresión de rendimiento 6.2 → 6.3: https://discussions.unity.com/t/hdrp-performance-regression-after-upgrading-from-unity-6-2-to-6-3/1691742
- [F15b] GC frecuente y GC incremental: https://dev.to/gameoptim/why-does-unity-gc-run-frequently-even-without-calling-gccollect-a-practical-debugging-guide-j56
- [F15c] Consejos de rendimiento de Unity 6 con URP: https://gtstu.com/?p=4748
- [F16] Corrutinas vs async/await y `destroyCancellationToken`: https://uhiyama-lab.com/en/notes/unity/unity-coroutine-vs-async-await/
