namespace HullParametricSystem.Core.Services;

/// <summary>面向 UI 层的最小用户会话信息（不包含密码哈希）。</summary>
public sealed record UserSession(int Id, string Username, string Role, DateTime CreatedAt);
