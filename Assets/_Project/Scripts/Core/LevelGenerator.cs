using System;
using System.Collections.Generic;
using System.Linq;

namespace CarMatch.Core {
    public sealed class GeneratorSettings {
        public int Columns, Rows, Colours, Garages, CarsPerGarage;
        public double WallShare;
        public double TargetD;
        public int Seed;
        public int MaxAttempts = 200;
    }

    public static class LevelGenerator {
        public static double WinRateForD(double d) => 1 / (1 + Math.Exp(d));

        public static LevelData Generate(GeneratorSettings s, AcceptanceSettings check, Func<bool> cancelled = null, Action<int> progress = null) {
            if (s.Columns < 1 || s.Columns > GameConstants.MaxColumns || s.Rows < 1 || s.Rows > GameConstants.MaxRows
                || s.Colours < 1 || s.Colours > GameConstants.MaxColoursPerLevel || s.Garages < 0 || s.CarsPerGarage < 0
                || s.Garages > s.Columns * s.Rows / 2 || !(s.WallShare >= 0 && s.WallShare <= 1) || double.IsNaN(s.TargetD)) {
                return null;
            }

            var settings = new AcceptanceSettings {
                TargetCarelessWin = WinRateForD(s.TargetD),
                MinCarefulWin = check.MinCarefulWin,
                CarelessGames = check.CarelessGames,
                CarefulGames = check.CarefulGames,
                SolverLimit = check.SolverLimit,
                Seed = check.Seed,
            };
            var random = new Random(s.Seed);
            for (int i = 0; i < s.MaxAttempts; i++) {
                if (cancelled?.Invoke() == true) {
                    return null;
                }
                progress?.Invoke(i + 1);
                if (cancelled?.Invoke() == true) {
                    return null;
                }
                LevelData level = MakeBoard(s, settings.TargetCarelessWin.Value, random);
                if (level == null) {
                    continue;
                }
                AcceptanceReport report = LevelAcceptance.Check(level, settings, cancelled);
                if (report.Cancelled) {
                    return null;
                }
                if (report.Passed) {
                    level.report = LevelAcceptance.ToReport(level, report);
                    return level;
                }
            }
            return null;
        }

        static LevelData MakeBoard(GeneratorSettings s, double targetWin, Random random) {
            char[] colours;
            do {
                colours = Palette.Letters.OrderBy(_ => random.Next()).Take(s.Colours).ToArray();
            } while (Palette.FindBannedPair(colours) != null);

            var grid = new char[s.Rows][];
            var roads = new List<(int x, int y)>();
            for (int y = 0; y < s.Rows; y++) {
                grid[y] = new char[s.Columns];
                for (int x = 0; x < s.Columns; x++) {
                    if (y < s.Rows - 1 && random.NextDouble() < s.WallShare) {
                        grid[y][x] = LevelData.Wall;
                    }
                    else {
                        grid[y][x] = LevelData.Road;
                        roads.Add((x, y));
                    }
                }
            }

            var garages = new GarageData[s.Garages];
            for (int i = 0; i < garages.Length; i++) {
                GarageData garage = PlaceGarage(roads, random);
                if (garage == null) {
                    return null;
                }
                grid[garage.y][garage.x] = LevelData.Garage;
                garages[i] = garage;
            }

            long hidden = (long)s.Garages * s.CarsPerGarage;
            long capacity = hidden + roads.Count;
            if (capacity > int.MaxValue) {
                return null;
            }
            int triple = GameConstants.MatchCount;
            int maxGroups = (int)(capacity / triple);
            int minGroups = Math.Max(s.Colours, (int)((hidden + triple - 1) / triple));
            if (minGroups > maxGroups) {
                return null;
            }
            // Easy targets allow more open roads. Hidden cars still occupy their requested queues.
            int groups = maxGroups - random.Next(1 + (int)((maxGroups - minGroups) * targetWin));
            var cars = new List<char>(groups * triple);
            for (int group = 0; group < groups; group++) {
                char colour = group < colours.Length ? colours[group] : colours[random.Next(colours.Length)];
                cars.AddRange(Enumerable.Repeat(colour, triple));
            }
            char[] shuffled = cars.OrderBy(_ => random.Next()).ToArray();
            int next = 0;
            foreach (GarageData garage in garages) {
                garage.cars = new string(shuffled, next, s.CarsPerGarage);
                next += s.CarsPerGarage;
            }
            foreach ((int x, int y) in roads.OrderBy(_ => random.Next())) {
                if (next == shuffled.Length) {
                    break;
                }
                grid[y][x] = shuffled[next++];
            }
            return new LevelData { rows = grid.Select(row => new string(row)).ToArray(), garages = garages };
        }

        static GarageData PlaceGarage(List<(int x, int y)> roads, Random random) {
            string[] directions = { "Up", "Down", "Left", "Right" };
            foreach ((int x, int y) in roads.OrderBy(_ => random.Next())) {
                var garage = new GarageData { x = x, y = y };
                foreach (string dir in directions.OrderBy(_ => random.Next())) {
                    garage.dir = dir;
                    garage.TryGetFront(out int fx, out int fy);
                    if (roads.Remove((fx, fy))) {
                        // Reserving both cells keeps this front empty and exclusive to its garage.
                        roads.Remove((x, y));
                        return garage;
                    }
                }
            }
            return null;
        }
    }
}
