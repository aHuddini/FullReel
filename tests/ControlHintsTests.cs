using System;
using System.Linq;
using FullVid.Dialogs;
using FullVid.Services.Controller;
using NUnit.Framework;

namespace FullVid.Tests
{
    [TestFixture]
    public class ControlHintsTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1);

        // The hints must name the button that Decide actually maps, swap on or off.
        [TestCase(false, "A", "B")]
        [TestCase(true, "B", "A")]
        public void Controller_FollowsPlaynitesConfirmCancelSwap(bool swapAB, string confirm, string cancel)
        {
            foreach (var hints in new[] { ControlHints.Results(true, swapAB, false), ControlHints.Player(true, swapAB) })
            {
                Assert.That(hints.First().Key, Is.EqualTo(confirm));
                Assert.That(hints.Single(h => h.Leaves).Key, Is.EqualTo(cancel));
            }
        }

        [Test]
        public void Keyboard_IgnoresTheSwap() =>
            Assert.That(ControlHints.Results(false, true, false).Select(h => h.Key),
                Is.EqualTo(ControlHints.Results(false, false, false).Select(h => h.Key)));

        // Playnite simulates a key press right after every controller press.
        [TestCase(5, true)]
        [TestCase(2000, false)]
        public void KeyAfterControllerPress_CountsAsKeyboardOnlyLater(int msLater, bool onController)
        {
            var tracker = new InputDeviceTracker();
            tracker.ControllerPressed(T0);
            tracker.KeyPressed(T0.AddMilliseconds(msLater));
            Assert.That(tracker.OnController, Is.EqualTo(onController));
        }
    }
}
