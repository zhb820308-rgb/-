using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Data;
using HullParametricSystem.Utils;

namespace HullParametricSystem.Core.Services;

/// <summary>M1 认证服务：注册、登录、令牌验证、当前用户。</summary>
public class AuthService
{
    private readonly JwtTokenProvider _tokenProvider;

    public AuthService()
    {
        _tokenProvider = new JwtTokenProvider();
    }

    /// <summary>注册新用户（默认角色 designer）。用户名唯一，密码至少 6 位。</summary>
    public UserSession Register(string username, string password)
    {
        username = (username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(username))
        {
            throw new ValidationException("用户名不能为空");
        }
        if (string.IsNullOrEmpty(password) || password.Length < 6)
        {
            throw new ValidationException("密码长度不能少于 6 位");
        }

        using var db = new ApplicationDbContext();
        if (db.Users.Any(u => u.Username == username))
        {
            throw new ValidationException("用户名已存在");
        }

        var user = new User
        {
            Username = username,
            PasswordHash = PasswordHasher.Hash(password),
            Role = Roles.Designer,
            CreatedAt = DateTime.UtcNow,
        };

        db.Users.Add(user);
        db.SaveChanges();
        return ToSession(user);
    }

    /// <summary>登录：校验用户名密码，成功返回 JWT 令牌。</summary>
    public string Login(string username, string password)
    {
        username = (username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(username))
        {
            throw new AuthenticationException("用户不存在");
        }

        using var db = new ApplicationDbContext();
        var user = db.Users.SingleOrDefault(u => u.Username == username)
            ?? throw new AuthenticationException("用户不存在");

        if (!PasswordHasher.Verify(password, user.PasswordHash))
        {
            throw new AuthenticationException("密码错误");
        }

        if (!user.IsActive)
        {
            throw new AuthenticationException("账号已停用");
        }

        return _tokenProvider.Generate(user.Id, user.Username, user.Role);
    }

    /// <summary>验证令牌有效性。</summary>
    public ClaimsPrincipal VerifyToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new AuthenticationException("未提供令牌");
        }

        return _tokenProvider.Validate(token)
            ?? throw new AuthenticationException("令牌无效或已过期");
    }

    /// <summary>根据令牌解析当前用户。</summary>
    public UserSession GetCurrentUser(string token)
    {
        var principal = VerifyToken(token);
        // 类库项目没有 ASP.NET Core 的 FindFirstValue 扩展方法，改用 FindFirst；
        // JwtSecurityTokenHandler 默认会把 JWT 的 "sub" 映射为 ClaimTypes.NameIdentifier。
        var idText = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (string.IsNullOrEmpty(idText) || !int.TryParse(idText, out var userId))
        {
            throw new AuthenticationException("令牌无效");
        }

        using var db = new ApplicationDbContext();
        var user = db.Users.Find(userId)
            ?? throw new NotFoundException("用户不存在");

        if (!user.IsActive)
        {
            throw new AuthenticationException("账号已停用");
        }

        return ToSession(user);
    }

    private static UserSession ToSession(User user) =>
        new(user.Id, user.Username, user.Role, user.CreatedAt);
}
