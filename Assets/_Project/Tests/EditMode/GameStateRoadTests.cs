using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class GameStateRoadTests {
        static GameState Make(params string[] rows) => new GameState(new LevelData { rows = rows });

        // L1: an empty cell beside the car is not enough; the road must reach the bottom row.
        [Test]
        public void L1_EmptyCellBesideButNoRoad_IsBlocked() {
            GameState s = Make(
                "A.",
                "B#");
            int a = s.Board.CarAt(0, 0);
            int shaken = Board.NoCar;
            s.CarBlocked += id => shaken = id;

            Assert.That(s.Board.CanLeave(0, 0), Is.False);
            Assert.That(s.Tap(0, 0), Is.EqualTo(TapResult.Blocked));
            Assert.That(shaken, Is.EqualTo(a), "The view needs the event to shake the car.");
            Assert.That(s.Board.CarAt(0, 0), Is.EqualTo(a));
            Assert.That(s.Tray.Cars, Is.Empty);
        }

        // The view drives the car along the same road the rule found, so the path must be real and shortest.
        [Test]
        public void Tap_ReportsShortestRoadPathToBottomRow() {
            GameState s = Make(
                "A...",
                "###.",
                "....",
                ".###");
            int a = s.Board.CarAt(0, 0);
            int left = Board.NoCar;
            System.Collections.Generic.List<(int x, int y)> path = null;
            s.CarLeftGrid += (id, road) => {
                left = id;
                path = new System.Collections.Generic.List<(int x, int y)>(road);
            };

            s.Tap(0, 0);

            Assert.That(left, Is.EqualTo(a));
            Assert.That(path, Is.EqualTo(new[] { (0, 0), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2), (2, 2), (1, 2), (0, 2), (0, 3) }));
        }

        [Test]
        public void BottomRowCar_PathIsJustItsCell() {
            GameState s = Make(
                "##",
                "B#");
            System.Collections.Generic.IReadOnlyList<(int x, int y)> path = null;
            s.CarLeftGrid += (id, road) => path = road;

            s.Tap(0, 1);

            Assert.That(path, Is.EqualTo(new[] { (0, 1) }));
        }

        [Test]
        public void BottomRowCar_CanAlwaysLeave() {
            GameState s = Make(
                "##",
                "B#");
            Assert.That(s.Board.CanLeave(0, 1), Is.True);
        }

        // L2: a winding road counts, but never through a car or a wall.
        [Test]
        public void L2_WindingRoad_ReachesBottom() {
            GameState s = Make(
                "A...",
                "###.",
                "....",
                ".###");
            Assert.That(s.Board.CanLeave(0, 0), Is.True);
        }

        [Test]
        public void L2_WindingRoadCutByCar_IsBlocked() {
            GameState s = Make(
                "A...",
                "###.",
                ".B..",
                ".###");
            Assert.That(s.Board.CanLeave(0, 0), Is.False);
        }

        [Test]
        public void TapOnEmptyWallOrOutside_IsIgnored() {
            GameState s = Make(
                ".#",
                "A.");
            Assert.That(s.Tap(0, 0), Is.EqualTo(TapResult.Ignored));
            Assert.That(s.Tap(1, 0), Is.EqualTo(TapResult.Ignored));
            Assert.That(s.Tap(5, 5), Is.EqualTo(TapResult.Ignored));
        }

        [Test]
        public void GarageCell_BlocksTheRoad() {
            GameState s = Make(
                "A",
                "G",
                ".");
            Assert.That(s.Board.KindAt(0, 1), Is.EqualTo(CellKind.Garage));
            Assert.That(s.Board.CanLeave(0, 0), Is.False);
        }
    }
}
