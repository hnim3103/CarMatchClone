using System;
using System.Collections.Generic;

namespace CarMatch.Core {
    public sealed class AcceptanceSettings {
        public int CarelessGames = 3000;
        public int CarefulGames = 100;
        public int SolverLimit = 200000;
        public int Seed = 1;
        public double? TargetCarelessWin;
        public double MinCarefulWin;
    }

    public sealed class AcceptanceReport {
        public List<string> DataErrors = new List<string>();
        public SolveResult Solver = SolveResult.Unknown;
        public Measurement Careless;
        public Measurement Careful;
        public bool Passed;
        public List<string> Reasons = new List<string>();
        internal bool Cancelled;
    }

    public static class LevelAcceptance {
        public static AcceptanceReport Check(LevelData level, AcceptanceSettings settings, Func<bool> cancelled = null) {
            var report = new AcceptanceReport();
            try {
                CheckSteps(level, settings, report, cancelled);
            }
            catch (OperationCanceledException) {
                report.Cancelled = true;
                report.Reasons.Add("Level check was cancelled.");
            }
            return report;
        }

        static void CheckSteps(LevelData level, AcceptanceSettings settings, AcceptanceReport report, Func<bool> cancelled) {
            CheckCancellation(cancelled);
            report.DataErrors = level.Validate();
            if (report.DataErrors.Count > 0) {
                report.Reasons.Add("Invalid level data. " + string.Join(" ", report.DataErrors));
                return;
            }

            CheckCancellation(cancelled);
            report.Solver = Solver.Solve(new GameState(level), settings.SolverLimit);
            CheckCancellation(cancelled);
            if (report.Solver != SolveResult.Solvable) {
                report.Reasons.Add(report.Solver == SolveResult.Unknown
                    ? "The solver reached its state limit before finding a solution."
                    : "The level has no solution without boosters.");
                return;
            }

            if (settings.TargetCarelessWin.HasValue) {
                double target = settings.TargetCarelessWin.Value;
                report.Careless = Measure(level, settings.CarelessGames, settings.Seed, false, cancelled);
                if (!Within(report.Careless.WinRate, target, 0.03)) {
                    report.Reasons.Add(FormattableString.Invariant($"Careless win rate {report.Careless.WinRate:0.##%} is not within 3 points of the target {target:0.##%}."));
                }

                report.Careful = Measure(level, settings.CarefulGames, settings.Seed, true, cancelled);
                if (report.Careful.WinRate < settings.MinCarefulWin) {
                    report.Reasons.Add(FormattableString.Invariant($"Careful win rate {report.Careful.WinRate:0.##%} is below the minimum {settings.MinCarefulWin:0.##%}."));
                }
            }
            report.Passed = report.Reasons.Count == 0;
        }

        internal static bool Within(double rate, double target, double tolerance) =>
            Math.Abs(rate - target) <= tolerance + 1e-15; // Include endpoints rounded by binary arithmetic.

        internal static void CheckCancellation(Func<bool> cancelled) {
            if (cancelled?.Invoke() == true) {
                throw new OperationCanceledException();
            }
        }

        internal static Measurement Measure(LevelData level, int games, int seed, bool careful, Func<bool> cancelled) {
            if (cancelled == null) {
                return careful ? Difficulty.MeasureCareful(level, games, seed) : Difficulty.MeasureCareless(level, games, seed);
            }
            if (games < 0) {
                throw new ArgumentOutOfRangeException(nameof(games));
            }

            // Keep one random stream across games so attaching a cancel button preserves seeded results.
            var random = new Random(seed);
            int wins = 0;
            for (int i = 0; i < games; i++) {
                CheckCancellation(cancelled);
                if (careful ? Difficulty.PlayCareful(level, random) : Difficulty.PlayCareless(new GameState(level), random)) {
                    wins++;
                }
            }
            CheckCancellation(cancelled);
            return new Measurement(wins, games - wins);
        }

        public static ReportData ToReport(LevelData level, AcceptanceReport r) => new ReportData {
            carelessWin = (float)r.Careless.WinRate,
            carefulWin = (float)r.Careful.WinRate,
            d = (float)r.Careless.D,
            contentHash = level.ContentHash(),
        };

        public static bool IsReportOutOfDate(LevelData level) => level.report.contentHash != level.ContentHash();
    }
}
