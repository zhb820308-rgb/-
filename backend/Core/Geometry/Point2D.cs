namespace HullParametricSystem.Core.Geometry;

/// <summary>二维点/向量（double 精度，用于型线与切片计算）。</summary>
public readonly record struct Point2D(double X, double Y)
{
    public static Point2D operator +(Point2D a, Point2D b) => new(a.X + b.X, a.Y + b.Y);

    public static Point2D operator -(Point2D a, Point2D b) => new(a.X - b.X, a.Y - b.Y);

    public static Point2D operator *(Point2D a, double scale) => new(a.X * scale, a.Y * scale);

    public double Length => Math.Sqrt(X * X + Y * Y);

    public double DistanceTo(Point2D other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>线性插值：t=0 返回 a，t=1 返回 b。</summary>
    public static Point2D Lerp(Point2D a, Point2D b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
}
