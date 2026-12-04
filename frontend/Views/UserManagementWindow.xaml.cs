using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HullParametricSystem.Core.Models;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.Views;

/// <summary>管理员用户管理：列表、角色调整、密码重置、启用/停用。</summary>
public partial class UserManagementWindow : Window
{
    private readonly UserSession _user;
    private readonly UserService _users = new();

    private UserInfo? _selected;

    public UserManagementWindow(UserSession user)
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
            var list = _users.List(_user.Id);
            UserGrid.ItemsSource = list;
            StatusText.Text = $"共 {list.Count} 个账号";
            _selected = null;
            SelectedText.Text = "未选择用户";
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

    private void User_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = UserGrid.SelectedItem as UserInfo;
        if (_selected is null)
        {
            SelectedText.Text = "未选择用户";
            return;
        }

        SelectedText.Text = $"{_selected.Username}（ID {_selected.Id}）\n角色：{_selected.Role}　状态：{(_selected.IsActive ? "启用" : "停用")}";

        for (int i = 0; i < RoleCombo.Items.Count; i++)
        {
            if (RoleCombo.Items[i] is ComboBoxItem item && item.Content?.ToString() == _selected.Role)
            {
                RoleCombo.SelectedIndex = i;
                break;
            }
        }
    }

    private void ChangeRole_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            ShowError("请先选择用户");
            return;
        }

        var role = (RoleCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
        if (string.IsNullOrEmpty(role))
        {
            ShowError("请选择目标角色");
            return;
        }

        try
        {
            _users.ChangeRole(_user.Id, _selected.Id, role);
            ShowInfo($"已将 {_selected.Username} 调整为 {role}");
            Reload();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"操作失败：{ex.Message}");
        }
    }

    private void ResetPassword_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            ShowError("请先选择用户");
            return;
        }

        try
        {
            _users.ResetPassword(_user.Id, _selected.Id, PasswordBox.Text);
            PasswordBox.Text = string.Empty;
            ShowInfo($"已重置 {_selected.Username} 的密码");
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"操作失败：{ex.Message}");
        }
    }

    private void ToggleActive_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            ShowError("请先选择用户");
            return;
        }

        try
        {
            _users.SetActive(_user.Id, _selected.Id, !_selected.IsActive);
            ShowInfo($"{( _selected.IsActive ? "已停用" : "已启用")} {_selected.Username}");
            Reload();
        }
        catch (AppException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"操作失败：{ex.Message}");
        }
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
