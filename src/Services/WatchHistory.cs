using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FullVid.Models;
using Newtonsoft.Json;

namespace FullVid.Services
{
    // One watched video, as the history file stores it. Per game: the same video watched from two
    // games is two entries. Enough of the search hit is kept to show and replay it without a search.
    public class WatchEntry
    {
        public string VideoId;
        public Guid GameId;
        public string Title;
        public string Channel;
        public string ThumbnailUrl;
        public string WebpageUrl;
        public double DurationSeconds;
        public double? ResumeSeconds;
        public bool Finished;
        public DateTime WatchedAt;

        public VideoResult ToResult() => new VideoResult
        {
            Id = VideoId,
            Title = Title,
            Channel = Channel,
            ThumbnailUrl = ThumbnailUrl,
            WebpageUrl = WebpageUrl,
            Duration = TimeSpan.FromSeconds(DurationSeconds),
        };
    }

    // What was watched, newest first, and where each video was left. Feeds the results sidebar,
    // the cards' Resume/Watched tags and the player's start position. UI-thread only.
    public class WatchHistory
    {
        // Keeps the file small; the oldest entry drops first.
        private const int MaxEntries = 200;
        // Closed this early, the user hasn't really started it.
        private const double MinSeconds = 10;
        // Closed this close to the end, it counts as watched.
        private const double EndMarginSeconds = 15;

        private readonly string _path;
        private readonly List<WatchEntry> _entries; // newest first

        public WatchHistory(string path)
        {
            _path = path;
            _entries = Load(path);
        }

        public IList<WatchEntry> ForGame(Guid gameId, int max) =>
            _entries.Where(e => e.GameId == gameId).Take(max).ToList();

        // Where the video was left, from whichever game it was last watched in.
        public double? ResumeAt(string videoId) => Latest(videoId)?.ResumeSeconds;

        // Card tag: "Resume 3:42", "Watched", or null. resumeOn=false hides saved spots.
        public string TagFor(string videoId, bool resumeOn)
        {
            var e = Latest(videoId);
            if (e == null) return null;
            if (resumeOn && e.ResumeSeconds.HasValue)
                return "Resume " + VideoResult.FormatDuration(TimeSpan.FromSeconds(e.ResumeSeconds.Value));
            return e.Finished ? "Watched" : null;
        }

        // Called when the player closes after playback started. keepSpot=false records the watch
        // but no resume position (the setting is off).
        public void Record(Guid gameId, VideoResult video, double seconds, double duration, bool keepSpot)
        {
            if (string.IsNullOrEmpty(video?.Id)) return;

            if (duration <= 0) duration = video.Duration.TotalSeconds;
            _entries.RemoveAll(e => e.VideoId == video.Id && e.GameId == gameId);
            _entries.Insert(0, new WatchEntry
            {
                VideoId = video.Id,
                GameId = gameId,
                Title = video.Title,
                Channel = video.Channel,
                ThumbnailUrl = video.ThumbnailUrl,
                WebpageUrl = video.WebpageUrl,
                DurationSeconds = duration,
                ResumeSeconds = keepSpot && WorthResuming(seconds, duration) ? Math.Floor(seconds) : (double?)null,
                Finished = IsFinished(seconds, duration),
                WatchedAt = DateTime.Now,
            });
            if (_entries.Count > MaxEntries) _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            Save();
        }

        internal static bool WorthResuming(double seconds, double duration) =>
            seconds >= MinSeconds && !IsFinished(seconds, duration);

        internal static bool IsFinished(double seconds, double duration) =>
            duration > 0 && seconds >= duration - EndMarginSeconds;

        private WatchEntry Latest(string videoId) => _entries.FirstOrDefault(e => e.VideoId == videoId);

        private static List<WatchEntry> Load(string path)
        {
            try
            {
                if (File.Exists(path))
                    return JsonConvert.DeserializeObject<List<WatchEntry>>(File.ReadAllText(path))?
                        .Where(e => !string.IsNullOrEmpty(e?.VideoId)).ToList() ?? new List<WatchEntry>();
            }
            catch (Exception) { } // unreadable file: start fresh, never block FullReel
            return new List<WatchEntry>();
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllText(_path, JsonConvert.SerializeObject(_entries, Formatting.Indented));
            }
            catch (Exception) { } // losing history beats breaking the player's close
        }
    }
}
