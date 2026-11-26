# 05 — Escena Volcán (occlusion, far clip, LOD)

Anterior: [04 Menú](04-menu-de-graficos.md) · Siguiente: [06 Pasos de implementación](06-pasos-de-implementacion.md)

Trabajo de **mapa**, independiente del menú. Se puede hacer en paralelo.

## Occlusion Culling — no rehornear

El bake actual es **Smallest Occluder 5 / Smallest Hole 1**. Archivo local ~138 MB.

| Hacer | No hacer |
|-------|----------|
| Dejar 5/1 | Volver a 10/2 “por si acaso” |
| Seguir gitignorando el `.asset` | Subir 138 MB a GitHub |
| Versionar `OcclusionCullingData.asset.meta` | Compartir el bake por git |
| Cámara con Occlusion Culling on | Quitar static flags del entorno |

Cada máquina que clone el repo hornea una vez: Window → Rendering → Occlusion Culling → Bake, con 5 / 1 / backface 100.

10/2 solo si alguien necesita un archivo &lt; 100 MB para un USB; no mejora el look.

## Far clip y fog (primero, más barato que LOD)

Fog del volcán: densidad baja, efecto útil hacia ~300 m.

| Cámara | Hoy | Objetivo |
|--------|-----|----------|
| Main Camera de `Volcan.unity` | 10000 | 600 de base (el menú lo pisa en Play) |
| `PlayerCamera.prefab` | 1000 | 600 de base |

En editor, dejar un far clip razonable en la escena para que Scene/Game View no renderice 10 km. El slider del menú (03) manda en runtime.

## LOD: cull, no segunda malla

No hay `LODGroup` en el pack. No se modelan meshes extra.

Patrón por prop **pequeño y repetido** (rocas sueltas, escombros, vegetación chica):

1. Añadir `LODGroup`
2. LOD 0: el renderer actual, pantalla ~100 % → ~8 %
3. LOD 1 (último): **ningún renderer** (cull), umbral ~8 % → 0 %

A 8 % de pantalla un canto de 2 m ya es un manchurrón; el fog lo tapa antes. Ajustar el umbral en Scene View con el visor de LOD.

**No poner LODGroup en:**

- Terreno
- Cono / caldera del volcán
- Lagos de lava grandes
- Meshes que se usan de silueta lejana a propósito

Herramienta editor (ticket en 06): menú `Tools → Volcán → Add Cull LOD To Selection` que mete el `LODGroup` en los objetos seleccionados, para no hacerlo a mano en 20 mil roots.

## Qué no es LOD aquí

- Terrain heightmap LOD: ya está. No tocarlo salvo pixel error.
- Impostores de árboles del pack Pure Nature (otras escenas): no aplican al volcán de lava.

## Luces del mapa

Buscar en `Volcan.unity` luces puntuales / spot con **Shadow Type ≠ No Shadows**. Apagarles la sombra. El sol direccional es el único caster. Eso quita el warning del atlas y el coste de “additional punctual light shadows”.

Bloom del Volume `Volcano_PostProcess`: dejarlo. Es el glow de la lava. No añadir SSAO de escena; el menú lo apaga.

## Iluminación extra de FX (rayos) — no ahora

El trazo del rayo (partículas emisivas) se queda. **No se enciende todavía** la luz de punto que ilumina el terreno al caer.

Eso es **iluminación adicional** (URP Additional Lights), cara en iGPU y aparte de las sombras del sol. Solo se activa cuando el equipo quiera ese flash en el mundo, como opción de gráficos (preset Alto o un toggle “Iluminación de FX”).

Cuando se retome (ticket D5 en 06):

| Qué | Detalle |
|-----|---------|
| Prefabs | `Assets/BK/PureNature_Volcano/Prefabs/Fx/Lightning_1/2/3.prefab` |
| Por qué no ilumina hoy | El `Point Light` hijo está inactivo: es plantilla del módulo **Lights** del Particle System. En Unity 6 la intensidad es **10 candelas** (débil). URP PC limita **4 luces extra por objeto**. |
| Qué habría que hacer | Subir intensidad (o pasar a Lumen), asegurar que el módulo Lights clone la luz en Play, y un toggle en el menú que las apague en Bajo/Medio. **Sin sombras** en esas luces. |
| Qué no hacer | Encenderlo por defecto. No mezclarlo con “sombras de luces extra”. |

## Orden en el mapa

1. Far clip 600 en las cámaras de la escena
2. Luces extra sin sombra
3. Script editor de Cull LOD + pasada por props chicos
4. Play + Visualization de Occlusion Culling para confirmar que el bake 5/1 sigue enlazado
