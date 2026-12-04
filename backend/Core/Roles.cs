namespace HullParametricSystem.Core;

/// <summary>用户角色常量（三角色 RBAC）。</summary>
public static class Roles
{
    public const string Designer = "designer";
    public const string Reviewer = "reviewer";
    public const string Admin = "admin";
}

/// <summary>船型项目状态常量。</summary>
public static class ProjectStatus
{
    public const string Active = "active";
    public const string Archived = "archived";
}

/// <summary>方案评审状态：draft → pending → approved / rejected。</summary>
public static class ReviewStatus
{
    public const string Draft = "draft";
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
}

/// <summary>评审结论常量。</summary>
public static class ReviewDecision
{
    public const string Approved = "approved";
    public const string Rejected = "rejected";
}
