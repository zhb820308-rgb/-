namespace HullParametricSystem.Core.Entities;

/// <summary>评审记录：审批结论是历史事实，只追加，不因后续修订而覆盖或删除。</summary>
public class ReviewRecord
{
    public int Id { get; set; }

    public int SchemeId { get; set; }

    public int? ReviewerId { get; set; }

    /// <summary>结论：approved / rejected。</summary>
    public string Decision { get; set; } = string.Empty;

    /// <summary>评审批注意见（必填）。</summary>
    public string Comment { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public HullScheme? Scheme { get; set; }

    public User? Reviewer { get; set; }
}
