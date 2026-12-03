using HullParametricSystem.Data;

// 用法：dotnet run --project tools/DbInit [数据库文件路径]
// 不带参数时，默认在“当前目录/database/hull_system.db”创建。
var dbPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(Directory.GetCurrentDirectory(), "database", "hull_system.db");

var path = InitializeDatabase.EnsureCreated(dbPath);
Console.WriteLine($"数据库已初始化：{path}");
Console.WriteLine();

using var db = new ApplicationDbContext();
Console.WriteLine($"users         = {db.Users.Count()}");
Console.WriteLine($"ship_projects = {db.ShipProjects.Count()}");
Console.WriteLine($"hull_schemes  = {db.HullSchemes.Count()}");
Console.WriteLine($"hull_templates= {db.HullTemplates.Count()}");
Console.WriteLine();

Console.WriteLine("-- 用户 --");
foreach (var u in db.Users.OrderBy(u => u.Id))
{
    Console.WriteLine($"  [{u.Id}] {u.Username}  role={u.Role}  created={u.CreatedAt:yyyy-MM-dd HH:mm:ss}");
}

Console.WriteLine();
Console.WriteLine("-- 母型船模板 --");
foreach (var t in db.HullTemplates.OrderBy(t => t.Id))
{
    Console.WriteLine($"  [{t.Id}] {t.TemplateName} ({t.ShipType})");
    Console.WriteLine($"        {t.ParamsJson}");
}
