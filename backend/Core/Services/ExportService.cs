using System.Text;
using g3;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Security;
using HullParametricSystem.Data;

namespace HullParametricSystem.Core.Services;

/// <summary>
/// 工程成果导出服务：STL / OBJ 三维网格、型值表 CSV、静水力要素 CSV。
/// 所有导出入口先校验当前用户对项目具有可见性，避免绕过界面直接导出他人成果。
/// </summary>
public class ExportService
{
    public string ExportStl(HullModel model, string path, int projectId, int userId)
    {
        ArgumentNullException.ThrowIfNull(model);
        RequireExportAccess(projectId, userId);
        EnsureDirectory(path);

        var meshes = new List<WriteMesh> { new WriteMesh(model.Mesh) };
        StandardMeshWriter.WriteFile(path, meshes, WriteOptions.Defaults);
        return path;
    }

    public string ExportObj(HullModel model, string path, int projectId, int userId)
    {
        ArgumentNullException.ThrowIfNull(model);
        RequireExportAccess(projectId, userId);
        EnsureDirectory(path);

        var meshes = new List<WriteMesh> { new WriteMesh(model.Mesh) };
        StandardMeshWriter.WriteFile(path, meshes, WriteOptions.Defaults);
        return path;
    }

    /// <summary>导出标准型值表（站 × 水线半宽矩阵）。</summary>
    public string ExportOffsetsCsv(
        HullModel model, string path, int projectId, int userId, int waterlineCount = 8)
    {
        ArgumentNullException.ThrowIfNull(model);
        RequireExportAccess(projectId, userId);
        EnsureDirectory(path);

        var table = new SectionSlicerService().GetOffsetTable(model, waterlineCount);
        File.WriteAllText(path, table.ToCsv(), new UTF8Encoding(true));
        return path;
    }

    /// <summary>导出全吃水静水力要素表。</summary>
    public string ExportHydroCsv(
        IReadOnlyList<HydrostaticResult> results, string path, int projectId, int userId)
    {
        ArgumentNullException.ThrowIfNull(results);
        RequireExportAccess(projectId, userId);
        EnsureDirectory(path);

        var sb = new StringBuilder();
        sb.AppendLine("吃水(m),排水体积(m³),排水量(t),水线面面积(m²),TPC(t/cm),KB(m),BM_T(m),LCB(m),LCF(m),MTC(t·m/cm),Cb,Cwp,湿表面积(m²)");

        foreach (var r in results)
        {
            sb.AppendLine(string.Join(",",
                r.Draft.ToString("F3"),
                r.Volume.ToString("F3"),
                r.Displacement.ToString("F3"),
                r.WaterplaneArea.ToString("F3"),
                r.TPC.ToString("F4"),
                r.KB.ToString("F4"),
                r.BMT.ToString("F4"),
                r.LCB.ToString("F4"),
                r.LCF.ToString("F4"),
                r.MTC.ToString("F4"),
                r.Cb.ToString("F5"),
                r.Cwp.ToString("F5"),
                r.WettedSurface.ToString("F3")));
        }

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        return path;
    }

    private static void EnsureDirectory(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    /// <summary>导出前校验：当前用户对项目具有可见性。</summary>
    private static void RequireExportAccess(int projectId, int userId)
    {
        using var db = new ApplicationDbContext();
        var user = AccessControl.RequireUser(db, userId);
        AccessControl.RequireVisibleProject(db, projectId, user);
    }
}
