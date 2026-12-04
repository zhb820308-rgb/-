using System.Text.Json;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// M6 方案版本管理服务（功能点 6-1）：
/// 保存参数快照（含静水力摘要与全吃水曲线）、版本列表、基于历史版本派生、2~4 方案对比。
/// </summary>
public class SchemeService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly ModelingService _modeling;
    private readonly HydrostaticService _hydrostatic;

    public SchemeService(ModelingService? modeling = null, HydrostaticService? hydrostatic = null)
    {
        _modeling = modeling ?? new ModelingService();
        _hydrostatic = hydrostatic ?? new HydrostaticService();
    }

    /// <summary>保存当前参数为独立版本（自动生成 V1.x 版本号）。</summary>
    public SchemeSnapshot Save(
        int projectId,
        int creatorId,
        HullParameters parameters,
        string schemeName,
        string? changeNote)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        schemeName = (schemeName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(schemeName))
        {
            throw new ValidationException("方案名称不能为空");
        }

        // 先做权限与状态校验，避免越权请求触发无效建模
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, creatorId);
        AccessControl.RequireSchemeAuthoring(db, projectId, user);

        // 建模与静水力摘要随快照一起固化
        var model = _modeling.Generate(parameters, ModelingResolution.High);
        var hydro = _hydrostatic.Calculate(model, parameters.T);
        var curves = _hydrostatic.CalculateCurves(model, 12);

        var version = NextVersion(db, projectId);
        var scheme = new HullScheme
        {
            ProjectId = projectId,
            VersionTag = version,
            SchemeName = schemeName,
            ParamsJson = JsonSerializer.Serialize(parameters),
            HydroSummaryJson = JsonSerializer.Serialize(hydro),
            HydroCurvesJson = JsonSerializer.Serialize(curves),
            ChangeNote = changeNote,
            CreatorId = creatorId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
        };

        db.HullSchemes.Add(scheme);
        db.SaveChanges();

        return new SchemeSnapshot
        {
            Id = scheme.Id,
            ProjectId = projectId,
            VersionTag = version,
            SchemeName = schemeName,
            Parameters = parameters,
            Hydro = hydro,
            ReviewStatus = scheme.ReviewStatus,
            ChangeNote = changeNote,
            CreatedAt = scheme.CreatedAt,
        };
    }

    public IReadOnlyList<SchemeSnapshot> List(int projectId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireVisibleProject(db, projectId, user);

        return db.HullSchemes
            .Where(s => s.ProjectId == projectId)
            .OrderBy(s => s.CreatedAt)
            .ToList()
            .Select(ToSnapshot)
            .ToList();
    }

    public SchemeSnapshot Get(int schemeId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        var entity = AccessControl.RequireVisibleScheme(db, schemeId, user);
        return ToSnapshot(entity);
    }

    /// <summary>基于历史版本派生新方案（版本回滚/分支）。</summary>
    public SchemeSnapshot Derive(int sourceSchemeId, int userId, string newName, string? changeNote)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        var source = ToSnapshot(AccessControl.RequireVisibleScheme(db, sourceSchemeId, user));
        return Save(source.ProjectId, userId, source.Parameters, newName, changeNote);
    }

    /// <summary>2~4 个方案的关键指标对比矩阵。</summary>
    public SchemeComparison Compare(IReadOnlyList<int> schemeIds, int userId)
    {
        ArgumentNullException.ThrowIfNull(schemeIds);
        if (schemeIds.Count < 2 || schemeIds.Count > 4)
        {
            throw new ValidationException("方案对比需要 2 ~ 4 个方案");
        }

        var schemes = schemeIds.Select(id => Get(id, userId)).ToList();
        var rows = new List<ComparisonRow>();

        void AddRow(string label, string unit, Func<SchemeSnapshot, double> selector)
        {
            var values = schemes.Select(selector).ToList();
            var max = values.Max();
            var min = values.Min();
            var hasDifference = max - min > Math.Max(Math.Abs(max) * 1e-3, 1e-9);
            rows.Add(new ComparisonRow
            {
                Label = label,
                Unit = unit,
                Values = values,
                HasDifference = hasDifference,
            });
        }

        AddRow("垂线间长 Lpp", "m", s => s.Parameters.Lpp);
        AddRow("型宽 B", "m", s => s.Parameters.B);
        AddRow("型深 D", "m", s => s.Parameters.D);
        AddRow("设计吃水 T", "m", s => s.Parameters.T);
        AddRow("方形系数 CB", "", s => s.Parameters.CB);
        AddRow("中横剖面系数 CM", "", s => s.Parameters.CM);
        AddRow("水线面系数 CWP", "", s => s.Parameters.CWP);
        AddRow("排水体积 ∇", "m³", s => s.Hydro.Volume);
        AddRow("海水排水量 Δ", "t", s => s.Hydro.Displacement);
        AddRow("浮心高度 KB", "m", s => s.Hydro.KB);
        AddRow("横稳心半径 BM_T", "m", s => s.Hydro.BMT);
        AddRow("浮心纵向位置 LCB", "m", s => s.Hydro.LCB);
        AddRow("每厘米吃水吨数 TPC", "t/cm", s => s.Hydro.TPC);
        AddRow("每厘米纵倾力矩 MTC", "t·m/cm", s => s.Hydro.MTC);
        AddRow("实际方形系数 Cb", "", s => s.Hydro.Cb);
        AddRow("湿表面积 S_W", "m²", s => s.Hydro.WettedSurface);

        return new SchemeComparison { Schemes = schemes, Rows = rows };
    }

    private static string NextVersion(ApplicationDbContext db, int projectId)
    {
        var count = db.HullSchemes.Count(s => s.ProjectId == projectId);
        return $"V1.{count}";
    }

    private static SchemeSnapshot ToSnapshot(HullScheme entity)
    {
        var parameters = JsonSerializer.Deserialize<HullParameters>(entity.ParamsJson, JsonOptions)
            ?? throw new ComputationException("方案参数解析失败");

        var hydro = string.IsNullOrWhiteSpace(entity.HydroSummaryJson)
            ? throw new ComputationException("方案缺少静水力摘要")
            : JsonSerializer.Deserialize<HydrostaticResult>(entity.HydroSummaryJson, JsonOptions)
              ?? throw new ComputationException("静水力摘要解析失败");

        return new SchemeSnapshot
        {
            Id = entity.Id,
            ProjectId = entity.ProjectId,
            VersionTag = entity.VersionTag,
            SchemeName = entity.SchemeName,
            Parameters = parameters,
            Hydro = hydro,
            ReviewStatus = entity.ReviewStatus,
            ChangeNote = entity.ChangeNote,
            CreatedAt = entity.CreatedAt,
        };
    }
}
