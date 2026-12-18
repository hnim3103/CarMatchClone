# 05. Test plan

"Auto" is a test in the Test Runner. "Manual" is checked by playing.

## Core rules
| Id | Situation | Expected | How |
|---|---|---|---|
| L1 | A car has an empty cell beside it but no road to the bottom row | Not taken; it shakes and the phone vibrates | Both |
| L2 | The road winds around many cars | Takes the shortest road, never through a car or wall | Both |
| L3 | A car enters a tray that already holds its colour | Stands directly right of that colour | Auto |
| L4 | Tray at 6/7 | Last slot blinks red | Manual |
| L5 | The 7th car makes no triple | Immediate loss | Auto |
| L6 | The 7th car completes a triple | Cleared, play continues | Auto |
| L7 | Tap many cars quickly | No car is lost or stuck | Manual |
| L8 | Double tap the cell in front of a garage | Only one car is taken | Manual |
| L9 | The cell in front of a garage is empty at the start | A car comes out at once and the count drops by 1 | Auto |
| L10 | Tap after the game has ended | Nothing happens except on the result panel | Manual |
| L11 | Grid is empty but cars are waiting | Not won yet | Auto |
| L12 | 4×3 grid and 8×10 grid | Same car size, grid centred | Manual |
| L13 | Tap near the border of two cells | Takes the car under the finger | Manual |
| L14 | Rotate or resize the browser window | No part of the screen is cut off | Manual |

## Boosters
| Id | Situation | Expected |
|---|---|---|
| N1 | Undo after a garage car took the cell | Garage car goes back inside, count rises by 1 |
| N2 | Undo after a match | Button dimmed |
| N3 | Undo after returning a car from the waiting row | Button dimmed |
| N4 | Undo twice in a row | The second one does nothing |
| N5 | Undo while the car is still driving | The car returns to its own cell |
| N6 | + Slot with 1 place left in the waiting row | Moves exactly 1 car |
| N7 | + Slot with a full waiting row | Button dimmed |
| N8 | Magnet with 1 car of that colour in the tray | Pulls in 2 cars, blocked ones included |
| N9 | Magnet at 6/7 when 2 more cars are needed | Cleared, not counted as a loss |
| N10 | Magnet when the missing car is in a garage | Taken out, count drops |
| N11 | Shuffle when nothing can help | Button shakes; board and uses unchanged |
| N12 | Press all 4 buttons at random while cars fly | Total number of cars stays right, nothing gets stuck |

## Uses and progress
| Id | Situation | Expected |
|---|---|---|
| T1 | First launch | 3 uses of each button |
| T2 | Use a button, then reload the page | The use is still spent |
| T3 | Win a level that was already won | No reward |
| T4 | Lose 3 times with uses left | No reward |
| T5 | Lose 3 times with none left | +1, loss streak back to 0 |
| T6 | Lose twice, win, lose once | No reward for the streak |
| T7 | Private window, or saving is blocked | Still playable, only progress is forgotten |
| T8 | "Start over" | Level 1, 3 uses of each button |
| T9 | "Retry" at the top left during a level | Asks "Restart this level?". Cancel goes back to the same board. Retry: the same level starts again; progress stays, used boosters stay used, and it does not count as a loss |

## Colours
| Id | Situation | Expected |
|---|---|---|
| M1 | A file with 6 colours or a banned pair | Error reported, level skipped, other levels still play |
| M2 | Replay 50 times | Always valid, never the colour set just used |
| M3 | Recolour a level | Which cars match each other does not change |
| M4 | All 10 colours on a phone | Easy to tell apart in normal light |

## Difficulty and data
| Id | Situation | Expected |
|---|---|---|
| D1 | A board with a walled-in car | Rejected before the solver runs |
| D2 | Compare the solver with trying everything on small boards | Same answers |
| D3 | Play the solver's solution with the real rules | Wins |
| D4 | Boards with 2 or 3 colours | Can never be lost |
| D5 | Measure D twice with different seeds | Win rates differ by less than 3 points |
| D6 | Edit a level after making its variants | The tool reports the variants as out of date |

## Devices
Minimum: Chrome on a computer, Chrome on Android, Safari on iPhone. Without an iPhone, ask a friend to open the link.

## Playtest table
Give no instructions. Only watch and take notes.

| Player | Level | Losses before winning | Time | Boosters used | Where they were confused |
|---|---|---|---|---|---|
| | 1 | | | | |
| | 2 | | | | |
| | 3 | | | | |
| | 4 | | | | |
| | 5 | | | | |

Compare the **order** of difficulty between levels. 2–3 players are too few to compute D for real people.

## Merge stress simulation

Open the Game view and keep it visible. In Test Runner > PlayMode, run `MergeStressTests`. The test taps through every level at intervals of 1, 3, and 6 frames. Check that each drop stays in its column and visible cars show sad faces on loss. The summary counts a moving older car passing a yielding younger one once per overlapping pair per frame. All other overlaps, including crossings between samples, are violations except during convergence and pop within the same trio. An unparked car that stays still for 90 consecutive frames produces a `stalled` violation. A run that fails to settle within 1,500 frames also reports a timeout. Read `Temp/MergeSim/report.txt` for violations and per-run outcomes, and open the PNGs in the same folder to inspect merges and first violations. Each run replaces the previous evidence.
