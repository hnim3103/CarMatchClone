using System;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class DifficultyTests {
        static LevelData MidDifficulty() => new LevelData {
            rows = new[] { "G#.#.", "A#C#A", "A#D#B", "A.A#C", "D.B.E", "C#E#D" },
            garages = new[] { new GarageData { x = 0, y = 0, dir = "Down", cars = "ABE" } },
        };

        [Test]
        public void DFormula_MatchesTheDocs() {
            Assert.That(new Measurement(0, 0).D, Is.Zero);
            Assert.That(new Measurement(10, 30).D, Is.EqualTo(Math.Log(30.5 / 10.5)).Within(1e-12));
        }

        [Test]
        public void CarelessPlayer_NeverLosesTwoColourBoards() {
            foreach (string[] rows in new[] {
                new[] { "AAA", "BBB" },
                new[] { "ABA", "BAB", "ABA", "BAB" },
                new[] { "A#B", "A#B", "B#A" },
            }) {
                Measurement result = Difficulty.MeasureCareless(new LevelData { rows = rows }, 200, 1);
                Assert.That(result.Wins, Is.EqualTo(200));
                Assert.That(result.Losses, Is.Zero);
            }
        }

        [Test]
        public void CarelessPlayer_PrefersCompletingATriple() {
            var level = new LevelData { rows = new[] { "CCC...", "ABABAB" } };
            for (int seed = 0; seed < 50; seed++) {
                var state = new GameState(level);
                state.Tap(0, 1);
                state.Tap(1, 1);
                state.Tap(2, 1);
                int expected = state.Board.CarAt(4, 1);
                int? first = null;
                state.CarTaken += (id, slot) => first ??= id;
                Difficulty.PlayCareless(state, new Random(seed));
                Assert.That(first, Is.EqualTo(expected));
            }
        }

        [Test]
        public void D5_SameLevelTwoSeeds_WinRatesWithin3Points() {
            LevelData level = MidDifficulty();
            Assert.That(level.Validate(), Is.Empty);
            Measurement first = Difficulty.MeasureCareless(level, 3000, 1);
            Measurement second = Difficulty.MeasureCareless(level, 3000, 2);
            TestContext.WriteLine($"Careless wins per 3000 games: {first.Wins}, {second.Wins}");
            Assert.That(first.WinRate, Is.InRange(0.1, 0.9));
            Assert.That(Math.Abs(first.WinRate - second.WinRate), Is.LessThan(0.03));
        }

        [Test]
        public void CarefulPlayer_WinsAtLeastAsOftenAsCareless() {
            LevelData level = MidDifficulty();
            Measurement careless = Difficulty.MeasureCareless(level, 200, 1);
            Measurement careful = Difficulty.MeasureCareful(level, 20, 1);
            TestContext.WriteLine($"Careful wins: {careful.Wins}/20, careless wins: {careless.Wins}/200");
            Assert.That(careful.WinRate, Is.GreaterThanOrEqualTo(careless.WinRate - 0.05));
        }

        [Test]
        public void SameSeed_SameResult() {
            LevelData level = MidDifficulty();
            Measurement first = Difficulty.MeasureCareless(level, 200, 42);
            Measurement second = Difficulty.MeasureCareless(level, 200, 42);
            Assert.That(second.Wins, Is.EqualTo(first.Wins));
        }
    }
}
