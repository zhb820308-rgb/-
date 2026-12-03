namespace HullParametricSystem.Core.Entities;

/// <summary>用户实体：Id, Username, PasswordHash, Role, CreatedAt。</summary>
public class User
{
    public int Id { get; set; }

    public string Username { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = Roles.Designer;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
