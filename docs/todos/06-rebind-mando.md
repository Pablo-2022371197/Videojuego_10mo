# Rebind de mando

Configuración ya deja cambiar **teclado y ratón**. El mando usa los bindings por defecto y no hay filas para ellos.

Índice: [00](00-indice.md). Independiente de SFX / carga / duendes.

## Estado actual

[`PauseMenuView`](../../Assets/Scripts/UI/PauseMenuView.cs) arma filas solo con `FindBindingIndex` + `IsKeyboardOrMouseBinding` (grupo `Keyboard&Mouse`). El overlay dice «Pulsa una tecla…». Cancelar es Escape.

Acciones que ya se rebindean en teclado: Move (WASD compuesto), Attack, LockOn, Dodge, Heal.

Mando por defecto en [`InputSystem_Actions.inputactions`](../../Assets/Input/InputSystem_Actions.inputactions):

| Acción | Binding Gamepad |
|--------|-----------------|
| Move | `leftStick` (Vector2, no compuesto de 4 teclas) |
| Look | `rightStick` |
| Attack | `buttonWest` (X / cuadrado) |
| Dodge | `buttonEast` (B / círculo) |
| LockOn | `rightStickPress` (R3) |
| Heal | `dpad/up` |
| Pause | `start` |

Los overrides se guardan todos juntos en `GameSettings` (`settings.input.bindings` JSON). Un rebind de mando **entra en el mismo save** si se apunta al índice Gamepad.

Los letreros del tutorial (esquema activo + `GetBindingDisplayString`) son el [05](05-tutorial-hud.md). Este archivo solo añade las filas de mando en Configuración; el JSON que ya guarda `GameSettings` es lo que el 05 lee.

## Destino

| Qué | Dónde | Dueño |
|-----|--------|--------|
| Filas + listening | `Assets/Scripts/UI/PauseMenuView.cs` | jugador / UI |
| Persistencia | `Assets/Scripts/Systems/GameSettings.cs` (ya sirve; no hace falta otra key) | jugador |
| Asset de input | solo si falta un binding Gamepad en una acción | jugador |

Misma pantalla de Configuración (pausa y menú principal). No un menú aparte.

## Comportamiento

- Sección **Mando** (o segunda columna) con las mismas acciones de combate: Atacar, Fijar, Esquivar, Curar.
- **Move en mando:** el stick izquierdo es un solo control. No copiar las 4 filas WASD. Dejar el stick **sin rebind** (o una sola fila «Mover» que espera el stick entero). Lo mismo para Look / stick derecho: no está en el menú de teclado; no hace falta.
- **Pause / Start:** no rebindear. Si Start deja de pausar, el jugador se queda sin menú en mando.
- Overlay: «Pulsa un botón para …». Cancelar con **Escape** y con **Start** (`WithCancelingThrough("<Gamepad>/start")`). No cancelar con B: es el dodge por defecto.
- Al escuchar un botón, excluir sticks y deltas (`leftStick`, `rightStick`, `dpad` analógico si dispara solo) como ya se excluye el mouse delta.
- `FindBindingIndex` paralelo: `IsGamepadBinding` (grupo `Gamepad` o path `<Gamepad>/`).
- Etiqueta con `GetBindingDisplayString` (X, B, R3, D-pad Up, etc.).
- Tras guardar, `GameSettings.SaveBindingOverrides()` como ahora.
- Reset de controles (si existe el botón) debe limpiar **también** los de mando (`RemoveAllBindingOverrides` ya lo hace).

## Pendiente

- [x] Filas Gamepad para Attack, LockOn, Dodge, Heal en Configuración (junto a las de teclado, no mezclar índices).
- [x] `IsGamepadBinding` + `FindBindingIndex` por esquema; `BeginRebind` usa el índice Gamepad de esa fila.
- [x] Overlay y cancelación (Escape + Start). Excluir movimiento de sticks.
- [x] No rebind de Pause ni, por defecto, de leftStick / rightStick.
- [x] Comprobar que el JSON de `GameSettings` restaura teclado **y** mando al volver a Play.

## Verificación (al implementar)

Unity MCP: Play, abrir Configuración. Computer-use o mando real: cambiar Dodge a otro botón, cerrar menú, esquivar con el nuevo; Start sigue abriendo pausa; teclado no se altera. Reiniciar Play: el override de mando sigue. El prompt del tutorial (05) debe leer ese JSON; no duplicar glifos aquí.

## Sugerido

- [ ] Filtro `WithExpectedControlType("Button")` para no colar un eje.
- [ ] DualShock vs Xbox: `GetBindingDisplayString` ya localiza; no duplicar tablas de glifos.

## Hecho

- [x] Alcance mando vs teclado (este archivo).
