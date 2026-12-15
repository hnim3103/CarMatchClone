using System;
using System.Collections.Generic;
using System.Linq;

namespace CarMatch.Core {
    // Plain fields so Unity's JsonUtility (game) and System.Text.Json (LevelCli) both read the same file;
    // Core itself never parses JSON, because it cannot reference UnityEngine.
    [Serializable]
    public class LevelData {
        public int id;
        public int traySize = GameConstants.TraySize;
        public string[] rows = Array.Empty<string>();
        public GarageData[] garages = Array.Empty<GarageData>();

        public const char Wall = '#';
        public const char Road = '.';
        public const char Garage = 'G';

        public static bool IsColour(char c) => Palette.Contains(c);

        // Checks from section 1 of 03_LEVELS_AND_DIFFICULTY.md, including banned pairs. Walled-in cars come later (V4).
        public List<string> Validate() {
            var errors = new List<string>();
            if (rows == null || rows.Length == 0) { errors.Add("No rows."); return errors; }

            int width = rows[0].Length;
            if (rows.Any(r => r.Length != width)) {
                errors.Add("Rows differ in length.");
            }

            if (width > GameConstants.MaxColumns || rows.Length > GameConstants.MaxRows) {
                errors.Add($"Grid {width}x{rows.Length} exceeds {GameConstants.MaxColumns}x{GameConstants.MaxRows}.");
            }

            if (errors.Count > 0) {
                return errors;
            }

            var counts = new Dictionary<char, int>();
            for (int y = 0; y < rows.Length; y++) {
                for (int x = 0; x < width; x++) {
                    char c = rows[y][x];
                    if (IsColour(c)) {
                        counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
                    }
                    else if (c != Wall && c != Road && c != Garage) {
                        errors.Add($"Unknown character '{c}' at ({x},{y}).");
                    }
                }
            }

            var fronts = new HashSet<(int, int)>();
            foreach (GarageData g in garages ?? Array.Empty<GarageData>()) {
                if (!InGrid(g.x, g.y) || rows[g.y][g.x] != Garage) { errors.Add($"Garage at ({g.x},{g.y}) is not on a 'G' cell."); continue; }
                if (!g.TryGetFront(out int fx, out int fy)) { errors.Add($"Garage at ({g.x},{g.y}) has unknown dir '{g.dir}'."); continue; }
                if (!InGrid(fx, fy) || rows[fy][fx] == Wall || rows[fy][fx] == Garage) {
                    errors.Add($"Garage at ({g.x},{g.y}) faces a wall or the outside.");
                }

                if (!fronts.Add((fx, fy))) {
                    errors.Add($"Two garages share the front cell ({fx},{fy}).");
                }

                foreach (char c in g.cars ?? "") {
                    if (IsColour(c)) {
                        counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
                    }
                    else {
                        errors.Add($"Garage at ({g.x},{g.y}) holds unknown car '{c}'.");
                    }
                }
            }

            foreach (KeyValuePair<char, int> kv in counts.Where(kv => kv.Value % GameConstants.MatchCount != 0)) {
                errors.Add($"Colour {kv.Key} has {kv.Value} cars, not a multiple of {GameConstants.MatchCount}.");
            }

            if (counts.Count > GameConstants.MaxColoursPerLevel) {
                errors.Add($"{counts.Count} colours; at most {GameConstants.MaxColoursPerLevel}.");
            }

            string pair = Palette.FindBannedPair(counts.Keys);
            if (pair != null) {
                errors.Add($"Banned colour pair {pair[0]} and {pair[1]} in one level.");
            }

            return errors;
        }

        bool InGrid(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length;
    }

    [Serializable]
    public class GarageData {
        public int x, y;
        public string dir = "Down";
        public string cars = "";

        public bool TryGetFront(out int fx, out int fy) {
            fx = x; fy = y;
            switch (dir) {
                case "Up": fy--; return true;
                case "Down": fy++; return true;
                case "Left": fx--; return true;
                case "Right": fx++; return true;
                default: return false;
            }
        }
    }
}
