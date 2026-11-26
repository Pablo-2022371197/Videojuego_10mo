# 07 — Verificación

Anterior: [06 Pasos](06-pasos-de-implementacion.md) · Índice: [00](00-indice.md)

Medir en la **iGPU objetivo**, no en otra máquina. Play desde la escena que se va a shippear (volcán o SampleScene + aditivos).

## Antes de tocar nada (baseline)

1. `Window → Analysis → Profiler` (CPU + Rendering; GPU en build si se puede)
2. Misma cámara, mismo sitio del volcán (p. ej. mirando la caldera y mirando un cañón)
3. Anotar: FPS / frame ms, batches, triangles, tiempo de Shadows, tiempo de SSAO/post
4. Guardar esos números aquí cuando existan:

| Escena / vista | Calidad | Frame ms | Batches | Shadows ms | Notas |
|----------------|---------|----------|---------|------------|-------|
| Volcán caldera | PC default hoy | | | | baseline |
| Volcán caldera | Bajo | | | | tras C4 |
| Volcán caldera | Alto | | | | tras C4 |

## Checklist por palanca

| Cambio | Cómo se nota que funciona | Si no se nota |
|--------|---------------------------|---------------|
| Escala de render 70 % | Imagen un poco más suave/borrosa; GPU baja | Estás tocando Screen resolution, no `renderScale` |
| Distancia de sombras 25 m | El suelo lejano pierde sombra del sol | Estás editando Quality Settings Built-in |
| Suavizado FXAA | Menos diente de sierra en siluetas; coste bajo | El dropdown no escribe `UniversalAdditionalCameraData` |
| Far clip 400 | El fondo se recorta cerca del fog | Sigue la Main Camera a 10000 |
| SSAO off | Rincones menos oscuros; GPU baja | La feature del renderer sigue `m_Active: 1` |
| Luces extra sin sombra | Adiós warning del atlas | Algún prefab de lava re-enciende sombras |
| Cull LOD | Props chicos desaparecen a lo lejos | El umbral es demasiado bajo o el LOD está en el terreno |
| Occlusion 5/1 | Visualization oculta geometría tapada | Falta el `.asset` local; hay que Bake otra vez |
| Restore Editor | `git status` limpio en URP tras Play | El aplicador escribe el asset y no restaura |

## Cómo probar el menú

1. Play → Escape → Configuración
2. Calidad **Bajo** → Aplicar gráficos → Continuar. Debe verse más pixelado y más FPS
3. Calidad **Alto** → Aplicar. Sombras más lejos, SMAA
4. Mover solo escala de render → el dropdown pasa a Personalizado
5. Parar Play. Volver a Play: se conservan los valores (PlayerPrefs)
6. En Editor, `git status`: no debe aparecer `PC_RPAsset.asset` sucio

## Decisión después de medir

- Si **Bajo** no gana FPS de forma clara frente al default PC: el cuello no es resolución/sombras. Mirar far clip, luces extra y CPU de 20 mil renderers (A1–A3).
- Si **Bajo** gana y **Medio** se ve bien: Medio es el default de `settings.graphics.preset`.
- Si SSAO en Alto tira más de 2–3 ms GPU: quitar el toggle de Alto y dejarlo siempre off.
- Si el LOD de cull no mueve batches: los props no eran el problema; no invertir más en LODGroups.

## Relación con el resto de docs

El hábito de “una palanca, una medición” es el mismo que `unity-6-3-buenas-practicas.md` sección 2. Esta carpeta solo concreta **qué** palancas y **en qué menú**.
