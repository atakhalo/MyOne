# MyOne · 个人终端

常驻托盘的 Windows 桌面「快捷入口 + 轻量工作流」面板：按 `Win + 反引号键` 唤出，点击卡片即执行常用动作，`Esc` 立即收回。

![主界面](docs/screenshot-main.png)

流程视图：

![流程视图](docs/screenshot-workflow.png)

当前实现对应需求文档 [v0.1 MVP 范围与后续修订](需求文档/MyOne-需求文档-v0.4.md)（第 10 章）。

## 环境要求

- Windows 10 1809+ / Windows 11（x64）
- .NET 9 SDK（开发与构建）；运行需要 .NET 9 Desktop Runtime

## 构建与运行

```powershell
dotnet build MyOne.sln
dotnet run --project src/MyOne.Desktop
```

产物：`src/MyOne.Desktop/bin/Debug/net9.0/MyOne.exe`

## 使用

| 操作 | 说明 |
| --- | --- |
| `Win + 反引号键` | 全局唤出 / 显示（可在设置中修改） |
| `Esc` | 收起输出面板；再次按隐藏窗口 |
| 点击卡片 | 执行条目主功能（不弹确认） |
| 右键卡片 | 执行 / 编辑 / 添加子条目 / 上移 / 下移 / 删除 |
| 卡片右下箭头 | 展开子条目 |
| 左侧「条目组」 | 切换分组；`+` 新建组 |
| 左侧「流程」 | 切换流程；`+` 新建流程 |
| 拖拽卡片 | 调整条目顺序（也可右键上移/下移） |
| 窗口右上角 | 最小化 / 最大化还原 / 关闭（关闭 = 收起到托盘） |
| 左下「设置」「数据目录」 | 设置窗口、打开数据文件夹 |

窗口无系统标题栏，默认最大化；顶部区域可拖动，双击可最大化/还原，边缘可拖拽缩放。

首次启动会生成一个「开始」示例组（用户目录、记事本、任务管理器、GitHub 等），可直接修改或删除。

## 数据目录

默认 `%APPDATA%\MyOne`：

```text
settings.json     全局设置
items.json        条目
groups.json       条目组
backups/          启动时的自动快照（保留 10 份）
logs/             运行日志（按天）
```

所有写入采用「临时文件 + 原子替换」。启动时自动备份，配置损坏可从 `backups` 恢复。

## 命令行参数

| 参数 | 说明 |
| --- | --- |
| `--data-dir <dir>` | 使用指定数据目录（便于隔离测试） |
| `--dev` | 开发者模式：输出就绪标记、写详细日志 |
| `--script <path>` | 保留参数（自动化脚本引擎尚未实现） |
| `--artifacts <dir>` | 截图与就绪标记的输出目录 |
| `--screenshot <png>` | 启动后截取主窗口到指定文件 |
| `--screenshot-view <group\|workflow>` | 截图前切换到指定视图 |
| `--screenshot-exit` | 截图后退出 |
| `--no-single-instance` | 允许多开（开发调试用） |

示例：

```powershell
MyOne.exe --data-dir D:\Temp\myone-test --dev --screenshot D:\Temp\shot.png --screenshot-exit
```

## 已实现（MVP）

- 无系统标题栏、默认最大化、深色面板式界面（浅色主题可选）、大圆角分层卡片、悬停与选中反馈
- 全局热键唤出/隐藏、`Esc` 隐藏、单实例、托盘常驻
- 左栏条目组导航 + 右侧卡片网格、搜索过滤、空状态
- 条目组增删改、条目复用（同一条目属于多个组）、卡片拖拽排序
- 流程编排：调用条目 / 说明 / 内嵌脚本 / 脚本文件 / 文本文件步骤；文本与脚本内容在流程中内嵌编辑并保存（脚本与文本文件写回磁盘，保留原编码），逐步运行、标记完成、重置全部、进度持久化
- 条目：标题、图标（自定义图片 / exe 与文件系统图标 / 内置图标）、标签、备注、子条目（1 层）
- 动作类型：运行程序、运行脚本（bat / cmd / ps1 / py）、打开文件、打开文件夹、打开多个文件夹、执行命令、命令合集、打开网址（可选新窗口 / 独立实例）
- 输出面板仅在脚本 / 命令类动作执行时出现，输出可选中、可一键复制、可取消、可收起；中文输出自动识别 UTF-8 / GBK
- 执行失败提示与运行状态反馈
- JSON 存储、原子写、启动备份、滚动日志
- 设置：热键、主题、开机自启、数据目录
- 开发者模式：就绪标记、窗口截图、`--data-dir` 数据隔离、稳定 AutomationId（部分）

## 尚未实现（后续版本）

- 自动化脚本引擎（`--script` 目前只保留参数）
- 插件机制（v0.3 范围）
- 导入 / 导出、便携模式

## 已知限制

- 卡片不使用阴影：Avalonia 11.3 中 `BoxShadow` 与圆角内容组合会导致内容渲染偏移，改用 1px 边框 + hover 高亮。
- 窗口不会因失去焦点而自动隐藏，执行后也不会自动隐藏；关闭按钮固定收起到托盘（托盘不可用时则退出）。
- 脚本输出编码逐行自动识别（UTF-8 优先，失败回退 GBK）；也可在条目编辑器中强制指定。
- 托盘不可用时，程序会把「关闭按钮」行为改为退出，避免无法结束进程。
- 脚本 + 「以管理员身份运行」暂不支持输出捕获（会忽略该选项并写日志）。

## 项目结构

```text
src/MyOne.Core/        领域模型、JSON 存储、动作执行（无 UI 依赖）
  Models/              Item / ItemGroup / ActionDefinition / AppSettings
  Storage/             DataPaths、DataStore（原子写、备份）、SeedData
  Actions/             ActionExecutor、ProcessRunner、ExecutionResult
src/MyOne.Desktop/     Avalonia 界面
  ViewModels/          MainWindow / Item / Group / Task / ItemEditor / Settings
  Views/               MainWindow、ItemEditorWindow、SettingsWindow、DialogWindow
  Services/            HotKey、SingleInstance、Tray、Dialog、Icon、AutoStart
  Styles/              ThemeResources（浅/深色）、AppStyles
tests/MyOne.Core.Tests/ 存储与动作执行单元测试
```

## 测试

```powershell
dotnet test MyOne.sln
```

## 需求文档

- [需求规格说明 v0.4](需求文档/MyOne-需求文档-v0.4.md)
