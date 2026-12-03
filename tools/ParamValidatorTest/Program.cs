using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

// 参数校验器自测（功能点 2-1）：覆盖 4 类母型模板、工程比例、系数相容性与边界值。
var validator = new ParameterValidator();
int passed = 0;
int failed = 0;

// 合法基线：Lpp/B=5.0、B/T=2.22、D/T=1.56、CP=0.808、CB≤CM、CB≤CWP
HullParameters Baseline() => new()
{
    Lpp = 100,
    B = 20,
    D = 14,
    T = 9,
    CB = 0.80,
    CM = 0.99,
    CWP = 0.85,
};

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

void CheckConstraint(string name, Action<HullParameters> mutate, string expectedField)
{
    var p = Baseline();
    mutate(p);
    try
    {
        validator.EnsureValid(p);
        Console.WriteLine($"  [FAIL] {name} -> 未抛出约束冲突");
        failed++;
    }
    catch (ConstraintViolationException ex)
    {
        var hit = ex.Violations.FirstOrDefault(v => v.Field == expectedField);
        if (hit is null)
        {
            Console.WriteLine($"  [FAIL] {name} -> 缺少字段 {expectedField}，实际：{string.Join(", ", ex.Violations.Select(v => v.Field))}");
            failed++;
        }
        else
        {
            Console.WriteLine($"  [PASS] {name} -> {ex.Code} {hit.Field}: {hit.Message} | {hit.Suggestion}");
            passed++;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [FAIL] {name} -> 期望 ConstraintViolationException，实际 {ex.GetType().Name}: {ex.Message}");
        failed++;
    }
}

Console.WriteLine("== 4 类母型船模板（应与 1-1 seed 参数一致） ==");
var templates = new (string Name, HullParameters Params)[]
{
    ("散货船", new HullParameters { Lpp = 180, B = 30, D = 16, T = 11, CB = 0.82, CM = 0.995, CWP = 0.85, Kpm = 0.70 }),
    ("集装箱船", new HullParameters { Lpp = 230, B = 32, D = 19, T = 12, CB = 0.68, CM = 0.985, CWP = 0.80, Kpm = 0.75 }),
    ("巡逻艇", new HullParameters { Lpp = 35, B = 6.5, D = 3.6, T = 2.4, CB = 0.45, CM = 0.78, CWP = 0.76, Kpm = 0.62 }),
    ("工程船", new HullParameters { Lpp = 90, B = 20, D = 7.5, T = 5.5, CB = 0.78, CM = 0.99, CWP = 0.85, Kpm = 0.68 }),
};
foreach (var (name, p) in templates)
{
    Check($"模板 {name} 通过校验", () => validator.EnsureValid(p));
}

Console.WriteLine("== 基线参数 ==");
Check("合法基线通过", () => validator.EnsureValid(Baseline()));

Console.WriteLine("== 工程比例（40002） ==");
CheckConstraint("Lpp/B = 2.0 被拦截", p => p.Lpp = 40, "Lpp/B");
CheckConstraint("Lpp/B = 12.0 被拦截", p => p.Lpp = 240, "Lpp/B");
CheckConstraint("B/T = 1.2 被拦截", p => p.T = 16.67, "B/T");
CheckConstraint("D/T = 1.0 被拦截", p => p.D = 9, "D/T");
CheckConstraint("CP = 0.95 被拦截", p => { p.CB = 0.94; p.CM = 0.99; }, "CP");

Console.WriteLine("== 系数相容性（40002） ==");
CheckConstraint("CB > CM 被拦截", p => { p.CB = 0.99; p.CM = 0.95; }, "CB/CM");
CheckConstraint("CB > CWP 被拦截", p => { p.CB = 0.90; p.CWP = 0.85; }, "CB/CWP");

Console.WriteLine("== 数值合法性（40001） ==");
Expect<ValidationException>("Lpp = 0 抛 40001", () =>
{
    var p = Baseline();
    p.Lpp = 0;
    validator.EnsureValid(p);
});
Expect<ValidationException>("Lpp 为负数抛 40001", () =>
{
    var p = Baseline();
    p.Lpp = -10;
    validator.EnsureValid(p);
});
Expect<ValidationException>("CB = 1.2 抛 40001", () =>
{
    var p = Baseline();
    p.CB = 1.2;
    validator.EnsureValid(p);
});
Expect<ValidationException>("CB = NaN 抛 40001", () =>
{
    var p = Baseline();
    p.CB = double.NaN;
    validator.EnsureValid(p);
});
Expect<ValidationException>("Kpm = 1.0 抛 40001（上界开区间）", () =>
{
    var p = Baseline();
    p.Kpm = 1.0;
    validator.EnsureValid(p);
});
Expect<ValidationException>("AlphaE = 60° 抛 40001", () =>
{
    var p = Baseline();
    p.AlphaE = 60;
    validator.EnsureValid(p);
});

Console.WriteLine("== 边界值（应通过） ==");
Check("Lpp/B = 3.5 下边界通过", () =>
{
    var p = Baseline();
    p.Lpp = 70; // 70/20 = 3.5
    validator.EnsureValid(p);
});
Check("Lpp/B = 10.5 上边界通过", () =>
{
    var p = Baseline();
    p.Lpp = 210; // 210/20 = 10.5
    validator.EnsureValid(p);
});
Check("B/T = 1.8 下边界通过", () =>
{
    var p = Baseline();
    p.B = 16.2; // 16.2/9 = 1.8
    validator.EnsureValid(p);
});
Check("D/T = 1.15 下边界通过", () =>
{
    var p = Baseline();
    p.D = 10.35; // 10.35/9 = 1.15
    validator.EnsureValid(p);
});
Check("CP = 0.50 下边界通过", () =>
{
    var p = Baseline();
    p.CB = 0.495; // 0.495/0.99 = 0.50
    validator.EnsureValid(p);
});
Check("CP = 0.88 上边界通过", () =>
{
    var p = Baseline();
    p.CB = 0.8712; // 0.8712/0.99 = 0.88
    p.CWP = 0.90;  // 同步提高 CWP，避免触发 CB > CWP 相容性冲突
    validator.EnsureValid(p);
});

Console.WriteLine("== 多错误收集 ==");
Check("一次返回多条违规且 IsValid=false", () =>
{
    var p = Baseline();
    p.Lpp = 0;
    p.CB = 1.5;
    var result = validator.Validate(p);
    if (result.IsValid)
    {
        throw new Exception("IsValid 应为 false");
    }
    if (result.FormatErrors.Count < 2)
    {
        throw new Exception($"期望至少 2 条格式错误，实际 {result.FormatErrors.Count}");
    }
    if (result.FormatErrors.Any(v => string.IsNullOrWhiteSpace(v.Suggestion)))
    {
        throw new Exception("违规项缺少修正建议");
    }
});

Console.WriteLine("== 级联误报抑制 ==");
Check("Lpp=0 时不再报 Lpp/B 比例错误", () =>
{
    var p = Baseline();
    p.Lpp = 0;
    var result = validator.Validate(p);
    if (result.ConstraintErrors.Any(v => v.Field == "Lpp/B"))
    {
        throw new Exception("基础数值无效时不应再报比例约束");
    }
});

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
