# Carga: trailer y tips culturales

Al pulsar **Jugar** en el menú: desvanecido a negro, el trailer, y después la pantalla de carga con un tip. **Jugar de nuevo** (game over) se salta el trailer y va directo a la carga.

La carga muestra un dato breve: **qué significan los símbolos** (eje cultural judeocristiano) o un **consejo de combate**. Nada de historia del juego y **nadie nombrado** como enemigo.

[`VolcanoLoadingScreen`](../../Assets/Scripts/UI/VolcanoLoadingScreen.cs) (`sortingOrder` 8000) enseña arte `UI/VolcanoLoading`, un tip y el porcentaje. La usan `MainMenuView.EnterGame` (tras el trailer) y `GameOverView.Replay` (sin trailer). El clip ya está en el proyecto: [`Assets/Video/TRAILER ANGEL.mp4`](../../Assets/Video/TRAILER%20ANGEL.mp4). El módulo `com.unity.modules.video` ya está en el manifiesto.

Índice: [00](00-indice.md).

## Destino

| Qué | Dónde |
|-----|--------|
| Fade + VideoPlayer | `Assets/Scripts/UI/IntroTrailer.cs` (o el mismo canvas de carga) |
| Clip | `Assets/Video/TRAILER ANGEL.mp4` (VideoClip; no mover) |
| Pantalla extraída | `Assets/Scripts/UI/VolcanoLoadingScreen.cs` |
| Datos | `Assets/Data/LoadingTips.asset` (`LoadingTips` ScriptableObject) |
| Fuente | `Resources/UI/Cinzel` (la misma del menú) |

Dueño: **UI / jugador**. No tocar el arte del volcán salvo el texto encima de la sombra inferior. No recortar ni reexportar el mp4.

## Secuencia (solo menú → Jugar)

`MainMenuView.EnterGame` hoy crea la carga y llama `Begin(Volcan)` al instante. Cambiar a:

1. Bloquear input del menú (`_busy` ya lo hace).
2. Lienzo overlay (mismo `sortingOrder` 8000 o uno por encima): imagen negra a pantalla completa, alpha 0 → 1 en ~0.6–1 s (`unscaledTime`). El menú queda detrás, sin cortar a negro de golpe.
3. Con la pantalla ya negra, reproducir el trailer a pantalla completa (`VideoPlayer` + `RenderTexture` en un `RawImage`, o `VideoRenderMode.CameraNearPlane` en una cámara UI). Audio del clip por el `VideoPlayer` (o al grupo Music del mixer cuando exista el [03](03-musica-herida.md)).
4. Al terminar el clip, o al **saltar** (clic / Enter / A), apagar el vídeo y pasar a `VolcanoLoadingScreen.Begin` con el tip. El negro puede aguantar un frame para que no se vea el menú.
5. Ctrl+Alt+S (sandbox) no pasa por el trailer.

**Jugar de nuevo** (`GameOverView.Replay`) y volver al menú: sin trailer. El jugador ya lo vio al arrancar.

Saltar: durante el fade no; desde el primer frame del vídeo hasta el final. Un clic o Confirm basta. No poner un letrero grande; un texto chico abajo a la derecha (Cinzel, poco alpha) tipo «Clic / A para saltar» es suficiente.

## Contenido

Cada tip: **título corto** + **3–4 frases** (para que la carga se pueda leer, no un titular suelto). Dos familias, mezcladas al azar:

1. **Símbolos** — qué significa el motivo en la tradición (Sheol, Tronos, virtudes teologales, Árbol de la Vida, querubín, la luz del primer día). No tramas: nadie desciende, nadie maldice, nadie espera al jugador.
2. **Combate** — controles que el jugador usa en la primera partida (esquivar, fijar). **No decir contra quién** se pelea: ni nombres de jefes, ni “el más fuerte”, ni “los tres”.

**Tampoco:** Lucifer, Satanás, Narrador, final, destierro-como-trama, corrupción de virtudes en enemigos.

### Redacción

- Escribir en afirmativo: decir qué es o qué hace cada cosa.
- Evitar la fórmula “no es X, es Y” y sus variantes: “X, no Y”, “no son A ni B”, “más que X”.
- Símbolos: incluir al menos un detalle concreto que despierte curiosidad (una imagen, una cita parafraseada, algo visible en el arte).
- Combate: hablarle al jugador de tú, con el control y su efecto. Dejar fuera la jerga de implementación.

Rotación: un tip **al azar** (o el siguiente no repetido) por cada carga. La sombra inferior puede subir un poco (p. ej. 280–320 px) para que quepan las frases sin tapar el porcentaje.

### Banco inicial (8; copiar al asset)

Símbolos

1. **Sheol** — La Biblia hebrea llama así a la morada de los muertos, un mundo subterráneo envuelto en silencio. Allí reinan la sombra y el polvo, y el Eclesiastés lo describe vacío de obra, ciencia y sabiduría. El libro de Proverbios le atribuye un hambre propia: nunca se sacia.
2. **Tronos** — Este coro angélico ocupa la jerarquía más alta, junto a serafines y querubines. La tradición lo entiende como el asiento desde el que Dios ejerce su juicio, firme y en orden. El arte suele pintarlo como ruedas aladas cubiertas de ojos, una imagen heredada de las visiones de Ezequiel.
3. **Fe, esperanza y caridad** — Las tres virtudes teologales enseñan a confiar en lo invisible, aguardar lo prometido y amar con entrega. La primera carta a los Corintios las nombra juntas y da a la caridad el primer lugar. El arte las representa con una cruz, un ancla y un corazón. El ancla viene de la carta a los Hebreos, que habla de la esperanza como ancla del alma.
4. **Árbol de la Vida** — El Génesis lo planta en medio del Edén como signo de una vida que perdura. Querubines y una espada encendida custodian el camino hasta él. El Apocalipsis lo muestra de nuevo, con doce frutos y hojas que sanan a las naciones. Los artistas lo han convertido en eje, en vid y en cruz que reverdece.
5. **Querubín** — En la visión de Ezequiel lucen cuatro alas y cuatro rostros: hombre, león, buey y águila. Según el Éxodo, dos querubines de oro extendían sus alas sobre el Arca de la Alianza. Su oficio es vigilar el umbral de lo sagrado. Las alas del protagonista beben de esa estirpe de guardianes.
6. **Hágase la luz** — El primer día del Génesis, la luz irrumpe y queda separada de las tinieblas. El sol, la luna y las estrellas aparecen después, en el cuarto día. Tres días de luz anteriores al sol: un enigma que ha intrigado a lectores durante siglos.

Combate

7. **Esquivar** — Un toque de **Shift** (mando: **B**) te aparta de un tirón. Sin dirección, sales hacia donde mira tu personaje; con WASD, hacia donde indiques según la cámara. Aprovecha el tramo en que te desplazas, aunque el cuerpo siga inclinado un instante más. Mide el momento: con un solo toque oportuno basta.
8. **Fijar** — Pulsa **Q** (mando: clic del stick derecho) para fijar al objetivo más cercano a tu alcance. Mueve la mirada para cambiar de enemigo: el cercano tiene preferencia y el lejano pide un gesto más marcado. Vuelve a pulsar la misma tecla para recuperar la cámara libre.

Dejar 2–3 huecos vacíos en el asset para añadir tips después.

## Pendiente

- [x] Fade a negro al pulsar **Jugar** (menú), ~0.6–1 s, overlay a pantalla completa.
- [x] Reproducir `Assets/Video/TRAILER ANGEL.mp4` a pantalla completa cuando el fade llegue a negro; audio del clip.
- [x] Saltar con clic / Enter / A; al terminar o al saltar, abrir la pantalla de carga (no volver al menú).
- [x] **Jugar de nuevo** y sandbox (Ctrl+Alt+S): sin trailer.
- [x] Extraer `VolcanoLoadingScreen` de `MainMenuView.cs` a `Assets/Scripts/UI/VolcanoLoadingScreen.cs` (mismos sortingOrder 8000, barra 0–100, `DontDestroyOnLoad`).
- [x] `LoadingTips` ScriptableObject: lista de `{ title, body }`; instancia en `Assets/Data/LoadingTips.asset`.
- [x] UI: título + cuerpo en Cinzel, anclados a la sombra inferior; no tapar el porcentaje ni la barra.
- [x] Elegir un tip por `Begin` (azar o cola sin repetir el inmediato anterior).
- [x] Rellenar las 8 entradas del banco; 2–3 slots vacíos en el inspector.
- [x] Comprobar Jugar (menú): fade → trailer → tip. Jugar de nuevo: solo tip, sin vídeo.

## Verificación (al implementar)

Unity MCP: Play desde el menú. Computer-use: pulsar Jugar, ver el negro y el trailer; saltar una vez; otra vez dejarlo hasta el final y leer el tip. Confirmar que el tip explica un **símbolo** o un **control**, que no cuenta historia ni nombra a un enemigo y que respeta las reglas de **Redacción**. Game over → Jugar de nuevo: sin trailer.

## Hecho

- [x] Alcance y banco de textos (este archivo).