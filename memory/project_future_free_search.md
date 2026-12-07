---
name: project_future_free_search
description: Planned feature — search YouTube for any video, not just the selected game's; Desktop sidebar + Fullscreen entry
metadata:
  type: project
---

Future feature (owner request, 2026-12-06): let the user search YouTube for **any** video they want, not only
the selected game's categories. Wanted as a **Desktop sidebar** and a **Fullscreen** entry point.

**Why:** today every search is built from the selected game's name and a category (`Models/VideoCategory`), so
FullReel can't find videos unrelated to the game.

**How to apply:** not started and no design yet. When it comes up, brainstorm and plan first:
- **Desktop sidebar:** Playnite SDK `GetSidebarItems`.
- **Fullscreen entry:** main menu, or the game menu (`Common/FullscreenGameMenuEntry.cs`).
- **Free-text input in Fullscreen:** needs controller text input, e.g. Playnite's on-screen keyboard via `Dialogs.SelectString`.
- **Reuse:** `YouTubeSearchService` (`ytsearchN:`), `VideoResultsDialog`, the player and `WatchHistory`.
- **Open question:** what Y/Download does with no game attached, since EML trailers are per game.
