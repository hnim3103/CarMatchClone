using System.Text.Json;

namespace CarMatch.LevelCli {
    public static class Program {
        // LevelData uses public fields so Unity's JsonUtility can read it; System.Text.Json needs to be told.
        static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true };

        public static int Main(string[] args) {
            if (args.Length != 2 || args[0] != "check") {
                Console.Error.WriteLine("Usage: LevelCli check <levels folder>");
                return 2;
            }
            if (!Directory.Exists(args[1])) {
                Console.Error.WriteLine($"Folder not found: {args[1]}");
                return 2;
            }

            string[] files = Directory.GetFiles(args[1], "*.json").OrderBy(f => f).ToArray();
            int failed = 0;
            foreach (string file in files) {
                List<string> errors;
                try {
                    CarMatch.Core.LevelData level = JsonSerializer.Deserialize<CarMatch.Core.LevelData>(File.ReadAllText(file), JsonOptions);
                    errors = level == null ? new List<string> { "Empty file." } : level.Validate();
                }
                catch (JsonException e) {
                    errors = new List<string> { e.Message };
                }

                if (errors.Count == 0) { Console.WriteLine($"OK    {Path.GetFileName(file)}"); continue; }
                failed++;
                Console.WriteLine($"FAIL  {Path.GetFileName(file)}");
                foreach (string error in errors) {
                    Console.WriteLine($"      {error}");
                }
            }

            Console.WriteLine($"{files.Length} level(s), {failed} failed.");
            return failed == 0 ? 0 : 1;
        }
    }
}
