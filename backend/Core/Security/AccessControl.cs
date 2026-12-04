using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Security;

/// <summary>
/// 服务层统一授权入口。
/// 所有判定均以数据库中的当前用户与角色为准，不信任 UI 传入的角色值；
/// 未知角色一律按拒绝处理，绝不默认「可见全部」。
/// </summary>
public static class AccessControl
{
    /// <summary>加载用户并校验存在与启用状态。</summary>
    public static User RequireUser(ApplicationDbContext db, int userId)
    {
        var user = db.Users.Find(userId);
        if (user is null)
        {
            throw new AuthenticationException("用户不存在或未登录");
        }
        if (!user.IsActive)
        {
            throw new AuthenticationException("账号已停用");
        }
        return user;
    }

    public static void RequireAdmin(User user)
    {
        if (user.Role != Roles.Admin)
        {
            throw new AuthorizationException("需要管理员权限");
        }
    }

    /// <summary>项目可见性：管理员全部；设计员本人负责；审校员被指派；其他角色拒绝。</summary>
    public static bool CanView(ShipProject project, User user) => user.Role switch
    {
        Roles.Admin => true,
        Roles.Designer => project.DesignerId == user.Id,
        Roles.Reviewer => project.ReviewerId == user.Id,
        _ => false,
    };

    /// <summary>项目编辑（归档、指派审校员）：管理员或项目负责人。</summary>
    public static bool CanEditProject(ShipProject project, User user) =>
        user.Role == Roles.Admin
        || (user.Role == Roles.Designer && project.DesignerId == user.Id);

    /// <summary>方案编辑：仅项目负责人本人；管理员不代替设计员编辑。</summary>
    public static bool CanAuthorScheme(ShipProject project, User user) =>
        user.Role == Roles.Designer && project.DesignerId == user.Id;

    public static ShipProject RequireVisibleProject(ApplicationDbContext db, int projectId, User user)
    {
        var project = db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");
        if (!CanView(project, user))
        {
            throw new AuthorizationException("无权访问该项目");
        }
        return project;
    }

    public static ShipProject RequireEditableProject(ApplicationDbContext db, int projectId, User user)
    {
        var project = db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");
        if (!CanEditProject(project, user))
        {
            throw new AuthorizationException("无权操作该项目");
        }
        return project;
    }

    /// <summary>方案写入：项目未归档且当前用户为项目负责人。</summary>
    public static ShipProject RequireSchemeAuthoring(ApplicationDbContext db, int projectId, User user)
    {
        var project = db.ShipProjects.Find(projectId) ?? throw new NotFoundException("项目不存在");
        if (project.Status == ProjectStatus.Archived)
        {
            throw new ValidationException("项目已归档，禁止修改方案");
        }
        if (!CanAuthorScheme(project, user))
        {
            throw new AuthorizationException("无权在该项目下编辑方案");
        }
        return project;
    }

    /// <summary>方案可见性：跟随所属项目的可见性。</summary>
    public static HullScheme RequireVisibleScheme(ApplicationDbContext db, int schemeId, User user)
    {
        var scheme = db.HullSchemes.Find(schemeId) ?? throw new NotFoundException("方案不存在");
        var project = db.ShipProjects.Find(scheme.ProjectId) ?? throw new NotFoundException("项目不存在");
        if (!CanView(project, user))
        {
            throw new AuthorizationException("无权访问该方案");
        }
        return scheme;
    }
}
