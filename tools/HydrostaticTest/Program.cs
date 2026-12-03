using System.Diagnostics;
using HullParametricSystem.Core.Engine;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

// 静水力自测（功能点 5-1）：箱形船解析解对照、母型船系数一致性、全吃水曲线与性能。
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

void Near(string name, double actual, double expected, double relTolerance, string unit = "")
{
    var error = Math.Abs(actual - expected) / Math.Abs(expected);
    if (error > relTolerance)
    {
        Console.WriteLine($"  [FAIL] {name} -> 实际 {actual:G6}{unit}，期望 {expected:G6}{unit}（误差 {error:P2} > {relTolerance:P1}）");
        failed++;
    }
    else
    {
        Console.WriteLine($"  [PASS] {name} -> {actual:G6}{unit}（误差 {error:P2}）");
        passed++;
    }
}

var modeling = new ModelingService();
var hydro = new HydrostaticService();

Console.WriteLine("== 标准箱形船（解析解对照） ==");
// CB=CM=CWP=1 超出校验范围（CP=1），直接调用几何引擎绕过校验，验证积分算法本身
var boxParams = new HullParameters
{
    Lpp = 100, B = 20, D = 10, T = 6,
    CB = 1.0, CM = 1.0, CWP = 1.0, Kpm = 1.0, Beta = 0,
};
var boxModel = HullSurfaceBuilder.Build(boxParams, ModelingResolution.High);
var box = hydro.Calculate(boxModel, 6);

Near("排水体积 ∇ vs L·B·T", box.Volume, 12000, 0.01, " m³");
Near("浮心高度 KB vs T/2", box.KB, 3.0, 0.02, " m");
Near("横稳心半径 BM_T vs B²/(12T)", box.BMT, 400.0 / 72.0, 0.02, " m");
Near("水线面面积 A_W vs L·B", box.WaterplaneArea, 2000, 0.02, " m²");
Near("浮心纵向位置 LCB vs L/2", box.LCB, 50, 0.01, " m");
Near("漂心纵向位置 LCF vs L/2", box.LCF, 50, 0.01, " m");
Check("箱形船 Cb ≈ 1.0", () =>
{
    if (Math.Abs(box.Cb - 1.0) > 0.02) throw new Exception($"Cb = {box.Cb:F4}");
});

Console.WriteLine("== 4 类母型船 ==");
var templates = new (string Name, HullParameters Params)[]
{
    ("散货船", new HullParameters { Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70 }),
    ("集装箱船", new HullParameters { Lpp = 230, B = 32, D = 19, T = 12, CB = 0.68, CM = 0.985, CWP = 0.80, Kpm = 0.75 }),
    ("巡逻艇", new HullParameters { Lpp = 35, B = 6.5, D = 3.6, T = 2.4, CB = 0.45, CM = 0.78, CWP = 0.76, Kpm = 0.62 }),
    ("工程船", new HullParameters { Lpp = 90, B = 20, D = 7.5, T = 5.5, CB = 0.78, CM = 0.99, CWP = 0.85, Kpm = 0.68 }),
};

var results = new Dictionary<string, HydrostaticResult>();
foreach (var (name, p) in templates)
{
    var model = modeling.Generate(p, ModelingResolution.High);
    var r = hydro.Calculate(model, p.T);
    results[name] = r;

    Check($"{name} 排水体积与 CB·B·T·Lpp 一致", () =>
    {
        var expected = p.CB * p.B * p.T * p.Lpp;
        var error = Math.Abs(r.Volume - expected) / expected;
        if (error > 0.03) throw new Exception($"∇ {r.Volume:N0}，期望 {expected:N0}，误差 {error:P2}");
    });
    Check($"{name} 实际 Cb ≈ 输入 CB", () =>
    {
        if (Math.Abs(r.Cb - p.CB) / p.CB > 0.03) throw new Exception($"Cb {r.Cb:F4} vs {p.CB:F4}");
    });
    // 注：模型水线面积由 SAC（CP）控制，CWP 仅作输入校验参数，故只要求同量级
    Check($"{name} 实际 Cwp 与输入 CWP 同量级（±35%）", () =>
    {
        var error = Math.Abs(r.Cwp - p.CWP) / p.CWP;
        if (error > 0.35) throw new Exception($"Cwp {r.Cwp:F4} vs {p.CWP:F4}，误差 {error:P1}");
    });
    Check($"{name} LCB 位于船中附近（±5%Lpp）", () =>
    {
        if (Math.Abs(r.LCB - p.Lpp / 2) > 0.05 * p.Lpp)
        {
            throw new Exception($"LCB {r.LCB:F2}，船中 {p.Lpp / 2:F2}");
        }
    });
    Check($"{name} KB ∈ (0.4T, 0.7T)", () =>
    {
        if (r.KB <= 0.4 * p.T || r.KB >= 0.7 * p.T) throw new Exception($"KB {r.KB:F2}，T {p.T:F2}");
    });
    Check($"{name} BM_T / MTC / 湿表面积为正", () =>
    {
        if (r.BMT <= 0 || r.MTC <= 0 || r.WettedSurface <= 0)
        {
            throw new Exception($"BM_T {r.BMT:F3}, MTC {r.MTC:F3}, S_W {r.WettedSurface:F1}");
        }
    });
}

Console.WriteLine("== 公式一致性 ==");
var bulkResult = results["散货船"];
Check("TPC = 1.025·A_W/100", () =>
{
    var expected = 1.025 * bulkResult.WaterplaneArea / 100;
    if (Math.Abs(bulkResult.TPC - expected) > 1e-9) throw new Exception($"{bulkResult.TPC} vs {expected}");
});
Check("Δ = 1.025·∇", () =>
{
    var expected = 1.025 * bulkResult.Volume;
    if (Math.Abs(bulkResult.Displacement - expected) > 1e-6) throw new Exception($"{bulkResult.Displacement} vs {expected}");
});
Check("BM_T = I_T/∇", () =>
{
    var expected = bulkResult.IT / bulkResult.Volume;
    if (Math.Abs(bulkResult.BMT - expected) > 1e-9) throw new Exception($"{bulkResult.BMT} vs {expected}");
});
Check("MTC = Δ·BM_L/(100·Lpp)", () =>
{
    var expected = bulkResult.Displacement * bulkResult.BML / (100 * 180);
    if (Math.Abs(bulkResult.MTC - expected) > 1e-9) throw new Exception($"{bulkResult.MTC} vs {expected}");
});
Check("打印散货船设计吃水静水力摘要", () =>
{
    Console.WriteLine($"        ∇={bulkResult.Volume:N0} m³  Δ={bulkResult.Displacement:N0} t  KB={bulkResult.KB:F2} m");
    Console.WriteLine($"        BM_T={bulkResult.BMT:F2} m  LCB={bulkResult.LCB:F2} m  LCF={bulkResult.LCF:F2} m");
    Console.WriteLine($"        A_W={bulkResult.WaterplaneArea:N0} m²  TPC={bulkResult.TPC:F2} t/cm  MTC={bulkResult.MTC:F2} t·m/cm");
});

Console.WriteLine("== 全吃水梯度曲线 ==");
var bulkModel = modeling.Generate(templates[0].Params, ModelingResolution.High);
var curves = hydro.CalculateCurves(bulkModel, 12);
Check("12 个吃水梯度", () =>
{
    if (curves.Count != 12) throw new Exception($"实际 {curves.Count}");
});
Check("吃水范围 0.2D ~ 0.95D", () =>
{
    if (Math.Abs(curves[0].Draft - 0.2 * 16) > 1e-6) throw new Exception($"首点 {curves[0].Draft}");
    if (Math.Abs(curves[^1].Draft - 0.95 * 16) > 1e-6) throw new Exception($"末点 {curves[^1].Draft}");
});
Check("排水体积随吃水单调递增", () =>
{
    for (int i = 1; i < curves.Count; i++)
    {
        if (curves[i].Volume <= curves[i - 1].Volume)
        {
            throw new Exception($"第 {i} 点 {curves[i].Volume:F1} ≤ 前一点 {curves[i - 1].Volume:F1}");
        }
    }
});
Check("KB 随吃水单调递增", () =>
{
    for (int i = 1; i < curves.Count; i++)
    {
        if (curves[i].KB < curves[i - 1].KB - 1e-6)
        {
            throw new Exception($"第 {i} 点 KB {curves[i].KB:F3} < 前一点 {curves[i - 1].KB:F3}");
        }
    }
});

Console.WriteLine("== 边界与性能 ==");
Expect<ValidationException>("吃水为 0 抛 40001", () => hydro.Calculate(bulkModel, 0));
Expect<ValidationException>("吃水超过型深抛 40001", () => hydro.Calculate(bulkModel, 16.5));
Expect<ValidationException>("梯度数量不足抛 40001", () => hydro.CalculateCurves(bulkModel, 1));

Check("单吃水计算 < 200 ms", () =>
{
    var sw = Stopwatch.StartNew();
    hydro.Calculate(bulkModel, 11);
    sw.Stop();
    Console.WriteLine($"        （耗时 {sw.ElapsedMilliseconds} ms）");
    if (sw.ElapsedMilliseconds >= 200) throw new Exception($"{sw.ElapsedMilliseconds} ms");
});
Check("全吃水 12 梯度 < 2 s", () =>
{
    var sw = Stopwatch.StartNew();
    hydro.CalculateCurves(bulkModel, 12);
    sw.Stop();
    Console.WriteLine($"        （耗时 {sw.ElapsedMilliseconds} ms）");
    if (sw.ElapsedMilliseconds >= 2000) throw new Exception($"{sw.ElapsedMilliseconds} ms");
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
