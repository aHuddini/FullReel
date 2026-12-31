using System.Windows.Media;
using FullVid.Common;
using NUnit.Framework;

namespace FullVid.Tests
{
    // Background, text, secondary text and accent as shipped in Aniki ReMake 4.1.2's colour packs:
    // the default, a near-white accent, and the packs that break in their own way.
    [TestFixture]
    public class AnikiPaletteTests
    {
        [TestCase("#FF232221", "#FFF3F0EA", "#FFC8C6C1", "#FFC9A96A", TestName = "Default")]
        [TestCase("#FF09142E", "#FFF8FBFF", "#E6D9E7F8", "#FFFFF7E6", TestName = "RoyalBlue, white on white")]
        [TestCase("#FF18140C", "#FF1C1800", "#E6E7DDB4", "#FFFFF7C8", TestName = "PopYellow, dark text on dark")]
        [TestCase("#FFE9EEF3", "#FFE9EEF3", "#FF3A4A5A", "#FFF8FAFB", TestName = "Iris, text same as background")]
        [TestCase("#FFC8CED5", "#FF141B23", "#FF2E3844", "#FFD8DDE3", TestName = "SteelGray, accent near background")]
        [TestCase("#CC1B5D90", "#FFF8FDFF", "#E6EEF8FF", "#26FFFFFF", TestName = "MistBlue, see-through accent")]
        public void EveryPack_IsReadable(string background, string text, string altText, string accent)
        {
            var p = AnikiPalette.From(Parse(background), Parse(text), Parse(altText), Parse(accent));

            foreach (var row in new[] { p.Background, p.SelectedFill, p.InactiveFill })
            {
                Assert.That(AnikiPalette.Contrast(p.Text, row), Is.GreaterThanOrEqualTo(4.5), "text");
                Assert.That(AnikiPalette.Contrast(p.SubText, row), Is.GreaterThanOrEqualTo(4.5), "secondary text");
            }
            Assert.That(AnikiPalette.Contrast(p.Accent, p.Background), Is.GreaterThanOrEqualTo(3), "selection outline");
        }

        [Test]
        public void ReadableColours_AreKeptAsTheThemeHasThem()
        {
            var p = AnikiPalette.From(Parse("#FF232221"), Parse("#FFF3F0EA"), Parse("#FFC8C6C1"), Parse("#FFC9A96A"));
            Assert.That(new[] { p.Background, p.Text, p.SubText, p.Accent },
                Is.EqualTo(new[] { Parse("#FF232221"), Parse("#FFF3F0EA"), Parse("#FFC8C6C1"), Parse("#FFC9A96A") }));
        }

        private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    }
}
