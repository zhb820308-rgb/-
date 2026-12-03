using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Geometry;
using MathNet.Numerics.LinearAlgebra;

namespace HullParametricSystem.Core.Engine;

/// <summary>
/// 三次 B 样条曲线（clamped：端点插值，节点向量两端各重复 degree+1 次），C² 连续。
/// 支持任意参数求值、一阶/二阶导数、等参数采样与按 X 反查（X 单调时）。
/// </summary>
public sealed class BSplineCurve
{
    internal BSplineCurve(int degree, Point2D[] controlPoints, double[] knots)
    {
        Degree = degree;
        ControlPoints = controlPoints;
        Knots = knots;
        IsXMonotonic = CheckXMonotonic();
    }

    public int Degree { get; }

    public IReadOnlyList<Point2D> ControlPoints { get; }

    public IReadOnlyList<double> Knots { get; }

    /// <summary>采样检查 X 是否单调（用于按 X 反查型值）。</summary>
    public bool IsXMonotonic { get; }

    /// <summary>在参数 u ∈ [0,1] 处求值。</summary>
    public Point2D Evaluate(double u)
    {
        u = Math.Clamp(u, 0.0, 1.0);
        return DeBoor(Degree, ControlPoints, Knots, u);
    }

    /// <summary>一阶导数 C'(u)。</summary>
    public Point2D Derivative(double u) => EvaluateDerivative(1, u);

    /// <summary>二阶导数 C''(u)。</summary>
    public Point2D SecondDerivative(double u) => EvaluateDerivative(2, u);

    /// <summary>按等参数间隔采样 count 个点（含首尾）。</summary>
    public IReadOnlyList<Point2D> Sample(int count)
    {
        if (count < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "采样点数至少为 2");
        }

        var result = new Point2D[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = Evaluate((double)i / (count - 1));
        }
        return result;
    }

    /// <summary>按等弧长采样 count 个点（含首尾），使曲率大处采样更密。</summary>
    public IReadOnlyList<Point2D> SampleByArcLength(int count)
    {
        if (count < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "采样点数至少为 2");
        }

        const int dense = 600;
        var pts = new Point2D[dense + 1];
        var lens = new double[dense + 1];
        pts[0] = Evaluate(0);
        for (int i = 1; i <= dense; i++)
        {
            pts[i] = Evaluate((double)i / dense);
            lens[i] = lens[i - 1] + pts[i].DistanceTo(pts[i - 1]);
        }

        var total = lens[dense];
        if (total <= 1e-12)
        {
            return Sample(count);
        }

        var result = new Point2D[count];
        result[0] = pts[0];
        result[count - 1] = pts[dense];

        var j = 0;
        for (int k = 1; k < count - 1; k++)
        {
            var target = total * k / (count - 1);
            while (j < dense - 1 && lens[j + 1] < target)
            {
                j++;
            }
            var span = Math.Max(lens[j + 1] - lens[j], 1e-12);
            result[k] = Point2D.Lerp(pts[j], pts[j + 1], (target - lens[j]) / span);
        }

        return result;
    }

    /// <summary>按 X 坐标二分反查参数 u（要求 X 单调）。</summary>
    public double ParameterAtX(double x)
    {
        if (!IsXMonotonic)
        {
            throw new ValidationException("曲线 X 坐标非单调，无法按 X 反查");
        }

        var increasing = ControlPoints[^1].X >= ControlPoints[0].X;
        double lo = 0.0, hi = 1.0;
        for (int i = 0; i < 80; i++)
        {
            var mid = (lo + hi) * 0.5;
            var xm = Evaluate(mid).X;
            if (increasing ? xm < x : xm > x)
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

    /// <summary>按 X 求曲线上的点。</summary>
    public Point2D PointAtX(double x) => Evaluate(ParameterAtX(x));

    private Point2D EvaluateDerivative(int order, double u)
    {
        u = Math.Clamp(u, 0.0, 1.0);
        if (u >= 1.0)
        {
            u = 1.0 - 1e-12; // 端点取左极限
        }

        var p = Degree;
        IReadOnlyList<Point2D> ctrl = ControlPoints;
        IReadOnlyList<double> knots = Knots;

        for (int k = 0; k < order; k++)
        {
            (ctrl, knots) = Differentiate(p, ctrl, knots);
            p--;
        }

        return DeBoor(p, ctrl, knots, u);
    }

    private bool CheckXMonotonic()
    {
        const int samples = 100;
        var prev = Evaluate(0).X;
        var sign = 0;
        for (int i = 1; i <= samples; i++)
        {
            var x = Evaluate((double)i / samples).X;
            var diff = x - prev;
            if (Math.Abs(diff) > 1e-12)
            {
                var s = Math.Sign(diff);
                if (sign == 0)
                {
                    sign = s;
                }
                else if (s != sign)
                {
                    return false;
                }
            }
            prev = x;
        }
        return true;
    }

    // ---- B 样条数值核心 ----

    /// <summary>降阶：新控制点 Q_i = p * (d_{i+1} - d_i) / (u_{i+p+1} - u_{i+1})，节点向量去掉首尾各一个。</summary>
    private static (Point2D[] Ctrl, double[] Knots) Differentiate(
        int p, IReadOnlyList<Point2D> ctrl, IReadOnlyList<double> knots)
    {
        var count = ctrl.Count - 1;
        var q = new Point2D[count];
        for (int i = 0; i < count; i++)
        {
            var denom = knots[i + p + 1] - knots[i + 1];
            q[i] = denom > 0
                ? new Point2D(
                    p * (ctrl[i + 1].X - ctrl[i].X) / denom,
                    p * (ctrl[i + 1].Y - ctrl[i].Y) / denom)
                : new Point2D(0, 0);
        }

        var kq = new double[knots.Count - 2];
        for (int i = 0; i < kq.Length; i++)
        {
            kq[i] = knots[i + 1];
        }

        return (q, kq);
    }

    /// <summary>de Boor 算法求值。</summary>
    private static Point2D DeBoor(int p, IReadOnlyList<Point2D> ctrl, IReadOnlyList<double> knots, double u)
    {
        if (u >= 1.0)
        {
            return ctrl[^1]; // clamped 端点
        }

        var span = FindSpan(p, ctrl.Count, knots, u);
        var d = new Point2D[p + 1];
        for (int j = 0; j <= p; j++)
        {
            d[j] = ctrl[span - p + j];
        }

        for (int r = 1; r <= p; r++)
        {
            for (int j = p; j >= r; j--)
            {
                var denom = knots[span + 1 + j - r] - knots[span - p + j];
                var alpha = denom > 0 ? (u - knots[span - p + j]) / denom : 0.0;
                d[j] = Point2D.Lerp(d[j - 1], d[j], alpha);
            }
        }

        return d[p];
    }

    /// <summary>二分查找 u 所在节点区间。</summary>
    private static int FindSpan(int p, int ctrlCount, IReadOnlyList<double> knots, double u)
    {
        if (u >= knots[ctrlCount])
        {
            return ctrlCount - 1;
        }

        int low = p, high = ctrlCount;
        var mid = (low + high) / 2;
        while (u < knots[mid] || u >= knots[mid + 1])
        {
            if (u < knots[mid])
            {
                high = mid;
            }
            else
            {
                low = mid;
            }
            mid = (low + high) / 2;
        }
        return mid;
    }
}

/// <summary>三次 B 样条插值构造器（弦长参数化 + 自然边界条件）。</summary>
public static class BSplineInterpolator
{
    /// <summary>
    /// 构造通过给定型值点的三次 B 样条曲线（clamped，C² 连续），采用弦长参数化。
    /// </summary>
    public static BSplineCurve InterpolateCubic(IReadOnlyList<Point2D> points) =>
        InterpolateCubic(points, null);

    /// <summary>
    /// 构造通过给定型值点的三次 B 样条曲线（clamped，C² 连续）。
    /// </summary>
    /// <param name="points">型值点序列（按顺序，至少 2 个不重合点；相邻重合点自动去重）。</param>
    /// <param name="parameters">
    /// 可选的自定义参数值（与 points 等长、严格递增）。传 null 时使用弦长参数化。
    /// 若参数与某坐标分量成线性关系（如 u = z/D），B 样条的线性精度可保证该分量严格单调。
    /// </param>
    public static BSplineCurve InterpolateCubic(IReadOnlyList<Point2D> points, IReadOnlyList<double>? parameters)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (parameters is not null && parameters.Count != points.Count)
        {
            throw new ValidationException("参数数量与型值点数量不一致");
        }

        var (pts, prm) = RemoveConsecutiveDuplicates(points, parameters);
        if (pts.Count < 2)
        {
            throw new ValidationException("型值点数量不足（至少需要 2 个不重合点）");
        }

        const int p = 3;
        var n = pts.Count - 1;          // 型值点最大索引
        var ctrlCount = n + p;          // 控制点数 = n + 3

        // 1. 参数化
        var u = new double[n + 1];
        if (prm is null)
        {
            // 弦长参数化
            var total = 0.0;
            for (int i = 1; i <= n; i++)
            {
                total += pts[i].DistanceTo(pts[i - 1]);
                u[i] = total;
            }
            if (total <= 0)
            {
                throw new ValidationException("型值点重合，无法构造曲线");
            }
            for (int i = 0; i <= n; i++)
            {
                u[i] /= total;
            }
        }
        else
        {
            // 自定义参数：归一化到 [0,1] 并要求严格递增
            var u0 = prm[0];
            var u1 = prm[^1];
            if (u1 - u0 <= 1e-12)
            {
                throw new ValidationException("参数区间退化，无法构造曲线");
            }

            for (int i = 0; i <= n; i++)
            {
                u[i] = (prm[i] - u0) / (u1 - u0);
                if (i > 0 && u[i] <= u[i - 1] + 1e-12)
                {
                    throw new ValidationException("参数必须严格递增");
                }
            }
        }

        // 2. clamped 节点向量：两端各重复 4 次，内部节点取参数值
        var knots = new double[ctrlCount + p + 1];
        for (int i = 0; i <= p; i++)
        {
            knots[i] = 0.0;
        }
        for (int i = p + 1; i <= ctrlCount - 1; i++)
        {
            knots[i] = u[i - p];
        }
        for (int i = ctrlCount; i < knots.Length; i++)
        {
            knots[i] = 1.0;
        }

        // 3. 插值方程组：N(u_j) · d = P_j（j=0..n-1），加自然边界条件
        var a = Matrix<double>.Build.Dense(ctrlCount, ctrlCount);
        var bx = Vector<double>.Build.Dense(ctrlCount);
        var by = Vector<double>.Build.Dense(ctrlCount);

        for (int j = 0; j < n; j++)
        {
            for (int i = 0; i < ctrlCount; i++)
            {
                a[j, i] = Basis(i, p, u[j], knots);
            }
            bx[j] = pts[j].X;
            by[j] = pts[j].Y;
        }

        // 端点 u=1 处基函数退化，直接约束最后一个控制点（clamped）
        a[n, ctrlCount - 1] = 1.0;
        bx[n] = pts[n].X;
        by[n] = pts[n].Y;

        // 自然边界：两端二阶导为 0
        a[n + 1, 0] = 1.0;
        a[n + 1, 1] = -2.0;
        a[n + 1, 2] = 1.0;
        a[n + 2, ctrlCount - 3] = 1.0;
        a[n + 2, ctrlCount - 2] = -2.0;
        a[n + 2, ctrlCount - 1] = 1.0;

        var dx = a.Solve(bx);
        var dy = a.Solve(by);

        var ctrl = new Point2D[ctrlCount];
        for (int i = 0; i < ctrlCount; i++)
        {
            ctrl[i] = new Point2D(dx[i], dy[i]);
        }

        return new BSplineCurve(p, ctrl, knots);
    }

    /// <summary>Cox-de Boor 基函数 N_{i,p}(u)。</summary>
    private static double Basis(int i, int p, double u, IReadOnlyList<double> knots)
    {
        if (p == 0)
        {
            return u >= knots[i] && u < knots[i + 1] ? 1.0 : 0.0;
        }

        var left = 0.0;
        var d1 = knots[i + p] - knots[i];
        if (d1 > 0)
        {
            left = (u - knots[i]) / d1 * Basis(i, p - 1, u, knots);
        }

        var right = 0.0;
        var d2 = knots[i + p + 1] - knots[i + 1];
        if (d2 > 0)
        {
            right = (knots[i + p + 1] - u) / d2 * Basis(i + 1, p - 1, u, knots);
        }

        return left + right;
    }

    private static (List<Point2D> Points, List<double>? Parameters) RemoveConsecutiveDuplicates(
        IReadOnlyList<Point2D> points, IReadOnlyList<double>? parameters)
    {
        var pts = new List<Point2D>(points.Count);
        var prm = parameters is null ? null : new List<double>(points.Count);

        for (int i = 0; i < points.Count; i++)
        {
            if (pts.Count == 0 || pts[^1].DistanceTo(points[i]) > 1e-9)
            {
                pts.Add(points[i]);
                prm?.Add(parameters![i]);
            }
        }

        return (pts, prm);
    }
}
