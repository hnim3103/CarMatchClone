using System.Collections.Generic;

namespace CarMatch.Core {
    // The shared palette of 10 and the pairs that must never share a level (rule 9). Display colours
    // live in the Game layer; Core only knows the letters.
    public static class Palette {
        // G is missing on purpose: it marks a garage.
        public const string Letters = "ABCDEFHIJK";

        public static readonly IReadOnlyDictionary<char, string> Names = new Dictionary<char, string> {
            { 'A', "Red" }, { 'B', "Blue" }, { 'C', "Yellow" }, { 'D', "Green" }, { 'E', "Purple" },
            { 'F', "Orange" }, { 'H', "Pink" }, { 'I', "Cyan" }, { 'J', "White" }, { 'K', "Brown" },
        };

        // Pairs too alike to tell apart quickly, from the table in 01_GAME_RULES.md section 9.
        static readonly string[] BannedPairs = { "AF", "AH", "AK", "BI", "CF", "DI", "EH", "FK" };

        public static bool Contains(char letter) => Letters.IndexOf(letter) >= 0;

        public static bool AreBanned(char a, char b) {
            foreach (string pair in BannedPairs) {
                if ((pair[0] == a && pair[1] == b) || (pair[0] == b && pair[1] == a)) {
                    return true;
                }
            }
            return false;
        }

        // The first banned pair among these colours, like "AF", or null if there is none.
        public static string FindBannedPair(IEnumerable<char> colours) {
            var list = new List<char>(colours);
            for (int i = 0; i < list.Count; i++) {
                for (int j = i + 1; j < list.Count; j++) {
                    if (AreBanned(list[i], list[j])) {
                        return $"{list[i]}{list[j]}";
                    }
                }
            }
            return null;
        }
    }
}
