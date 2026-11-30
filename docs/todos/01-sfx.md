# SFX importantes (Scenario)

Solo efectos de sonido del prototipo en **Volcán**. Sin música (eso es [03](03-musica-herida.md)). Sin pasos, tela, loops de lava/viento ni “R sin cargas”.

Índice: [00](00-indice.md).

## Destino

| Clip | Carpeta |
|------|---------|
| Espada, golpe recibido, dodge, cura, muerte jugador | `Assets/Audio/SFX/Player/` |
| Trueno, (opcional) aggro jefe | `Assets/Audio/SFX/Ambient/` o `Enemies/` |
| Hover, click, lock-on | `Assets/Audio/SFX/UI/` |
| Muerte duende tutorial | `Assets/Audio/SFX/Enemies/` |

Scripts nuevos: `Assets/Scripts/Audio/` (pool + one-shots). Mixer: `Assets/Audio/GameAudioMixer.mixer` (grupos Master / Music / SFX / UI). El mixer lo puede crear este TODO o el [03](03-musica-herida.md); no duplicar.

## Pipeline Scenario (al implementar)

1. `recommend` con `capability="txt2audio"` y el evento en palabras (columna Prompt abajo).
2. `model_schema_get` del `model_id` (no hardcodear ids entre sesiones).
3. `model_run`: un evento por clip; **no music**; `wait=false` si el job es largo.
4. `jobs_wait` → `asset_display` (oír) → `asset_download` **sin** `format` → `curl -L` al path de la tabla.
5. Import en Unity (WAV/OGG). Unity MCP: Play Volcán. Computer-use: oír hover, whoosh, pared, trueno.

Prompting: fuente, material, acción, espacio; qué excluir. Variaciones = runs separados, no un clip largo.

## Núcleo

Variación en runtime: `AudioSource.pitch` ±0.05. Pool de emitters; **no** `PlayClipAtPoint` (no entra al mixer). Cada source a un grupo.

| ID | Evento | Prompt (punto de partida) | Cableado |
|----|--------|---------------------------|----------|
| `thunder_near_01` `thunder_near_02` | Trueno cerca ×2 | Close lightning strike crack, dry stone canyon, single event, no music, no rain | Ligar a destello de [`LightningStrikeLight`](../../Assets/Scripts/VFX/LightningStrikeLight.cs) / partículas de rayo; pick aleatorio |
| `thunder_far_01` `thunder_far_02` | Trueno lejos ×2 | Distant thunder rumble, delayed, low, volcanic air, single event, no music | Igual, variante lejana |
| `sword_whoosh` | Espada al aire | Single sword swing whoosh through air, dry, no impact, no music | Cada swing de [`PlayerAttack`](../../Assets/Scripts/Combat/PlayerAttack.cs) / hitbox al activarse |
| `sword_wall` | Espada vs pared | Sword blade hitting stone wall, sparks, dry, single hit, no music | Solo si [`SwordHitbox.TryHitWall`](../../Assets/Scripts/Combat/SwordHitbox.cs) reproduce VFX: **ignora suelo** (`normal.y > 0.7`, ~45° desde la vertical) |
| `sword_flesh` | Espada vs carne | Sword cutting flesh, short, dry, single hit, no music | [`SwordHitbox.TryHitEnemy`](../../Assets/Scripts/Combat/SwordHitbox.cs) al aplicar `Health.TakeDamage` |
| `player_hurt` | Recibir golpe | Angel grunt / body hit, short, dry, no music | [`PlayerHitReact`](../../Assets/Scripts/Player/PlayerHitReact.cs) / `Health.Damaged` del Arcángel |
| `dodge` | Esquive | Cloth/air dodge burst, short, dry, no music | [`PlayerDodge`](../../Assets/Scripts/Player/PlayerDodge.cs) al desplazarse |
| `heal_use` | Cura (R) | Soft teal heal chime, short, dry, no music | [`PlayerHealUse`](../../Assets/Scripts/Player/PlayerHealUse.cs) al gastar carga |
| `heal_pickup` | Recoger esfera | Pickup chime, short, dry, no music | [`HealPickup`](../../Assets/Scripts/Combat/HealPickup.cs) |
| `player_death` | Muerte jugador | Short death stinger, dry, no music | [`PlayerDeath`](../../Assets/Scripts/Player/PlayerDeath.cs) |
| `duende_death` | Muerte duende tutorial | Small creature death, short, dry, no music | `Health.Died` del duende idle |
| `ui_hover` | Hover UI | Subtle UI hover tick, very quiet, dry, no music | Botones menú / pausa / game over (`Select` / pointer enter) |
| `ui_click` | Click UI | UI confirm click, still short, a bit louder than hover, dry, no music | Submit de esos botones |
| `lock_on` | Lock-on (Q) | Short lock-on tick, dry, no music | [`PlayerLockOn`](../../Assets/Scripts/Combat/PlayerLockOn.cs) al fijar (no al soltar, o distinto si se oye mal) |

### Pendiente

- [x] Crear carpetas `Assets/Audio/SFX/{Player,Enemies,UI,Ambient}/` y el mixer si aún no existe.
- [x] Pool + one-shot en `Assets/Scripts/Audio/` (grupo SFX o UI según clip).
- [ ] Generar con Scenario cada fila del núcleo y guardar el archivo en su carpeta. Hechos: truenos ×4, whoosh, pared, carne, hurt. El plan free de Scenario cortó en `custom-generation` 50; dodge, heal, muerte, duende, hover, click y lock-on quedan cableados y silenciosos hasta que se renueve el cupo o se suba de plan en https://app.scenario.com.
- [x] Cablear: whoosh al swing; pared solo con VFX de pared; carne al hit; hurt/dodge/heal/muerte; truenos al rayo; hover/click UI; lock-on.
- [x] Pitch ±0.05 en one-shots de combate (no en UI hover).
- [x] Verificar: Unity MCP Play + computer-use (hover menú, swing aire, swing pared, golpe a duende, trueno). Whoosh/pared/trueno disparan sin NullRef. Hover/click siguen mudos por los clips que faltan.

## Fuera de este TODO (explícito)

No generar ni cablear:

- Pasos
- Foley de tela / ambiente menor
- Loops de lava o viento
- Feedback de “R sin cargas”

## Sugerido (no primera tanda)

Marcado aparte; no generar hasta terminar el núcleo.

- [ ] Aggro del jefe al armar chase (20 m, [`BossMotor`](../../Assets/Scripts/Enemies/BossMotor.cs))
- [ ] Whoosh de un ataque del jefe (sin voz)

## Hecho

- [x] Lista de clips y carpetas (este archivo).
