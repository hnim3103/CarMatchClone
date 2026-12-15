using System.Globalization;
using System.Text.Json;
using CarMatch.Core;

namespace CarMatch.LevelCli {
    public static class Program {
        // Unity reads public fields, so the CLI must include them in both directions.
        static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true };

        public static int Main(string[] args) {
            if (args.Length == 2 && args[0] == "check") {
                return Check(args[1]);
            }
            if (args.Length >= 2 && args[0] == "generate") {
                try {
                    return Generate(args);
                }
                catch (ArgumentException e) {
                    Console.Error.WriteLine(e.Message);
                    return 2;
                }
            }
            Console.Error.WriteLine("Usage: LevelCli check <folder> or generate <out.json> <options> (see README.md)");
            return 2;
        }

        static int Check(string folder) {
            if (!Directory.Exists(folder)) {
                Console.Error.WriteLine($"Folder not found: {folder}");
                return 2;
            }

            string[] files = Directory.GetFiles(folder, "*.json").OrderBy(f => f).ToArray();
            int failed = 0;
            foreach (string file in files) {
                List<string> errors;
                string freshness = "unavailable";
                try {
                    LevelData level = JsonSerializer.Deserialize<LevelData>(File.ReadAllText(file), JsonOptions);
                    if (level == null || level.rows == null || level.rows.Any(row => row == null)
                        || (level.garages != null && level.garages.Any(garage => garage == null))) {
                        errors = new List<string> { "Missing level, rows or garage data." };
                    }
                    else {
                        errors = level.Validate();
                        freshness = level.report == null || LevelAcceptance.IsReportOutOfDate(level) ? "out of date" : "current";
                    }
                }
                catch (JsonException e) {
                    errors = new List<string> { e.Message };
                }

                string status = errors.Count == 0 ? "OK" : "FAIL";
                Console.WriteLine($"{status,-5} {Path.GetFileName(file)}  report: {freshness}");
                if (errors.Count > 0) {
                    failed++;
                    foreach (string error in errors) {
                        Console.WriteLine($"      {error}");
                    }
                }
            }
            Console.WriteLine($"{files.Length} level(s), {failed} failed.");
            return failed == 0 ? 0 : 1;
        }

        static int Generate(string[] args) {
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 2; i < args.Length; i += 2) {
                if (i + 1 == args.Length || !options.TryAdd(args[i], args[i + 1])) {
                    throw new ArgumentException($"Missing value or duplicate option: {args[i]}");
                }
            }

            int Integer(string name, int? fallback = null) {
                if (!options.Remove(name, out string value) && fallback.HasValue) {
                    return fallback.Value;
                }
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)) {
                    throw new ArgumentException($"Expected an integer for {name}.");
                }
                return number;
            }
            double Number(string name) {
                if (!options.Remove(name, out string value)
                    || !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                    || !double.IsFinite(number)) {
                    throw new ArgumentException($"Expected a finite number for {name}.");
                }
                return number;
            }

            int id = Integer("--id");
            var generator = new GeneratorSettings {
                Columns = Integer("--cols"),
                Rows = Integer("--rows"),
                Colours = Integer("--colours"),
                Garages = Integer("--garages"),
                CarsPerGarage = Integer("--cars-per-garage"),
                WallShare = Number("--walls"),
                TargetD = Number("--target-d"),
                Seed = Integer("--seed"),
                MaxAttempts = Integer("--attempts", 200),
            };
            var acceptance = new AcceptanceSettings {
                Seed = generator.Seed,
                MinCarefulWin = Number("--min-careful"),
                CarelessGames = Integer("--careless-games", 3000),
                CarefulGames = Integer("--careful-games", 100),
            };
            int variants = Integer("--variants", 10);
            if (options.Count > 0) {
                throw new ArgumentException($"Unknown option: {options.Keys.First()}");
            }
            if (variants < 0 || acceptance.CarelessGames < 1 || acceptance.CarefulGames < 1
                || acceptance.MinCarefulWin < 0 || acceptance.MinCarefulWin > 1) {
                throw new ArgumentException("Check the variant count, game counts and minimum careful win rate.");
            }

            LevelData level = LevelGenerator.Generate(generator, acceptance, progress: attempt => {
                if (attempt % 10 == 0) {
                    Console.WriteLine($"Attempt {attempt} of {generator.MaxAttempts}");
                }
            });
            if (level == null) {
                Console.Error.WriteLine("No level passed.");
                return 1;
            }

            // Generate already stores ToReport for the accepted board. The id and variants are outside its hash.
            level.id = id;
            ReportData report = level.report;
            Console.WriteLine(FormattableString.Invariant($"Careless {report.carelessWin:P2}, careful {report.carefulWin:P2}, D {report.d:F4}"));
            level.variants = LevelVariant.MakeVariants(level, variants, acceptance, new Random(generator.Seed));
            File.WriteAllText(args[1], JsonSerializer.Serialize(level, JsonOptions).ReplaceLineEndings("\n") + "\n");
            Console.WriteLine($"Wrote {args[1]} with {level.variants.Length} variant(s).");
            return 0;
        }
    }
}
