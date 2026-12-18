# 04. Implementation plan

Work in order. Tick a task only when its "Done when" line is true.

## V0. Setup (evening 15 Dec)
- [x] Install Unity 6000.4.7f1 with **Web Build Support** and **Android Build Support**.
- [x] ~~Unzip `CarMatch_Unity.zip`, then copy these docs into the project root (overwrite `README.md`; delete the Vietnamese docs and `NHAT_KY_AI.md` if present).~~ Not needed: decision 17.
- [x] Open the project. In Package Manager, install the package for your IDE: **Visual Studio Editor** or **JetBrains Rider Editor**. The project does not include one yet, so code completion will not work until then.
- [x] Preferences > External Tools: choose the IDE, press Regenerate project files.
- [x] Menu Car Match > Create Game Scene, press Play, set the Game window to 9:16.
- [x] Test Runner > EditMode > Run All.
- [x] Create a **public** GitHub repo. Check that `Library/`, `Temp/` and `Logs/` are not committed. `.meta` files must be committed.
- [x] Make a trial WebGL build, put it online, open it on a phone. **Deferred (16 Dec): do it before V7; V1 may start without it.** Done 18 Dec: online, opened on a phone by the user, no problems found.

**Done when:** the Console shows no errors, tests pass, and a link plays on a phone.
**Do not start V1 before V0 passes.** The project has never been opened in real Unity; this is the biggest risk.

WebGL settings: Gzip compression with **Decompression Fallback** on (GitHub Pages does not send compression headers), default canvas 540×960.

## V1. Rule fixes (morning 16 Dec)
- [x] Undo only for cars taken from the grid.
- [x] Garage cars can be tapped only after parking; lock input while a booster runs. Done in V5.5 (`GameController`).
- [x] Shuffle: prefer putting a car that completes a triple within reach; if no winnable arrangement is found, keep the board and the use.

**Done when:** cases L1–L14 and N1–N12 in `05_TEST_PLAN.md` pass.

## V2. Booster uses and progress (morning 16 Dec)
- [x] Settle questions A, B and C in `06_DECISIONS.md` first.
- [x] 3 uses per button for the whole game, rewards, saving, "Start over". Rules in `Core/Progress.cs`, saving in `Game/ProgressStore.cs`. The buttons themselves wait for a view.

**Done when:** cases T1–T8 pass.

## V3. Colours (midday 16 Dec)
- [x] Palette of 10, at most 5 per level, banned pairs, new colour set on replay. Core only (`Palette.cs`, `LevelVariant.Recolour`); screen colours and M4 wait for a view.

**Done when:** cases M1–M4 pass.

## V4. Difficulty and generator (afternoon 16 Dec)
- [x] Walled-in car check, D formula, careful player, variants.

**Done when:** cases D1–D6 pass.

## V5. Inspector tool and 5 levels (evening 16 Dec, morning 17 Dec)
- [x] Settle question D in `06_DECISIONS.md` first.
- [x] Build the tool described in section 7 of `03_LEVELS_AND_DIFFICULTY.md`. Menu Car Match > Level Tool; compiled against Unity's DLLs, not yet clicked through in the Editor.
- [x] Remake the 5 levels from the D table. Made with `Tools/LevelCli` (commands and seeds in its README); careless wins 100 / 88.8 / 71.9 / 42.1 / 16.9 %.
- [x] Add a temporary level 6 to prove no code change is needed, then delete it. Done 16 Dec with a temporary walled test level (id 0): it loaded and played in Play mode with no `.cs` change, then was deleted.
- [x] Warn in the level tool about boards with one forced order or with colours in clumps (added 18 Dec, decision 35).

**Done when:** all 5 levels are accepted, and level 6 ran without changing any `.cs` file.

## V5.5. Playable view (added 16 Dec, decision 25)
- [x] `GameController`: loads valid levels from `Resources/Levels` (skips invalid ones), first play with the file's colours, replays via `LevelVariant.PickForReplay`; taps to `Tap` / `TapWaiting`; boosters spend a use only when they ran; win/loss recorded and saved.
- [x] Plain view: cars, walls, garages with counts, tray (last slot blinks at 6/7), waiting row, 4 buttons with uses (dimmed when unusable), result panel with Retry / Next, Start over.
- [x] Garage car cannot be tapped until parked; input locked about 0.5 s while a booster runs (the blocked V1 item).
- [x] `SceneSetup` adds the controller; Play works at 9:16. Tested by the user in the Device Simulator on 16 Dec, after fixes from their playtest: no drawn waiting-row slots, camera tilted 30° (decision 26), cars centred in cells, triples push, merge, then pop.

**Done when:** levels 1–5 can be played in the Editor, won and lost, with all 4 boosters.

## V5.6. Menu (added 16 Dec, decision 27; details in `07_VISUAL_PLAN.md` §3)
- [x] `Menu.unity`: background gradient, title, one Play button (uGUI + TMP) that opens `Game.unity`; build order Menu (0), Game (1); `SceneSetup` can re-create both scenes. Tested by the user in Play on 16 Dec.

**Done when:** Play from Menu at 9:16 opens the saved level; Play straight from Game still works; the Console stays clear.

## V6. Playtest and feel (17 Dec)
- [ ] At least 2 people who have never played. Record them in the table in `05_TEST_PLAN.md`.
- [x] Tune car speed, squash and match effects. Check on a real phone. Phone checked by the user on 18 Dec.
- [x] Sound effects (`08_SFX_PLAN.md`, decision 31): 14 sounds (Kenney CC0, after the ElevenLabs takes were rejected), `SfxPlayer` wired to the existing events, a mute button.
- [ ] **Cut line** (`07_VISUAL_PLAN.md` §9): everything below only with time left, in this order.
- [x] Own Blender car with headlight-eyes, grille-mouth and 5 expressions (`07_VISUAL_PLAN.md` §4, decision 28).
- [x] Board, garage and tray art, then HUD icons and panel (§5, §6).
- [x] Squash and triple particles (§7).
- [ ] Symbols on car roofs for colour-blind players, only if testers confuse colours.

**Done when:** real players feel the difficulty rise, and win level 1 without instructions.

## V7. Submission (evening 17 Dec, morning 18 Dec)
- [x] README answers all 4 questions; AI log has 5–15 lines; assets are credited.
- [ ] APK, 1-minute video (the video is optional).
- [ ] Open the link in a private window on another machine. The repo opens without signing in.
- [ ] Name it `Code_Builder_FullName`, following the assignment's example `LA-999999_Builder_NguyenVanA`, and submit through the TA's link.

**Done when:** submitted before 12:00 on 18 Dec. That morning is for bug fixes only, no new features.

## If we fall behind
Cut in this order: Blender → APK → booster rewards → car swaps on replay (keep recolouring) → the shuffle button.
Never cut: core rules, 5 levels, solver, web link.
The assignment says 3 smooth levels beat 5 buggy ones.

## Risks
| Risk | Sign | Response |
|---|---|---|
| Does not run in real Unity | Red errors in the Console | Stop everything and fix that first |
| GitHub Pages cannot load the game | Stuck on the loading bar | Check Decompression Fallback, or use itch.io |
| Real difficulty differs from the simulation | Playtest order disagrees | Replace the level with the tool |
| Slow phones stutter on level 5 | Below 30 frames per second | Reduce effects first, then the number of cars |
| Out of time | V4 not done by the end of 16 Dec | Cut from the list above |

## Interview preparation (22–24 Dec)
- Practise adding a level with the tool from start to finish.
- Be able to explain: why Core is separate, how the solver works, why D, why garages are not random during play.
- Practise one quick change, such as car speed or tray size.
