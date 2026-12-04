# 船体参数化线型建模与静水力性能评估系统

面向船舶概念设计阶段的轻量级桌面工具：以主尺度参数为唯一输入，自动完成三维船体曲面建模、二维型线切片、静水力计算、多方案版本对比与成果导出。

## 技术栈

| 层级 | 技术 |
| --- | --- |
| 应用形态 | Windows 单体桌面应用（.exe） |
| UI | WPF（.NET 7）+ HelixToolkit.Wpf |
| 业务与计算 | C# / .NET 7 类库 |
| 三维网格与导出 | geometry3Sharp（DMesh3 / STL / OBJ） |
| 数据存储 | SQLite + Entity Framework Core 7 |
| 认证 | JWT（HS256）+ BCrypt |

## 功能模块

1. 用户权限与船型项目管理
2. 主尺度定义与船型约束校验
3. 三维船体参数化曲面建模
4. 二维型线图生成与剖面切片
5. 静水力性能计算与曲线分析
6. 方案版本管理与多方案对比
7. 方案评审流程（提交 / 待审 / 通过 / 驳回 / 历史）
8. 管理员用户管理（角色调整 / 密码重置 / 启用停用）
9. 母型船模板管理（新增 / 修改 / 删除）

## 快速开始

```bash
# 构建
dotnet build frontend/HullParametricSystem.UI.csproj

# 运行桌面应用
dotnet run --project frontend/HullParametricSystem.UI.csproj
```

首次启动会自动创建 `database/hull_system.db` 并写入测试账号与母型船模板。

测试账号：`designer1` / `reviewer1` / `admin1`，初始密码 `password123`。

## 自动化测试

```bash
for p in AuthSelfTest ParamValidatorTest BSplineTest ModelingTest SlicerTest HydrostaticTest IntegrationTest AccessControlTest MigrationTest ReviewTest AdminTest TemplateTest; do
  dotnet run --project tools/$p/$p.csproj
done
```

12 个自测项目、254 项断言全部通过。

## 目录结构

```
backend/    后端类库（领域模型、计算引擎、业务服务、数据访问）
frontend/   WPF 桌面端（6 个窗口）
tools/      自测与工具控制台（7 个测试项目 + 数据库初始化）
docs/       全套项目文档
```

## 文档

完整文档见 [docs/README.md](docs/README.md)：

- [需求文档](docs/01-需求文档.md)
- [项目文档](docs/02-项目文档.md)
- [使用文档](docs/03-使用文档.md)
- [代码说明与构建文档](docs/04-代码说明与构建文档.md)
- [测试文档](docs/05-测试文档.md)

## 说明

本项目为课程实践精简版，聚焦参数化建模、工程校验、性能分析、版本管理与导出；装载工况与初稳性校核、设计评审流转、加权多目标优选不在本期范围。
