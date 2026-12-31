using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace FullVid.Dialogs
{
    public class ControlHint
    {
        public string Key { get; }
        public string Label { get; }
        public bool Leaves { get; } // closes or goes back; drawn in its own colour

        // What clicking or tapping the hint does: a name from the dialog's action enum. Two for a key
        // pair such as "LT RT", one per key.
        public IReadOnlyList<string> Taps { get; }

        public ControlHint(string key, string label, bool leaves, params object[] taps)
        {
            Key = key;
            Label = label;
            Leaves = leaves;
            Taps = taps.Select(t => t.ToString()).ToList();
        }

        // The hint cut into its tappable parts. The label belongs to the last one.
        public IEnumerable<HintPart> Parts()
        {
            var keys = Taps.Count == 2 ? Key.Split(' ') : new[] { Key };
            for (int i = 0; i < keys.Length; i++)
                yield return new HintPart { Key = keys[i], Label = i == keys.Length - 1 ? Label : "", Tap = Taps[i] };
        }
    }

    public class HintPart
    {
        public string Key;
        public string Label;
        public string Tap;
    }

    // The button hints for one device at a time. swapAB is Playnite's SwapConfirmCancelButtons,
    // as in the dialogs' Decide methods; it never affects the keyboard.
    public static class ControlHints
    {
        public static IReadOnlyList<ControlHint> Results(bool controller, bool swapAB, bool hasRecent)
        {
            var hints = new List<ControlHint>
            {
                new ControlHint(controller ? Confirm(swapAB) : "Enter", "Watch", false, DialogAction.Watch),
                new ControlHint(controller ? "Y" : "D", "Download", false, DialogAction.Download),
                new ControlHint(controller ? "LB RB" : "Q E", "Category", false, DialogAction.PrevCategory, DialogAction.NextCategory)
            };
            if (hasRecent) hints.Add(new ControlHint("◄ ►", "Recent", false, DialogAction.FocusResults, DialogAction.FocusRecent));
            hints.Add(new ControlHint(controller ? Cancel(swapAB) : "Esc", "Close", true, DialogAction.Close));
            return hints;
        }

        public static IReadOnlyList<ControlHint> Player(bool controller, bool swapAB) => new[]
        {
            new ControlHint(controller ? Confirm(swapAB) : "Space", "Play", false, PlayerAction.PlayPause),
            new ControlHint("◄ ►", "Seek", false, PlayerAction.SeekBackward, PlayerAction.SeekForward),
            new ControlHint(controller ? "LT RT" : "PgUp PgDn", "Skip 1 min", false, PlayerAction.SkipBackward, PlayerAction.SkipForward),
            new ControlHint("▲ ▼", "Volume", false, PlayerAction.VolumeUp, PlayerAction.VolumeDown),
            new ControlHint(controller ? "LB" : "Q", "Quality", false, PlayerAction.CycleQuality),
            new ControlHint(controller ? "Y" : "D", "Save", false, PlayerAction.Download),
            new ControlHint(controller ? "Select" : "F", "Fullscreen", false, PlayerAction.ToggleFullscreen),
            new ControlHint(controller ? "RB" : "P", "Hide UI", false, PlayerAction.ToggleBottomBar),
            new ControlHint(controller ? Cancel(swapAB) : "Esc", "Back", true, PlayerAction.Close)
        };

        private static string Confirm(bool swapAB) => swapAB ? "B" : "A";
        private static string Cancel(bool swapAB) => swapAB ? "A" : "B";

        // Colours come from the dialog's HintKey / HintLeave / HintText / HintSeparator brushes.
        public static void Show(TextBlock target, IReadOnlyList<ControlHint> hints)
        {
            target.Inlines.Clear();
            foreach (var hint in hints)
            {
                if (target.Inlines.Count > 0) target.Inlines.Add(Run("   •   ", "HintSeparator"));
                foreach (var part in hint.Parts())
                {
                    var key = Run(part.Key, hint.Leaves ? "HintLeave" : "HintKey");
                    key.FontWeight = FontWeights.Bold;
                    var label = Run(" " + part.Label, "HintText");
                    key.Tag = label.Tag = part.Tap;
                    target.Inlines.Add(key);
                    target.Inlines.Add(label);
                }
            }
        }

        // Makes a line filled by Show clickable. onTap gets the action's name. The line's own height
        // counts, not just the letters: they are too thin for a finger.
        public static void OnTap(TextBlock target, Action<string> onTap)
        {
            target.Background = System.Windows.Media.Brushes.Transparent; // or the gaps wouldn't be clickable
            target.MouseLeftButtonUp += (s, e) =>
            {
                var hit = TapAt(target, e.GetPosition(target));
                if (hit != null) onTap(hit);
            };
        }

        private const double TapMargin = 10;

        // Goes by the nearest letter, so hints that wrap onto a second line work too.
        internal static string TapAt(TextBlock target, Point at)
        {
            var nearest = target.GetPositionFromPoint(at, snapToText: true);
            var letter = nearest?.GetCharacterRect(LogicalDirection.Forward) ?? Rect.Empty;
            if (letter.IsEmpty) return null;
            letter.Inflate(TapMargin, TapMargin);
            return letter.Contains(at) ? (nearest.Parent as Run)?.Tag as string : null;
        }

        private static Run Run(string text, string brushKey)
        {
            var run = new Run(text);
            run.SetResourceReference(TextElement.ForegroundProperty, brushKey);
            return run;
        }
    }
}
