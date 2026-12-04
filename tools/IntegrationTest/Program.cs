using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

// 端到端集成测试：认证 → 项目 → 方案快照/对比/派生 → 导出 → 权限。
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

var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "integration_test.db");
if (File.Exists(dbPath))
{
    File.Delete(dbPath);
}
InitializeDatabase.EnsureCreated(dbPath);

Console.WriteLine("== 认证 ==");
var auth = new AuthService();
string token = string.Empty;
UserSession? designer = null;
Check("designer1 登录", () =>
{
    token = auth.Login("designer1", "password123");
    designer = auth.GetCurrentUser(token);
    if (designer.Role != "designer") throw new Exception($"角色 {designer.Role}");
});

Console.WriteLine("== 项目台账 ==");
var projects = new ProjectService();
ShipProjectInfo? project = null;
Check("创建项目", () =>
{
    var p = projects.Create(designer!.Id, "P-2026-001", "18000 吨散货船", "散货船", 14.5);
    project = new ShipProjectInfo(p.Id, p.ProjectCode, p.Name);
    if (p.Status != "active") throw new Exception("状态异常");
});
Check("项目列表包含新项目", () =>
{
    var list = projects.List(designer!.Id);
    if (!list.Any(p => p.ProjectCode == "P-2026-001")) throw new Exception("列表缺少项目");
});
Expect<ValidationException>("重复项目编号被拒绝", () =>
    projects.Create(designer!.Id, "P-2026-001", "重复项目", "散货船", 12));

Console.WriteLine("== 方案快照 ==");
var schemes = new SchemeService();
var baseParams = new HullParameters
{
    Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};

SchemeSnapshot? v1 = null;
Check("保存 V1.0", () =>
{
    v1 = schemes.Save(project!.Id, designer!.Id, baseParams, "初始方案", "母型船基准参数");
    if (v1.VersionTag != "V1.0") throw new Exception($"版本号 {v1.VersionTag}");
    if (v1.Hydro.Volume <= 0) throw new Exception("静水力摘要缺失");
    Console.WriteLine($"        ∇={v1.Hydro.Volume:N0} m³  Δ={v1.Hydro.Displacement:N0} t  BM_T={v1.Hydro.BMT:F2} m");
});

var wideParams = new HullParameters
{
    Lpp = 180, B = 32, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};
SchemeSnapshot? v2 = null;
Check("保存 V1.1（型宽 30→32）", () =>
{
    v2 = schemes.Save(project!.Id, designer!.Id, wideParams, "加宽方案", "B 30→32，提高初稳性");
    if (v2.VersionTag != "V1.1") throw new Exception($"版本号 {v2.VersionTag}");
    if (v2.Hydro.Volume <= v1!.Hydro.Volume) throw new Exception("加宽后排水体积未增大");
});

Check("版本列表返回 2 个方案", () =>
{
    var list = schemes.List(project!.Id, designer!.Id);
    if (list.Count != 2) throw new Exception($"实际 {list.Count}");
});

Console.WriteLine("== 方案对比 ==");
SchemeComparison? comparison = null;
Check("2 方案对比生成 16 行指标", () =>
{
    comparison = schemes.Compare(new[] { v1!.Id, v2!.Id }, designer!.Id);
    if (comparison.Schemes.Count != 2) throw new Exception("方案数不符");
    if (comparison.Rows.Count != 16) throw new Exception($"行数 {comparison.Rows.Count}");
});
Check("型宽行标记差异，系数行无差异", () =>
{
    var bRow = comparison!.Rows.First(r => r.Label.Contains("型宽"));
    var cbRow = comparison.Rows.First(r => r.Label.Contains("方形系数 CB"));
    if (!bRow.HasDifference) throw new Exception("型宽应标记差异");
    if (cbRow.HasDifference) throw new Exception("CB 不应标记差异");
});
Check("排水体积行体现加宽增益", () =>
{
    var row = comparison!.Rows.First(r => r.Label.Contains("排水体积"));
    if (row.Values[1] <= row.Values[0]) throw new Exception($"{row.FormattedValues}");
    Console.WriteLine($"        （∇：{row.FormattedValues}）");
});
Expect<ValidationException>("仅 1 个方案时拒绝对比", () => schemes.Compare(new[] { v1!.Id }, designer!.Id));

Console.WriteLine("== 版本派生（回滚） ==");
SchemeSnapshot? v3 = null;
Check("基于 V1.0 派生 V1.2", () =>
{
    v3 = schemes.Derive(v1!.Id, designer!.Id, "回滚基准", "基于 V1.0 重新出发");
    if (v3.VersionTag != "V1.2") throw new Exception($"版本号 {v3.VersionTag}");
    if (Math.Abs(v3.Parameters.B - baseParams.B) > 1e-9) throw new Exception("派生参数与原版不一致");
    if (Math.Abs(v3.Hydro.Volume - v1.Hydro.Volume) > 1e-6) throw new Exception("派生静水力不一致");
});

Console.WriteLine("== 导出 ==");
var modeling = new ModelingService();
var export = new ExportService();
var exportDir = Path.Combine(Directory.GetCurrentDirectory(), "_probe", "integration");
var model = modeling.Generate(baseParams, ModelingResolution.High);

Check("导出 STL", () =>
{
    var path = export.ExportStl(model, Path.Combine(exportDir, "bulk_carrier.stl"), project!.Id, designer!.Id);
    if (new FileInfo(path).Length < 100_000) throw new Exception("文件过小");
    Console.WriteLine($"        （{new FileInfo(path).Length / 1024} KB）");
});
Check("导出 OBJ", () =>
{
    var path = export.ExportObj(model, Path.Combine(exportDir, "bulk_carrier.obj"), project!.Id, designer!.Id);
    if (new FileInfo(path).Length < 10_000) throw new Exception("文件过小");
    Console.WriteLine($"        （{new FileInfo(path).Length / 1024} KB）");
});
Check("导出型值表 CSV", () =>
{
    var path = export.ExportOffsetsCsv(model, Path.Combine(exportDir, "offsets.csv"), project!.Id, designer!.Id);
    var lines = File.ReadAllLines(path);
    if (lines.Length != 42) throw new Exception($"行数 {lines.Length}（期望 41 站 + 表头）");
});
Check("导出静水力 CSV", () =>
{
    var hydro = new HydrostaticService().CalculateCurves(model, 12);
    var path = export.ExportHydroCsv(hydro, Path.Combine(exportDir, "hydrostatics.csv"), project!.Id, designer!.Id);
    var lines = File.ReadAllLines(path);
    if (lines.Length != 13) throw new Exception($"行数 {lines.Length}（期望 12 梯度 + 表头）");
});

Console.WriteLine("== 权限 ==");
var other = auth.Register("designer2", "password123");
Expect<AuthorizationException>("其他设计员不能保存方案到他人项目", () =>
    schemes.Save(project!.Id, other.Id, baseParams, "越权方案", null));
Expect<NotFoundException>("不存在的方案抛 40401", () => schemes.Get(99999, designer!.Id));

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;

internal sealed record ShipProjectInfo(int Id, string Code, string Name);
