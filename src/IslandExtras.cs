using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

internal sealed partial class PlayerWindow
{
    private readonly StackPanel downloadsPage = new StackPanel { Margin = new Thickness(19, 17, 19, 44) };
    private readonly StackPanel notesPage = new StackPanel { Margin = new Thickness(19, 17, 19, 44) };
    private readonly StackPanel downloadRows = new StackPanel();
    private readonly TextBlock downloadsStatus = Label(11, "#BDC2C9");
    private readonly TextBox notesBox = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        Height = 210, MaxLength = 200000, Padding = new Thickness(12), FontSize = 13, BorderThickness = new Thickness(1), FontFamily = new FontFamily("Segoe UI") };
    private readonly TextBlock notesStatus = Label(11, "#BDC2C9");
    private Button outputToggle;
    private readonly Border outputPanel = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Height = 0, ClipToBounds = true, Visibility = Visibility.Collapsed };
    private readonly StackPanel outputRows = new StackPanel();
    private readonly ScrollViewer outputScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    private readonly List<OutputDevice> availableOutputs = new List<OutputDevice>();
    private bool outputsExpanded, outputSwitching;
    private double outputPanelVelocity, lastOutputAnimation;
    private readonly TextBlock outputStatus = Label(10, "#BDC2C9");
    private readonly StackPanel mediaTimer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
    private Button mediaTimerButton, mediaTimerDismiss;
    private DispatcherTimer notesSaveTimer;
    private bool notesLoading, notesDirty, downloadsLoading, outputsLoading;
    private double nextDownloadRefresh, nextOutputRefresh;
    private string downloadsSignature;
    private double downloadsDesiredHeight = 180;
    private ScrollViewer downloadScroll;
    private string outputSignature;
    private readonly Dictionary<string, BitmapSource> downloadIcons = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
    private readonly List<SettingsCard> layoutCards = new List<SettingsCard>();
    private readonly List<StackPanel> layoutLists = new List<StackPanel>();
    private readonly List<SavedIslandLayout> savedLayouts = new List<SavedIslandLayout>();
    private readonly Dictionary<string, HashSet<string>> appFolders = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
    private readonly ComboBox folderChoice = new ComboBox { Height = 27, Margin = new Thickness(0, 5, 0, 0) };
    private readonly StackPanel folderEditor = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
    private readonly StackPanel folderDockRows = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 16, 0, 16) };
    private string currentFolder = "";
    private bool syncingFolders;
    private bool foldersDirty;
    private static readonly string ExtrasDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinKnotch");
    private string notesFile = Path.Combine(ExtrasDirectory, "notes.txt");

    private UIElement BuildSpeakerControl()
    {
        var column = new StackPanel { Width = 26, Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        speakerIcon.Width = 26; speakerIcon.TextAlignment = TextAlignment.Center; speakerIcon.HorizontalAlignment = HorizontalAlignment.Center;
        speakerIcon.Height = 18; speakerIcon.VerticalAlignment = VerticalAlignment.Center;
        column.Children.Add(speakerIcon);
        outputToggle = Control("Choose audio output", "\uE70D", delegate
        {
            outputsExpanded = !outputsExpanded;
            if (outputsExpanded) { RefreshOutputs(); RenderOutputs(); }
        });
        outputToggle.Width = 94; outputToggle.Height = 28; outputToggle.HorizontalAlignment = HorizontalAlignment.Center;
        outputToggle.FontFamily = new FontFamily("Segoe UI"); outputToggle.FontSize = 10;
        outputToggle.Content = new TextBlock { Text = "expand\n⌄", TextAlignment = TextAlignment.Center, LineHeight = 11, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        outputToggle.VerticalAlignment = VerticalAlignment.Bottom;
        outputToggle.Margin = new Thickness(0, 0, 0, 9); outputToggle.Background = Brushes.Transparent;
        outputToggle.Visibility = Visibility.Hidden;
        return column;
    }

    private void RenderOutputs()
    {
        outputRows.Children.Clear();
        outputScroll.Height = Math.Min(126, Math.Max(36, availableOutputs.Count * 36));
        if (availableOutputs.Count == 0)
            outputRows.Children.Add(new TextBlock { Text = outputsLoading ? "Finding audio outputs…" : "No audio outputs found", FontSize = 11, Foreground = title.Foreground, Margin = new Thickness(5, 8, 5, 8) });
        foreach (var item in availableOutputs)
        {
            var device = item;
            var button = Control("Use " + device.Name, "", delegate { SwitchOutput(device); });
            button.Width = Double.NaN; button.Height = 30; button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(2, 3, 2, 3); button.FontFamily = new FontFamily("Segoe UI"); button.FontSize = 11;
            button.Foreground = title.Foreground; button.IsEnabled = !outputSwitching;
            button.Background = device.IsDefault ? Brush(lightTheme ? "#160F172A" : "#22FFFFFF") : Brushes.Transparent;
            var content = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            var icon = new TextBlock { Text = device.Name.IndexOf("head", StringComparison.OrdinalIgnoreCase) >= 0 ? "\uE7F6" : "\uE767", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            var label = new TextBlock { Text = device.Name, MaxWidth = IsSideDock ? 100 : Math.Max(110, measuredMediaWidth - 105), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var check = new TextBlock { Text = device.IsDefault ? "\uE73E" : "", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(label, 1); Grid.SetColumn(check, 2); content.Children.Add(icon); content.Children.Add(label); content.Children.Add(check);
            button.Content = content; button.ToolTip = device.Name; outputRows.Children.Add(button);
        }
    }

    private async void SwitchOutput(OutputDevice selected)
    {
        if (outputSwitching) return;
        if (selected.IsDefault) return;
        outputSwitching = true; RenderOutputs();
        try
        {
            await Task.Run(delegate { AudioOutputs.SetDefault(selected.Id); });
            if (appClosing) return;
            outputStatus.Text = ""; nextOutputRefresh = clock.Elapsed.TotalSeconds + 2;
            revealUntil = Math.Max(revealUntil, clock.Elapsed.TotalSeconds + 3);
            RefreshVolume(); RefreshOutputs();
        }
        catch (Exception error) { Debug.WriteLine(error); outputStatus.Text = "Couldn't switch output. Try again."; }
        finally { outputSwitching = false; if (!appClosing) RenderOutputs(); }
    }

    private static ControlTemplate SoftTextBoxTemplate()
    {
        const string markup = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
<Border CornerRadius='10' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
<ScrollViewer x:Name='PART_ContentHost' Background='Transparent'/></Border></ControlTemplate>";
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(markup);
    }

    private static ControlTemplate SoftComboBoxTemplate()
    {
        const string markup = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
<Grid><ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'>
<ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border CornerRadius='8' Background='Transparent'/></ControlTemplate></ToggleButton.Template></ToggleButton>
<Border CornerRadius='8' Background='{TemplateBinding Background}' IsHitTestVisible='False'/>
<ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='10,0,28,0' VerticalAlignment='Center' IsHitTestVisible='False'/>
<TextBlock Text='⌄' FontSize='11' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,10,0' IsHitTestVisible='False'/>
<Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
<Border CornerRadius='10' Background='{DynamicResource ExtrasPopupBrush}' Padding='5' MinWidth='{TemplateBinding ActualWidth}' Margin='0,4,0,0'>
<ScrollViewer MaxHeight='180' CanContentScroll='False'><StackPanel IsItemsHost='True'/></ScrollViewer></Border></Popup></Grid></ControlTemplate>";
        return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(markup);
    }

    private void InitializeExtras(Grid layers)
    {
        var downloadsHeader = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 42, 0) };
        var openFolder = ClockToolButton("Open Downloads folder", "\uE8B7", delegate { OpenFileOrFolder(DownloadsDirectory()); });
        openFolder.Width = 28; openFolder.Height = 28; openFolder.FontFamily = new FontFamily("Segoe MDL2 Assets");
        DockPanel.SetDock(openFolder, Dock.Right); downloadsHeader.Children.Add(openFolder);
        var downloadHeading = Label(16, "#FFFFFF"); downloadHeading.FontWeight = FontWeights.SemiBold; downloadHeading.Text = "Downloads"; downloadsHeader.Children.Add(downloadHeading);
        downloadsPage.Children.Add(downloadsHeader);
        downloadsStatus.Margin = new Thickness(0, 6, 0, 8); downloadsStatus.Text = "Your recent downloads";
        downloadsPage.Children.Add(downloadsStatus);
        downloadScroll = new ScrollViewer { Height = 54, Content = downloadRows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        downloadScroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = CreateGlassScrollBarStyle();
        EnableSmoothScrolling(downloadScroll); downloadsPage.Children.Add(downloadScroll); layers.Children.Add(downloadsPage);
        var notesHeading = Label(16, "#FFFFFF"); notesHeading.FontWeight = FontWeights.SemiBold; notesHeading.Text = "Quick notes"; notesHeading.Margin = new Thickness(0, 0, 0, 10);
        notesPage.Children.Add(notesHeading); notesPage.Children.Add(notesBox);
        AutomationProperties.SetName(notesBox, "Quick notes");
        notesStatus.Margin = new Thickness(0, 7, 0, 0); notesStatus.Text = "Saved locally"; notesPage.Children.Add(notesStatus);
        notesSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        notesSaveTimer.Tick += delegate { notesSaveTimer.Stop(); SaveNotes(); };
        notesBox.TextChanged += delegate { if (notesLoading) return; notesDirty = true; notesStatus.Text = "Saving…"; notesSaveTimer.Stop(); notesSaveTimer.Start(); };
        outputScroll.Content = outputRows;
        outputScroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = CreateGlassScrollBarStyle();
        EnableSmoothScrolling(outputScroll);
        var outputBody = new StackPanel { Margin = new Thickness(8) };
        var outputHeading = Label(10, "#BDC2C9"); outputHeading.Text = "Audio output"; outputHeading.Margin = new Thickness(5, 0, 0, 4);
        outputBody.Children.Add(outputHeading); outputBody.Children.Add(outputScroll);
        outputStatus.Margin = new Thickness(5, 4, 5, 0); outputStatus.TextWrapping = TextWrapping.Wrap; outputStatus.Visibility = Visibility.Collapsed;
        outputBody.Children.Add(outputStatus); outputPanel.Child = outputBody;
        expanded.Children.Add(outputPanel);
        layers.Children.Add(outputToggle);
        mediaTimerButton = Control("Open active timer", "", delegate { settingsOpen = false; tabsOpen = true; SelectTab(1); if (alarmRinging && ringingWakeUp) OpenWakeUp(); else OpenAlarm(); });
        mediaTimerButton.Width = 170; mediaTimerButton.Height = 24; mediaTimerButton.FontSize = 11; mediaTimerButton.Background = Brushes.Transparent;
        mediaTimerDismiss = Control("Dismiss alarm", "Dismiss", DismissAlarm); mediaTimerDismiss.Width = 62; mediaTimerDismiss.Height = 24; mediaTimerDismiss.FontSize = 11;
        mediaTimer.Children.Add(mediaTimerButton); mediaTimer.Children.Add(mediaTimerDismiss); mediaTimer.Visibility = Visibility.Collapsed;
        expanded.Children.Add(mediaTimer); InitializeTools(layers);
    }

    private void LoadExtras()
    {
        try
        {
            notesLoading = true;
            string path = notesFile;
            if (File.Exists(path)) notesBox.Text = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (Exception error) { Debug.WriteLine(error); notesStatus.Text = "Couldn't load notes"; }
        finally { notesLoading = false; }
        try { LoadFolders(); SyncFolders(); LoadLayouts(); RenderLayoutLists(); }
        catch (Exception error) { Debug.WriteLine(error); }
    }

    private void SaveNotes()
    {
        if (notesSaveTimer != null) notesSaveTimer.Stop();
        if (!notesDirty) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(notesFile));
            string path = notesFile, temporary = path + ".tmp";
            File.WriteAllText(temporary, notesBox.Text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
            notesDirty = false; notesStatus.Text = "Saved locally";
        }
        catch (Exception error) { Debug.WriteLine(error); notesStatus.Text = "Couldn't save. Your note is still here."; }
    }

    private void TickExtras(double now, int page)
    {
        double delta = Math.Max(0, Math.Min(.05, now - lastOutputAnimation)) * animationSpeed;
        lastOutputAnimation = now;
        if (notesBubble != null) notesBox.Height = Clamp((Math.Max(1, notesBox.LineCount) + 1) * 19 + 24, 120, 210);
        if (page != 0 || draggingIsland || progress < .03) outputsExpanded = false;
        double outputHeight = outputsExpanded ? 76 + Math.Min(126, Math.Max(36, availableOutputs.Count * 36)) + (String.IsNullOrEmpty(outputStatus.Text) ? 0 : 20) : 0;
        outputPanel.Height = SpringToward(outputPanel.Height, outputHeight, ref outputPanelVelocity, 22, delta);
        outputPanel.Visibility = outputPanel.Height > .2 ? Visibility.Visible : Visibility.Collapsed;
        outputPanel.Opacity = Math.Min(1, outputPanel.Height / 32);
        outputPanel.Margin = new Thickness(0, outputPanel.Height > .2 ? 8 : 0, 0, 0);
        if (outputToggle != null)
        {
            ((TextBlock)outputToggle.Content).Text = outputsExpanded ? "⌃\ncollapse" : "expand\n⌄";
            outputToggle.Visibility = page == 0 && progress > .7 ? Visibility.Visible : Visibility.Hidden;
        }
        if (page == 4 && progress > .5 && now >= nextDownloadRefresh) { nextDownloadRefresh = now + 2; RefreshDownloads(); }
        if (page == 0 && progress > .5 && now >= nextOutputRefresh) { nextOutputRefresh = now + 5; RefreshOutputs(); }
        bool timerVisible = alarmAt.HasValue || alarmRinging;
        mediaTimer.Visibility = timerVisible ? Visibility.Visible : Visibility.Collapsed;
        if (timerVisible)
        {
            mediaTimerButton.Width = IsSideDock ? (alarmRinging ? 92 : 156) : 170;
            mediaTimerButton.Content = alarmRinging ? (ringingWakeUp ? "Wake-up alarm" : "Timer finished")
                : "Timer · " + FormatCountdown(Math.Max(0, (alarmAt.Value - DateTime.Now).TotalSeconds));
            mediaTimerDismiss.Visibility = alarmRinging ? Visibility.Visible : Visibility.Collapsed;
        }
        outputStatus.Visibility = String.IsNullOrEmpty(outputStatus.Text) ? Visibility.Collapsed : Visibility.Visible; TickTools(now, page);
    }

    private static string FormatCountdown(double seconds)
    {
        var value = TimeSpan.FromSeconds(Math.Ceiling(seconds));
        return value.TotalHours >= 1 ? value.ToString(@"hh\:mm\:ss") : value.ToString(@"mm\:ss");
    }

    private void LayoutExtraPages(int page, double opacity)
    {
        downloadsPage.Visibility = page == 4 ? Visibility.Visible : Visibility.Hidden;

        downloadsPage.Opacity = clipboardPage.Opacity = shelfPage.Opacity = opacity;
        downloadsPage.IsHitTestVisible = progress >= .76;
    }

    private void ApplyExtrasAppearance(Brush primary, Brush secondary)
    {
        ApplyClockToolForeground(downloadsPage, primary); ApplyClockToolForeground(notesPage, primary); ApplyClockToolForeground(clipboardPage, primary); ApplyClockToolForeground(shelfPage, primary); StyleToolsBubble(notesBubbleFrame); StyleToolsBubble(queueBubbleFrame); StyleToolsBubble(batteryBubbleFrame);
        downloadsStatus.Foreground = notesStatus.Foreground = outputStatus.Foreground = secondary;
        notesBox.Foreground = notesBox.CaretBrush = primary;
        notesBox.Background = Brush(lightTheme ? "#70FFFFFF" : "#50282C34"); notesBox.BorderBrush = Brush(lightTheme ? "#30808080" : "#408F9CAB");
        folderChoice.Foreground = primary;
        folderChoice.Background = Brush(lightTheme ? "#120F172A" : "#14FFFFFF");
        outputPanel.Background = Brush(lightTheme ? "#100F172A" : "#10FFFFFF");
        outputPanel.BorderBrush = Brush(lightTheme ? "#180F172A" : "#22FFFFFF");
        ApplyClockToolForeground(outputPanel, primary);
        if (outputToggle != null) outputToggle.Foreground = primary;
        ApplyClockToolForeground(folderEditor, primary);
        StyleExtraInputs(folderEditor, primary); StyleExtraInputs(notesPage, primary);
        StyleExtraInputs(folderChoice, primary);
        foreach (var card in layoutCards) { StyleSettingsCard(card); ApplyClockToolForeground(card.Body, primary); StyleExtraInputs(card.Body, primary); }
        if (mediaTimerButton != null) { mediaTimerButton.Foreground = primary; mediaTimerDismiss.Foreground = primary; }
        foreach (Control button in folderDockRows.Children) button.Foreground = primary;
    }

    private void StyleExtraInputs(DependencyObject node, Brush ink)
    {
        var input = node as TextBox;
        if (input != null)
        {
            input.Foreground = input.CaretBrush = ink;
            input.Background = Brush(lightTheme ? "#100F172A" : "#12FFFFFF");
            input.Template = SoftTextBoxTemplate();
            input.BorderBrush = Brush(lightTheme ? "#409199A8" : "#608F9CAB");
        }
        var choice = node as ComboBox;
        if (choice != null)
        {
            choice.Foreground = ink;
            choice.Background = Brush(lightTheme ? "#100F172A" : "#12FFFFFF");
            choice.Template = SoftComboBoxTemplate();
            choice.Resources["ExtrasPopupBrush"] = Brush(lightTheme ? "#FFF2F3F5" : "#FF1D2026");
            choice.Resources["ExtrasHoverBrush"] = Brush(lightTheme ? "#180F172A" : "#20FFFFFF");
            choice.Resources[SystemColors.WindowBrushKey] = choice.Background;
            choice.Resources[SystemColors.WindowTextBrushKey] = ink;
            var style = new Style(typeof(ComboBoxItem));
            style.Setters.Add(new Setter(System.Windows.Controls.Control.ForegroundProperty, ink));
            style.Setters.Add(new Setter(System.Windows.Controls.Control.BackgroundProperty, choice.Background));
            choice.ItemContainerStyle = style;
        }
        foreach (object child in LogicalTreeHelper.GetChildren(node))
        {
            var dependency = child as DependencyObject;
            if (dependency != null) StyleExtraInputs(dependency, ink);
        }
    }

    private sealed class DownloadItem
    {
        public string Path, Name; public long Size; public DateTime Modified; public bool Partial; public BitmapSource Icon;
    }

    private static List<DownloadItem> ReadDownloads(string directory)
    {
        var result = new List<DownloadItem>();
        if (!Directory.Exists(directory)) return result;
        foreach (string path in Directory.EnumerateFiles(directory))
        {
            try
            {
                var file = new FileInfo(path);
                if ((file.Attributes & FileAttributes.Hidden) != 0 || file.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                string extension = file.Extension.ToLowerInvariant();
                result.Add(new DownloadItem { Path = path, Name = file.Name, Size = file.Length, Modified = file.LastWriteTimeUtc,
                    Partial = extension == ".crdownload" || extension == ".part" || extension == ".download" || extension == ".opdownload" || extension == ".tmp" });
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        result.Sort((a, b) => b.Modified.CompareTo(a.Modified));
        if (result.Count > 30) result.RemoveRange(30, result.Count - 30);
        return result;
    }

    private static string DownloadsDirectory()
    {
        IntPtr path;
        Guid folder = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(ref folder, 0, IntPtr.Zero, out path) >= 0)
        {
            try { return Marshal.PtrToStringUni(path); } finally { Marshal.FreeCoTaskMem(path); }
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    private async void RefreshDownloads()
    {
        if (downloadsLoading || appClosing) return;
        downloadsLoading = true;
        try
        {
            string directory = DownloadsDirectory();
            var files = await Task.Run(delegate
            {
                var entries = ReadDownloads(directory);
                foreach (var entry in entries)
                {
                    string extension = Path.GetExtension(entry.Path);
                    string key = extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) || extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ? entry.Path : extension;
                    BitmapSource icon;
                    if (!downloadIcons.TryGetValue(key, out icon)) { icon = ReadAppIcon(entry.Path); downloadIcons[key] = icon; }
                    entry.Icon = icon;
                }
                return entries;
            });
            if (appClosing) return;
            var signature = new StringBuilder(); foreach (var file in files) signature.Append(file.Path).Append('|').Append(file.Size).Append('|').Append(file.Modified.Ticks).Append('\n');
            if (signature.ToString() == downloadsSignature) return;
            downloadsSignature = signature.ToString(); downloadRows.Children.Clear();
            downloadScroll.Height = Math.Min(210, Math.Max(40, files.Count * 54));
            downloadsDesiredHeight = 117 + downloadScroll.Height;
            downloadsStatus.Text = files.Count == 0 ? "Your downloads will appear here" : files.Count + " recent files";
            downloadsStatus.TextTrimming = TextTrimming.CharacterEllipsis; downloadsStatus.ToolTip = directory;
            foreach (var file in files)
            {
                var row = new DockPanel { Margin = new Thickness(1, 3, 1, 6) };
                var reveal = Control("Show " + file.Name + " in folder", "\uE8B7", delegate { RevealFile(file.Path); });
                reveal.Width = 28; reveal.Height = 34; reveal.Background = Brushes.Transparent; reveal.Margin = new Thickness(6, 4, 2, 4); reveal.FontSize = 13; reveal.FontFamily = new FontFamily("Segoe MDL2 Assets"); DockPanel.SetDock(reveal, Dock.Right); row.Children.Add(reveal);
                var open = Control("Open " + file.Name, "", delegate { OpenFileOrFolder(file.Path); });
                open.Background = Brush(lightTheme ? "#0E0F172A" : "#0CFFFFFF"); open.FontFamily = new FontFamily("Segoe UI"); open.Width = 235; open.Height = file.Partial ? 58 : 45; open.FontSize = 12; open.Margin = new Thickness(0, 0, 5, 0); open.IsEnabled = !file.Partial;
                var detail = new StackPanel();
                detail.Children.Add(new TextBlock { Text = file.Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 183, ToolTip = file.Name });
                detail.Children.Add(new TextBlock { Text = (file.Partial ? "Downloading · " : "") + FileSize(file.Size) + (file.Partial ? " received" : ""), FontSize = 10, Opacity = .75 });
                if (file.Partial) detail.Children.Add(new ProgressBar { IsIndeterminate = true, Height = 2, Foreground = title.Foreground, Background = Brush(lightTheme ? "#18000000" : "#20FFFFFF"), BorderThickness = new Thickness(0), Margin = new Thickness(0, 5, 0, 0), Width = 180 });
                var content = new DockPanel();
                content.Children.Add(new Image { Source = file.Icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 7, 0) });
                content.Children.Add(detail);
                open.Content = content; open.Foreground = reveal.Foreground = title.Foreground; row.Children.Add(open); downloadRows.Children.Add(row);
            }
        }
        catch (Exception error) { Debug.WriteLine(error); downloadsStatus.Text = "Couldn't read Downloads. Open the folder to check access."; }
        finally { downloadsLoading = false; }
    }

    private static string FileSize(long size)
    {
        return size >= 1073741824 ? (size / 1073741824.0).ToString("0.0") + " GB" : size >= 1048576 ? (size / 1048576.0).ToString("0.0") + " MB"
            : size >= 1024 ? (size / 1024.0).ToString("0") + " KB" : size + " B";
    }

    private void OpenFileOrFolder(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception error) { Debug.WriteLine(error); downloadsStatus.Text = "Couldn't open this file. It may have moved."; }
    }
    private void RevealFile(string path)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true }); }
        catch (Exception error) { Debug.WriteLine(error); downloadsStatus.Text = "Couldn't show this file. It may have moved."; }
    }

    private void InitializeFolders()
    {
        AutomationProperties.SetName(folderChoice, "App folder");
        folderChoice.SelectionChanged += delegate { if (syncingFolders) return; currentFolder = folderChoice.SelectedIndex > 0 ? folderChoice.SelectedItem as string ?? "" : ""; RenderApps(); };
        appsPage.Children.Add(folderChoice); appsPage.Children.Add(folderEditor);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var name = new TextBox { Width = 140, Height = 27, ToolTip = "New folder name", VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 40 };
        AutomationProperties.SetName(name, "New app folder name"); row.Children.Add(name);
        var create = Control("Create app folder", "+ Folder", delegate
        {
            string text = name.Text.Trim(); if (text.Length == 0 || text.Equals("Home", StringComparison.OrdinalIgnoreCase)) return;
            if (!appFolders.ContainsKey(text)) { appFolders.Add(text, new HashSet<string>(StringComparer.OrdinalIgnoreCase)); foldersDirty = true; }
            currentFolder = text; name.Clear(); SyncFolders(); SaveSettings(); RenderApps();
        });
        create.FontSize = 11; create.Width = 76; create.Height = 27; row.Children.Add(create);
        var delete = Control("Remove selected app folder (keeps apps)", "×", delegate
        {
            if (currentFolder.Length == 0) return; appFolders.Remove(currentFolder); foldersDirty = true; currentFolder = ""; SyncFolders(); SaveSettings(); RenderApps();
        });
        delete.Width = 28; delete.Height = 27; row.Children.Add(delete); folderEditor.Children.Add(row);
        folderEditor.Children.Add(new TextBlock { Text = "Select a folder above, then choose its apps below.", FontSize = 10, Margin = new Thickness(0, 5, 0, 0), TextWrapping = TextWrapping.Wrap });
    }

    private void SyncFolders()
    {
        syncingFolders = true; folderChoice.Items.Clear(); folderChoice.Items.Add("Home");
        foreach (var name in appFolders.Keys) folderChoice.Items.Add(name);
        folderChoice.SelectedItem = currentFolder.Length == 0 ? "Home" : currentFolder;
        if (folderChoice.SelectedIndex < 0) { currentFolder = ""; folderChoice.SelectedIndex = 0; }
        syncingFolders = false;
        folderChoice.Visibility = appFolders.Count > 0 || editingApps ? Visibility.Visible : Visibility.Collapsed;
    }
    private bool AppInCurrentFolder(string target)
    {
        if (currentFolder.Length > 0) return appFolders.ContainsKey(currentFolder) && appFolders[currentFolder].Contains(target);
        foreach (var members in appFolders.Values) if (members.Contains(target)) return false;
        return true;
    }

    private void AddFolderMembership(AppEntry entry, CheckBox selection)
    {
        if (currentFolder.Length == 0 || !appFolders.ContainsKey(currentFolder)) return;
        var member = new CheckBox { Content = "In " + currentFolder, IsChecked = appFolders[currentFolder].Contains(entry.Target), Width = 250, Margin = new Thickness(18, 0, 5, 7), Foreground = title.Foreground };
        member.Click += delegate
        {
            HashSet<string> members;
            if (!appFolders.TryGetValue(currentFolder, out members)) return;
            if (member.IsChecked == true) { members.Add(entry.Target); selectedApps.Add(entry.Target); selection.IsChecked = true; }
            else members.Remove(entry.Target);
            foldersDirty = true;
            SaveSettings();
        };
        // Keep an app and its folder toggle together in the wrapping settings list.
        appRows.Children.Remove(selection);
        var group = new StackPanel { Width = 280 }; group.Children.Add(selection); group.Children.Add(member); appRows.Children.Add(group);
    }

    private int RenderFolderTiles(bool dock, string query)
    {
        folderChoice.Visibility = appFolders.Count > 0 || editingApps ? Visibility.Visible : Visibility.Collapsed;
        folderDockRows.Children.Clear(); folderDockRows.Visibility = Visibility.Collapsed;
        if (editingApps || currentFolder.Length > 0) return 0;
        int count = 0;
        foreach (string folder in appFolders.Keys)
        {
            if (folder.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
            string captured = folder;
            var button = Control("Open folder " + folder, "", delegate { currentFolder = captured; SyncFolders(); RenderApps(); });
            button.Width = dock ? 52 : appsGrid ? 76 : 245; button.Height = dock ? (showAppTitles ? 65 : 45) : appsGrid ? (showAppTitles ? 76 : 54) : 42;
            button.Margin = new Thickness(dock ? 9 : 4, 3, dock ? 9 : 4, 3);
            button.Foreground = title.Foreground;
            var content = new StackPanel { Orientation = dock || appsGrid ? Orientation.Vertical : Orientation.Horizontal };
            content.Children.Add(FolderArtwork(folder));
            if (showAppTitles) content.Children.Add(new TextBlock { Text = folder, FontSize = 10, MaxWidth = dock ? 48 : 65, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center });
            button.Content = content; button.ToolTip = folder;
            if (dock) { button.Background = Brushes.Transparent; folderDockRows.Children.Add(button); }
            else appRows.Children.Add(button);
            count++;
        }
        folderDockRows.Visibility = dock && count > 0 ? Visibility.Visible : Visibility.Collapsed;
        return count;
    }

    private FrameworkElement FolderArtwork(string folder)
    {
        var surface = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(8), Padding = new Thickness(5),
            Background = Brush(lightTheme ? "#180F172A" : "#20FFFFFF"), HorizontalAlignment = HorizontalAlignment.Center };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition()); grid.RowDefinitions.Add(new RowDefinition());
        int count = 0; HashSet<string> members;
        if (appFolders.TryGetValue(folder, out members)) foreach (var entry in OrderedApps())
        {
            if (!members.Contains(entry.Target) || !selectedApps.Contains(entry.Target)) continue;
            var icon = new Image { Width = 9, Height = 9, Stretch = Stretch.Uniform };
            icon.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("Icon") { Source = entry });
            Grid.SetRow(icon, count / 2); Grid.SetColumn(icon, count % 2); grid.Children.Add(icon);
            QueueAppIcon(entry);
            if (++count == 4) break;
        }
        if (count == 0) surface.Child = new TextBlock { Text = "\uE8B7", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 20, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        else surface.Child = grid;
        return surface;
    }

    private void LoadFolders()
    {
        appFolders.Clear();
        try
        {
            using (var root = Registry.CurrentUser.OpenSubKey(SettingsKey + "\\AppFolders"))
            {
                if (root == null) return;
                foreach (string id in root.GetSubKeyNames()) using (var key = root.OpenSubKey(id))
                {
                    string name = key.GetValue("Name", "") as string;
                    if (!String.IsNullOrWhiteSpace(name)) appFolders[name] = new HashSet<string>(key.GetValue("Apps", new string[0]) as string[] ?? new string[0], StringComparer.OrdinalIgnoreCase);
                }
            }
        }
        catch (Exception error) { Debug.WriteLine(error); }
    }
    private void SaveFolders(RegistryKey root)
    {
        if (!foldersDirty) return;
        using (var folders = root.CreateSubKey("AppFolders"))
        {
            var retained = new HashSet<string>();
            foreach (var pair in appFolders)
            {
                string id = Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Key)).Replace('/', '_'); retained.Add(id);
                using (var key = folders.CreateSubKey(id)) { key.SetValue("Name", pair.Key); var entries = new string[pair.Value.Count]; pair.Value.CopyTo(entries); key.SetValue("Apps", entries, RegistryValueKind.MultiString); }
            }
            foreach (string id in folders.GetSubKeyNames()) if (!retained.Contains(id)) folders.DeleteSubKeyTree(id);
        }
        foldersDirty = false;
    }

    private sealed class SavedIslandLayout
    {
        public string Id, Name, Theme, Color, TextColor; public double X, Y, Size, Opacity; public int Edge, Placement; public bool CustomText, AutoHide;
    }
    private SettingsCard BuildLayoutsCard()
    {
        var card = new SettingsCard("Saved layouts"); layoutCards.Add(card);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var name = new TextBox { Width = 200, Height = 28, MaxLength = 40, ToolTip = "Layout name, such as Gaming", VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(9, 0, 9, 0) };
        AutomationProperties.SetName(name, "Layout name"); row.Children.Add(name);
        var save = Control("Save current island layout", "Save", delegate { if (String.IsNullOrWhiteSpace(name.Text)) return; SaveCurrentLayout(name.Text.Trim()); name.Clear(); });
        save.Width = 32; save.Height = 28; save.FontSize = 14; save.Content = "\uE74E"; save.FontFamily = new FontFamily("Segoe MDL2 Assets"); save.Background = Brushes.Transparent; row.Children.Add(save); card.Body.Children.Add(row);
        var list = new StackPanel { Margin = new Thickness(0, 8, 0, 0) }; layoutLists.Add(list); card.Body.Children.Add(list);
        if (settingsWindow != null) settingsWindow.Closed += delegate { layoutCards.Remove(card); layoutLists.Remove(list); };
        RenderLayoutLists(); return card;
    }
    private void SaveCurrentLayout(string name)
    {
        SavedIslandLayout layout = savedLayouts.Find(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (layout == null) { layout = new SavedIslandLayout { Id = Guid.NewGuid().ToString("N") }; savedLayouts.Add(layout); }
        layout.Name = name; layout.X = anchor.X; layout.Y = anchor.Y; layout.Size = islandScale; layout.Opacity = glassOpacity; layout.Edge = (int)edge; layout.Placement = (int)placementMode;
        layout.Theme = customTheme ? "Custom" : lightTheme ? "Light" : "Dark"; layout.Color = ColorHex(customThemeColor); layout.CustomText = useCustomTextColor; layout.TextColor = ColorHex(customTextColor); layout.AutoHide = hideAutomatically;
        using (var key = Registry.CurrentUser.CreateSubKey(SettingsKey + "\\Layouts\\" + layout.Id))
        {
            key.SetValue("Name", layout.Name); key.SetValue("X", layout.X.ToString("R", CultureInfo.InvariantCulture)); key.SetValue("Y", layout.Y.ToString("R", CultureInfo.InvariantCulture));
            key.SetValue("Size", (int)Math.Round(layout.Size * 100)); key.SetValue("Opacity", (int)Math.Round(layout.Opacity * 100)); key.SetValue("Edge", layout.Edge); key.SetValue("Placement", layout.Placement);
            key.SetValue("Theme", layout.Theme); key.SetValue("Color", layout.Color); key.SetValue("TextColor", layout.TextColor); key.SetValue("CustomText", layout.CustomText ? 1 : 0); key.SetValue("AutoHide", layout.AutoHide ? 1 : 0);
        }
        RenderLayoutLists(); ApplyAppearance();
    }
    private void LoadLayouts()
    {
        savedLayouts.Clear();
        using (var root = Registry.CurrentUser.OpenSubKey(SettingsKey + "\\Layouts"))
        {
            if (root == null) return;
            foreach (string id in root.GetSubKeyNames()) using (var key = root.OpenSubKey(id))
            {
                try
                {
                    savedLayouts.Add(new SavedIslandLayout { Id = id, Name = (string)key.GetValue("Name", "Layout"),
                        X = Double.Parse((string)key.GetValue("X", "0"), CultureInfo.InvariantCulture), Y = Double.Parse((string)key.GetValue("Y", "0"), CultureInfo.InvariantCulture),
                        Size = Clamp((int)key.GetValue("Size", 100), 60, 150) / 100, Opacity = Clamp((int)key.GetValue("Opacity", 92), 0, 100) / 100,
                        Edge = (int)Clamp((int)key.GetValue("Edge", 0), 0, 4), Placement = (int)Clamp((int)key.GetValue("Placement", 0), 0, 2),
                        Theme = (string)key.GetValue("Theme", "Dark"), Color = (string)key.GetValue("Color", "#526D9A"), TextColor = (string)key.GetValue("TextColor", "#F7F8FA"),
                        CustomText = (int)key.GetValue("CustomText", 0) != 0, AutoHide = (int)key.GetValue("AutoHide", 0) != 0 });
                }
                catch (Exception error) { Debug.WriteLine(error); }
            }
        }
    }
    private void RestoreLayout(SavedIslandLayout layout)
    {
        if (dragArmed) FinishIslandDrag();
        if (PresentationSource.FromVisual(this) != null)
        {
            Point pixel = PointToScreen(new Point((layout.X - Left) / islandScale, (layout.Y - Top) / islandScale));
            monitor = MonitorAt(new NativePoint { X = (int)pixel.X, Y = (int)pixel.Y });
        }
        anchor = new Point(Clamp(layout.X, monitor.Left, monitor.Right), Clamp(layout.Y, monitor.Top, monitor.Bottom));
        edge = (DockEdge)layout.Edge; placementMode = (PlacementMode)layout.Placement; islandScale = layout.Size; glassOpacity = layout.Opacity;
        customTheme = layout.Theme == "Custom"; lightTheme = layout.Theme == "Light";
        customThemeColor = (Color)ColorConverter.ConvertFromString(layout.Color); customTextColor = (Color)ColorConverter.ConvertFromString(layout.TextColor); useCustomTextColor = layout.CustomText; hideAutomatically = layout.AutoHide;
        tension = sinkProgress = 0; rippleStarted = attachStarted = cornerTurnStarted = double.NegativeInfinity; lastDockActivity = clock.Elapsed.TotalSeconds;
        ApplyIslandSize(); ApplyAppearance(); SaveSettings();
    }
    private void RenderLayoutLists()
    {
        foreach (var list in layoutLists)
        {
            list.Children.Clear();
            if (savedLayouts.Count == 0) list.Children.Add(new TextBlock { Text = "No saved layouts yet.", TextWrapping = TextWrapping.Wrap, FontSize = 10, Foreground = title.Foreground });
            foreach (var layout in savedLayouts)
            {
                var item = layout;
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
                var restore = Control("Restore " + item.Name, item.Name, delegate { RestoreLayout(item); }); restore.Width = 198; restore.Height = 34; restore.FontSize = 12; restore.FontFamily = new FontFamily("Segoe UI");
                restore.Content = new TextBlock { Text = item.Name, MaxWidth = 155, TextTrimming = TextTrimming.CharacterEllipsis };
                var remove = Control("Delete layout " + item.Name, "×", delegate
                {
                    Registry.CurrentUser.DeleteSubKeyTree(SettingsKey + "\\Layouts\\" + item.Id, false); savedLayouts.Remove(item); RenderLayoutLists(); ApplyAppearance();
                }); remove.Width = 24; remove.Height = 28; remove.FontSize = 14; remove.Background = Brushes.Transparent;
                row.Children.Add(restore); row.Children.Add(remove); list.Children.Add(row);
            }
        }
    }

    private sealed class OutputDevice
    {
        public string Id { get; set; } public string Name { get; set; } public bool IsDefault { get; set; }
    }
    private async void RefreshOutputs()
    {
        if (outputsLoading || appClosing) return; outputsLoading = true;
        try
        {
            var devices = await Task.Run(delegate { return AudioOutputs.List(); }); if (appClosing) return;
            var selected = devices.Find(device => device.IsDefault);
            var signature = new StringBuilder(); foreach (var device in devices) signature.Append(device.Id).Append('|').Append(device.Name).Append('|').Append(device.IsDefault).Append('\n');
            if (signature.ToString() == outputSignature) return;
            outputSignature = signature.ToString();
            outputStatus.Text = "";
            availableOutputs.Clear(); availableOutputs.AddRange(devices);
            if (outputToggle != null) outputToggle.ToolTip = selected == null ? "Choose audio output" : "Audio output · " + selected.Name;
            RenderOutputs();
        }
        catch (Exception error) { Debug.WriteLine(error); outputStatus.Text = "Audio outputs unavailable"; }
        finally { outputsLoading = false; }
    }

    private static class AudioOutputs
    {
        public static List<OutputDevice> List()
        {
            var result = new List<OutputDevice>();
            var enumerator = (IOutputEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
            IOutputCollection devices = null; IOutputEndpoint current = null;
            try
            {
                string defaultId = null;
                if (enumerator.GetDefaultAudioEndpoint(0, 0, out current) >= 0) Check(current.GetId(out defaultId));
                Check(enumerator.EnumAudioEndpoints(0, 1, out devices)); uint count; Check(devices.GetCount(out count));
                for (uint i = 0; i < count; i++)
                {
                    IOutputEndpoint device = null; IOutputProperties store = null;
                    try
                    {
                        Check(devices.Item(i, out device)); string id; Check(device.GetId(out id)); Check(device.OpenPropertyStore(0, out store));
                        var key = new OutputPropertyKey { Format = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
                        OutputVariant value; Check(store.GetValue(ref key, out value)); string name;
                        try { name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : "Audio output"; } finally { PropVariantClear(ref value); }
                        result.Add(new OutputDevice { Id = id, Name = name ?? "Audio output", IsDefault = id == defaultId });
                    }
                    finally { if (store != null) Marshal.ReleaseComObject(store); if (device != null) Marshal.ReleaseComObject(device); }
                }
                return result;
            }
            finally { if (current != null) Marshal.ReleaseComObject(current); if (devices != null) Marshal.ReleaseComObject(devices); Marshal.ReleaseComObject(enumerator); }
        }
        public static void SetDefault(string id)
        {
            object instance = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")));
            try
            {
                var policy = (IOutputPolicy)instance;
                Check(policy.SetDefaultEndpoint(id, 0)); Check(policy.SetDefaultEndpoint(id, 1)); Check(policy.SetDefaultEndpoint(id, 2));
            }
            finally { Marshal.ReleaseComObject(instance); }
        }
        private static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }
        [StructLayout(LayoutKind.Sequential)] private struct OutputPropertyKey { public Guid Format; public uint Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)] private struct OutputVariant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointer; }
        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref OutputVariant value);
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IOutputEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, uint state, out IOutputCollection collection);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IOutputEndpoint endpoint);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IOutputCollection
        { [PreserveSig] int GetCount(out uint count); [PreserveSig] int Item(uint index, out IOutputEndpoint endpoint); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IOutputEndpoint
        {
            [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, out IntPtr result);
            [PreserveSig] int OpenPropertyStore(int mode, out IOutputProperties store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IOutputProperties
        { [PreserveSig] int GetCount(out uint count); [PreserveSig] int GetAt(uint index, out OutputPropertyKey key); [PreserveSig] int GetValue(ref OutputPropertyKey key, out OutputVariant value); }
        // PolicyConfig is provided by Windows' audio service. Failure is surfaced
        // in the selector; no third-party audio helper or background process is needed.
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] private interface IOutputPolicy
        {
            void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
            void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHGetKnownFolderPath(ref Guid folder, uint flags, IntPtr token, out IntPtr path);
}
