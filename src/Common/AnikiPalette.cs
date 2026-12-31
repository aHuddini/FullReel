using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Playnite.SDK;

namespace FullVid.Common
{
    // FullReel's colours taken from the Aniki ReMake theme, which follow the user's colour pack.
    // Aniki's brushes can't be used as they are: most packs pair a near-white accent with near-white
    // text, and the light packs have an accent (one even the text) that vanishes on the background.
    // So the accent only outlines and tints, and anything unreadable falls back to a colour that isn't.
    public sealed class AnikiPalette
    {
        private const string ThemeGuid = "bb8728bd-ac83-4324-88b1-ee5c586527d1"; // from Aniki's theme.yaml
        private const double MinTextContrast = 4.5;   // WCAG AA, body text
        private const double MinOutlineContrast = 3;  // WCAG AA, interface parts
        private const double SelectedTint = 0.16;
        private const double InactiveTint = 0.07;
        private static readonly Color PlayerBar = Color.FromRgb(0x14, 0x14, 0x14); // the bars stay dark glass

        public Color Background { get; private set; }
        public Color Text { get; private set; }
        public Color SubText { get; private set; }
        public Color Accent { get; private set; }
        public Color SelectedFill { get; private set; }
        public Color InactiveFill { get; private set; }
        // Accent for the player's bars, which are dark whatever the pack. Null = keep FullReel's own.
        public Color? PlayerAccent { get; private set; }

        // Null unless Fullscreen is running Aniki and it provides all four brushes.
        public static AnikiPalette Current(IPlayniteAPI api)
        {
            if (api?.ApplicationInfo?.Mode != ApplicationMode.Fullscreen) return null;
            var theme = api.ApplicationSettings?.FullscreenTheme ?? string.Empty;
            if (theme.IndexOf(ThemeGuid, StringComparison.OrdinalIgnoreCase) < 0) return null;

            var colors = new[] { "ControlBackgroundBrush", "TextBrush", "TextAltBrush", "SelectionLightBrush" }
                .Select(key => (Application.Current?.TryFindResource(key) as SolidColorBrush)?.Color).ToList();
            return colors.All(c => c.HasValue)
                ? From(colors[0].Value, colors[1].Value, colors[2].Value, colors[3].Value)
                : null;
        }

        public static AnikiPalette From(Color background, Color text, Color altText, Color accent)
        {
            var bg = Over(background, Colors.Black);
            var outline = Over(accent, bg);
            var main = Readable(MinTextContrast, bg, Over(text, bg), Over(altText, bg));
            if (Contrast(outline, bg) < MinOutlineContrast) outline = main;

            var fill = Mix(outline, bg, SelectedTint);
            main = Readable(MinTextContrast, fill, main);
            return new AnikiPalette
            {
                Background = bg,
                Text = main,
                SubText = Readable(MinTextContrast, fill, Over(altText, bg), main),
                Accent = outline,
                SelectedFill = fill,
                InactiveFill = Mix(outline, bg, InactiveTint),
                PlayerAccent = Contrast(Over(accent, PlayerBar), PlayerBar) >= MinTextContrast
                    ? Over(accent, PlayerBar) : (Color?)null
            };
        }

        // Replaces the results window's brushes (declared with FullReel's colours in its XAML).
        public void ApplyTo(ResourceDictionary resources)
        {
            var brushes = new Dictionary<string, Color>
            {
                ["CardText"] = Text, ["CardSubText"] = SubText,
                ["CardSelected"] = SelectedFill, ["CardSelectedBorder"] = Accent,
                ["CardInactive"] = InactiveFill, ["CardInactiveBorder"] = Mix(Accent, Background, 0.4),
                ["HintKey"] = Accent, ["HintLeave"] = Accent, ["HintText"] = Text, ["HintSeparator"] = SubText,
                ["TabActive"] = Accent, ["TabIdle"] = SubText, ["TagText"] = Accent,
                ["PanelBackground"] = Background, ["StripBackground"] = InactiveFill, ["StatusBackground"] = InactiveFill,
                ["PanelBorder"] = Mix(Accent, Background, 0.3)
            };
            foreach (var b in brushes) resources[b.Key] = Brush(b.Value);
            resources["CardWash"] = false; // it would lighten the row past the contrast worked out here
        }

        public static SolidColorBrush Brush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // First candidate readable on the background, else black or white, whichever reads better.
        private static Color Readable(double minimum, Color background, params Color[] candidates)
        {
            foreach (var c in candidates)
                if (Contrast(c, background) >= minimum) return c;
            return Contrast(Colors.White, background) >= Contrast(Colors.Black, background) ? Colors.White : Colors.Black;
        }

        private static Color Over(Color top, Color bottom) => Mix(top, bottom, top.A / 255.0);

        private static Color Mix(Color top, Color bottom, double amount)
        {
            byte Channel(byte t, byte b) => (byte)Math.Round(t * amount + b * (1 - amount));
            return Color.FromRgb(Channel(top.R, bottom.R), Channel(top.G, bottom.G), Channel(top.B, bottom.B));
        }

        // WCAG contrast ratio, 1 (identical) to 21 (black on white).
        internal static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c)
        {
            double Linear(byte v)
            {
                var s = v / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        }
    }
}
