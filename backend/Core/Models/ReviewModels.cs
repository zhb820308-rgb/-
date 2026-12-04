namespace HullParametricSystem.Core.Models;

/// <summary>待审列表项（审校员视角）。</summary>
public sealed class PendingReviewItem
{
    public int SchemeId { get; init; }

    public int ProjectId { get; init; }

    public string ProjectName { get; init; } = string.Empty;

    public string SchemeName { get; init; } = string.Empty;

    public string VersionTag { get; init; } = string.Empty;

    public DateTime? SubmittedAt { get; init; }
}

/// <summary>评审历史记录（只读展示）。</summary>
public sealed class ReviewRecordInfo
{
    public string ReviewerName { get; init; } = string.Empty;

    public string Decision { get; init; } = string.Empty;

    public string Comment { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }
}
