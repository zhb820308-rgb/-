using HullParametricSystem.Data;
using Microsoft.Data.Sqlite;

// 阶段 2 数据库迁移自测：新装初始化、旧结构升级、数据保留、幂等。
int passed = 0;
int failed = 0;

void Check(string name, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  [PASS] {name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [FAIL] {name} -> {ex.GetType().Name}: {ex.Message}");
        failed++;
    }
}

var dir = Path.Combine(Directory.GetCurrentDirectory(), "database");
Directory.CreateDirectory(dir);
var newDb = Path.Combine(dir, "migration_test_new.db");
var oldDb = Path.Combine(dir, "migration_test_old.db");

foreach (var file in Directory.GetFiles(dir, "migration_test_*"))
{
    File.Delete(file);
}

bool ColumnExists(string dbPath, string table, string column)
{
    using var connection = new SqliteConnection($"Data Source={dbPath}");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = $"PRAGMA table_info(\"{table}\");";
    using var reader = command.ExecuteReader();
    while (reader.Read())
    {
        if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
    }
    return false;
}

bool TableExists(string dbPath, string table)
{
    using var connection = new SqliteConnection($"Data Source={dbPath}");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name=$name;";
    command.Parameters.AddWithValue("$name", table);
    return command.ExecuteScalar() is not null;
}

int Scalar(string dbPath, string sql)
{
    using var connection = new SqliteConnection($"Data Source={dbPath}");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt32(command.ExecuteScalar() ?? 0);
}

Console.WriteLine("== 新装库初始化 ==");
Check("EnsureCreated 创建全部表", () =>
{
    InitializeDatabase.EnsureCreated(newDb);
    foreach (var table in new[] { "users", "ship_projects", "hull_schemes", "hull_templates", "review_records", "schema_versions" })
    {
        if (!TableExists(newDb, table)) throw new Exception($"缺少表 {table}");
    }
});
Check("新装库含新字段", () =>
{
    if (!ColumnExists(newDb, "users", "is_active")) throw new Exception("缺少 users.is_active");
    if (!ColumnExists(newDb, "hull_schemes", "review_status")) throw new Exception("缺少 hull_schemes.review_status");
    if (!ColumnExists(newDb, "hull_schemes", "submitted_at")) throw new Exception("缺少 hull_schemes.submitted_at");
});
Check("schema 版本为 2", () =>
{
    var version = Scalar(newDb, "SELECT MAX(version) FROM schema_versions;");
    if (version != SchemaMigrator.CurrentVersion) throw new Exception($"版本 {version}");
});
Check("种子账号与模板写入", () =>
{
    if (Scalar(newDb, "SELECT COUNT(*) FROM users;") != 3) throw new Exception("用户数不为 3");
    if (Scalar(newDb, "SELECT COUNT(*) FROM hull_templates;") != 4) throw new Exception("模板数不为 4");
});
Check("种子账号默认启用", () =>
{
    if (Scalar(newDb, "SELECT COUNT(*) FROM users WHERE is_active = 0;") != 0) throw new Exception("存在停用账号");
});

Console.WriteLine("== 旧结构库升级 ==");
Check("构造 v1 旧库并写入数据", () =>
{
    using var connection = new SqliteConnection($"Data Source={oldDb}");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE users (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            username TEXT NOT NULL,
            password_hash TEXT NOT NULL,
            role TEXT NOT NULL,
            created_at TEXT NOT NULL
        );
        CREATE UNIQUE INDEX IX_users_username ON users (username);

        CREATE TABLE ship_projects (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_code TEXT NOT NULL,
            name TEXT NOT NULL,
            ship_type TEXT NOT NULL,
            design_speed REAL NULL,
            designer_id INTEGER NULL,
            reviewer_id INTEGER NULL,
            status TEXT NOT NULL,
            created_at TEXT NOT NULL
        );

        CREATE TABLE hull_schemes (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            project_id INTEGER NOT NULL,
            version_tag TEXT NOT NULL,
            scheme_name TEXT NOT NULL,
            params_json TEXT NOT NULL,
            hydro_summary_json TEXT NULL,
            hydro_curves_json TEXT NULL,
            change_note TEXT NULL,
            creator_id INTEGER NULL,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );

        CREATE TABLE hull_templates (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            template_name TEXT NOT NULL,
            ship_type TEXT NOT NULL,
            params_json TEXT NOT NULL
        );

        INSERT INTO users (username, password_hash, role, created_at)
        VALUES ('legacy_user', 'hash', 'designer', '2026-01-01T00:00:00Z');
        INSERT INTO ship_projects (project_code, name, ship_type, status, created_at)
        VALUES ('LEGACY-001', '历史项目', '散货船', 'active', '2026-01-01T00:00:00Z');
        INSERT INTO hull_schemes (project_id, version_tag, scheme_name, params_json, created_at, updated_at)
        VALUES (1, 'V1.0', '历史方案', '{}', '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z');
        """;
    command.ExecuteNonQuery();
});

Check("升级前备份文件生成", () =>
{
    SchemaMigrator.Migrate(oldDb);
    var backups = Directory.GetFiles(dir, "migration_test_old.db.bak-*");
    if (backups.Length == 0) throw new Exception("未生成备份");
});

Check("旧库补齐新列且默认值正确", () =>
{
    if (!ColumnExists(oldDb, "users", "is_active")) throw new Exception("缺少 is_active");
    if (!ColumnExists(oldDb, "hull_schemes", "review_status")) throw new Exception("缺少 review_status");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM users WHERE is_active = 1;") != 1) throw new Exception("is_active 默认值错误");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM hull_schemes WHERE review_status = 'draft';") != 1) throw new Exception("review_status 默认值错误");
});

Check("旧库新建评审记录表", () =>
{
    if (!TableExists(oldDb, "review_records")) throw new Exception("缺少 review_records");
});

Check("旧数据完整保留", () =>
{
    if (Scalar(oldDb, "SELECT COUNT(*) FROM users;") != 1) throw new Exception("用户数据丢失");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM ship_projects;") != 1) throw new Exception("项目数据丢失");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM hull_schemes;") != 1) throw new Exception("方案数据丢失");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM users WHERE username = 'legacy_user';") != 1) throw new Exception("用户名丢失");
});

Check("升级后版本为 2", () =>
{
    var version = Scalar(oldDb, "SELECT MAX(version) FROM schema_versions;");
    if (version != SchemaMigrator.CurrentVersion) throw new Exception($"版本 {version}");
});

Console.WriteLine("== 幂等与安全 ==");
Check("重复迁移不报错且数据不变", () =>
{
    SchemaMigrator.Migrate(oldDb);
    if (Scalar(oldDb, "SELECT COUNT(*) FROM users;") != 1) throw new Exception("重复迁移后数据异常");
    if (Scalar(oldDb, "SELECT COUNT(*) FROM schema_versions;") != 1) throw new Exception("版本记录重复");
});
Check("重复迁移不产生重复列", () =>
{
    using var connection = new SqliteConnection($"Data Source={oldDb}");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "PRAGMA table_info(\"hull_schemes\");";
    using var reader = command.ExecuteReader();
    var count = 0;
    while (reader.Read())
    {
        if (string.Equals(reader.GetString(1), "review_status", StringComparison.OrdinalIgnoreCase))
        {
            count++;
        }
    }
    if (count != 1) throw new Exception($"review_status 列出现 {count} 次");
});
Check("旧库不会被种子覆盖（用户仍为 1）", () =>
{
    if (Scalar(oldDb, "SELECT COUNT(*) FROM users;") != 1) throw new Exception("种子覆盖了旧库");
});

foreach (var file in Directory.GetFiles(dir, "migration_test_*"))
{
    try
    {
        File.Delete(file);
    }
    catch
    {
        // 忽略清理失败（文件可能被占用）
    }
}

Console.WriteLine();
Console.WriteLine($"结果：{passed} 通过 / {failed} 失败");
return failed == 0 ? 0 : 1;
