using System.Windows;
using HullParametricSystem.Core.Services;
using HullParametricSystem.Data;
using HullParametricSystem.UI.Views;

namespace HullParametricSystem.UI;

/// <summary>
/// 应用入口：启动前确保数据库存在，然后打开登录窗口。
/// 窗口切换由本类统一管理（ShutdownMode = OnExplicitShutdown）。
/// </summary>
public partial class App : Application
{
    /// <summary>正在切换窗口（关闭旧窗口不应触发应用退出）。</summary>
    private bool _isSwitching;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            InitializeDatabase.EnsureCreated();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"数据库初始化失败：{ex.Message}\n\n路径：{DbConfig.DatabasePath}",
                "启动失败",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ShowLogin();
    }

    private void ShowLogin()
    {
        _isSwitching = false;

        var login = new LoginWindow();
        login.LoginSucceeded += (user, token) =>
        {
            _isSwitching = true;
            login.Close();

            var main = new ProjectListWindow(user, token);
            main.LogoutRequested += () =>
            {
                _isSwitching = true;
                main.Close();
                ShowLogin();
            };
            main.Closed += (_, _) =>
            {
                if (!_isSwitching)
                {
                    Shutdown();
                }
            };

            _isSwitching = false;
            main.Show();
        };
        login.Closed += (_, _) =>
        {
            if (!_isSwitching)
            {
                Shutdown();
            }
        };

        login.Show();
    }
}
