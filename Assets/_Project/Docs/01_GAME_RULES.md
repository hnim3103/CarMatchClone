# 01. Game rules

**[Final]** means confirmed. **[Open]** means a proposal; see the matching item in `06_DECISIONS.md`.

## 1. Board
- The grid is at most 8 columns × 10 rows, in portrait. [Final]
- Each cell is empty road, wall, garage, or road with one car on it. A car takes one cell. [Final]
- Below the grid, from top to bottom: one empty row, the 7-slot tray, the 7-slot waiting row, 4 buttons. [Final]
- Cars have the same size in every level. The grid is always centred in the play area. The camera never zooms by level. [Final]

## 2. Taking a car
- Tap a car: it drives to the tray **only if a continuous empty road** (left, right, up, down) leads to the bottom row. One empty cell beside it is not enough. [Final]
- Cars leave the grid from any bottom-row cell that is not a wall. [Final]
- Blocked car: the phone vibrates lightly and the car shakes. Safari on iPhone cannot vibrate, so there the car only shakes. [Final]
- The player can tap another car while one is still driving. [Final]

## 3. Tray
- A new car goes directly **to the right of cars of the same colour** and pushes the rest to the right. If that colour is not in the tray, it goes to the end. [Final]
- Three cars of the same colour disappear and the others close up to the left. [Final]
- When exactly 1 slot is left, the last slot blinks red. [Final]

## 4. Winning and losing
- **Lose immediately** when the tray holds 7 cars without a triple. [Final]
- If the 7th car completes a triple, clear it first and keep playing. [Final]
- **Win** when the grid, garages, tray and waiting row are all empty. [Final]

## 5. Garages
- A garage shows how many cars are left inside, never their colours. [Final]
- When the cell in front of the door is empty, the next car drives out. [Final]
- The order of cars is stored in the level data. Nothing is random during play. [Final]
- A car leaving a garage **cannot be tapped until it has parked**, so a double tap never takes a car the player has not seen. [Final as proposed; not checked against the original game]

## 6. Boosters
Input is locked for about 0.5 seconds while a booster moves cars. A button that cannot be used is dimmed.

| Button | Effect | Not available when |
|---|---|---|
| Undo | The car just taken **from the grid** returns to its cell. A garage car that took its place goes back inside | That car was matched, has left the tray, or another booster was used since. Also after a car came back from the waiting row |
| Shuffle | Swaps the cars visible on the grid among themselves. Tray, waiting row and garages are untouched | Fewer than 2 cars on the grid |
| + Slot | Moves up to 3 cars from the right end of the tray to the waiting row | The tray is empty or the waiting row is full |
| Magnet | Takes the colour of the rightmost tray car and pulls in **just enough** cars to complete the triple | The tray is empty |

Final details:
- **Undo** goes back one step only.
- **Shuffle** prefers an arrangement the solver proves is still winnable. If none is found, **no use is spent and the board does not change**; the button only shakes.
- **+ Slot** works while the waiting row still holds cars. With fewer than 3 free places, it moves as many cars as fit.
- **Waiting row** cars never match on their own. Tapping one sends it back to the tray under the normal tray rules; the rest close up to the left.
- **Magnet** takes cars from the grid first (cars with a road out before others), then the waiting row, then garages (lowering the count shown). It can leave a hole with no road out; this exception is accepted.

## 7. Booster uses
- Start: **3 uses of each button for the whole game**, not per level. A used one is gone. [Final]
- **First** win of a level: +1 use for the button with the fewest left. [Final] Ties go in the order Undo, Shuffle, + Slot, Magnet. [Final, decision 20]
- Losing the same level 3 times in a row **while** every button is at 0: +1 use. [Final] For which button: + Slot. [Final, decision 21]
- Only a full tray counts as a loss; pressing RETRY does not. [Final, decision 22]
- Uses are saved the moment a button is pressed, so reloading the page does not give them back. [Final]
- A "Start over" button clears progress and restores 3 uses of each button. [Final]

## 8. Replaying a level
- The first play uses the exact colours in the file. [Final]
- From the first replay on: pick a variant that was checked in advance and change the colour set. Walls and garages stay in place. [Final]
- Never reuse the colour set that was just played. [Final]

## 9. Colours
- **At most 5 colours per level**, taken from a shared palette of 10. [Final]
- The number of cars of each colour, garages included, must be a multiple of 3. [Final]

| Letter in the file | Colour | Never in the same level as |
|---|---|---|
| A | Red | Orange, pink, brown |
| B | Blue | Cyan |
| C | Yellow | Orange |
| D | Green | Cyan |
| E | Purple | Pink |
| F | Orange | Red, yellow, brown |
| H | Pink | Red, purple |
| I | Cyan | Blue, green |
| J | White | |
| K | Brown | Red, orange |

`G` marks a garage, so it is never used as a colour.
