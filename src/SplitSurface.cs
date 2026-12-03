using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class PlayerWindow
{
    private sealed class SplitSurface : FrameworkElement
    {
        public Rect ParentBody, ChildBody;
        public Geometry ParentShape;

        public Brush Glass, Edge;

        public double Neck;
        public double ShellOpacity = 1;

        protected override void OnRender(DrawingContext dc)
        {
            if (ParentBody.IsEmpty || ChildBody.IsEmpty) return;
            Geometry parent = ParentShape ?? new RectangleGeometry(ParentBody, 22, 22);
            Geometry daughter = new RectangleGeometry(ChildBody, Math.Min(22, ChildBody.Width / 2), Math.Min(22, ChildBody.Height / 2));
            Geometry shell = Geometry.Combine(parent, daughter, GeometryCombineMode.Union, null);
            if (Neck > .001 && ChildBody.Left > ParentBody.Right - 32)
            {
                double cy = ParentBody.Top + ParentBody.Height / 2;
                double a = ParentBody.Right - 32, b = ChildBody.Left + Math.Min(23, ChildBody.Width / 2);
                // Start at both corners of the parent edge, rather than attaching
                // a narrow bridge at its center. The whole edge converges late.
                double r = Math.Max(4, ParentBody.Height / 2);
                double childRadius = Math.Max(2, ChildBody.Height / 2 - 1);
                double waist = Math.Max(.01, Math.Min(r, childRadius) * Neck);
                double middle = (a + b) / 2;
                var join = new StreamGeometry();
                using (var path = join.Open())
                {
                    path.BeginFigure(new Point(a, cy - r), true, true);
                    path.BezierTo(new Point(a + 20, cy - r), new Point(middle - 15, cy - waist), new Point(middle, cy - waist), true, true);
                    path.BezierTo(new Point(middle + 15, cy - waist), new Point(b - 20, cy - childRadius), new Point(b, cy - childRadius), true, true);
                    path.LineTo(new Point(b, cy + childRadius), true, false);
                    path.BezierTo(new Point(b - 20, cy + childRadius), new Point(middle + 15, cy + waist), new Point(middle, cy + waist), true, true);
                    path.BezierTo(new Point(middle - 15, cy + waist), new Point(a + 20, cy + r), new Point(a, cy + r), true, true);
                }
                shell = Geometry.Combine(shell, join, GeometryCombineMode.Union, null);
            }
            // One fill and one perimeter: no overlapping connector or popup face.
            dc.PushOpacity(ShellOpacity);
            Geometry exposed = Geometry.Combine(shell, parent, GeometryCombineMode.Exclude, null);
            dc.DrawGeometry(Glass, null, exposed);
            // Keep the original island's own perimeter live; draw only the
            // emerging portion here so its outline cannot flicker at handoff.
            dc.PushClip(new RectangleGeometry(new Rect(ParentBody.Right - 32, 0, Math.Max(1, ActualWidth - ParentBody.Right + 32), Math.Max(1, ActualHeight))));
            dc.DrawGeometry(null, new Pen(Edge, .8), shell);
            dc.Pop();
            dc.Pop();
        }
    }
}
