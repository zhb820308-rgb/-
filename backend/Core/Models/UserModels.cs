namespace HullParametricSystem.Core.Models;

/// <summary>用户管理视图模型（不含密码哈希）。</summary>
public sealed class UserInfo
{
    public int Id { get; init; }

    public string Username { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public DateTime CreatedAt { get; init; }
}
