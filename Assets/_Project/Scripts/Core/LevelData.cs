using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CarMatch.Core {
    // Plain fields so Unity's JsonUtility (game) and System.Text.Json (LevelCli) both read the same file;
    // Core itself never parses JSON, because it cannot reference UnityEngine.
    [Serializable]
    public class LevelData {
        public int id;
        public int traySize = GameConstants.TraySize;
        public string[] rows = Array.Empty<string>();
        public GarageData[] garages = Array.Empty<GarageData>();
        public VariantData[] variants = Array.Empty<VariantData>();
        public ReportData report = new ReportData();

        public const char Wall = '#';
        public const char Road = '.';
        public const char Garage = 'G';

        public static bool IsColour(char c) => Palette.Contains(c);

        public string ContentHash() {
            // Fixed separators, invariant numbers and UTF-8 keep the tool and game in sync.
            var content = new StringBuilder(traySize.ToString(CultureInfo.InvariantCulture));
            foreach (string row in rows) {
                content.Append('\n').Append(row);
            }

            foreach (GarageData garage in garages ?? Array.Empty<GarageData>()) {
                content.Append(FormattableString.Invariant($"\n{garage.x},{garage.y},{garage.dir},{garage.cars}"));
            }

            ulong hash = 14695981039346656037UL;
            foreach (byte value in Encoding.UTF8.GetBytes(content.ToString())) {
                hash = unchecked((hash ^ value) * 1099511628211UL);
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }

        public LevelData WithVariant(int index) {
            VariantData variant = variants[index];
            return new LevelData {
                id = id,
                traySize = traySize,
                rows = (string[])variant.rows.Clone(),
                garages = (garages ?? Array.Empty<GarageData>()).Select((g, i) => new GarageData {
                    x = g.x,
                    y = g.y,
                    dir = g.dir,
                    cars = variant.garageCars[i],
                }).ToArray(),
                report = report,
            };
        }

        // All checks from section 1 of 03_LEVELS_AND_DIFFICULTY.md. The game skips a level that fails any.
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

            CheckWalledIn(errors);
            return errors;
        }

        void CheckWalledIn(List<string> errors) {
            int width = rows[0].Length;
            var reachable = new bool[width, rows.Length];
            var queue = new Queue<(int x, int y)>();
            void Visit(int x, int y) {
                if (InGrid(x, y) && !reachable[x, y] && rows[y][x] != Wall && rows[y][x] != Garage) {
                    reachable[x, y] = true;
                    queue.Enqueue((x, y));
                }
            }

            // Other cars can move later, so only permanent obstacles stop this flood fill.
            for (int x = 0; x < width; x++) {
                Visit(x, rows.Length - 1);
            }
            while (queue.Count > 0) {
                (int x, int y) = queue.Dequeue();
                Visit(x - 1, y);
                Visit(x + 1, y);
                Visit(x, y - 1);
                Visit(x, y + 1);
            }

            for (int y = 0; y < rows.Length; y++) {
                for (int x = 0; x < width; x++) {
                    if (IsColour(rows[y][x]) && !reachable[x, y]) {
                        errors.Add($"Car at ({x},{y}) is walled in.");
                    }
                }
            }
            foreach (GarageData g in garages ?? Array.Empty<GarageData>()) {
                if (g.TryGetFront(out int fx, out int fy) && InGrid(fx, fy)
                    && rows[fy][fx] != Wall && rows[fy][fx] != Garage && !reachable[fx, fy]) {
                    errors.Add($"Garage at ({g.x},{g.y}) opens onto a walled-in cell.");
                }
            }
        }

        bool InGrid(int x, int y) => y >= 0 && y < rows.Length && x >= 0 && x < rows[y].Length;
    }

    [Serializable]
    public class VariantData {
        public string[] rows = Array.Empty<string>();
        public string[] garageCars = Array.Empty<string>();
    }

    [Serializable]
    public class ReportData {
        public float carelessWin, carefulWin, d;
        public string contentHash = "";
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
