using Microsoft.Data.Sqlite;

namespace HullParametricSystem.Data;

/// <summary>
/// 轻量级数据库迁移器：为已有库补充评审与账号状态字段，不依赖删库重建。
/// 特性：幂等（先检查列/表是否存在）、事务（失败回滚且不写版本号）、迁移前自动备份。
/// 新装库（EnsureCreated 已含新结构）与旧库升级走同一路径。
/// </summary>
public static class SchemaMigrator
{
    /// <summary>当前目标版本。v1 = 初始 4 表；v2 = 评审状态 + 账号启用 + 评审记录。</summary>
    public const int CurrentVersion = 2;

    public static void Migrate(string databasePath)
    {
        var existed = File.Exists(databasePath);
        var existingVersion = existed ? ReadVersion(databasePath) : 0;

        // 仅对「已有业务数据的旧库」备份：新装库（空表）与已是最新版的库不备份
        if (existed && existingVersion < CurrentVersion
            && (existingVersion > 0 || HasBusinessData(databasePath)))
        {
            Backup(databasePath);
        }

        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using var transaction = connection.BeginTransaction();
        try
        {
            EnsureVersionTable(connection, transaction);
            var version = ReadVersion(connection, transaction);

            if (version < 2)
            {
                ApplyV2(connection, transaction);
            }

            WriteVersion(connection, transaction, CurrentVersion);
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    /// <summary>v2：方案评审状态、提交时间、账号启用、评审记录表。</summary>
    private static void ApplyV2(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumnIfMissing(connection, transaction, "hull_schemes", "review_status",
            "TEXT NOT NULL DEFAULT 'draft'");
        AddColumnIfMissing(connection, transaction, "hull_schemes", "submitted_at", "TEXT NULL");
        AddColumnIfMissing(connection, transaction, "users", "is_active", "INTEGER NOT NULL DEFAULT 1");

        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS review_records (
                id INTEGER NOT NULL CONSTRAINT "PK_review_records" PRIMARY KEY AUTOINCREMENT,
                scheme_id INTEGER NOT NULL,
                reviewer_id INTEGER NULL,
                decision TEXT NOT NULL,
                comment TEXT NOT NULL,
                created_at TEXT NOT NULL,
                CONSTRAINT "FK_review_records_hull_schemes_scheme_id"
                    FOREIGN KEY (scheme_id) REFERENCES hull_schemes (id) ON DELETE CASCADE,
                CONSTRAINT "FK_review_records_users_reviewer_id"
                    FOREIGN KEY (reviewer_id) REFERENCES users (id) ON DELETE SET NULL
            );
            """);

        Execute(connection, transaction,
            "CREATE INDEX IF NOT EXISTS \"IX_review_records_scheme_id\" ON review_records (scheme_id);");
    }

    private static void EnsureVersionTable(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction,
            "CREATE TABLE IF NOT EXISTS schema_versions (version INTEGER PRIMARY KEY, applied_at TEXT NOT NULL);");
    }

    private static void AddColumnIfMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column,
        string definition)
    {
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = $"PRAGMA table_info(\"{table}\");";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        Execute(connection, transaction,
            $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition};");
    }

    private static int ReadVersion(string databasePath)
    {
        try
        {
            using var connection = new SqliteConnection($"Data Source={databasePath}");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT name FROM sqlite_master WHERE type='table' AND name='schema_versions';";
            if (command.ExecuteScalar() is null)
            {
                return 0;
            }

            command.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_versions;";
            return Convert.ToInt32(command.ExecuteScalar() ?? 0);
        }
        catch
        {
            return 0;
        }
    }

    private static bool HasBusinessData(string databasePath)
    {
        try
        {
            using var connection = new SqliteConnection($"Data Source={databasePath}");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT name FROM sqlite_master WHERE type='table' AND name='users';";
            if (command.ExecuteScalar() is null)
            {
                return false;
            }

            command.CommandText = "SELECT COUNT(*) FROM users;";
            return Convert.ToInt32(command.ExecuteScalar() ?? 0) > 0;
        }
        catch
        {
            return false;
        }
    }

    private static int ReadVersion(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_versions;";
        return Convert.ToInt32(command.ExecuteScalar() ?? 0);
    }

    private static void WriteVersion(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT OR IGNORE INTO schema_versions (version, applied_at) VALUES ($version, $appliedAt);";
        command.Parameters.AddWithValue("$version", version);
        command.Parameters.AddWithValue("$appliedAt", DateTime.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void Backup(string databasePath)
    {
        var backupPath = $"{databasePath}.bak-{DateTime.Now:yyyyMMddHHmmssfff}";
        File.Copy(databasePath, backupPath, overwrite: false);
    }
}
