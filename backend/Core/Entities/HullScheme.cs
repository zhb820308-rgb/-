namespace HullParametricSystem.Core.Entities;

/// <summary>船型参数方案实体：某个项目下的一个参数快照与静水力摘要。</summary>
public class HullScheme
{
    public int Id { get; set; }

    public int ProjectId { get; set; }

    public string VersionTag { get; set; } = string.Empty;

    public string SchemeName { get; set; } = string.Empty;

    public string ParamsJson { get; set; } = "{}";

    public string? HydroSummaryJson { get; set; }

    public string? HydroCurvesJson { get; set; }

    public string? ChangeNote { get; set; }

    public int? CreatorId { get; set; }

    /// <summary>评审状态：draft / pending / approved / rejected。</summary>
    public string ReviewStatus { get; set; } = HullParametricSystem.Core.ReviewStatus.Draft;

    /// <summary>提交评审时间（UTC）；未提交为空。</summary>
    public DateTime? SubmittedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ShipProject? Project { get; set; }

    public User? Creator { get; set; }

    /// <summary>评审历史（只追加，不覆盖）。</summary>
    public ICollection<ReviewRecord> ReviewRecords { get; set; } = new List<ReviewRecord>();
}
