# Tutorial menos invasivo

El tutorial debe **seguir bloqueando** cada paso hasta la acción, pero **no tapar el centro** de la pantalla. Si se quita del centro, el prompt **aún se tiene que leer** sobre la lava. El glifo sigue al **último dispositivo** y muestra el **binding actual** de esa acción (teclado o mando), no una letra fija.

Índice: [00](00-indice.md). El duende idle y el prefab son [04](04-camino-duendes.md); el menú de rebind es [06](06-rebind-mando.md). Este archivo es HUD + texto del prompt.

## Estado actual

[`CombatTutorial.BuildPrompt`](../../Assets/Scripts/Tutorial/CombatTutorial.cs) crea **dos** capas a la vez:

1. Overlay `TutorialScreen`, `sortingOrder` **3500**, glifo enorme anclado **arriba-centro** (`anchoredPosition` −150 / −250 desde el top). Cubre combate, barras y volcán.
2. World-space sobre el ángel (oro + copia `Depth` hundida).

`NoteDevice` ya cambia `_preferGamepad` al usar stick/botones del mando, o tecla/clic. Un mando enchufado y quieto no cuenta. `RefreshPrompt` escribe **literales** (`LS`/`B`/`ARRIBA`/`R3`/`X` vs `WASD`/`SHIFT`/`R`/`Q`/`CLICK`). Si Configuración cambió Dodge, el letrero sigue diciendo B. `NoteDevice` solo mira X/A/B/Y, D-pad arriba y R3: un hombro rebindeado no pasa a glifos de mando.

Pasos (no cambiar el orden): Move → Dodge → Heal → LockOn → Attack → Done. Revancha sigue con `SkipNextVisit()`.

## Objetivo

- El cartel **grande del centro/alto** deja de ser la pieza principal.
- Un prompt **pequeño y fijo** en **esquina** (arriba-izquierda, o encima de las barras inferiores **sin** tapar vida/curas ni la barra de Odio).
- Conservar o **reforzar** el letrero world-space sobre el ángel (billboard a cámara): contraste (`Depth` más grueso), tamaño que no cubra al duende ni se pierda en la lava.
- Si el world-space queda detrás de roca/jefe: clamp a pantalla o ancla 2D cerca del personaje (**no** HUD central).
- Sorting del prompt de esquina ~**100–200** (las barras viven en `LockOnCanvas` sorting **0**). No volver a 3500 a pantalla completa.

## Dispositivo y glifos

Conservar el interruptor en vivo (`_preferGamepad`). Ampliarlo y leer el Input System:

- **Mando:** cualquier actividad del pad (botón, gatillo, stick o D-pad), no solo los seis controles por defecto. El prompt usa el binding **Gamepad** de esa acción.
- **Teclado / ratón:** cualquier tecla o clic. El prompt usa el binding **Keyboard&Mouse**.
- Texto con `action.GetBindingDisplayString` del índice de ese esquema (después de `GameSettings.LoadBindingOverrides()`, que ya corre al arrancar). Captions iguales: `moverte`, `esquiva`, `curarte`, `enfoca`, `golpea`.
- Move en mando: stick izquierdo (`LS` / «Stick izq.»); no descomponer WASD en el pad.
- Attack en teclado: el clic (o la tecla si el jugador rebindeó). En mando: el botón de Attack, no un `X` fijo.
- Mismo string en la esquina y en el world-space. Recalcular cuando cambia el dispositivo **o** cuando Configuración guarda un rebind a mitad del tutorial.
- El [06](06-rebind-mando.md) solo arma las filas del menú. Los letreros del tutorial viven aquí.

## Pendiente

- [x] Quitar o reducir a casi nada el overlay centrado (`TutorialScreen` top-center, sorting 3500).
- [x] Prompt 2D pequeño en esquina; Cinzel; glifo + caption; no solapar `PlayerHealthBarView` ni `EnemyHealthBarView`.
- [x] World-space: billboard, contorno `Depth` más legible, escala que no tape al duende de 1.55 m.
- [x] Fallback si el world-space se oculta (roca/jefe): clamp o ancla 2D junto al ángel, no al centro.
- [x] Glifo desde `GetBindingDisplayString` del esquema activo (Gamepad vs Keyboard&Mouse), no literales `B` / `SHIFT` / `Q`.
- [x] `NoteDevice`: cualquier entrada de mando o de teclado/ratón; al cambiar, refrescar esquina y cabeza.
- [x] Tras un rebind en pausa, el prompt del paso actual enseña el control nuevo.
- [x] La secuencia y el bloqueo por acción no cambian.
- [x] Revancha (`SkipNextVisit`) sigue sin tutorial.

## Verificación (al implementar)

Unity MCP: Play Volcán; captura de cámara. Computer-use o mando:

1. Primer frame: se ve el volcán, las barras y (lejos) Odio; el texto no ocupa el centro.
2. Teclado: dodge / R / Q se leen en esquina y cabeza sobre lava. Tocar el mando: el mismo paso pasa al botón de pad. Volver a una tecla: otra vez teclado.
3. En Configuración, cambiar Dodge en mando (y una tecla en teclado). El tutorial muestra esos controles, no B ni Shift.
4. Paso golpe: el duende y el glifo no se tapan mutuamente; se puede lock-on y atacar.

## Hecho

- [x] Problema (overlay 3500 centro) y destino (esquina + world-space + glifos del binding) (este archivo).
