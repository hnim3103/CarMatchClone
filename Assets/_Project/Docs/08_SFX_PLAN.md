# 08. Car Match sound plan

Short, toy-like sound effects that confirm every tap and celebrate every match. Every sound is our own: generated with ElevenLabs sound effects from the prompts below, with nothing taken from the original game (hard rule 8). This plan follows the same rules as `07_VISUAL_PLAN.md`: the view never decides a rule, there is one branch per step, and the user tests in Play before each push.

## 1. Sound direction

- **Feel:** a toy car set on a tabletop. Sounds are plastic, rubbery and bright, never realistic engines or traffic. They are short (0.1–0.6 s), except the win and lose jingles.
- **Family:** all sounds share one key and timbre, so prompts reuse the same words ("cartoon toy car", "bright", "plastic", "no music", "no voice").
- **Loudness:** normalise every clip to about −16 LUFS with peaks at −1 dBFS before import. Frequent sounds (tap, park) sit 4–6 dB below rare ones (merge, win).
- **Variation:** sounds that repeat many times per level (tap, park) get 3 takes each and ±5 % random pitch, so they never sound like a machine gun.

## 2. Sound list

Every sound is triggered by an event that already exists. No new rule code is needed.

| Id | When it plays (existing hook) | Takes | Length | ElevenLabs prompt |
|---|---|---|---|---|
| `tap_go` | `GameState.CarLeftGrid` | 3 | 0.3 s | cartoon toy car quick rev and zoom away, bright plastic, short, no music |
| `park` | `BoardView.CarArrived` for a tray car | 3 | 0.15 s | small plastic toy car clicking into a slot, soft thunk, short |
| `blocked` | `GameState.CarBlocked` (with the shake) | 1 | 0.25 s | tiny cartoon car horn double beep, annoyed, short |
| `merge` | start of `BoardView.Merge` pop | 1 | 0.4 s | three toy cars bumping together then a bright pop and sparkle chime, short |
| `tray_warn` | tray reaches 6/7 (start of the blink) | 1 | 0.4 s | soft cartoon warning boop, two low notes, gentle not alarming |
| `garage_out` | `GameState.CarLeftGarage` | 1 | 0.35 s | small toy garage door rolling up quickly, plastic rattle |
| `undo` | Undo ran | 1 | 0.35 s | cartoon rewind whoosh, short reverse swish |
| `shuffle` | Shuffle ran | 1 | 0.5 s | playful card shuffle whoosh with light plastic clatter |
| `add_slot` | + Slot ran | 1 | 0.3 s | satisfying mechanical click and unlock pop, toy-like |
| `magnet` | Magnet ran | 1 | 0.5 s | cartoon magnet zap pulling small metal toys, rising zing |
| `nope` | booster pressed but could not run (`Hud.Shake`) | 1 | 0.2 s | soft dull cartoon bonk, short, muted |
| `button` | any HUD or menu button (Play, Retry, Next, Start over) | 1 | 0.1 s | soft bubbly UI button click |
| `win` | result panel opens, won | 1 | 1.5 s | short happy cartoon victory jingle with toy car horn honk at the end, bright, no voice |
| `lose` | result panel opens, lost | 1 | 1.2 s | short sad cartoon trombone wah wah with a deflating toy horn, gentle, no voice |

`win` and `lose` play when the panel opens, so they also wait for `BoardView.IsBusy` (see `02_ARCHITECTURE.md`).

Music is out of scope. A quiet looping background track can be added after V7 if wanted.

## 3. Generation steps (ElevenLabs)

1. **Authorize the ElevenLabs connector first** in the claude.ai connector settings. Generations spend the user's ElevenLabs credits.
2. Generate one sound first (`tap_go`). The user listens and approves the style before the rest are made, like the car preview in `07_VISUAL_PLAN.md`.
3. Generate the rest in one batch from the prompts above. Generate each take once; a retry costs credits again.
4. Pick the best take per id. Trim the silence at the start (the sound must start on the tap) and add a 10 ms fade-out.
5. Normalise the loudness. ffmpeg is **not** installed on this machine: use Audacity (Effect > Loudness Normalization), or install ffmpeg and run `ffmpeg -i in.wav -af loudnorm=I=-16:TP=-1 out.wav`.
6. Save as `Assets/_Project/Audio/Sfx/<id>_<n>.wav` (mono, 44.1 kHz), plus `Assets/_Project/Audio/Sfx/SOURCES.md` listing each file, its prompt, the date and "ElevenLabs sound effects".

**Licence:** check the user's ElevenLabs plan terms before shipping. Some plans require attribution or limit commercial use. Credit "Sound effects generated with ElevenLabs" in the README either way.

## 4. Unity setup

**Import settings** (all clips): Force To Mono on, Load Type *Decompress On Load*, Compression *Vorbis* quality 50, Preload Audio Data on. Budget: all sounds together **under 1 MB** in the build.

**Mixer:** one `Assets/_Project/Audio/Main.mixer` with groups `Master ← {SFX, UI}`. Volumes are set in dB on the groups, never per clip. Add a Limiter on Master as a safety net only.

**Code (Game layer only):**

| File | Job |
|---|---|
| `Scripts/Game/SfxId.cs` | enum of the ids in §2 |
| `Scripts/Game/SfxBank.cs` | ScriptableObject: id → clip takes, volume (dB), pitch variation |
| `Scripts/Game/SfxPlayer.cs` | pool of 8 `AudioSource`s on the SFX group. `Play(SfxId)` picks a random take and pitch; when the pool is full, the oldest voice is reused, so there is no leak |
| `Scripts/Game/GameController.cs` | subscribes `SfxPlayer` to the existing events in §2. Rules stay in Core |
| `Scripts/Game/Hud.cs` | one speaker button (mute on/off), saved in PlayerPrefs `carmatch.sound.v1` |

**WebGL:** browsers block audio until the first user tap. The menu's Play button is that tap, so no extra unlock screen is needed. Check that the first `tap_go` is heard in the hosted build.

**As built (16 Dec):** simpler than the table above, and the same behaviour:
- No `.mixer` asset and no ScriptableObject bank. `SfxPlayer` loads every clip in `Resources/Audio/Sfx` and groups them by file name (`<id>_<take>`), so adding a take needs no code. Volumes are a small table in `SfxPlayer`, and mute sets `AudioListener.volume`.
- The ElevenLabs takes were judged too poor in Play and the free plan was then closed, so the clips are now **Kenney CC0** sounds (Interface Sounds, Impact Sounds, Digital Audio), renamed to `<id>_<take>.ogg`. The list is in `Resources/Audio/Sfx/SOURCES.md`; the prompts above are kept only as a record. The per-sound volume table balances them.
- The merge sound plays when the three cars pop (`BoardView.TriplePopped`), not when the triple is detected.

## 5. Done when

- In Play: every row of §2 is heard at the right moment. Fast taps don't cut sounds off badly or stack them up loudly. Mute silences everything and is remembered after a reload.
- On a phone (WebGL): sound works after the first tap and doesn't lag behind the action by a noticeable amount.
- The build's audio stays under 1 MB. `SOURCES.md` and the README credit are written.

## 6. Order and estimate

| Step | Hours |
|---|---|
| Approve the style with 1 sample, then generate and pick the rest | 0.5–1 |
| Trim, normalise, import, mixer | 0.5 |
| `SfxPlayer`, bank, wiring, mute button | 1–1.5 |
| Phone check in WebGL | 0.25 |

**Proposal:** sound gives more feel per hour than art, so the core set (`tap_go`, `park`, `blocked`, `merge`, `win`, `lose`, `button`) goes **above** the visual cut line in V6. The booster and garage sounds go below it, with the car art. This needs the user's OK (decision 31).
