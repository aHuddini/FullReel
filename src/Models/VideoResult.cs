using System;

namespace FullVid.Models
{
    // One structured YouTube search hit parsed from a yt-dlp --dump-json line.
    public class VideoResult
    {
        public string Id;
        public string Title;
        public TimeSpan Duration;
        public string ThumbnailUrl;
        public string Channel;
        public long ViewCount;
        public string WebpageUrl;

        // "3:42", or "1:02:05" past an hour; empty for unknown.
        public static string FormatDuration(TimeSpan d)
        {
            if (d <= TimeSpan.Zero) return "";
            return d.TotalHours >= 1
                ? string.Format("{0}:{1:D2}:{2:D2}", (int)d.TotalHours, d.Minutes, d.Seconds)
                : string.Format("{0}:{1:D2}", (int)d.TotalMinutes, d.Seconds);
        }
    }
}
