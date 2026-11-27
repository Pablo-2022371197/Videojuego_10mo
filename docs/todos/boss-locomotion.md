# TODO — Locomoción del Immortal Demonic

Estado actual: el jefe **no se desplaza ni gira**. El idle es `Armature_Walk A Alternate_full` en el sitio.

No implementar en este ticket: solo referencia para el siguiente.

## Clips

| Situación | Clip | Extra |
|-----------|------|--------|
| Quieto (sin moverse) | `Armature_Stand Work_full` | Loop |
| Retroceder (alejarse del jugador **mirándolo**) | `Armature_Stand Alternate_full` | Loop; yaw hacia el jugador |
| Avanzar hacia el jugador | `Armature_Walk A Alternate_full` | Loop; inclinación procedural **20°** hacia adelante (mismo eje que CloseAttack02) |

## Pendiente

- [ ] Estados en `ImmortalDemonic.controller`: `Idle` (`Stand Work_full`), `WalkBack` (`Stand Alternate_full`), `WalkForward` (`Walk A Alternate_full`).
- [ ] Motor XZ del jefe: acercarse / alejarse / quedarse según distancia al jugador (aún no hay rangos de chase; definirlos al implementar).
- [ ] Yaw hacia el jugador mientras camina o retrocede.
- [ ] Inclinación 20° solo en `WalkForward`; fade in/out al entrar/salir del estado.
- [ ] `applyRootMotion = false`; el desplazamiento lo hace el script, no el clip.
- [ ] Transiciones CrossFade ~0.15 s. Ataques siguen cortando locomoción.
