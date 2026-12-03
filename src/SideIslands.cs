using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class PlayerWindow
{
    private sealed class SideIsland
    {
        public Window Window, Bridge;
        public Border Frame;
        public bool Returning, AllowClose;
        public EventHandler Animation;
        public Geometry OriginalRimClip, AnimatedRimClip;
        public bool OwnsRim;
        public Canvas Surface;
        public SplitSurface Renderer;
        public Brush SavedBackground, SavedBorder;
        public double FinalLeft, FinalTop, FinalWidth, FinalHeight;
    }
    private readonly List<SideIsland> sideIslands = new List<SideIsland>();
    private double sideReleaseStarted = double.NegativeInfinity;
    private bool sideReleaseWasActive;
    private double sidePullProgress = 0;
    private bool sidePullActive = false, sidePullWasActive;
    private bool HasSideIslands { get { return sideIslands.Any(item => !item.Returning); } }

    private void AttachSideIsland(Window child, Border frame)
    {
        var state = new SideIsland { Window = child, Frame = frame };
        sideIslands.Add(state);
        // Match the parent's dimensions; long contents scroll inside the shell.
        child.SizeToContent = SizeToContent.Manual;
        child.Width = Math.Max(1, openWidth * islandScale);
        child.Height = Math.Max(1, openHeight * islandScale);
        child.MaxHeight = Math.Max(child.MaxHeight, child.Height);
        UIElement contents = frame.Child;
        frame.Child = null;
        UIElement header = null;
        var stack = contents as StackPanel;
        if (stack != null && stack.Children.Count > 0)
        {
            header = stack.Children[0]; stack.Children.RemoveAt(0);
        }
        var scroll = new ScrollViewer { Content = contents, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = CreateGlassScrollBarStyle();
        EnableSmoothScrolling(scroll);
        var layout = new DockPanel();
        if (header != null) { DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header); }
        layout.Children.Add(scroll); frame.Child = layout;
        frame.ClipToBounds = true;
        revealUntil = Math.Max(revealUntil, clock.Elapsed.TotalSeconds + 1);
        child.Loaded += delegate
        {
            child.BeginAnimation(UIElement.OpacityProperty, null); child.Opacity = 0;
            var ready = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            ready.Tick += delegate
            {
                if (state.AllowClose || appClosing || !child.IsVisible) { ready.Stop(); return; }
                if (progress < .9995 || (tabsOpen && tabProgress < .995)
                    || Math.Abs(islandFrame.Width - openWidth) > .25 || Math.Abs(islandFrame.Height - openHeight) > .25
                    || sideIslands.Any(item => item != state && item.Bridge != null)) return;
                ready.Stop(); AnimateSideIsland(state, false);
            };
            ready.Start();
        };
        child.Closing += delegate(object sender, CancelEventArgs e)
        {
            if (state.AllowClose || appClosing) return;
            e.Cancel = true;
            if (!state.Returning) AnimateSideIsland(state, true);
        };
        CancelEventHandler ownerClosing = delegate { state.AllowClose = true; StopSideAnimation(state); };
        Closing += ownerClosing;
        child.Closed += delegate { StopSideAnimation(state); sideIslands.Remove(state); Closing -= ownerClosing; };
    }

    private Point SideIslandOrigin(Window child)
    {
        Point screen = PointToScreen(new Point(islandFrame.Right * islandScale, (islandFrame.Top + islandFrame.Height / 2) * islandScale));
        var source = PresentationSource.FromVisual(child);
        return source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformFromDevice.Transform(screen) : screen;
    }

    private void AnimateSideIsland(SideIsland state, bool returning)
    {
        StopSideAnimation(state);
        state.Returning = returning;
        Window child = state.Window;
        child.BeginAnimation(UIElement.OpacityProperty, null);
        child.Opacity = returning ? 1 : 0;
        if (state.Surface == null)
        {
            child.Width = Math.Max(1, islandFrame.Width * islandScale);
            child.Height = Math.Max(1, islandFrame.Height * islandScale);
            child.UpdateLayout();
        }
        Point anchor = SideIslandOrigin(child);
        double width = state.Surface == null ? child.ActualWidth : state.FinalWidth;
        double height = state.Surface == null ? child.ActualHeight : state.FinalHeight;
        double parentLeft = anchor.X - width;
        double parentTop = anchor.Y - height / 2;
        double finalLeft = Math.Max(monitor.Left + 6, Math.Min(anchor.X + 16, monitor.Right - width - 6));
        double finalTop = Math.Max(monitor.Top, Math.Min(parentTop, monitor.Bottom - height));
        int slot = sideIslands.IndexOf(state);
        if (slot > 0) finalTop = Math.Min(monitor.Bottom - height, finalTop + sideIslands.Take(slot).Sum(item => item.Window.ActualHeight + 12));
        double overlayLeft = state.Surface == null ? Math.Min(parentLeft, finalLeft) - 8 : child.Left;
        double overlayTop = state.Surface == null ? Math.Min(parentTop, finalTop) - 8 : child.Top;
        Rect parentRect = new Rect(parentLeft - overlayLeft, parentTop - overlayTop, width, height);
        Rect destination = new Rect(finalLeft - overlayLeft, finalTop - overlayTop, width, height);
        Brush sharedGlass = glassTint.Background.Clone();
        sharedGlass.Opacity = glassOpacity * glassOpacity;
        state.Frame.Background = sharedGlass.Clone();
        var renderer = new SplitSurface
        {
            ParentBody = parentRect,
            ChildBody = destination,
            ShellOpacity = 1,
            Glass = sharedGlass,
            Edge = state.Frame.BorderBrush
        };
        var original = panel.Clip == null ? null : panel.Clip.Clone();
        if (original != null)
        {
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(islandScale, islandScale));
            transform.Children.Add(new TranslateTransform(parentRect.X, parentRect.Y));
            original.Transform = transform; renderer.ParentShape = original;
        }
        // The new window remains invisible until the shared surface has split.

        state.FinalLeft = finalLeft; state.FinalTop = finalTop;
        state.FinalWidth = width; state.FinalHeight = height;
        state.SavedBackground = state.Frame.Background; state.SavedBorder = state.Frame.BorderBrush;
        var surface = state.Surface;
        if (surface == null)
        {
            surface = new Canvas { Width = Math.Max(parentRect.Right, destination.Right) + 8, Height = Math.Max(parentRect.Bottom, destination.Bottom) + 8 };
            state.Surface = surface;
            child.Content = null;
            surface.Children.Add(state.Frame);
            child.Left = overlayLeft; child.Top = overlayTop;
            child.Width = surface.Width; child.Height = surface.Height; child.Content = surface;
        }
        renderer.Width = surface.Width; renderer.Height = surface.Height; renderer.IsHitTestVisible = false;
        state.Renderer = renderer; surface.Children.Insert(0, renderer);
        state.Frame.Width = width; state.Frame.Height = height;
        state.Frame.Background = Brushes.Transparent; state.Frame.BorderBrush = Brushes.Transparent;
        Canvas.SetLeft(state.Frame, destination.Left); Canvas.SetTop(state.Frame, destination.Top);
        state.Frame.Child.Opacity = returning ? 1 : 0;
        state.Bridge = child; // Marker: animation and live controls now share this window.
        child.Opacity = 1;
        state.OriginalRimClip = rim.Clip;
        // The shared shell owns both right corners for the entire transition.
        Geometry keepRim = new RectangleGeometry(new Rect(-2, -2, Math.Max(1, islandFrame.Width - 32 / islandScale + 2), islandFrame.Height + 4));
        state.AnimatedRimClip = state.OriginalRimClip == null ? keepRim : Geometry.Combine(state.OriginalRimClip, keepRim, GeometryCombineMode.Intersect, null);
        state.OwnsRim = true;
        double started = clock.Elapsed.TotalSeconds;
        state.Animation = delegate
        {
            rim.Clip = state.AnimatedRimClip;
            double elapsed = Clamp((clock.Elapsed.TotalSeconds - started) * animationSpeed / .72, 0, 1);
            double t = returning ? 1 - Smooth(elapsed) : Smooth(elapsed);
            double grow = Smooth(Clamp(t / .65, 0, 1));
            double childWidth = Math.Max(.1, width * (.02 + .98 * grow));
            double childHeight = height * (.15 + .85 * grow);
            double separation = Smooth(Clamp(t / .55, 0, 1));
            double stretch = 0;
            double left = parentRect.Right - width * .22 * (1 - separation) + (destination.Left - parentRect.Right) * separation + stretch;
            double top = parentRect.Top + (height - childHeight) / 2 + (destination.Top - parentRect.Top) * t;
            renderer.ChildBody = new Rect(left, top, childWidth, childHeight);
            renderer.Neck = t < .86 ? 1 - Smooth(Clamp((t - .48) / .38, 0, 1)) : 0;
            renderer.InvalidateVisual();
            // The real controls remain unscaled. Reveal them only after release.
            Canvas.SetLeft(state.Frame, renderer.ChildBody.Left);
            Canvas.SetTop(state.Frame, renderer.ChildBody.Top);
            state.Frame.Child.Opacity = returning ? 1 - Smooth(Clamp(elapsed / .22, 0, 1)) : t >= .9 ? Smooth((t - .9) / .1) : 0;
            if (elapsed >= 1)
            {
                if (!returning)
                {
                    state.Frame.RenderTransform = Transform.Identity; state.Frame.Clip = null;
                }
                StopSideAnimation(state);
                if (returning) { state.AllowClose = true; child.Close(); }
            }
        };
        CompositionTarget.Rendering += state.Animation;
    }
    private void StopSideAnimation(SideIsland state)
    {
        if (state.Animation != null) { CompositionTarget.Rendering -= state.Animation; state.Animation = null; }
        if (state.Surface != null)
        {
            if (state.Returning) state.Window.Opacity = 0;
            if (state.Renderer != null) { state.Surface.Children.Remove(state.Renderer); state.Renderer = null; }
            state.Frame.Background = state.SavedBackground; state.Frame.BorderBrush = state.SavedBorder;
            state.Frame.Child.Opacity = 1;
            Canvas.SetLeft(state.Frame, state.FinalLeft - state.Window.Left);
            Canvas.SetTop(state.Frame, state.FinalTop - state.Window.Top);
        }
        state.Bridge = null;
        if (state.OwnsRim) { rim.Clip = state.OriginalRimClip; state.OwnsRim = false; }
    }

    private bool IsInsideSideIsland(Point screen)
    {
        foreach (var item in sideIslands)
        {
            Point point = item.Frame.PointFromScreen(screen);
            if (point.X >= 0 && point.Y >= 0 && point.X <= item.Frame.ActualWidth && point.Y <= item.Frame.ActualHeight) return true;
        }
        return false;
    }

    private void ReturnSideIslands()
    {
        foreach (var item in sideIslands.ToArray()) if (!item.Returning) item.Window.Close();
    }

    private static Geometry SidePeelMask(double width, double height, double progress)
    {
        double pull = Smooth(progress);
        double retreat = Math.Min(48, width * .14) * pull;
        double halfNeck = Math.Max(1, height * .44 * Math.Pow(1 - pull, .6));
        double middle = height / 2;
        var mask = new StreamGeometry();
        using (var path = mask.Open())
        {
            path.BeginFigure(new Point(-1, -1), true, true);
            path.LineTo(new Point(width - retreat, -1), true, false);
            path.BezierTo(new Point(width - retreat, middle - halfNeck * 1.5), new Point(width, middle - halfNeck * 1.5), new Point(width, middle - halfNeck), true, true);
            path.LineTo(new Point(width, middle + halfNeck), true, false);
            path.BezierTo(new Point(width, middle + halfNeck * 1.5), new Point(width - retreat, middle + halfNeck * 1.5), new Point(width - retreat, height + 1), true, true);
            path.LineTo(new Point(-1, height + 1), true, false);
        }
        return mask;
    }
}
