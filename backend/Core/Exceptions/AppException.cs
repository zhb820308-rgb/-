namespace HullParametricSystem.Core.Exceptions;

/// <summary>业务异常基类：携带错误码，替代原 HTTP 统一响应中的 code 字段。</summary>
public abstract class AppException : Exception
{
    public string Code { get; }

    protected AppException(string code, string message) : base(message)
    {
        Code = code;
    }
}

/// <summary>40001 参数格式错误（空值、非法数值等）。</summary>
public class ValidationException : AppException
{
    public ValidationException(string message) : base("40001", message) { }
}

/// <summary>单个违规字段明细，携带字段名、说明与建议区间。</summary>
public sealed record FieldViolation(string Field, string Message, string? Suggestion);

/// <summary>40002 约束冲突，携带违规字段与建议区间。</summary>
public class ConstraintViolationException : AppException
{
    public IReadOnlyList<FieldViolation> Violations { get; }

    public ConstraintViolationException(string message, IEnumerable<FieldViolation>? violations = null)
        : base("40002", message)
    {
        Violations = (violations ?? Array.Empty<FieldViolation>()).ToList();
    }
}

/// <summary>40101 未登录/令牌失效。</summary>
public class AuthenticationException : AppException
{
    public AuthenticationException(string message) : base("40101", message) { }
}

/// <summary>40301 权限不足。</summary>
public class AuthorizationException : AppException
{
    public AuthorizationException(string message) : base("40301", message) { }
}

/// <summary>40401 资源不存在。</summary>
public class NotFoundException : AppException
{
    public NotFoundException(string message) : base("40401", message) { }
}

/// <summary>50001 数值计算异常。</summary>
public class ComputationException : AppException
{
    public ComputationException(string message) : base("50001", message) { }
}
