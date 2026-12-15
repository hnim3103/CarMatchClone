using System;
using System.Collections.Generic;
using System.Linq;

namespace CarMatch.Core {
    // Changes a level when it is replayed (rule 8). Walls and garages never move.
    public static class LevelVariant {
        public static LevelData PickForReplay(LevelData level, string lastColourSet, Random random) {
            if (level.variants != null && level.variants.Length > 0) {
                level = level.WithVariant(random.Next(level.variants.Length));
            }
            return Recolour(level, lastColourSet, random);
        }

        public static VariantData[] MakeVariants(LevelData level, int wanted, AcceptanceSettings settings, Random random,
            Func<bool> cancelled = null) {
            var accepted = new List<VariantData>();
            if (wanted <= 0 || cancelled?.Invoke() == true || level.Validate().Count > 0) {
                return accepted.ToArray();
            }

            GarageData[] garages = level.garages ?? Array.Empty<GarageData>();
            string[] lines = level.rows.Concat(garages.Select(g => g.cars ?? "")).ToArray();
            var slots = new List<(int line, int index)>();
            for (int line = 0; line < lines.Length; line++) {
                if (line >= level.rows.Length / 2 && line < level.rows.Length) {
                    continue;
                }
                for (int i = 0; i < lines[line].Length; i++) {
                    if (LevelData.IsColour(lines[line][i])) {
                        slots.Add((line, i));
                    }
                }
            }
            char[] original = slots.Select(s => lines[s.line][s.index]).ToArray();
            if (original.Distinct().Count() < 2) {
                return accepted.ToArray();
            }

            // Swaps can undo each other or repeat an earlier draw. Neither gives a new replay.
            var seen = new HashSet<string> { new string(original) };
            try {
                double baseline = LevelAcceptance.Measure(level, settings.CarelessGames, settings.Seed, false, cancelled).WinRate;
                for (long attempt = 0; attempt < 4L * wanted && accepted.Count < wanted; attempt++) {
                    LevelAcceptance.CheckCancellation(cancelled);
                    char[] colours = (char[])original.Clone();
                    int swaps = random.Next(2, 5);
                    for (int swap = 0; swap < swaps; swap++) {
                        int a = random.Next(colours.Length);
                        int[] others = Enumerable.Range(0, colours.Length).Where(i => colours[i] != colours[a]).ToArray();
                        int b = others[random.Next(others.Length)];
                        (colours[a], colours[b]) = (colours[b], colours[a]);
                    }
                    if (!seen.Add(new string(colours))) {
                        continue;
                    }

                    char[][] changed = lines.Select(s => s.ToCharArray()).ToArray();
                    for (int i = 0; i < slots.Count; i++) {
                        changed[slots[i].line][slots[i].index] = colours[i];
                    }
                    var variant = new VariantData {
                        rows = changed.Take(level.rows.Length).Select(row => new string(row)).ToArray(),
                        garageCars = changed.Skip(level.rows.Length).Select(queue => new string(queue)).ToArray(),
                    };
                    var source = new LevelData { id = level.id, traySize = level.traySize, garages = garages, variants = new[] { variant } };
                    LevelData candidate = source.WithVariant(0);
                    if (candidate.Validate().Count > 0 || Solver.Solve(new GameState(candidate), settings.SolverLimit) != SolveResult.Solvable) {
                        continue;
                    }
                    Measurement careless = LevelAcceptance.Measure(candidate, settings.CarelessGames, settings.Seed, false, cancelled);
                    if (!LevelAcceptance.Within(careless.WinRate, baseline, 0.05)) {
                        continue;
                    }
                    if (settings.MinCarefulWin > 0 && LevelAcceptance.Measure(candidate, settings.CarefulGames, settings.Seed, true, cancelled).WinRate < settings.MinCarefulWin) {
                        continue;
                    }
                    accepted.Add(variant);
                }
            }
            catch (OperationCanceledException) {
                // Earlier candidates already passed every check and are safe to keep.
            }
            return accepted.ToArray();
        }

        // A colour set is written as its sorted letters, e.g. "ABD", so two sets compare as strings.
        public static string ColourSetOf(LevelData level) => new string(ColoursIn(level).OrderBy(c => c).ToArray());

        // Gives every colour of the level a new one from the palette: the same number of colours, no
        // banned pair, and never the set just played (M2). Cars that matched still match (M3).
        public static LevelData Recolour(LevelData level, string lastSet, Random random) {
            List<char> used = ColoursIn(level).OrderBy(c => c).ToList();
            for (int attempt = 0; attempt < 1000; attempt++) {
                List<char> pick = Palette.Letters.OrderBy(_ => random.Next()).Take(used.Count).ToList();
                string set = new string(pick.OrderBy(c => c).ToArray());
                if (set == lastSet || Palette.FindBannedPair(pick) != null) {
                    continue;
                }

                var map = new Dictionary<char, char>();
                for (int i = 0; i < used.Count; i++) {
                    map[used[i]] = pick[i];
                }
                return Apply(level, map);
            }

            // Cannot happen with a palette of 10 and at most 5 colours; keep the level rather than fail.
            return level;
        }

        static LevelData Apply(LevelData level, Dictionary<char, char> map) {
            char Swap(char c) => map.TryGetValue(c, out char to) ? to : c;
            string SwapAll(string s) => new string(s.Select(Swap).ToArray());

            return new LevelData {
                id = level.id,
                traySize = level.traySize,
                rows = level.rows.Select(SwapAll).ToArray(),
                garages = (level.garages ?? Array.Empty<GarageData>()).Select(g => new GarageData {
                    x = g.x,
                    y = g.y,
                    dir = g.dir,
                    cars = SwapAll(g.cars ?? ""),
                }).ToArray(),
            };
        }

        static HashSet<char> ColoursIn(LevelData level) {
            var colours = new HashSet<char>();
            foreach (string row in level.rows) {
                colours.UnionWith(row.Where(LevelData.IsColour));
            }

            foreach (GarageData garage in level.garages ?? Array.Empty<GarageData>()) {
                colours.UnionWith((garage.cars ?? "").Where(LevelData.IsColour));
            }
            return colours;
        }
    }
}
