# AI log

Keep it to 5–15 lines. Fill in the last column yourself, with what really happened.

| Task | Tool | What the AI did | What I had to fix |
|---|---|---|---|
| Choosing a game | Claude | Compared the 3 games, suggested Car Match | |
| Rules and solver | Claude | Wrote GameState, Solver and the simulated player from the rules I described | |
| Boosters and garages | Claude | Wrote Undo, Shuffle, + Slot, Magnet and garages | |
| Unity view | Claude | Wrote drawing, motion and camera code | |
| Difficulty formula | Claude | Proposed D and tested it on 2,500 random boards | |
| Docs and plan | Claude | Wrote the docs from my decisions | |
| Project setup | Claude | Made assembly definitions, folders, .gitignore, fixed doc paths | |
| V0 setup | Claude | Portrait and WebGL settings, removed template files, wrote the Create Game Scene menu and LevelCli | |
| V1 first slice | Claude | Wrote LevelData checks, the road search, the Board/Tray/GameState split with events, and the failing tray tests; I wrote the tray rules (insert, triple clear, win) | Claude's `CarTaken?.Invoke(car, Tray.Add(car))` skipped Tray.Add when nothing listened; tests caught it |
| V1 garages | Claude | Wrote the Garage class, the L9 tests and finished ReleaseGarages and IsWon at my request; I wrote the PlaceCar check | My PlaceCar called itself instead of storing the car (endless recursion); Claude caught it in review |
| V1 boosters | Claude | Wrote the waiting row, Undo, + Slot, Magnet, Shuffle and the solver with 21 tests | |
| V2 uses and progress | Claude | Wrote Progress (uses, rewards, loss row, start over), saving and 11 tests after I settled A–D | |
| V3 colours | Claude + Codex | Claude wrote the palette and recolouring; Codex added the palette and banned-pair checks and tests M1–M3 from Claude's spec; Claude reviewed it | |
| V4-A difficulty data | Codex | Added permanent-obstacle validation, level variants and hashing, solver move replay, and difficulty data tests | |
| V4-B difficulty measure | Codex | Wrote the careless and careful players, the D formula and D5 from Claude's spec | Claude's review caught the careful player peeking at the real next garage car (shuffle came after the move) |
| V4-C acceptance, variants, generator | Codex | Wrote the acceptance steps, variant maker and generator with 18 tests from Claude's spec; Claude reviewed | |
| V5-A levels | Codex | Added seeded generation and report freshness to LevelCli and measured the five-level progression | |
| V5-B level tool | Codex | Built the Editor window for painting, generating, checking and saving levels and replay variants | |
| V5.5 playable view | Codex | Implemented the board, car motion, HUD and WebGL haptics against GameController | |
| V5.5 view fixes | Claude | Fixed what the user found in Play: hid waiting-row slots, tilted the camera, centred cars (measured from a screenshot), reworked the triple animation | The user saw a third car "go to the end": the pair vanished before it landed. The user then described the push, merge, pop order |
| Visual plan | Codex | Wrote `07_VISUAL_PLAN.md` from Claude's spec and Claude's scan of the user's Asset Store downloads | Claude flagged that Asset Store files cannot go into the public repo; the plan leaves the licence choice to the user |
| V5.5 road and result fixes | Claude | Cars follow Core's shortest road to the exit (new `CarLeftGrid` event, 2 tests); result panel waits for `BoardView.IsBusy` | The user saw cars slide straight through the grid and the result panel cover the last merge, and asked for a rule so future animations cannot repeat it |
| V6 sound effects | Claude | Wrote the sound plan, generated 18 takes with ElevenLabs (prompts in `08_SFX_PLAN.md`), wrote `SfxPlayer` and the mute button | The user asked for ElevenLabs sounds; the free plan's per-minute limit stopped 3 of them, which were retried one at a time |
| V5.6 menu | Codex | Extended the scene generator with a gradient title menu and a Play button that opens Game | |
| V6 car model | Codex | Scripted an original toy car, five headlight expressions and Blender previews for visual approval | |
| V6 car integration | Codex | Enlarged the phone-size face and connected the car model and five expressions to board events | |
| V6 car movement | Codex | Used Core road availability for eyes and animated turns, lane driving and parking in the view | |
| V6 board art | Codex | Styled roads, walls, garage exits and counts, and tray pads under a warm runtime key light | |
| V6 merge stress simulation | Codex | Added a PlayMode mouse simulation that records frame-level visual violations and PNG evidence across all levels. | |

## Notes for the last column
These really happened. Pick the relevant ones, put them in your own words, and delete this section before submitting.

- The AI allowed undo for cars from the waiting row. You pointed out that this wastes a use.
- The AI counted booster uses per level. You changed it to the whole game, like the original.
- The AI made levels with up to 10 colours. You limited each level to 5.
- The AI set difficulty targets by estimate. You asked for a formula.
- The first version had a bug: a double tap in front of a garage took a car the player had not seen yet.
| V6 sounds swap | Claude | Replaced the ElevenLabs takes with Kenney CC0 clips picked by name per event, listed in `SOURCES.md` | The user found the generated sounds poor; picks were made without listening, so the user judges them in Play |
| HUD buttons fix | Claude | Found the HUD buttons did nothing in Play while board taps and the uGUI menu worked; moved HUD clicks to the Input System pointer (`Hud.Press`), OnGUI only draws | The user reported every in-game button dead; not reproducible from the bridge, so the user confirms in Play |
| V6 full visual pass | Codex | Generated original paving, HUD skins and glyphs, built road curbs and a divided tray, and restyled the gameplay HUD and panels |
| Fast-tap merge fix | Claude | Found that taps during a merge laid the tray out as if the trio were already gone, so cars drove onto the merging cars; now the merging trio keeps its slots until the pop, a car tapped meanwhile heads for the next free slot, and when the gap closes it re-aims and turns on its way (it never stops to wait) | The user saw bugs when tapping fast into a tray with a triple and described the original game's behaviour; a first try that made cars wait in the lane was wrong |
| Traffic and crowded tray | Claude | Recorded the PlayMode stress run with OBS and read the frames: cars drove through each other in the exit column and the lane, and a busy tray put two cars in one slot; added queueing behind the car ahead and a lane wait used only when the tray has no room beside a merge | The user asked for a recorded simulation after reporting fast-tap bugs |
| Race fixes after second recorded run | Claude | Second run showed queueing deadlocks (a car waiting on its way into the tray while a merge waited for it) and tray overlaps from slots assigned to where cars would go rather than where they are; queueing now only on road legs and never behind a waiting car, crowded trays keep parked cars' real slots, tray slides move at a steady speed | The user asked to treat the bugs as race conditions |
| Fast-tap tray and lane | Codex | Concurrent departures follow Core take order on the road and lane. Drops wait for physical pad clearance. The stress test reports priority passes, other overlaps and 90-frame stalls separately. | The user accepted brief priority passes to prevent head-on deadlock. |
| Lane stalls after run 6 | Codex + Claude | Codex found lane entry reserved the whole tray row and road travel reserved older cars' full future routes, so columns waited beside empty pads; it narrowed both and the stress test now reports full-tray waits separately from stalls. Codex ran out of credits before reporting; Claude verified with the replay harness (135 cases: 0 stalls, 0 other overlaps, 14 priority passes) | Finished and verified the unreported change |
| V6 feel pass | Claude | Made the landing squash visible and added a burst of 8 coloured blocks per triple; the result screen waits for it and the stress test checks one burst per triple | |
| Tap-order arrival and game speed | Claude + Codex | Measured empty reserved slots in a headless replay, then debated: Claude found slots were reserved too early, Codex showed that predicted arrival times alone cannot guarantee order and wrote the version we kept. Removed an earlier hidden speed-up of up to 10 times. Catch-up limit lowered from 3 to 2 times after play. Undo, Shuffle and + Slot moves are 2.5 times faster | The user spotted the empty slots, asked for tap-order speeds and a faster game, then found the cars too fast and named the catch-up as the cause |
