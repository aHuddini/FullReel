---
name: project_aniki_idle_workaround
description: Temporary idle-timer nudge that keeps Aniki Helper's screensaver off a playing video; when and how to remove it
metadata:
  type: project
---

`VideoPlayerDialog.HoldOffIdleScreen` + `Common/IdleTimer.cs` (commit 73a6a7d, first in 1.0.3-beta2) reset Windows'
last-input time every 20s while a video plays. It is a stopgap: on 2026-12-31 the Aniki ReMake developer said the
screensaver is fixed on their side in an upcoming release. Owner's decision: keep the workaround until that release is out.

**Why:** Aniki Helper 2.1.5's screensaver and idle lock only count mouse, keyboard and controller input, and hold off
only for Aniki's own windows. A playing video looked idle. Paused videos and the results list are not covered here.

**How to apply:** when an Aniki Helper newer than 2.1.5 is out, build FullReel without the nudge and have the owner test
a playing video, a paused video and the results list, for both screensaver and idle lock.
- All fine: delete `IdleTimer.cs`, `HoldOffIdleScreen` and its fields. If 1.0.3 is unreleased, also delete its
  CHANGELOG and manifest lines; otherwise add a CHANGELOG line to the next version.
- First check PS5-Experience-Core: it also reads the last-input time for an idle screen (seen in its DLL, not tested).
