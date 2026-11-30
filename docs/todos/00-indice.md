# Audio, carga, duendes y tutorial — índice

TODOs para el prototipo jugable en **`Volcan.unity`** (no el sandbox aditivo). Lee los archivos **en orden**. Cada uno asume el anterior.

Esta carpeta **documenta el trabajo**. Implementar SFX, mixer, tips, viñeta, NavMesh, HUD del tutorial o rebind de mando es un paso posterior, con Scenario MCP, Unity MCP y computer-use.

Ya hechos (no reescribir): [Locomoción del jefe](boss-locomotion.md), [FarAttack01 y CloseAttack03](boss-ataques.md).

## Orden

| Orden | Archivo | Qué decide |
|------:|---------|------------|
| 00 | Este índice | Carpetas, dueños, herramientas de prueba |
| 01 | [SFX](01-sfx.md) | Efectos importantes vía Scenario; sin pasos ni foley menor |
| 02 | [Carga: trailer y tips](02-carga-cultural.md) | Fade a negro + trailer al pulsar Jugar; luego símbolos o consejos; sin historia ni nombres de enemigos |
| 03 | [Música herida](03-musica-herida.md) | Canción (archivo tuyo) + desafine, reverb y viñeta por HP baja |
| 04 | [Camino de duendes](04-camino-duendes.md) | Sendero, NavMesh pasillo, chase sin hitbox |
| 05 | [Tutorial HUD](05-tutorial-hud.md) | Prompts visibles sin tapar el centro; glifos del dispositivo y del binding actuales |
| 06 | [Rebind mando](06-rebind-mando.md) | Cambiar botones de mando como ya se cambian teclado y ratón |

## Dependencias

```text
01 SFX          → mixer y pool (03 reutiliza el mixer)
02 Carga        → independiente; trailer solo desde el menú; misma fuente Cinzel
03 Música       → necesita Health.Changed y el canvas de combate (barras)
04 Duendes      → prefab; el idle del tutorial (05) lo usa
05 Tutorial HUD → no espera NavMesh; glifos desde el Input System (mando ↔ teclado)
06 Rebind mando → independiente; el 05 lee el mismo JSON de overrides
```

## Carpetas (arquitectura)

Hoy `Assets/Audio/` está vacío y no existe `Assets/Scripts/Audio/`. Destinos fijos para no mezclar roles:

| Qué | Dónde | Dueño |
|-----|--------|--------|
| WAV/OGG de SFX | `Assets/Audio/SFX/Player/`, `Enemies/`, `UI/`, `Ambient/` | jugador / mapa según tipo |
| Canción | `Assets/Audio/Music/` | jugador |
| Audio Mixer | `Assets/Audio/GameAudioMixer.mixer` | jugador |
| Scripts de audio | `Assets/Scripts/Audio/` | jugador |
| Tips de carga | `Assets/Data/LoadingTips.asset` + `Assets/Scripts/UI/` | UI (jugador) |
| Viñeta de herida | `Assets/Scripts/UI/` sobre el canvas de combate | UI |
| Tutorial HUD | `Assets/Scripts/Tutorial/CombatTutorial.cs` | jugador |
| Prefab duende | `Assets/Prefabs/Enemies/Duende.prefab` | jefes |
| Chase NavMesh | `Assets/Scripts/Enemies/` | jefes |
| Bake NavMesh | `Assets/Scenes/Volcan/NavMesh-Path.asset` | mapa |
| Instancias del camino | `Assets/Scenes/Volcan.unity` | mapa + jefes |

Paquete ya en el manifiesto: **AI Navigation 2.0.14** (`com.unity.ai.navigation`).

Playable path: **`Assets/Scenes/Volcan.unity`**. El sandbox (`SampleScene` + sandboxes) no es el destino de estos TODOs.

## Herramientas al implementar (no en esta pasada de docs)

| Herramienta | Para qué |
|-------------|----------|
| **Scenario MCP** (`scenario-audio`) | Generar SFX: `recommend` (txt2audio) → `model_schema_get` → `model_run` → `jobs_wait` → `asset_download` (sin `format`) → guardar en `Assets/Audio/SFX/` |
| **Unity MCP** | Play en Volcán, consola, captura de cámara / Scene |
| **Computer-use** | Oír hover/golpes/truenos y ver viñeta, tutorial y duendes en Game view |

Colaboración: [`docs/guia-colaboracion.md`](../guia-colaboracion.md). Scripts actuales: [`Assets/Scripts/README.md`](../../Assets/Scripts/README.md).
