# CleanEase

CleanEase 是一款面向电脑新手的极简 Windows C 盘清理工具。它把难懂的磁盘路径翻译成“大白话”，只处理代码中明确登记的安全白名单，并通过可恢复隔离区降低误删风险。

> 当前状态：Phase 1 MVP 核心框架。尚未发布经过签名和完整实机验证的正式版本。

## 设计底线

- **不展示英文路径：** UI 只显示“Windows 临时文件”“Chrome 网页缓存”等大白话名称。
- **不扫描整块 C 盘猜垃圾：** 仅检查内置白名单目录。
- **不碰敏感数据：** 聊天数据库、接收文件、个人文档、邮件数据、驱动和安装包受到二次保护。
- **不永久删除：** Phase 1 只把文件移动到本机隔离区，并提供恢复能力。
- **不静默处理：** 最终确认窗口逐项说明处理内容、大小和可能影响。
- **不提权、不联网、不驻留：** 默认普通权限运行，权限不足或正在使用的文件直接跳过。

## 三色安全模型

| 等级 | 含义 | 默认行为 |
|---|---|---|
| 🟢 绿色 | 明确的临时文件或故障报告 | 默认勾选，最终确认后隔离 |
| 🟡 黄色 | 软件缓存，清理后可能需要重新生成 | 默认不勾选，用户选择并确认影响 |
| 🔴 红色 | 数据库、个人文件、驱动等敏感内容 | 隐藏并锁定，清理器始终拒绝 |

## Phase 1 路径映射

| 大白话名称 | 等级 | MVP 行为 |
|---|---:|---|
| 软件运行留下的临时文件 | 绿 | 可隔离 |
| Windows 临时文件 | 绿 | 可隔离 |
| 程序崩溃报告 | 绿 | 可隔离 |
| Windows 更新下载残留 | 黄 | 只扫描、锁定 |
| Chrome 网页缓存 | 黄 | 确认后隔离 |
| Edge 网页缓存 | 黄 | 确认后隔离 |
| 微信聊天缓存 | 黄 | 仅限明确的 `Cache` 子目录 |
| QQ 运行缓存 | 黄 | 只扫描、锁定 |

Windows Update 和 QQ 目录在完成官方接口接入或逐版本实机验证前不会直接清理。

## 安全清理流程

```text
开始安心扫描
    ↓
展示大白话结果
    ↓
绿色默认勾选，黄色由用户决定
    ↓
逐项展示大小和清理影响
    ↓
用户最终确认
    ↓
移动到可恢复隔离区
```

清理器不会信任 UI 传回的路径。每次操作都会重新验证规则编号、当前白名单根目录、系统盘边界、安全等级、用户确认状态和目录联接点，并跳过数据库、文档、驱动、安装包等受保护扩展名。

完整设计见 [Phase 1 技术架构与安全设计规范](docs/ARCHITECTURE.md)。

## 技术方案

- .NET 8
- WPF
- 无第三方 NuGet 依赖
- 受控并发异步扫描
- 自包含单文件发布
- 普通用户权限 `asInvoker`
- 不启用 WPF 裁剪，优先保证稳定性

## 项目结构

```text
CleanEase/
├─ src/
│  ├─ CleanEase.Core/
│  │  ├─ Models/               # 数据模型和三色安全等级
│  │  ├─ Mapping/              # 大白话路径白名单
│  │  ├─ Scanning/             # 受控并发扫描
│  │  ├─ Safety/               # 路径和敏感文件保护
│  │  └─ Cleaning/             # 隔离与恢复
│  └─ CleanEase.App/           # WPF 主界面和知情确认窗口
├─ tests/
│  └─ CleanEase.SmokeTests/    # 扫描→隔离→恢复冒烟测试
├─ docs/
│  └─ ARCHITECTURE.md
├─ Directory.Build.props
├─ global.json                 # 固定在 .NET 8 SDK 系列
└─ CleanEase.sln
```

## 构建与验证

需要 Windows 10/11 和 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```powershell
dotnet build .\CleanEase.sln -c Release
dotnet run --project .\tests\CleanEase.SmokeTests\CleanEase.SmokeTests.csproj -c Release
dotnet publish .\src\CleanEase.App\CleanEase.App.csproj -c Release -r win-x64 --self-contained true
```

单文件产物：

```text
src\CleanEase.App\bin\Release\net8.0-windows\win-x64\publish\CleanEase.exe
```

当前源码已通过独立 Roslyn C# 编译检查和 XAML/XML 结构检查。提交正式版本前仍需完成：

1. 使用 .NET 8 SDK 执行完整构建和冒烟测试。
2. 在 Windows 10/11 普通用户环境验证白名单兼容性。
3. 为最终 `.exe` 添加代码签名并检查 SmartScreen 表现。

## 隐私

CleanEase Phase 1 不包含网络请求、遥测、广告、账号系统或后台常驻进程。隔离清单只保存在本机，原始磁盘路径不会显示在用户界面中。
