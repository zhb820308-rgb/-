using HullParametricSystem.Core;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

// 阶段 2 评审状态机自测：提交、待审列表、通过/驳回、历史、非法转换与权限。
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

var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "database", "review_test.db");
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
var reviews = new ReviewService();

var projectA = projects.Create(designer1.Id, "RA-001", "评审项目 A", "散货船", 14);
projects.AssignReviewer(projectA.Id, designer1.Id, reviewer1.Id);
var projectB = projects.Create(designer2.Id, "RB-001", "无审校员项目 B", "集装箱船", 18);

var parameters = new HullParameters
{
    Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70,
};

var s1 = schemes.Save(projectA.Id, designer1.Id, parameters, "待审方案 1", null);
var s2 = schemes.Save(projectA.Id, designer1.Id, parameters, "待审方案 2", null);
var sB = schemes.Save(projectB.Id, designer2.Id, parameters, "B 方案", null);

Console.WriteLine("== 提交评审 ==");
Check("初始状态为 draft", () =>
{
    var snapshot = schemes.Get(s1.Id, designer1.Id);
    if (snapshot.ReviewStatus != ReviewStatus.Draft) throw new Exception($"状态 {snapshot.ReviewStatus}");
});
Check("负责人提交成功 → pending", () =>
{
    reviews.Submit(s1.Id, designer1.Id);
    var snapshot = schemes.Get(s1.Id, designer1.Id);
    if (snapshot.ReviewStatus != ReviewStatus.Pending) throw new Exception($"状态 {snapshot.ReviewStatus}");
});
Expect<ValidationException>("重复提交被拒绝", () => reviews.Submit(s1.Id, designer1.Id));
Expect<AuthorizationException>("非负责人提交被拒绝", () => reviews.Submit(s1.Id, designer2.Id));
Expect<ValidationException>("无审校员项目提交被拒绝", () => reviews.Submit(sB.Id, designer2.Id));

Console.WriteLine("== 待审列表 ==");
Check("审校员待审列表含方案 1", () =>
{
    var list = reviews.ListPending(reviewer1.Id);
    if (!list.Any(x => x.SchemeId == s1.Id)) throw new Exception("缺少待审方案");
});
Expect<AuthorizationException>("设计员不能查看待审列表", () => reviews.ListPending(designer1.Id));

Console.WriteLine("== 审批校验 ==");
Expect<AuthorizationException>("非审校员审批被拒绝", () =>
    reviews.Review(s1.Id, admin1.Id, ReviewDecision.Approved, "管理员越权"));
Expect<AuthorizationException>("设计员审批被拒绝", () =>
    reviews.Review(s1.Id, designer1.Id, ReviewDecision.Approved, "设计员越权"));
Expect<ValidationException>("空意见被拒绝", () =>
    reviews.Review(s1.Id, reviewer1.Id, ReviewDecision.Approved, "   "));
Expect<ValidationException>("非法结论被拒绝", () =>
    reviews.Review(s1.Id, reviewer1.Id, "unknown", "结论非法"));

Console.WriteLine("== 通过流程 ==");
Check("指派审校员通过 → approved", () =>
{
    reviews.Review(s1.Id, reviewer1.Id, ReviewDecision.Approved, "静水力与型线核对无误");
    var snapshot = schemes.Get(s1.Id, designer1.Id);
    if (snapshot.ReviewStatus != ReviewStatus.Approved) throw new Exception($"状态 {snapshot.ReviewStatus}");
});
Check("评审历史含审校员与意见", () =>
{
    var history = reviews.GetHistory(s1.Id, designer1.Id);
    if (history.Count != 1) throw new Exception($"记录数 {history.Count}");
    if (history[0].Decision != ReviewDecision.Approved) throw new Exception("结论不符");
    if (history[0].ReviewerName != "reviewer1") throw new Exception($"审校员 {history[0].ReviewerName}");
    if (string.IsNullOrWhiteSpace(history[0].Comment)) throw new Exception("意见为空");
});
Expect<ValidationException>("重复审批被拒绝", () =>
    reviews.Review(s1.Id, reviewer1.Id, ReviewDecision.Approved, "再次审批"));
Check("重复审批未新增记录", () =>
{
    if (reviews.GetHistory(s1.Id, designer1.Id).Count != 1) throw new Exception("记录被错误追加");
});

Console.WriteLine("== 驳回与修订 ==");
Check("提交方案 2", () =>
{
    reviews.Submit(s2.Id, designer1.Id);
});
Check("审校员驳回 → rejected", () =>
{
    reviews.Review(s2.Id, reviewer1.Id, ReviewDecision.Rejected, "首部型线过渡偏瘦，请调整 Kpm");
    var snapshot = schemes.Get(s2.Id, designer1.Id);
    if (snapshot.ReviewStatus != ReviewStatus.Rejected) throw new Exception($"状态 {snapshot.ReviewStatus}");
});
Check("驳回记录已保存", () =>
{
    var history = reviews.GetHistory(s2.Id, designer1.Id);
    if (history.Count != 1 || history[0].Decision != ReviewDecision.Rejected) throw new Exception("驳回记录缺失");
});
Check("基于驳回版本派生新方案（draft）", () =>
{
    var derived = schemes.Derive(s2.Id, designer1.Id, "方案 2 修订", "按意见调整 Kpm");
    if (derived.ReviewStatus != ReviewStatus.Draft) throw new Exception($"派生状态 {derived.ReviewStatus}");
    if (derived.Id == s2.Id) throw new Exception("派生未生成新方案");
});
Check("原方案评审记录不被覆盖", () =>
{
    var history = reviews.GetHistory(s2.Id, designer1.Id);
    if (history.Count != 1) throw new Exception("原记录被修改");
});

Console.WriteLine("== 归档与可见性 ==");
Check("归档后禁止提交", () =>
{
    var projectC = projects.Create(designer1.Id, "RC-001", "归档项目 C", "工程船", 10);
    projects.AssignReviewer(projectC.Id, designer1.Id, reviewer1.Id);
    var sC = schemes.Save(projectC.Id, designer1.Id, parameters, "C 方案", null);
    projects.Archive(projectC.Id, designer1.Id);

    try
    {
        reviews.Submit(sC.Id, designer1.Id);
        throw new Exception("归档后仍可提交");
    }
    catch (ValidationException ex)
    {
        Console.WriteLine($"        （{ex.Code}: {ex.Message}）");
    }
});
Expect<AuthorizationException>("非项目成员查看评审历史被拒绝", () =>
    reviews.GetHistory(s1.Id, designer2.Id));

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
