using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using Playnite.SDK;
using Playnite.SDK.Events;

[assembly: InternalsVisibleTo("FullVid.Tests")]

namespace FullVid.Services.Controller
{
    // Routes Playnite SDK controller events to the currently active dialog.
    // Uses a stack so nested modals (e.g., confirmation dialogs) can temporarily
    // take over input and restore the parent dialog when they close.
    public class ControllerEventRouter
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private readonly Stack<IControllerInputReceiver> _receiverStack = new Stack<IControllerInputReceiver>();
        private readonly object _lock = new object();
        private readonly Common.FileLogger _fileLogger;

        // Brief cooldown after registration to ignore stale button presses
        // from the Playnite UI action that triggered the dialog (e.g., A to open menu item)
        private DateTime _registrationCooldownUntil = DateTime.MinValue;
        private const int RegistrationCooldownMs = 200;

        // How long a closing modal holds its keyboard focus past the closing press. A controller
        // B is notify-only — Playnite ALSO sees it, and the instant the modal closes its
        // Fullscreen grid reclaims focus so the trailing controller events (repeat / release
        // bounce Playnite delivers ms later) activate the focused game tile → the game launches
        // or the theme view animates. Dialogs defer their window.Close() by this long, keeping
        // focus, so those trailing events land on the closing modal, not Playnite's grid. Sized
        // off the observed twin arrivals (+4ms / +34ms after close in FullReel.log).
        public const int PostCloseSuppressMs = 100;

        // Shared by all dialogs, so one opened with the controller starts on controller hints.
        public InputDeviceTracker InputDevice { get; }

        public ControllerEventRouter(Common.FileLogger fileLogger = null, bool startOnController = false)
        {
            _fileLogger = fileLogger;
            InputDevice = new InputDeviceTracker(startOnController);
        }

        // True when a dialog is actively receiving controller input (don't intercept A/B for play-on-select)
        public bool HasActiveReceiver
        {
            get { lock (_lock) { return _receiverStack.Count > 0; } }
        }

        public void Register(IControllerInputReceiver receiver)
        {
            lock (_lock)
            {
                _receiverStack.Push(receiver);
                _registrationCooldownUntil = DateTime.Now.AddMilliseconds(RegistrationCooldownMs);
                _fileLogger?.Debug($"[ControllerRouter] Registered: {receiver.GetType().Name} (stack depth: {_receiverStack.Count})");
            }
        }

        public void Unregister(IControllerInputReceiver receiver)
        {
            lock (_lock)
            {
                if (_receiverStack.Count > 0 && _receiverStack.Peek() == receiver)
                {
                    _receiverStack.Pop();
                    _fileLogger?.Debug($"[ControllerRouter] Unregistered: {receiver.GetType().Name} (stack depth: {_receiverStack.Count})");
                }
                else
                {
                    // Receiver isn't on top — remove it from wherever it is in the stack
                    var temp = new Stack<IControllerInputReceiver>();
                    while (_receiverStack.Count > 0)
                    {
                        var item = _receiverStack.Pop();
                        if (item != receiver)
                            temp.Push(item);
                    }
                    while (temp.Count > 0)
                        _receiverStack.Push(temp.Pop());
                    _fileLogger?.Debug($"[ControllerRouter] Unregistered (non-top): {receiver.GetType().Name} (stack depth: {_receiverStack.Count})");
                }
            }
        }

        // Which receiver a press at `now` routes to: top of stack, or null during the
        // post-registration cooldown / when empty. Pure decision, no dispatch — the seam
        // the router tests exercise directly (dispatch below needs a live UI Dispatcher).
        internal IControllerInputReceiver ResolvePressReceiver(DateTime now)
        {
            lock (_lock)
            {
                if (now < _registrationCooldownUntil) return null;
                return _receiverStack.Count > 0 ? _receiverStack.Peek() : null;
            }
        }

        public void HandleButtonPressed(ControllerInput button)
        {
            InputDevice.ControllerPressed(DateTime.Now);
            var receiver = ResolvePressReceiver(DateTime.Now);
            // Per-press trace: proves whether SDK controller events arrive while a dialog is up
            // (dead-input triage — distinguishes "Playnite never delivered" from "we dropped it").
            _fileLogger?.Debug($"[ControllerRouter] Press {button} -> {(receiver?.GetType().Name ?? "DROPPED(cooldown/no-receiver)")}");
            if (receiver == null) return;

            // Use Input priority so the nested ShowDialog() message pump processes our events.
            // Default BeginInvoke priority (Normal) may be starved by the modal's Send-priority pump.
            Application.Current?.Dispatcher?.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Input,
                new Action(() =>
                {
                    receiver.OnControllerButtonPressed(button);
                }));
        }

        public void HandleButtonReleased(ControllerInput button)
        {
            IControllerInputReceiver receiver;
            lock (_lock)
            {
                receiver = _receiverStack.Count > 0 ? _receiverStack.Peek() : null;
            }

            if (receiver == null) return;

            Application.Current?.Dispatcher?.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Input,
                new Action(() =>
                {
                    receiver.OnControllerButtonReleased(button);
                }));
        }
    }
}
