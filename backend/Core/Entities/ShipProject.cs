namespace HullParametricSystem.Core.Entities;

/// <summary>船型项目实体：项目台账信息，关联设计员/审查员与若干方案。</summary>
public class ShipProject
{
    public int Id { get; set; }

    public string ProjectCode { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string ShipType { get; set; } = string.Empty;

    /// <summary>设计航速（节），可为空。</summary>
    public double? DesignSpeed { get; set; }

    public int? DesignerId { get; set; }

    public int? ReviewerId { get; set; }

    public string Status { get; set; } = ProjectStatus.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? Designer { get; set; }

    public User? Reviewer { get; set; }

    public ICollection<HullScheme> Schemes { get; set; } = new List<HullScheme>();
}
