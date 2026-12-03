namespace HullParametricSystem.Data;

/// <summary>SQLite 连接配置。默认数据库文件位于应用程序目录下 database/hull_system.db，可通过 <see cref="DatabasePath"/> 覆盖。</summary>
public static class DbConfig
{
    private static string? _databasePathOverride;

    public static string DatabasePath
    {
        get => _databasePathOverride ?? DefaultDatabasePath;
        set => _databasePathOverride = value;
    }

    public static string DefaultDatabasePath =>
        Path.Combine(AppContext.BaseDirectory, "database", "hull_system.db");

    public static string ConnectionString => $"Data Source={DatabasePath}";
}
