# 04 — Menú de gráficos

Anterior: [03 Presets](03-presets-de-calidad.md) · Siguiente: [05 Escena Volcán](05-escena-volcan.md)

Extiende lo que ya hay; no reescribe el menú de pausa.

## Archivos a tocar

| Archivo | Cambio |
|---------|--------|
| `Assets/Scripts/Systems/GameSettings.cs` | Claves PlayerPrefs de gráficos + `ApplyGraphics()` |
| Nuevo `Assets/Scripts/Systems/GraphicsQualityApplier.cs` | Lee prefs, escribe URP + cámara; restaura en Editor |
| `Assets/Scripts/UI/PauseMenuView.cs` | Sección “Gráficos” encima de Controles |
| `Assets/Scripts/Systems/AdditiveSceneLoader.cs` / `GamePause` | `ApplyOnStartup` ya cubre display; debe llamar también gráficos |
| `Assets/Scripts/README.md` | Una línea: Configuración ahora incluye gráficos |

Dueño: rol **jugador** (UI + Systems coordinado).

## PlayerPrefs (mismo estilo que el commit 6d51ad5)

Prefijo `settings.graphics.`

| Clave | Tipo | Default |
|-------|------|---------|
| `settings.graphics.preset` | int | 1 (Medio) |
| `settings.graphics.renderScale` | float | 0.85 |
| `settings.graphics.shadowDistance` | float | 40 |
| `settings.graphics.antiAliasing` | int | 1 (FXAA) |
| `settings.graphics.farClip` | float | 600 |
| `settings.graphics.additionalLightShadows` | int | 0 |
| `settings.graphics.ssao` | int | 0 |

Resolución y fullscreen **no se mueven** de `settings.display.*`.

`ApplyOnStartup()` queda:

1. Load binding overrides (igual)
2. Apply display si hay width/height (igual)
3. **Apply graphics** (nuevo)

## UI en `PauseMenuView`

El panel de settings se queda en runtime (sin prefab), como ahora.

Orden visual:

1. Título Configuración
2. **Gráficos** (nuevo)
   - Dropdown Calidad
   - Slider Escala de render + valor en %
   - Slider Distancia de sombras + valor en m
   - Dropdown Suavizado (Off / FXAA / SMAA)
   - Slider Distancia de dibujado + valor en m
   - Toggle Sombras de luces extra
   - Toggle SSAO
   - Botón **Aplicar gráficos** (o el mismo “Aplicar” que resolución, si se unifica)
3. Resolución + fullscreen + Aplicar resolución (existente)
4. Controles (existente)
5. Volver

El panel actual es 560×760 y se va a quedar corto. Envolver el contenido de `_settingsPanel` en un `ScrollRect` (viewport + content) para que Controles no se salga de pantalla.

Al cambiar el dropdown Calidad → se rellenan sliders/toggles con la tabla del 03. Al mover un slider → Calidad = Personalizado.

## Aplicador (contrato)

`GraphicsQualityApplier.Apply(GraphicsSettingsState state)`:

1. `var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset`
2. Si es null, log y return
3. `urp.renderScale = state.RenderScale`
4. `urp.shadowDistance = state.ShadowDistance`
5. `urp.shadowCascadeCount` según preset (1 en Bajo, 2 en Medio/Alto; en Personalizado no bajar de 1 ni subir de 2)
6. `urp.supportsAdditionalLightShadows = state.AdditionalLightShadows`
7. Cámara: buscar `Camera.main` o la que tenga `UniversalAdditionalCameraData` y `renderPostProcessing`
   - `camera.farClipPlane = state.FarClip`
   - `additional.antialiasing` = None / FastApproximateAntialiasing / SubpixelMorphologicalAntiAliasing
8. SSAO: localizar la feature en el renderer activo y `SetActive(state.Ssao)`

La cámara del jugador es `PlayerCamera` (tag MainCamera). Si se abre el volcán solo, hay que aplicar también a su Main Camera.

## Trampa del Editor

Cachear en `PlayModeStateChange.ExitingPlayMode` (script en `Assets/Scripts/Editor/`) los valores originales del URP y de SSAO, y restaurarlos. Si no, `PC_RPAsset.asset` se sube sucio en cada Play.

En **build** no hace falta restaurar: el asset embebido no se escribe a disco.

## Qué no va en el menú (v1)

- Cascadas (van atadas al preset)
- Resolución del shadow map (2048 / 1024)
- GPU Resident Drawer
- Bloom
- VSync
- Iluminación extra de FX / rayos (solo el trazo emisivo en v1; spec en [05](05-escena-volcan.md), ticket D5)

Esos se pueden añadir en una v2 si 07 demuestra que hacen falta.
