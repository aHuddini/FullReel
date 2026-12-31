using System;
using System.Runtime.InteropServices;

namespace FullVid.Common
{
    // Windows' "time since last input", which screensavers and theme idle screens watch.
    // Temporary, until Aniki Helper's own fix is out: memory/project_aniki_idle_workaround.md
    internal static class IdleTimer
    {
        private const uint MouseEventMove = 0x0001;

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extraInfo);

        // A mouse move of zero distance: counts as input, but the cursor stays put and no key is sent.
        // SetThreadExecutionState won't do: it holds off sleep without touching the idle time.
        public static void Reset() => mouse_event(MouseEventMove, 0, 0, 0, UIntPtr.Zero);
    }
}
