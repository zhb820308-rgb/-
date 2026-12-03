using System.Windows;
using HullParametricSystem.Core.Services;
using HullParametricSystem.UI.ViewModels;

namespace HullParametricSystem.UI.Views;

/// <summary>登录窗口：仅负责视图行为，登录逻辑在 LoginViewModel 中。</summary>
public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;

    public LoginWindow()
    {
        InitializeComponent();

        _viewModel = new LoginViewModel();
        _viewModel.LoginSucceeded += (user, token) => LoginSucceeded?.Invoke(user, token);
        DataContext = _viewModel;

        Loaded += (_, _) => UsernameBox.Focus();
    }

    /// <summary>登录成功（用户会话 + JWT 令牌），由 App 负责切换窗口。</summary>
    public event Action<UserSession, string>? LoginSucceeded;

    private void PasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        // PasswordBox.Password 出于安全考虑不可绑定，这里手动同步到 ViewModel。
        _viewModel.Password = PasswordBox.Password;
    }
}
