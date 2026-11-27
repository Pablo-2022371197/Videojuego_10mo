# TODO — FarAttack01 y CloseAttack03 (salto / slam)

Valores actuales de CloseAttack02/03 en `Assets/Data/BossCombatConfig.asset` (afinados a mano): CloseAttack02 hitbox **0.45–0.65**; CloseAttack03 daño **42**, rango **3 m**, cooldown **1.5 s**, hitbox **0.62–0.68**.

No implementar en este ticket: solo referencia para el siguiente.

## Far Attack 01

Casi idéntico a CloseAttack02 (`Armature_Attack Alternate 01_full`, misma ventana de hitbox **0.45–0.65**, misma inclinación y fade-out al `HitboxEndNormalized`).

| Campo | Valor |
|-------|--------|
| Daño | **32** |
| Rango XZ | **10 m** |
| Hitbox start / end | Igual que CloseAttack02 (0.45 / 0.65) |

Movimiento al ejecutarlo:

- Elevarse **5 m**.
- Desplazarse hacia el jugador en una dirección de **35° hacia abajo** respecto del eje horizontal del jefe **en el aire** (el forward horizontal del jefe en ese momento, pitch −35°).
- Aterrizar / recortar el arco de forma que el golpe coincida con la ventana de hitbox.

Pendiente:

- [ ] Sección `Far Attack 01` en `BossCombatConfig` (no mezclar con los close).
- [ ] Estado `FarAttack01` en `ImmortalDemonic.controller`.
- [ ] Elegirlo solo si el jugador está fuera del rango close y dentro de 10 m.
- [ ] Trasladar raíz (cápsula + lock) con el arco, no solo el visual.

## Close Attack 03

Clip actual: `Armature_Spell A Alternate_full`.

- Elevarse **4 m** al empezar el golpe.
- Bajar **rápido** hacia el suelo alineado con **HitboxStartNormalized** (hoy 0.62): el descenso termina / el impacto ocurre al abrir la hitbox.
- Al impactar: **vibración leve del mapa** (shake corto de cámara o del suelo; no un efecto de post-proceso).

Pendiente:

- [ ] Arco vertical 4 m → suelo, timed a `HitboxStartNormalized`.
- [ ] Shake leve al aterrizar (duración y amplitud pequeñas; no marear).
- [ ] La cápsula sigue al cuerpo para que el lock y el daño coincidan con el slam.
