using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

// 阶段 1 权限闭环自测：角色可见性、写权限、跨项目访问、导出与归档约束。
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

var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "access_control_test.db");
if (File.Exists(dbPath))
{
    File.Delete(dbPath);
}
InitializeDatabase.EnsureCreated(dbPath);

var auth = new AuthService();
var designer1 = auth.GetCurrentUser(auth.Login("designer1", "password123"));
var reviewer1 = auth.GetCurrentUser(auth.Login("reviewer1", "password123"));
var admin1 = auth.GetCurrentUser(auth.Login("admin1", "password123"));
var designer2 = auth.Register("designer2", "password123");

var projects = new ProjectService();
var schemes = new SchemeService();

var projectA = projects.Create(designer1.Id, "PA-001", "项目 A", "散货船", 14);
projects.AssignReviewer(projectA.Id, designer1.Id, reviewer1.Id);
var projectB = projects.Create(designer2.Id, "PB-001", "项目 B", "集装箱船", 18);

var parameters = new HullParameters
{
    Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};
var schemeA = schemes.Save(projectA.Id, designer1.Id, parameters, "A 方案", null);
var schemeB = schemes.Save(projectB.Id, designer2.Id, parameters, "B 方案", null);

Console.WriteLine("== 项目可见性 ==");
Check("designer1 列表只含自己的项目", () =>
{
    var list = projects.List(designer1.Id);
    if (!list.Any(x => x.Id == projectA.Id)) throw new Exception("缺少自己的项目");
    if (list.Any(x => x.Id == projectB.Id)) throw new Exception("不应看到他人项目");
});
Expect<AuthorizationException>("designer1 读取他人项目被拒绝", () => projects.Get(projectB.Id, designer1.Id));

Check("reviewer1 列表含指派项目", () =>
{
    var list = projects.List(reviewer1.Id);
    if (!list.Any(x => x.Id == projectA.Id)) throw new Exception("缺少指派项目");
    if (list.Any(x => x.Id == projectB.Id)) throw new Exception("不应看到未指派项目");
});
Expect<AuthorizationException>("reviewer1 读取未指派项目被拒绝", () => projects.Get(projectB.Id, reviewer1.Id));

Check("admin 列表含全部项目", () =>
{
    var list = projects.List(admin1.Id);
    if (list.Count < 2) throw new Exception($"应至少 2 个项目，实际 {list.Count}");
});

Console.WriteLine("== 方案写权限 ==");
Expect<AuthorizationException>("reviewer 保存方案被拒绝", () =>
    schemes.Save(projectA.Id, reviewer1.Id, parameters, "越权方案", null));
Expect<AuthorizationException>("admin 不代替设计员保存方案", () =>
    schemes.Save(projectA.Id, admin1.Id, parameters, "越权方案", null));
Expect<AuthorizationException>("designer1 保存他人项目方案被拒绝", () =>
    schemes.Save(projectB.Id, designer1.Id, parameters, "越权方案", null));
Check("designer1 保存自己项目方案成功", () =>
{
    var snapshot = schemes.Save(projectA.Id, designer1.Id, parameters, "A 方案 2", "权限正常");
    if (snapshot.ProjectId != projectA.Id) throw new Exception("项目不一致");
});

Console.WriteLine("== 方案读权限 ==");
Check("reviewer1 可读指派项目方案列表", () =>
{
    var list = schemes.List(projectA.Id, reviewer1.Id);
    if (list.Count == 0) throw new Exception("列表为空");
});
Expect<AuthorizationException>("reviewer1 读取未指派项目方案列表被拒绝", () =>
    schemes.List(projectB.Id, reviewer1.Id));
Expect<AuthorizationException>("designer1 读取他人方案被拒绝", () => schemes.Get(schemeB.Id, designer1.Id));
Expect<AuthorizationException>("跨项目方案对比被拒绝", () =>
    schemes.Compare(new[] { schemeA.Id, schemeB.Id }, designer1.Id));

Console.WriteLine("== 导出权限 ==");
var modeling = new ModelingService();
var model = modeling.Generate(parameters, ModelingResolution.Preview);
var export = new ExportService();
var exportPath = Path.Combine(Directory.GetCurrentDirectory(), "_probe", "acl", "probe.stl");

Expect<AuthorizationException>("导出他人项目被拒绝", () =>
    export.ExportStl(model, exportPath, projectB.Id, designer1.Id));
Check("导出自己项目成功", () =>
{
    var path = export.ExportStl(model, exportPath, projectA.Id, designer1.Id);
    if (!File.Exists(path)) throw new Exception("文件未生成");
});

Console.WriteLine("== 账号与角色边界 ==");
Expect<AuthenticationException>("不存在的用户被拒绝", () => projects.List(99999));
Expect<AuthorizationException>("reviewer 不能创建项目", () =>
    projects.Create(reviewer1.Id, "PC-001", "越权项目", "散货船", 10));
Expect<AuthorizationException>("designer1 不能归档他人项目", () =>
    projects.Archive(projectB.Id, designer1.Id));

Console.WriteLine("== 归档与未知角色 ==");
Check("归档后禁止保存方案", () =>
{
    projects.Archive(projectA.Id, designer1.Id);
    try
    {
        schemes.Save(projectA.Id, designer1.Id, parameters, "归档后方案", null);
        throw new Exception("归档后仍可保存");
    }
    catch (ValidationException ex)
    {
        Console.WriteLine($"        （{ex.Code}: {ex.Message}）");
    }
});

Check("未知角色列表为空（不默认全部）", () =>
{
    using var db = new ApplicationDbContext();
    var user = db.Users.Single(x => x.Username == "designer2");
    user.Role = "hacker";
    db.SaveChanges();

    var list = projects.List(designer2.Id);
    if (list.Count != 0) throw new Exception($"未知角色应返回空集，实际 {list.Count}");
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
