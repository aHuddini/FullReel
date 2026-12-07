using System.Windows;
using FullVid.Common;
using NUnit.Framework;

namespace FullVid.Tests
{
    [TestFixture]
    public class DockedSidePanelTests
    {
        [Test]
        public void Docks_OutsideTheRightEdge_SameTopAndHeight()
        {
            var r = DockedSidePanel.Dock(new Rect(100, 50, 900, 640), 282, 1920);
            Assert.That(r, Is.EqualTo(new Rect(1000, 50, 282, 640)));
        }

        [Test]
        public void NoRoomOnTheRight_PullsBackOnScreen()
        {
            var r = DockedSidePanel.Dock(new Rect(1000, 0, 900, 640), 282, 1920);
            Assert.That(r.Left, Is.EqualTo(1920 - 282));
        }
    }
}
