# Guide for AI tools and people working in this repo

Builder take-home assignment: rebuild the core mechanic of Car Match. Unity 6000.4.7f1, C#, portrait, submitted as a WebGL build (plus an APK if time allows).
**Deadline: 17:00 on 18 Dec 2026. Internal target: 12:00 the same day.**

## Read before working
| File | When to read it |
|---|---|
| `Assets/_Project/Docs/01_GAME_RULES.md` | Before changing any rule |
| `Assets/_Project/Docs/02_ARCHITECTURE.md` | Before adding a file or class |
| `Assets/_Project/Docs/03_LEVELS_AND_DIFFICULTY.md` | When touching JSON, the solver, the generator or the level tool |
| `Assets/_Project/Docs/04_PLAN.md` | To find the next task and what "done" means |
| `Assets/_Project/Docs/05_TEST_PLAN.md` | Before reporting a task as done |
| `Assets/_Project/Docs/06_DECISIONS.md` | When asking "why is it like this?", or when something is undecided |

## Hard rules
1. **Never guess a game rule.** If the docs do not settle it, stop and ask, with a proposal. Record the answer in `Assets/_Project/Docs/06_DECISIONS.md`.
2. **Rules live only in `Assets/_Project/Scripts/Core`**, which must not use `UnityEngine`. The game, the solver and the tool share one set of rules.
3. **The view never decides a rule.** It only draws what `GameState` says.
4. **Adding a level must not need a code change.** Each level is one file in `Assets/_Project/Resources/Levels`.
5. **Heavy work runs in the Editor.** Measuring difficulty and making variants never happens while the player is playing.
6. Every rule change needs a test for that rule. Tests must pass before a commit.
7. Work only on the current task in `Assets/_Project/Docs/04_PLAN.md`. Do not add features that are not listed.
8. Do not use code, art, sound or logos from the original game. Credit free assets in the README.
9. When AI helps with a task, add a line to `AI_LOG.md`.

## Code conventions
- English everywhere: names, comments, docs and commits.
- Namespaces: `CarMatch.Core`, `CarMatch.Game`, `CarMatch.EditorTools`.
- Comments explain why, not what the line does.
- Small commits, at least one per task in the plan, e.g. `V1: undo only for grid cars`.

## Commands
- Tests: Unity > Window > General > Test Runner > EditMode > Run All
- Check levels outside Unity (needs the .NET 8 SDK or newer): `dotnet run --project Tools/LevelCli -- check Assets/_Project/Resources/Levels`
- Create the scene the first time: menu Car Match > Create Game Scene
