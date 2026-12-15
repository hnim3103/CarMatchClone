using System.Collections.Generic;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    // Rule 5 in 01_GAME_RULES.md. Each level is one column: the garage on top faces Down.
    public class GarageTests {
        static GameState Make(string cars, params string[] rows) => new GameState(new LevelData {
            rows = rows,
            garages = new[] { new GarageData { x = 0, y = 0, dir = "Down", cars = cars } },
        });

        // L9
        [Test]
        public void L9_FrontEmptyAtStart_CarComesOutAtOnce() {
            GameState s = Make("AB", "G", ".");
            int front = s.Board.CarAt(0, 1);
            Assert.That(front, Is.Not.EqualTo(Board.NoCar));
            Assert.That(s.ColourOf(front), Is.EqualTo('A'), "Cars come out in the stored order.");
            Assert.That(s.Garages[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void FrontBlocked_NothingComesOut_UntilItIsFree() {
            GameState s = Make("A", "G", "B");
            int blocker = s.Board.CarAt(0, 1);
            Assert.That(s.ColourOf(blocker), Is.EqualTo('B'));
            Assert.That(s.Garages[0].Count, Is.EqualTo(1));

            s.Tap(0, 1);
            Assert.That(s.ColourOf(s.Board.CarAt(0, 1)), Is.EqualTo('A'));
            Assert.That(s.Garages[0].Count, Is.EqualTo(0));
        }

        [Test]
        public void TakingTheGarageCar_BringsOutTheNextOne_AndRaisesTheEvent() {
            GameState s = Make("AB", "G", ".");
            var seen = new List<int>();
            s.CarLeftGarage += (garage, car) => seen.Add(car);

            s.Tap(0, 1);
            int next = s.Board.CarAt(0, 1);
            Assert.That(s.ColourOf(next), Is.EqualTo('B'));
            Assert.That(seen, Is.EqualTo(new[] { next }));
        }

        [Test]
        public void WonOnlyWhenTheGarageIsEmptyToo() {
            GameState s = Make("AAA", "G", ".");
            s.Tap(0, 1);
            s.Tap(0, 1);
            Assert.That(s.IsWon, Is.False);
            s.Tap(0, 1);
            Assert.That(s.IsWon, Is.True);
        }

        [Test]
        public void GarageCarIds_ComeAfterBoardCars() {
            GameState s = Make("A", "G", "B");
            Assert.That(s.Board.CarAt(0, 1), Is.EqualTo(0), "Board cars are numbered first.");
            s.Tap(0, 1);
            Assert.That(s.Board.CarAt(0, 1), Is.EqualTo(1));
        }
    }
}
