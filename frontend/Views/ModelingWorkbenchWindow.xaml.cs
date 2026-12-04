using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using HelixToolkit.Wpf;
using HullParametricSystem.Core;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;
using Microsoft.Win32;

namespace HullParametricSystem.UI.Views;

/// <summary>建模工作台：参数配置 → 校验 → 三维建模 → 静水力摘要 → 方案快照与导出。</summary>
public partial class ModelingWorkbenchWindow : Window
{
    private readonly UserSession _user;
    private readonly string _token;
    private readonly ShipProject _project;

    private readonly ModelingService _modeling = new();
    private readonly HydrostaticService _hydrostatic = new();
    private readonly ParameterValidator _validator = new();
    private readonly SchemeService _schemes = new();
    private readonly ExportService _export = new();
    private readonly ReviewService _reviews = new();
    private readonly TemplateService _templates = new();

    private HullModel? _model;
    private HydrostaticResult? _hydro;
    private bool _loadingTemplate;
    private bool _canEdit;
    private int? _lastSavedSchemeId;

    public ModelingWorkbenchWindow(UserSession user, string token, ShipProject project)
    {
        InitializeComponent();

        _user = user;
        _token = token;
        _project = project;
        _canEdit = user.Role == Roles.Designer && project.DesignerId == user.Id;

        TitleText.Text = $"{project.ProjectCode} · {project.Name}";
        StatusText.Text = $"当前用户：{user.Username}（{RoleDisplay(user.Role)}）　|　船型：{project.ShipType}";

        LoadTemplates();

        Loaded += (_, _) =>
        {
            ApplyReadOnlyMode();
            LoadLatestScheme();
        };
    }

    private void LoadTemplates()
    {
        try
        {
            var templates = _templates.List(_user.Id);

            _loadingTemplate = true;
            TemplateCombo.ItemsSource = templates;
            if (templates.Count > 0)
            {
                TemplateCombo.SelectedIndex = 0;
            }
            _loadingTemplate = false;
        }
        catch (Exception ex)
        {
            ShowError($"模板加载失败：{ex.Message}");
        }
    }

    private void Template_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_loadingTemplate || TemplateCombo.SelectedItem is not HullTemplate template)
        {
            return;
        }

        try
        {
            var p = JsonSerializer.Deserialize<HullParameters>(template.ParamsJson);
            if (p is null)
            {
                return;
            }

            LppBox.Text = p.Lpp.ToString("0.###");
            BBox.Text = p.B.ToString("0.###");
            DBox.Text = p.D.ToString("0.###");
            TBox.Text = p.T.ToString("0.###");
            CBBox.Text = p.CB.ToString("0.####");
            CMBox.Text = p.CM.ToString("0.####");
            CWPBox.Text = p.CWP.ToString("0.####");
            KpmBox.Text = p.Kpm.ToString("0.###");
            BetaBox.Text = p.Beta.ToString("0.###");

            ShowInfo($"已载入模板：{template.TemplateName}");
        }
        catch (Exception ex)
        {
            ShowError($"模板解析失败：{ex.Message}");
        }
    }

    private HullParameters ReadParameters()
    {
        double Get(System.Windows.Controls.TextBox box, string label)
        {
            if (!double.TryParse(box.Text.Trim(), out var value))
            {
                throw new ValidationException($"{label} 不是有效数字");
            }
            return value;
        }

        return new HullParameters
        {
            Lpp = Get(LppBox, "Lpp"),
            B = Get(BBox, "B"),
            D = Get(DBox, "D"),
            T = Get(TBox, "T"),
            CB = Get(CBBox, "CB"),
            CM = Get(CMBox, "CM"),
            CWP = Get(CWPBox, "CWP"),
            Kpm = Get(KpmBox, "Kpm"),
            Beta = Get(BetaBox, "β"),
        };
    }

    private void Generate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var parameters = ReadParameters();
            var validation = _validator.Validate(parameters);
            if (!validation.IsValid)
            {
                var lines = validation.All.Select(v => $"· {v.Field}：{v.Message}").Take(6);
                ShowError("参数校验未通过：\n" + string.Join("\n", lines));
                return;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            _model = _modeling.Generate(parameters, ModelingResolution.High);
            _hydro = _hydrostatic.Calculate(_model, parameters.T);
            sw.Stop();

            RenderModel(_model);
            ShowHydro(_hydro);
            ShowInfo($"建模完成：{_model.Mesh.VertexCount:N0} 顶点 / {_model.Mesh.TriangleCount:N0} 三角面（{sw.ElapsedMilliseconds} ms）");
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"建模失败：{ex.Message}");
        }
    }

    private void RenderModel(HullModel model)
    {
        Viewport.Children.Clear();
        Viewport.Children.Add(new DefaultLights());

        var mesh = new MeshGeometry3D();
        foreach (var vid in model.Mesh.VertexIndices())
        {
            var v = model.Mesh.GetVertex(vid);
            // 船体坐标 z 向上 → WPF 右手系 Y 向上
            mesh.Positions.Add(new Point3D(v.x, v.z, v.y));
        }

        foreach (var tid in model.Mesh.TriangleIndices())
        {
            var t = model.Mesh.GetTriangle(tid);
            mesh.TriangleIndices.Add(t.a);
            mesh.TriangleIndices.Add(t.b);
            mesh.TriangleIndices.Add(t.c);
        }
        mesh.Freeze();

        var material = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0x5B, 0x8D, 0xEF)));
        var geometry = new Model3DGroup();
        geometry.Children.Add(new GeometryModel3D(mesh, material) { BackMaterial = material });

        Viewport.Children.Add(new ModelVisual3D { Content = geometry });
        Viewport.ZoomExtents(400);
    }

    private void ShowHydro(HydrostaticResult r)
    {
        HydroText.Text = string.Join("\n",
            $"排水体积 ∇：{r.Volume:N0} m³",
            $"海水排水量 Δ：{r.Displacement:N0} t",
            $"浮心高度 KB：{r.KB:F2} m",
            $"横稳心半径 BM_T：{r.BMT:F2} m",
            $"浮心纵向 LCB：{r.LCB:F2} m",
            $"漂心纵向 LCF：{r.LCF:F2} m",
            $"水线面面积 A_W：{r.WaterplaneArea:N0} m²",
            $"每厘米吃水吨数 TPC：{r.TPC:F2} t/cm",
            $"每厘米纵倾力矩 MTC：{r.MTC:F2} t·m/cm",
            $"实际方形系数 Cb：{r.Cb:F4}",
            $"湿表面积 S_W：{r.WettedSurface:N0} m²");
    }

    private void SaveScheme_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null || _hydro is null)
        {
            ShowError("请先生成模型");
            return;
        }

        var name = SchemeNameBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            ShowError("请输入方案名称");
            return;
        }

        try
        {
            var parameters = ReadParameters();
            var snapshot = _schemes.Save(_project.Id, _user.Id, parameters, name, NoteBox.Text.Trim());
            _lastSavedSchemeId = snapshot.Id;
            ShowInfo($"已保存 {snapshot.VersionTag}：{snapshot.SchemeName}");
            SchemeNameBox.Text = $"方案 {snapshot.Id}";
            RefreshReviewStatus();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"保存失败：{ex.Message}");
        }
    }

    private void ExportStl_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "STL 模型|*.stl",
            FileName = $"{_project.ProjectCode}.stl",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _export.ExportStl(_model, dialog.FileName, _project.Id, _user.Id);
            ShowInfo($"已导出 STL：{dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError($"导出失败：{ex.Message}");
        }
    }

    private void ExportObj_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "OBJ 模型|*.obj",
            FileName = $"{_project.ProjectCode}.obj",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _export.ExportObj(_model, dialog.FileName, _project.Id, _user.Id);
            ShowInfo($"已导出 OBJ：{dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError($"导出失败：{ex.Message}");
        }
    }

    private void ExportOffsets_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV 型值表|*.csv",
            FileName = $"{_project.ProjectCode}_offsets.csv",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _export.ExportOffsetsCsv(_model, dialog.FileName, _project.Id, _user.Id);
            ShowInfo($"已导出型值表：{dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError($"导出失败：{ex.Message}");
        }
    }

    private void ExportHydro_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "CSV 静水力表|*.csv",
            FileName = $"{_project.ProjectCode}_hydrostatics.csv",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var curves = _hydrostatic.CalculateCurves(_model, 12);
            _export.ExportHydroCsv(curves, dialog.FileName, _project.Id, _user.Id);
            ShowInfo($"已导出静水力表：{dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError($"导出失败：{ex.Message}");
        }
    }

    private void OpenLinesPlan_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }
        new LinesPlanWindow(_model).Show();
    }

    private void OpenHydro_Click(object sender, RoutedEventArgs e)
    {
        if (_model is null)
        {
            ShowError("请先生成模型");
            return;
        }
        new HydrostaticsWindow(_model).Show();
    }

    private void OpenCompare_Click(object sender, RoutedEventArgs e)
    {
        new SchemeCompareWindow(_project, _user).Show();
    }

    private void ApplyReadOnlyMode()
    {
        if (_canEdit)
        {
            return;
        }

        foreach (var box in new[] { LppBox, BBox, DBox, TBox, CBBox, CMBox, CWPBox, KpmBox, BetaBox })
        {
            box.IsReadOnly = true;
            box.Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6));
        }

        TemplateCombo.IsEnabled = false;
        SaveButton.Visibility = Visibility.Collapsed;
        SubmitReviewButton.Visibility = Visibility.Collapsed;
        DeriveButton.Visibility = Visibility.Collapsed;
        ExportPanel.Visibility = Visibility.Collapsed;
        ReadOnlyHint.Visibility = Visibility.Visible;
    }

    private void LoadLatestScheme()
    {
        try
        {
            var latest = _schemes.List(_project.Id, _user.Id).LastOrDefault();
            if (latest is null)
            {
                return;
            }
            _lastSavedSchemeId = latest.Id;
            RefreshReviewStatus();
        }
        catch (AppException)
        {
            // 无可见方案时保持初始状态
        }
    }

    private void RefreshReviewStatus()
    {
        if (_lastSavedSchemeId is null)
        {
            ReviewStatusText.Text = "尚未保存方案";
            SubmitReviewButton.IsEnabled = false;
            DeriveButton.Visibility = Visibility.Collapsed;
            ReviewCommentText.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            var snapshot = _schemes.Get(_lastSavedSchemeId.Value, _user.Id);
            ReviewStatusText.Text = $"{snapshot.VersionTag}：{TranslateStatus(snapshot.ReviewStatus)}";

            var history = _reviews.GetHistory(snapshot.Id, _user.Id);
            var lastRejected = history.LastOrDefault(r => r.Decision == ReviewDecision.Rejected);
            var isRejected = snapshot.ReviewStatus == ReviewStatus.Rejected && lastRejected is not null;

            if (isRejected)
            {
                ReviewCommentText.Text = $"驳回意见（{lastRejected!.ReviewerName}）：{lastRejected.Comment}";
                ReviewCommentText.Visibility = Visibility.Visible;
                DeriveButton.Visibility = _canEdit ? Visibility.Visible : Visibility.Collapsed;
                DeriveButton.IsEnabled = _canEdit;
            }
            else
            {
                ReviewCommentText.Visibility = Visibility.Collapsed;
                DeriveButton.Visibility = Visibility.Collapsed;
            }

            SubmitReviewButton.IsEnabled = _canEdit
                && (snapshot.ReviewStatus == ReviewStatus.Draft || snapshot.ReviewStatus == ReviewStatus.Rejected);
        }
        catch (AppException ex)
        {
            ReviewStatusText.Text = ex.Message;
        }
    }

    private void SubmitReview_Click(object sender, RoutedEventArgs e)
    {
        if (_lastSavedSchemeId is null)
        {
            ShowError("请先保存方案");
            return;
        }

        try
        {
            _reviews.Submit(_lastSavedSchemeId.Value, _user.Id);
            ShowInfo("已提交评审，等待审校员处理");
            RefreshReviewStatus();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"提交失败：{ex.Message}");
        }
    }

    private void Derive_Click(object sender, RoutedEventArgs e)
    {
        if (_lastSavedSchemeId is null)
        {
            return;
        }

        try
        {
            var name = SchemeNameBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                name = "修订方案";
            }

            var derived = _schemes.Derive(_lastSavedSchemeId.Value, _user.Id, name, "基于驳回意见修订");
            _lastSavedSchemeId = derived.Id;
            ShowInfo($"已派生 {derived.VersionTag}，可修改参数后重新保存或直接提交评审");
            RefreshReviewStatus();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"派生失败：{ex.Message}");
        }
    }

    private static string TranslateStatus(string status) => status switch
    {
        ReviewStatus.Draft => "草稿",
        ReviewStatus.Pending => "待审",
        ReviewStatus.Approved => "已通过",
        ReviewStatus.Rejected => "已驳回",
        _ => status,
    };

    private static string RoleDisplay(string role) => role switch
    {
        Roles.Designer => "设计员",
        Roles.Reviewer => "审校员",
        Roles.Admin => "管理员",
        _ => role,
    };

    private void Back_Click(object sender, RoutedEventArgs e) => Close();

    private void ShowError(string message)
    {
        MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0x26, 0x26));
        MessageText.Text = message;
    }

    private void ShowInfo(string message)
    {
        MessageText.Foreground = new SolidColorBrush(Color.FromRgb(0x05, 0x96, 0x69));
        MessageText.Text = message;
    }
}
