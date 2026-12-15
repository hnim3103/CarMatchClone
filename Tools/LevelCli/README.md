# LevelCli

LevelCli runs the game's Core validator, generator and replay-variant checks outside Unity. Run the commands below in PowerShell from the repository root.

```powershell
$env:DOTNET_ROLL_FORWARD = 'Major'
dotnet build -c Release Tools/LevelCli
dotnet run --project Tools/LevelCli -- check Assets/_Project/Resources/Levels
```

`check <folder>` validates each JSON file and compares its stored report hash with the base board. The exit code reflects data validation. A missing or stale report is labelled `out of date`.

```text
generate <out.json> --id N --cols C --rows R --colours K --garages G --cars-per-garage P --walls FRACTION --target-d D --min-careful FRACTION --seed S [--attempts 200] [--variants 10] [--careless-games 3000] [--careful-games 100]
```

`generate` searches up to the attempt limit for a solvable board within three percentage points of the careless target and above or equal to the careful minimum. It then measures replay variants and writes the base board, accepted variants and base report. It exits with code 1 if no base board passes. The seed controls the board search, simulated players and variant draws.

## Reproduce the five levels

```powershell
dotnet run -c Release --no-build --project Tools/LevelCli -- generate Assets/_Project/Resources/Levels/level_001.json --id 1 --cols 4 --rows 3 --colours 2 --garages 0 --cars-per-garage 0 --walls 0 --target-d -10 --min-careful 1 --seed 1 --variants 10 --careless-games 3000 --careful-games 100
dotnet run -c Release --no-build --project Tools/LevelCli -- generate Assets/_Project/Resources/Levels/level_002.json --id 2 --cols 5 --rows 6 --colours 4 --garages 0 --cars-per-garage 0 --walls 0.12 --target-d -2.2 --min-careful 0.95 --seed 9 --variants 10 --careless-games 3000 --careful-games 100
dotnet run -c Release --no-build --project Tools/LevelCli -- generate Assets/_Project/Resources/Levels/level_003.json --id 3 --cols 6 --rows 7 --colours 5 --garages 1 --cars-per-garage 3 --walls 0.2 --target-d -0.9 --min-careful 0.95 --seed 42 --variants 10 --careless-games 3000 --careful-games 100
dotnet run -c Release --no-build --project Tools/LevelCli -- generate Assets/_Project/Resources/Levels/level_004.json --id 4 --cols 7 --rows 8 --colours 5 --garages 2 --cars-per-garage 3 --walls 0.2 --target-d 0.4 --min-careful 0.9 --seed 32 --variants 10 --careless-games 3000 --careful-games 100
dotnet run -c Release --no-build --project Tools/LevelCli -- generate Assets/_Project/Resources/Levels/level_005.json --id 5 --cols 8 --rows 10 --colours 5 --garages 3 --cars-per-garage 3 --walls 0.2 --target-d 1.7 --min-careful 0.8 --seed 64 --variants 10 --careless-games 3000 --careful-games 100
```
