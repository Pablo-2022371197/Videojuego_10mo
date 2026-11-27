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
│   ├── Enemies/              # TargetDummy.prefab, ImmortalDemonic.prefab, BossChasePad (escena)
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
├── personajes/jefe/          # GLB, ImmortalDemonic.controller (Idle/Walk + CloseAttack01/02/03 + FarAttack01), cuello
└── Scripts/
    ├── Player/               # Input, movimiento, dodge, muerte, preview de animaciones
    ├── Combat/               # Ataque, hitbox, vida, lock-on, zona de daño, pickup de cura, overlay debug
    ├── Camera/               # Órbita del jugador + TestFlyCamera (preview mapa/jefes)
    ├── UI/                   # Retícula, barras de vida, menú de pausa / configuración
    ├── VFX/                  # SoftParticleFactory (bursts de cura, sangre, pared, dodge)
    ├── Enemies/              # BossAttack, BossMotor, BossChasePad, BossCombatConfig
    ├── Systems/              # AdditiveSceneLoader, SpawnPoint, GameSettings, gráficos URP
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
| `LockOnConfig.asset` | `LockOnConfig` | Rango de lock (15 m), barra de jefe (20 m), flick de cambio, barra overhead (5 m, fade) y ancla de cámara (`ScreenAnchorNormalizedY`). |
| `CombatConfig.asset` | `CombatConfig` | Daño y ventana de hitbox del Arcángel en tiempo **normalizado del clip**. No retocar a ojo: están medidas contra su animación. |
| `BossCombatConfig.asset` | `BossCombatConfig` | CloseAttack01/02/03 y FarAttack01 (valores del Inspector), despegue y hang en el aire de Close03/Far01 y banda de locomoción. |
| `HealthBarTrailConfig.asset` | `HealthBarTrailConfig` | Hold, duración del recorte y color del rastro blancuzco de las barras de vida. |

## Flujo en runtime (Archangel)

```text
PlayerInputReader (-50)     → MoveInput, Attack, LockOn, Dodge, Heal (R / D-pad Up)
        ↓
PlayerLockOn (-40)          → Q fija el LockOnTarget más cercano; con lock, Look cambia de objetivo (prioriza al cercano); suelta al alejarse
PlayerMotor                 → Rigidbody + WASD relativo a cámara (strafe en lock; desliza en paredes; se para al morir)
PlayerDodge (+100 Fixed)    → esquive; inclinación procedural; bloquea motor/ataques solo durante el desplazamiento
PlayerAttack (+50)          → un click = un golpe; combo; hitbox por tiempo normalizado; lock de locomoción hasta movementUnlock
PlayerDeath                 → al 0 HP: archangel_die y el cuerpo se queda; no revive con cura
PlayerHitReact              → daño no letal: archangel_hit; bloquea locomoción hasta movementUnlockLeadMs antes del final
PlayerHealUse               → cargas de cura; R gasta 1 (40 HP) si falta vida; lock 0.5 s + burst teal
SwordHitbox                 → trigger en la espada; un impacto por swing; sangre en enemigo, chispas/polvo/rocas en pared
CombatDebugDrawer           → F3 / Configuración: alambre blanco del cuerpo y rojo de daño (solo con la hitbox activa)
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
EnemyHealthBarView          → barra de jefe arriba-centro; se despliega al entrar a 20 m (el lock sigue a 15 m)
OverheadHealthBarView       → barra pequeña sobre la cabeza de enemigos no-jefe; 5 m o fijado; fade in/out
PlayerHealthBarView         → barra roja esquina inferior izquierda + rastro blancuzco + contador de cargas
PauseMenuView               → Esc: Continuar / Configuración / Salir (resolución, calidad gráfica, rebinds, hitboxes, velocidad)
CombatDebugDrawer           → etiqueta HITBOX DEBUG arriba-derecha cuando el overlay está on
```

**VFX**

```text
SoftParticleFactory         → billboards suaves (textura radial). Cura y pickup: additive teal.
                            → Golpe enemigo: sangre. Golpe pared: chispas + polvo + rocas. Dodge: polvo al pie.
                            → El suelo (normal.y alta) no emite impacto de pared.
```

**TargetTest / ImmortalDemonic**

```text
LockOnTarget                → marca dummy o jefe como objetivo (Aim Height = punto de retícula)
Health                      → HP; al 0 se destruye dummy y jefe; el cuerpo del jugador se queda
BossAttack                  → close attacks en rango; FarAttack01 solo con chase (4–10 m, arco 5 m / −35°);
                            → CloseAttack03 sube 4 m y slamea en HitboxStart; recoil visual al daño.
BossMotor                   → yaw al jugador siempre; Volcán arma chase a 20 m; sandbox solo al pisar el pad. Y de terreno.
BossChasePad                → cubo 1.6 m a 2.2 m delante del jefe (sandbox); pisarlo arma el chase y apaga el pad.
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
| `SwordHitbox` | Combat | Caja trigger en el hueso de la hoja del jugador (AABB +20% de largo, ancho ×2). Cápsula en `Bone_Weapon_L/R` del jefe. Un hit de daño por swing; el jefe solo daña al jugador. |
| `DamageHitbox` | Combat | Marcador en el collider de daño; el overlay de debug lo pinta en rojo si está activo. |
| `CombatDebugDrawer` | Combat | Overlay de hitboxes (F3 / Configuración): cuerpo en blanco, daño en rojo. |
| `CombatConfig` | Combat | Daño y ventana de hitbox (asset en `Data/`). Attack01 dura tres frames más que el fin del asset. |
| `Health` | Combat | Vida compartida. Dummy y jefe: `destroyOnDeath`. Jugador: 100 HP, no se destruye; `Heal` no revive. Jefe: 300 HP. |
| `DamageZone` | Combat | Cuadrado rojo: 10 daño al entrar y cada segundo. Solo el jugador. Prefab `Prefabs/Items/DamagePad`. |
| `HealPickup` | Combat | Brillo verde azulado: suma 3 cargas, burst teal y desaparece (no cura al recoger). Prefab `Prefabs/Items/HealGlow`. |
| `PlayerLockOn` | Combat | Q fija el más cercano. Con lock, un gesto de Look cambia de objetivo: el cercano pesa más; el lejano alineado pide más flick. |
| `LockOnConfig` | Combat | Lock 15 m, barra de jefe 20 m, flick de cambio, barra overhead (5 m, fade) (asset en `Data/`). |
| `LockOnTarget` | Combat | Punto de apuntado (`Aim Height`) para cámara y retícula. |
| `CameraInputReader` | Camera | Acción **Look**. |
| `ThirdPersonFollowCamera` | Camera | Posición/órbita; en lock coloca el objetivo a `ScreenAnchorNormalizedY`. `AddShake` para el slam del jefe. |
| `ThirdPersonCameraConfig` | Camera | Distancia, sensibilidad, pitch (asset en `Data/`). |
| `TestFlyCamera` | Camera | Cámara libre de preview. Teclado/mouse directo. No usa el mapa Player del Input System. |
| `LockOnReticleView` | UI | Sigue `AimWorldPoint` en pantalla. |
| `HealthBarTrail` | UI | Rastro blancuzco de daño/cura; tiempos y color en `HealthBarTrailConfig`. |
| `HealthBarTrailConfig` | UI | Hold, recorte y color del rastro (asset en `Data/`). |
| `EnemyHealthBarView` | UI | Barra de jefe arriba; unfold centro→lados al entrar a 20 m. El lock-on sigue a 15 m. |
| `OverheadHealthBarView` | UI | Barra sobre la cabeza de no-jefes; visible a 5 m o si está fijado; fade in/out. |
| `PlayerHealthBarView` | UI | Fill rojo del jugador + rastro blanco, ancla abajo-izquierda; contador de cargas encima. |
| `GamePause` | UI | Escape / Start: `timeScale` 0, mapa UI, cursor libre. Se crea al cargar cualquier escena (Volcán incluido). Al reanudar usa la velocidad de debug. |
| `PauseMenuView` | UI | Canvas de pausa: Continuar, Configuración (resolución, calidad gráfica Normal/Baja/Personalizado, avanzadas con tooltips, teclas, hitboxes y velocidad x0.25–x1) y Salir. |
| `SoftParticleFactory` | VFX | Bursts de billboard suave (cura, pickup, sangre, pared, dodge). |
| `GameSettings` | Systems | PlayerPrefs de resolución/fullscreen, gráficos URP (`settings.graphics.*`), overlay de hitboxes, velocidad de debug y overrides de Input System. |
| `GraphicsQualityApplier` | Systems | Escribe render scale, AA y SSAO (Intensity 0 = off, sin apagar la feature) sobre el URP activo. Far clip fijo a 10000. Sombras dinámicas fijas a 50 m al frente. |
| `SsaoWarmupOverlay` | Systems | Al iniciar o al cambiar SSAO cubre el 3D de negro ~1.5 s (no el HUD ni el menú de pausa) por el historial del pass. |
| `LightningStrikeLight` | VFX | Sigue la partícula del rayo con una Point Light real. Sombras duras a resolución baja solo si el destello está visible a ≤50 m. |
| `AdditiveSceneLoader` | Systems | En bootstrap: aplica settings, carga PlayerSandbox, Level_Arena y BossSandbox, crea la pausa y el overlay de debug. |
| `SpawnPoint` | Systems | Empty de mapa (`Player` / `Boss`) para colocar entidades sin editar sus prefabs. |
| `BossCombatConfig` | Enemies | CloseAttack01/02/03, FarAttack01, despegue y hang en el aire de Close03/Far01 y rangos/velocidades de chase (asset en `Data/`). |
| `BossAttack` | Enemies | Close en rango; FarAttack01 con chase; slam de CloseAttack03; inclinación de CloseAttack02/FarAttack01; recoil al daño. |
| `BossMotor` | Enemies | Rigidbody kinematic. Yaw al jugador. Volcán: chase a 20 m. Sandbox: solo el pad. Y de terreno. Lean 20° en WalkForward. |
| `BossChasePad` | Enemies | Trigger delante del jefe (sandbox). Una pisada arma el chase y apaga el pad. |

## Input (acciones relevantes)

Definidas en [`Assets/Input/InputSystem_Actions.inputactions`](../Input/InputSystem_Actions.inputactions):

| Acción | Uso por defecto |
|--------|------------------|
| **Move** | WASD / stick izquierdo |
| **Look** | Órbita de cámara (sin lock). Con lock: flick para cambiar de objetivo. |
| **Attack** | Click izquierdo (golpes) |
| **LockOn** | Q / click stick derecho (fijar / soltar). Con lock, un gesto de Look cambia de objetivo. |
| **Dodge** | **Shift** (toque) / **B** (mando, `buttonEast`) |
| **Heal** | **R** / **D-pad Up** (gasta 1 carga, 40 HP; no hace nada con vida llena o 0 cargas) |
| **Pause** | **Escape** / **Start** (menú: Continuar, Configuración, Salir) |
| **Sprint** | Misma tecla **Shift** con interacción **Hold** (reservado; correr no implementado) |
| **F3** (debug, no es acción) | Enciende/apaga el overlay de hitboxes. También hay un toggle en Configuración → Depuración. Se guarda en PlayerPrefs. |
| **Ctrl+Alt+S** (menú, oculto) | Desde MainMenu carga el sandbox (`SampleScene` → PlayerSandbox + arena + jefe). |

**Dodge:** solo si el ataque ya desbloqueó movimiento (`movementUnlockNormalizedTime`). Sin WASD, esquiva hacia donde mira el modelo. Con WASD, hacia input relativo a cámara. El **desplazamiento** bloquea motor y ataques; la **vuelta de inclinación** puede durar más y no bloquea golpes.

**TestCamera:** no usa estas acciones. WASD / mouse / Q-E en el propio script. Play en **Open Map Workspace** o **Open Boss Workspace**; clic en Game.

**Pausa:** Escape (o Start en mando) abre el menú, también al jugar `Volcan.unity` a solas. Configuración guarda resolución, pantalla completa, **calidad gráfica** (Normal / Baja / Personalizado; Opciones avanzadas con sliders en vivo y tooltips al hover; la distancia de dibujado cubre todo el mapa y las sombras dinámicas cubren 50 m al frente, ambos fijos), overlay de hitboxes, velocidad de debug (x0.25–x1) y rebinds de Move/Attack/LockOn/Dodge/Heal en PlayerPrefs. Escape en avanzadas vuelve a Configuración; en Configuración vuelve al menú; en la raíz reanuda. Attack sale solo de la acción (el click izquierdo es el binding por defecto, reasignable).

**Hitboxes (debug):** F3 o Configuración → Mostrar hitboxes. Cuerpo de entidades con `Health` en alambre blanco (vértices con cruz); hitbox de daño en rojo solo mientras está activa (ventana del golpe). No usa el botón Gizmos de Game view. F3 se ignora durante un rebind. En Depuración, **Velocidad** (x0.25 a x1, pasos de 0.25) ralentiza el juego al Continuar para ver la ventana del golpe.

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
| **Boss / Place Immortal Demonic In Sandbox** | Importa el GLB, prefab a 1.6× altura del Arcángel, instancia en BossSandbox (conserva pose si ya hay uno). |
| **Boss / Rebuild Animator Controller** | Regenera `ImmortalDemonic.controller` (Idle Stand Work, WalkBack, WalkForward, CloseAttack01/02/03, FarAttack01). Conserva el GUID del asset. |
| **Boss / Wire Animator And Combat** | Controller, motor, Rigidbody, combate y pad de chase. No mueve la instancia del jefe. |
| **Scenes / Open Collaborative Workspace** | Abre las cuatro escenas (aditivo). |
| **Scenes / Open Player Workspace** | PlayerSandbox + mapa + luz (sin jefes). |
| **Scenes / Open Boss Workspace** | BossSandbox + mapa + luz (sin jugador). |
| **Scenes / Open Map Workspace** | Solo Level_Arena. |
| **Scenes / Extract Prefabs And Split SampleScene** | Extrae prefabs y vuelve a partir SampleScene (no usar en el día a día). |

## Comentarios en el código

Cada script de `Assets/Scripts/` documenta la **clase** y **cada función** con `/// <summary>`. En Visual Studio / Rider / Cursor, pon el cursor sobre un método para ver qué hace.

## Convenciones

- Input de juego en **acciones**, no teclas hardcodeadas (salvo preview 0-9, overlay F3 y `TestFlyCamera`).
- **Leer** input en `Update`, **aplicar** física en `FixedUpdate`.
- Transiciones de animación con **CrossFade** (~0.15 s) cuando sea posible.
- Datos tunables en **ScriptableObject** bajo `Assets/Data/`. Las clases `*Config.cs` se quedan junto al sistema.
- `Assets/UI` (arte) ≠ `Scripts/UI` (código).
- Hitbox de espada en **tiempo normalizado del clip** (sigue el recorte Start/End del FBX), no en segundos de reloj.
- Jugador y dummy viven en **prefabs**; las escenas solo instancian. No referenciar objetos de otra escena en el Inspector.

Colaboración entre roles: [`docs/guia-colaboracion.md`](../../docs/guia-colaboracion.md).  
Rendimiento y estilo: [`unity-6-3-buenas-practicas.md`](../../unity-6-3-buenas-practicas.md) en la raíz del repo.
