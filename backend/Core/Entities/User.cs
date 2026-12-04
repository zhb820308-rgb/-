namespace HullParametricSystem.Core.Entities;

/// <summary>用户实体：Id, Username, PasswordHash, Role, CreatedAt。</summary>
public class User
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = Roles.Designer;

    /// <summary>账号是否启用；停用后禁止登录与任何业务调用。</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
