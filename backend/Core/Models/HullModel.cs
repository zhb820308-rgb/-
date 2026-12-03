using g3;
using HullParametricSystem.Core.Geometry;

namespace HullParametricSystem.Core.Models;

/// <summary>建模分辨率：快速预览 / 高精度。</summary>
public enum ModelingResolution
{
    /// <summary>快速预览：21 站 × 16 水线。</summary>
    Preview,

    /// <summary>高精度建模：41 站 × 32 水线。</summary>
    High,
}

/// <summary>单个站面的型线与面积信息。</summary>
public sealed class HullSection
{
    public HullSection(int index, double x, double area, double scale, IReadOnlyList<Point2D> halfWidth)
    {
        Index = index;
        X = x;
        Area = area;
        Scale = scale;
        HalfWidth = halfWidth;
    }

    /// <summary>站号（0 = 尾，StationCount-1 = 首）。</summary>
    public int Index { get; }

    /// <summary>站位置距尾距离（m）。</summary>
    public double X { get; }

    /// <summary>横剖面水下面积（m²）。</summary>
    public double Area { get; }

    /// <summary>半宽缩放因子（1 = 基准型线）。</summary>
    public double Scale { get; }

    /// <summary>半宽型线点 (z, y)，从龙骨到甲板边缘。</summary>
    public IReadOnlyList<Point2D> HalfWidth { get; }
}

/// <summary>三维建模结果：闭合船体网格 + 各站型线 + 建模参数。</summary>
public sealed class HullModel
{
    public HullModel(
        HullParameters parameters,
        ModelingResolution resolution,
        int stationCount,
        int waterlineCount,
        DMesh3 mesh,
        IReadOnlyList<HullSection> sections,
        double effectiveKpm,
        double sacExponent)
    {
        Parameters = parameters;
        Resolution = resolution;
        StationCount = stationCount;
        WaterlineCount = waterlineCount;
        Mesh = mesh;
        Sections = sections;
        EffectiveKpm = effectiveKpm;
        SacExponent = sacExponent;
    }

    public HullParameters Parameters { get; }

    public ModelingResolution Resolution { get; }

    public int StationCount { get; }

    public int WaterlineCount { get; }

    /// <summary>闭合船体网格（顶点 + 三角面）。</summary>
    public DMesh3 Mesh { get; }

    /// <summary>各站型线（从尾到首）。</summary>
    public IReadOnlyList<HullSection> Sections { get; }

    /// <summary>实际使用的平行中体长度比（受 CP 约束后）。</summary>
    public double EffectiveKpm { get; }

    /// <summary>SAC 首尾过渡幂指数。</summary>
    public double SacExponent { get; }

    /// <summary>网格包围盒。</summary>
    public AxisAlignedBox3d Bounds => Mesh.GetBounds();

    /// <summary>按网格三角面计算的型排水体积（m³）。</summary>
    public double DisplacementVolume
    {
        get
        {
            double volume = 0;
            foreach (var tid in Mesh.TriangleIndices())
            {
                var a = Mesh.GetVertex(Mesh.GetTriangle(tid).a);
                var b = Mesh.GetVertex(Mesh.GetTriangle(tid).b);
                var c = Mesh.GetVertex(Mesh.GetTriangle(tid).c);
                volume += Vector3d.Dot(a, Vector3d.Cross(b, c)) / 6.0;
            }
            return Math.Abs(volume);
        }
    }
}
