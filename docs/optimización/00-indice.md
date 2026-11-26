# Optimización y menú de gráficos — índice

Planeación para dejar el juego jugable a 60 FPS en una laptop con **iGPU**, y para que el jugador pueda ajustar gráficos desde el menú de **Configuración** que ya existe (commit `6d51ad5`).

Lee los archivos **en orden**. Cada uno asume el anterior.

| Orden | Archivo | Qué decide |
|------:|---------|------------|
| 00 | Este índice | Mapa de la carpeta y resultado esperado |
| 01 | [Objetivo y reglas](01-objetivo-y-reglas.md) | Meta de FPS, qué optimizar y qué no |
| 02 | [Estado actual](02-estado-actual.md) | Qué hay hoy en URP, Quality y el menú |
| 03 | [Presets de calidad](03-presets-de-calidad.md) | Bajo / Medio / Alto y cada slider |
| 04 | [Menú de gráficos](04-menu-de-graficos.md) | Cómo extender `GameSettings` y `PauseMenuView` |
| 05 | [Escena Volcán](05-escena-volcan.md) | Occlusion 5/1, far clip, LOD de cull, fog |
| 06 | [Pasos de implementación](06-pasos-de-implementacion.md) | Tickets en orden, un cambio por PR si se puede |
| 07 | [Verificación](07-verificacion.md) | Cómo medir que cada palanca funciona |

No es código todavía. Cuando se implemente, el dueño de UI/sistemas es el rol **jugador** (`PauseMenuView`, `GameSettings`); el mapa del volcán lo toca quien edite `Assets/Scenes/Volcan.unity`.

Documentación de apoyo (no sustituye esta carpeta):

- `unity-6-3-buenas-practicas.md` — rendimiento URP / iGPU
- `docs/guia-colaboracion.md` — quién edita qué
- `Assets/Scripts/README.md` — menú de pausa actual
