using System.Diagnostics;
using g3;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

// 三维建模自测（功能点 3-2）：网格闭合、包围盒、排水体积、型线面积、分辨率与性能。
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

bool IsClosed(DMesh3 mesh)
{
    var edges = new Dictionary<(int, int), int>();
    foreach (var tid in mesh.TriangleIndices())
    {
        var t = mesh.GetTriangle(tid);
        AddEdge(t.a, t.b);
        AddEdge(t.b, t.c);
        AddEdge(t.c, t.a);
    }
    return edges.Count > 0 && edges.Values.All(c => c == 2);

    void AddEdge(int a, int b)
    {
        var key = a < b ? (a, b) : (b, a);
        edges[key] = edges.GetValueOrDefault(key) + 1;
    }
}

bool IsOriented(DMesh3 mesh)
{
    var balance = new Dictionary<(int, int), int>();
    foreach (var tid in mesh.TriangleIndices())
    {
        var t = mesh.GetTriangle(tid);
        Add(t.a, t.b);
        Add(t.b, t.c);
        Add(t.c, t.a);
    }
    return balance.Values.All(v => v == 0);

    void Add(int a, int b)
    {
        var key = a < b ? (a, b) : (b, a);
        balance[key] = balance.GetValueOrDefault(key) + (a < b ? 1 : -1);
    }
}

double IntegratedVolume(HullModel model)
{
    var secs = model.Sections;
    var volume = 0.0;
    for (int i = 0; i < secs.Count - 1; i++)
    {
        var dx = secs[i + 1].X - secs[i].X;
        volume += (secs[i].Area + secs[i + 1].Area) / 2 * dx;
    }
    return volume;
}

// 完整船体体积：用与网格同一套型线采样点做多边形面积分（排除曲线形状假设的影响）
double IntegratedFullVolume(HullModel model)
{
    var secs = model.Sections;
    var volume = 0.0;
    for (int i = 0; i < secs.Count - 1; i++)
    {
        var dx = secs[i + 1].X - secs[i].X;
        volume += (SectionFullArea(secs[i].HalfWidth) + SectionFullArea(secs[i + 1].HalfWidth)) / 2 * dx;
    }
    return volume;
}

double SectionFullArea(IReadOnlyList<HullParametricSystem.Core.Geometry.Point2D> halfWidth)
{
    // 半剖面多边形 (z,y)：(0,0) → 型线 → (D,0)，面积 = ∫y dz；完整剖面面积 = 2×
    var pts = new List<HullParametricSystem.Core.Geometry.Point2D> { new(0, 0) };
    pts.AddRange(halfWidth);
    pts.Add(new HullParametricSystem.Core.Geometry.Point2D(halfWidth[^1].X, 0));

    // 鞋带公式：|Σ| = 2 × 半剖面面积 = 完整剖面面积（左右对称）
    double area = 0;
    for (int i = 0; i < pts.Count; i++)
    {
        var p0 = pts[i];
        var p1 = pts[(i + 1) % pts.Count];
        area += p0.X * p1.Y - p1.X * p0.Y;
    }
    return Math.Abs(area);
}

var service = new ModelingService();

var templates = new (string Name, HullParameters Params)[]
{
    ("散货船", new HullParameters { Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70 }),
    ("集装箱船", new HullParameters { Lpp = 230, B = 32, D = 19, T = 12, CB = 0.68, CM = 0.985, CWP = 0.80, Kpm = 0.75 }),
    ("巡逻艇", new HullParameters { Lpp = 35, B = 6.5, D = 3.6, T = 2.4, CB = 0.45, CM = 0.78, CWP = 0.76, Kpm = 0.62 }),
    ("工程船", new HullParameters { Lpp = 90, B = 20, D = 7.5, T = 5.5, CB = 0.78, CM = 0.99, CWP = 0.85, Kpm = 0.68 }),
};

Console.WriteLine("== 4 类母型船建模 ==");
var models = new Dictionary<string, HullModel>();
foreach (var (name, p) in templates)
{
    Check($"{name} 生成网格", () =>
    {
        var model = service.Generate(p, ModelingResolution.Preview);
        models[name] = model;
        if (model.Mesh.VertexCount == 0 || model.Mesh.TriangleCount == 0)
        {
            throw new Exception("网格为空");
        }
    });
}

Console.WriteLine("== 网格拓扑 ==");
foreach (var (name, model) in models)
{
    Check($"{name} 网格闭合（每条边被 2 个三角形共享）", () =>
    {
        if (!IsClosed(model.Mesh))
        {
            throw new Exception("存在非流形边或边界边");
        }
    });
    Check($"{name} 网格定向一致（法线朝外）", () =>
    {
        if (!IsOriented(model.Mesh))
        {
            throw new Exception("相邻三角形共享边方向不一致");
        }
    });
}

Console.WriteLine("== 包围盒 ==");
foreach (var (name, model) in models)
{
    Check($"{name} 包围盒在 Lpp × B × D 内", () =>
    {
        var p = model.Parameters;
        var b = model.Bounds;
        if (b.Min.x < -1e-6 || b.Max.x > p.Lpp + 1e-6)
        {
            throw new Exception($"x 越界：[{b.Min.x:F3}, {b.Max.x:F3}]");
        }
        if (b.Min.y < -p.B / 2 - 1e-6 || b.Max.y > p.B / 2 + 1e-6)
        {
            throw new Exception($"y 越界：[{b.Min.y:F3}, {b.Max.y:F3}]");
        }
        if (b.Min.z < -1e-6 || b.Max.z > p.D + 1e-6)
        {
            throw new Exception($"z 越界：[{b.Min.z:F3}, {b.Max.z:F3}]");
        }
    });
}

Console.WriteLine("== 排水体积（型线面积积分 vs CB·B·T·Lpp） ==");
foreach (var (name, model) in models)
{
    Check($"{name} 型线积分体积误差 < 2%", () =>
    {
        var p = model.Parameters;
        var expected = p.CB * p.B * p.T * p.Lpp;
        var actual = IntegratedVolume(model);
        var error = Math.Abs(actual - expected) / expected;
        Console.WriteLine($"        （型线积分 {actual:N0} m³，期望 {expected:N0} m³，误差 {error:P2}）");
        if (error >= 0.02)
        {
            throw new Exception($"体积误差 {error:P2} ≥ 2%");
        }
    });
}

Console.WriteLine("== 网格体积（应与完整船体体积一致，含干舷） ==");
foreach (var (name, model) in models)
{
    Check($"{name} Preview 网格体积误差 < 5%", () =>
    {
        var expected = IntegratedFullVolume(model);
        var actual = model.DisplacementVolume;
        var error = Math.Abs(actual - expected) / expected;
        Console.WriteLine($"        （网格 {actual:N0} m³，完整船体 {expected:N0} m³，误差 {error:P2}）");
        if (error >= 0.05)
        {
            throw new Exception($"误差 {error:P2} ≥ 5%");
        }
    });
}
Check("High 网格体积误差 < 2%", () =>
{
    var high = service.Generate(templates[0].Params, ModelingResolution.High);
    var expected = IntegratedFullVolume(high);
    var actual = high.DisplacementVolume;
    var error = Math.Abs(actual - expected) / expected;
    Console.WriteLine($"        （High 网格 {actual:N0} m³，完整船体 {expected:N0} m³，误差 {error:P2}）");
    if (error >= 0.02)
    {
        throw new Exception($"误差 {error:P2} ≥ 2%");
    }
});

Console.WriteLine("== 型线面积（中间站应等于 CM·B·T） ==");
foreach (var (name, model) in models)
{
    Check($"{name} 平行中体站面积匹配", () =>
    {
        var p = model.Parameters;
        var target = p.CM * p.B * p.T;
        var mid = model.Sections[model.Sections.Count / 2];
        var error = Math.Abs(mid.Area - target) / target;
        if (error > 0.01)
        {
            throw new Exception($"中间站面积 {mid.Area:F2}，目标 {target:F2}，误差 {error:P2}");
        }
    });
}

Console.WriteLine("== 分辨率 ==");
Check("Preview 为 21 站 × 16 水线", () =>
{
    var m = models["散货船"];
    if (m.StationCount != 21 || m.WaterlineCount != 16)
    {
        throw new Exception($"实际 {m.StationCount} × {m.WaterlineCount}");
    }
    var expectedVerts = 21 * 2 * 16 + 2; // 每站 2m 个 + 首尾封口中心各 1 个
    if (m.Mesh.VertexCount != expectedVerts)
    {
        throw new Exception($"顶点数 {m.Mesh.VertexCount}，期望 {expectedVerts}");
    }
});
Check("High 为 41 站 × 32 水线且网格更密", () =>
{
    var high = service.Generate(templates[0].Params, ModelingResolution.High);
    if (high.StationCount != 41 || high.WaterlineCount != 32)
    {
        throw new Exception($"实际 {high.StationCount} × {high.WaterlineCount}");
    }
    if (high.Mesh.TriangleCount <= models["散货船"].Mesh.TriangleCount)
    {
        throw new Exception("高精度网格三角形数未增加");
    }
    if (!IsClosed(high.Mesh))
    {
        throw new Exception("高精度网格不闭合");
    }
});

Console.WriteLine("== 性能 ==");
Check("Preview 单次建模 < 800 ms", () =>
{
    var sw = Stopwatch.StartNew();
    service.Generate(templates[0].Params, ModelingResolution.Preview);
    sw.Stop();
    Console.WriteLine($"        （耗时 {sw.ElapsedMilliseconds} ms）");
    if (sw.ElapsedMilliseconds >= 800)
    {
        throw new Exception($"耗时 {sw.ElapsedMilliseconds} ms");
    }
});
Check("High 单次建模 < 800 ms", () =>
{
    var sw = Stopwatch.StartNew();
    service.Generate(templates[0].Params, ModelingResolution.High);
    sw.Stop();
    Console.WriteLine($"        （耗时 {sw.ElapsedMilliseconds} ms）");
    if (sw.ElapsedMilliseconds >= 800)
    {
        throw new Exception($"耗时 {sw.ElapsedMilliseconds} ms");
    }
});

Console.WriteLine("== STL / OBJ 导出 ==");
Check("散货船导出 STL 与 OBJ", () =>
{
    var dir = Path.Combine(Directory.GetCurrentDirectory(), "_probe", "modeling");
    Directory.CreateDirectory(dir);
    var stl = Path.Combine(dir, "bulk_carrier.stl");
    var obj = Path.Combine(dir, "bulk_carrier.obj");

    var meshes = new List<WriteMesh> { new WriteMesh(models["散货船"].Mesh) };
    StandardMeshWriter.WriteFile(stl, meshes, WriteOptions.Defaults);
    StandardMeshWriter.WriteFile(obj, meshes, WriteOptions.Defaults);

    if (!File.Exists(stl) || new FileInfo(stl).Length < 1000)
    {
        throw new Exception("STL 文件异常");
    }
    if (!File.Exists(obj) || new FileInfo(obj).Length < 1000)
    {
        throw new Exception("OBJ 文件异常");
    }
    Console.WriteLine($"        （STL {new FileInfo(stl).Length / 1024} KB，OBJ {new FileInfo(obj).Length / 1024} KB）");
});

Console.WriteLine("== 参数校验前置拦截 ==");
Expect<ConstraintViolationException>("Lpp/B = 2.0 时拒绝建模", () =>
{
    var bad = templates[0].Params;
    bad.Lpp = 40;
    service.Generate(bad);
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
