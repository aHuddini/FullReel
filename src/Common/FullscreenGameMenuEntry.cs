using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;

namespace FullVid.Common
{
    // A second FullReel entry in Fullscreen's game menu, right below Play/Install. The plugin API only reaches the
    // menu's Extensions submenu, so the entry is inserted into Playnite's menu window as it loads. Any failure
    // leaves Playnite's menu untouched; the Extensions entry stays the dependable path.
    // Ported from UniPlaySong's MusicInfoCardMenuEntries, with its #103 focus and theme-row fixes.
    internal static class FullscreenGameMenuEntry
    {
        private const string EntryTitle = "FullReel";

        // IcoFont "ui-video-play", verified against Playnite's bundled icofont.ttf.
        private const string VideoGlyph = "";

        private static bool _registered;
        private static Action<Game> _open;
        private static Func<bool> _enabled; // read live, so the setting applies without a restart
        private static FileLogger _logger;

        public static void Attach(Action<Game> open, Func<bool> enabled, FileLogger logger)
        {
            _open = open;
            _enabled = enabled;
            _logger = logger;

            // Class handlers can't be removed, so register once per process.
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnWindowLoaded));
        }

        private static void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (!(sender is Window window) || window.GetType().Name != "GameMenuWindow") return;
            if (_enabled?.Invoke() != true) return;

            try
            {
                // DataContext is Playnite's GameMenuViewModel: Game, GameItems (List<GameActionItem>), Close().
                var vm = window.DataContext;
                var vmType = vm?.GetType();
                if (!(vmType?.GetProperty("Game")?.GetValue(vm) is Game game)) return;
                if (!(vmType.GetProperty("GameItems")?.GetValue(vm) is IList items)) return;

                // GameActionItem(RelayCommandBase command, string title), with a settable Template.
                var itemType = items.GetType().GetGenericArguments().FirstOrDefault();
                var ctor = itemType?.GetConstructor(new[] { typeof(RelayCommandBase), typeof(string) });
                var templateProperty = itemType?.GetProperty("Template");
                if (ctor == null || templateProperty == null) return;
                var titleProperty = itemType.GetProperty("Title");
                if (items.Cast<object>().Any(i => titleProperty?.GetValue(i) as string == EntryTitle)) return;

                var close = vmType.GetMethod("Close", Type.EmptyTypes);
                var command = new RelayCommand(() =>
                {
                    close?.Invoke(vm, null);
                    // Open once the game menu has gone, so FullReel's window takes focus rather than the closing menu.
                    window.Dispatcher.BeginInvoke(new Action(() => _open?.Invoke(game)));
                });
                var entry = ctor.Invoke(new object[] { command, EntryTitle });
                templateProperty.SetValue(entry, MenuTemplate());

                // Index 0 is always Play or Install.
                items.Insert(Math.Min(1, items.Count), entry);
                CollectionViewSource.GetDefaultView(items).Refresh();

                // Refresh rebuilds the buttons, and the list's own Loaded (where Playnite focuses its first button)
                // runs after this window-level handler, while there are none: without this the menu opens with
                // nothing focused and the D-pad dead (UPS #103). Once layout has rebuilt them, focus the first.
                window.Dispatcher.BeginInvoke(new Action(() => FocusFirstItem(window)), DispatcherPriority.Loaded);
            }
            catch (Exception ex)
            {
                _logger?.Error("Could not add FullReel to the Fullscreen game menu: " + ex.Message);
            }
        }

        // Playnite's FocusBinding rule: the first focusable, visible element in the item list. Skipped when focus is
        // already in the list, so a theme or Playnite that got there first is left alone.
        private static void FocusFirstItem(Window window)
        {
            var host = window.FindName("PART_ItemsHost") as DependencyObject ?? window;
            for (var el = Keyboard.FocusedElement as DependencyObject; el != null; el = VisualTreeHelper.GetParent(el))
                if (el == host && el != window) return;

            var first = Descendants(host).OfType<FrameworkElement>().FirstOrDefault(el => el.Focusable && el.IsVisible);
            first?.Focus();
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                yield return child;
                foreach (var d in Descendants(child)) yield return d;
            }
        }

        // The theme's own Extensions row with our icon, so the entry matches the rest of the menu in any theme.
        // A theme without that template gets a plain icon-and-title row.
        private static DataTemplate MenuTemplate()
            => ResourceProvider.GetResource("GameMenuExtensionsTemplate") is DataTemplate theme
                ? ThemedTemplate(theme, VideoGlyph)
                : PlainTemplate(VideoGlyph);

        // Renders the theme's template unchanged, then swaps its icon's glyph once loaded. Rebuilding the row instead
        // loses whatever a theme sets through styles and wrappers (UPS #103: Solaris's icon badge).
        internal static DataTemplate ThemedTemplate(DataTemplate theme, string glyph)
        {
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(ContentPresenter.ContentProperty, new Binding());
            presenter.SetValue(ContentPresenter.ContentTemplateProperty, theme);
            presenter.AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) =>
            {
                var icon = FindIcon((DependencyObject)s);
                if (icon == null) return;
                icon.Text = glyph;
                // The glyph is an IcoFont code, so a theme drawing its icon in another font must not lend it here.
                icon.SetResourceReference(TextBlock.FontFamilyProperty, "FontIcoFont");
            }));
            return new DataTemplate { VisualTree = presenter };
        }

        private static DataTemplate PlainTemplate(string glyph)
        {
            var icon = new FrameworkElementFactory(typeof(TextBlock));
            icon.SetValue(TextBlock.TextProperty, glyph);
            icon.SetResourceReference(TextBlock.FontFamilyProperty, "FontIcoFont");
            icon.SetValue(TextBlock.FontSizeProperty, 24.0);
            icon.SetValue(FrameworkElement.WidthProperty, 25.0);
            icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 10, 0));
            icon.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var title = new FrameworkElementFactory(typeof(TextBlock));
            title.SetBinding(TextBlock.TextProperty, new Binding());
            title.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var panel = new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            panel.AppendChild(icon);
            panel.AppendChild(title);
            return new DataTemplate { VisualTree = panel };
        }

        // The icon is the first TextBlock with text that isn't bound (the title is {Binding}).
        private static TextBlock FindIcon(DependencyObject node)
        {
            if (node is TextBlock tb && BindingOperations.GetBinding(tb, TextBlock.TextProperty) == null
                && !string.IsNullOrEmpty(tb.Text)) return tb;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                var found = FindIcon(VisualTreeHelper.GetChild(node, i));
                if (found != null) return found;
            }
            return null;
        }
    }
}
