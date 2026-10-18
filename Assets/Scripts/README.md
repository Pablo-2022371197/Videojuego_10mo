# Scripts del proyecto (proyecto_10mo)

Juego en **tercera persona** (referencia tipo souls-like). Unity **6.3** + **URP** + **Input System**.

## Estructura de carpetas

```text
Assets/
├── Audio/                    # Placeholder (vacío)
├── Data/                     # Instancias de ScriptableObject (ver tabla más abajo)
├── Input/                    # InputSystem_Actions.inputactions (Move, Look, Attack, LockOn, …)
├── Prefabs/
│   ├── Player/               # Archangel.prefab, PlayerCamera.prefab
│   ├── Enemies/              # TargetDummy.prefab (cápsula de prueba)
│   ├── Items/                # Placeholder (vacío)
│   └── TestCamera.prefab     # Cámara libre mapa/jefes (sin instanciar al jugador)
├── Scenes/
│   ├── SampleScene.unity     # Bootstrap: luz, volume, AdditiveSceneLoader
│   ├── PlayerSandbox.unity   # Dueño: jugador (prefabs Archangel + cámara)
│   ├── Level_Arena.unity     # Dueño: mapa (suelo, props, spawns, dummy)
│   └── BossSandbox.unity     # Dueño: jefes (vacía; colocar prefabs de boss aquí)
├── Settings/                 # URP (PC/Mobile, volumes)
├── UI/                       # Placeholder de sprites/canvas (el código UI está en Scripts/UI)
├── personajes/protagonista/  # Modelo FBX, texturas, materiales, Archangel_Preview.controller
│                             # No tocar source/ (dump del modelo)
└── Scripts/
    ├── Player/               # Input, movimiento, preview de animaciones
    ├── Combat/               # Ataque, hitbox, vida, lock-on
    ├── Camera/               # Órbita del jugador + TestFlyCamera (preview mapa/jefes)
    ├── UI/                   # Retícula de lock-on y barra de vida
    ├── Enemies/              # Placeholder (vacío; jefes irán aquí)
    ├── Systems/              # AdditiveSceneLoader, SpawnPoint
    └── Editor/               # Menús Tools/* para cablear escena y animator
```

Las clases de config (`*Config.cs`) viven junto al sistema que las usa. Las **instancias** (`.asset`) van en `Assets/Data/`.

## Colaboración

Guía para el equipo (escenas, ownership, Git, problemas frecuentes):

**[`docs/guia-colaboracion.md`](../../docs/guia-colaboracion.md)**

Play: **SampleScene**. Workspaces: **Tools → Scenes → Open Player/Map/Boss Workspace**.

## Datos (`Assets/Data/`)

| Asset | Clase | Uso |
|--------|--------|-----|
| `PlayerDefaultMovement.asset` | `MovementConfig` | Velocidad y giro del jugador. |
| `ThirdPersonCameraConfig.asset` | `ThirdPersonCameraConfig` | Distancia, pivote, sensibilidad, límites de pitch. |
| `LockOnConfig.asset` | `LockOnConfig` | Rango de lock, suavizado de cámara, altura en pantalla del objetivo (`ScreenAnchorNormalizedY`, 0.6 = 3/5 del alto). |
| `CombatConfig.asset` | `CombatConfig` | Daño y ventana de hitbox en tiempo **normalizado del clip** (`HitboxStartNormalized` / `HitboxEndNormalized`). No retocar esas ventanas a ojo: están medidas contra la animación. |

## Flujo en runtime (Archangel)

```text
PlayerInputReader (-50)     → MoveInput, Attack, LockOn, Dodge (Shift toque / B mando)
        ↓
PlayerLockOn (-40)          → Q / stick derecho: fija TargetTest; suelta al alejarse
PlayerMotor                 → Rigidbody + WASD relativo a cámara (strafe en lock; desliza en paredes)
PlayerDodge (+100 Fixed)    → esquive; inclinación procedural; bloquea motor/ataques solo durante el desplazamiento
PlayerAttack (+50)          → un click = un golpe; combo; hitbox por tiempo normalizado; lock de locomoción hasta movementUnlock
SwordHitbox                 → trigger en la espada; un impacto por swing dentro de la ventana del clip
AnimationPreviewHotkeys     → teclas 0-9 (debug / preview de clips)
```

**Main Camera (jugador)**

```text
CameraInputReader           → LookInput (mouse)
ThirdPersonFollowCamera     → orbita al jugador; en lock ancla el objetivo a ~3/5 del alto
```

**TestCamera (mapa / jefes, sin Arcángel)**

```text
TestFlyCamera               → WASD según la mirada (incluye Y); Q/E o Ctrl/Espacio vertical; Shift rápido
```

Si Play carga al Arcángel, `TestFlyCamera` se apaga sola.

**UI (Canvas overlay)**

```text
LockOnReticleView           → círculo blanco sobre AimWorldPoint del enemigo fijado
EnemyHealthBarView          → barra roja superior; visible si el objetivo está en rango de lock
```

**TargetTest**

```text
LockOnTarget                → marca el dummy como objetivo (Aim Height = punto de retícula)
Health                      → HP; al 0 se destruye y se suelta el lock
```

## Scripts principales

| Script | Carpeta | Responsabilidad |
|--------|---------|-----------------|
| `PlayerInputReader` | Player | Lee mapa **Player** del `.inputactions`; expone movimiento, ataque y lock-on. |
| `PlayerMotor` | Player | Física de movimiento (`linearVelocity`), giro hacia la cámara o el lock, deslizamiento en paredes. |
| `PlayerDodge` | Player | Esquive: distancia/velocidad/cooldown; lean 20°; con lock-on el yaw sigue al enemigo y la inclinación va al dodge. |
| `MovementConfig` | Player | Velocidad y velocidad de giro (asset en `Data/`). |
| `AnimationPreviewHotkeys` | Player | Teclas 0-9 para probar clips; vuelve a idle con CrossFade. |
| `PlayerAttack` | Combat | Click → `archangel_attack00` / `archangel_attack01`; combo; hitbox normalizada; `movementUnlockNormalizedTime` suelta movimiento y giro; `CancelAttackForDodge`. |
| `SwordHitbox` | Combat | Cápsula trigger en la malla de la espada; un hit por swing. |
| `CombatConfig` | Combat | Daño y ventana de hitbox (asset en `Data/`). |
| `Health` | Combat | Vida del dummy; destroy al llegar a 0. |
| `PlayerLockOn` | Combat | Toggle de lock sobre `LockOnTarget`; rango y ruptura. |
| `LockOnConfig` | Combat | Distancias, suavizado y ancla vertical en pantalla (asset en `Data/`). |
| `LockOnTarget` | Combat | Punto de apuntado (`Aim Height`) para cámara y retícula. |
| `CameraInputReader` | Camera | Acción **Look**. |
| `ThirdPersonFollowCamera` | Camera | Posición/órbita; en lock coloca el objetivo a `ScreenAnchorNormalizedY`. |
| `ThirdPersonCameraConfig` | Camera | Distancia, sensibilidad, pitch (asset en `Data/`). |
| `TestFlyCamera` | Camera | Cámara libre de preview. Teclado/mouse directo. No usa el mapa Player del Input System. |
| `LockOnReticleView` | UI | Sigue `AimWorldPoint` en pantalla. |
| `EnemyHealthBarView` | UI | Fill de HP; sprite blanco generado en código (el fill se tiñe de rojo). |
| `AdditiveSceneLoader` | Systems | En bootstrap: carga PlayerSandbox, Level_Arena y BossSandbox. |
| `SpawnPoint` | Systems | Empty de mapa (`Player` / `Boss`) para colocar entidades sin editar sus prefabs. |

## Input (acciones relevantes)

Definidas en [`Assets/Input/InputSystem_Actions.inputactions`](../Input/InputSystem_Actions.inputactions):

| Acción | Uso por defecto |
|--------|------------------|
| **Move** | WASD / stick izquierdo |
| **Look** | Movimiento del mouse / stick derecho |
| **Attack** | Click izquierdo (golpes) |
| **LockOn** | Q / click stick derecho (fijar enemigo) |
| **Dodge** | **Shift** (toque) / **B** (mando, `buttonEast`) |
| **Sprint** | Misma tecla **Shift** con interacción **Hold** (reservado; correr no implementado) |

**Dodge:** solo si el ataque ya desbloqueó movimiento (`movementUnlockNormalizedTime`). Sin WASD, esquiva hacia donde mira el modelo. Con WASD, hacia input relativo a cámara. El **desplazamiento** bloquea motor y ataques; la **vuelta de inclinación** puede durar más y no bloquea golpes.

**TestCamera:** no usa estas acciones. WASD / mouse / Q-E en el propio script. Play en **Open Map Workspace** o **Open Boss Workspace**; clic en Game.

En Play: haz **clic en la ventana Game** para que el teclado y el mouse lleguen al juego (sobre todo con cursor bloqueado).

## Menús de editor (`Tools/`)

| Menú | Qué hace |
|------|----------|
| **Archangel / Rebuild Preview Controller** | Regenera `Archangel_Preview.controller` (idle + clips 0-9). |
| **Archangel / Wire Preview In Open Scene** | Animator + hotkeys en Archangel. |
| **Player / Setup Movement In Open Scene** | Suelo, Rigidbody, movimiento. |
| **Camera / Setup Third Person In Open Scene** | Cámara orbital + input Look. |
| **Combat / Setup Lock-On In Open Scene** | TargetTest, PlayerLockOn, retícula, referencias de cámara. |
| **Combat / Setup Health And Sword In Open Scene** | Health en TargetTest, CombatConfig, barra de vida UI. |
| **Scenes / Open Collaborative Workspace** | Abre las cuatro escenas (aditivo). |
| **Scenes / Open Player Workspace** | PlayerSandbox + mapa + luz (sin jefes). |
| **Scenes / Open Boss Workspace** | BossSandbox + mapa + luz (sin jugador). |
| **Scenes / Open Map Workspace** | Solo Level_Arena. |
| **Scenes / Extract Prefabs And Split SampleScene** | Extrae prefabs y vuelve a partir SampleScene (no usar en el día a día). |

## Comentarios en el código

Cada script de `Assets/Scripts/` documenta la **clase** y **cada función** con `/// <summary>`. En Visual Studio / Rider / Cursor, pon el cursor sobre un método para ver qué hace.

## Convenciones

- Input de juego en **acciones**, no teclas hardcodeadas (salvo preview 0-9 y `TestFlyCamera`).
- **Leer** input en `Update`, **aplicar** física en `FixedUpdate`.
- Transiciones de animación con **CrossFade** (~0.15 s) cuando sea posible.
- Datos tunables en **ScriptableObject** bajo `Assets/Data/`. Las clases `*Config.cs` se quedan junto al sistema.
- `Assets/UI` (arte) ≠ `Scripts/UI` (código).
- Hitbox de espada en **tiempo normalizado del clip** (sigue el recorte Start/End del FBX), no en segundos de reloj.
- Jugador y dummy viven en **prefabs**; las escenas solo instancian. No referenciar objetos de otra escena en el Inspector.

Colaboración entre roles: [`docs/guia-colaboracion.md`](../../docs/guia-colaboracion.md).  
Rendimiento y estilo: [`unity-6-3-buenas-practicas.md`](../../unity-6-3-buenas-practicas.md) en la raíz del repo.
