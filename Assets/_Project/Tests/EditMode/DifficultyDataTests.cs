using System;
using System.Collections.Generic;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class DifficultyDataTests {
        [Test]
        public void D1_WalledInCar_IsRejected() {
            var level = new LevelData { rows = new[] { "A#.", "##.", "AA." } };
            Assert.That(level.Validate(), Is.EqualTo(new[] { "Car at (0,0) is walled in." }));

            level.rows = new[] { ".G.", "##.", "..." };
            level.garages = new[] { new GarageData { x = 1, dir = "Left", cars = "AAA" } };
            Assert.That(level.Validate(), Is.EqualTo(new[] { "Garage at (1,0) opens onto a walled-in cell." }));
        }

        [Test]
        public void D1_CarBehindOtherCars_IsNotWalledIn() {
            var level = new LevelData { rows = new[] { "A", "A", "A" } };
            Assert.That(level.Validate(), Is.Empty);
        }

        [Test]
        public void D2_SolverMatchesTryingEverything() {
            var random = new Random(1402);
            int checkedBoards = 0;
            for (int i = 0; i < 200; i++) {
                LevelData level = RandomBoard(random, 4);
                if (level.Validate().Count == 0) {
                    CheckSolver(level);
                    checkedBoards++;
                }
            }
            Assert.That(checkedBoards, Is.GreaterThan(100));

            // A single winding lane forces seven taps before any triple can clear.
            var forcedLoss = new LevelData { rows = new[] { "ABCD.", "D####", "CBADC", "####B", "####A" } };
            Assert.That(forcedLoss.Validate(), Is.Empty);
            Assert.That(CheckSolver(forcedLoss), Is.EqualTo(SolveResult.Unsolvable));
        }

        static SolveResult CheckSolver(LevelData level) {
            var state = new GameState(level);
            SolveResult expected = CanWin(state) ? SolveResult.Solvable : SolveResult.Unsolvable;
            SolveResult actual = Solver.Solve(state, 100000);
            Assert.That(actual, Is.EqualTo(expected), string.Join("/", level.rows));
            return actual;
        }

        static bool CanWin(GameState state) {
            if (state.IsWon || state.IsLost) {
                return state.IsWon;
            }
            foreach ((int x, int y) in state.Board.CarCells()) {
                GameState next = state.Clone();
                if (next.Tap(x, y) == TapResult.Taken && CanWin(next)) {
                    return true;
                }
            }
            return false;
        }

        [Test]
        public void D3_SolverSolution_WinsWithTheRealRules() {
            var plain = new LevelData { rows = new[] { "AAA", "BBB" } };
            var garage = new LevelData {
                rows = new[] { "G.A", "BBB" },
                garages = new[] { new GarageData { dir = "Right", cars = "AA" } },
            };
            var solution = new List<SolverStep>();
            foreach (LevelData level in new[] { plain, garage }) {
                var start = new GameState(level);
                var replay = new GameState(level);
                if (level == plain) {
                    foreach (GameState state in new[] { start, replay }) {
                        Assert.That(state.Tap(0, 1), Is.EqualTo(TapResult.Taken));
                        Assert.That(state.AddSlot(), Is.True);
                    }
                }
                Assert.That(Solver.Solve(start, 100000, solution), Is.EqualTo(SolveResult.Solvable));
                foreach (SolverStep step in solution) {
                    TapResult result = step.FromWaiting ? replay.TapWaiting(step.X) : replay.Tap(step.X, step.Y);
                    Assert.That(result, Is.EqualTo(TapResult.Taken));
                }
                Assert.That(replay.IsWon, Is.True);
            }
        }

        [Test]
        public void D4_TwoOrThreeColours_CanNeverBeLost() {
            var random = new Random(1404);
            for (int i = 0; i < 200; i++) {
                LevelData level;
                do {
                    level = RandomBoard(random, 3);
                } while (level.Validate().Count > 0);

                var state = new GameState(level);
                List<(int x, int y)> moves = state.Board.CarsWithRoadOut();
                while (moves.Count > 0) {
                    (int x, int y) = moves[random.Next(moves.Count)];
                    Assert.That(state.Tap(x, y), Is.EqualTo(TapResult.Taken));
                    Assert.That(state.IsLost, Is.False);
                    moves = state.Board.CarsWithRoadOut();
                }
                Assert.That(state.IsWon, Is.True, string.Join("/", level.rows));
            }
        }

        static LevelData RandomBoard(Random random, int maxColours) {
            int colours = random.Next(2, maxColours + 1);
            int height = random.Next(colours == 2 ? 2 : 3, 4);
            int carCount = 3 * colours;
            int width = random.Next(Math.Max(2, (carCount + height - 1) / height), 5);
            var cells = new char[width * height];
            for (int i = 0; i < cells.Length; i++) {
                cells[i] = i < carCount ? "ABCD"[i / 3] : (random.Next(2) == 0 ? '#' : '.');
            }
            for (int i = cells.Length - 1; i > 0; i--) {
                int j = random.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }
            var rows = new string[height];
            for (int y = 0; y < height; y++) {
                rows[y] = new string(cells, y * width, width);
            }
            return new LevelData { rows = rows };
        }

        static LevelData LevelWithVariant() => new LevelData {
            id = 17,
            rows = new[] { "G#A", "BBB" },
            garages = new[] { new GarageData { dir = "Down", cars = "AA" } },
            variants = new[] { new VariantData { rows = new[] { "G#B", "AAA" }, garageCars = new[] { "BB" } } },
        };

        [Test]
        public void D6_ContentHash_ChangesWhenLevelChanges_NotWhenReportChanges() {
            LevelData level = LevelWithVariant();
            string hash = level.ContentHash();
            Assert.That(hash, Does.Match("^[0-9a-f]{16}$"));
            Assert.That(LevelWithVariant().ContentHash(), Is.EqualTo(hash));
            level.id++;
            level.report.d = 3;
            level.report.contentHash = hash;
            level.variants[0].rows[0] = "G#A";
            Assert.That(level.ContentHash(), Is.EqualTo(hash));
            level.rows[1] = "ABB";
            Assert.That(level.ContentHash(), Is.Not.EqualTo(hash));
            level.rows[1] = "BBB";
            level.garages[0].cars = "AB";
            Assert.That(level.ContentHash(), Is.Not.EqualTo(hash));
        }

        [Test]
        public void WithVariant_TakesRowsAndGarageCars() {
            LevelData level = LevelWithVariant();
            LevelData copy = level.WithVariant(0);
            Assert.That(copy.id, Is.EqualTo(level.id));
            Assert.That(copy.traySize, Is.EqualTo(level.traySize));
            Assert.That(copy.rows, Is.EqualTo(level.variants[0].rows));
            Assert.That(copy.garages[0].cars, Is.EqualTo("BB"));
            Assert.That(level.garages[0].cars, Is.EqualTo("AA"));
            Assert.That(copy.garages[0].dir, Is.EqualTo(level.garages[0].dir));
            Assert.That(copy.variants, Is.Empty);
            Assert.That(copy.report, Is.SameAs(level.report));
        }
    }
}
