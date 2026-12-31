using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using FullVid.Common;
using FullVid.Models;
using FullVid.Services.Controller;
using Playnite.SDK;
using Playnite.SDK.Events;

namespace FullVid.Dialogs
{
    // What a controller button press resolves to on the results list.
    public enum DialogAction
    {
        None,
        Watch,
        Download,
        Close,
        NavigateUp,
        NavigateDown,
        PrevCategory,  // LB / Q — switch to the previous search category
        NextCategory,  // RB / E — switch to the next search category
        FocusResults,  // D-pad / arrow Left — back to the results column
        FocusRecent    // D-pad / arrow Right — into the recently-watched sidebar
    }

    // Controller-navigable list of YouTube search results. A = watch, Y = download,
    // B = close, D-pad = navigate. Watch/Download are raised as callbacks; the caller
    // owns what they do (player/download live in later tasks).
    public partial class VideoResultsDialog : UserControl, IControllerInputReceiver
    {
        private static readonly ILogger Logger = LogManager.GetLogger();

        // Cross-source action dedupe: one physical press arrives up to TWICE within ms — the
        // SDK controller event AND a Playnite-synthesized key event (Fullscreen turns D-pad
        // into arrow keys, A into Enter). The old gate only throttled the controller path and
        // let the keyboard twin through untouched, so every D-pad press double-stepped no
        // matter the debounce value. Now the SAME action from ANY source within the window is
        // dropped. 250ms also collapses held-key auto-repeat to ~4 rows/sec.
        private DialogAction _lastAction = DialogAction.None;
        private DateTime _lastActionTime = DateTime.MinValue;
        private const int ActionDedupeMs = 250;

        private readonly IPlayniteAPI _api;
        private readonly bool _swapAB;
        private readonly Action<VideoResult> _onWatch;
        private readonly Action<VideoResult> _onDownload;
        private readonly Action _onClose;
        private readonly Action<int> _onCategoryChanged;
        // Card tag per video id ("Resume 3:42" / "Watched" / null). Null = no tags.
        private readonly Func<string, string> _tagFor;
        // Recently watched for this game, in the right-hand sidebar. Empty = sidebar hidden.
        private readonly ObservableCollection<ResultRow> _recentRows = new ObservableCollection<ResultRow>();
        // True while the sidebar is the active column: A/Y/D-pad act on it.
        private bool _inRecent;
        // The docked window hosting RecentPanel; null until there is history to show.
        private Window _sidePanel;
        private readonly Dictionary<string, BitmapImage> _thumbnails = new Dictionary<string, BitmapImage>();

        // Back from the player, Playnite's keyboard twin of the B press (or a bounce) can arrive
        // after the player's own 100ms close hold, and would close the results too. Ignore Close
        // this long after returning.
        private const int BackGuardMs = 400;
        private DateTime _backAt = DateTime.MinValue;
        private readonly System.Collections.Generic.IReadOnlyList<Models.VideoCategory> _categories;
        private int _categoryIndex;
        private readonly ObservableCollection<ResultRow> _rows = new ObservableCollection<ResultRow>();

        // Pure button-decision seam. swapAB models Playnite's SwapConfirmCancelButtons:
        // when true, A and B trade their confirm(Watch)/cancel(Close) roles. Y and the
        // D-pad are unaffected by the swap. A/Y do nothing on an empty list.
        public static DialogAction Decide(ControllerInput button, int selectedIndex, int itemCount, bool swapAB)
        {
            var confirm = swapAB ? ControllerInput.B : ControllerInput.A;
            var cancel = swapAB ? ControllerInput.A : ControllerInput.B;

            if (button == confirm)
                return itemCount > 0 ? DialogAction.Watch : DialogAction.None;
            if (button == cancel)
                return DialogAction.Close;
            if (button == ControllerInput.Y)
                return itemCount > 0 ? DialogAction.Download : DialogAction.None;
            if (button == ControllerInput.DPadUp)
                return DialogAction.NavigateUp;
            if (button == ControllerInput.DPadDown)
                return DialogAction.NavigateDown;
            if (button == ControllerInput.LeftShoulder)
                return DialogAction.PrevCategory;
            if (button == ControllerInput.RightShoulder)
                return DialogAction.NextCategory;
            if (button == ControllerInput.DPadLeft)
                return DialogAction.FocusResults;
            if (button == ControllerInput.DPadRight)
                return DialogAction.FocusRecent;

            return DialogAction.None;
        }

        public VideoResultsDialog(
            IPlayniteAPI api,
            System.Collections.Generic.IReadOnlyList<Models.VideoCategory> categories,
            Action<VideoResult> onWatch,
            Action<VideoResult> onDownload,
            Action onClose,
            Action<int> onCategoryChanged,
            Func<string, string> tagFor = null,
            IEnumerable<VideoResult> recent = null,
            AnikiPalette palette = null)
        {
            InitializeComponent();
            palette?.ApplyTo(Resources);

            _api = api;
            _categories = categories;
            _onWatch = onWatch;
            _onDownload = onDownload;
            _onClose = onClose;
            _onCategoryChanged = onCategoryChanged;
            _tagFor = tagFor;

            // Read the confirm/cancel swap once, up front. Read-only SDK property; default
            // to un-swapped on any failure so A always confirms in the worst case.
            try { _swapAB = api?.ApplicationSettings?.Fullscreen?.SwapConfirmCancelButtons ?? false; }
            catch { _swapAB = false; }

            BuildCategoryTabs();

            // Opens empty in a "Searching…" state; the caller pushes results via SetResults
            // once its background search completes — the window never blocks on the search.
            ResultsListBox.ItemsSource = _rows;

            foreach (var r in recent ?? Enumerable.Empty<VideoResult>())
                _recentRows.Add(Row(r));
            RecentListBox.ItemsSource = _recentRows;
            if (_recentRows.Count > 0) RecentListBox.SelectedIndex = 0;
            MarkActiveColumn();
            PlayOnTap(ResultsListBox);
            PlayOnTap(RecentListBox);
            ControlHints.OnTap(HintLine, name =>
            {
                Log("Tap: " + name);
                if (Enum.TryParse(name, out DialogAction action)) DispatchAction(action, keyboard: false);
            });

            Loaded += OnDialogLoaded;
            Unloaded += OnDialogUnloaded;
        }

        // Builds the clickable category tab row (mouse) and highlights the active one. LB/RB
        // and clicks both route to SwitchCategory. Tabs are TextBlocks in the CategoryTabs panel.
        private void BuildCategoryTabs()
        {
            CategoryTabs.Children.Clear();
            if (_categories == null) return;
            for (int i = 0; i < _categories.Count; i++)
            {
                var idx = i;
                var tab = new TextBlock
                {
                    Text = _categories[i].Label,
                    Margin = new Thickness(0, 0, 18, 0),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    FontSize = 14
                };
                tab.MouseLeftButtonUp += (s, e) => SwitchCategory(idx);
                CategoryTabs.Children.Add(tab);
            }
            HighlightActiveTab();
        }

        // Switch to a category (bounded), re-run the search via the callback, restyle tabs.
        private void SwitchCategory(int index)
        {
            if (_categories == null || _categories.Count == 0) return;
            index = Math.Max(0, Math.Min(_categories.Count - 1, index));
            if (index == _categoryIndex && _rows.Count > 0) return; // no-op re-click of active tab
            _categoryIndex = index;
            HighlightActiveTab();
            _onCategoryChanged?.Invoke(index);
        }

        private void HighlightActiveTab()
        {
            for (int i = 0; i < CategoryTabs.Children.Count; i++)
            {
                if (CategoryTabs.Children[i] is TextBlock tb)
                {
                    bool active = i == _categoryIndex;
                    tb.SetResourceReference(TextBlock.ForegroundProperty, active ? "TabActive" : "TabIdle");
                    tb.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
                }
            }
        }

        // Called on the UI thread when the background search returns. Populates the list,
        // hides the status line, and selects the first row. Marshals itself if off-thread.
        public void SetResults(IEnumerable<VideoResult> results)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => SetResults(results)); return; }

            _rows.Clear();
            foreach (var r in results ?? Enumerable.Empty<VideoResult>())
                _rows.Add(Row(r));

            if (_rows.Count > 0)
            {
                StatusCard.Visibility = Visibility.Collapsed;
                ResultsListBox.SelectedIndex = 0;
                ResultsListBox.ScrollIntoView(ResultsListBox.SelectedItem);
                if (!_inRecent) ResultsListBox.Focus(); // don't yank the user out of the sidebar
            }
            else
            {
                SetStatus("No videos found.");
            }
        }

        // Shows a status message (searching / error / empty) in the frosted status card and
        // clears any prior results so the card reads over an empty area, not stale rows.
        public void SetStatus(string message)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => SetStatus(message)); return; }
            _rows.Clear();
            StatusText.Text = message ?? string.Empty;
            StatusCard.Visibility = Visibility.Visible;
        }

        private void OnDialogLoaded(object sender, RoutedEventArgs e)
        {
            // Keyboard parity with the controller — the UserControl is focusable and gets
            // key events before the ListBox, so arrows/Enter/Esc route through our own path.
            PreviewKeyDown += OnPreviewKeyDown;
            Focusable = true;
            Focus();

            if (_rows.Count > 0)
            {
                ResultsListBox.SelectedIndex = 0;
                ResultsListBox.Focus();
            }

            EnsureSidebar(recenter: true);
            GetRouter()?.Register(this);
            UpdateHints();
        }

        private void OnDialogUnloaded(object sender, RoutedEventArgs e)
        {
            PreviewKeyDown -= OnPreviewKeyDown;
            GetRouter()?.Unregister(this);
        }

        // Keyboard parity with the controller: Enter=Watch, Esc/Back=Close, Up/Down=Navigate,
        // D=Download. Routes through the same DialogAction dispatch. No debounce — key repeat
        // on a list is expected; the XInput+WPF double-fire that needs gating is D-pad only.
        private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            GetRouter()?.InputDevice.KeyPressed(DateTime.Now);
            UpdateHints();

            DialogAction action;
            switch (e.Key)
            {
                case System.Windows.Input.Key.Enter: action = ActiveRows.Count > 0 ? DialogAction.Watch : DialogAction.None; break;
                case System.Windows.Input.Key.Escape:
                case System.Windows.Input.Key.Back: action = DialogAction.Close; break;
                case System.Windows.Input.Key.Up: action = DialogAction.NavigateUp; break;
                case System.Windows.Input.Key.Down: action = DialogAction.NavigateDown; break;
                case System.Windows.Input.Key.D: action = ActiveRows.Count > 0 ? DialogAction.Download : DialogAction.None; break;
                case System.Windows.Input.Key.Left: action = DialogAction.FocusResults; break;
                case System.Windows.Input.Key.Right: action = DialogAction.FocusRecent; break;
                case System.Windows.Input.Key.Q: action = DialogAction.PrevCategory; break;
                case System.Windows.Input.Key.E: action = DialogAction.NextCategory; break;
                default: return;
            }

            e.Handled = true;
            DispatchAction(action, keyboard: true);
        }

        // A finger rarely lifts exactly where it landed; further than this is a swipe, not a tap.
        private const double TapSlop = 12;

        // Click or tap a video to watch it. Touch arrives here too: WPF turns it into mouse events, and
        // streaming apps such as Moonlight often send a tap as a mouse click in the first place.
        private void PlayOnTap(ListBox list)
        {
            ListBoxItem pressed = null;
            var at = new Point();

            list.PreviewMouseLeftButtonDown += (s, e) =>
            {
                pressed = ItemsControl.ContainerFromElement(list, (DependencyObject)e.OriginalSource) as ListBoxItem;
                at = e.GetPosition(list);
                Log($"{(e.StylusDevice != null ? "Touch" : "Mouse")} press at {at.X:0},{at.Y:0} on {list.Name} -> " +
                    (pressed == null ? "no video" : "video " + list.ItemContainerGenerator.IndexFromContainer(pressed)));
            };
            list.PreviewMouseLeftButtonUp += (s, e) =>
            {
                var item = pressed;
                pressed = null;
                var moved = e.GetPosition(list) - at;
                Log($"Release, moved {moved.Length:0}");
                if (item == null || moved.Length > TapSlop) return;

                list.SelectedItem = item.DataContext;
                SetColumn(recent: list == RecentListBox);
                DispatchAction(DialogAction.Watch, keyboard: false);
            };
        }

        private static void Log(string message) =>
            (Application.Current?.Properties?[DialogHelper.PluginPropertyKey] as FullVid)?.GetFileLogger()?.Debug("[Results] " + message);

        private void UpdateHints() => ControlHints.Show(HintLine, ControlHints.Results(
            GetRouter()?.InputDevice.OnController ?? false, _swapAB, hasRecent: _sidePanel != null));

        private ControllerEventRouter GetRouter()
        {
            if (Application.Current?.Properties?.Contains(DialogHelper.PluginPropertyKey) == true)
            {
                var plugin = Application.Current.Properties[DialogHelper.PluginPropertyKey] as FullVid;
                return plugin?.GetControllerEventRouter();
            }
            return null;
        }

        public void OnControllerButtonPressed(ControllerInput button)
        {
            try
            {
                UpdateHints();
                var action = Decide(button, ActiveList.SelectedIndex, ActiveRows.Count, _swapAB);
                DispatchAction(action, keyboard: false);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error handling controller input in VideoResultsDialog");
            }
        }

        // Shared action dispatch for both controller and keyboard — every path funnels through
        // the same-action dedupe so the controller+synthesized-key twin collapses to one step.
        private void DispatchAction(DialogAction action, bool keyboard)
        {
            if (action == DialogAction.None)
                return;

            var now = DateTime.Now;
            if (action == _lastAction && (now - _lastActionTime).TotalMilliseconds < ActionDedupeMs)
                return;
            _lastAction = action;
            _lastActionTime = now;

            switch (action)
            {
                case DialogAction.Watch:
                    InvokeWithSelected(_onWatch);
                    break;
                case DialogAction.Download:
                    InvokeWithSelected(_onDownload);
                    break;
                case DialogAction.Close:
                    if ((DateTime.Now - _backAt).TotalMilliseconds >= BackGuardMs) CloseDeferred();
                    break;
                case DialogAction.NavigateUp:
                    Navigate(-1);
                    break;
                case DialogAction.NavigateDown:
                    Navigate(1);
                    break;
                case DialogAction.PrevCategory:
                    SwitchCategory(_categoryIndex - 1);
                    break;
                case DialogAction.NextCategory:
                    SwitchCategory(_categoryIndex + 1);
                    break;
                case DialogAction.FocusResults:
                    SetColumn(recent: false);
                    break;
                case DialogAction.FocusRecent:
                    if (_sidePanel != null && _recentRows.Count > 0) SetColumn(recent: true);
                    break;
            }
        }

        public void OnControllerButtonReleased(ControllerInput button) { }

        // Guards against a second close press queuing another deferred close.
        private bool _closing;

        // Close, but hold the window (and its keyboard focus) open for the router's post-close
        // suppression window first. A controller B is notify-only — Playnite ALSO sees it and,
        // the instant the modal closes, its Fullscreen grid reclaims focus and the trailing
        // controller events (repeat / release bounce) activate the focused game tile → the game
        // launches or the theme view animates. Holding the modal focused ~100ms past the press
        // means those trailing events land on this (still-focused) window, not the grid. Keyboard
        // Esc is already consumed by WPF (never leaks); it pays the same imperceptible delay.
        private void CloseDeferred()
        {
            if (_closing) return;
            _closing = true;

            Focus(); // keep keyboard focus on this control through the danger window

            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(ControllerEventRouter.PostCloseSuppressMs)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                _onClose?.Invoke();
            };
            timer.Start();
        }

        private ListBox ActiveList => _inRecent ? RecentListBox : ResultsListBox;
        private ObservableCollection<ResultRow> ActiveRows => _inRecent ? _recentRows : _rows;

        private void SetColumn(bool recent)
        {
            _inRecent = recent;
            MarkActiveColumn();
            if (ActiveList.SelectedIndex < 0 && ActiveRows.Count > 0) ActiveList.SelectedIndex = 0;
            FocusActive();
        }

        // The sidebar lives in another (never-activated) window, so keyboard focus stays in
        // this one either way; the Tag-driven highlight shows which column is active.
        private void FocusActive()
        {
            if (_inRecent) Focus();
            else ResultsListBox.Focus();
        }

        // Moves RecentPanel into a window docked outside this one's right edge. No-op without
        // history or once done. recenter: first open only, so the pair sits centred.
        private void EnsureSidebar(bool recenter)
        {
            if (_sidePanel != null || _recentRows.Count == 0) return;
            var host = Window.GetWindow(this);
            if (host == null) return;

            (RecentPanel.Parent as Panel)?.Children.Remove(RecentPanel);
            RecentPanel.Visibility = Visibility.Visible;
            _sidePanel = DockedSidePanel.Attach(host, RecentPanel, Resources, recenter);
        }

        // Back from the player: retag the cards and reload the sidebar from the updated history.
        public void ReturnFromPlayer(IEnumerable<VideoResult> recent)
        {
            _backAt = DateTime.Now;

            var selected = ResultsListBox.SelectedIndex;
            var results = _rows.Select(r => r.Source).ToList();
            _rows.Clear();
            foreach (var r in results) _rows.Add(Row(r));
            if (_rows.Count > 0) ResultsListBox.SelectedIndex = Math.Max(0, Math.Min(_rows.Count - 1, selected));

            _recentRows.Clear();
            foreach (var r in recent ?? Enumerable.Empty<VideoResult>())
                _recentRows.Add(Row(r));
            if (_recentRows.Count > 0)
            {
                RecentListBox.SelectedIndex = 0; // the video just watched
                RecentListBox.ScrollIntoView(RecentListBox.SelectedItem);
            }

            _sidePanel?.Show();
            EnsureSidebar(recenter: false);
            UpdateHints(); // the device may have changed in the player
            FocusActive();
        }

        // The player covers the results; the docked panel would otherwise stay on top of it.
        public void LeaveForPlayer() => _sidePanel?.Hide();

        private ResultRow Row(VideoResult r) => new ResultRow(r, _tagFor?.Invoke(r.Id), Thumbnail(r.ThumbnailUrl));

        // One image per URL for the window's lifetime: the sidebar and the results show the same
        // videos, and two simultaneous downloads of one URL can leave one image blank. Also spares
        // a re-download when the rows are rebuilt on return from the player.
        private BitmapImage Thumbnail(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            if (_thumbnails.TryGetValue(url, out var cached)) return cached;
            BitmapImage bmp = null;
            try
            {
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(url, UriKind.Absolute);
                bmp.DownloadFailed += (s, e) => Logger.Warn(e.ErrorException, "Thumbnail download failed: " + url);
                bmp.EndInit();
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Failed to load thumbnail: " + url);
                bmp = null;
            }
            _thumbnails[url] = bmp;
            return bmp;
        }

        // Only the active column shows the strong highlight, so A's target is never ambiguous.
        private void MarkActiveColumn()
        {
            ResultsListBox.Tag = _inRecent ? "inactive" : null;
            RecentListBox.Tag = _inRecent ? null : "inactive";
        }

        private void InvokeWithSelected(Action<VideoResult> callback)
        {
            var row = ActiveList.SelectedItem as ResultRow;
            if (row?.Source != null)
                callback?.Invoke(row.Source);
        }

        private void Navigate(int offset)
        {
            var list = ActiveList;
            var count = ActiveRows.Count;
            if (count == 0) return;
            list.SelectedIndex = Math.Max(0, Math.Min(count - 1, list.SelectedIndex + offset));
            list.ScrollIntoView(list.SelectedItem);
            FocusActive();
        }

        // View-model wrapper so the XAML DataTemplate binds display-ready values.
        private class ResultRow
        {
            public VideoResult Source { get; }
            public string Title => Source.Title;
            public string Duration => VideoResult.FormatDuration(Source.Duration);
            public string SubLine => BuildSubLine(Source);
            public BitmapImage Thumbnail { get; }
            // "Resume 3:42" / "Watched" / null.
            public string Tag { get; }
            public Visibility TagVisibility => Tag == null ? Visibility.Collapsed : Visibility.Visible;

            public ResultRow(VideoResult source, string tag, BitmapImage thumbnail)
            {
                Source = source;
                Tag = tag;
                Thumbnail = thumbnail;
            }

            private static string BuildSubLine(VideoResult r)
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(r.Channel)) parts.Add(r.Channel);
                if (r.ViewCount > 0) parts.Add(FormatViews(r.ViewCount) + " views");
                return string.Join("  •  ", parts);
            }

            private static string FormatViews(long views)
            {
                if (views >= 1_000_000) return (views / 1_000_000.0).ToString("0.#") + "M";
                if (views >= 1_000) return (views / 1_000.0).ToString("0.#") + "K";
                return views.ToString();
            }
        }
    }
}
