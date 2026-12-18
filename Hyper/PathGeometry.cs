namespace Hyper;

/// <summary>An immutable route in scene coordinates. Drawing and sampling use the same line segments.</summary>
public sealed class PathGeometry
{
    private readonly (double X, double Y)[] points;
    private readonly double[] distances;
    public double Length => distances[^1];

    private PathGeometry((double X, double Y)[] points)
    {
        this.points = points;
        distances = new double[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var (x, y) = points[i];
            if (!double.IsFinite(x) || !double.IsFinite(y)) throw new ArgumentOutOfRangeException(nameof(points));
            if (i == 0) continue;
            var (px, py) = points[i - 1];
            distances[i] = distances[i - 1] + double.Hypot(x - px, y - py);
            if (!double.IsFinite(distances[i]) || distances[i] <= distances[i - 1])
                throw new ArgumentException("Each segment needs a finite, positive length.", nameof(points));
        }
    }

    public static PathGeometry Begin(double x, double y) => new([(x, y)]);

    public PathGeometry LineTo(double x, double y) => new([.. points, (x, y)]);

    public PathGeometry QuadraticTo(double controlX, double controlY, double x, double y)
    {
        const int steps = 24;
        var next = new (double, double)[points.Length + steps];
        points.CopyTo(next, 0);
        var (ax, ay) = points[^1];
        for (int i = 1; i <= steps; i++)
        {
            var t = (double)i / steps;
            var u = 1 - t;
            next[points.Length + i - 1] = (u*u*ax + 2*t*u*controlX + t*t*x, u*u*ay + 2*t*u*controlY + t*t*y);
        }
        return new(next);
    }

    public SvgNode Draw(Stroke stroke) => SvgNode.Path("M" + SvgNode.Points(points), stroke, Color.Transparent);

    public (double X, double Y, double Angle) Sample(double progress)
    {
        if (points.Length < 2) throw new InvalidOperationException("Add a segment before sampling a path.");
        if (!double.IsFinite(progress) || progress is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(progress));
        double distance = Length * progress;
        int index = Array.BinarySearch(distances, distance);
        int end = index < 0 ? ~index : Math.Min(index + 1, points.Length - 1);
        var (x, y) = points[end - 1];
        var (bx, by) = points[end];
        var t = (distance - distances[end - 1]) / (distances[end] - distances[end - 1]);
        return (x + (bx - x) * t, y + (by - y) * t, Math.Atan2(by - y, bx - x) * 180 / Math.PI);
    }
}
