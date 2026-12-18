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
**Works:**
- 5 levels, each one a JSON file, so adding a level needs no code change.
- Tap to drive out, colour grouping in the tray, triples, win and loss, and garages.
- 4 boosters (Undo, Shuffle, + Slot, Magnet) with saved uses, level progress, and new colours on replay.
- Sound effects with a mute button.
- The rules are covered by 99 automated tests. In a replay of 225 games on the 5 levels and their variants, every game settled, no cars overlapped and all parked in the order they were tapped.

**Does not work yet:**
- When cars are tapped 10 or more times per second, some wait over 1.5 seconds before they can park. It did not happen at 5 taps per second or slower.
- When two cars meet head-on on a one-lane road, the one tapped first may briefly drive through the other. I chose that over letting them block each other.
- [Add what is still missing on the day: phone check, playtest, APK]

## 3. How is level 5 harder than level 1, and how did I raise the difficulty?
Difficulty is measured as D = ln(losses ÷ wins) of a simulated player. From level 2 on, each level aims for 1.3 more than the one before.

| Level | Colours | Garages | Measured D | Average losses, real players |
|---|---|---|---|---|
| 1 | 2 | 0 | -8.70 | |
| 2 | 4 | 0 | -2.07 | |
| 3 | 5 | 1 | -0.94 | |
| 4 | 5 | 2 | 0.32 | |
| 5 | 5 | 3 | 1.59 | |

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
