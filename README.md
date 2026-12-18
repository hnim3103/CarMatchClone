# Car Match Clone

A rebuild of the core mechanic of Car Match – Traffic Puzzle (Grand Games), made for the Builder take-home assignment.

- **Play:** https://hnim3103.github.io/CarMatchClone/

## How to play
Tap a car that has a road out to send it to the tray. Three cars of the same colour disappear. Seven cars in the tray without a triple is a loss. Clear every car to win.

## 1. Which game did I choose, and why?
I chose Car Match because the only control is a tap, so I could make it feel smooth in the time I had. It still needs planning: every car takes a place in a 7-slot tray, so a wrong tap can lose the level.

## 2. What works, and what does not?
**Works:**
- 5 levels, each one a JSON file, so adding a level needs no code change.
- Tap to drive out, colour grouping in the tray, triples, win and loss, and garages.
- 4 boosters (Undo, Shuffle, + Slot, Magnet) with saved uses, level progress, and new colours on replay.
- Sound effects with a mute button.
- The rules are covered by 103 automated tests. In a replay of 225 games on the 5 levels and their variants, every game settled, no cars overlapped and all parked in the order they were tapped.
- The web build was played from level 1 to level 5 by a script in desktop Chrome at phone size, with no errors. All 4 boosters, the mute button and saved booster uses were checked there too.
- The web build was also opened and played on one real phone, with no problems found.

**Does not work yet:**
- When cars are tapped 10 or more times per second, some wait over 1.5 seconds before they can park. It did not happen at 5 taps per second or slower.
- When two cars meet head-on on a one-lane road, the one tapped first may briefly drive through the other. I chose that over letting them block each other.
- It has not been tested on other phone models or with new players yet, and there is no APK.

## 3. How is level 5 harder than level 1, and how did I raise the difficulty?
Difficulty is measured as D = ln(losses ÷ wins) of a simulated player. From level 2 on, each level aims for 1.3 more than the one before.

| Level | What is new | Cars | Colours | Walls | Garages | Wins by only matching the tray | Measured D | Average losses, real players |
|---|---|---|---|---|---|---|---|---|
| 1 | Tap cars, match 3 | 9 | 2 | 0 | 0 | 100% | -8.70 | |
| 2 | Four colours: the tray can fill up | 24 | 4 | 2 | 0 | 89% | -2.07 | |
| 3 | A fifth colour and the first garage | 33 | 5 | 5 | 1 | 72% | -0.94 | |
| 4 | Narrow roads and a second garage | 42 | 5 | 13 | 2 | 42% | 0.32 | |
| 5 | Everything together, three garages | 60 | 5 | 18 | 3 | 17% | 1.59 | |

I tested which changes make a board harder by changing one at a time on random boards. A fifth colour, narrow roads and hidden cars do. A bigger board alone makes it easier, because more cars are free to leave. Boards with the same settings still vary a lot, so each level is chosen by its measured win rate, not by its settings.

Level 1 has 9 cars in 2 colours and cannot be lost: 2 colours can never fill the tray without a triple. Level 5 has 60 cars in 5 colours. Nine of them come out of 3 garages one at a time, and the player cannot see their colours before that, and 18 walls make the roads narrow. The player has to open a road to the cars they need while keeping tray slots free for whatever leaves a garage.

It is hard, but not down to luck. A simulated player who only matches colours already in the tray, without looking ahead, wins level 1 every time and level 5 only 17% of the time. One who plans ahead won level 5 in all 100 test games.

## 4. With one more week, what would I do first?
I would watch about 10 new players and count how often each one loses each level. The difficulty numbers above come from simulated players, so I do not know yet whether real people feel the same steady rise. Where they disagree, I would change the level to match the people, using the level tool.

## Running the project
1. Open it with Unity 6000.4.7f1.
2. If there is no scene yet, choose **Car Match > Create Game Scene**. Press Play at 9:16.
3. Check levels outside Unity (needs the .NET 8 SDK or newer): `dotnet run --project Tools/LevelCli -- check Assets/_Project/Resources/Levels`

Detailed rules and design are in `Assets/_Project/Docs/`.

## Asset credits
- Sound effects: Kenney, "Interface Sounds", "Impact Sounds" and "Digital Audio", https://kenney.nl/assets, CC0 1.0. File list in `Assets/_Project/Resources/Audio/Sfx/SOURCES.md`.
