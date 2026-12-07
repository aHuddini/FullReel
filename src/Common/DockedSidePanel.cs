using System;
using System.Windows;
using System.Windows.Media;

namespace FullVid.Common
{
    // Shows content in a borderless window glued to the outside of a host window's right edge,
    // so the host keeps its full width. Owned by the host: stays above it, follows it, closes
    // with it. Never keeps activation: the host keeps keyboard focus (its key handler drives
    // the panel's content).
    internal static class DockedSidePanel
    {
        public static Window Attach(Window host, FrameworkElement content, ResourceDictionary resources, bool recenter)
        {
            var panel = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = host.Topmost,
                Owner = host,
                Width = content.Width + content.Margin.Left + content.Margin.Right,
                Content = content,
            };
            if (resources != null) panel.Resources.MergedDictionaries.Add(resources);

            Action place = () =>
            {
                if (host.WindowState == WindowState.Minimized) return;
                var r = Dock(HostBounds(host), panel.Width,
                    SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth);
                panel.Left = r.Left;
                panel.Top = r.Top;
                panel.Height = r.Height;
            };

            Action show = () =>
            {
                // Pair the two as one centred block: shift the host left by half the panel.
                if (recenter && host.WindowState == WindowState.Normal
                    && host.Left - panel.Width / 2 >= SystemParameters.VirtualScreenLeft)
                    host.Left -= panel.Width / 2;
                place();
                panel.Show();
            };

            host.LocationChanged += (s, e) => place();
            host.SizeChanged += (s, e) => place();
            host.StateChanged += (s, e) => place();
            host.Closed += (s, e) => panel.Close();
            // A click on the panel would take the keyboard from the host; hand it straight back.
            panel.Activated += (s, e) => host.Activate();

            if (host.IsVisible) show();
            else
            {
                EventHandler once = null;
                once = (s, e) => { host.ContentRendered -= once; show(); };
                host.ContentRendered += once;
            }
            return panel;
        }

        // Right of the host, same top and height; pulled back over the host's right edge when the
        // screen ends first, so the panel is never off-screen.
        internal static Rect Dock(Rect host, double panelWidth, double screenRight)
        {
            var left = Math.Min(host.Right, screenRight - panelWidth);
            return new Rect(left, host.Top, panelWidth, host.Height);
        }

        // ponytail: a maximized window reports its restore bounds in Left/Top/Width, so use the
        // primary work area then; a window maximized on a second monitor docks to the primary.
        private static Rect HostBounds(Window host) =>
            host.WindowState == WindowState.Maximized
                ? SystemParameters.WorkArea
                : new Rect(host.Left, host.Top, host.ActualWidth, host.ActualHeight);
    }
}
