using System.Text.Json;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// 母型船模板服务（阶段 5）：
/// 所有登录用户可读取；新增/修改/删除仅管理员；参数须通过现有校验器。
/// </summary>
public class TemplateService
{
    private readonly ParameterValidator _validator = new();

    /// <summary>模板列表（所有登录用户可读）。</summary>
    public IReadOnlyList<HullTemplate> List(int userId)
    {
        using var db = new ApplicationDbContext();
        AccessControl.RequireUser(db, userId);
        return db.HullTemplates.OrderBy(t => t.Id).ToList();
    }

    /// <summary>新增模板：仅管理员；名称唯一；参数通过工程校验。</summary>
    public HullTemplate Create(int userId, string templateName, string shipType, HullParameters parameters)
    {
        ValidateInput(templateName, parameters);

        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireAdmin(user);

        var name = templateName.Trim();
        if (db.HullTemplates.Any(t => t.TemplateName == name))
        {
            throw new ValidationException("模板名称已存在");
        }

        var template = new HullTemplate
        {
            TemplateName = name,
            ShipType = string.IsNullOrWhiteSpace(shipType) ? "未分类" : shipType.Trim(),
            ParamsJson = JsonSerializer.Serialize(parameters),
        };

        db.HullTemplates.Add(template);
        db.SaveChanges();
        return template;
    }

    /// <summary>修改模板：仅管理员；名称唯一；不影响已有方案快照。</summary>
    public void Update(
        int userId, int templateId, string templateName, string shipType, HullParameters parameters)
    {
        ValidateInput(templateName, parameters);

        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireAdmin(user);

        var template = db.HullTemplates.Find(templateId) ?? throw new NotFoundException("模板不存在");
        var name = templateName.Trim();
        if (db.HullTemplates.Any(t => t.TemplateName == name && t.Id != templateId))
        {
            throw new ValidationException("模板名称已存在");
        }

        template.TemplateName = name;
        template.ShipType = string.IsNullOrWhiteSpace(shipType) ? "未分类" : shipType.Trim();
        template.ParamsJson = JsonSerializer.Serialize(parameters);
        db.SaveChanges();
    }

    /// <summary>
    /// 删除模板：仅管理员。方案快照已序列化参数，不引用模板表，删除不影响历史方案。
    /// </summary>
    public void Delete(int userId, int templateId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireAdmin(user);

        var template = db.HullTemplates.Find(templateId) ?? throw new NotFoundException("模板不存在");
        db.HullTemplates.Remove(template);
        db.SaveChanges();
    }

    private void ValidateInput(string templateName, HullParameters parameters)
    {
        templateName = (templateName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(templateName))
        {
            throw new ValidationException("模板名称不能为空");
        }
        if (templateName.Length > 64)
        {
            throw new ValidationException("模板名称过长（最多 64 字符）");
        }

        ArgumentNullException.ThrowIfNull(parameters);
        _validator.EnsureValid(parameters);
    }
}
