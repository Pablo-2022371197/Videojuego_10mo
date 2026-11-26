# 06 — Pasos de implementación

Anterior: [05 Volcán](05-escena-volcan.md) · Siguiente: [07 Verificación](07-verificacion.md)

Cada paso se puede mergear solo. No mezclar menú + LOD + luces en un solo PR si se puede evitar.

## Fase A — Mapa (se ve el ahorro sin menú)

| # | Ticket | Hecho cuando |
|---|---------|--------------|
| A1 | Far clip 600 en Main Camera de `Volcan.unity` y default 600 en `PlayerCamera` | Game View del volcán no dibuja el horizonte a 10 km |
| A2 | Luces extra del volcán sin Cast Shadows | Desaparece el warning del atlas al orbitar la lava |
| A3 | `Tools → Volcán → Add Cull LOD To Selection` + pasada a props chicos | Props lejanos desaparecen; el cono del volcán sigue |
| A4 | Confirmar bake 5/1 enlazado (`m_OcclusionCullingData` + archivo local) | Visualization muestra celdas; no rehornear |

## Fase B — Datos y aplicador

| # | Ticket | Hecho cuando |
|---|---------|--------------|
| B1 | Extender `GameSettings` con claves `settings.graphics.*` y struct de estado | Prefs redondas en un Play |
| B2 | `GraphicsQualityApplier` escribe URP + cámara + SSAO | Cambiar `renderScale` a 0.7 en código se ve más pixelado |
| B3 | Editor: restaurar URP al salir de Play | `git status` no ensucia `PC_RPAsset.asset` tras un Play |
| B4 | `ApplyOnStartup` llama gráficos después de display | Un build arranca ya en Medio |

## Fase C — Menú

| # | Ticket | Hecho cuando |
|---|---------|--------------|
| C1 | ScrollRect en el panel de Configuración | Controles no se salen |
| C2 | Sección Gráficos: preset + sliders + toggles según tabla del 03 | Bajo/Medio/Alto rellenan controles |
| C3 | Slider → preset Personalizado | Mover escala no deja “Medio” mentiroso |
| C4 | Aplicar gráficos en pausa (timeScale 0) y que se vea al reanudar | No hace falta salir a menú principal |
| C5 | README de scripts + una línea en `guia-colaboracion.md` si aplica | El equipo sabe dónde está |

## Fase D — Solo si 07 lo pide

| # | Ticket | Cuándo |
|---|---------|--------|
| D1 | Quality Level “Low” duplicando Mobile_RPAsset | El swap de pipeline entero gana más que los sliders |
| D2 | Pool de `HealGlow` / VFX | Profiler → GC Alloc por frame en combate, no en el paisaje |
| D3 | Bajar shadow map principal 2048 → 1024 en Bajo | GPU de Shadows sigue alta con distancia 25 |
| D4 | GPU Resident Drawer occlusion in cameras | Resident Drawer on y CPU de culling sigue alto |
| D5 | Iluminación extra de rayos/FX (punto que ilumina el suelo) | Solo cuando se pida; spec en [05](05-escena-volcan.md). v1 deja solo el trazo emisivo |

## Dependencias

```text
A1, A2          independientes
A3              después de A1 (si no, el LOD se evalúa a 10 km)
A4              independiente (ya hecho en local)
B1 → B2 → B3 → B4
C1 se puede paralelo a B
C2–C4 necesitan B2
C5 al final de C
D*              nunca antes de medir en 07
```

## Fuera de alcance de esta planeación

- Rehornear 10/2
- Modelar LODs low-poly a mano
- Git LFS para los 138 MB
- Reescribir el menú a prefab uGUI (sigue siendo runtime, como 6d51ad5)
