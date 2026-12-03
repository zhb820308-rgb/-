using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;
using HullParametricSystem.Utils;

// 认证服务自测：使用独立的临时数据库，不污染正式库。
var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "auth_selftest.db");
if (File.Exists(dbPath))
{
    File.Delete(dbPath);
}
InitializeDatabase.EnsureCreated(dbPath);

var auth = new AuthService();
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

var uname = "tester_" + Guid.NewGuid().ToString("N")[..8];

Console.WriteLine("== 注册 ==");
UserSession? session = null;
Check("注册成功", () =>
{
    session = auth.Register(uname, "secret123");
    if (session.Username != uname || session.Role != "designer")
    {
        throw new Exception("返回会话信息不一致");
    }
});
Expect<ValidationException>("重复用户名注册抛异常", () => auth.Register(uname, "secret123"));
Expect<ValidationException>("空用户名注册抛异常", () => auth.Register("   ", "secret123"));
Expect<ValidationException>("短密码注册抛异常", () => auth.Register("u_" + Guid.NewGuid().ToString("N")[..6], "123"));

Console.WriteLine("== 登录 ==");
string? token = null;
Check("正确密码登录返回令牌", () =>
{
    token = auth.Login(uname, "secret123");
    if (string.IsNullOrWhiteSpace(token))
    {
        throw new Exception("令牌为空");
    }
});
Expect<AuthenticationException>("错误密码登录抛异常", () => auth.Login(uname, "wrongpass"));
Expect<AuthenticationException>("不存在用户登录抛异常", () => auth.Login("no_such_user_999", "whatever"));

Console.WriteLine("== 种子账号（串接 1-1 的 BCrypt 密文与角色） ==");
Check("3 个种子账号均可用初始密码登录且角色正确", () =>
{
    var seeds = new (string Name, string Role)[]
    {
        ("designer1", "designer"),
        ("reviewer1", "reviewer"),
        ("admin1", "admin"),
    };
    foreach (var (name, role) in seeds)
    {
        var t = auth.Login(name, InitializeDatabase.SeedPassword);
        var u = auth.GetCurrentUser(t);
        if (u.Username != name || u.Role != role)
        {
            throw new Exception($"{name} 解析角色不符：{u.Role}，期望 {role}");
        }
    }
});
Expect<AuthenticationException>("种子账号错误密码被拒绝", () => auth.Login("designer1", "wrongpass"));

Console.WriteLine("== 令牌 ==");
Check("VerifyToken 校验有效令牌", () => auth.VerifyToken(token!));
Expect<AuthenticationException>("VerifyToken 无效令牌抛异常", () => auth.VerifyToken("invalid.token.here"));
Expect<AuthenticationException>("VerifyToken 空令牌抛异常", () => auth.VerifyToken(""));
Expect<AuthenticationException>("VerifyToken 过期令牌抛异常", () =>
{
    var expired = new JwtTokenProvider(expiryMinutes: -10)
        .Generate(session!.Id, uname, "designer");
    auth.VerifyToken(expired);
});
Check("GetCurrentUser 解析当前用户", () =>
{
    var u = auth.GetCurrentUser(token!);
    if (u.Username != uname || u.Role != "designer" || u.Id != session!.Id)
    {
        throw new Exception($"解析结果不一致 {u.Username}/{u.Role}/{u.Id}");
    }
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
