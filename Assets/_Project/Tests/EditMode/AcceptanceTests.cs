using System;
using System.Collections.Generic;
using System.Linq;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class AcceptanceTests {
        static AcceptanceSettings Settings() => new AcceptanceSettings {
            CarelessGames = 100,
            CarefulGames = 2,
            MinCarefulWin = 1,
        };

        static LevelData EasyBoard() => new LevelData { rows = new[] { "ABA", "BAB" } };

        [Test]
        public void InvalidDataStopsBeforeSolver() {
            var level = new LevelData { rows = new[] { "AAA", "###" } };
            AcceptanceReport report = LevelAcceptance.Check(level, Settings());
            Assert.That(report.DataErrors, Is.Not.Empty);
            Assert.That(report.Reasons.Single(), Does.Contain("walled in"));
            Assert.That(report.Solver, Is.EqualTo(SolveResult.Unknown));
            Assert.That(report.Passed, Is.False);
        }

        [Test]
        public void ForcedGarageOrderFailsSolver() {
            var level = new LevelData {
                rows = new[] { "G." },
                garages = new[] { new GarageData { dir = "Right", cars = "AABBCCDDABCD" } },
            };
            AcceptanceSettings settings = Settings();
            settings.TargetCarelessWin = 0;
            AcceptanceReport report = LevelAcceptance.Check(level, settings);
            Assert.That(report.DataErrors, Is.Empty);
            Assert.That(report.Solver, Is.EqualTo(SolveResult.Unsolvable));
            Assert.That(report.Reasons.Single(), Does.Contain("no solution"));
            Assert.That(report.Careless.Wins + report.Careless.Losses, Is.Zero);
            Assert.That(report.Passed, Is.False);
        }

        [Test]
        public void HandPaintedLevelPassesWithoutMeasurements() {
            AcceptanceReport report = LevelAcceptance.Check(EasyBoard(), Settings());
            Assert.That(report.Passed, Is.True);
            Assert.That(report.Solver, Is.EqualTo(SolveResult.Solvable));
            Assert.That(report.Reasons, Is.Empty);
            Assert.That(report.Careless.Wins + report.Careless.Losses + report.Careful.Wins + report.Careful.Losses, Is.Zero);
        }

        [TestCase(0.40, false)]
        [TestCase(0.97, true)]
        public void CarelessRateUsesInclusiveThreePointTolerance(double target, bool passes) {
            AcceptanceSettings settings = Settings();
            settings.TargetCarelessWin = target;
            AcceptanceReport report = LevelAcceptance.Check(EasyBoard(), settings);
            Assert.That(report.Passed, Is.EqualTo(passes));
            Assert.That(report.Careful.Wins, Is.EqualTo(settings.CarefulGames));
            if (!passes) {
                Assert.That(report.Reasons.Single(), Is.EqualTo("Careless win rate 100% is not within 3 points of the target 40%."));
            }
        }

        [Test]
        public void CancelledCheckReportsInterruption() {
            AcceptanceSettings settings = Settings();
            settings.TargetCarelessWin = 1;
            int polls = 0;
            AcceptanceReport report = LevelAcceptance.Check(EasyBoard(), settings, () => ++polls == 8);
            Assert.That(report.Passed, Is.False);
            Assert.That(report.Solver, Is.EqualTo(SolveResult.Solvable));
            Assert.That(report.Careful.Wins, Is.Zero);
            Assert.That(report.Reasons.Single(), Does.Contain("cancelled"));
        }

        [Test]
        public void D6_ReportOutOfDate_AfterEdit() {
            LevelData level = EasyBoard();
            AcceptanceSettings settings = Settings();
            settings.TargetCarelessWin = 1;
            AcceptanceReport measured = LevelAcceptance.Check(level, settings);
            level.report = LevelAcceptance.ToReport(level, measured);
            Assert.That(level.report.carelessWin, Is.EqualTo(1));
            Assert.That(level.report.carefulWin, Is.EqualTo(1));
            Assert.That(level.report.d, Is.EqualTo((float)measured.Careless.D));
            Assert.That(LevelAcceptance.IsReportOutOfDate(level), Is.False);
            level.rows[0] = "AAB";
            Assert.That(LevelAcceptance.IsReportOutOfDate(level), Is.True);
        }

        static string Cars(LevelData level) => new string(level.rows.Concat(level.garages.Select(g => g.cars))
            .SelectMany(s => s).Where(LevelData.IsColour).OrderBy(c => c).ToArray());

        [TestCase(false)]
        [TestCase(true)]
        public void VariantsPreserveLayoutCountsAndSolvability(bool withGarage) {
            LevelData level = withGarage ? new LevelData {
                rows = new[] { "AG#B", "B.A." },
                garages = new[] { new GarageData { x = 1, dir = "Down", cars = "BA" } },
            } : EasyBoard();
            string hash = level.ContentHash();
            level.variants = LevelVariant.MakeVariants(level, 3, Settings(), new Random(7));
            Assert.That(level.ContentHash(), Is.EqualTo(hash));
            Assert.That(level.variants.Length, Is.InRange(1, 3));
            var seen = new HashSet<string> { hash };
            for (int i = 0; i < level.variants.Length; i++) {
                LevelData candidate = level.WithVariant(i);
                Assert.That(seen.Add(candidate.ContentHash()), Is.True);
                Assert.That(candidate.Validate(), Is.Empty);
                Assert.That(Solver.Solve(new GameState(candidate), 1000), Is.EqualTo(SolveResult.Solvable));
                Assert.That(Cars(candidate), Is.EqualTo(Cars(level)));
                Assert.That(candidate.rows[1], Is.EqualTo(level.rows[1]));
                Assert.That(level.variants[i].garageCars.Length, Is.EqualTo(level.garages.Length));
                if (withGarage) {
                    Assert.That(candidate.rows[0].Substring(1, 2), Is.EqualTo("G#"));
                    Assert.That(candidate.garages[0].cars.Length, Is.EqualTo(2));
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void PickForReplayChangesColoursAndUsesAvailableArrangement(bool withVariant) {
            LevelData level = EasyBoard();
            if (withVariant) {
                level.variants = new[] { new VariantData { rows = new[] { "AAB", "BAB" } } };
            }
            string last = LevelVariant.ColourSetOf(level);
            var random = new Random(11);
            for (int i = 0; i < 30; i++) {
                LevelData replay = LevelVariant.PickForReplay(level, last, random);
                Assert.That(replay.rows[0][0] == replay.rows[0][1], Is.EqualTo(withVariant));
                string next = LevelVariant.ColourSetOf(replay);
                Assert.That(next, Is.Not.EqualTo(last));
                last = next;
            }
        }

        [TestCase(0, 0.5)]
        [TestCase(-2.2, 0.90)]
        [TestCase(1.7, 0.15)]
        public void WinRateForDMatchesLevelTable(double d, double expected) {
            Assert.That(LevelGenerator.WinRateForD(d), Is.EqualTo(expected).Within(0.005));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void GenerateReturnsRepeatableAcceptedBoard(int garages) {
            var settings = new GeneratorSettings {
                Columns = 4,
                Rows = 3,
                Colours = 2,
                Garages = garages,
                CarsPerGarage = 2,
                TargetD = -10,
                WallShare = 0.15,
                Seed = 42,
            };
            AcceptanceSettings check = Settings();
            var attempts = new List<int>();
            LevelData level = LevelGenerator.Generate(settings, check, progress: attempts.Add);
            Assert.That(level, Is.Not.Null);
            Assert.That(attempts, Is.EqualTo(Enumerable.Range(1, attempts.Count)));
            Assert.That(level.Validate(), Is.Empty);
            Assert.That(Solver.Solve(new GameState(level), 1000), Is.EqualTo(SolveResult.Solvable));
            Assert.That(LevelVariant.ColourSetOf(level).Length, Is.EqualTo(2));
            Assert.That(level.garages.Length, Is.EqualTo(garages));
            Assert.That(level.rows.Last(), Does.Not.Contain("#"));
            foreach (GarageData garage in level.garages) {
                Assert.That(garage.cars.Length, Is.EqualTo(2));
                garage.TryGetFront(out int x, out int y);
                Assert.That(level.rows[y][x], Is.EqualTo(LevelData.Road));
            }
            Assert.That(LevelAcceptance.IsReportOutOfDate(level), Is.False);
            Assert.That(LevelGenerator.Generate(settings, check).ContentHash(), Is.EqualTo(level.ContentHash()));
            Assert.That(check.TargetCarelessWin, Is.Null);
        }

        [TestCase(false, 3)]
        [TestCase(true, 1)]
        public void GenerateStopsOnAttemptLimitOrCancellation(bool cancel, int expectedAttempts) {
            var settings = new GeneratorSettings { Columns = 4, Rows = 3, Colours = 2, MaxAttempts = 3 };
            var attempts = new List<int>();
            LevelData result = LevelGenerator.Generate(settings, Settings(), () => cancel && attempts.Count > 0, attempts.Add);
            Assert.That(result, Is.Null);
            Assert.That(attempts, Is.EqualTo(Enumerable.Range(1, expectedAttempts)));
        }
    }
}
