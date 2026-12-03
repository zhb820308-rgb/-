using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

// 二维切片自测（功能点 4-1）：三视图、任意切片、型值表与 CSV。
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

var modeling = new ModelingService();
var slicer = new SectionSlicerService();

var bulk = new HullParameters
{
    Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};
var model = modeling.Generate(bulk, ModelingResolution.Preview);
var patrol = modeling.Generate(
    new HullParameters { Lpp = 35, B = 6.5, D = 3.6, T = 2.4, CB = 0.45, CM = 0.78, CWP = 0.76, Kpm = 0.62 },
    ModelingResolution.Preview);

Console.WriteLine("== 横剖线图（Body Plan） ==");
Check("散货船 21 条站线", () =>
{
    var body = slicer.GetBodyPlan(model);
    if (body.Count != 21) throw new Exception($"实际 {body.Count} 条");
    if (body.Any(s => s.HalfWidth.Count != 16)) throw new Exception("型线点数不一致");
});
Check("首尾站型线收缩、中间站最大", () =>
{
    var body = slicer.GetBodyPlan(model);
    var mid = body[body.Count / 2];
    if (body[0].MaxHalfWidth >= mid.MaxHalfWidth * 0.1)
    {
        throw new Exception($"尾站半宽 {body[0].MaxHalfWidth:F2} 未收缩");
    }
    if (Math.Abs(mid.MaxHalfWidth - bulk.B / 2) > 0.1)
    {
        throw new Exception($"中间站半宽 {mid.MaxHalfWidth:F2} 应接近 {bulk.B / 2:F2}");
    }
});

Console.WriteLine("== 半宽水线图（Half-Breadth Plan） ==");
var waterlines = slicer.GetWaterlines(model, 8);
Check("8 条水线、每条 21 点", () =>
{
    if (waterlines.Count != 8) throw new Exception($"实际 {waterlines.Count} 条");
    if (waterlines.Any(w => w.Points.Count != 21)) throw new Exception("水线点数不一致");
});
Check("水线高度递增且不超过设计吃水", () =>
{
    for (int i = 0; i < waterlines.Count; i++)
    {
        if (waterlines[i].Z <= 0 || waterlines[i].Z > bulk.T + 1e-9)
        {
            throw new Exception($"第 {i} 条水线高度 {waterlines[i].Z:F2} 越界");
        }
        if (i > 0 && waterlines[i].Z <= waterlines[i - 1].Z)
        {
            throw new Exception("水线高度未递增");
        }
    }
});
Check("水线半宽不超过型宽一半", () =>
{
    foreach (var w in waterlines)
    {
        if (w.MaxHalfBreadth > bulk.B / 2 + 1e-6)
        {
            throw new Exception($"半宽 {w.MaxHalfBreadth:F3} 超过 {bulk.B / 2:F3}");
        }
    }
});
Check("设计水线面积与 CWP·B·Lpp 同量级", () =>
{
    var design = slicer.SliceAtZ(model, bulk.T);
    var expected = bulk.CWP * bulk.B * bulk.Lpp;
    var error = Math.Abs(design.WaterplaneArea - expected) / expected;
    Console.WriteLine($"        （水线面积 {design.WaterplaneArea:N0} m²，CWP·B·Lpp {expected:N0} m²，偏差 {error:P1}）");
    if (error > 0.3)
    {
        throw new Exception($"偏差 {error:P1} 超过 30%");
    }
});

Console.WriteLine("== 纵剖线图（Sheer Plan） ==");
var buttocks = slicer.GetButtocks(model, 5);
Check("5 条纵剖线", () =>
{
    if (buttocks.Count != 5) throw new Exception($"实际 {buttocks.Count} 条");
    if (buttocks.Any(b => b.Points.Count < 3)) throw new Exception("纵剖线点数过少");
    if (buttocks.Any(b => b.Points.Count > 21)) throw new Exception("纵剖线点数超过站数");
});
Check("靠外的纵剖线在首尾无交点（点数更少）", () =>
{
    if (buttocks[^1].Points.Count >= buttocks[0].Points.Count)
    {
        throw new Exception($"外侧 {buttocks[^1].Points.Count} 点，内侧 {buttocks[0].Points.Count} 点");
    }
});
Check("巡逻艇外侧纵剖线点数明显减少", () =>
{
    var p = slicer.GetButtocks(patrol, 5);
    Console.WriteLine($"        （巡逻艇纵剖线点数：{string.Join(", ", p.Select(b => b.Points.Count))}）");
    if (p[^1].Points.Count >= 21)
    {
        throw new Exception("瘦削船型外侧纵剖线应缺少首尾交点");
    }
});

Console.WriteLine("== 任意位置切片 ==");
Check("x = Lpp/2 剖面面积与中间站一致", () =>
{
    var mid = slicer.SliceAtX(model, bulk.Lpp / 2);
    var station = model.Sections[model.Sections.Count / 2];
    var error = Math.Abs(mid.Area - station.Area) / station.Area;
    if (error > 0.01) throw new Exception($"面积偏差 {error:P2}");
});
Check("x = 0 返回尾站剖面", () =>
{
    var sec = slicer.SliceAtX(model, 0);
    if (sec.X != model.Sections[0].X) throw new Exception("未返回尾站");
});
Check("z = 0 水线半宽全为 0", () =>
{
    var wl = slicer.SliceAtZ(model, 0);
    if (wl.MaxHalfBreadth > 1e-9) throw new Exception($"半宽 {wl.MaxHalfBreadth:G3}");
});
Check("z = D 水线半宽等于各站甲板半宽", () =>
{
    var wl = slicer.SliceAtZ(model, bulk.D);
    var deckMax = model.Sections.Max(s => s.HalfWidth[^1].Y);
    if (Math.Abs(wl.MaxHalfBreadth - deckMax) > 1e-6)
    {
        throw new Exception($"水线半宽 {wl.MaxHalfBreadth:F3}，甲板最大半宽 {deckMax:F3}");
    }
});
Expect<ValidationException>("x 越界抛 40001", () => slicer.SliceAtX(model, bulk.Lpp + 1));
Expect<ValidationException>("z 越界抛 40001", () => slicer.SliceAtZ(model, bulk.D + 1));

Console.WriteLine("== 标准型值表 ==");
var table = slicer.GetOffsetTable(model, 8);
Check("矩阵维度 21 × 8", () =>
{
    if (table.HalfWidths.GetLength(0) != 21 || table.HalfWidths.GetLength(1) != 8)
    {
        throw new Exception($"实际 {table.HalfWidths.GetLength(0)} × {table.HalfWidths.GetLength(1)}");
    }
});
Check("中间站半宽随水线高度单调不减", () =>
{
    var row = 10;
    var seq = string.Join(", ", Enumerable.Range(0, 8).Select(j => table.HalfWidths[row, j].ToString("F4")));
    Console.WriteLine($"        （中间站半宽：{seq}）");
    for (int j = 1; j < 8; j++)
    {
        if (table.HalfWidths[row, j] < table.HalfWidths[row, j - 1] - 1e-9)
        {
            throw new Exception($"第 {j} 条水线半宽 {table.HalfWidths[row, j]:F6} 小于前一条 {table.HalfWidths[row, j - 1]:F6}");
        }
    }
});
Check("CSV 含表头 + 21 行数据", () =>
{
    var csv = table.ToCsv();
    var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    if (lines.Length != 22) throw new Exception($"实际 {lines.Length} 行");
    if (!lines[0].Contains("站号")) throw new Exception("缺少表头");
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
