using System;

namespace FullVid.Services.Controller
{
    // Which device the user is on, so dialogs show only that device's button hints.
    // Playnite follows every controller press with a simulated key press (D-pad as arrows, A as
    // Enter), so a key only counts as the keyboard when no controller press came just before it.
    public class InputDeviceTracker
    {
        // Simulated keys land within milliseconds; the margin covers a busy UI thread.
        private const int SimulatedKeyMs = 500;

        private DateTime _lastPad = DateTime.MinValue;

        public InputDeviceTracker(bool startOnController = false)
        {
            OnController = startOnController;
        }

        public bool OnController { get; private set; }

        public void ControllerPressed(DateTime now)
        {
            _lastPad = now;
            OnController = true;
        }

        public void KeyPressed(DateTime now)
        {
            if ((now - _lastPad).TotalMilliseconds >= SimulatedKeyMs) OnController = false;
        }
    }
}
