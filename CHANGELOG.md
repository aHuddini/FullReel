# Changelog

## [1.0.3] - Unreleased

### Added

- **Skip a minute in the player** with LT/RT or PgUp/PgDn. Skips and 10-second seeks stop 2 seconds before the end instead of finishing the video.
- **Click or tap controls in the player.** Tapping the video plays or pauses, and double-tapping the left or right third seeks 10 seconds. Button hints work as buttons in both windows.
- **Click or tap a video to watch it** in the results and Recently watched. Clicking only selected it before, so playing needed a controller or keyboard.

### Changed

- **FullReel follows the Aniki ReMake theme's colour pack** in Fullscreen: background, text, selected row, tabs and button hints. Colours that would be unreadable on a pack fall back to readable ones.
- **Downloading from the results list returns to the list** instead of closing FullReel, as it already did from the player.
- **Button hints show one device at a time.** The results window and player list controller buttons or keyboard keys, switching as soon as the other is used.

### Fixed

- **Button hints ignored Playnite's confirm/cancel swap.** They always named A as confirm and B as close.
- **Player failed with a WebView2 error when another part of Playnite used WebView2** (#1). Both shared one browser data folder with different options; FullReel now keeps its own. Other start failures no longer claim the runtime is missing.
- **Aniki ReMake's screensaver started over a playing video** and took the controls. It only counts input as activity, so a playing video now counts too. Paused videos and the results list still let it start.
- **Downloads replaced a game's existing trailer without asking.** FullReel now asks first, with No selected. Choosing No in the player keeps the video open.
- **Controller presses during a download also reached the results behind it**, so cancelling with B closed them too.
- **Clicks and taps did nothing in the results window with Playnite's Hide Mouse Cursor on.** That setting also turns off mouse input for Playnite's Fullscreen windows; FullReel's now accept it.
- **Third-party license notes were missing from the package.** The package script looked for the wrong file name; `NOTICE` now ships, and packaging fails without it.
- **`FullVid.dll` reported version 0.0.0.0.** The DLL version now comes from `version.txt`.

## [1.0.2] - 2026-12-06

### Added

- **Resume where you left off.** Closing a video saves its position and reopening it continues from there; search results tag such videos "Resume 3:42". Toggle under Player → Playback, on by default.
- **FullReel in the Fullscreen game menu.** A FullReel row sits below Play/Install, besides the Extensions entry. Toggle under Integrations → Game Menu, on by default.
- **Recently watched sidebar.** Search results open with the game's last 20 watched videos in a panel docked to the window's right edge; D-pad left/right switches columns. The panel hides while a video plays.

### Changed

- **Settings reorganised into six groups on a side rail**, each with its own page tabs, styled to match UniPlaySong's settings. Helper text trimmed to one line per setting; detail moved to tooltips.
- **B in the player returns to the search results** instead of closing FullReel; tags and the sidebar refresh with the video just watched.

### Fixed

- **Settings flagged a working yt-dlp as Invalid.** The tool check gave up after 3 seconds, and yt-dlp's one-file build takes longer to start; it now waits up to 10 seconds.

## [1.0.1] - 2026-08-26

### Fixed

- **Downloads ignored the quality setting and arrived at 720p.** Reported by a user whose every download came back 720p regardless of what the preference said. Three separate faults in the format selector. It filtered on a codec that YouTube only publishes up to 1080p, so higher rungs were unreachable no matter the setting; it now filters on height and sorts within that set, treating codec as a preference rather than a gate. **Best** means best again — no cap at all, rather than a cap that happened to land at 720p. Video-only formats could also be picked with no audio merged (a silent trailer), and fragment artifacts (`.f137` and friends) could survive as the final file. Both are fixed.

### Added

- **2160p and 1440p download options.** The quality dropdown now covers 4K and 1440p alongside the existing rungs.
- **Downloads say what they actually fetched.** Before committing to a download, FullReel asks yt-dlp what it *would* pick and what YouTube actually offered, then logs the requested quality, the chosen format, and the full ladder of available heights. This is the difference between "my trailer is 720p" and knowing *why* — a ceiling imposed by YouTube is now distinguishable from a bug in the selector.
- **Automatic retry when YouTube offers only low quality.** When the probe finds nothing above 720p, FullReel retries once against a player client that exposes the adaptive ladder. It fires only on the evidence of a low ceiling, and never when a client has been pinned by hand. If the retry does not improve things, it says so rather than silently retrying — usually meaning yt-dlp is out of date, or the video genuinely is low quality.
- **Player-client escape hatch.** An optional `player_client` setting for when YouTube shifts and a working client is known before a new FullReel build ships. Empty by default on purpose: yt-dlp curates its own client list upstream, and the default path should stay on it.

### Changed

- **UniPlaySong pause is now scoped to the player.** A new option pauses UniPlaySong's music only while a video is actually playing, rather than for the whole time the search dialog is open. Browsing results no longer silences your library music.
## [1.0.0] - 2026-07-19

Initial public release.

### Added

- **Find** — a single top-level **FullReel** context-menu item on any game opens the video dialog directly and searches YouTube via yt-dlp. Results are browsed by category tab — trailers, gameplay, walkthroughs, reviews, and guides. Search is async and non-blocking: the results window opens instantly showing "Searching…" and results stream in as they resolve — no blocking progress dialog. Each result carries thumbnail, title, duration, channel, and view count.
- **Watch** — fullscreen borderless WebView2 player that streams the video directly from YouTube (IFrame embed). Autoplays on open, plays the best format the source offers (climbs the quality ladder to the highest available rung; **Prefer 1080p first** caps it toward 1080p instead), and uses the direct-render WebView2 path for smooth playback.
- **Controller and keyboard** — both fully drive the player and the results list. Player: A/Space play-pause, ◄►/Left-Right seek 10s, ▲▼/Up-Down volume, Y/D download, B/Esc close. Results: A/Enter watch, Y/D download, B/Esc close, D-pad/arrows navigate. Respects Playnite's `SwapConfirmCancelButtons`.
- **Frosted-glass UI** — the player's controls bar and title bar are in-page CSS glass (real `backdrop-filter` blur over the live video). The title bar auto-hides during playback and reappears on input. **6 controls-bar styles** selectable in settings (Player → Controls bar) with a live preview image: MinimalGlass (default), FrostedBlur, HeavyFrost, TintedPurple, GradientFade, and Performance (a plain strip, lightest on the GPU).
- **Download** — yt-dlp best video+audio → ffmpeg transcode → lands as `VideoTrailer.mp4` in the game's ExtraMetadataLoader folder (`{ConfigurationPath}\ExtraMetadata\games\{gameId}\VideoTrailer.mp4`), encoded H.264 / yuv420p / AAC so ExtraMetadataLoader plays it untouched. Re-select the game so EML picks it up. Download quality and cookies (browser or custom file) are configurable.
- **UniPlaySong integration** — pauses UniPlaySong's music while a video plays and resumes it on close, via the `playnite://uniplaysong/pause|play` URI. No-op when UniPlaySong is absent. Opt-in, default on.
- **Tool-path validation** — yt-dlp, ffmpeg, and deno path pickers in settings, each validated (`--version` / `-version`) with a live status readout. deno is yt-dlp's JS runtime for YouTube's stream-signature challenges; without it, search and download can fail.
- **Live quality pill** — bottom-bar pill shows the true decoded resolution (`video.videoHeight`), not a hinted label. Click it, or press LB/Q, to cycle quality (auto → 720 → 1080 → 1440 → 2160); a declined pick snaps back to the real resolution. HD is requested via YouTube's internal `#movie_player` API (the official IFrame quality APIs are 2019 no-ops); fully fail-soft — a starved connection or missing internals falls back to normal adaptive playback. **Prefer HD playback** (default on) is the kill switch; with it on, playback defaults to the best available format, and **Prefer 1080p first** caps the pick toward 1080p (screen-matched) for a lighter default.
- **Tabbed settings** — General and Troubleshooting tabs. Troubleshooting carries a step-by-step guide (all three tools must validate; use the Windows `.exe` builds; keep deno alongside yt-dlp; unblock downloaded exes; set Cookies to None when downloads fail) and lists known-good tool versions.
- **Open Log Folder** button in settings; debug logging (`FullReel.log`) is gated on the setting.

### Fixed

- **Controller input dead until a D-pad press** — focus landing inside the WebView2 HWND nulled WPF's `PrimaryKeyboardDevice.ActiveSource`, which made Playnite drop every plugin controller event. Keyboard focus is now held on the host window and re-asserted on activation, so controller and keyboard input flow from the first frame.
- **Keys captured in-page** — shortcuts are intercepted at the document (capture phase) and forwarded to C#, so they work even when focus is inside the WebView2 and YouTube's own keyboard controls never fire.
- **Controls bar vanishing over solid-black video** — a WebView2 DirectComposition quirk ([#5574](https://github.com/MicrosoftEdge/WebView2Feedback/issues/5574)) skips the page surface when the video overlay exactly matches the window. Worked around with a symmetric 4px video inset (setting **Keep the controls bar visible over black video**, default on). The crop is even and imperceptible on normal video.
- **Cursor tooltip over the video** — a transparent shield layer swallows mouse events before the YouTube embed sees them, so its hover UI never appears in windowed or fullscreen playback (the player is controller/keyboard driven).
- **No game-launch or view-change on dialog exit (controller)** — closing the player or results dialog with the controller (B) no longer leaks trailing input to Playnite's Fullscreen grid. SDK controller events are notify-only (unlike keyboard, which WPF consumes), so the instant the modal closed the grid reclaimed focus and the trailing controller events activated the focused game tile — launching the game or animating the theme view. The dialog now holds keyboard focus ~100ms past the closing press, so those events land on the closing modal, not the grid. Keyboard close was never affected.
- **Live captions forced on** — captions/CC modules are unloaded on ready, on play, and via delayed retries, since YouTube re-inits them asynchronously.
- **Trailer replace-over-existing** — a download replacing a trailer that ExtraMetadataLoader holds open now retries with backoff instead of failing on the file lock.
- **Portable Playnite** — bundled assemblies resolve from the extension folder, so the plugin loads on portable installs.
- **Fullscreen letterbox under the glass bar** — 16:9 cover sizing fills the window and crops the overflow, so no letterbox shows behind the controls.
- **Bottom bar 1px shift on play** — fixed content-row height reserves space for the quality pill and ticking time, so nothing appearing after load nudges the bar.

### Performance

- **Cached WebView2 environment** — one `CoreWebView2Environment` is reused across player opens instead of created fresh each time (the heaviest open step), so the second and later opens reach first frame faster.
- **Idle progress ticker** — the 500ms time-label update skips its DOM work while the bottom bar is hidden (fullscreen auto-hide).
- **Persistent-mixer-free glass** — the controls bar is in-page CSS `backdrop-filter`, blurred on the GPU by Chromium with no WPF overlay; the top bar auto-hides so its blur stops compositing during playback. A **Performance** bar style (plain strip, no blur) is available as the lightest option.

### Requirements

- yt-dlp + ffmpeg + deno (user-installed) for Find and Download.
- WebView2 Evergreen runtime 132+ for watching.
- ExtraMetadataLoader (optional) for the downloaded-trailer playback complement.

