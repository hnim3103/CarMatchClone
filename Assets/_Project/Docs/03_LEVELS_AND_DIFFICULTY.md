# 03. Levels, solver and difficulty

## 1. Level data
Each level is one file: `Assets/_Project/Resources/Levels/level_XXX.json`. Format example (the numbers in `report` are only illustrative):

```json
{
  "id": 3,
  "traySize": 7,
  "rows": [
    "AG.B",
    "B.#A",
    "ABBA"
  ],
  "garages": [
    { "x": 1, "y": 0, "dir": "Down", "cars": "BBAACCC" }
  ],
  "variants": [
    { "rows": ["BG.A", "B.#A", "ABBA"], "garageCars": ["BBAACCC"] }
  ],
  "report": { "carelessWin": 0.71, "carefulWin": 0.97, "d": -0.9, "contentHash": "..." }
}
```

| Field | Meaning |
|---|---|
| `rows` | First row is the top, last row is next to the tray. `#` wall, `.` road, `G` garage, any other letter is a car colour |
| `garages` | `x`, `y` count from the top-left corner, starting at 0. `dir` is the side cars come out of: Up, Down, Left, Right. `cars` is the order they come out |
| `variants` | **To be added.** Other checked arrangements, used for replays |
| `report` | **To be added.** Measurements written by the tool. The game does not read it |

The existing fields `undoUses`, `shuffleUses`, `addSlotUses` and `magnetUses` will be removed, because uses are counted for the whole game.

The tool must report an error, and the game must skip the level, when: rows differ in length; the grid exceeds 8×10; a character is unknown; a colour count is not a multiple of 3; there are more than 5 colours; a banned colour pair appears; a garage faces a wall or the outside; two garages share one front cell; a car is walled in.

## 2. Solver: can the level be won?
It tries orders of taking cars, steps back at a dead end and remembers that dead end (depth-first search).

```
Solve(state):
  won → SOLVABLE;  tray full → lost
  known dead end → lost
  state limit exceeded → UNKNOWN
  find cars with a road out (BFS from the bottom row)
  try first: colours that can complete a triple now → colours already in the tray → the rest
  every car loses → remember as a dead end
```

- **The tray need not be remembered:** the cars already taken determine it, because each colour leaves its count modulo 3.
- **Unknown means rejected.** Only levels with an actual solution are accepted.
- **Check for walled-in cars first.** With those boards removed, the solver reached an answer on all 2,502 test boards.
- The solver knows the garage order, so it cannot say whether a level is *fair*. Section 4 covers that.

## 3. Difficulty formula
> **D = ln( (losses + 0.5) ÷ (wins + 0.5) )**

Measured with the **careless** player: it does not look ahead and does not know garage colours. It prefers colours that can complete a triple now, then colours already in the tray, and otherwise picks at random. It plays 3,000 games. The 0.5 avoids division by zero.

- D = 0 means wins and losses are equal. Higher D is harder.
- Each level adds **1.3**, so the ratio of losses to wins grows about 3.7 times.
- Accept a level when its win rate is **within 3 percentage points** of the target. With 3,000 games the standard error is below 1 point.

### Why measure instead of computing from colours and cars
Tested on 2,500 boards with 4–5 colours. Share of difficulty explained on boards not used to fit the formula (R²):

| Factor | R² |
|---|---|
| Number of cars | 0.04 |
| Number of colours | 0.11 |
| Average depth (cars to move before a car can be taken) | 0.29 |
| Fewest tray slots needed to win | 0.33 |
| Share of cars in garages | 0.35 |
| All of these, plus cars available at the start | 0.56 |

Use these factors only to steer the generator. To make a level harder: put more cars in garages, narrow the roads, bury needed cars deeper. A bigger grid adds little by itself.

### What one change does
Measured on 18 Dec: 60 random solvable boards per row, 400 careless games per board. Start: 6×7 grid, 5 colours, 1 garage of 3 cars, 20% walls. Only the named setting changes.

| Change | Typical (median) careless win rate | Middle half of the boards |
|---|---|---|
| None | 84% | 68–97% |
| 3 colours | 100% | 100% |
| 4 colours | 100% | 94–100% |
| No walls | 99% | 96–100% |
| 10% walls | 96% | 87–99% |
| 30% walls | 76% | 55–93% |
| No garage | 89% | 73–96% |
| 3 garages | 75% | 47–93% |
| 1 garage of 9 cars | 71% | 36–86% |
| 8×10 grid | 91% | 82–97% |

- The fifth colour and the walls matter most, then hidden cars. A bigger grid alone makes a level **easier**, because more cars are free to leave.
- Boards with the same settings differ widely. The settings make hard boards possible; the D target picks them. That is why each level is chosen by its measured win rate.

## 4. The careful player: hard, or just luck?
For each possible move, this simulated player imagines 16 outcomes, reshuffling the colours still hidden in garages each time, then picks the move that wins most often. It never sees the real order.

- Screening: 40 games. Final check: 100 games.
- If the careful player also loses often, the level depends on luck. Reject it even if the solver says it is solvable.

## 5. The five levels
| Level | Colours | Grid | Garages | Teaches | D | Careless wins | Careful wins, at least |
|---|---|---|---|---|---|---|---|
| 1 | 2 | 4×3 | 0 | Tapping, matching 3 | cannot lose | 100% | 100% |
| 2 | 4 | 5×6 | 0 | Blocked cars, opening roads | −2.2 | 90% | 95% |
| 3 | 5 | 6×7 | 1 | Garages | −0.9 | 71% | 95% |
| 4 | 5 | 7×8 | 2 | Narrow roads | +0.4 | 40% | 90% |
| 5 | 5 | 8×10 | 3–4 | Everything together | +1.7 | 15% | 80% |

- With a 7-slot tray, 2 or 3 colours **cannot lose**: each colour leaves at most 2 cars, so at most 4 or 6 in total.
- That is why level 2 needs 4 colours to offer any challenge.
- A trial search found matching boards for levels 2 to 5, at 1–12 seconds per board, outside Unity and with 20 careful games. In the Editor with 100 games it will take longer.

## 6. Accepting a level
1. The data is valid and no car is walled in.
2. The solver finds a solution without boosters.
3. The careless win rate is within 3 points of the target.
4. The careful player reaches the minimum.
5. Make about 10 variants by swapping a few cars in the top half of the grid and in garages. Each variant must pass steps 1, 2 and 4 and stay within 5 points of the original. If too few pass, replays only change colours.
6. Real people play it. **If they disagree with the simulation, trust the people.**

The tool also warns, without rejecting, about boards with too few safe choices or with colours in clumps (decision 35).

Variants must be made in the tool. A quick check during play with 300 games was tried: on the draft of level 4, only 26 of 40 variants were really within 5 points.

## 7. Requirements for the Inspector tool
The user is the developer, not the player.

- **Paint by hand:** choose the grid size, choose a brush (wall, road, car of each colour, garage and direction), paint cells. Edit the order of cars in each garage.
- **Generate:** enter colours, grid size, garages, cars per garage, wall percentage, target D and seed. One button makes a level. This is an algorithm and calls no outside AI.
- **Check:** show pass or fail for each step in section 6, with D and the reason for any failure.
- **Variants:** one button remakes them. If the level changed since the last measurement (compare `contentHash`), show "out of date".
- **Save:** write straight to the JSON file. Refuse to overwrite with invalid data.
- Long jobs need a progress bar and a cancel button.
- A hand-painted level may be saved without meeting its D target, but it must have a solution.
