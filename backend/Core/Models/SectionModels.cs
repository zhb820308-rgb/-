using System.Text;
using HullParametricSystem.Core.Geometry;

namespace HullParametricSystem.Core.Models;

/// <summary>横剖面曲线（y-z 平面半宽，z 为高度、y 为半宽）。</summary>
public sealed class SectionCurve
{
    public SectionCurve(double x, IReadOnlyList<Point2D> halfWidth, double area)
    {
        X = x;
        HalfWidth = halfWidth;
        Area = area;
    }

    /// <summary>纵向位置（距尾，m）。</summary>
    public double X { get; }

    /// <summary>半宽型线点 (z, y)，从龙骨到甲板边缘。</summary>
    public IReadOnlyList<Point2D> HalfWidth { get; }

    /// <summary>水下横剖面面积（m²）。</summary>
    public double Area { get; }

    /// <summary>最大半宽（m）。</summary>
    public double MaxHalfWidth => HalfWidth[^1].Y;

    /// <summary>型深（m）。</summary>
    public double Depth => HalfWidth[^1].X;
}

/// <summary>水线曲线（x-y 平面）。</summary>
public sealed class WaterlineCurve
{
    public WaterlineCurve(double z, IReadOnlyList<Point2D> points, double waterplaneArea)
    {
        Z = z;
        Points = points;
        WaterplaneArea = waterplaneArea;
    }

    /// <summary>水线高度（m）。</summary>
    public double Z { get; }

    /// <summary>水线点 (x, y)，x 为纵向位置、y 为半宽。</summary>
    public IReadOnlyList<Point2D> Points { get; }

    /// <summary>水线面面积（m²，左右对称，已乘 2）。</summary>
    public double WaterplaneArea { get; }

    /// <summary>最大半宽（m）。</summary>
    public double MaxHalfBreadth => Points.Count == 0 ? 0 : Points.Max(p => p.Y);
}

/// <summary>纵剖线（x-z 平面）。</summary>
public sealed class ButtockCurve
{
    public ButtockCurve(double y, IReadOnlyList<Point2D> points)
    {
        Y = y;
        Points = points;
    }

    /// <summary>纵剖半宽位置（m）。</summary>
    public double Y { get; }

    /// <summary>纵剖线点 (x, z)，x 为纵向位置、z 为高度。</summary>
    public IReadOnlyList<Point2D> Points { get; }
}

/// <summary>标准型值表：站 × 水线 的半宽矩阵。</summary>
public sealed class OffsetTable
{
    public OffsetTable(
        IReadOnlyList<double> stationX,
        IReadOnlyList<double> waterlineHeights,
        double[,] halfWidths)
    {
        StationX = stationX;
        WaterlineHeights = waterlineHeights;
        HalfWidths = halfWidths;
    }

    /// <summary>各站纵向位置（m）。</summary>
    public IReadOnlyList<double> StationX { get; }

    /// <summary>各水线高度（m）。</summary>
    public IReadOnlyList<double> WaterlineHeights { get; }

    /// <summary>半宽矩阵 [站, 水线]（m）。</summary>
    public double[,] HalfWidths { get; }

    /// <summary>导出为标准 CSV 型值表。</summary>
    public string ToCsv()
    {
        var sb = new StringBuilder();
        sb.Append("站号,x(m)");
        foreach (var z in WaterlineHeights)
        {
            sb.Append($",z={z:F2}m");
        }
        sb.AppendLine();

        for (int i = 0; i < StationX.Count; i++)
        {
            sb.Append($"{i},{StationX[i]:F3}");
            for (int j = 0; j < WaterlineHeights.Count; j++)
            {
                sb.Append($",{HalfWidths[i, j]:F3}");
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
