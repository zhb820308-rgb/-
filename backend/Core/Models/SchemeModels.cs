using HullParametricSystem.Core.Models;

namespace HullParametricSystem.Core.Models;

/// <summary>方案版本快照（已解析的参数与静水力摘要）。</summary>
public sealed class SchemeSnapshot
{
    public int Id { get; init; }

    public int ProjectId { get; init; }

    public string VersionTag { get; init; } = string.Empty;

    public string SchemeName { get; init; } = string.Empty;

    public HullParameters Parameters { get; init; } = new();

    public HydrostaticResult Hydro { get; init; } = null!;

    /// <summary>评审状态：draft / pending / approved / rejected。</summary>
    public string ReviewStatus { get; init; } = "draft";

    public string? ChangeNote { get; init; }

    public DateTime CreatedAt { get; init; }
}

/// <summary>方案对比表中的一行指标。</summary>
public sealed class ComparisonRow
{
    public string Label { get; init; } = string.Empty;

    public string Unit { get; init; } = string.Empty;

    public IReadOnlyList<double> Values { get; init; } = Array.Empty<double>();

    /// <summary>各方案之间是否存在显著差异（相对 0.1%）。</summary>
    public bool HasDifference { get; init; }

    public string FormattedValues => string.Join("  |  ", Values.Select(v => v.ToString("F2")));
}

/// <summary>2~4 个方案的综合对比结果。</summary>
public sealed class SchemeComparison
{
    public IReadOnlyList<SchemeSnapshot> Schemes { get; init; } = Array.Empty<SchemeSnapshot>();

    public IReadOnlyList<ComparisonRow> Rows { get; init; } = Array.Empty<ComparisonRow>();
}
