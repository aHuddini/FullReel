using System.Collections.Generic;

namespace FullVid
{
    // How yt-dlp should source YouTube cookies (speeds previews/downloads via login).
    public enum CookieMode
    {
        None,       // No cookies
        Firefox,    // --cookies-from-browser firefox
        Chrome,     // --cookies-from-browser chrome
        Edge,       // --cookies-from-browser edge
        Brave,      // --cookies-from-browser brave
        Opera,      // --cookies-from-browser opera
        CustomFile  // --cookies <netscape-file>
    }

    // Target video quality for trailer downloads.
    //
    // Playnite persists enums as INTEGERS, so the original members must keep their ordinals —
    // inserting 2160/1440 in visual order would silently reinterpret every saved setting (a
    // stored 1, meaning 1080p, would come back as 2160p). New members are appended instead, and
    // FullVidSettingsViewModel.DownloadQualityOptions supplies the display order for the dropdown.
    public enum VideoQuality
    {
        Best = 0,
        P1080 = 1,
        P720 = 2,
        P480 = 3,
        P2160 = 4,
        P1440 = 5
    }

    // How the player's controls hint bar is rendered. All except Performance are in-page CSS
    // glass variants (backdrop-filter over the live video — GPU-native, near-zero cost).
    public enum PlayerBarStyle
    {
        FrostedBlur,   // official look: neutral frosted glass, moderate blur
        HeavyFrost,    // thicker iOS-style glass: strong blur, opaque white-ish frost
        TintedPurple,  // accent-tinted glass matching the DeepPurple theme
        MinimalGlass,  // barely-there: light blur, faint tint, mostly video shows through
        GradientFade,  // no hard edge: dark bottom-up gradient + light blur (YouTube/Netflix-style)
        Performance    // plain WPF strip below the video — no blur, no overlay (cheapest)
    }

    // Persisted plugin settings. Plain ObservableObject; the ISettings lifecycle
    // (BeginEdit/EndEdit/CancelEdit/VerifySettings) lives on FullVidSettingsViewModel,
    // which Playnite treats as the settings object (GetSettings) and sets as DataContext.
    public class FullVidSettings : ObservableObject
    {
        private string ytDlpPath = string.Empty;
        public string YtDlpPath { get => ytDlpPath; set { ytDlpPath = value ?? string.Empty; OnPropertyChanged(); } }

        private string ffmpegPath = string.Empty;
        public string FfmpegPath { get => ffmpegPath; set { ffmpegPath = value ?? string.Empty; OnPropertyChanged(); } }

        // deno.exe — yt-dlp's external JS runtime for YouTube nsig/PO-token challenges. When set,
        // its folder is prepended to the yt-dlp process PATH so yt-dlp discovers it.
        private string denoPath = string.Empty;
        public string DenoPath { get => denoPath; set { denoPath = value ?? string.Empty; OnPropertyChanged(); } }

        // FrostedBlur = glass bar over the video (live blurred backing). Performance = plain strip
        // below the video, no blur — lighter on the GPU.
        private PlayerBarStyle playerBarStyle = PlayerBarStyle.MinimalGlass;
        public PlayerBarStyle PlayerBarStyle { get => playerBarStyle; set { playerBarStyle = value; OnPropertyChanged(); } }

        // When the player is expanded to fullscreen: false (default) keeps the bottom controls
        // bar visible; true auto-hides it after a few seconds. RB/P still toggles it live either
        // way — this only seeds the default.
        private bool fullscreenBarAutoHide = false;
        public bool FullscreenBarAutoHide { get => fullscreenBarAutoHide; set { fullscreenBarAutoHide = value; OnPropertyChanged(); } }

        // Ask the embed for HD via YouTube's internal player API (the official quality APIs are
        // dead no-ops). Fully fail-soft — if YouTube changes internals or bandwidth can't keep
        // up, playback falls back to normal adaptive quality. Kill switch for when it misbehaves.
        private bool forceHdPlayback = true;
        public bool ForceHdPlayback { get => forceHdPlayback; set { forceHdPlayback = value; OnPropertyChanged(); } }

        // With HD playback on, default (false) reaches for the BEST available format the source
        // offers — 1440p/2160p when present — not just what the screen strictly needs. Turn on to
        // prefer 1080p as the ceiling instead (screen-matched, capped toward 1080), for users who
        // want a lighter default over the absolute-highest pick. No effect when ForceHdPlayback is off.
        private bool prefer1080pFirst = false;
        public bool Prefer1080pFirst { get => prefer1080pFirst; set { prefer1080pFirst = value; OnPropertyChanged(); } }

        // Reopening a video starts where it was closed; off = always from the start, nothing saved.
        private bool resumeWhereLeftOff = true;
        public bool ResumeWhereLeftOff { get => resumeWhereLeftOff; set { resumeWhereLeftOff = value; OnPropertyChanged(); } }

        // Keep the controls bar visible over solid-black video frames (fixes WebView2 #5574 by
        // nudging the video box 4px so it doesn't exactly match the window and trigger the overlay
        // present-skip). On by default. The 4px is a symmetric crop, imperceptible on normal video;
        // this switch is only for users who want the exact original framing.
        private bool keepBarOverBlack = true;
        public bool KeepBarOverBlack { get => keepBarOverBlack; set { keepBarOverBlack = value; OnPropertyChanged(); } }


        private int searchResultCount = 10;
        // Clamp 1..50 in the setter — the settings TextBox is unvalidated, and a huge value goes
        // straight into yt-dlp's ytsearch{n}: (a slow, unbounded search). Covers every entry path.
        public int SearchResultCount
        {
            get => searchResultCount;
            set { searchResultCount = System.Math.Max(1, System.Math.Min(50, value)); OnPropertyChanged(); }
        }

        private string queryTemplate = "{name} gameplay trailer";
        public string QueryTemplate { get => queryTemplate; set { queryTemplate = value ?? string.Empty; OnPropertyChanged(); } }

        private bool pauseUniPlaySong = true;
        public bool PauseUniPlaySong { get => pauseUniPlaySong; set { pauseUniPlaySong = value; OnPropertyChanged(); } }

        // Sub-option of PauseUniPlaySong. Default (false): UPS pauses for the whole FullReel
        // session — the moment the search dialog opens, held through the player, no resume blip
        // between windows. On (true): UPS keeps playing while browsing results (and during a
        // download started straight from results); it pauses ONLY when the video player opens and
        // resumes when it closes. No effect when PauseUniPlaySong is off.
        private bool pausePlayerOnly = false;
        public bool PausePlayerOnly { get => pausePlayerOnly; set { pausePlayerOnly = value; OnPropertyChanged(); } }

        private VideoQuality downloadQuality = VideoQuality.Best;
        public VideoQuality DownloadQuality { get => downloadQuality; set { downloadQuality = value; OnPropertyChanged(); } }

        private CookieMode cookiesSource = CookieMode.None;
        public CookieMode CookiesSource { get => cookiesSource; set { cookiesSource = value; OnPropertyChanged(); } }

        private string customCookiesFilePath = string.Empty;
        public string CustomCookiesFilePath { get => customCookiesFilePath; set { customCookiesFilePath = value ?? string.Empty; OnPropertyChanged(); } }

        // Optional yt-dlp --extractor-args youtube:player_client value. EMPTY BY DEFAULT ON PURPOSE:
        // yt-dlp curates its own client list upstream and updates it as YouTube changes, so the
        // default path should stay on that list rather than pinning a client that will eventually
        // be retired. This exists as an escape hatch for when YouTube shifts and a working client
        // is known before a new FullReel build ships. See AutoClientFallback for the automatic case.
        private string ytDlpPlayerClient = string.Empty;
        public string YtDlpPlayerClient { get => ytDlpPlayerClient; set { ytDlpPlayerClient = value ?? string.Empty; OnPropertyChanged(); } }

        // When the format probe finds YouTube offered nothing above 720p, retry once with a client
        // known to expose the adaptive (DASH) ladder before settling for a pre-muxed 360p/720p file.
        private bool autoClientFallback = true;
        public bool AutoClientFallback { get => autoClientFallback; set { autoClientFallback = value; OnPropertyChanged(); } }

        // Adds a FullReel row below Play/Install in Fullscreen's game menu, besides the one under Extensions.
        private bool showInFullscreenGameMenu = true;
        public bool ShowInFullscreenGameMenu { get => showInFullscreenGameMenu; set { showInFullscreenGameMenu = value; OnPropertyChanged(); } }

        private bool enableDebugLogging = false;
        public bool EnableDebugLogging { get => enableDebugLogging; set { enableDebugLogging = value; OnPropertyChanged(); } }
    }
}
