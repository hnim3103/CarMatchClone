using System.Linq;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    // Targets for the tray rules (01_GAME_RULES.md sections 3 and 4). They fail until AddToTray and IsWon are written.
    public class GameStateTrayTests {
        static GameState Make(params string[] rows) => new GameState(new LevelData { rows = rows });

        static string TrayColours(GameState s) => new string(s.Tray.Cars.Select(s.ColourOf).ToArray());

        static void TapBottomRow(GameState s) {
            for (int x = 0; x < s.Board.Columns; x++) {
                s.Tap(x, s.Board.Rows - 1);
            }
        }

        // L3, checked by car id: colours alone cannot tell left of A from right of A.
        [Test]
        public void L3_NewCarParksRightOfLastSameColour_ById() {
            string colours = "ABA";
            var tray = new Tray(GameConstants.TraySize, id => colours[id]);
            Assert.That(tray.Add(0), Is.EqualTo(0));
            Assert.That(tray.Add(1), Is.EqualTo(1));
            Assert.That(tray.Add(2), Is.EqualTo(1), "Returns the slot it parked in.");
            Assert.That(tray.Cars, Is.EqualTo(new[] { 0, 2, 1 }));
        }

        // L3
        [Test]
        public void L3_SameColour_GoesDirectlyRightOfIt() {
            GameState s = Make("ABA");
            TapBottomRow(s);
            Assert.That(TrayColours(s), Is.EqualTo("AAB"));
        }

        [Test]
        public void L3_NewColour_GoesToTheEnd_ThenSameColourPushesOthersRight() {
            GameState s = Make("ABCB");
            TapBottomRow(s);
            Assert.That(TrayColours(s), Is.EqualTo("ABBC"));
        }

        [Test]
        public void Triple_Disappears_AndOthersCloseUp() {
            GameState s = Make("ABAA");
            TapBottomRow(s);
            Assert.That(TrayColours(s), Is.EqualTo("B"));
        }

        // L5
        [Test]
        public void L5_SeventhCarWithoutTriple_IsImmediateLoss() {
            GameState s = Make(
                "E......",
                "AABBCCD");
            TapBottomRow(s);
            Assert.That(s.IsLost, Is.True);
            Assert.That(s.Tray.Cars.Count, Is.EqualTo(7));
            Assert.That(s.Tap(0, 0), Is.EqualTo(TapResult.Ignored), "No taps after a loss.");
        }

        // L6
        [Test]
        public void L6_SeventhCarCompletingTriple_IsClearedAndPlayContinues() {
            GameState s = Make("AABBCCA");
            TapBottomRow(s);
            Assert.That(s.IsLost, Is.False);
            Assert.That(TrayColours(s), Is.EqualTo("BBCC"));
        }

        // L11
        [Test]
        public void L11_GridEmptyButTrayHoldsCars_IsNotWon() {
            GameState s = Make("AB");
            TapBottomRow(s);
            Assert.That(s.IsWon, Is.False);
        }

        [Test]
        public void EverythingCleared_IsWon() {
            GameState s = Make("AAA");
            TapBottomRow(s);
            Assert.That(s.IsWon, Is.True);
        }
    }
}
