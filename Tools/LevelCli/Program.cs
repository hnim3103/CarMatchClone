using System.Text.Json;

namespace CarMatch.LevelCli
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length != 2 || args[0] != "check")
            {
                Console.Error.WriteLine("Usage: LevelCli check <levels folder>");
                return 2;
            }
            if (!Directory.Exists(args[1]))
            {
                Console.Error.WriteLine($"Folder not found: {args[1]}");
                return 2;
            }

            var files = Directory.GetFiles(args[1], "*.json").OrderBy(f => f).ToArray();
            int failed = 0;
            foreach (var file in files)
            {
                // shortcut: only checks JSON syntax; call Core's LevelData checks once Core/LevelData.cs exists (V-tasks).
                try
                {
                    using var _ = JsonDocument.Parse(File.ReadAllText(file));
                    Console.WriteLine($"OK    {Path.GetFileName(file)}");
                }
                catch (JsonException e)
                {
                    failed++;
                    Console.WriteLine($"FAIL  {Path.GetFileName(file)}: {e.Message}");
                }
            }

            Console.WriteLine($"{files.Length} level(s), {failed} failed. Tray size {CarMatch.Core.GameConstants.TraySize}.");
            return failed == 0 ? 0 : 1;
        }
    }
}
