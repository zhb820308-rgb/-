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

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ShipProject? Project { get; set; }

    public User? Creator { get; set; }
}
