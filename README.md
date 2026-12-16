# [Your game title]

A rebuild of the core mechanic of Car Match – Traffic Puzzle (Grand Games), made for the Builder take-home assignment.

- **Play:** [WebGL link]
- **APK:** [link, if any]
- **Video:** [link, if any]

## How to play
Tap a car that has a road out to send it to the tray. Three cars of the same colour disappear. Seven cars in the tray without a triple is a loss. Clear every car to win.

## 1. Which game did I choose, and why?
[Write this yourself, from playing all 3 games. The interviewer may ask about it.]

## 2. What works, and what does not?
**Works:** [fill in during V7; list only what you have checked]

**Does not work yet:** [be direct]

## 3. How is level 5 harder than level 1, and how did I raise the difficulty?
Difficulty is measured as D = ln(losses ÷ wins) of a simulated player. From level 2 on, each level aims for 1.3 more than the one before.

| Level | Colours | Garages | Measured D | Average losses, real players |
|---|---|---|---|---|
| 1 | | | | |
| 2 | | | | |
| 3 | | | | |
| 4 | | | | |
| 5 | | | | |

[Add 2–3 sentences: what makes the player think in level 5.]

## 4. With one more week, what would I do first?
[Write this yourself: one concrete task and the reason.]

## Running the project
1. Open it with Unity 6000.4.7f1.
2. If there is no scene yet, choose **Car Match > Create Game Scene**. Press Play at 9:16.
3. Check levels outside Unity (needs the .NET 8 SDK or newer): `dotnet run --project Tools/LevelCli -- check Assets/_Project/Resources/Levels`

Detailed rules and design are in `Assets/_Project/Docs/`.

## Asset credits
- Sound effects: Kenney, "Interface Sounds", "Impact Sounds" and "Digital Audio", https://kenney.nl/assets, CC0 1.0. File list in `Assets/_Project/Resources/Audio/Sfx/SOURCES.md`.
