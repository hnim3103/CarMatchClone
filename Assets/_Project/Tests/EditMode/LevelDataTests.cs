using System.Collections.Generic;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class LevelDataTests {
        // The example from section 1 of 03_LEVELS_AND_DIFFICULTY.md.
        static LevelData Example() => new LevelData {
            id = 3,
            rows = new[] { "AG.B", "B.#A", "ABBA" },
            garages = new[] { new GarageData { x = 1, y = 0, dir = "Down", cars = "BBAACCC" } },
        };

        [Test]
        public void DocExample_IsValid() => Assert.That(Example().Validate(), Is.Empty);

        [TestCase(new[] { "AAA", "BB" }, "differ in length")]
        [TestCase(new[] { "AAA?" }, "Unknown character")]
        [TestCase(new[] { "AAAB" }, "not a multiple of 3")]
        [TestCase(new[] { "AAABBBCCCDDDEEEFFF" }, "exceeds")]
        [TestCase(new[] { "AAABBBCC", "CDDDEEEF", "FF......" }, "6 colours")]
        public void BadRows_AreReported(string[] rows, string expected) {
            List<string> errors = new LevelData { rows = rows }.Validate();
            Assert.That(errors, Has.Some.Contains(expected));
        }

        [Test]
        public void GarageFacingWall_IsReported() {
            LevelData level = Example();
            level.garages[0].dir = "Up"; // row 0, so Up is outside the grid
            Assert.That(level.Validate(), Has.Some.Contains("faces a wall or the outside"));
        }

        [Test]
        public void TwoGaragesSharingFrontCell_AreReported() {
            LevelData level = new LevelData {
                rows = new[] { "G.G", "AAA" },
                garages = new[] {
                    new GarageData { x = 0, y = 0, dir = "Right", cars = "" },
                    new GarageData { x = 2, y = 0, dir = "Left", cars = "" },
                },
            };
            Assert.That(level.Validate(), Has.Some.Contains("share the front cell"));
        }
    }
}
