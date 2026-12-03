using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>M1 船型项目台账服务：创建、列表（按角色过滤）、归档。</summary>
public class ProjectService
{
    public ShipProject Create(int designerId, string projectCode, string name, string shipType, double? designSpeed)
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
            DesignerId = designerId,
            Status = ProjectStatus.Active,
            CreatedAt = DateTime.UtcNow,
        };

        db.ShipProjects.Add(project);
        db.SaveChanges();
        return project;
    }

    /// <summary>项目列表：管理员看全部，设计员看自己负责的，审校员看指派给自己的。</summary>
    public IReadOnlyList<ShipProject> List(int userId, string role)
    {
        using var db = new ApplicationDbContext();
        IQueryable<ShipProject> query = db.ShipProjects;

        if (role == Roles.Designer)
        {
            query = query.Where(p => p.DesignerId == userId);
        }
        else if (role == Roles.Reviewer)
        {
            query = query.Where(p => p.ReviewerId == userId);
        }

        return query.OrderByDescending(p => p.CreatedAt).ToList();
    }

    public ShipProject Get(int projectId)
    {
        using var db = new ApplicationDbContext();
        return db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");
    }

    public void Archive(int projectId, int userId, string role)
    {
        using var db = new ApplicationDbContext();
        var project = db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");

        if (role != Roles.Admin && project.DesignerId != userId)
        {
            throw new AuthorizationException("无权操作该项目");
        }

        project.Status = ProjectStatus.Archived;
        db.SaveChanges();
    }

    public void AssignReviewer(int projectId, int userId, string role, int? reviewerId)
    {
        using var db = new ApplicationDbContext();
        var project = db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");

        if (role != Roles.Admin && project.DesignerId != userId)
        {
            throw new AuthorizationException("无权操作该项目");
        }

        if (reviewerId.HasValue && !db.Users.Any(u => u.Id == reviewerId.Value && u.Role == Roles.Reviewer))
        {
            throw new ValidationException("指定用户不是审校员");
        }

        project.ReviewerId = reviewerId;
        db.SaveChanges();
    }
}
