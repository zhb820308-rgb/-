using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;
using HullParametricSystem.Utils;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// 管理员用户管理服务（阶段 4）：
/// 用户列表、角色调整、密码重置、启用/停用；所有操作仅管理员可调用。
/// </summary>
public class UserService
{
    /// <summary>用户列表（不含密码哈希）。</summary>
    public IReadOnlyList<UserInfo> List(int adminId)
    {
        using var db = new ApplicationDbContext();
        var admin = AccessControl.RequireUser(db, adminId);
        AccessControl.RequireAdmin(admin);

        return db.Users
            .OrderBy(u => u.Id)
            .Select(u => new UserInfo
            {
                Id = u.Id,
                Username = u.Username,
                Role = u.Role,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
            })
            .ToList();
    }

    /// <summary>调整角色：不能自我降权，不能移除最后一个启用管理员，审校员须先解除指派。</summary>
    public void ChangeRole(int adminId, int targetUserId, string role)
    {
        role = (role ?? string.Empty).Trim();
        if (role != Roles.Designer && role != Roles.Reviewer && role != Roles.Admin)
        {
            throw new ValidationException("角色必须为 designer / reviewer / admin");
        }

        using var db = new ApplicationDbContext();
        var admin = AccessControl.RequireUser(db, adminId);
        AccessControl.RequireAdmin(admin);

        var target = db.Users.Find(targetUserId) ?? throw new NotFoundException("用户不存在");
        if (target.Id == adminId && role != Roles.Admin)
        {
            throw new AuthorizationException("不能修改自己的管理员角色");
        }

        if (target.Role == Roles.Admin && role != Roles.Admin && CountActiveAdmins(db) <= 1)
        {
            throw new ValidationException("系统至少需要保留一个启用的管理员");
        }

        if (target.Role == Roles.Reviewer && role != Roles.Reviewer)
        {
            var assigned = db.ShipProjects.Any(
                p => p.ReviewerId == targetUserId && p.Status == ProjectStatus.Active);
            if (assigned)
            {
                throw new ValidationException("该审校员仍被指派到活动项目，请先改派后再调整角色");
            }
        }

        target.Role = role;
        db.SaveChanges();
    }

    /// <summary>重置密码：长度 ≥ 6；不返回、不记录明文。</summary>
    public void ResetPassword(int adminId, int targetUserId, string newPassword)
    {
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
        {
            throw new ValidationException("密码长度不能少于 6 位");
        }

        using var db = new ApplicationDbContext();
        var admin = AccessControl.RequireUser(db, adminId);
        AccessControl.RequireAdmin(admin);

        var target = db.Users.Find(targetUserId) ?? throw new NotFoundException("用户不存在");
        target.PasswordHash = PasswordHasher.Hash(newPassword);
        db.SaveChanges();
    }

    /// <summary>启用/停用：不能停用自己，不能停用最后一个启用管理员。</summary>
    public void SetActive(int adminId, int targetUserId, bool isActive)
    {
        using var db = new ApplicationDbContext();
        var admin = AccessControl.RequireUser(db, adminId);
        AccessControl.RequireAdmin(admin);

        var target = db.Users.Find(targetUserId) ?? throw new NotFoundException("用户不存在");
        if (!isActive && target.Id == adminId)
        {
            throw new AuthorizationException("不能停用自己的账号");
        }

        if (!isActive && target.Role == Roles.Admin && CountActiveAdmins(db) <= 1)
        {
            throw new ValidationException("系统至少需要保留一个启用的管理员");
        }

        target.IsActive = isActive;
        db.SaveChanges();
    }

    private static int CountActiveAdmins(ApplicationDbContext db) =>
        db.Users.Count(u => u.Role == Roles.Admin && u.IsActive);
}
