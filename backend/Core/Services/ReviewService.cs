using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// 方案评审服务（阶段 2）：
/// 设计员提交 → 指派审校员通过/驳回 → 历史记录只追加；状态机 draft → pending → approved/rejected。
/// </summary>
public class ReviewService
{
    /// <summary>提交评审：仅项目负责人；方案须为 draft/rejected；项目未归档且已指派审校员。</summary>
    public void Submit(int schemeId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);

        var scheme = db.HullSchemes.Find(schemeId) ?? throw new NotFoundException("方案不存在");
        var project = db.ShipProjects.Find(scheme.ProjectId) ?? throw new NotFoundException("项目不存在");

        if (project.Status == ProjectStatus.Archived)
        {
            throw new ValidationException("项目已归档，禁止提交评审");
        }
        if (!AccessControl.CanAuthorScheme(project, user))
        {
            throw new AuthorizationException("仅项目负责人可提交评审");
        }
        if (scheme.ReviewStatus != ReviewStatus.Draft && scheme.ReviewStatus != ReviewStatus.Rejected)
        {
            throw new ValidationException($"当前状态（{scheme.ReviewStatus}）不可提交评审");
        }
        if (!project.ReviewerId.HasValue)
        {
            throw new ValidationException("项目尚未指派审校员");
        }

        scheme.ReviewStatus = ReviewStatus.Pending;
        scheme.SubmittedAt = DateTime.UtcNow;
        scheme.UpdatedAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    /// <summary>待审列表：仅审校员，返回指派给自己且处于 pending 的方案。</summary>
    public IReadOnlyList<PendingReviewItem> ListPending(int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        if (user.Role != Roles.Reviewer)
        {
            throw new AuthorizationException("仅审校员可查看待审列表");
        }

        return db.HullSchemes
            .Where(s => s.ReviewStatus == ReviewStatus.Pending)
            .Join(
                db.ShipProjects.Where(p => p.ReviewerId == userId && p.Status == ProjectStatus.Active),
                s => s.ProjectId,
                p => p.Id,
                (s, p) => new PendingReviewItem
                {
                    SchemeId = s.Id,
                    ProjectId = p.Id,
                    ProjectName = p.Name,
                    SchemeName = s.SchemeName,
                    VersionTag = s.VersionTag,
                    SubmittedAt = s.SubmittedAt,
                })
            .ToList()
            .OrderBy(x => x.SubmittedAt)
            .ToList();
    }

    /// <summary>执行评审：仅项目当前指派审校员；方案须为 pending；意见必填；记录只追加。</summary>
    public void Review(int schemeId, int reviewerId, string decision, string comment)
    {
        decision = (decision ?? string.Empty).Trim();
        comment = (comment ?? string.Empty).Trim();

        if (decision != ReviewDecision.Approved && decision != ReviewDecision.Rejected)
        {
            throw new ValidationException("评审结论必须为 approved 或 rejected");
        }
        if (string.IsNullOrEmpty(comment))
        {
            throw new ValidationException("评审批注意见不能为空");
        }

        using var db = new ApplicationDbContext();
        var reviewer = AccessControl.RequireUser(db, reviewerId);
        if (reviewer.Role != Roles.Reviewer)
        {
            throw new AuthorizationException("仅审校员可执行评审");
        }

        var scheme = db.HullSchemes.Find(schemeId) ?? throw new NotFoundException("方案不存在");
        var project = db.ShipProjects.Find(scheme.ProjectId) ?? throw new NotFoundException("项目不存在");

        if (project.ReviewerId != reviewerId)
        {
            throw new AuthorizationException("仅项目当前指派的审校员可执行评审");
        }
        if (scheme.ReviewStatus != ReviewStatus.Pending)
        {
            throw new ValidationException($"当前状态（{scheme.ReviewStatus}）不可评审");
        }

        scheme.ReviewStatus = decision == ReviewDecision.Approved
            ? ReviewStatus.Approved
            : ReviewStatus.Rejected;
        scheme.UpdatedAt = DateTime.UtcNow;

        db.ReviewRecords.Add(new ReviewRecord
        {
            SchemeId = schemeId,
            ReviewerId = reviewerId,
            Decision = decision,
            Comment = comment,
            CreatedAt = DateTime.UtcNow,
        });

        db.SaveChanges();
    }

    /// <summary>评审历史：跟随方案可见性，按时间升序。</summary>
    public IReadOnlyList<ReviewRecordInfo> GetHistory(int schemeId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireVisibleScheme(db, schemeId, user);

        return db.ReviewRecords
            .Where(r => r.SchemeId == schemeId)
            .OrderBy(r => r.CreatedAt)
            .Select(r => new ReviewRecordInfo
            {
                ReviewerName = r.Reviewer != null ? r.Reviewer.Username : "(已删除)",
                Decision = r.Decision,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt,
            })
            .ToList();
    }
}
