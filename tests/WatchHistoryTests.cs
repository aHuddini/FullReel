using System;
using System.IO;
using FullVid.Models;
using FullVid.Services;
using NUnit.Framework;

namespace FullVid.Tests
{
    [TestFixture]
    public class WatchHistoryTests
    {
        private static readonly Guid GameA = Guid.NewGuid();
        private static readonly Guid GameB = Guid.NewGuid();
        private string _path;

        [SetUp]
        public void SetUp() => _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "history.json");

        [TearDown]
        public void TearDown()
        {
            var dir = Path.GetDirectoryName(_path);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private static VideoResult Video(string id) => new VideoResult { Id = id, Title = "T " + id, WebpageUrl = "u" + id };

        [Test]
        public void Record_SurvivesReload_WithResumeTag()
        {
            new WatchHistory(_path).Record(GameA, Video("abc"), 222.7, 600, keepSpot: true);
            var h = new WatchHistory(_path);
            Assert.That(h.ResumeAt("abc"), Is.EqualTo(222));
            Assert.That(h.TagFor("abc", resumeOn: true), Is.EqualTo("Resume 3:42"));
            Assert.That(h.ForGame(GameA, 20)[0].ToResult().WebpageUrl, Is.EqualTo("uabc"));
        }

        [Test]
        public void WatchedToTheEnd_IsTaggedWatched_AndHasNoSpot()
        {
            var h = new WatchHistory(_path);
            h.Record(GameA, Video("abc"), 590, 600, keepSpot: true);
            Assert.That(h.ResumeAt("abc"), Is.Null);
            Assert.That(h.TagFor("abc", resumeOn: true), Is.EqualTo("Watched"));
        }

        [Test]
        public void BarelyStarted_IsListedButUntagged()
        {
            var h = new WatchHistory(_path);
            h.Record(GameA, Video("abc"), 5, 600, keepSpot: true);
            Assert.That(h.ForGame(GameA, 20), Has.Count.EqualTo(1));
            Assert.That(h.TagFor("abc", resumeOn: true), Is.Null);
        }

        [Test]
        public void ResumeOff_KeepsNoSpot_AndHidesOldOnes()
        {
            var h = new WatchHistory(_path);
            h.Record(GameA, Video("old"), 120, 600, keepSpot: true);
            h.Record(GameA, Video("new"), 120, 600, keepSpot: false);
            Assert.That(h.ResumeAt("new"), Is.Null);
            Assert.That(h.TagFor("old", resumeOn: false), Is.Null);
        }

        [Test]
        public void ForGame_IsPerGame_NewestFirst_AndRewatchMovesToTop()
        {
            var h = new WatchHistory(_path);
            h.Record(GameA, Video("1"), 60, 600, true);
            h.Record(GameB, Video("2"), 60, 600, true);
            h.Record(GameA, Video("3"), 60, 600, true);
            h.Record(GameA, Video("1"), 90, 600, true);

            var a = h.ForGame(GameA, 20);
            Assert.That(a, Has.Count.EqualTo(2));
            Assert.That(a[0].VideoId, Is.EqualTo("1"));
            Assert.That(a[1].VideoId, Is.EqualTo("3"));
            Assert.That(h.ResumeAt("1"), Is.EqualTo(90));
        }

        [Test]
        public void KeepsOnlyTheNewest200()
        {
            var h = new WatchHistory(_path);
            for (var i = 0; i <= 200; i++) h.Record(GameA, Video("v" + i), 60, 600, true);
            var reloaded = new WatchHistory(_path);
            Assert.That(reloaded.ResumeAt("v0"), Is.Null);
            Assert.That(reloaded.ResumeAt("v200"), Is.EqualTo(60));
            Assert.That(reloaded.ForGame(GameA, 500), Has.Count.EqualTo(200));
        }

        [Test]
        public void CorruptFile_StartsEmpty()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(_path, "{ not json");
            Assert.That(new WatchHistory(_path).ForGame(GameA, 20), Is.Empty);
        }
    }
}
