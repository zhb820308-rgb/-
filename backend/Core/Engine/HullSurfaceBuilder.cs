using g3;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Geometry;
using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Engine;

/// <summary>
/// 船体参数化曲面构建器（功能点 3-2）：
/// 1) 按 CP 与平行中体长度比生成纵向横剖面面积分布（SAC）；
/// 2) 以解析型线（底部斜升 + 1/4 舭部圆弧 + 舷侧直壁）按弧长采样，二分标定舭部半径使水下面积精确等于 CM·B·T；
/// 3) 各站按 SAC 面积缩放半宽，沿船长放样为左右对称的闭合三角网格。
/// </summary>
public static class HullSurfaceBuilder
{
    /// <summary>首尾最小半宽缩放，避免横剖面退化为零面积。</summary>
    private const double MinScale = 0.02;

    /// <summary>解析型线密集采样数（用于弧长参数化与面积积分）。</summary>
    private const int DenseSamples = 600;

    public static HullModel Build(HullParameters p, ModelingResolution resolution)
    {
        var (stationCount, waterlineCount) = ResolveResolution(resolution);

        var (basePoints, baseArea) = CalibrateBaseSection(p, waterlineCount);
        if (!(baseArea > 0) || double.IsNaN(baseArea))
        {
            throw new ComputationException("基准站面型线面积计算失败，请检查主尺度参数");
        }

        // 平行中体长度不能超过棱形系数（否则平均面积将大于中横剖面面积）
        var cp = p.CP;
        double kpm, alpha;
        if (cp >= 0.999)
        {
            // 箱形船/驳船：全船等截面，无首尾过渡
            kpm = 1.0;
            alpha = 1.0;
        }
        else
        {
            kpm = Math.Min(p.Kpm, cp * 0.9);
            alpha = ComputeSacExponent(kpm, cp);
        }

        var sections = new List<HullSection>(stationCount);
        for (int i = 0; i < stationCount; i++)
        {
            var xi = stationCount == 1 ? 0.0 : (double)i / (stationCount - 1);
            var x = xi * p.Lpp;
            var shape = SacShape(xi, kpm, alpha);
            var targetArea = shape * p.CM * p.B * p.T;
            var scale = Math.Max(targetArea / baseArea, MinScale);

            var halfWidth = new Point2D[basePoints.Count];
            for (int j = 0; j < basePoints.Count; j++)
            {
                // 标定残差可能使缩放后半宽略超型宽，夹紧到 B/2
                var y = Math.Min(basePoints[j].Y * scale, p.B / 2);
                halfWidth[j] = new Point2D(basePoints[j].X, y);
            }

            sections.Add(new HullSection(i, x, baseArea * scale, scale, halfWidth));
        }

        var mesh = BuildMesh(sections, p, waterlineCount);
        return new HullModel(p, resolution, stationCount, waterlineCount, mesh, sections, kpm, alpha);
    }

    public static (int Stations, int Waterlines) ResolveResolution(ModelingResolution resolution) =>
        resolution switch
        {
            ModelingResolution.High => (41, 32),
            _ => (21, 16),
        };

    /// <summary>
    /// 标定基准型线：二分舭部半径，使水下面积精确等于 CM·B·T，再按弧长均匀采样指定点数。
    /// </summary>
    private static (IReadOnlyList<Point2D> Points, double Area) CalibrateBaseSection(
        HullParameters p, int count)
    {
        var target = p.CM * p.B * p.T;
        var maxR = Math.Max(0.95 * Math.Min(p.B / 2, p.T), 1e-6);

        double lo = 1e-6, hi = maxR;
        for (int i = 0; i < 30; i++)
        {
            var mid = (lo + hi) * 0.5;
            // 半径越大，舭部缺角越大，面积越小
            if (ComputeAnalyticArea(p, mid) > target)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var r = (lo + hi) * 0.5;
        return (SampleAnalyticSection(p, r, count), ComputeAnalyticArea(p, r));
    }

    /// <summary>解析半宽型线：底部线性斜升 → 1/4 舭部圆弧 → 舷侧直壁。</summary>
    private static Func<double, double> BuildShapeFunction(HullParameters p, double r, out double zFlat)
    {
        var halfB = p.B / 2;
        var y1 = Math.Max(halfB - r, 0);
        var beta = p.Beta * Math.PI / 180;

        // 底部过渡高度：由底斜度决定，最小 0.1% 型深（过大将明显削减箱形船剖面面积）
        var flat = Math.Clamp(Math.Max(y1 * Math.Tan(beta), 0.001 * p.D), 1e-6, 0.3 * p.D);
        zFlat = flat;

        return z =>
        {
            if (z <= flat)
            {
                return y1 * (z / flat);
            }

            if (z <= flat + r)
            {
                var dz = z - flat;
                return y1 + Math.Sqrt(Math.Max(r * r - (r - dz) * (r - dz), 0));
            }

            return halfB;
        };
    }

    /// <summary>按弧长均匀采样解析型线（龙骨 → 甲板边缘），舭部曲率大处自动加密。</summary>
    private static IReadOnlyList<Point2D> SampleAnalyticSection(HullParameters p, double r, int count)
    {
        var shape = BuildShapeFunction(p, r, out _);

        var pts = new Point2D[DenseSamples + 1];
        var lens = new double[DenseSamples + 1];
        pts[0] = new Point2D(0, shape(0));

        for (int i = 1; i <= DenseSamples; i++)
        {
            var z = p.D * i / DenseSamples;
            pts[i] = new Point2D(z, shape(z));
            lens[i] = lens[i - 1] + pts[i].DistanceTo(pts[i - 1]);
        }

        var total = lens[DenseSamples];
        if (total <= 1e-12)
        {
            return pts.Take(count).ToList();
        }

        var result = new List<Point2D>(count) { pts[0] };
        var j = 0;
        for (int k = 1; k < count - 1; k++)
        {
            var target = total * k / (count - 1);
            while (j < DenseSamples - 1 && lens[j + 1] < target)
            {
                j++;
            }

            var span = Math.Max(lens[j + 1] - lens[j], 1e-12);
            result.Add(Point2D.Lerp(pts[j], pts[j + 1], (target - lens[j]) / span));
        }

        result.Add(pts[DenseSamples]);
        return result;
    }

    /// <summary>解析型线水下面积：2 · ∫₀^T y(z) dz（复合辛普森，圆弧段精度高于梯形）。</summary>
    private static double ComputeAnalyticArea(HullParameters p, double r)
    {
        var shape = BuildShapeFunction(p, r, out _);

        const int samples = 400; // 偶数
        var h = p.T / samples;
        var sum = 0.0;
        for (int i = 0; i <= samples; i++)
        {
            var weight = i == 0 || i == samples ? 1 : (i % 2 == 0 ? 2 : 4);
            sum += weight * shape(i * h);
        }

        return 2 * sum * h / 3;
    }

    /// <summary>SAC 形状：平行中体为 1，首尾按幂函数过渡到 0。</summary>
    private static double SacShape(double xi, double kpm, double alpha)
    {
        var half = kpm / 2;
        if (xi >= 0.5 - half && xi <= 0.5 + half)
        {
            return 1.0;
        }

        if (xi < 0.5 - half)
        {
            var t = xi / (0.5 - half);
            return Math.Pow(Math.Max(t, 0), alpha);
        }

        var tail = (1 - xi) / (0.5 - half);
        return Math.Pow(Math.Max(tail, 0), alpha);
    }

    /// <summary>
    /// 解析求幂指数：∫₀¹ f dξ = kpm + (1-kpm)/(alpha+1) = CP。
    /// </summary>
    private static double ComputeSacExponent(double kpm, double cp)
    {
        var denom = cp - kpm;
        if (denom <= 1e-9)
        {
            return 8.0; // 退化保护：过渡极陡
        }
        return Math.Max((1 - kpm) / denom - 1, 0.05);
    }

    /// <summary>沿船长放样为闭合网格（左右对称 + 甲板面 + 首尾封口）。</summary>
    private static DMesh3 BuildMesh(IReadOnlyList<HullSection> sections, HullParameters p, int m)
    {
        var mesh = new DMesh3();
        var stationVerts = new int[sections.Count][];

        for (int i = 0; i < sections.Count; i++)
        {
            var sec = sections[i];
            var verts = new int[2 * m];

            verts[0] = mesh.AppendVertex(new Vector3d(sec.X, 0, sec.HalfWidth[0].X));
            for (int j = 1; j < m; j++)
            {
                verts[j] = mesh.AppendVertex(new Vector3d(sec.X, sec.HalfWidth[j].Y, sec.HalfWidth[j].X));
                verts[m - 1 + j] = mesh.AppendVertex(new Vector3d(sec.X, -sec.HalfWidth[j].Y, sec.HalfWidth[j].X));
            }
            verts[2 * m - 1] = mesh.AppendVertex(new Vector3d(sec.X, 0, p.D));

            stationVerts[i] = verts;
        }

        for (int i = 0; i < sections.Count - 1; i++)
        {
            var a = stationVerts[i];
            var b = stationVerts[i + 1];

            // 右舷（外法线 +y）
            for (int j = 0; j < m - 1; j++)
            {
                mesh.AppendTriangle(a[j], a[j + 1], b[j + 1]);
                mesh.AppendTriangle(a[j], b[j + 1], b[j]);
            }

            // 左舷（外法线 -y，绕序与右舷相反）
            for (int j = 0; j < m - 1; j++)
            {
                var a0 = j == 0 ? 0 : m - 1 + j;
                var b0 = j == 0 ? 0 : m - 1 + j;
                var a1 = m - 1 + j + 1;
                var b1 = m - 1 + j + 1;

                mesh.AppendTriangle(a[a0], b[b0], b[b1]);
                mesh.AppendTriangle(a[a0], b[b1], a[a1]);
            }

            // 甲板（外法线 +z）
            mesh.AppendTriangle(a[m - 1], a[2 * m - 1], b[2 * m - 1]);
            mesh.AppendTriangle(a[m - 1], b[2 * m - 1], b[m - 1]);
            mesh.AppendTriangle(a[2 * m - 1], a[2 * m - 2], b[2 * m - 2]);
            mesh.AppendTriangle(a[2 * m - 1], b[2 * m - 2], b[2 * m - 1]);
        }

        AppendCap(mesh, stationVerts[0], m, p.D, isBow: false);
        AppendCap(mesh, stationVerts[^1], m, p.D, isBow: true);

        return mesh;
    }

    /// <summary>首尾封口：以剖面多边形质心扇形三角化。</summary>
    private static void AppendCap(DMesh3 mesh, int[] verts, int m, double depth, bool isBow)
    {
        var loop = new List<int> { verts[0] };
        for (int j = 1; j < m; j++)
        {
            loop.Add(verts[j]);
        }
        loop.Add(verts[2 * m - 1]);
        for (int j = m - 1; j >= 1; j--)
        {
            loop.Add(verts[m - 1 + j]);
        }

        // 扇形中心取剖面多边形质心（中心线点在边界上，会导致封口三角形退化）
        double area2 = 0, cy = 0, cz = 0;
        for (int k = 0; k < loop.Count; k++)
        {
            var p0 = mesh.GetVertex(loop[k]);
            var p1 = mesh.GetVertex(loop[(k + 1) % loop.Count]);
            var cross = p0.y * p1.z - p1.y * p0.z;
            area2 += cross;
            cy += (p0.y + p1.y) * cross;
            cz += (p0.z + p1.z) * cross;
        }

        var area = area2 * 0.5;
        var x = mesh.GetVertex(verts[0]).x;
        var centerY = Math.Abs(area) > 1e-12 ? cy / (6 * area) : 0;
        var centerZ = Math.Abs(area) > 1e-12 ? cz / (6 * area) : depth / 2;
        var center = mesh.AppendVertex(new Vector3d(x, centerY, centerZ));

        for (int k = 0; k < loop.Count; k++)
        {
            var v0 = loop[k];
            var v1 = loop[(k + 1) % loop.Count];
            if (isBow)
            {
                mesh.AppendTriangle(center, v0, v1);
            }
            else
            {
                mesh.AppendTriangle(center, v1, v0);
            }
        }
    }
}
