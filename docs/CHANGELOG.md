# 变更日志

本文件记录每个开发阶段的代码与文档改动。新增功能或修改行为时，同步更新对应文档章节。

---

## 2026-12-04 · 阶段 5：管理员母型模板管理

### 新增

| 类型 | 内容 |
| --- | --- |
| 服务 | `Core/Services/TemplateService.cs`：`List`（登录用户）/ `Create` / `Update` / `Delete`（仅管理员） |
| UI | `TemplateManagementWindow`：模板列表 + 参数表单 + 新增/修改/删除 |
| 测试 | `tools/TemplateTest`（11 项） |

### 变更

- `ModelingWorkbenchWindow` 模板加载改走 `TemplateService.List`，不再直接访问 `DbContext`；
- `ProjectListWindow` 增加管理员「模板管理」入口。

### 安全

- 普通用户只读模板，写操作 40301；
- 模板名称唯一、长度 ≤ 64，参数必须通过 `ParameterValidator`（40002）；
- 删除模板不影响历史方案（方案参数已独立序列化）。

---

## 2026-12-04 · 阶段 4：管理员用户管理

### 新增

| 类型 | 内容 |
| --- | --- |
| 服务 | `Core/Services/UserService.cs`：`List` / `ChangeRole` / `ResetPassword` / `SetActive` |
| 模型 | `Core/Models/UserModels.cs`：`UserInfo`（不含密码哈希） |
| UI | `UserManagementWindow`：用户列表 + 角色调整 + 密码重置 + 启用/停用 |
| 测试 | `tools/AdminTest`（14 项） |

### 变更

- `ProjectListWindow` 增加管理员「用户管理」入口。

### 安全

- 非管理员调用一律 40301；
- 不能自我降权、自我停用（40301）；
- 不能移除/停用最后一个启用管理员（40001）；
- 被指派到活动项目的审校员不能直接改角色（40001）；
- 密码重置不返回、不记录明文；停用后登录与业务调用均 40101。

---

## 2026-12-04 · 阶段 3：审校员与设计员 UI

### 新增

| 类型 | 内容 |
| --- | --- |
| UI | `ReviewCenterWindow`：待审列表、只读方案详情、历史记录、意见输入、通过/驳回 |

### 变更

- `ModelingWorkbenchWindow`：新增评审状态区（状态、驳回意见、提交评审、派生修订）；按角色启用只读模式（隐藏保存/导出/提交，参数只读）；
- `ProjectListWindow`：审校员显示「审校中心」入口；
- `SchemeCompareWindow`：方案列头追加评审状态。

### 说明

- 审校视图不能修改参数、保存方案或导出；服务层仍会拒绝越权调用；
- 设计员可在驳回后一键派生新版本（draft）并重新提交。

---

## 2026-12-04 · 阶段 2：数据库升级与评审领域服务

### 新增

| 类型 | 内容 |
| --- | --- |
| 实体 | `ReviewRecord`（评审记录，只追加） |
| 实体字段 | `User.IsActive`（账号启用）、`HullScheme.ReviewStatus` / `SubmittedAt` |
| 数据层 | `Data/SchemaMigrator.cs`：幂等迁移、事务、迁移前自动备份、`schema_versions` 版本表 |
| 服务 | `Core/Services/ReviewService.cs`：`Submit` / `ListPending` / `Review` / `GetHistory` |
| 模型 | `Core/Models/ReviewModels.cs`：`PendingReviewItem`、`ReviewRecordInfo` |
| 常量 | `Core/ReviewStatus`（draft/pending/approved/rejected）、`Core/ReviewDecision` |
| 测试 | `tools/MigrationTest`（14 项）、`tools/ReviewTest`（22 项） |

### 变更

- `InitializeDatabase`：`EnsureCreated` 后执行 `SchemaMigrator.Migrate`，新装库与旧库统一走迁移路径；
- `AuthService.Login` / `GetCurrentUser`：校验账号启用状态，停用账号禁止登录与令牌续用；
- `AccessControl.RequireUser`：追加停用校验；
- `SchemeSnapshot`：增加 `ReviewStatus` 字段，`SchemeService` 保存/读取时同步；
- 数据库 v2：新增 `review_records`、`schema_versions` 表，`users.is_active`、`hull_schemes.review_status` / `submitted_at` 列（默认值 `1` / `'draft'` / `NULL`）。

### 修复

- `HullScheme.ReviewStatus` 属性名与同名类型冲突，字段初始化器改用全限定名；
- `ApplicationDbContext` 缺少 `using HullParametricSystem.Core` 导致 `HasDefaultValue(ReviewStatus.Draft)` 编译失败。

### 验证

- 10 个测试项目、229 项断言全部通过；后端与 WPF 前端构建 0 错误。

---

## 2026-12-04 · 阶段 1：权限服务与回归测试

### 新增

| 类型 | 内容 |
| --- | --- |
| 安全 | `Core/Security/AccessControl.cs`：`RequireUser` / `CanView` / `CanEditProject` / `CanAuthorScheme` / `RequireVisibleProject` / `RequireEditableProject` / `RequireSchemeAuthoring` / `RequireVisibleScheme` |
| 测试 | `tools/AccessControlTest`（20 项） |
| 工程 | `HullParametricSystem.sln`（10 个项目） |

### 变更

- `ProjectService`：`List` / `Get` / `Archive` / `AssignReviewer` 去掉 UI 传入的 `role` 参数，改为按 `userId` 查库判定；
- `SchemeService`：`Save` 权限校验前移到建模之前；`List` / `Get` / `Derive` / `Compare` 增加 `userId` 与可见性校验；
- `ExportService`：4 个导出方法增加 `(projectId, userId)` 参数，导出前校验项目可见性；
- UI 适配：`ProjectListWindow`、`ModelingWorkbenchWindow`（4 处导出）、`SchemeCompareWindow`。

### 安全

- 未知角色一律拒绝，列表返回空集，不默认「可见全部」；
- 管理员可管理项目，但不代替设计员保存方案；
- 归档项目禁止保存方案（40001）；
- 不存在的用户返回 40101。

### 验证

- 8 个测试项目、193 项断言全部通过。

---

## 2026-12-03 · 基线版本（v1.0）

- 完成精简版 6 模块：认证与项目、参数校验、三维建模、二维切片、静水力、方案管理；
- 成果导出：STL / OBJ / 型值表 CSV / 静水力 CSV；
- WPF 桌面端 6 个窗口；7 个自测项目 173 项断言；
- 文档集 6 份（需求 / 项目 / 使用 / 代码说明 / 测试 / 详细设计）。
