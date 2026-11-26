# 01 — Objetivo y reglas

Siguiente: [02 Estado actual](02-estado-actual.md)

## Meta

El jugador debe poder jugar el volcán y las arenas a **60 FPS** en una laptop con gráficos integrados, y **bajar o subir calidad** desde Pausa → Configuración sin tocar el editor.

Presupuesto de partida (hipótesis, se ajusta con el Profiler):

| Parte | Tope orientativo a 60 FPS |
|-------|---------------------------|
| Frame completo | 16,7 ms |
| GPU (sombras + escena + post) | la mayor parte del presupuesto en el volcán |
| CPU (scripts + culling) | no debe dispararse por 20 mil props |

## Qué optimizar (orden de palanca)

En iGPU lo caro no son los triángulos low-poly. Lo caro es:

1. **Píxeles:** resolución de pantalla y *render scale*
2. **Sombras en tiempo real:** distancia, cascadas, luces extra con sombra
3. **Efectos de pantalla completa:** SSAO, Bloom pesado, textura opaca/depth
4. **Objetos lejanos todavía en el frustum:** far clip, fog, cull de props chicos
5. **Draw calls / CPU de culling:** occlusion ya horneada; LOD solo como “dejar de dibujar”

## Qué no hacer en esta oleada

- Rehornear occlusion a 10/2. El bake actual **5/1** es el más preciso; el archivo ~138 MB se queda en local (gitignorado).
- Modelar un segundo mesh “más low-poly” por prop. En este art no paga. El LOD útil es **cull** (desaparecer a lo lejos).
- Mutar `QualitySettings.shadowDistance`. En URP no manda; manda el **URP Asset**.
- Apilar todos los cambios a la vez. Una palanca, una medición.

## Cómo se aplica un ajuste

Unity 6 URP expone en runtime, sobre el asset activo:

```csharp
var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
urp.renderScale = 0.85f;
urp.shadowDistance = 40f;
```

Eso es lo que usará el menú. Cuidado en el Editor: cambiar el URP Asset en Play **ensucia el `.asset`**. El aplicador debe guardar los valores originales y restaurarlos al salir de Play.

## Criterio de éxito

- En el volcán, perfil **Medio**, iGPU: frame estable cerca de 16–20 ms (o el mejor que dé esa máquina, documentado en 07).
- Bajar a **Bajo** se nota en FPS. Subir a **Alto** se nota en sombras y suavizado.
- Los valores sobreviven a cerrar el juego (`PlayerPrefs`), igual que resolución y teclas hoy.
