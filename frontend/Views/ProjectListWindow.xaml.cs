using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HullParametricSystem.Core;
using HullParametricSystem.Core.Entities;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;

namespace HullParametricSystem.UI.Views;

/// <summary>项目台账：项目列表、新建项目、进入建模工作台。</summary>
public partial class ProjectListWindow : Window
{
    private readonly UserSession _user;
    private readonly string _token;
    private readonly ProjectService _projects = new();

    private List<ShipProject> _items = new();

    public ProjectListWindow(UserSession user, string token)
    {
        InitializeComponent();

        _user = user;
        _token = token;

        UserText.Text = $"当前用户：{user.Username}（{RoleDisplay(user.Role)}）";
        ReviewCenterButton.Visibility = user.Role == Roles.Reviewer
            ? Visibility.Visible
            : Visibility.Collapsed;
        UserManagementButton.Visibility = user.Role == Roles.Admin
            ? Visibility.Visible
            : Visibility.Collapsed;
        TemplateManagementButton.Visibility = user.Role == Roles.Admin
            ? Visibility.Visible
            : Visibility.Collapsed;
        Loaded += (_, _) => Reload();
    }

    public event Action? LogoutRequested;

    private void Reload()
    {
        try
        {
            _items = _projects.List(_user.Id).ToList();
            ProjectGrid.ItemsSource = _items;
            StatusText.Text = $"共 {_items.Count} 个项目";
            DbPathText.Text = $"数据库：{DbConfig.DatabasePath}";
        }
        catch (Exception ex)
        {
            ShowError($"加载项目失败：{ex.Message}");
        }
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var shipType = (TypeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "未分类";
            double? speed = double.TryParse(SpeedBox.Text.Trim(), out var value) ? value : null;

            var project = _projects.Create(_user.Id, CodeBox.Text, NameBox.Text, shipType, speed);
            Reload();
            ShowInfo($"已创建项目：{project.ProjectCode} {project.Name}");
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"创建失败：{ex.Message}");
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (ProjectGrid.SelectedItem is not ShipProject project)
        {
            ShowError("请先在左侧列表中选择一个项目");
            return;
        }

        new ModelingWorkbenchWindow(_user, _token, project).Show();
    }

    private void ProjectGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ProjectGrid.SelectedItem is ShipProject)
        {
            Open_Click(sender, e);
        }
    }

    private void OpenReviewCenter_Click(object sender, RoutedEventArgs e)
    {
        new ReviewCenterWindow(_user, _token).Show();
    }

    private void OpenUserManagement_Click(object sender, RoutedEventArgs e)
    {
        new UserManagementWindow(_user).Show();
    }

    private void OpenTemplateManagement_Click(object sender, RoutedEventArgs e)
    {
        new TemplateManagementWindow(_user).Show();
    }

    private void Logout_Click(object sender, RoutedEventArgs e) => LogoutRequested?.Invoke();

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

    private static string RoleDisplay(string role) => role switch
    {
        Roles.Designer => "设计员",
        Roles.Reviewer => "审校员",
        Roles.Admin => "管理员",
        _ => role,
    };
}
