# 03 — Presets de calidad

Anterior: [02 Estado actual](02-estado-actual.md) · Siguiente: [04 Menú de gráficos](04-menu-de-graficos.md)

El menú ofrece un dropdown **Calidad** (Bajo / Medio / Alto / Personalizado) y sliders que el preset rellena. Si el jugador mueve un slider, el dropdown pasa a **Personalizado**.

Valores = **metros** (sombras, far clip) o **fracción** (render scale). Son el punto de partida; 07 los ajusta con el Profiler.

## Tabla maestra

| Palanca | Control en menú | Bajo | Medio | Alto | Dónde se aplica en runtime |
|---------|-----------------|------|-------|------|------------------------------|
| Escala de render | Slider 60–100 % | 70 % | 85 % | 100 % | `UniversalRenderPipelineAsset.renderScale` |
| Distancia de sombras | Slider 20–80 m | 25 | 40 | 50 | `urp.shadowDistance` |
| Cascadas de sombra | no en menú (va con el preset) | 1 | 2 | 2 | `urp.shadowCascadeCount` |
| Soft shadows | no en menú | off | Low | Low | `urp.supportsSoftShadows` / calidad |
| Sombras de luces extra | Toggle | off | off | off | `urp.supportsAdditionalLightShadows` — **siempre off** en iGPU salvo que 07 diga lo contrario |
| Suavizado de bordes | Dropdown: Off / FXAA / SMAA | Off | FXAA | SMAA | `UniversalAdditionalCameraData.antialiasing` en la cámara del jugador |
| SSAO | Toggle | off | off | off (o on si Alto aguanta) | Renderer Feature `ScreenSpaceAmbientOcclusion.SetActive` |
| Distancia de dibujado | Slider 300–1000 m | 400 | 600 | 800 | `Camera.farClipPlane` de la cámara de juego |
| Bloom | no en menú | on suave | on | on | se deja el Volume del mapa |
| Iluminación de FX (rayos) | no en v1 | off | off | off | ver [05](05-escena-volcan.md); toggle futuro, no implementar ahora |

**Resolución de pantalla y fullscreen** ya existen. No se mezclan con render scale:

- **Resolución** = tamaño de la ventana / monitor (`Screen.SetResolution`).
- **Escala de render** = fracción interna de ese tamaño. 85 % a 1920×1080 dibuja ~1632×918 y lo escala. Es la palanca más barata de FPS.

## Por qué estos números

- **Sombras extra off en los tres presets.** El warning del atlas (“6 shadow maps in 2048”) sale de luces puntuales con sombra. Una direccional basta.
- **SSAO off por defecto.** Está a resolución completa en `PC_Renderer`. Encenderlo solo en Alto, y solo si el Profiler en iGPU lo aguanta.
- **Cascadas 4 → 1 o 2.** Cada cascada es otro pase de sombras. En Bajo, 1; en Medio/Alto, 2.
- **Far clip ≤ 800, nunca 10000.** El fog del volcán tapa a ~300 m. 400–600 es el rango útil.
- **AA en cámara, no MSAA.** MSAA 2x/4x en URP cuesta mucho fillrate. FXAA/SMAA es un pase barato sobre la imagen.

## Preset “Bajo” ≈ Mobile actual

No hace falta `QualitySettings.SetQualityLevel("Mobile")` para el slider fino. Cambiar de nivel swapearía el pipeline entero (Forward vs Forward+, Resident Drawer, SSAO). Eso pelea con los sliders.

Flujo elegido:

1. El juego se queda en el Quality **PC** (o el que esté activo) y **un** URP Asset.
2. Al arrancar y al pulsar Aplicar, un `GraphicsQualityApplier` escribe las propiedades de la tabla sobre ese asset y sobre la cámara.
3. Los valores de fábrica del asset se cachean y se restauran al salir de Play en el Editor.

Si más adelante se quiere un Quality Level “Low iGPU” de verdad (para builds), se duplica `Mobile_RPAsset` con nombre claro. No es el primer ticket.

## Qué ve el jugador (copy del menú)

| Etiqueta | Ayuda corta |
|----------|-------------|
| Calidad | Bajo / Medio / Alto / Personalizado |
| Escala de render | Baja este valor si va lento. No cambia el tamaño de la ventana. |
| Distancia de sombras | Hasta dónde se proyectan sombras del sol. |
| Suavizado | Suaviza dientes de sierra. FXAA es más barato. |
| Distancia de dibujado | Qué tan lejos se dibuja el mundo. |
| Sombras de luces extra | Apagado recomendado. |
| SSAO | Oscurece rincones. Muy caro; mejor off. |
