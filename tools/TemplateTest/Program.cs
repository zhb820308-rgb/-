using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

// 阶段 5 模板管理自测：读写权限、名称唯一、参数校验、删除不影响历史方案。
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

var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "template_test.db");
if (File.Exists(dbPath))
{
    File.Delete(dbPath);
}
InitializeDatabase.EnsureCreated(dbPath);

var auth = new AuthService();
var admin = auth.GetCurrentUser(auth.Login("admin1", "password123"));
var designer = auth.GetCurrentUser(auth.Login("designer1", "password123"));

var templates = new TemplateService();
var projects = new ProjectService();
var schemes = new SchemeService();

var parameters = new HullParameters
{
    Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};

Console.WriteLine("== 读取权限 ==");
Check("designer 可读模板列表（含 4 类种子）", () =>
{
    var list = templates.List(designer.Id);
    if (list.Count < 4) throw new Exception($"模板数 {list.Count}");
});

Console.WriteLine("== 写入权限 ==");
Expect<AuthorizationException>("designer 新增模板被拒绝", () =>
    templates.Create(designer.Id, "越权模板", "散货船", parameters));
Expect<AuthorizationException>("designer 修改模板被拒绝", () =>
    templates.Update(designer.Id, 1, "越权模板", "散货船", parameters));
Expect<AuthorizationException>("designer 删除模板被拒绝", () => templates.Delete(designer.Id, 1));

Console.WriteLine("== 新增与校验 ==");
HullTemplate? created = null;
Check("管理员新增模板成功", () =>
{
    created = templates.Create(admin.Id, "测试模板", "散货船", parameters);
    if (created.Id <= 0) throw new Exception("模板 ID 无效");
});
Expect<ValidationException>("重名被拒绝", () =>
    templates.Create(admin.Id, "测试模板", "散货船", parameters));
Expect<ValidationException>("空名称被拒绝", () =>
    templates.Create(admin.Id, "   ", "散货船", parameters));

var invalid = new HullParameters
{
    Lpp = 40, B = 30, D = 16, T = 11, CB = 0.80, CM = 0.99, CWP = 0.85, Kpm = 0.70,
};
Expect<ConstraintViolationException>("非法参数（Lpp/B=1.33）被拒绝", () =>
    templates.Create(admin.Id, "非法模板", "散货船", invalid));

Console.WriteLine("== 修改与删除 ==");
Check("管理员修改模板成功", () =>
{
    var updated = new HullParameters
    {
        Lpp = 200, B = 32, D = 18, T = 12, CB = 0.70, CM = 0.98, CWP = 0.80, Kpm = 0.65,
    };
    templates.Update(admin.Id, created!.Id, "测试模板 2", "集装箱船", updated);
    var item = templates.List(admin.Id).Single(t => t.Id == created.Id);
    if (item.TemplateName != "测试模板 2") throw new Exception($"名称 {item.TemplateName}");
});
Check("删除模板不影响已有方案", () =>
{
    var project = projects.Create(designer.Id, "TP-001", "模板测试项目", "散货船", 12);
    var snapshot = schemes.Save(project.Id, designer.Id, parameters, "方案", null);

    templates.Delete(admin.Id, created!.Id);

    var reloaded = schemes.Get(snapshot.Id, designer.Id);
    if (Math.Abs(reloaded.Parameters.Lpp - parameters.Lpp) > 1e-9)
    {
        throw new Exception("方案参数被影响");
    }
});
Check("删除后列表不含该模板", () =>
{
    if (templates.List(admin.Id).Any(t => t.TemplateName == "测试模板 2"))
    {
        throw new Exception("模板仍存在");
    }
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
