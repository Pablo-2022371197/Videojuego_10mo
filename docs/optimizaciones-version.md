# Optimizaciones de esta versión (Volcán / URP)

Documento de referencia sobre cambios de **rendimiento**, **presupuesto GPU** y **micro-hitches** aplicados en el proyecto Unity 6.3 (URP Forward+, escena `Volcan`). Orientado a desarrollo y a validar en **player** (build), no solo en el Editor.

**Versión de presupuesto gráfico en guardado:** `GraphicsBudgetVersion = 4` (`settings.graphics.frameBudget` en PlayerPrefs).

---

## Resumen ejecutivo

| Área | Idea clave |
|------|------------|
| Visibilidad lejana | Far clip **3600 m** + niebla **0.0009** (rayos y cielo sin dibujar todo el mapa en sombras) |
| CPU / draw calls | **GPU Resident Drawer** (Instanced Drawing) + static batching off en Standalone |
| Calidad vs coste (Normal) | SSAO **media res**, SMAA, sombras sol **50 m / 1 cascada / soft Low**, sin sombras de luces extra por defecto |
| Luces | Culling runtime de ~52 point lights de lava lejos del jugador; **TopLight** del personaje ya no ilumina todo el cráter |
| Audio | Precarga del loop de combate para evitar tirón al armar chase del jefe |
| Gameplay / boss | FarAttack01: menos trabajo repetido en dirección y alcance horizontal |

**No incluido en esta pasada:** bake de GI, LOD Groups en kit BK, impostors, GPU occlusion culling en cámara, TAA.

---

## 1. Cámara, niebla y horizonte (presupuesto v3)

Objetivo: ver los rayos BK (~2,2–2,3 km) y el cielo sin volver a sombras a distancia infinita.

| Parámetro | Valor | Dónde |
|-----------|-------|--------|
| Far clip | **3600 m** | `GameSettings.GraphicsLockedFarClip`, aplicado en `GraphicsQualityApplier` / `PlayerCamera` |
| Niebla combate | **0.0009** (Exponential Squared) | `VolcanPlayerSpawn.ApplyCombatFog()` y escena `Volcan` |
| Color niebla | ~(0.22, 0.16, 0.14) | Mismo hook de combate |

Migración **v3** en `GameSettings.MigrateFrameBudget()`: actualiza far clip en PlayerPrefs para partidas existentes.

---

## 2. Pipeline URP PC (`PC_RPAsset` / `PC_Renderer`)

### 2.1 GPU Resident Drawer (GRD)

- `m_GPUResidentDrawerMode: 1` (Instanced Drawing) en [`Assets/Settings/PC_RPAsset.asset`](../Assets/Settings/PC_RPAsset.asset).
- Renderer **Forward+** (`m_RenderingMode: 2`) en [`Assets/Settings/PC_Renderer.asset`](../Assets/Settings/PC_Renderer.asset).
- Proyecto: variantes **BatchRendererGroup** conservadas para player; **static batching desactivado** en Standalone (GRD + static batch compiten).

En Frame Debugger (player), draws estáticos compatibles deberían aparecer como **Hybrid Batch Group**.

### 2.2 Texturas de pipeline

| Ajuste | Antes / problema | Ahora |
|--------|-------------------|--------|
| `m_RequireDepthTexture` | Necesario para SSAO | **On** |
| `m_RequireOpaqueTexture` | Copia de color cada frame | **Off** (nada en código usa `_CameraOpaqueTexture`) |
| `m_SmallMeshScreenPercentage` | 0 (no cull por tamaño en pantalla) | **0.75 %** (menos geometría insignificante a distancia con far clip alto) |

### 2.3 Sombras

| Parámetro | Valor |
|-----------|--------|
| Shadow distance | **50 m** (fijo en código, no configurable en menú) |
| Cascadas | **1** en asset y preset Normal |
| Resolución sol | 2048 |
| Soft shadows | **Low** en asset (`m_SoftShadowQuality: 1`); Normal las activa vía menú |
| Additional light shadows | **Off** por defecto en asset y presets; atlas **1024** si el usuario las enciende |

### 2.4 SSAO (renderer feature)

En `PC_Renderer`:

- **Downsample: 1** (mitad de resolución).
- **AfterOpaque: 1**.
- Intensidad **0.55** en asset; Baja / toggle off pone intensidad **0** sin desactivar la feature (`GraphicsQualityApplier`).

### 2.5 Post y cámara

- **Dithering** activo en `GraphicsQualityApplier.ApplyCameras` y en [`PlayerCamera.prefab`](../Assets/Prefabs/Player/PlayerCamera.prefab) (menos banding en niebla/cielo).
- Bloom de escena Volcán: threshold **0.9**, intensidad **0.75** en [`Volcano_PostProcess.asset`](../Assets/BK/PureNature_Volcano/Settings/Volcano_PostProcess.asset).

---

## 3. Presets gráficos y migración v4

Archivo principal: [`Assets/Scripts/Systems/GameSettings.cs`](../Assets/Scripts/Systems/GameSettings.cs).

### 3.1 Preset **Normal** (fábrica)

| Opción | Valor |
|--------|--------|
| Render scale | **1.0** |
| SSAO | **On** |
| Anti-aliasing | **SMAA** (2) |
| Sombras extra (puntuales) | **Off** |
| Cascadas | **1** |
| Soft shadows | **On** |
| Far clip / shadow distance | Bloqueados (3600 / 50) |

### 3.2 Preset **Baja**

| Opción | Valor |
|--------|--------|
| Render scale | **0.6** |
| SSAO | **Off** |
| AA | **Off** |
| Sombras extra | **Off** |
| Cascadas | **1** |
| Soft shadows | **Off** |

### 3.3 Migración v4 (jugadores con guardado antiguo)

Al detectar `frameBudget < 4`:

- **Extra shadows → off** para todos.
- Si no es preset Baja: SSAO on, SMAA, 1 cascada, soft on.
- Si es Baja: mantiene mínimos de Baja.

Textos actualizados en [`PauseMenuView.cs`](../Assets/Scripts/UI/PauseMenuView.cs) (tooltips de calidad, SSAO y sombras extra).

---

## 4. Iluminación y Forward+ (CPU/GPU luces)

### 4.1 `CharacterTopLight` (jugador)

**Antes:** luz **directional** naranja que teñía gran parte del cráter (coste Forward+ alto).

**Ahora:** **Spot** local (~10 m, ~24 cd, sin sombras), sin bounce. Archivo: [`CharacterTopLight.cs`](../Assets/Scripts/VFX/CharacterTopLight.cs).

### 4.2 `CombatPointLightBudget` (Volcán)

Nuevo sistema en [`CombatPointLightBudget.cs`](../Assets/Scripts/VFX/CombatPointLightBudget.cs), activado al cargar Volcán en [`VolcanPlayerSpawn`](../Assets/Scripts/Systems/VolcanPlayerSpawn.cs).

- Cada **0,25 s**, respecto al **jugador** (no la cámara).
- Apaga point lights decorativas de lava (intensity ≥ 500, range ≥ 60) a más de **42 m**; reencender bajo **36 m** (histéresis).
- **No** toca: `CharacterFillLight`, `CharacterTopLight`, luces bajo `LightningStrikeLight`, sol.

En spawn lejos de lava, es normal que casi todas estén apagadas; se encienden al acercarse.

---

## 5. Audio (tirón al empezar música de combate)

**Problema:** el primer `AudioSource.Play()` del loop *The Argent Conclave* decodificaba en el frame en que el jefe arma chase (`BossMotor.ArmChase` → `HurtMusic.PlayCombat()`).

**Solución:**

| Medida | Archivo |
|--------|---------|
| `SfxLibrary.PreloadCombatMusic()` → `LoadAudioData()` | [`SfxLibrary.cs`](../Assets/Scripts/Audio/SfxLibrary.cs) |
| Llamada en bootstrap | [`RuntimeContent.cs`](../Assets/Scripts/Systems/RuntimeContent.cs), [`CombatSfx.cs`](../Assets/Scripts/Audio/CombatSfx.cs), [`HurtMusic.cs`](../Assets/Scripts/Audio/HurtMusic.cs) |
| Precarga al entrar en Volcán | [`VolcanPlayerSpawn.cs`](../Assets/Scripts/Systems/VolcanPlayerSpawn.cs) |
| Import: `preloadAudioData: 1` | [`The Argent Conclave.mp3.meta`](../Assets/Audio/combat/The%20Argent%20Conclave.mp3.meta) |

Mismo patrón que los truenos (`PreloadThunder()`).

---

## 6. Boss – FarAttack01 (micro-optimización)

Archivos: [`BossAttack.cs`](../Assets/Scripts/Enemies/BossAttack.cs), [`BossMotor.cs`](../Assets/Scripts/Enemies/BossMotor.cs).

| Cambio | Beneficio |
|--------|-----------|
| `FarAttackMaxTravel` calculado **una vez** (estático) en lugar de `Tan(35°)` cada golpe | Menos trig en hot path |
| Rango Far con **sqrMagnitude** en `TryStartFarAttack` | Sin `sqrt` en el filtro |
| `TryGetFlatToPlayer` + `SnapYawToDirection` | Un solo `sqrt` y el mismo forward para yaw y arco |
| Raycast de suelo en aterrizaje | **Se mantiene** (gameplay correcto) |

---

## 7. Qué se dejó fuera a propósito

- **Bake** de lightmaps / Shadowmask masivo.
- **LOD Groups** / pipeline BK impostor en el volcán vivo.
- **GPU occlusion culling** en cámara con GRD (`m_GPUResidentDrawerEnableOcclusionCullingInCameras: 0`).
- **TAA**, más cascadas de sombra, subir shadow distance, MSAA + TAA apilados.
- Editar manualmente decenas de luces en el YAML de `Volcan.unity`.

---

## 8. Cómo comprobar en build

1. **Player development**, escena Volcán, preset **Normal**.
2. **Stats / Profiler:** al entrar no debería haber hitch grande al armar chase del jefe (música ya precargada).
3. **Frame Debugger:** draws de kit estático como Hybrid Batch Group cuando GRD aplica.
4. **Visual:** rayos en horizonte, SSAO en rocas cercanas, lava con bloom moderado, sin tinte global naranja del personaje.
5. **Luces:** contador de point lights activas baja lejos del jugador y sube al acercarse a pools de lava.

Pruebas de integración hechas en editor (MCP): presets v4, URP tras `ApplyGraphics(Normal)`, Play en Volcán (niebla, far clip, 3 rayos en clip, TopLight Spot, SSAO on/off Baja↔Normal).

---

## 9. Archivos tocados (índice)

### Código

- `Assets/Scripts/Systems/GameSettings.cs`
- `Assets/Scripts/Systems/GraphicsQualityApplier.cs`
- `Assets/Scripts/Systems/VolcanPlayerSpawn.cs`
- `Assets/Scripts/Systems/RuntimeContent.cs`
- `Assets/Scripts/UI/PauseMenuView.cs`
- `Assets/Scripts/VFX/CharacterTopLight.cs`
- `Assets/Scripts/VFX/CombatPointLightBudget.cs` (**nuevo**)
- `Assets/Scripts/Audio/SfxLibrary.cs`, `HurtMusic.cs`, `CombatSfx.cs`
- `Assets/Scripts/Enemies/BossAttack.cs`, `BossMotor.cs`

### Assets

- `Assets/Settings/PC_RPAsset.asset`
- `Assets/Settings/PC_Renderer.asset`
- `Assets/Prefabs/Player/PlayerCamera.prefab`
- `Assets/BK/PureNature_Volcano/Settings/Volcano_PostProcess.asset`
- `Assets/Audio/combat/The Argent Conclave.mp3.meta`
- Escena `Volcan` (niebla serializada, coherente con `ApplyCombatFog`)

### Documentación

- Este archivo: `docs/optimizaciones-version.md`

---

## 10. Presupuesto recomendado (recordatorio 60 FPS @ 1080p)

| Palanca | Recomendación |
|---------|----------------|
| Render scale | 1.0 Normal; 0.6–0.85 si aprieta |
| Sombras sol | 50 m, 1 cascada, 2048, soft Low |
| SSAO | On en Normal, half-res |
| AA | SMAA en Normal |
| Extra shadows | Off salvo shot concreto |
| Luces extra / objeto | 4 (URP); culler de lava en Volcán |
| Far clip | 3600 (fijo) |
| Niebla Volcán | ~0.0009 |
| Opaque texture | Off |
| Small mesh % | 0.75 |

Si en una futura pasada el tirón de audio persiste al cargar Volcán, siguiente palanca: repartir `LoadAudioData()` en 2–3 frames durante la pantalla de carga (`VolcanoLoadingScreen`).

---

*Última revisión del documento: alineado con `GraphicsBudgetVersion = 4` y la pasada gráfica + audio + FarAttack documentada en el repositorio.*