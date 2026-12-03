using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

internal sealed partial class PlayerWindow
{
    private readonly int[] IslandTabPages = { 0, 1, 3, 6, 4, 5 };
    private readonly StackPanel clipboardPage = new StackPanel { Margin = new Thickness(19, 17, 19, 44) };
    private readonly StackPanel clipboardRows = new StackPanel();
    private readonly List<string> clipboardItems = new List<string>();
    private readonly StackPanel shelfPage = new StackPanel { Margin = new Thickness(19, 17, 19, 44) };
    private readonly StackPanel shelfRows = new StackPanel();
    private readonly List<string> shelfPaths = new List<string>();
    private ScrollViewer clipboardScroll, shelfScroll;
    private double clipboardDesiredWidth = 300, clipboardDesiredHeight = 180;
    private double shelfDesiredWidth = 270, shelfDesiredHeight = 165;
    private readonly TextBlock focusDisplay = new TextBlock { FontSize = 30, TextAlignment = TextAlignment.Center };
    private readonly TextBlock focusStatus = new TextBlock { FontSize = 11, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 8) };
    private readonly SystemAudioVolume microphoneVolume = new SystemAudioVolume(1);
    private readonly Slider microphoneSlider = new Slider { Minimum = 0, Maximum = 100, Height = 25 };
    private Button microphoneMute, queueButton;
    private Window notesBubble, queueBubble;
    private Border notesBubbleFrame, queueBubbleFrame;
    private TextBlock queueCaption;
    private StackPanel queueRows;
    private bool clipboardEnabled, clipboardRegistered, microphoneUpdating, microphonePending, queuePending;
    private double nextMicrophoneCheck;
    private double nextQueueCheck;
    private bool focusRunning, focusBreak;
    private double focusRemaining = 25 * 60, focusLastTick;
    private int focusWorkMinutes = 25;
    private Point shelfDragStart;
    private bool shelfDragging;

    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(IntPtr window);
    [DllImport("user32.dll")] private static extern bool RemoveClipboardFormatListener(IntPtr window);

    private ScrollViewer ToolsScroll(StackPanel content, double height)
    {
        var scroll = new ScrollViewer { Content = content, Height = height, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = CreateGlassScrollBarStyle();
        EnableSmoothScrolling(scroll);
        return scroll;
    }

    private Button ToolAction(string name, string caption, Action action)
    {
        var button = Control(name, caption, action);
        button.FontFamily = new FontFamily("Segoe UI"); button.FontSize = 11;
        button.Width = Double.NaN; button.Padding = new Thickness(8, 0, 8, 0);
        button.Margin = new Thickness(5, 4, 5, 4);
        button.Foreground = title.Foreground;
        button.Background = Brush(lightTheme ? "#180F172A" : "#24AFBFD1");
        return button;
    }

    private void InitializeTools(Grid layers)
    {
        var header = new DockPanel();
        var notepad = ToolAction("Open notes bubble", "\uE70B", OpenNotesBubble);
        notepad.FontFamily = new FontFamily("Segoe MDL2 Assets"); notepad.Width = notepad.Height = 28;
        notepad.Margin = new Thickness(0); notepad.ToolTip = "Open sticky notes";
        DockPanel.SetDock(notepad, Dock.Right); header.Children.Add(notepad);
        var heading = Label(16, "#FFFFFF"); heading.Text = "Clipboard"; heading.VerticalAlignment = VerticalAlignment.Center;
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(heading);
        var clearClipboard = ToolAction("Clear clipboard history", "Clear", delegate { clipboardItems.Clear(); RenderClipboard(); });
        clearClipboard.Height = 25; clearClipboard.Margin = new Thickness(10, 0, 0, 0);
        titleRow.Children.Add(clearClipboard);
        header.Children.Add(titleRow); clipboardPage.Children.Add(header);
        Loaded += delegate
        {
            clipboardRegistered = AddClipboardFormatListener(overlayHandle);
            clipboardEnabled = clipboardRegistered;
            RenderClipboard();
        };
        clipboardScroll = ToolsScroll(clipboardRows, 40);
        clipboardPage.Children.Add(clipboardScroll); layers.Children.Add(clipboardPage);
        var shelfHeader = new DockPanel { Margin = new Thickness(0, 0, 42, 0) };
        var clear = ToolAction("Clear file shelf", "Clear", delegate { shelfPaths.Clear(); RenderShelf(); });
        DockPanel.SetDock(clear, Dock.Right); shelfHeader.Children.Add(clear);
        var shelfTitle = Label(16, "#FFFFFF"); shelfTitle.Text = "File shelf"; shelfHeader.Children.Add(shelfTitle);
        shelfPage.Children.Add(shelfHeader);
        var hint = Label(11, "#BDC2C9"); hint.Text = "Drop files here. Drag them out into another app."; hint.Margin = new Thickness(0, 7, 0, 8); hint.TextWrapping = TextWrapping.Wrap;
        shelfScroll = ToolsScroll(shelfRows, 36);
        shelfPage.Children.Add(hint); shelfPage.Children.Add(shelfScroll);
        shelfPage.AllowDrop = true;
        shelfPage.DragOver += delegate(object sender, DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; revealUntil = clock.Elapsed.TotalSeconds + 3; };
        shelfPage.Drop += delegate(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null) foreach (string path in paths) if (shelfPaths.Count < 50 && (File.Exists(path) || Directory.Exists(path)) && !shelfPaths.Contains(path, StringComparer.OrdinalIgnoreCase)) shelfPaths.Add(path);
            RenderShelf(); e.Handled = true;
        };
        layers.Children.Add(shelfPage);
        surface.AllowDrop = true;
        surface.DragOver += delegate(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            settingsOpen = false; tabsOpen = true; selectedTab = 6;
            shortcutCollapseAt = double.PositiveInfinity; revealUntil = clock.Elapsed.TotalSeconds + 3;
            e.Effects = DragDropEffects.Copy; e.Handled = true;
        };
        surface.Drop += delegate(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            foreach (string path in paths) if (shelfPaths.Count < 50 && (File.Exists(path) || Directory.Exists(path)) && !shelfPaths.Contains(path, StringComparer.OrdinalIgnoreCase)) shelfPaths.Add(path);
            RenderShelf(); e.Handled = true;
        };
        queueButton = Control("Open now-playing queue", "\uE8FD", OpenQueueBubble);
        queueButton.FontFamily = new FontFamily("Segoe MDL2 Assets"); queueButton.FontSize = 11;
        queueButton.Width = 25; queueButton.Height = 20; queueButton.Background = Brushes.Transparent;
        queueButton.HorizontalAlignment = HorizontalAlignment.Left; queueButton.VerticalAlignment = VerticalAlignment.Top;
        layers.Children.Add(queueButton);
        var microphoneRow = new Grid { Margin = new Thickness(6, 9, 6, 3) };
        microphoneRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        microphoneRow.ColumnDefinitions.Add(new ColumnDefinition());
        microphoneMute = Control("Mute microphone", "\uE720", async delegate { await ToggleMicrophone(); });
        microphoneMute.FontFamily = new FontFamily("Segoe MDL2 Assets"); microphoneMute.Width = 30; microphoneMute.Height = 27;
        microphoneRow.Children.Add(microphoneMute);
        microphoneSlider.Template = CreateTimelineTemplate(true); AutomationProperties.SetName(microphoneSlider, "Microphone input volume");
        microphoneSlider.ValueChanged += async delegate
        {
            if (microphoneUpdating || appClosing) return;
            float value = (float)(microphoneSlider.Value / 100);
            await Task.Run(delegate { lock (microphoneVolume) { if (!appClosing) microphoneVolume.TrySet(value); } });
        };
        Grid.SetColumn(microphoneSlider, 1); microphoneRow.Children.Add(microphoneSlider);
        // Audio controls live in the Media expand/collapse section.
        ((StackPanel)outputPanel.Child).Children.Add(microphoneRow);
        Closed += delegate
        {
            if (clipboardRegistered) RemoveClipboardFormatListener(overlayHandle);
            if (notesBubble != null) notesBubble.Close(); if (queueBubble != null) queueBubble.Close();
            lock (microphoneVolume) microphoneVolume.Dispose();
            clipboardItems.Clear(); shelfPaths.Clear();
        };
        RenderClipboard(); RenderShelf();
        InitializeBatteryIsland();
    }

    private void CaptureClipboardText()
    {
        if (!clipboardEnabled || appClosing) return;
        try
        {
            // Respect standard Windows exclusions used by password managers.
            if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing")) return;
            foreach (string flag in new[] { "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
            {
                object value = Clipboard.GetData(flag);
                var bytes = value as MemoryStream;
                if (bytes != null && bytes.Length >= 4 && BitConverter.ToInt32(bytes.ToArray(), 0) == 0) return;
                if (value is int && (int)value == 0) return;
            }
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText();
            if (String.IsNullOrWhiteSpace(text) || text.Length > 20000) return;
            clipboardItems.Remove(text); clipboardItems.Insert(0, text);
            if (clipboardItems.Count > 30) clipboardItems.RemoveAt(30);
            RenderClipboard();
        }
        catch (ExternalException) { /* Another application temporarily owns the clipboard. */ }
    }

    private void RenderClipboard()
    {
        clipboardRows.Children.Clear();
        if (clipboardItems.Count == 0)
        {
            var empty = Label(12, "#BDC2C9"); empty.Text = clipboardEnabled ? "Nothing copied yet." : "Clipboard access unavailable.";
            empty.TextWrapping = TextWrapping.Wrap; empty.Margin = new Thickness(4, 12, 4, 8); clipboardRows.Children.Add(empty);
        }
        foreach (string text in clipboardItems)
        {
            string entry = text;
            var row = new DockPanel();
            var remove = ToolAction("Remove clipboard entry", "×", delegate { clipboardItems.Remove(entry); RenderClipboard(); }); remove.Width = 27;
            DockPanel.SetDock(remove, Dock.Right); row.Children.Add(remove);
            var copy = ToolAction("Copy clipboard entry", "", delegate { try { Clipboard.SetText(entry); } catch (ExternalException) { } });
            copy.Content = new TextBlock { Text = entry.Replace("\r", " ").Replace("\n", " "), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 235 };
            row.Children.Add(copy); clipboardRows.Children.Add(row);
        }
    }

    private void RenderShelf()
    {
        shelfRows.Children.Clear();
        if (shelfPaths.Count == 0)
        {
            var empty = Label(12, "#BDC2C9"); empty.Text = "Your files stay in their original location.\nThis shelf holds shortcuts until you close WinKnotch."; empty.TextWrapping = TextWrapping.Wrap; empty.Margin = new Thickness(4, 12, 4, 8); shelfRows.Children.Add(empty);
        }
        foreach (string path in shelfPaths)
        {
            string entry = path;
            var row = new DockPanel();
            var remove = ToolAction("Remove " + Path.GetFileName(path) + " from shelf", "×", delegate { shelfPaths.Remove(entry); RenderShelf(); }); remove.Width = 27;
            DockPanel.SetDock(remove, Dock.Right); row.Children.Add(remove);
            var file = ToolAction("Shelf file " + Path.GetFileName(path), "", delegate { });
            file.ToolTip = path;
            file.Content = new TextBlock { Text = Path.GetFileName(path), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 230 };
            file.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { shelfDragStart = e.GetPosition(file); };
            file.PreviewMouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (e.LeftButton != MouseButtonState.Pressed) return;
                Point p = e.GetPosition(file);
                if (Math.Abs(p.X - shelfDragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(p.Y - shelfDragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                if (!File.Exists(entry) && !Directory.Exists(entry)) { file.ToolTip = "This file no longer exists."; return; }
                var data = new DataObject(); var files = new StringCollection(); files.Add(entry); data.SetFileDropList(files);
                shelfDragging = true;
                try { DragDrop.DoDragDrop(file, data, DragDropEffects.Copy | DragDropEffects.Link); }
                finally { shelfDragging = false; revealUntil = clock.Elapsed.TotalSeconds + 2; }
                e.Handled = true;
            };
            row.Children.Add(file); shelfRows.Children.Add(row);
        }
    }

    private Window CreateToolsBubble(string name, UIElement content, out Border frame)
    {
        var body = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
        Window bubble = null;
        var close = ToolAction("Close " + name, "×", delegate { if (bubble != null) bubble.Close(); }); close.Width = 28;
        DockPanel.SetDock(close, Dock.Right); header.Children.Add(close);
        var label = Label(15, "#FFFFFF"); label.Text = name; label.VerticalAlignment = VerticalAlignment.Center; header.Children.Add(label);
        body.Children.Add(header); body.Children.Add(content);
        frame = new Border { CornerRadius = new CornerRadius(22), Padding = new Thickness(16), BorderThickness = new Thickness(1), Child = body };
        bubble = new Window { Title = name, Width = 350, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ShowInTaskbar = false, Owner = this, Content = frame, MaxHeight = 520, ResizeMode = ResizeMode.NoResize };
        header.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { if (!(e.OriginalSource is Button)) try { bubble.DragMove(); } catch (InvalidOperationException) { } };
        Point anchor = PointToScreen(new Point(islandFrame.X, islandFrame.Y + islandFrame.Height));
        bubble.Left = Math.Max(SystemParameters.VirtualScreenLeft, Math.Min(SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 350, anchor.X));
        bubble.Top = Math.Max(SystemParameters.VirtualScreenTop, Math.Min(SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 430, anchor.Y + 10));
        StyleToolsBubble(frame);
        bubble.Loaded += delegate { bubble.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, AnimationDuration(230))); };
        return bubble;
    }

    private void StyleToolsBubble(Border frame)
    {
        if (frame == null) return;
        Color tint = customTheme ? customThemeColor : (lightTheme ? Color.FromRgb(243, 246, 251) : Color.FromRgb(20, 24, 32));
        frame.Background = new SolidColorBrush(Color.FromArgb(245, tint.R, tint.G, tint.B));
        frame.BorderBrush = Brush(lightTheme ? "#B0FFFFFF" : "#607F91AA");
        ApplyClockToolForeground(frame, title.Foreground);
    }

    private void OpenNotesBubble()
    {
        if (notesBubble != null) { notesBubble.Close(); return; }
        notesPage.Visibility = Visibility.Visible; notesPage.Opacity = 1; notesPage.IsHitTestVisible = true; notesPage.Margin = new Thickness(0);
        notesBubble = CreateToolsBubble("Notes", notesPage, out notesBubbleFrame);
        AttachSideIsland(notesBubble, notesBubbleFrame);
        notesBubble.Closed += delegate { SaveNotes(); notesBubble.Content = null; var owner = LogicalTreeHelper.GetParent(notesPage) as Panel; if (owner != null) owner.Children.Remove(notesPage); notesBubble = null; notesBubbleFrame = null; };
        notesBubble.Show(); notesBox.Focus();
    }

    private void OpenQueueBubble()
    {
        if (queueBubble != null) { queueBubble.Close(); return; }
        var content = new StackPanel();
        queueCaption = Label(12, "#BDC2C9"); queueCaption.TextWrapping = TextWrapping.Wrap; content.Children.Add(queueCaption);
        queueRows = new StackPanel(); content.Children.Add(ToolsScroll(queueRows, 190));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        actions.Children.Add(ToolAction("Refresh player queue", "Refresh", async delegate { await RefreshQueueBubble(); }));
        actions.Children.Add(ToolAction("Open current media app", "Open player", delegate { OpenCurrentPlayer(); })); content.Children.Add(actions);
        queueBubble = CreateToolsBubble("Now playing · Queue", content, out queueBubbleFrame);
        queueBubble.Closed += delegate { queueBubble = null; queueBubbleFrame = null; };
        queueBubble.Loaded += async delegate { await RefreshQueueBubble(); };
        queueBubble.Show();
    }

    private void OpenCurrentPlayer()
    {
        if (session == null) return;
        string source = session.SourceAppUserModelId;
        try
        {
            if (source.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0) Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
            else if (IsAppleMusic(source)) Process.Start(new ProcessStartInfo("music:") { UseShellExecute = true });
        }
        catch (Exception error) { Debug.WriteLine(error); }
    }

    private sealed class QueueRow { public string Name; public AutomationElement Element; }
    private async Task RefreshQueueBubble()
    {
        if (queuePending || queueBubble == null) return;
        queuePending = true;
        string source = session == null ? "" : session.SourceAppUserModelId;
        queueCaption.Text = hasMedia ? title.Text + " · " + artist.Text : "Nothing playing";
        queueRows.Children.Clear();
        try
        {
            var rows = await Task.Run(delegate
            {
                var result = new List<QueueRow>();
                string processName = source.IndexOf("Spotify", StringComparison.OrdinalIgnoreCase) >= 0 ? "Spotify" : IsAppleMusic(source) ? "AppleMusic" : "";
                if (processName.Length == 0) return result;
                foreach (var process in Process.GetProcessesByName(processName))
                {
                    if (process.MainWindowHandle == IntPtr.Zero) continue;
                    var root = AutomationElement.FromHandle(process.MainWindowHandle);
                    var lists = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.List));
                    foreach (AutomationElement list in lists)
                    {
                        string label = list.Current.Name ?? "";
                        if (label.IndexOf("queue", StringComparison.OrdinalIgnoreCase) < 0 && label.IndexOf("up next", StringComparison.OrdinalIgnoreCase) < 0 && label.IndexOf("next up", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        var items = list.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
                        foreach (AutomationElement item in items) if (result.Count < 40 && !String.IsNullOrWhiteSpace(item.Current.Name)) result.Add(new QueueRow { Name = item.Current.Name, Element = item });
                    }
                }
                return result;
            });
            if (queueBubble == null || session == null || session.SourceAppUserModelId != source) return;
            if (rows.Count == 0)
            {
                var message = Label(12, "#BDC2C9"); message.Text = "This player isn't exposing its queue. Open the queue in your player, then Refresh. Windows media sessions do not provide upcoming tracks."; message.TextWrapping = TextWrapping.Wrap; message.Margin = new Thickness(3, 14, 3, 0); queueRows.Children.Add(message);
            }
            foreach (var row in rows)
            {
                var entry = row;
                var item = ToolAction("Play queued item " + entry.Name, "", async delegate
                {
                    bool invoked = await Task.Run(delegate { try { object pattern; if (entry.Element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) { ((InvokePattern)pattern).Invoke(); return true; } } catch (Exception error) { Debug.WriteLine(error); } return false; });
                    if (!invoked && queueBubble != null) queueCaption.Text = "This player doesn't expose playback for that queue item. Use Open player.";
                });
                item.Content = new TextBlock { Text = entry.Name, MaxWidth = 275, TextTrimming = TextTrimming.CharacterEllipsis }; queueRows.Children.Add(item);
            }
        }
        catch (Exception error) { Debug.WriteLine(error); if (queueBubble != null) queueCaption.Text = "Queue unavailable. Open your player's queue and try Refresh."; }
        finally { queuePending = false; }
    }

    private async void RefreshVisibleQueue() { await RefreshQueueBubble(); }

    private async Task ToggleMicrophone()
    {
        await Task.Run(delegate { lock (microphoneVolume) { if (!appClosing) microphoneVolume.TryToggleMute(); } });
        nextMicrophoneCheck = 0;
    }

    private async void RefreshMicrophone()
    {
        if (microphonePending || appClosing) return;
        microphonePending = true;
        float level = 0; bool muted = false;
        try
        {
            bool ok = await Task.Run(delegate { lock (microphoneVolume) { return !appClosing && microphoneVolume.TryRead(out level, out muted); } });
            if (appClosing) return;
            microphoneUpdating = true;
            if (!microphoneSlider.IsMouseCaptureWithin) microphoneSlider.Value = level * 100;
            microphoneSlider.IsEnabled = microphoneMute.IsEnabled = ok;
            microphoneMute.Content = muted ? "\uE74F" : "\uE720";
            microphoneMute.ToolTip = !ok ? "No microphone available" : muted ? "Microphone muted · click to unmute" : "Microphone live · click to mute";
        }
        catch (Exception error) { Debug.WriteLine(error); }
        finally { microphoneUpdating = false; microphonePending = false; }
    }

    private void OpenFocus()
    {
        if (alarmRinging) return;
        if (clockToolIndex == 4) { PrepareClockTool(0); return; }
        PrepareClockTool(4);
        focusDisplay.Foreground = focusStatus.Foreground = title.Foreground;
        clockTool.Children.Add(focusDisplay); clockTool.Children.Add(focusStatus);
        var presets = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (int minutes in new[] { 15, 25, 50 })
        {
            int preset = minutes;
            var button = ToolAction("Focus for " + minutes + " minutes", minutes + " min", delegate { focusRunning = false; focusBreak = false; focusWorkMinutes = preset; focusRemaining = preset * 60; UpdateFocusDisplay(); });
            button.Width = 65; presets.Children.Add(button);
        }
        clockTool.Children.Add(presets);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        actions.Children.Add(ToolAction("Start or pause focus", "▶ / ⏸", delegate { focusRunning = !focusRunning; focusLastTick = clock.Elapsed.TotalSeconds; UpdateFocusDisplay(); }));
        actions.Children.Add(ToolAction("Reset focus", "Reset", delegate { focusRunning = false; focusBreak = false; focusRemaining = focusWorkMinutes * 60; UpdateFocusDisplay(); }));
        clockTool.Children.Add(actions); UpdateFocusDisplay();
    }

    private void UpdateFocusDisplay()
    {
        focusDisplay.Text = FormatCountdown(focusRemaining);
        focusStatus.Text = (focusBreak ? "Break · " : "Focus · ") + (focusRunning ? "Running" : "Paused") + " · 5-minute break after each session";
    }

    private void TickTools(double now, int page)
    {
        if (draggingIsland && HasSideIslands) ReturnSideIslands();
        if (page == 5 || page == 6) MeasureAdaptiveTools(page);
        if (focusRunning)
        {
            focusRemaining = Math.Max(0, focusRemaining - Math.Max(0, now - focusLastTick));
            if (focusRemaining <= 0)
            {
                focusBreak = !focusBreak; focusRemaining = (focusBreak ? 5 : focusWorkMinutes) * 60; focusRunning = false;
                focusStatus.Text = focusBreak ? "Focus finished. Start your break." : "Break finished. Ready to focus.";
                System.Media.SystemSounds.Asterisk.Play(); revealUntil = now + 10;
            }
        }
        focusLastTick = now;
        if (clockToolIndex == 4) UpdateFocusDisplay();
        clipboardPage.Visibility = page == 5 ? Visibility.Visible : Visibility.Hidden;
        shelfPage.Visibility = page == 6 ? Visibility.Visible : Visibility.Hidden;
        clipboardPage.Opacity = shelfPage.Opacity = expanded.Opacity;
        clipboardPage.IsHitTestVisible = shelfPage.IsHitTestVisible = progress >= .76;
        if (queueButton != null)
        {
            queueButton.Visibility = page == 0 && hasMedia && progress > .8 ? Visibility.Visible : Visibility.Hidden;
            queueButton.Margin = new Thickness(artwork.Margin.Left + (artwork.Width - queueButton.Width) / 2, artwork.Margin.Top + artwork.Height + 3, 0, 0);
            queueButton.Foreground = title.Foreground;
        }
        if (outputsExpanded && page == 0 && now >= nextMicrophoneCheck) { nextMicrophoneCheck = now + 1; RefreshMicrophone(); }
        if (queueBubble != null && now >= nextQueueCheck) { nextQueueCheck = now + 5; RefreshVisibleQueue(); }
    }

    private void MeasureAdaptiveTools(int page)
    {
        bool clipboard = page == 5;
        var rows = clipboard ? clipboardRows : shelfRows;
        var scroll = clipboard ? clipboardScroll : shelfScroll;
        var content = clipboard ? clipboardPage : shelfPage;
        if (scroll == null) return;
        int count = clipboard ? clipboardItems.Count : shelfPaths.Count;
        double width = count == 0 ? (clipboard ? 300 : 270) : 350;
        rows.Measure(new Size(width - 38, Double.PositiveInfinity));
        double height = Math.Min(clipboard ? 180 : 170, rows.DesiredSize.Height);
        if (Math.Abs(scroll.Height - height) > .5) scroll.Height = height;
        content.Measure(new Size(width, Double.PositiveInfinity));
        double desiredHeight = Math.Max(145, content.DesiredSize.Height + 8);
        if (clipboard) { clipboardDesiredWidth = width; clipboardDesiredHeight = desiredHeight; }
        else { shelfDesiredWidth = width; shelfDesiredHeight = desiredHeight; }
    }
}
