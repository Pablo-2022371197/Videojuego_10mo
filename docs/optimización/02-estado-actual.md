# 02 — Estado actual

Anterior: [01 Objetivo](01-objetivo-y-reglas.md) · Siguiente: [03 Presets](03-presets-de-calidad.md)

## Menú de configuración (ya existe)

Commit `6d51ad5c1597adf81a129a9bc470da47640fbfe1` — *Añadir partículas de feedback y menú de pausa (resolución y controles)*.

| Pieza | Archivo | Hoy hace |
|-------|---------|----------|
| Persistencia | `Assets/Scripts/Systems/GameSettings.cs` | Resolución, fullscreen, rebinds en PlayerPrefs (`settings.display.*`, `settings.input.bindings`) |
| Arranque | `AdditiveSceneLoader.Awake` y `GamePause.Awake` | `GameSettings.ApplyOnStartup()` |
| UI | `Assets/Scripts/UI/PauseMenuView.cs` | Dropdown de resolución, toggle pantalla completa, botón **Aplicar resolución**, rebinds |
| Pausa | `Assets/Scripts/UI/GamePause.cs` | Escape / Start, timeScale 0, canvas runtime |

No hay sliders de render scale, sombras, MSAA, SSAO ni far clip. El panel de settings mide 560×760; al añadir gráficos hará falta scroll.

## Quality Settings de Unity

`ProjectSettings/QualitySettings.asset`, nivel activo **PC** (`m_CurrentQuality: 1`).

| Nivel | URP Asset | Idea |
|-------|-----------|------|
| Mobile | `Assets/Settings/Mobile_RPAsset.asset` | Ya es el perfil “barato” |
| PC | `Assets/Settings/PC_RPAsset.asset` | Perfil caro; es el que corre ahora |

`QualitySettings.shadowDistance = 40` en ambos **no se usa** con URP.

## URP que sí manda (PC, activo)

`Assets/Settings/PC_RPAsset.asset` + `Assets/Settings/PC_Renderer.asset`

| Ajuste | Valor actual | Coste en iGPU |
|--------|--------------|----------------|
| Render Scale | 1.0 | Alto: un píxel de pantalla = un píxel de GPU |
| MSAA | 1 (off) | Bien |
| Sombras luz principal | 2048, **4 cascadas**, distancia **50** | Alto |
| Soft Shadows | High | Alto |
| Additional Lights | 4 por objeto, **Cast Shadows on**, atlas 2048 | Alto (ya hubo warning de atlas) |
| Depth + Opaque Texture | on | Alto; alimentan SSAO |
| SSAO | **activo, sin downsample** | Muy alto (pase de pantalla completa) |
| GPU Resident Drawer | Instanced Drawing | Medir; exige Forward+ |
| Bloom / color / viñeta | Volume del volcán | Aceptable si Bloom se queda suave |

`Mobile_RPAsset` ya trae lo que queremos como **Bajo**: scale 0.8, 1 cascada, sin sombras de luces extra, sin soft shadows, sin SSAO, sin depth/opaque.

No hace falta inventar un pipeline nuevo: el menú puede **empujar el URP activo** hacia esos números, o cambiar `QualitySettings.SetQualityLevel` entre Mobile y PC. La opción recomendada está en el archivo 03 (presets + sliders sobre un solo URP, para no pelear Forward vs Forward+).

## Cámaras

| Cámara | Far clip | Occlusion | AA |
|--------|----------|-----------|-----|
| `PlayerCamera.prefab` | **1000** | on | `m_Antialiasing: 0` (ninguno) |
| Main Camera del volcán | **10000** | on | — |
| Fog del volcán | acaba ~300 | — | — |

Jugar el volcán con far 10000 dibuja kilómetros que el fog ya tapó.

## Occlusion y LOD

- Bake **5 / 1** en `Assets/Scenes/Volcan/OcclusionCullingData.asset` (~138 MB). Gitignorado el `.asset`; el `.meta` sí se versiona.
- No hay `LODGroup` en el pack del volcán.
- Terrain tiene LOD de heightmap propio.

## Código de gameplay

No hay object pooling. `HealPickup` y enemigos con `Health` hacen `Destroy`. No es el primer cuello del volcán; se deja para después del render.
