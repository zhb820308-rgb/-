using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>管理员母型船模板管理：列表、新增、修改、删除。</summary>
public partial class TemplateManagementWindow : Window
{
    private readonly UserSession _user;
    private readonly TemplateService _templates = new();

    private HullTemplate? _selected;

    public TemplateManagementWindow(UserSession user)
    {
        InitializeComponent();

        _user = user;
        UserText.Text = $"管理员：{user.Username}";

        Loaded += (_, _) => Reload();
    }

    private void Reload()
    {
        try
        {
            var list = _templates.List(_user.Id);
            TemplateGrid.ItemsSource = list;
            StatusText.Text = $"共 {list.Count} 个模板";
            _selected = null;
            ClearForm();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"加载失败：{ex.Message}");
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Reload();

    private void Template_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = TemplateGrid.SelectedItem as HullTemplate;
        if (_selected is null)
        {
            return;
        }

        NameBox.Text = _selected.TemplateName;
        TypeBox.Text = _selected.ShipType;

        try
        {
            var p = JsonSerializer.Deserialize<HullParameters>(_selected.ParamsJson);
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
        }
        catch (Exception ex)
        {
            ShowError($"模板参数解析失败：{ex.Message}");
        }
    }

    private HullParameters ReadParameters()
    {
        double Get(TextBox box, string label)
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

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var template = _templates.Create(_user.Id, NameBox.Text, TypeBox.Text, ReadParameters());
            ShowInfo($"已新增模板：{template.TemplateName}");
            Reload();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"新增失败：{ex.Message}");
        }
    }

    private void Update_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            ShowError("请先选择模板");
            return;
        }

        try
        {
            _templates.Update(_user.Id, _selected.Id, NameBox.Text, TypeBox.Text, ReadParameters());
            ShowInfo($"已保存模板：{NameBox.Text}");
            Reload();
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

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            ShowError("请先选择模板");
            return;
        }

        var confirm = MessageBox.Show(
            $"确定删除模板「{_selected.TemplateName}」？\n已有方案快照不受影响。",
            "删除确认",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.OK)
        {
            return;
        }

        try
        {
            _templates.Delete(_user.Id, _selected.Id);
            ShowInfo("模板已删除");
            Reload();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"删除失败：{ex.Message}");
        }
    }

    private void ClearForm()
    {
        NameBox.Text = string.Empty;
        TypeBox.Text = string.Empty;
        foreach (var box in new[] { LppBox, BBox, DBox, TBox, CBBox, CMBox, CWPBox, KpmBox, BetaBox })
        {
            box.Text = string.Empty;
        }
        BetaBox.Text = "0";
    }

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
