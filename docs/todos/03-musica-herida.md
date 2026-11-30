# Música herida y viñeta

Cuando la vida del Arcángel **baja de ~50 %**, la canción se desafina (1–2 semitonos hacia abajo), entra un poco de reverb y una viñeta UI oscurece desde los **bordes hacia el centro**. Al ~10 % HP el oscurecido llega casi al centro. Por encima de 50 % no hay efecto.

La pista está en `Assets/Audio/combat/The Argent Conclave.mp3` (no mover). El loop **no** arranca al entrar al volcán: espera a que [`BossMotor.ChaseArmed`](../../Assets/Scripts/Enemies/BossMotor.cs) pase a true (detección a 20 m, tras soltar `TutorialHoldsChase`). Durante el tutorial no hay música.

Índice: [00](00-indice.md). Mixer compartido con [01 SFX](01-sfx.md).

## Destino

| Qué | Dónde |
|-----|--------|
| Canción | `Assets/Audio/combat/The Argent Conclave.mp3` |
| Mixer | `Assets/Audio/GameAudioMixer.mixer` — grupo **Music** |
| Música | `Assets/Scripts/Audio/HurtMusic.cs` |
| Viñeta | `Assets/Scripts/UI/HurtPresentation.cs` |

Dueño: **jugador / UI**. La viñeta es UI, **debajo** de las barras de vida (no post-proceso URP: el volcán ya pelea por iGPU / SSAO).

## Comportamiento

```text
Health.Normalized
    → HurtIntensity = 0 si HP > 50 %
    → 0..1 entre 50 % y 10 % (al 10 % = 1)
    → pitch = 2 ^ (-semitonos / 12)     semitonos = lerp(0, 2, intensity)
    → reverb wet del grupo Music        0 en intensity 0
    → viñeta (alpha / radio interior)   bordes → centro
```

- 1 semitono ≈ pitch **0.944**; 2 semitonos ≈ **0.891**. Usar `AudioSource.pitch` (barato). **No** Pitch Shifter del mixer.
- Reverb: efecto **SFX Reverb** en el grupo Music; parámetro expuesto (`MusicReverb` o similar); wet 0 con HP alta.
- Viñeta: `Image` a pantalla completa (sprite radial oscuro / 9-slice de bordes). Primer sibling del canvas de combate (`LockOnCanvas`, `sortingOrder` 0 en [`LockOnReticleView`](../../Assets/Scripts/UI/LockOnReticleView.cs)) para quedar **detrás** de vida, curas y barra de Odio.
- Ambos scripts escuchan `Health.Changed` del Arcángel ([`Health`](../../Assets/Scripts/Combat/Health.cs)). El tutorial ya deja −20 HP: intensity baja al entrar, útil para probar.
- Pausa: mixer `AudioMixerUpdateMode.UnscaledTime` o que la música no se quede a medio pitch al `timeScale` 0. Ducking de Music al abrir pausa = opcional.

## Pendiente

- [x] Pista en `Assets/Audio/combat/The Argent Conclave.mp3` y un `AudioSource` 2D al grupo Music (loop, **parado hasta `ChaseArmed`**, no `playOnAwake` al entrar al volcán).
- [x] Mixer: grupo Music + `MusicVol`; `AudioMixerUpdateMode.UnscaledTime`. El SFX Reverb nativo del mixer no está en este editor: `AudioReverbFilter` en `HurtMusic` (wet 0 con HP alta).
- [x] `HurtMusic`: `HurtIntensity` desde `Normalized`; `pitch = Mathf.Pow(2f, -semitones / 12f)` con semitones 0–2; reverb según intensity.
- [x] `HurtPresentation`: Image full-screen detrás de las barras; radio/alpha según la misma intensity.
- [x] No URP Volume vignette.
- [x] Si HP vuelve a subir (cura), intensity baja y pitch/reverb/viñeta reculan.

## Verificación (al implementar)

Unity MCP: Play Volcán. Durante el tutorial **no** hay música (`TutorialHoldsChase`). Tras el tutorial, acercarse a 20 m del jefe: entra *The Argent Conclave*. El tutorial deja 80 HP → intensity 0 (hace falta bajar de 50 %). Bajar más HP (golpe del jefe o `SetCurrent`). Computer-use: viñeta **bajo** las barras; al curar (R) se retira.

## Sugerido

- [ ] Ducking de Music al abrir el menú de pausa (snapshot).

## Hecho

- [x] Curva HP → pitch / reverb / viñeta (este archivo).
