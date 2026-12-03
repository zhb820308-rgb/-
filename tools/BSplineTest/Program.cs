using HullParametricSystem.Core.Engine;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Geometry;

// B 样条引擎自测（功能点 3-1）：插值精度、C² 连续性、导数、采样与按 X 反查。
int passed = 0;
int failed = 0;

void Check(string name, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  [PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [FAIL] {name} -> {ex.GetType().Name}: {ex.Message}");
        failed++;
    }
}

void Expect<T>(string name, Action action) where T : Exception
{
    try
    {
        action();
        Console.WriteLine($"  [FAIL] {name} -> 未抛出 {typeof(T).Name}");
        failed++;
    }
    catch (T ex)
    {
        var code = ex is AppException appEx ? appEx.Code : "-";
        Console.WriteLine($"  [PASS] {name} -> {ex.GetType().Name}({code}): {ex.Message}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [FAIL] {name} -> 期望 {typeof(T).Name}，实际 {ex.GetType().Name}: {ex.Message}");
        failed++;
    }
}

void Near(string name, double actual, double expected, double tol)
{
    if (Math.Abs(actual - expected) > tol)
    {
        Console.WriteLine($"  [FAIL] {name} -> 实际 {actual:G6}，期望 {expected:G6}（容差 {tol:G2}）");
        failed++;
    }
    else
    {
        Console.WriteLine($"  [PASS] {name} -> {actual:G6}");
        passed++;
    }
}

Console.WriteLine("== 两点直线 ==");
var line = BSplineInterpolator.InterpolateCubic(new[]
{
    new Point2D(0, 0),
    new Point2D(10, 0),
});
Near("C(0) = 起点", line.Evaluate(0).X, 0.0, 1e-9);
Near("C(0.5) = 中点", line.Evaluate(0.5).X, 5.0, 1e-9);
Near("C(1) = 终点", line.Evaluate(1).X, 10.0, 1e-9);
Near("直线上 y 恒为 0", line.Evaluate(0.37).Y, 0.0, 1e-9);
Check("一阶导 = (10, 0)", () =>
{
    var d = line.Derivative(0.5);
    if (Math.Abs(d.X - 10) > 1e-6 || Math.Abs(d.Y) > 1e-9)
    {
        throw new Exception($"导数不符：({d.X:G6}, {d.Y:G6})");
    }
});

Console.WriteLine("== 共线多点 ==");
var collinear = Enumerable.Range(0, 5)
    .Select(i => new Point2D(i * 2.5, i * 1.5))
    .ToArray();
var collinearCurve = BSplineInterpolator.InterpolateCubic(collinear);
Check("采样 50 点均落在 y = 0.6x 直线上", () =>
{
    foreach (var p in collinearCurve.Sample(50))
    {
        if (Math.Abs(p.Y - 0.6 * p.X) > 1e-8)
        {
            throw new Exception($"点 ({p.X:G6}, {p.Y:G6}) 偏离直线");
        }
    }
});
Check("端点插值准确", () =>
{
    var start = collinearCurve.Evaluate(0);
    var end = collinearCurve.Evaluate(1);
    if (start.DistanceTo(collinear[0]) > 1e-9 || end.DistanceTo(collinear[^1]) > 1e-9)
    {
        throw new Exception($"端点偏差：{start} / {end}");
    }
});

Console.WriteLine("== 半圆插值精度（半径 10，9 个型值点） ==");
var arcPoints = Enumerable.Range(0, 9)
    .Select(i =>
    {
        var angle = Math.PI * i / 8.0;
        return new Point2D(10 * Math.Cos(angle), 10 * Math.Sin(angle));
    })
    .ToArray();
var arc = BSplineInterpolator.InterpolateCubic(arcPoints);
Check("端点插值到 (10,0) 与 (-10,0)", () =>
{
    var start = arc.Evaluate(0);
    var end = arc.Evaluate(1);
    if (start.DistanceTo(new Point2D(10, 0)) > 1e-6 || end.DistanceTo(new Point2D(-10, 0)) > 1e-6)
    {
        throw new Exception($"端点偏差：{start} / {end}");
    }
});
Check("采样 200 点最大径向误差 < 1%", () =>
{
    var maxError = 0.0;
    foreach (var p in arc.Sample(200))
    {
        maxError = Math.Max(maxError, Math.Abs(p.Length - 10.0) / 10.0);
    }
    if (maxError >= 0.01)
    {
        throw new Exception($"最大径向误差 {maxError:P3} ≥ 1%");
    }
    Console.WriteLine($"        （实际最大误差 {maxError:P3}）");
});
Check("过型值点（插值条件）", () =>
{
    foreach (var pt in arcPoints)
    {
        // 找到该点对应参数：直接用 X 反查（半圆 X 单调）
        var recovered = arc.PointAtX(pt.X);
        if (recovered.DistanceTo(pt) > 0.02)
        {
            throw new Exception($"型值点 {pt} 未被曲线通过，实际 {recovered}");
        }
    }
});

Console.WriteLine("== C² 连续性 ==");
Check("内部节点处二阶导连续（跳变随偏移收敛）", () =>
{
    // 在节点两侧取对称偏移，比较二阶导差值。
    // C² 连续 ⇒ 差值应随偏移线性趋近 0；若不连续则趋于常数。
    double MaxJump(double eps)
    {
        var max = 0.0;
        var knots = arc.Knots;
        for (int i = 4; i < knots.Count - 4; i++)
        {
            var u = knots[i];
            if (u <= 1e-9 || u >= 1 - 1e-9)
            {
                continue;
            }
            var left = arc.SecondDerivative(u - eps);
            var right = arc.SecondDerivative(u + eps);
            max = Math.Max(max, (left - right).Length);
        }
        return max;
    }

    var j4 = MaxJump(1e-4);
    var j6 = MaxJump(1e-6);
    var j8 = MaxJump(1e-8);
    Console.WriteLine($"        （跳变：eps=1e-4 → {j4:G4}，1e-6 → {j6:G4}，1e-8 → {j8:G4}）");

    if (j8 > 1e-3)
    {
        throw new Exception($"eps=1e-8 跳变 {j8:G6} 过大，疑似不连续");
    }
    if (j8 > j4 * 0.05)
    {
        throw new Exception($"跳变未随偏移收敛（1e-4:{j4:G4} → 1e-8:{j8:G4}）");
    }
});

Console.WriteLine("== 按 X 反查 ==");
Check("半圆 PointAtX(0) ≈ (0, 10)", () =>
{
    var p = arc.PointAtX(0);
    if (Math.Abs(p.X) > 0.01 || Math.Abs(p.Y - 10) > 0.05)
    {
        throw new Exception($"实际 {p}");
    }
});
Check("单调 X 标记正确", () =>
{
    if (!arc.IsXMonotonic)
    {
        throw new Exception("半圆 X 应单调");
    }
});

Console.WriteLine("== 采样 ==");
Check("Sample(21) 数量与首尾正确", () =>
{
    var samples = arc.Sample(21);
    if (samples.Count != 21)
    {
        throw new Exception($"数量 {samples.Count}");
    }
    if (samples[0].DistanceTo(arc.Evaluate(0)) > 1e-12 ||
        samples[^1].DistanceTo(arc.Evaluate(1)) > 1e-12)
    {
        throw new Exception("首尾采样点不一致");
    }
});

Console.WriteLine("== 异常输入 ==");
Expect<ValidationException>("仅 1 个点抛异常", () =>
    BSplineInterpolator.InterpolateCubic(new[] { new Point2D(0, 0) }));
Expect<ValidationException>("全重合点抛异常", () =>
    BSplineInterpolator.InterpolateCubic(new[]
    {
        new Point2D(5, 5),
        new Point2D(5, 5),
        new Point2D(5, 5),
    }));
Check("相邻重合点被自动去重", () =>
{
    var curve = BSplineInterpolator.InterpolateCubic(new[]
    {
        new Point2D(0, 0),
        new Point2D(0, 0),
        new Point2D(5, 5),
        new Point2D(10, 0),
    });
    if (curve.ControlPoints.Count != 5)
    {
        throw new Exception($"去重后控制点数应为 5，实际 {curve.ControlPoints.Count}");
    }
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
