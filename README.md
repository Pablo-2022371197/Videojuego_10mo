# Videojuego - La maldición del Angel

Prototipo en tercera persona (estilo souls-like) para Unity **6.3 LTS** + **URP** + **Input System**.

Tres roles colaboran en **escenas aditivas**, sin editar el mismo `.unity`:

| Rol | Escena | Prefabs |
|-----|--------|---------|
| Jugador | `PlayerSandbox` | `Archangel`, `PlayerCamera` |
| Mapa | `Level_Arena` | suelo, props, spawns |
| Jefes | `BossSandbox` | enemigos / bosses |

Play carga `SampleScene`, que monta las tres sandboxes.

## Requisitos

- **Unity 6.3.22f1** (`6000.3.22f1`) — la misma versión en todos los PCs
- Git

```text
git clone <url-del-repo>
```

En Unity Hub: **Add** → carpeta del clone → abre con **6.3.22f1**. La primera vez Unity regenera `Library/` (tarda; es normal).

No copies el proyecto por Drive/Discord con `Library/` dentro. Usa este repo.

## Cómo jugar / probar

1. Abre **`Assets/Scenes/SampleScene.unity`**.
2. Pulsa Play.
3. Haz **clic en la ventana Game** para que el teclado y el mouse lleguen al juego.

| Input | Acción |
|--------|--------|
| WASD | Mover |
| Mouse | Cámara |
| Click izquierdo | Ataque (combo) |
| Q | Fijar enemigo |
| Shift (toque) | Esquive |
| R | Cura (gasta 1 carga, 40 HP) |
| Shift (mantener) | Sprint (reservado; aún no hay carrera) |

Barra de vida del jugador: esquina inferior izquierda (100 HP) con **contador de cargas** encima. El **brillo verde azulado** da 3 cargas (no cura al tocarlo). **R** gasta una si te falta vida. El **cuadrado rojo** hace 10 de daño por segundo. Al llegar a 0 se reproduce `archangel_die` y el personaje no se mueve.

**Mapa / jefes** (sin Arcángel): **Tools → Scenes → Open Map Workspace** o **Open Boss Workspace** → Play → clic en Game. `TestCamera` vuela con WASD según la mirada, Q/E o Ctrl/Espacio para altura, Shift más rápido.

## Trabajo por rol

En el editor (no en Play):

| Quién | Menú |
|-------|------|
| Jugador | **Tools → Scenes → Open Player Workspace** |
| Mapa | **Tools → Scenes → Open Map Workspace** |
| Jefes | **Tools → Scenes → Open Boss Workspace** |
| Integración | **Tools → Scenes → Open Collaborative Workspace** |

Edita **solo tu escena y tus prefabs**. El nombre en **negrita** del Hierarchy es la escena activa: ahí se crean los objetos nuevos y eso es lo que guarda Ctrl+S.

Flujo Git: `git pull` → abrir Unity → trabajar → guardar **tu** escena → `git status` (que no se cuele un `.unity` ajeno) → commit → push.

## Documentación

| Archivo | Para qué |
|---------|----------|
| [docs/guia-colaboracion.md](docs/guia-colaboracion.md) | Ownership, reglas, Git, problemas frecuentes |
| [Assets/Scripts/README.md](Assets/Scripts/README.md) | Scripts, input, combate, menús `Tools/` |
| [unity-6-3-buenas-practicas.md](unity-6-3-buenas-practicas.md) | Estilo y rendimiento en Unity 6.3 |
| [docs/todos/boss-locomotion.md](docs/todos/boss-locomotion.md) | Locomoción del jefe (pad de chase, Idle / WalkBack / WalkForward) |
| [docs/todos/boss-ataques.md](docs/todos/boss-ataques.md) | FarAttack01 (arco 35°) y slam de CloseAttack03 |

Build Settings (orden): `SampleScene` → `PlayerSandbox` → `Level_Arena` → `BossSandbox`.
