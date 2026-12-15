using System;
using System.Collections.Generic;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class ColourTests {
        static LevelData FiveColourLevel() => new LevelData {
            rows = new[] { "A#G.B", "BCDEA", "CDECD" },
            garages = new[] { new GarageData { x = 2, y = 0, dir = "Right", cars = "EAB" } },
        };

        [Test]
        public void M1_SixColours_IsReported() {
            var level = new LevelData { rows = new[] { "AAABBB", "CCCDDD", "EEEJJJ" } };
            Assert.That(level.Validate(), Has.Some.Contains("6 colours"));
        }

        [Test]
        public void M1_BannedPair_IsReported() {
            var level = new LevelData {
                rows = new[] { "AAAG." },
                garages = new[] { new GarageData { x = 3, y = 0, dir = "Right", cars = "FFF" } },
            };
            Assert.That(level.Validate(), Has.Some.Contains("Banned colour pair"));
        }

        [Test]
        public void LetterOutsidePalette_IsReported() {
            var level = new LevelData { rows = new[] { "LLL" } };
            Assert.That(level.Validate(), Has.Some.Contains("Unknown character"));
        }

        [Test]
        public void M2_Replay50Times_AlwaysValid_NeverTheSetJustPlayed() {
            LevelData current = FiveColourLevel();
            Assert.That(current.Validate(), Is.Empty);
            var random = new Random(42);
            for (int replay = 1; replay <= 50; replay++) {
                string lastSet = LevelVariant.ColourSetOf(current);
                LevelData next = LevelVariant.Recolour(current, lastSet, random);
                Assert.That(next.Validate(), Is.Empty, $"Replay {replay}");
                Assert.That(LevelVariant.ColourSetOf(next), Is.Not.EqualTo(lastSet), $"Replay {replay}");
                current = next;
            }
        }

        [Test]
        public void M3_Recolour_KeepsWhichCarsMatch() {
            LevelData before = FiveColourLevel();
            LevelData after = LevelVariant.Recolour(FiveColourLevel(), LevelVariant.ColourSetOf(before), new Random(17));
            var beforeCars = new List<char>();
            var afterCars = new List<char>();
            Assert.That(after.rows.Length, Is.EqualTo(before.rows.Length));
            for (int y = 0; y < before.rows.Length; y++) {
                Assert.That(after.rows[y].Length, Is.EqualTo(before.rows[y].Length));
                for (int x = 0; x < before.rows[y].Length; x++) {
                    char cell = before.rows[y][x];
                    if (Palette.Contains(cell)) {
                        beforeCars.Add(cell);
                        afterCars.Add(after.rows[y][x]);
                    }
                    else {
                        Assert.That(after.rows[y][x], Is.EqualTo(cell), $"Cell ({x},{y})");
                    }
                }
            }

            Assert.That(after.garages.Length, Is.EqualTo(before.garages.Length));
            for (int i = 0; i < before.garages.Length; i++) {
                GarageData original = before.garages[i];
                GarageData recoloured = after.garages[i];
                Assert.That(recoloured.x, Is.EqualTo(original.x));
                Assert.That(recoloured.y, Is.EqualTo(original.y));
                Assert.That(recoloured.dir, Is.EqualTo(original.dir));
                Assert.That(recoloured.cars.Length, Is.EqualTo(original.cars.Length));
                beforeCars.AddRange(original.cars);
                afterCars.AddRange(recoloured.cars);
            }

            for (int i = 0; i < beforeCars.Count; i++) {
                Assert.That(Palette.Contains(afterCars[i]), Is.True);
                for (int j = i + 1; j < beforeCars.Count; j++) {
                    Assert.That(afterCars[i] == afterCars[j], Is.EqualTo(beforeCars[i] == beforeCars[j]),
                        $"Car positions {i} and {j}");
                }
            }
        }

        [Test]
        public void FirstColourSet_IsSortedLetters() {
            var level = new LevelData { rows = new[] { "DDD", "AAA", "BBB" } };
            Assert.That(LevelVariant.ColourSetOf(level), Is.EqualTo("ABD"));
        }
    }
}
