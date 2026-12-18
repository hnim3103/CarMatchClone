# 02. Architecture

## 1. Three layers
```
Core   (plain C#)           rules, solver, difficulty, generator
  ↑
Game   (Unity)              drawing, motion, input, saved progress
  ↑
Editor (Unity Editor only)  tool to make and check levels
```
A lower layer knows nothing about the layers above it. `CarMatch.Core.asmdef` sets `noEngineReferences`, so using `UnityEngine` in Core by mistake does not compile.

**Why split it:** the solver runs the game's own rules, so the two can never disagree, and rule tests need no scene.

## 2. Target file list
`CarMatch_Unity.zip` was never available (decision 17), so none of these exist yet; they are built from scratch, already following the rules. Today only the assembly definitions, `Core/GameConstants.cs` and one EditMode test exist.

| Assembly | Folder | Notes |
|---|---|---|
| `CarMatch.Core` | `Scripts/Core` | `noEngineReferences` |
| `CarMatch.Game` | `Scripts/Game` | References Core, the Input System and uGUI |
| `CarMatch.EditorTools` | `Scripts/Editor` | Editor only |
| `CarMatch.Tests.EditMode` | `Assets/_Project/Tests/EditMode` | NUnit, references Core |

Paths are relative to `Assets/_Project/Scripts` unless they start elsewhere.

| File | Job |
|---|---|
| `Core/LevelData.cs` | JSON structure of a level and its data checks |
| `Core/GameState.cs` | Runs one game: coordinates Board and Tray, win and loss, events for the view |
| `Core/Board.cs` | The grid: cells, cars on them, whether a car has a road out |
| `Core/Tray.cs` | The 7-slot tray: where a car parks, clearing a triple |
| `Core/Garage.cs` | One garage: its door, its front cell, the queue of cars inside |
| `Core/WaitingRow.cs` | The 7 places filled by + Slot |
| `Core/Progress.cs` | Booster uses for the whole game, rewards, levels won, loss row |
| `Game/ProgressStore.cs` | Saves Progress in PlayerPrefs right after each change |
| `Game/SfxPlayer.cs` | Plays the sounds in `Resources/Audio/Sfx` on existing events (`CarLeftGrid`, `CarBlocked`, `CarLeftGarage`, `BoardView.CarArrived` / `TriplePopped`, booster results, the result panel); 8 pooled voices; mute saved in PlayerPrefs |
| `Core/GameState.Boosters.cs` | Undo, + Slot, Magnet, Shuffle (same class as GameState, own file) |
| `Core/Solver.cs` | The solver: can this state still be won, and with which taps |
| `Core/Difficulty.cs` | The careless and careful simulated players and the D formula |
| `Core/LevelGenerator.cs` | Makes random levels and filters them |
| `Core/LevelAcceptance.cs` | The acceptance steps of section 6 of `03_LEVELS_AND_DIFFICULTY.md`, with readable reasons |
| `Core/LevelReview.cs` | Warnings for the level tool: too few safe choices, colours in clumps (decision 35) |
| `Core/LevelVariant.cs` | Changes a level when it is replayed |
| `Core/Palette.cs` | The 10 colour letters and the banned pairs |
| `Game/MenuController.cs` | Opens Game when the player presses PLAY |
| `Assets/_Project/Scenes/Menu.unity` | Generated startup scene with the title and Play button |
| `Game/GameController.cs` | Loads levels, reads taps, buttons, result panel |
| `Game/BoardView.cs` | Brings the picture in line with `GameState` |
| `Resources/Visuals/Car.fbx`, `Resources/Visuals/CarFaces.png` | Toy car model and five-frame headlight expression atlas |
| `Game/CarView.cs` | Draws and animates one car and its expression |
| `Game/Layout.cs` | Where everything stands, and the camera |
| `Game/Art.cs` | Display colours per palette letter, URP-safe materials |
| `Game/Hud.cs` | Buttons with uses, level label, result panel, Start over (IMGUI) |
| `Game/Haptics.cs`, `Assets/_Project/Plugins/WebGL/Vibrate.jslib` | Phone vibration |
| `Editor/SceneSetup.cs` | Creates Menu and Game and sets their build order |
| `Editor/LevelToolWindow*.cs` | Menu Car Match > Level Tool: paint, generate, check, variants, save |
| `Tools/LevelCli` (repo root) | Checks levels outside Unity |

## 3. Two design principles
**Rules first, picture after.** On a tap, `GameState` changes at once and the car drives afterwards. That is what lets the player tap quickly. The price: the screen can lag behind the rules, so the cell in front of a garage must ignore taps until its car has parked. This lock belongs in Game, not Core, because Core has no notion of time.

**Every car has a fixed id.** Grid, tray and waiting row all hold car ids. After each action, the view compares where each id should be now and moves the car there.

**Events only for moments.** `GameState` raises plain C# events (`CarBlocked`, `CarTaken`, `TripleCleared`, `CarLeftGarage`, `Won`, `Lost`) for things a position change cannot show: a shake, a pop, the result panel. Positions still come from reading the state. The solver simply does not subscribe, so events cost it nothing.

**Screens wait for the board.** Core decides a win or loss at once, and progress is saved at once, but the result panel opens only when `BoardView.IsBusy` is false (no car driving, merging, popping or shaking). Any new board animation must keep `IsBusy` true until it ends, so end screens never cover it.

## 4. What will be added
| Part | Layer | Job |
|---|---|---|
| Booster wallet and progress | Core: rules for gaining and spending. Game: saving with PlayerPrefs | Uses of the 4 buttons, current level, levels won, loss streak |
| Difficulty measurement | Core | The D formula and the "careful" player |
| Walled-in car check | Core | Runs before the solver |
| Palette and banned pairs | Core: the lists. Game: display colours | Used by the data checks and by recolouring |
| Level tool | Editor | See section 7 of `03_LEVELS_AND_DIFFICULTY.md` |

Saved data: uses per button, current level, ids of levels won, loss streak on the current level, last colour set. If it is missing or unreadable, treat the player as new. Save immediately after every change, because the browser can close at any time.

## 5. Where the current code does NOT match the rules
The existing code was written before these rules were settled. Fix the code; do not treat it as the reference.

| Correct rule | Current code | Task |
|---|---|---|
| No undo for a car from the waiting row | Undo works and returns it to the waiting row | V1 |
| A garage car can be tapped only after it parks | It can be tapped at once | V1 |
| Input is locked while a booster runs | No lock | V1 |
| A shuffle that cannot help costs nothing | Keeps the last shuffle and spends a use | V1 |
| 3 uses for the whole game | 1 use per level, stored in the JSON | V2 |
| At most 5 colours per level, with banned pairs | Allows up to 15 colours, no banned pairs | V3 |
| Replays pick colours from the whole palette of 10 | Only swaps the colours already in the level | V3 |
| Variants are checked in advance | Made during play, difficulty not measured | V4 |
| Boards with walled-in cars are rejected first | Not checked | V4 |
| 5 levels following the D table | Levels 3, 4 and 5 use 6, 8 and 10 colours | V5 |
