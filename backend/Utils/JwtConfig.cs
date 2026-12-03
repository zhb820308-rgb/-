namespace HullParametricSystem.Utils;

/// <summary>JWT 配置。默认值为开发环境配置；生产环境需覆盖为强随机密钥。</summary>
public static class JwtConfig
{
    /// <summary>HS256 签名密钥，长度必须 >= 32 字节。</summary>
    public static string Secret { get; set; } = "HullParametricSystem-DevOnly-Secret-Key-ChangeMe-2026!";

    public static string Issuer { get; set; } = "HullParametricSystem";

    public static string Audience { get; set; } = "HullParametricSystem.Client";

    /// <summary>令牌有效期（分钟）。</summary>
    public static int ExpiryMinutes { get; set; } = 24 * 60;
}
