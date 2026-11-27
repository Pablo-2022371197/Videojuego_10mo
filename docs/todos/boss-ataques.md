# FarAttack01 y CloseAttack03 (salto / slam)

Valores de close en `Assets/Data/BossCombatConfig.asset` (afinados a mano): Close01 **26 / 3 m / 0.8 s / 0.35–0.6**; Close02 **26 / 4 m / 0.8 s / 0.45–0.65**; Close03 **42 / 2.5 m / 1.5 s / 0.62–0.68**.

## Far Attack 01

Casi idéntico a CloseAttack02 (`Armature_Attack Alternate 01_full`, misma ventana de hitbox **0.45–0.65**, misma inclinación y fade-out al `HitboxEndNormalized`).

| Campo | Valor |
|-------|--------|
| Daño | **32** |
| Rango XZ | **10 m** |
| Hitbox start / end | Igual que CloseAttack02 (0.45 / 0.65) |

Movimiento:

- Elevarse **5 m**.
- Bucear a **35° hacia abajo** hacia el jugador (forward horizontal al empezar).
- Aterrizar en `HitboxStartNormalized`; si el jugador está más cerca que ~7.1 m, recorta el arco.

## Close Attack 03

Clip: `Armature_Spell A Alternate_full`.

- Elevarse **4 m** al empezar.
- Bajar rápido; el impacto coincide con `HitboxStartNormalized` (0.62).
- Shake leve de cámara al aterrizar.

## Hecho

- [x] Sección `Far Attack 01` en `BossCombatConfig` (no mezclado con los close).
- [x] Estado `FarAttack01` en `ImmortalDemonic.controller`.
- [x] Elegirlo solo con chase, fuera del rango close y dentro de 10 m.
- [x] Trasladar raíz (cápsula + lock) con el arco.
- [x] Arco vertical 4 m → suelo, timed a `HitboxStartNormalized`.
- [x] Shake leve al aterrizar (`ThirdPersonFollowCamera.AddShake`).
- [x] La cápsula sigue al cuerpo en el slam.
