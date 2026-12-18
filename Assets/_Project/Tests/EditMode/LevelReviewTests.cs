using System;
using System.Linq;
using CarMatch.Core;
using NUnit.Framework;

namespace CarMatch.Tests {
    public class LevelReviewTests {
        [Test]
        public void OneColumnInColourOrder_GetsBothWarnings() {
            var level = new LevelData { rows = new[] { "A", "A", "A", "B", "B", "B", "C", "C", "C" } };
            LevelReview review = LevelReview.Measure(level, 1);
            Assert.That(review.Decisions, Is.Zero);
            Assert.That(review.SamePairs, Is.EqualTo(6));
            Assert.That(review.Warnings().Count, Is.EqualTo(2));
            Assert.That(review.Warnings()[0], Does.StartWith("Only one way"));
            Assert.That(review.Warnings()[1], Does.StartWith("Colours stand together"));
        }

        // Two walled lanes and a 3-slot tray: either colour may go first, then the next two taps must match it,
        // because a second colour fills the tray. After that only one lane is left.
        [Test]
        public void TinyTray_CountsForcedChoicesExactly() {
            var level = new LevelData { traySize = 3, rows = new[] { "A#B", "A#B", "A#B" } };
            LevelReview review = LevelReview.Measure(level, 1, games: 4);
            Assert.That(review.Decisions, Is.EqualTo(4 * 3));
            Assert.That(review.Forced, Is.EqualTo(4 * 2));
            Assert.That(review.Warnings().Single(), Does.StartWith("Too strict"));
        }

        [Test]
        public void FreeMixedBoard_HasNoWarnings() {
            var level = new LevelData { rows = new[] { "ABA", "BAB" } };
            LevelReview review = LevelReview.Measure(level, 1);
            Assert.That(review.Decisions, Is.Positive);
            Assert.That(review.Forced, Is.Zero);
            Assert.That(review.SamePairs, Is.Zero);
            Assert.That(review.Warnings(), Is.Empty);
        }

        [Test]
        public void Cancel_StopsTheReview() {
            var level = new LevelData { rows = new[] { "ABA", "BAB" } };
            Assert.Throws<OperationCanceledException>(() => LevelReview.Measure(level, 1, cancelled: () => true));
        }
    }
}
