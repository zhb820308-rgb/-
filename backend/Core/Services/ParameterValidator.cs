using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Services;

/// <summary>参数校验结果：区分数值格式错误（40001）与工程约束冲突（40002）。</summary>
public sealed class ParameterValidationResult
{
    /// <summary>数值合法性错误 → ValidationException(40001)。</summary>
    public List<FieldViolation> FormatErrors { get; } = new();

    /// <summary>工程比例与系数相容性冲突 → ConstraintViolationException(40002)。</summary>
    public List<FieldViolation> ConstraintErrors { get; } = new();

    public bool IsValid => FormatErrors.Count == 0 && ConstraintErrors.Count == 0;

    public IEnumerable<FieldViolation> All => FormatErrors.Concat(ConstraintErrors);
}

/// <summary>
/// 船型参数校验器（功能点 2-1）：
/// 1) 数值合法性：非数值、非正、越界；
/// 2) 工程比例：Lpp/B、B/T、D/T、CP；
/// 3) 系数相容性：CB ≤ CM 且 CB ≤ CWP。
/// </summary>
public class ParameterValidator
{
    // ---- 工程比例区间（实施方案 §2.2） ----
    public const double LppBMin = 3.5;
    public const double LppBMax = 10.5;
    public const double BTMin = 1.8;
    public const double BTMax = 5.0;
    public const double DTMin = 1.15;
    public const double DTMax = 2.5;
    public const double CPMin = 0.50;
    public const double CPMax = 0.88;

    // ---- 局部线型参数区间（文档未给定，采用工程经验值，集中于此便于调整） ----
    public const double RbMin = 0.0;
    public const double RbMax = 0.5;
    public const double AlphaEMin = 5.0;
    public const double AlphaEMax = 45.0;
    public const double AlphaRMin = 5.0;
    public const double AlphaRMax = 30.0;
    public const double HsMin = 0.0;
    public const double HsMax = 2.0;
    public const double BetaMin = 0.0;
    public const double BetaMax = 5.0;

    /// <summary>浮点比较容差：避免 16.2/9 = 1.8000000000000003 这类边界误判。</summary>
    private const double Epsilon = 1e-9;

    /// <summary>执行全部校验，收集所有违规项（供 UI 逐字段提示）。</summary>
    public ParameterValidationResult Validate(HullParameters p)
    {
        ArgumentNullException.ThrowIfNull(p);

        var r = new ParameterValidationResult();

        // ---- 1. 数值合法性 ----
        RequirePositive(r, p.Lpp, nameof(p.Lpp), "垂线间长 Lpp");
        RequirePositive(r, p.B, nameof(p.B), "型宽 B");
        RequirePositive(r, p.D, nameof(p.D), "型深 D");
        RequirePositive(r, p.T, nameof(p.T), "设计吃水 T");

        RequireCoefficient(r, p.CB, nameof(p.CB), "方形系数 CB");
        RequireCoefficient(r, p.CM, nameof(p.CM), "中横剖面系数 CM");
        RequireCoefficient(r, p.CWP, nameof(p.CWP), "水线面系数 CWP");

        RequireRange(r, p.Kpm, 0, 1, nameof(p.Kpm), "平行中体长度比 Kpm", upperInclusive: false);
        RequireRange(r, p.Rb, RbMin, RbMax, nameof(p.Rb), "舭部圆弧半径比 rb");
        RequireRange(r, p.AlphaE, AlphaEMin, AlphaEMax, nameof(p.AlphaE), "船首进水半角 αE", "°");
        RequireRange(r, p.AlphaR, AlphaRMin, AlphaRMax, nameof(p.AlphaR), "船尾去流半角 αR", "°");
        RequireRange(r, p.Hs, HsMin, HsMax, nameof(p.Hs), "甲板舷弧高度 hs", " m");
        RequireRange(r, p.Beta, BetaMin, BetaMax, nameof(p.Beta), "龙骨底斜度 β", "°");

        // ---- 2. 工程比例（基础数值无效时跳过，避免级联误报） ----
        RequireRatio(r, p.Lpp, p.B, LppBMin, LppBMax, "Lpp/B", "长宽比 Lpp/B");
        RequireRatio(r, p.B, p.T, BTMin, BTMax, "B/T", "宽吃水比 B/T");
        RequireRatio(r, p.D, p.T, DTMin, DTMax, "D/T", "型深吃水比 D/T");
        RequireRatio(r, p.CB, p.CM, CPMin, CPMax, "CP", "棱形系数 CP = CB/CM");

        // ---- 3. 系数相容性 ----
        if (IsValidNumber(p.CB) && IsValidNumber(p.CM) && p.CB > 0 && p.CM > 0 && p.CB > p.CM + Epsilon)
        {
            r.ConstraintErrors.Add(new FieldViolation(
                "CB/CM",
                $"方形系数 CB（{p.CB:F3}）不得大于中横剖面系数 CM（{p.CM:F3}）",
                $"建议 CB ≤ {p.CM:F3}，或将 CM 提高至 ≥ {p.CB:F3}"));
        }

        if (IsValidNumber(p.CB) && IsValidNumber(p.CWP) && p.CB > 0 && p.CWP > 0 && p.CB > p.CWP + Epsilon)
        {
            r.ConstraintErrors.Add(new FieldViolation(
                "CB/CWP",
                $"方形系数 CB（{p.CB:F3}）不得大于水线面系数 CWP（{p.CWP:F3}）",
                $"建议 CB ≤ {p.CWP:F3}，或将 CWP 提高至 ≥ {p.CB:F3}"));
        }

        return r;
    }

    /// <summary>
    /// 服务层拦截入口：数值错误抛 <see cref="ValidationException"/>(40001)，
    /// 约束冲突抛 <see cref="ConstraintViolationException"/>(40002) 并携带违规明细。
    /// </summary>
    public void EnsureValid(HullParameters p)
    {
        var result = Validate(p);

        if (result.FormatErrors.Count > 0)
        {
            throw new ValidationException(
                "参数数值不合法：" + string.Join("；", result.FormatErrors.Select(v => $"{v.Field} {v.Message}")));
        }

        if (result.ConstraintErrors.Count > 0)
        {
            throw new ConstraintViolationException(
                "船型参数约束冲突：" + string.Join("；", result.ConstraintErrors.Select(v => $"{v.Field} {v.Message}")),
                result.ConstraintErrors);
        }
    }

    // ---- 校验辅助 ----

    private static bool IsValidNumber(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

    private static void RequirePositive(ParameterValidationResult r, double value, string field, string label)
    {
        if (!IsValidNumber(value))
        {
            r.FormatErrors.Add(new FieldViolation(field, $"{label} 必须为有效数值", "请输入数字"));
            return;
        }

        if (value <= 0)
        {
            r.FormatErrors.Add(new FieldViolation(
                field, $"{label} 必须大于 0（当前 {value:G6}）", "建议填写大于 0 的数值"));
        }
    }

    private static void RequireCoefficient(ParameterValidationResult r, double value, string field, string label)
    {
        if (!IsValidNumber(value))
        {
            r.FormatErrors.Add(new FieldViolation(field, $"{label} 必须为有效数值", "请输入 0 ~ 1 之间的小数"));
            return;
        }

        if (value <= 0 || value > 1)
        {
            r.FormatErrors.Add(new FieldViolation(
                field, $"{label} 必须在 (0, 1] 范围内（当前 {value:G6}）", "建议填写 0.5 ~ 1.0 之间的小数"));
        }
    }

    private static void RequireRange(
        ParameterValidationResult r,
        double value,
        double min,
        double max,
        string field,
        string label,
        string unit = "",
        bool upperInclusive = true)
    {
        if (!IsValidNumber(value))
        {
            r.FormatErrors.Add(new FieldViolation(field, $"{label} 必须为有效数值", "请输入数字"));
            return;
        }

        var tooLow = value < min;
        var tooHigh = upperInclusive ? value > max : value >= max;

        if (tooLow || tooHigh)
        {
            var rangeText = upperInclusive ? $"[{min:G4}, {max:G4}]" : $"[{min:G4}, {max:G4})";
            r.FormatErrors.Add(new FieldViolation(
                field,
                $"{label} 超出允许范围 {rangeText}{unit}（当前 {value:G6}{unit}）",
                $"建议填写 {rangeText}{unit} 范围内的数值"));
        }
    }

    private static void RequireRatio(
        ParameterValidationResult r,
        double numerator,
        double denominator,
        double min,
        double max,
        string field,
        string label)
    {
        if (!IsValidNumber(numerator) || !IsValidNumber(denominator) || numerator <= 0 || denominator <= 0)
        {
            return; // 基础数值错误已报出，避免级联误报
        }

        var ratio = numerator / denominator;
        if (ratio < min - Epsilon || ratio > max + Epsilon)
        {
            r.ConstraintErrors.Add(new FieldViolation(
                field,
                $"{label} = {ratio:F2} 超出允许范围 [{min:F2}, {max:F2}]",
                $"建议调整至 {min:F2} ~ {max:F2}（当前 {ratio:F2}）"));
        }
    }
}
