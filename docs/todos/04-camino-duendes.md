# Camino de duendes (NavMesh, sin hitbox)

El jugador debe **seguir un sendero** desde el spawn hasta Odio. El duende idle del tutorial se queda; **después** van 2–4 duendes que **persiguen** al acercarse. **Sin hitbox de daño** (eso lo haces tú más tarde).

Índice: [00](00-indice.md). El HUD del tutorial es [05](05-tutorial-hud.md).

## Estado actual

[`CombatTutorial.SpawnDevil`](../../Assets/Scripts/Tutorial/CombatTutorial.cs) instancia [`Assets/Prefabs/Enemies/Duende.prefab`](../../Assets/Prefabs/Enemies/Duende.prefab), nombre `Duende`, idle (`HoldStill`, agente apagado). El jefe espera con `BossMotor.TutorialHoldsChase`.

Spawn del ángel en Volcán ≈ **(-453, 106, -402)**. El jefe `ImmortalDemonic` está más adelante en la misma escena.

## Destino

| Qué | Dónde | Dueño |
|-----|--------|--------|
| Prefab | `Assets/Prefabs/Enemies/Duende.prefab` | jefes |
| Motor chase | `Assets/Scripts/Enemies/DuendeMotor.cs` | jefes |
| NavMesh data | `Assets/Scenes/Volcan/NavMesh-Path.asset` | mapa |
| Surface | objeto en `Volcan.unity` (`NavMeshSurface`) | mapa |
| Instancias del camino | `Volcan.unity` (2–4, no el idle del tutorial) | mapa + jefes |

Paquete: **AI Navigation 2.0.14** (ya en `Packages/manifest.json`).

## Prefab `Duende`

- Modelo Devil URP Lit (el tutorial ya convierte Standard → Lit; el prefab debe nacer en URP).
- Cápsula + Rigidbody kinematic (o el agente mueve).
- `Health` (HP de práctica, p. ej. 1–3; `destroyOnDeath` a criterio).
- `LockOnTarget` (aim a la cabeza).
- `NavMeshAgent` + `DuendeMotor`.
- Animator Idle / Walk del pack; `applyRootMotion = false`.
- **Sin** `SwordHitbox`, **sin** `DamageHitbox`, **sin** daño al jugador.

El idle del tutorial **deja de** `LoadDevil()` desde SimpleAssets y usa este prefab (sigue sin agente de chase, o agente desactivado).

## NavMesh

Hornear **un pasillo** entre spawn y jefe, no todo el volcán BK.

- `NavMeshSurface`: geometría de **Physics colliders**, volumen acotado al sendero.
- Tras `BuildNavMesh()`, **guardar** el `NavMeshData` como asset (`NavMeshAssetManager` / `AssetDatabase.CreateAsset`). Un bake solo en memoria se pierde al recargar la escena.
- Comprobar `NavMesh.CalculatePath` spawn → jefe = `PathComplete`.

## IA (`DuendeMotor`)

- Si el jugador entra en rango (p. ej. 10–14 m XZ): **chase**.
- `stoppingDistance` ≈ **2 m**. No ataca, no hay hitbox.
- Fuera de rango: **idle** o patrulla corta (2 puntos).
- No empujar al jugador fuera del mapa; agente en el NavMesh.

Colocar **2–4** instancias **después** del duende de tutorial, a lo largo del pasillo, hacia Odio.

## Pendiente

- [x] Prefab `Duende` en `Prefabs/Enemies/` (URP, cápsula, Health, LockOnTarget, agente; **sin hitbox**).
- [x] Tutorial idle instancia ese prefab (no el path de SimpleAssets en runtime).
- [x] `NavMeshSurface` pasillo spawn → jefe; asset `Assets/Scenes/Volcan/NavMesh-Path.asset`.
- [x] `DuendeMotor`: chase en rango, stop ~2 m, idle/patrulla si lejos; sin ataque.
- [x] 2–4 instancias en `Volcan.unity` a lo largo del camino.
- [x] `TutorialHoldsChase` del jefe sigue true hasta terminar el tutorial.
- [x] **Hitbox del duende = fuera de este TODO.**

## Sugerido

- [ ] Antorchas o hitos de mapa si el pasillo no se lee a simple vista.
- [ ] Overlay de NavMesh en editor para validar el bake (no en build).

## Verificación (al implementar)

Unity MCP: Play Volcán, consola sin errores de agente. Computer-use: el ángel recorre el sendero; los duendes se acercan y paran a ~2 m **sin pegar**; el idle del tutorial sigue quieto hasta el paso de golpe.

## Hecho

- [x] Alcance prefab / pasillo / chase sin hitbox (este archivo).
