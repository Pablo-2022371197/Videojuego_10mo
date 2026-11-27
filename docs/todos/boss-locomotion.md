# Locomoción del Immortal Demonic

Implementado: pad de chase, yaw siempre, Idle / WalkBack / WalkForward y motor XZ.

## Clips

| Situación | Clip | Extra |
|-----------|------|--------|
| Quieto (sin moverse) | `Armature_Stand Work_full` | Loop |
| Retroceder (alejarse del jugador **mirándolo**) | `Armature_Stand Alternate_full` | Loop; yaw hacia el jugador |
| Avanzar hacia el jugador | `Armature_Walk A Alternate_full` | Loop; inclinación procedural **20°** hacia adelante (mismo eje que CloseAttack02) |

## Hecho

- [x] Estados en `ImmortalDemonic.controller`: `Idle` (`Stand Work_full`), `WalkBack` (`Stand Alternate_full`), `WalkForward` (`Walk A Alternate_full`).
- [x] Motor XZ: hold 3.2 m, approach 3.6 m, retreat 2.2 m (Inspector en `BossCombatConfig`).
- [x] Yaw hacia el jugador siempre (también antes de pisar el pad).
- [x] Inclinación 20° solo en `WalkForward`; fade in/out al entrar/salir del estado.
- [x] `applyRootMotion = false`; el desplazamiento lo hace `BossMotor`.
- [x] Transiciones CrossFade ~0.15 s. Ataques siguen cortando locomoción.
- [x] Pad `BossChasePad` delante del jefe: pisarlo arma el chase de forma permanente.
