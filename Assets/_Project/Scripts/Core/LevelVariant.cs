using System;
using System.Collections.Generic;
using System.Linq;

namespace CarMatch.Core {
    // Changes a level when it is replayed (rule 8). Walls and garages never move.
    public static class LevelVariant {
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
