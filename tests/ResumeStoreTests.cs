using System.IO;
using FullVid.Services;
using NUnit.Framework;

namespace FullVid.Tests
{
    [TestFixture]
    public class ResumeStoreTests
    {
        private string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "resume.txt");

        [TearDown]
        public void TearDown()
        {
            var dir = Path.GetDirectoryName(_path);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Test]
        public void Record_SurvivesReload()
        {
            new ResumeStore(_path).Record("abc", 222.7, 600);
            Assert.That(new ResumeStore(_path).Get("abc"), Is.EqualTo(222));
        }

        [TestCase(5, 600)]   // barely started
        [TestCase(590, 600)] // watched to the end
        public void Record_ForgetsSpotsNotWorthResuming(double seconds, double duration)
        {
            var store = new ResumeStore(_path);
            store.Record("abc", 120, 600);
            store.Record("abc", seconds, duration);
            Assert.That(new ResumeStore(_path).Get("abc"), Is.Null);
        }

        [Test]
        public void Record_DropsOldestPastTheCap()
        {
            var store = new ResumeStore(_path);
            for (var i = 0; i <= 200; i++) store.Record("v" + i, 60, 600);
            store.Record("v1", 90, 600); // rewatching moves it to newest

            var reloaded = new ResumeStore(_path);
            Assert.That(reloaded.Get("v0"), Is.Null);
            Assert.That(reloaded.Get("v1"), Is.EqualTo(90));
            Assert.That(reloaded.Get("v200"), Is.EqualTo(60));
        }
    }
}
