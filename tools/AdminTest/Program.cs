using HullParametricSystem.Core;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

// 阶段 4 管理员用户管理自测：权限、角色调整、密码重置、停用与安全规则。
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

var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "admin_test.db");
if (File.Exists(dbPath))
{
    File.Delete(dbPath);
}
InitializeDatabase.EnsureCreated(dbPath);

var auth = new AuthService();
var admin = auth.GetCurrentUser(auth.Login("admin1", "password123"));
var designer = auth.GetCurrentUser(auth.Login("designer1", "password123"));
var reviewer = auth.GetCurrentUser(auth.Login("reviewer1", "password123"));
var designer2 = auth.Register("designer2", "password123");

var users = new UserService();
var projects = new ProjectService();

Console.WriteLine("== 管理权限 ==");
Expect<AuthorizationException>("designer 查看用户列表被拒绝", () => users.List(designer.Id));
Expect<AuthorizationException>("reviewer 查看用户列表被拒绝", () => users.List(reviewer.Id));
Check("管理员可查看用户列表", () =>
{
    var list = users.List(admin.Id);
    if (list.Count < 4) throw new Exception($"用户数 {list.Count}");
});

Console.WriteLine("== 角色调整 ==");
Check("将 designer2 提升为 reviewer", () =>
{
    users.ChangeRole(admin.Id, designer2.Id, Roles.Reviewer);
    var target = users.List(admin.Id).Single(u => u.Id == designer2.Id);
    if (target.Role != Roles.Reviewer) throw new Exception($"角色 {target.Role}");
});
Expect<ValidationException>("非法角色被拒绝", () => users.ChangeRole(admin.Id, designer2.Id, "root"));
Expect<AuthorizationException>("自我降权被拒绝", () => users.ChangeRole(admin.Id, admin.Id, Roles.Designer));

var project = projects.Create(designer.Id, "AD-001", "权限测试项目", "散货船", 12);
projects.AssignReviewer(project.Id, designer.Id, reviewer.Id);
Expect<ValidationException>("被指派审校员不能直接改角色", () =>
    users.ChangeRole(admin.Id, reviewer.Id, Roles.Designer));

Console.WriteLine("== 密码重置 ==");
Expect<ValidationException>("短密码重置被拒绝", () => users.ResetPassword(admin.Id, designer2.Id, "123"));
Check("重置密码后可用新密码登录", () =>
{
    users.ResetPassword(admin.Id, designer2.Id, "newpass123");
    var token = auth.Login("designer2", "newpass123");
    if (string.IsNullOrEmpty(token)) throw new Exception("令牌为空");
});
Expect<AuthenticationException>("旧密码失效", () => auth.Login("designer2", "password123"));

Console.WriteLine("== 停用与启用 ==");
Expect<AuthorizationException>("自我停用被拒绝", () => users.SetActive(admin.Id, admin.Id, false));
Check("停用后禁止登录", () =>
{
    users.SetActive(admin.Id, designer2.Id, false);
    try
    {
        auth.Login("designer2", "newpass123");
        throw new Exception("停用后仍可登录");
    }
    catch (AuthenticationException ex)
    {
        Console.WriteLine($"        （{ex.Code}: {ex.Message}）");
    }
});
Expect<AuthenticationException>("停用用户业务调用被拒绝", () => users.List(designer2.Id));
Check("重新启用后可登录", () =>
{
    users.SetActive(admin.Id, designer2.Id, true);
    var token = auth.Login("designer2", "newpass123");
    if (string.IsNullOrEmpty(token)) throw new Exception("令牌为空");
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
