using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

internal sealed partial class PlayerWindow
{
    private Point tabDragStart;
    private bool draggingTab;
    private double suppressTabClickUntil;
    private const string TabDragFormat = "WinKnotch.TabOrder";
    private static readonly int[] DefaultTabPages = { 0, 1, 3, 6, 4, 5 };
    private static readonly string[] DefaultTabNames = { "Media", "Clock", "Apps", "Shelf", "Files", "Clipboard" };
    private static readonly string[] DefaultTabGlyphs = { "♫", "◷", "▦", "⇩", "▤", "▣" };

    private static string TabName(int page) { return DefaultTabNames[Array.IndexOf(DefaultTabPages, page)]; }
    private static string TabGlyph(int page) { return DefaultTabGlyphs[Array.IndexOf(DefaultTabPages, page)]; }
    private static UIElement TabCaption(int page)
    {
        var caption = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
        caption.Children.Add(new TextBlock { Text = TabGlyph(page), FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 14, TextAlignment = TextAlignment.Center, LineHeight = 16 });
        caption.Children.Add(new TextBlock { Text = TabName(page), FontFamily = new FontFamily("Segoe UI"), FontSize = 8, TextAlignment = TextAlignment.Center, LineHeight = 10 });
        return caption;
    }

    private void LoadTabOrder()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\BezelPlayer"))
            {
                string saved = key == null ? "" : key.GetValue("TabOrder", "") as string;
                var values = (saved ?? "").Split(',');
                var pages = new List<int>();
                foreach (string value in values)
                {
                    int page;
                    if (!Int32.TryParse(value, out page) || !DefaultTabPages.Contains(page) || pages.Contains(page)) return;
                    pages.Add(page);
                }
                if (pages.Count == IslandTabPages.Length) pages.CopyTo(IslandTabPages);
            }
        }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
    }

    private void SaveTabOrder()
    {
        try { using (var key = Registry.CurrentUser.CreateSubKey(@"Software\BezelPlayer")) key.SetValue("TabOrder", String.Join(",", IslandTabPages)); }
        catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); }
    }

    private void EnableTabReordering(Button tab, int page)
    {
        tab.AllowDrop = true;
        tab.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { tabDragStart = e.GetPosition(tabBar); };
        tab.PreviewMouseMove += delegate(object sender, MouseEventArgs e)
        {
            if (draggingTab || e.LeftButton != MouseButtonState.Pressed) return;
            Point position = e.GetPosition(tabBar);
            if (Math.Abs(position.X - tabDragStart.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(position.Y - tabDragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            draggingTab = true; tab.Opacity = .55;
            try { DragDrop.DoDragDrop(tab, new DataObject(TabDragFormat, page), DragDropEffects.Move); }
            finally { draggingTab = false; tab.Opacity = 1; suppressTabClickUntil = clock.Elapsed.TotalSeconds + .3; }
            e.Handled = true;
        };
        tab.DragOver += delegate(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(TabDragFormat) || !draggingTab) return;
            e.Effects = DragDropEffects.Move; e.Handled = true;
        };
        tab.Drop += delegate(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(TabDragFormat) || !draggingTab) return;
            int from = Array.IndexOf(IslandTabPages, (int)e.Data.GetData(TabDragFormat));
            int to = Array.IndexOf(IslandTabPages, page);
            if (from >= 0 && to >= 0 && from != to) MoveTab(from, to);
            e.Effects = DragDropEffects.Move; e.Handled = true;
        };
    }

    private void MoveTab(int from, int to)
    {
        var previous = new Dictionary<Button, Point>();
        foreach (Button button in tabs) previous[button] = button.TranslatePoint(new Point(), tabBar);
        var order = tabs.ToList(); var pages = IslandTabPages.ToList();
        Button moved = order[from]; int movedPage = pages[from]; order.RemoveAt(from); pages.RemoveAt(from);
        order.Insert(to, moved); pages.Insert(to, movedPage);
        order.CopyTo(tabs); pages.CopyTo(IslandTabPages);
        tabBar.Children.Clear(); foreach (Button button in tabs) tabBar.Children.Add(button);
        tabBar.UpdateLayout();
        foreach (Button button in tabs)
        {
            Point current = button.TranslatePoint(new Point(), tabBar);
            var offset = new TranslateTransform(); button.RenderTransform = offset;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            offset.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(previous[button].X - current.X, 0, AnimationDuration(230)) { EasingFunction = ease });
            offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(previous[button].Y - current.Y, 0, AnimationDuration(230)) { EasingFunction = ease });
        }
        SaveTabOrder(); UpdateTabAppearance();
    }
}
