using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FullVid.Services
{
    // Where each YouTube video was closed, so it reopens there. One "id<TAB>seconds" line per
    // video, oldest first. UI-thread only: the player records on close, the results list reads.
    public class ResumeStore
    {
        // Keeps the file small; the oldest entry drops first.
        private const int MaxEntries = 200;
        // Closed this early, the user hasn't really started it.
        private const double MinSeconds = 10;
        // Closed this close to the end, it counts as watched.
        private const double EndMarginSeconds = 15;

        private readonly string _path;
        private readonly List<KeyValuePair<string, double>> _entries;

        public ResumeStore(string path)
        {
            _path = path;
            _entries = Load(path);
        }

        public double? Get(string videoId)
        {
            var i = IndexOf(videoId);
            return i < 0 ? (double?)null : _entries[i].Value;
        }

        // Saves the spot, or forgets the video when the spot isn't worth resuming.
        public void Record(string videoId, double seconds, double duration)
        {
            if (string.IsNullOrEmpty(videoId)) return;

            var i = IndexOf(videoId);
            if (i >= 0) _entries.RemoveAt(i);
            if (WorthResuming(seconds, duration))
            {
                _entries.Add(new KeyValuePair<string, double>(videoId, Math.Floor(seconds)));
                if (_entries.Count > MaxEntries) _entries.RemoveRange(0, _entries.Count - MaxEntries);
            }
            else if (i < 0) return; // nothing stored, nothing changed

            Save();
        }

        internal static bool WorthResuming(double seconds, double duration) =>
            seconds >= MinSeconds && (duration <= 0 || seconds < duration - EndMarginSeconds);

        private int IndexOf(string videoId) => _entries.FindIndex(e => e.Key == videoId);

        private static List<KeyValuePair<string, double>> Load(string path)
        {
            var list = new List<KeyValuePair<string, double>>();
            try
            {
                if (!File.Exists(path)) return list;
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Split('\t');
                    if (parts.Length == 2 && parts[0].Length > 0 &&
                        double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
                        list.Add(new KeyValuePair<string, double>(parts[0], s));
                }
            }
            catch (Exception) { } // unreadable file: start fresh, never block playback
            return list;
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                File.WriteAllLines(_path, _entries.Select(e => e.Key + "\t" + e.Value.ToString(CultureInfo.InvariantCulture)));
            }
            catch (Exception) { } // losing a resume spot beats breaking the player's close
        }
    }
}
