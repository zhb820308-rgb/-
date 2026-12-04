using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// M1 船型项目台账服务：创建、列表（按数据库角色过滤）、归档、指派审校员。
/// 所有入口按 userId 查库判定角色与归属，不信任 UI 传入的角色值。
/// </summary>
public class ProjectService
{
    /// <summary>创建项目：设计员或管理员；创建者即项目负责人。</summary>
    public ShipProject Create(int creatorId, string projectCode, string name, string shipType, double? designSpeed)
    {
        projectCode = (projectCode ?? string.Empty).Trim();
        name = (name ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(projectCode))
        {
            throw new ValidationException("项目编号不能为空");
        }
        if (string.IsNullOrEmpty(name))
        {
            throw new ValidationException("项目名称不能为空");
        }
        if (designSpeed.HasValue && designSpeed.Value <= 0)
        {
            throw new ValidationException("设计航速必须大于 0");
        }

        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, creatorId);
        if (user.Role != Roles.Designer && user.Role != Roles.Admin)
        {
            throw new AuthorizationException("当前角色不能创建项目");
        }

        if (db.ShipProjects.Any(p => p.ProjectCode == projectCode))
        {
            throw new ValidationException("项目编号已存在");
        }

        var project = new ShipProject
        {
            ProjectCode = projectCode,
            Name = name,
            ShipType = string.IsNullOrWhiteSpace(shipType) ? "未分类" : shipType.Trim(),
            DesignSpeed = designSpeed,
            DesignerId = creatorId,
            Status = ProjectStatus.Active,
            CreatedAt = DateTime.UtcNow,
        };

        db.ShipProjects.Add(project);
        db.SaveChanges();
        return project;
    }

    /// <summary>项目列表：管理员看全部，设计员看自己负责的，审校员看指派给自己的；未知角色返回空集。</summary>
    public IReadOnlyList<ShipProject> List(int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);

        IQueryable<ShipProject> query = user.Role switch
        {
            Roles.Admin => db.ShipProjects,
            Roles.Designer => db.ShipProjects.Where(p => p.DesignerId == userId),
            Roles.Reviewer => db.ShipProjects.Where(p => p.ReviewerId == userId),
            _ => db.ShipProjects.Where(p => false),
        };

        return query.OrderByDescending(p => p.CreatedAt).ToList();
    }

    /// <summary>项目详情：校验可见性。</summary>
    public ShipProject Get(int projectId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        return AccessControl.RequireVisibleProject(db, projectId, user);
    }

    /// <summary>归档项目：管理员或项目负责人。</summary>
    public void Archive(int projectId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        var project = AccessControl.RequireEditableProject(db, projectId, user);

        project.Status = ProjectStatus.Archived;
        db.SaveChanges();
    }

    /// <summary>指派审校员：管理员或项目负责人；目标必须是审校员角色。</summary>
    public void AssignReviewer(int projectId, int userId, int? reviewerId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        var project = AccessControl.RequireEditableProject(db, projectId, user);

        if (reviewerId.HasValue)
        {
            var reviewer = db.Users.Find(reviewerId.Value);
            if (reviewer is null || reviewer.Role != Roles.Reviewer)
            {
                throw new ValidationException("指定用户不是审校员");
            }
        }

        project.ReviewerId = reviewerId;
        db.SaveChanges();
    }
}
