# Guía de colaboración — proyecto_10mo

Tres roles, tres dueños de archivos. El juego se arma en Play cargando las escenas **juntas**; en el día a día **nadie edita la escena de otro**.

Roles:

- **Jugador** — movimiento, combate, cámara, input del Arcángel.
- **Mapa** — suelo, props, colliders, spawns.
- **Jefes** — prefabs de boss, IA/ataques, arena de jefe.

## 1. Cómo está partido el proyecto

| Archivo | Dueño | Contenido |
|---------|--------|-----------|
| `Assets/Scenes/SampleScene.unity` | todos (casi no se toca) | Luz, Volume, `AdditiveSceneLoader` |
| `Assets/Scenes/PlayerSandbox.unity` | **jugador** | Instancia de Archangel + cámara |
| `Assets/Scenes/Level_Arena.unity` | **mapa** | Suelo, Cube, dummy, spawns, `DamagePad`, `HealGlow` |
| `Assets/Scenes/BossSandbox.unity` | **jefes** | Instancia de `ImmortalDemonic` (estático) |
| `Assets/Prefabs/Player/` | **jugador** | `Archangel.prefab`, `PlayerCamera.prefab` |
| `Assets/Prefabs/Enemies/` | **jefes** | `TargetDummy.prefab`, `ImmortalDemonic.prefab` |
| `Assets/Prefabs/Items/` | **mapa** | `DamagePad.prefab` (10 HP/s) y `HealGlow.prefab` (3 cargas de cura, se consume) |
| `Assets/Prefabs/TestCamera.prefab` | mapa y jefes | Cámara libre para revisar el nivel sin instanciar al jugador |
| `Assets/Scripts/Player/` | **jugador** | Motor, dodge, input, muerte |
| `Assets/Scripts/Camera/` | **jugador** (`ThirdPerson*`) / **compartido** (`TestFlyCamera`) | Órbita del jugador y cámara de preview |
| `Assets/Scripts/Enemies/` | **jefes** | Scripts de boss (cuando existan) |
| `Assets/Scripts/Systems/` | coordinado | Loader, `SpawnPoint`, `GameSettings` |
| `Assets/Scripts/UI/` | **jugador** | HUD y menú de pausa / configuración |
| `Assets/Scripts/VFX/` | **jugador** | Partículas de cura, golpe, dodge |

**Play siempre desde `SampleScene`.** El loader monta `PlayerSandbox` + `Level_Arena` + `BossSandbox`. El Arcángel se mueve a `Spawn_Player` si existe.

### Cámara de prueba (sin jugador)

Prefab: `Assets/Prefabs/TestCamera.prefab` (instancias en `Level_Arena` y `BossSandbox`). Script: `TestFlyCamera`.

Hay que estar en **Play** y **hacer clic en la ventana Game** (no en Scene).

| Input | Efecto |
|--------|--------|
| **Mouse** | Mirar (tras clic en Game) |
| **W / S** | Adelante / atrás **según la mirada**, incluida la altura (mirar al suelo + W = bajar) |
| **A / D** | Strafe horizontal |
| **E** o **Espacio** | Subir (eje Y mundo) |
| **Q** o **Ctrl** | Bajar (eje Y mundo; no hay tope de altura) |
| **Shift** | Más rápido |
| **Escape** | Suelta el cursor (solo TestCamera, sin Arcángel) |

Si también está el Arcángel (Play desde `SampleScene`), `TestCamera` se apaga sola para no pelear con la cámara del jugador. **Escape** abre el menú de pausa (Continuar / Configuración / Salir). Para usar TestCamera: **Open Map Workspace** o **Open Boss Workspace** y Play.

No copies el mapa a las otras escenas. El suelo vive **solo** en `Level_Arena`. Jugador y jefes lo **ven** en aditivo; no lo duplican.

## 2. Abrir tu espacio de trabajo

En el editor (no en Play):

| Quién | Menú | Qué ves |
|-------|------|---------|
| Jugador | **Tools → Scenes → Open Player Workspace** | Tu escena + mapa + luz (sin jefes) |
| Mapa | **Tools → Scenes → Open Map Workspace** | Solo `Level_Arena` |
| Jefes | **Tools → Scenes → Open Boss Workspace** | Tu escena + mapa + luz (sin jugador) |
| Integración | **Tools → Scenes → Open Collaborative Workspace** | Las cuatro |

También vale **doble clic** en `PlayerSandbox` o `BossSandbox`: el editor carga el mapa y la luz encima.

### Escena activa (importante)

En el Hierarchy hay **un bloque por escena**. El nombre en **negrita** es la escena **activa**:

- Los GameObject nuevos se crean **ahí**.
- **File → Save** guarda esa escena (y las sucias).

Antes de colocar algo, **clic en el nombre de TU escena**. Si el de jugador deja activa `Level_Arena` y arrastra un cubo, está editando el mapa.

## 3. Reglas para no pisarse

1. **Edita solo tus `.unity` y tus prefabs.** Si necesitas un cambio en otro rol, pide un PR o que lo haga el dueño.
2. **Prefabs, no instancias sueltas.** El jefe se construye en `Prefabs/Enemies/`. En `BossSandbox` solo hay **instancias**. El mapa coloca **empties** `SpawnPoint` (`Player` / `Boss`); no embebe el prefab del Arcángel en `Level_Arena`.
3. **Sin referencias entre escenas en el Inspector.** No arrastres `TargetTest` al campo de `PlayerLockOn`. El lock-on busca el `LockOnTarget` en runtime.
4. **Un archivo compartido = una persona a la vez** (o avisar en el chat del equipo):
   - `Assets/Input/InputSystem_Actions.inputactions`
   - `Assets/Data/*.asset`
   - `Assets/Settings/` (URP)
   - `Assets/Scenes/SampleScene.unity`
   - `Assets/Scripts/Combat/Health.cs`, `LockOnTarget.cs`
5. **No commitees** `Library/`, `Temp/`, `Logs/`, `obj/`, builds.
6. **Ramas cortas** (`player/dodge`, `level/props-arena`, `boss/fase-1`). Pull de `main` a menudo. PRs pequeños.
7. Unity **no mergea bien** dos cambios en el mismo `.unity` o `.prefab`. Si Git pide resolver una escena, **no lo improviséis**: una persona reabre Unity y reaplica el cambio.

## 4. Contratos entre roles

Así se conecta el trabajo sin abrir la escena ajena.

| Necesidad | Cómo |
|-----------|------|
| Dónde nace el jugador | `SpawnPoint` tipo **Player** en `Level_Arena` |
| Dónde nace el jefe | `SpawnPoint` tipo **Boss** en `Level_Arena`; el prefab vive en `Prefabs/Enemies/` y/o `BossSandbox` |
| El jugador puede fijar / dañar algo | En el prefab: `LockOnTarget` + `Health` (como `TargetDummy`) |
| El mapa no programa combate | Solo colliders, meshes, luces de entorno, spawns, `DamagePad` / `HealGlow` |
| Cura / daño de entorno | Prefabs en `Prefabs/Items/`; instancias en `Level_Arena` |
| Probar el juego entero | `SampleScene` → Play |

Scripts del jugador pueden usar `FindFirstObjectByType<LockOnTarget>()`; no `Find` de objetos que solo existen en otra escena guardada como referencia de Inspector.

## 5. Git (mínimo)

```text
1. git pull
2. Abrir Unity (deja que reimporte)
3. Trabajar solo en tus archivos
4. Guardar escenas (Ctrl+S) con TU escena activa
5. git status — revisa que no hay .unity de otro rol
6. commit + push
```

Si aparece `PlayerSandbox.unity` y `Level_Arena.unity` en **tu** commit y no eres dueño de las dos, **saca** la que no te toca del staging.

## 6. Problemas frecuentes

| Síntoma | Causa | Qué hacer |
|---------|--------|-----------|
| Dos Arcángeles en Play | `PlayerSandbox` cargada dos veces | Salir de Play. Abrir **solo** `SampleScene` y Play, o workspace (el loader ya no duplica si la escena está cargada). |
| Grid vacío al abrir Player/Boss | No se cargó el mapa aditivo | **Open Player/Boss Workspace**, o espera a que recompilen los scripts de Editor. |
| El suelo “desapareció” de tu escena | El mapa no se copia; está en `Level_Arena` | Es correcto. Ábrela en aditivo. |
| Lock-on no encuentra enemigo | Dummy no está en una escena cargada | En Play debe cargarse `Level_Arena`. Comprueba Build Settings. |
| Guardaste props en la escena del jugador | Escena activa incorrecta | Ctrl+Z si puedes; si no, borra el objeto de `PlayerSandbox` y créalo en `Level_Arena`. |
| TestCamera no se mueve | No es Play, Game view sin foco, o el jugador está cargado | **Open Map/Boss Workspace** → Play → clic en **Game**. WASD no funciona en la vista Scene. |

Build Settings debe listar, en este orden:

1. `SampleScene`
2. `PlayerSandbox`
3. `Level_Arena`
4. `BossSandbox`

## 7. Qué no hacer

- Tres personas en el mismo `.unity`.
- Meter el jefe “para probar” dentro de `PlayerSandbox` y guardar.
- Cambiar `CombatConfig` / hitbox a ojo sin hablar con quien midió los frames.
- Copiar el proyecto por Drive/Discord (rompe GUIDs y `Library`).
- **Tools → Scenes → Extract Prefabs And Split SampleScene** en el día a día (solo si hay que repetir el split inicial).

## 8. Más detalle técnico

Scripts, input y combate: [`Assets/Scripts/README.md`](../Assets/Scripts/README.md).  
Estilo y rendimiento Unity 6.3: [`unity-6-3-buenas-practicas.md`](../unity-6-3-buenas-practicas.md).
