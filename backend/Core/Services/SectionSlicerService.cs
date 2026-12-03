using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Geometry;
using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// M4 二维型线切片服务（功能点 4-1）：
/// 横剖线三视图、半宽水线、纵剖线、任意位置切片与标准型值表。
/// 所有切片基于 <see cref="HullModel.Sections"/> 的站面型线插值，不依赖网格三角面。
/// </summary>
public class SectionSlicerService
{
    public const int DefaultWaterlineCount = 8;
    public const int DefaultButtockCount = 5;

    /// <summary>横剖线图：各站横剖面型线（从尾到首，UI 按船中左右分列绘制）。</summary>
    public IReadOnlyList<SectionCurve> GetBodyPlan(HullModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Sections
            .Select(s => new SectionCurve(s.X, s.HalfWidth, s.Area))
            .ToList();
    }

    /// <summary>半宽水线图：设计吃水范围内等间距切取若干水线。</summary>
    public IReadOnlyList<WaterlineCurve> GetWaterlines(HullModel model, int count = DefaultWaterlineCount)
    {
        ArgumentNullException.ThrowIfNull(model);
        var heights = ComputeWaterlineHeights(model.Parameters.T, count);
        return heights.Select(z => SliceAtZ(model, z)).ToList();
    }

    /// <summary>纵剖线图：按等间距半宽位置切取纵剖线。</summary>
    public IReadOnlyList<ButtockCurve> GetButtocks(HullModel model, int count = DefaultButtockCount)
    {
        ArgumentNullException.ThrowIfNull(model);
        var maxHalf = model.Parameters.B / 2;
        var curves = new List<ButtockCurve>(count);
        for (int i = 1; i <= count; i++)
        {
            curves.Add(SliceAtY(model, maxHalf * i / (count + 1)));
        }
        return curves;
    }

    /// <summary>等间距水线高度（不含 0，上限为设计吃水）。</summary>
    public static IReadOnlyList<double> ComputeWaterlineHeights(double draft, int count)
    {
        if (count < 1)
        {
            throw new ValidationException("水线数量至少为 1");
        }

        var list = new List<double>(count);
        for (int i = 1; i <= count; i++)
        {
            list.Add(draft * i / count);
        }
        return list;
    }

    /// <summary>任意纵向位置横剖面（相邻站型线线性插值）。</summary>
    public SectionCurve SliceAtX(HullModel model, double x)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (x < -1e-9 || x > model.Parameters.Lpp + 1e-9)
        {
            throw new ValidationException($"纵向位置 {x:F3} 超出 [0, {model.Parameters.Lpp:F3}]");
        }

        var secs = model.Sections;
        if (x <= secs[0].X)
        {
            return new SectionCurve(secs[0].X, secs[0].HalfWidth, secs[0].Area);
        }
        if (x >= secs[^1].X)
        {
            return new SectionCurve(secs[^1].X, secs[^1].HalfWidth, secs[^1].Area);
        }

        var i = 0;
        while (i < secs.Count - 2 && secs[i + 1].X < x)
        {
            i++;
        }

        var a = secs[i];
        var b = secs[i + 1];
        var t = (x - a.X) / Math.Max(b.X - a.X, 1e-12);

        var pts = new Point2D[a.HalfWidth.Count];
        for (int j = 0; j < pts.Length; j++)
        {
            pts[j] = new Point2D(
                a.HalfWidth[j].X,
                a.HalfWidth[j].Y + (b.HalfWidth[j].Y - a.HalfWidth[j].Y) * t);
        }

        return new SectionCurve(x, pts, a.Area + (b.Area - a.Area) * t);
    }

    /// <summary>任意高度水线（各站按型线插值半宽）。</summary>
    public WaterlineCurve SliceAtZ(HullModel model, double z)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (z < -1e-9 || z > model.Parameters.D + 1e-9)
        {
            throw new ValidationException($"水线高度 {z:F3} 超出 [0, {model.Parameters.D:F3}]");
        }

        var pts = new List<Point2D>(model.Sections.Count);
        foreach (var s in model.Sections)
        {
            pts.Add(new Point2D(s.X, HalfWidthAt(s.HalfWidth, z)));
        }

        return new WaterlineCurve(z, pts, 2 * IntegrateY(pts));
    }

    /// <summary>任意半宽位置纵剖线（半宽超过该站最大值的站自动跳过）。</summary>
    public ButtockCurve SliceAtY(HullModel model, double y)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (y < 0 || y > model.Parameters.B / 2 + 1e-9)
        {
            throw new ValidationException($"纵剖半宽 {y:F3} 超出 [0, {model.Parameters.B / 2:F3}]");
        }

        var pts = new List<Point2D>(model.Sections.Count);
        foreach (var s in model.Sections)
        {
            var z = ZAtHalfWidth(s.HalfWidth, y);
            if (z.HasValue)
            {
                pts.Add(new Point2D(s.X, z.Value));
            }
        }

        return new ButtockCurve(y, pts);
    }

    /// <summary>标准型值表（站 × 水线半宽矩阵）。</summary>
    public OffsetTable GetOffsetTable(HullModel model, int waterlineCount = DefaultWaterlineCount)
    {
        ArgumentNullException.ThrowIfNull(model);
        var heights = ComputeWaterlineHeights(model.Parameters.T, waterlineCount);
        var stationX = model.Sections.Select(s => s.X).ToList();
        var matrix = new double[stationX.Count, heights.Count];

        for (int i = 0; i < stationX.Count; i++)
        {
            for (int j = 0; j < heights.Count; j++)
            {
                matrix[i, j] = HalfWidthAt(model.Sections[i].HalfWidth, heights[j]);
            }
        }

        return new OffsetTable(stationX, heights, matrix);
    }

    // ---- 插值辅助 ----

    /// <summary>型线半宽线性插值：z 超出范围时取端点值。</summary>
    public static double HalfWidthAt(IReadOnlyList<Point2D> halfWidth, double z)
    {
        if (z <= halfWidth[0].X)
        {
            return halfWidth[0].Y;
        }
        if (z >= halfWidth[^1].X)
        {
            return halfWidth[^1].Y;
        }

        int lo = 0, hi = halfWidth.Count - 1;
        while (hi - lo > 1)
        {
            var mid = (lo + hi) / 2;
            if (halfWidth[mid].X <= z)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var span = Math.Max(halfWidth[hi].X - halfWidth[lo].X, 1e-12);
        var t = (z - halfWidth[lo].X) / span;
        return halfWidth[lo].Y + (halfWidth[hi].Y - halfWidth[lo].Y) * t;
    }

    /// <summary>按半宽反查高度；该站最大半宽不足时返回 null。</summary>
    private static double? ZAtHalfWidth(IReadOnlyList<Point2D> halfWidth, double y)
    {
        if (y > halfWidth[^1].Y + 1e-9)
        {
            return null;
        }
        if (y <= 0)
        {
            return 0;
        }

        double lo = 0, hi = halfWidth[^1].X;
        for (int i = 0; i < 60; i++)
        {
            var mid = (lo + hi) * 0.5;
            if (HalfWidthAt(halfWidth, mid) < y)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        return (lo + hi) * 0.5;
    }

    /// <summary>梯形积分 ∫ y dx（x 升序）。</summary>
    private static double IntegrateY(IReadOnlyList<Point2D> pts)
    {
        var sum = 0.0;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            sum += (pts[i].Y + pts[i + 1].Y) * 0.5 * (pts[i + 1].X - pts[i].X);
        }
        return sum;
    }
}
