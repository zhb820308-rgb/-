using HullParametricSystem.Core;
using HullParametricSystem.Core.Entities;

namespace HullParametricSystem.Data;

/// <summary>数据库初始化：确保建表，并写入 3 个测试账号与 4 类母型船模板。</summary>
public static class InitializeDatabase
{
    /// <summary>测试账号统一初始密码（仅用于开发/演示环境）。</summary>
    public const string SeedPassword = "password123";

    /// <summary>
    /// 创建数据库文件与数据表，并执行幂等的种子数据写入。
    /// </summary>
    /// <param name="databasePath">可选的数据库文件绝对路径；为空时使用 <see cref="DbConfig.DatabasePath"/>。</param>
    /// <returns>实际使用的数据库文件绝对路径。</returns>
    public static string EnsureCreated(string? databasePath = null)
    {
        if (!string.IsNullOrWhiteSpace(databasePath))
        {
            DbConfig.DatabasePath = databasePath;
        }

        var path = DbConfig.DatabasePath;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using (var db = new ApplicationDbContext())
        {
            db.Database.EnsureCreated();
        }

        // 已有库补齐新字段/新表（新装库此处仅写入 schema 版本号）
        SchemaMigrator.Migrate(path);

        using (var db = new ApplicationDbContext())
        {
            Seed(db);
        }

        return path;
    }

    private static void Seed(ApplicationDbContext db)
    {
        SeedUsers(db);
        SeedTemplates(db);
        db.SaveChanges();
    }

    private static void SeedUsers(ApplicationDbContext db)
    {
        if (db.Users.Any())
        {
            return;
        }

        db.Users.AddRange(
            new User
            {
                Username = "designer1",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(SeedPassword),
                Role = Roles.Designer,
                CreatedAt = DateTime.UtcNow,
            },
            new User
            {
                Username = "reviewer1",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(SeedPassword),
                Role = Roles.Reviewer,
                CreatedAt = DateTime.UtcNow,
            },
            new User
            {
                Username = "admin1",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(SeedPassword),
                Role = Roles.Admin,
                CreatedAt = DateTime.UtcNow,
            });
    }

    private static void SeedTemplates(ApplicationDbContext db)
    {
        if (db.HullTemplates.Any())
        {
            return;
        }

        db.HullTemplates.AddRange(
            NewTemplate("散货船", """{"Lpp":180.0,"B":30.0,"D":16.0,"T":11.0,"CB":0.82,"CM":0.995,"CWP":0.85,"Kpm":0.70}"""),
            NewTemplate("集装箱船", """{"Lpp":230.0,"B":32.0,"D":19.0,"T":12.0,"CB":0.68,"CM":0.985,"CWP":0.80,"Kpm":0.75}"""),
            NewTemplate("巡逻艇", """{"Lpp":35.0,"B":6.5,"D":3.6,"T":2.4,"CB":0.45,"CM":0.78,"CWP":0.76,"Kpm":0.62}"""),
            NewTemplate("工程船", """{"Lpp":90.0,"B":20.0,"D":7.5,"T":5.5,"CB":0.78,"CM":0.99,"CWP":0.85,"Kpm":0.68}"""));
    }

    private static HullTemplate NewTemplate(string name, string paramsJson) =>
        new HullTemplate
        {
            TemplateName = name,
            ShipType = name,
            ParamsJson = paramsJson,
        };
}
