using System;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    // Rule 7 in 01_GAME_RULES.md; case ids from 05_TEST_PLAN.md. T2 and T7 (saving) are checked by hand.
    public class ProgressTests {
        static void SpendAll(Progress p) {
            foreach (Booster b in Enum.GetValues(typeof(Booster))) {
                while (p.Spend(b)) {
                }
            }
        }

        [Test]
        public void T1_FirstLaunch_ThreeUsesOfEachButton() {
            var p = new Progress();
            foreach (Booster b in Enum.GetValues(typeof(Booster))) {
                Assert.That(p.UsesLeft(b), Is.EqualTo(3));
            }
        }

        [Test]
        public void SpendingAtZero_IsRefused() {
            var p = new Progress();
            SpendAll(p);
            Assert.That(p.Spend(Booster.Magnet), Is.False);
            Assert.That(p.UsesLeft(Booster.Magnet), Is.EqualTo(0));
        }

        [Test]
        public void FirstWin_GivesOneToTheButtonWithFewest() {
            var p = new Progress();
            p.Spend(Booster.Magnet);
            Assert.That(p.RecordWin(1), Is.EqualTo(Booster.Magnet));
            Assert.That(p.UsesLeft(Booster.Magnet), Is.EqualTo(3));
        }

        [Test]
        public void FirstWin_TiesGoInOrderUndoShuffleSlotMagnet() {
            var p = new Progress();
            p.Spend(Booster.Magnet);
            p.Spend(Booster.Shuffle);
            Assert.That(p.RecordWin(1), Is.EqualTo(Booster.Shuffle));
            Assert.That(new Progress().RecordWin(1), Is.EqualTo(Booster.Undo));
        }

        [Test]
        public void T3_WinningALevelAlreadyWon_GivesNothing() {
            var p = new Progress();
            p.RecordWin(1);
            Assert.That(p.RecordWin(1), Is.Null);
        }

        [Test]
        public void T4_ThreeLossesWithUsesLeft_GiveNothing() {
            var p = new Progress();
            Assert.That(p.RecordLoss(), Is.Null);
            Assert.That(p.RecordLoss(), Is.Null);
            Assert.That(p.RecordLoss(), Is.Null);
        }

        [Test]
        public void T5_ThreeLossesWithNoneLeft_GiveOneSlot_AndResetTheRow() {
            var p = new Progress();
            SpendAll(p);
            Assert.That(p.RecordLoss(), Is.Null);
            Assert.That(p.RecordLoss(), Is.Null);
            Assert.That(p.RecordLoss(), Is.EqualTo(Booster.AddSlot));
            Assert.That(p.UsesLeft(Booster.AddSlot), Is.EqualTo(1));
            Assert.That(p.Data.lossStreak, Is.EqualTo(0));
        }

        [Test]
        public void T6_LoseTwiceWinLoseOnce_GivesNoGift() {
            var p = new Progress();
            SpendAll(p);
            p.RecordLoss();
            p.RecordLoss();
            p.RecordWin(1); // first win: +1 to Undo, so not every button is at 0 any more
            p.Spend(Booster.Undo);
            Assert.That(p.RecordLoss(), Is.Null);
            Assert.That(p.Data.lossStreak, Is.EqualTo(1));
        }

        [Test]
        public void ChangingLevel_StartsANewLossRow() {
            var p = new Progress();
            SpendAll(p);
            p.RecordLoss();
            p.RecordLoss();
            p.GoToLevel(2);
            Assert.That(p.RecordLoss(), Is.Null);
        }

        [Test]
        public void T8_StartOver_LevelOneAndThreeOfEach() {
            var p = new Progress();
            SpendAll(p);
            p.RecordWin(1);
            p.GoToLevel(2);
            p.StartOver();
            Assert.That(p.Data.currentLevel, Is.EqualTo(1));
            Assert.That(p.HasWon(1), Is.False);
            Assert.That(p.UsesLeft(Booster.Magnet), Is.EqualTo(3));
        }

        [Test]
        public void BrokenSaveData_IsTreatedAsNewPlayer() {
            var broken = new ProgressData { uses = new[] { 1, 2 } };
            Assert.That(new Progress(broken).UsesLeft(Booster.Magnet), Is.EqualTo(3));
            Assert.That(new Progress(new ProgressData { uses = new[] { -1, 3, 3, 3 } }).UsesLeft(Booster.Undo), Is.EqualTo(3));
        }
    }
}
