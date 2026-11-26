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
│   ├── Enemies/              # TargetDummy.prefab, ImmortalDemonic.prefab (jefe estático)
│   ├── Items/                # DamagePad.prefab, HealGlow.prefab (props de mapa)
│   └── TestCamera.prefab     # Cámara libre mapa/jefes (sin instanciar al jugador)
├── Scenes/
│   ├── SampleScene.unity     # Bootstrap: luz, volume, AdditiveSceneLoader
│   ├── PlayerSandbox.unity   # Dueño: jugador (prefabs Archangel + cámara)
│   ├── Level_Arena.unity     # Dueño: mapa (suelo, props, spawns, dummy, DamagePad, HealGlow)
│   └── BossSandbox.unity     # Dueño: jefes (ImmortalDemonic en Spawn_Boss)
├── Settings/                 # URP (PC/Mobile, volumes)
├── UI/                       # Placeholder de sprites/canvas (el código UI está en Scripts/UI)
├── personajes/protagonista/  # Modelo FBX, texturas, materiales, Archangel_Preview.controller
│                             # No tocar source/ (dump del modelo)
├── personajes/jefe/          # GLB del jefe + cuello negro rojizo (ImmortalDemonic_Mesh)
└── Scripts/
    ├── Player/               # Input, movimiento, dodge, muerte, preview de animaciones
    ├── Combat/               # Ataque, hitbox, vida, lock-on, zona de daño, pickup de cura
    ├── Camera/               # Órbita del jugador + TestFlyCamera (preview mapa/jefes)
    ├── UI/                   # Retícula, barras de vida, menú de pausa / configuración
    ├── VFX/                  # SoftParticleFactory (bursts de cura, sangre, pared, dodge)
    ├── Enemies/              # Placeholder (vacío; jefes irán aquí)
    ├── Systems/              # AdditiveSceneLoader, SpawnPoint, GameSettings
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
| `HealthBarTrailConfig.asset` | `HealthBarTrailConfig` | Hold, duración del recorte y color del rastro blancuzco de las barras de vida. |

## Flujo en runtime (Archangel)

```text
PlayerInputReader (-50)     → MoveInput, Attack, LockOn, Dodge, Heal (R / D-pad Up)
        ↓
PlayerLockOn (-40)          → Q / stick derecho: fija TargetTest; suelta al alejarse
PlayerMotor                 → Rigidbody + WASD relativo a cámara (strafe en lock; desliza en paredes; se para al morir)
PlayerDodge (+100 Fixed)    → esquive; inclinación procedural; bloquea motor/ataques solo durante el desplazamiento
PlayerAttack (+50)          → un click = un golpe; combo; hitbox por tiempo normalizado; lock de locomoción hasta movementUnlock
PlayerDeath                 → al 0 HP: archangel_die y el cuerpo se queda; no revive con cura
PlayerHitReact              → daño no letal: archangel_hit; bloquea locomoción hasta movementUnlockLeadMs antes del final
PlayerHealUse               → cargas de cura; R gasta 1 (40 HP) si falta vida; lock 0.5 s + burst teal
SwordHitbox                 → trigger en la espada; un impacto por swing; sangre en enemigo, chispas/polvo/rocas en pared
AnimationPreviewHotkeys     → teclas 0-9 (debug / preview de clips); ignoradas con el menú de pausa abierto
GamePause (-60)             → Escape / Start: pausa, mapa UI, cursor libre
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
EnemyHealthBarView          → barra roja superior + rastro blancuzco; visible si el objetivo está en rango de lock
PlayerHealthBarView         → barra roja esquina inferior izquierda + rastro blancuzco + contador de cargas
PauseMenuView               → Esc: Continuar / Configuración / Salir (resolución + rebinds)
```

**VFX**

```text
SoftParticleFactory         → billboards suaves (textura radial). Cura y pickup: additive teal.
                            → Golpe enemigo: sangre. Golpe pared: chispas + polvo + rocas. Dodge: polvo al pie.
                            → El suelo (normal.y alta) no emite impacto de pared.
```

**TargetTest**

```text
LockOnTarget                → marca el dummy como objetivo (Aim Height = punto de retícula)
Health                      → HP; al 0 se destruye (dummy) o se queda el cuerpo (jugador)
```

## Scripts principales

| Script | Carpeta | Responsabilidad |
|--------|---------|-----------------|
| `PlayerInputReader` | Player | Lee mapa **Player** del `.inputactions`; expone movimiento, ataque, lock-on, dodge y heal. |
| `PlayerMotor` | Player | Física de movimiento (`linearVelocity`), giro hacia la cámara o el lock, deslizamiento en paredes. Se detiene si `Health` llega a 0. |
| `PlayerDodge` | Player | Esquive: distancia/velocidad/cooldown; lean 20°; polvo al pie; con lock-on el yaw sigue al enemigo y la inclinación va al dodge. |
| `PlayerDeath` | Player | Escucha `Health.Died`, reproduce `archangel_die` y crea la barra de vida del jugador y el menú de pausa. |
| `PlayerHitReact` | Player | Escucha `Health.Damaged`, reproduce `archangel_hit` y bloquea movimiento/giro hasta `movementUnlockLeadMs` (ms) antes de que acabe el clip. |
| `PlayerHealUse` | Player | Cargas de cura. R / D-pad Up gasta 1 (40 HP) si falta vida y hay cargas; bloquea locomoción 0.5 s y emite un burst teal. |
| `MovementConfig` | Player | Velocidad y velocidad de giro (asset en `Data/`). |
| `AnimationPreviewHotkeys` | Player | Teclas 0-9 para probar clips; vuelve a idle con CrossFade (excepto `archangel_die` / `archangel_hit`). |
| `PlayerAttack` | Combat | Click → `archangel_attack00` / `archangel_attack01`; combo; hitbox normalizada; `movementUnlockNormalizedTime` suelta movimiento y giro; `CancelAttackForDodge`. |
| `SwordHitbox` | Combat | Cápsula trigger en la malla de la espada; un hit de daño por swing; sangre en enemigo; chispas/polvo/rocas en pared. |
| `CombatConfig` | Combat | Daño y ventana de hitbox (asset en `Data/`). |
| `Health` | Combat | Vida compartida. Dummy: `destroyOnDeath`. Jugador: 100 HP, no se destruye; `Heal` no revive. |
| `DamageZone` | Combat | Cuadrado rojo: 10 daño al entrar y cada segundo. Solo el jugador. Prefab `Prefabs/Items/DamagePad`. |
| `HealPickup` | Combat | Brillo verde azulado: suma 3 cargas, burst teal y desaparece (no cura al recoger). Prefab `Prefabs/Items/HealGlow`. |
| `PlayerLockOn` | Combat | Toggle de lock sobre `LockOnTarget`; rango y ruptura. |
| `LockOnConfig` | Combat | Distancias, suavizado y ancla vertical en pantalla (asset en `Data/`). |
| `LockOnTarget` | Combat | Punto de apuntado (`Aim Height`) para cámara y retícula. |
| `CameraInputReader` | Camera | Acción **Look**. |
| `ThirdPersonFollowCamera` | Camera | Posición/órbita; en lock coloca el objetivo a `ScreenAnchorNormalizedY`. |
| `ThirdPersonCameraConfig` | Camera | Distancia, sensibilidad, pitch (asset en `Data/`). |
| `TestFlyCamera` | Camera | Cámara libre de preview. Teclado/mouse directo. No usa el mapa Player del Input System. |
| `LockOnReticleView` | UI | Sigue `AimWorldPoint` en pantalla. |
| `HealthBarTrail` | UI | Rastro blancuzco de daño/cura; tiempos y color en `HealthBarTrailConfig`. |
| `HealthBarTrailConfig` | UI | Hold, recorte y color del rastro (asset en `Data/`). |
| `EnemyHealthBarView` | UI | Fill rojo del enemigo + rastro blanco; visible si el objetivo está en rango de lock. |
| `PlayerHealthBarView` | UI | Fill rojo del jugador + rastro blanco, ancla abajo-izquierda; contador de cargas encima. |
| `GamePause` | UI | Escape / Start: `timeScale` 0, mapa UI, cursor libre. |
| `PauseMenuView` | UI | Canvas de pausa: Continuar, Configuración (resolución y teclas) y Salir. |
| `SoftParticleFactory` | VFX | Bursts de billboard suave (cura, pickup, sangre, pared, dodge). |
| `GameSettings` | Systems | PlayerPrefs de resolución/fullscreen y overrides de Input System. |
| `AdditiveSceneLoader` | Systems | En bootstrap: aplica settings, carga PlayerSandbox, Level_Arena y BossSandbox, crea la pausa. |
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
| **Heal** | **R** / **D-pad Up** (gasta 1 carga, 40 HP; no hace nada con vida llena o 0 cargas) |
| **Pause** | **Escape** / **Start** (menú: Continuar, Configuración, Salir) |
| **Sprint** | Misma tecla **Shift** con interacción **Hold** (reservado; correr no implementado) |

**Dodge:** solo si el ataque ya desbloqueó movimiento (`movementUnlockNormalizedTime`). Sin WASD, esquiva hacia donde mira el modelo. Con WASD, hacia input relativo a cámara. El **desplazamiento** bloquea motor y ataques; la **vuelta de inclinación** puede durar más y no bloquea golpes.

**TestCamera:** no usa estas acciones. WASD / mouse / Q-E en el propio script. Play en **Open Map Workspace** o **Open Boss Workspace**; clic en Game.

**Pausa:** Escape (o Start en mando) abre el menú. Configuración guarda resolución, pantalla completa y rebinds de Move/Attack/LockOn/Dodge/Heal en PlayerPrefs. Escape en configuración vuelve al menú; en el menú raíz reanuda. Attack sale solo de la acción (el click izquierdo es el binding por defecto, reasignable).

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
| **Boss / Place Immortal Demonic In Sandbox** | Importa el GLB, prefab a 2× altura del Arcángel, instancia en BossSandbox. |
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
