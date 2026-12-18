# 06. Decisions and open questions

## Settled
| # | Decision | Reason |
|---|---|---|
| 1 | Build Car Match | Controls are only taps, so it is easier to make smooth, yet wrong choices can still lose |
| 2 | Unity 6000.4.7f1, simple 3D shapes, WebGL submission | Graders only need to open a link |
| 3 | A car needs an open road to the bottom row | Observed in the original game |
| 4 | Immediate loss at the 7th car without a triple | Same |
| 5 | Garage order is stored; nothing random during play and no hidden help | Random cars during play cannot be guaranteed solvable |
| 6 | At most 5 colours per level from a palette of 10 | 5 per level: observed. 10 in the palette: our choice |
| 7 | Waiting row has 7 places; + Slot works while there is room | |
| 8 | No undo for cars from the waiting row | The player chose that move freely, so undoing it wastes a use |
| 9 | 3 uses per button for the whole game | The original counts uses per account and sells more for coins. This version has no coins, so a first win gives one instead |
| 10 | A shuffle that cannot help costs nothing | The player should not lose a use for no benefit |
| 11 | Replays change colours and swap a few deep cars | The original seems to do something similar; its exact rule is unknown |
| 12 | Level 1 has only 2 colours | It teaches the rules and cannot be lost |
| 13 | Difficulty follows a formula, not a feeling | See `03_LEVELS_AND_DIFFICULTY.md` |
| 14 | The tool is for the developer; "AI-made levels" means an algorithm | No outside service is called |
| 15 | No invented rules; ask when unclear | |
| 16 | All project material is in English | The developer works only in English |
| 17 | Start from a fresh Unity project; `CarMatch_Unity.zip` is not used | It was not available on 16 Dec. Core is written new, directly to the rules, so section 5 of `02_ARCHITECTURE.md` and the V1 "fixes" describe what to build, not what to fix |
| 18 | Everything of ours lives under `Assets/_Project` (Docs, Scripts, Tests, Resources/Levels); README sits at the repo root | Keeps our files apart from Unity template files |
| 19 | Core is split into `Board`, `Tray` and `GameState`; `GameState` raises events for one-off moments | Small classes with one job each; the view needs to know *why* a car vanished (pop vs. other), which comparing positions cannot tell |
| 20 | A: on a first win, ties for fewest uses go in the order Undo, Shuffle, + Slot, Magnet | Proposal accepted 16 Dec |
| 21 | B: the +1 after 3 losses with every button at 0 goes to + Slot | It works whenever the tray holds a car |
| 22 | C: RETRY is not a loss; only a full tray counts | Proposal accepted 16 Dec |
| 23 | D: the five levels follow the table in section 5 of `03_LEVELS_AND_DIFFICULTY.md` as written | Proposal accepted 16 Dec |
| 24 | "3 losses in a row **while** every button is at 0" is read strictly: a loss with any use left breaks the row; a win or a change of level also resets it | The rule's bold "while"; T4 and T6 |
| 25 | Add V5.5 "playable view" to the plan | No task built the view once the zip was dropped (decision 17); V6 and V7 need a playable game |
| 26 | Camera tilts 30° toward the player (orthographic); the level stays flat | The user wants car fronts visible so cars can later carry faces and emotions. Faces will be our own design, not copied from any film or from the original game (hard rule 8) |
| 27 | Visual plan `07_VISUAL_PLAN.md` accepted; licence path A: own Blender car, original or CC0 props, no Asset Store files in the repo | The repo is public; the Asset Store EULA allows assets inside a built game, not redistributing the files. Own models also fit square cells |
| 28 | Car faces: headlight-eyes and a small grille-mouth on the tray-facing front; nothing on the windshield | Visible through the 30° tilt (decision 26) and clearly our own design, not Pixar's windshield eyes |
| 29 | URP Simple Lit, one warm key light plus ambient, no outline | Cheapest to make and to run on WebGL; toon only if a phone comparison shows it reads better |
| 30 | Game HUD stays IMGUI (restyled); the new menu uses uGUI + TMP | Moving the HUD now risks the deadline; the menu is new, so it can start on uGUI |
| 31 | Sound plan `08_SFX_PLAN.md` accepted; the core sounds (tap, park, blocked, merge, win, lose, button) sit above the visual cut line in V6, booster and garage sounds below it | Sound gives more feel per hour than art. All 14 shipped together. The ElevenLabs takes sounded poor in Play, so they were swapped for Kenney CC0 clips (user's choice, 16 Dec) |
| 32 | Cars show eyes only when they have a road out; cars turn and follow cells through a lane above the tray | The user asked to see at a glance which cars can move and to see their route into the tray |
| 33 | Accepted cars depart concurrently and yield in tap order. Drops wait for a physically empty pad. | The user chose a brief pass through a younger car over deadlock on a one-car-wide road. |
| 34 | Cars reach the tray in the order they were tapped: an earlier car speeds up (at most 2 times) and a later one may not drop before it | A later car with a shorter road parked first and left an empty slot waiting for the earlier one. Parked cars open a slot only for the next arrival, just before it drops. Triples and tray closing are faster too. A limit of 3 times looked too fast in play; the order does not depend on the speed |
| 35 | The level tool warns when more than 20% of choices have only one safe car, when there is no choice at all, and when fewer than 1% of shuffles have as many same-colour neighbours. It never rejects a level for this | Win rates alone can pass a board with one forced order or with its colours in clumps. The limits are our estimate until real players have tested them |

## Open: implemented as proposed in V1, confirm or change
| Id | Question | Proposal (what the code does now) |
|---|---|---|
| E | Magnet: which cars of a group go first? | Grid: cars with a road out, then blocked ones, each in reading order (top-left first). Waiting row: left to right. Garages: file order, nearest the door first |
| F | + Slot: in what order do the moved cars stand in the waiting row? | Their tray order, left to right, appended after the cars already waiting |
| G | Shuffle: how hard does it try? | 24 random arrangements, each checked by the solver with a 4,000-state limit. "Unknown" counts as not winnable, so the board stays and no use is spent |

## Not verified in the original game
- What happens on a double tap in front of a garage.
- Where a car goes when it is undone right after leaving the waiting row.
- The exact rule for changing a level on replay.

If one of these is verified later and differs from the docs, ask before changing anything.

## To ask the TA
- The grading table is not visible in the assignment PDF. The hidden text only shows weights of 25, 25, 15 and 20, plus "README, self-assessment 15%". Ask for the full version.

## Old mahjong project
No file or link yet. If it turns up, look only at its tray animation for reference; the tray rules are already written and tested.
