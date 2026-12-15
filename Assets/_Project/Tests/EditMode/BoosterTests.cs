using System.Linq;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    // Rule 6 in 01_GAME_RULES.md; case ids from 05_TEST_PLAN.md.
    public class BoosterTests {
        static GameState Make(params string[] rows) => new GameState(new LevelData { rows = rows });

        static GameState WithGarage(string cars, params string[] rows) => new GameState(new LevelData {
            rows = rows,
            garages = new[] { new GarageData { x = 0, y = 0, dir = "Down", cars = cars } },
        });

        static string Colours(GameState s, System.Collections.Generic.IEnumerable<int> cars) =>
            new string(cars.Select(s.ColourOf).ToArray());

        // ---------- Undo ----------
        [Test]
        public void N1_UndoAfterGarageCarTookTheCell_PutsItBackInside() {
            GameState s = WithGarage("B", "G", "A");
            int a = s.Board.CarAt(0, 1);
            s.Tap(0, 1);
            Assert.That(s.Garages[0].Count, Is.EqualTo(0));

            Assert.That(s.Undo(), Is.True);
            Assert.That(s.Board.CarAt(0, 1), Is.EqualTo(a));
            Assert.That(s.Garages[0].Count, Is.EqualTo(1));
            Assert.That(s.Tray.Cars, Is.Empty);
        }

        [Test]
        public void N2_UndoAfterMatch_IsNotAvailable() {
            GameState s = Make("AAAB");
            s.Tap(0, 0);
            s.Tap(1, 0);
            s.Tap(2, 0);
            Assert.That(s.CanUndo, Is.False);
            Assert.That(s.Undo(), Is.False);
        }

        [Test]
        public void N3_UndoAfterCarCameBackFromWaitingRow_IsNotAvailable() {
            GameState s = Make("AB");
            s.Tap(0, 0);
            s.AddSlot();
            s.Tap(1, 0);
            Assert.That(s.CanUndo, Is.True);
            s.TapWaiting(0);
            Assert.That(s.CanUndo, Is.False);
        }

        [Test]
        public void N4_UndoTwice_SecondDoesNothing() {
            GameState s = Make("AB");
            int a = s.Board.CarAt(0, 0);
            s.Tap(1, 0);
            s.Tap(0, 0);
            Assert.That(s.Undo(), Is.True);
            Assert.That(s.Undo(), Is.False);
            Assert.That(s.Board.CarAt(0, 0), Is.EqualTo(a));
            Assert.That(Colours(s, s.Tray.Cars), Is.EqualTo("B"));
        }

        [Test]
        public void UndoAfterAnotherBooster_IsNotAvailable() {
            GameState s = Make("ABC");
            s.Tap(0, 0);
            s.Tap(1, 0);
            s.AddSlot();
            s.Tap(2, 0);
            s.Magnet();
            Assert.That(s.CanUndo, Is.False);
        }

        // ---------- + Slot and the waiting row ----------
        [Test]
        public void N6_AddSlotWithOnePlaceLeft_MovesExactlyOneCar() {
            // No G in test rows: G marks a garage cell.
            GameState s = Make("ABCDEFHI");
            for (int x = 0; x < 3; x++) {
                s.Tap(x, 0);
            }

            s.AddSlot();
            for (int x = 3; x < 6; x++) {
                s.Tap(x, 0);
            }

            s.AddSlot();
            s.Tap(6, 0);
            s.Tap(7, 0);
            Assert.That(s.WaitingRow.FreePlaces, Is.EqualTo(1));

            Assert.That(s.AddSlot(), Is.True);
            Assert.That(Colours(s, s.WaitingRow.Cars), Is.EqualTo("ABCDEFI"));
            Assert.That(Colours(s, s.Tray.Cars), Is.EqualTo("H"));

            // N7
            Assert.That(s.CanAddSlot, Is.False);
        }

        [Test]
        public void AddSlot_MovesUpToThreeFromTheRightEnd_InOrder() {
            GameState s = Make("ABCD");
            for (int x = 0; x < 4; x++) {
                s.Tap(x, 0);
            }

            s.AddSlot();
            Assert.That(Colours(s, s.WaitingRow.Cars), Is.EqualTo("BCD"));
            Assert.That(Colours(s, s.Tray.Cars), Is.EqualTo("A"));
        }

        [Test]
        public void AddSlotWithEmptyTray_IsNotAvailable() {
            GameState s = Make("AB");
            Assert.That(s.CanAddSlot, Is.False);
            Assert.That(s.AddSlot(), Is.False);
        }

        [Test]
        public void WaitingRowCar_GoesBackUnderTrayRules_OthersCloseUp() {
            GameState s = Make("ABCA");
            s.Tap(0, 0);
            s.Tap(1, 0);
            s.Tap(2, 0);
            s.AddSlot(); // A B C all wait
            s.Tap(3, 0); // tray: A
            Assert.That(s.TapWaiting(1), Is.EqualTo(TapResult.Taken));
            Assert.That(Colours(s, s.Tray.Cars), Is.EqualTo("AB"));
            Assert.That(Colours(s, s.WaitingRow.Cars), Is.EqualTo("AC"));
        }

        [Test]
        public void WaitingRowCars_NeverMatchOnTheirOwn() {
            GameState s = Make("AAAB");
            s.Tap(0, 0);
            s.Tap(1, 0);
            s.AddSlot();
            s.Tap(2, 0);
            s.Tap(3, 0);
            s.AddSlot(); // waiting: A A A B
            Assert.That(Colours(s, s.WaitingRow.Cars), Is.EqualTo("AAAB"));
            Assert.That(s.IsWon, Is.False);
        }

        // ---------- Magnet ----------
        [Test]
        public void N8_MagnetWithOneInTray_PullsTwo_BlockedOnesIncluded() {
            GameState s = Make(
                "AA#",
                "BBA");
            s.Tap(2, 1);
            Assert.That(s.Magnet(), Is.True);
            Assert.That(s.Tray.Cars, Is.Empty);
            Assert.That(s.Board.CarCount, Is.EqualTo(2));
        }

        [Test]
        public void N9_MagnetAtSixNeedingTwo_ClearsAndIsNotALoss() {
            GameState s = Make(
                "DD####",
                "ABBCCD");
            for (int x = 0; x < 6; x++) {
                s.Tap(x, 1);
            }

            Assert.That(s.Tray.Cars.Count, Is.EqualTo(6));
            Assert.That(s.Magnet(), Is.True);
            Assert.That(s.IsLost, Is.False);
            Assert.That(Colours(s, s.Tray.Cars), Is.EqualTo("ABBCC"));
        }

        [Test]
        public void N10_MagnetWhenMissingCarIsInAGarage_TakesItOut_CountDrops() {
            GameState s = WithGarage("CAA",
                "G#",
                "BA");
            s.Tap(1, 1);
            Assert.That(s.Garages[0].Count, Is.EqualTo(3));
            Assert.That(s.Magnet(), Is.True);
            Assert.That(s.Tray.Cars, Is.Empty);
            Assert.That(s.Garages[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void Magnet_PrefersCarsWithARoadOut() {
            GameState s = Make(
                "A..",
                "B.A",
                "AA.");
            s.Tap(0, 2); // tray: A; needs 2 more
            int free1 = s.Board.CarAt(1, 2);
            int free2 = s.Board.CarAt(2, 1);
            int blocked = s.Board.CarAt(0, 0);
            Assume.That(s.Board.CanLeave(0, 0), Is.False);

            s.Magnet();
            Assert.That(s.Board.CarAt(1, 2), Is.EqualTo(Board.NoCar));
            Assert.That(s.Board.CarAt(2, 1), Is.EqualTo(Board.NoCar));
            Assert.That(s.Board.CarAt(0, 0), Is.EqualTo(blocked));
            Assert.That(free1, Is.Not.EqualTo(free2));
        }

        [Test]
        public void MagnetWithEmptyTray_IsNotAvailable() {
            Assert.That(Make("AAA").CanMagnet, Is.False);
        }

        // ---------- Shuffle ----------
        [Test]
        public void N11_ShuffleWhenNothingCanHelp_LeavesBoardUnchanged() {
            GameState s = Make(
                "DE....",
                "AABBCC");
            for (int x = 0; x < 6; x++) {
                s.Tap(x, 1);
            }

            int d = s.Board.CarAt(0, 0);
            int e = s.Board.CarAt(1, 0);
            Assert.That(s.Shuffle(), Is.False);
            Assert.That(s.Board.CarAt(0, 0), Is.EqualTo(d));
            Assert.That(s.Board.CarAt(1, 0), Is.EqualTo(e));
        }

        [Test]
        public void Shuffle_KeepsAWinnableArrangement_AndPrefersATripleWithinReach() {
            GameState s = Make("B", "C", "C", "C", "B", "B");
            s.Tap(0, 5);
            s.Tap(0, 4); // tray: B B, and the last B is buried at the top
            Assert.That(s.Shuffle(), Is.True);
            Assert.That(s.ColourOf(s.Board.CarAt(0, 3)), Is.EqualTo('B'));
            Assert.That(Solver.Solve(s, 10000), Is.EqualTo(SolveResult.Solvable));
        }

        [Test]
        public void ShuffleWithFewerThanTwoGridCars_IsNotAvailable() {
            Assert.That(Make("A..").CanShuffle, Is.False);
        }

        // ---------- Solver ----------
        [Test]
        public void Solver_FindsAWin() {
            Assert.That(Solver.Solve(Make("ABAB", "BABA", "AABB"), 10000), Is.EqualTo(SolveResult.Solvable));
        }

        [Test]
        public void Solver_ProvesALoss() {
            Assert.That(Solver.Solve(Make("ABCDEFH"), 10000), Is.EqualTo(SolveResult.Unsolvable));
        }

        [Test]
        public void Solver_DoesNotChangeTheGameItChecks() {
            GameState s = Make("AAB", "BBA");
            Solver.Solve(s, 10000);
            Assert.That(s.Board.CarCount, Is.EqualTo(6));
            Assert.That(s.Tray.Cars, Is.Empty);
        }
    }
}
