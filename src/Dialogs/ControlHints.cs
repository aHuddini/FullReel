using System.Collections.Generic;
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

        public ControlHint(string key, string label, bool leaves = false)
        {
            Key = key;
            Label = label;
            Leaves = leaves;
        }
    }

    // The button hints for one device at a time. swapAB is Playnite's SwapConfirmCancelButtons,
    // as in the dialogs' Decide methods; it never affects the keyboard.
    public static class ControlHints
    {
        public static IReadOnlyList<ControlHint> Results(bool controller, bool swapAB, bool hasRecent)
        {
            var hints = new List<ControlHint>
            {
                new ControlHint(controller ? Confirm(swapAB) : "Enter", "Watch"),
                new ControlHint(controller ? "Y" : "D", "Download"),
                new ControlHint(controller ? "LB RB" : "Q E", "Category")
            };
            if (hasRecent) hints.Add(new ControlHint("◄ ►", "Recent"));
            hints.Add(new ControlHint(controller ? Cancel(swapAB) : "Esc", "Close", leaves: true));
            return hints;
        }

        public static IReadOnlyList<ControlHint> Player(bool controller, bool swapAB) => new[]
        {
            new ControlHint(controller ? Confirm(swapAB) : "Space", "Play"),
            new ControlHint("◄ ►", "Seek"),
            new ControlHint(controller ? "LT RT" : "PgUp PgDn", "Skip 1 min"),
            new ControlHint("▲ ▼", "Volume"),
            new ControlHint(controller ? "LB" : "Q", "Quality"),
            new ControlHint(controller ? "Y" : "D", "Save"),
            new ControlHint(controller ? "Select" : "F", "Fullscreen"),
            new ControlHint(controller ? "RB" : "P", "Hide UI"),
            new ControlHint(controller ? Cancel(swapAB) : "Esc", "Back", leaves: true)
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
                var key = Run(hint.Key, hint.Leaves ? "HintLeave" : "HintKey");
                key.FontWeight = FontWeights.Bold;
                target.Inlines.Add(key);
                target.Inlines.Add(Run(" " + hint.Label, "HintText"));
            }
        }

        private static Run Run(string text, string brushKey)
        {
            var run = new Run(text);
            run.SetResourceReference(TextElement.ForegroundProperty, brushKey);
            return run;
        }
    }
}
