using System.Windows.Input;
using HullParametricSystem.Core.Exceptions;
using HullParametricSystem.Core.Services;

namespace HullParametricSystem.UI.ViewModels;

/// <summary>
/// 登录视图模型：调用后端 AuthService 完成登录，向视图暴露输入、错误提示与登录命令。
/// 登录成功后通过 <see cref="LoginSucceeded"/> 通知视图跳转，不直接引用 Window。
/// </summary>
public class LoginViewModel : ViewModelBase
{
    private readonly AuthService _authService = new();

    private string _username = string.Empty;
    private string _password = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    /// <summary>登录成功：携带当前用户会话与 JWT 令牌。</summary>
    public event Action<UserSession, string>? LoginSucceeded;

    public LoginViewModel()
    {
        LoginCommand = new RelayCommand(_ => Login(), _ => !IsBusy);
    }

    public string Username
    {
        get => _username;
        set
        {
            if (SetProperty(ref _username, value))
            {
                ClearError();
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
            {
                ClearError();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public ICommand LoginCommand { get; }

    private void Login()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorMessage = "请输入用户名";
            return;
        }

        if (string.IsNullOrEmpty(Password))
        {
            ErrorMessage = "请输入密码";
            return;
        }

        IsBusy = true;
        try
        {
            var token = _authService.Login(Username.Trim(), Password);
            var user = _authService.GetCurrentUser(token);
            LoginSucceeded?.Invoke(user, token);
        }
        catch (AppException ex)
        {
            // ValidationException / AuthenticationException 等：直接展示业务提示
            // （"用户不存在" / "密码错误" / "令牌无效或已过期"）
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"登录失败：{ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearError()
    {
        if (HasError)
        {
            ErrorMessage = string.Empty;
        }
    }
}
