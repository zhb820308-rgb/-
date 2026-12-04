using System.Data;
using System.Windows;
using System.Windows.Media;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>方案版本对比：勾选 2~4 个版本，生成关键指标对比矩阵。</summary>
public partial class SchemeCompareWindow : Window
{
    private readonly ShipProject _project;
    private readonly UserSession _user;
    private readonly SchemeService _schemes = new();

    private IReadOnlyList<SchemeSnapshot> _snapshots = Array.Empty<SchemeSnapshot>();

    public SchemeCompareWindow(ShipProject project, UserSession user)
    {
        InitializeComponent();
        _project = project;
        _user = user;

        Title = $"方案对比 — {project.ProjectCode} · {project.Name}";
        Loaded += (_, _) => LoadSchemes();
    }

    private void LoadSchemes()
    {
        try
        {
            _snapshots = _schemes.List(_project.Id, _user.Id);
            SchemeList.ItemsSource = _snapshots
                .Select(s => $"{s.VersionTag} · {s.SchemeName}（∇ {s.Hydro.Volume:N0} m³）")
                .ToList();

            if (_snapshots.Count < 2)
            {
                ShowError("当前项目方案不足 2 个，请先在建模工作台保存方案快照");
            }
        }
        catch (Exception ex)
        {
            ShowError($"加载方案失败：{ex.Message}");
        }
    }

    private void Compare_Click(object sender, RoutedEventArgs e)
    {
        var selected = SchemeList.SelectedItems
            .Cast<object>()
            .Select(item => SchemeList.Items.IndexOf(item))
            .Where(i => i >= 0)
            .OrderBy(i => i)
            .ToList();
        if (selected.Count < 2 || selected.Count > 4)
        {
            ShowError("请选择 2 ~ 4 个方案");
            return;
        }

        try
        {
            var ids = selected.Select(i => _snapshots[i].Id).ToList();
            var comparison = _schemes.Compare(ids, _user.Id);
            FillComparison(comparison);
            MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x96, 0x69));
            MessageText.Text = $"已生成 {comparison.Schemes.Count} 个方案、{comparison.Rows.Count} 项指标对比";
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"对比失败：{ex.Message}");
        }
    }

    private void FillComparison(SchemeComparison comparison)
    {
        var dt = new DataTable();
        dt.Columns.Add("指标", typeof(string));
        dt.Columns.Add("单位", typeof(string));
        foreach (var scheme in comparison.Schemes)
        {
            dt.Columns.Add($"{scheme.VersionTag} {scheme.SchemeName}（{TranslateStatus(scheme.ReviewStatus)}）", typeof(string));
        }
        dt.Columns.Add("差异", typeof(string));

        foreach (var row in comparison.Rows)
        {
            var values = new List<object> { row.Label, row.Unit };
            values.AddRange(row.Values.Select(v => (object)v.ToString("N2")));
            values.Add(row.HasDifference ? "●" : string.Empty);
            dt.Rows.Add(values.ToArray());
        }

        CompareGrid.ItemsSource = dt.DefaultView;
    }

    private void ShowError(string message)
    {
        MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
        MessageText.Text = message;
    }

    private static string TranslateStatus(string status) => status switch
    {
        "draft" => "草稿",
        "pending" => "待审",
        "approved" => "已通过",
        "rejected" => "已驳回",
        _ => status,
    };
}
