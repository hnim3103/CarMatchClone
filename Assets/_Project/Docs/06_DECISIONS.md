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

## Open: settle before V2
| Id | Question | Proposal |
|---|---|---|
| A | On a first win, which button gets +1 if several are tied for fewest? | In the order Undo, Shuffle, + Slot, Magnet |
| B | After 3 losses with nothing left, which button gets +1? | + Slot, because it works whenever the tray holds a car |
| C | Does pressing RETRY during a game count as a loss? | No, only a full tray counts |

## Open: implemented as proposed in V1, confirm or change
| Id | Question | Proposal (what the code does now) |
|---|---|---|
| E | Magnet: which cars of a group go first? | Grid: cars with a road out, then blocked ones, each in reading order (top-left first). Waiting row: left to right. Garages: file order, nearest the door first |
| F | + Slot: in what order do the moved cars stand in the waiting row? | Their tray order, left to right, appended after the cars already waiting |
| G | Shuffle: how hard does it try? | 24 random arrangements, each checked by the solver with a 4,000-state limit. "Unknown" counts as not winnable, so the board stays and no use is spent |

## Open: settle before V5
| Id | Question | Proposal |
|---|---|---|
| D | The five levels and their D values in section 5 of `03_LEVELS_AND_DIFFICULTY.md` | Use the table as it is. Level 1 already has the requested 2 colours |

## Not verified in the original game
- What happens on a double tap in front of a garage.
- Where a car goes when it is undone right after leaving the waiting row.
- The exact rule for changing a level on replay.

If one of these is verified later and differs from the docs, ask before changing anything.

## To ask the TA
- The grading table is not visible in the assignment PDF. The hidden text only shows weights of 25, 25, 15 and 20, plus "README, self-assessment 15%". Ask for the full version.

## Old mahjong project
No file or link yet. If it turns up, look only at its tray animation for reference; the tray rules are already written and tested.
