# AGENTS.md

给接续开发这个仓库的 AI / 人类协作者的说明。**先读完这一页，再看 `docs/项目文档.md`。**

## 这是什么

Windows 桌面歌词浮窗：WPF / .NET 8，从系统媒体控件（SMTC）读播放状态，从网易云取歌词，逐行叠加显示。
仓库里没有服务端、没有数据库，全部是本机进程。

## 硬约束（违反会直接坏掉）

1. **只能在本机构建，且必须是 Windows。** 目标框架是 `net8.0-windows10.0.19041.0`，
   引用了 WPF 与 WinRT 投影（`Windows.Media.Control`）。Linux / macOS 上 `dotnet build` 必失败。
2. **不要改 TFM 里的 `10.0.19041.0`。** 去掉版本号会导致 SMTC 的 WinRT 类型无法引用，
   报一堆 `Windows.Media.Control` 找不到的错。同理不要移除 `<UseWPF>`。
3. **不要提交 `bin/`、`obj/`、`*.user`、`*.log`。** `.gitignore` 已覆盖，别用 `git add -f` 绕过。
4. **`NeteaseLyric.Tests` 是可执行测试项目（xunit v3 + Microsoft.Testing.Platform），
   用 `dotnet run` 跑，不要用 `dotnet test`**（`dotnet test` 走 vstest，会另起 testhost，
   在受限环境里可能起不来）。`dotnet build` 会把它一起构建，这是预期行为。
5. **不要引入 WinForms。** 托盘是手写 `Shell_NotifyIcon`（`Services/TrayIcon.cs`），
   加 `<UseWindowsForms>` 会和 WPF 的消息循环打架。
6. **设置入口只有一个**：托盘右键菜单。界面上的设置按钮是故意删掉的，不要加回去。

## 常用命令

```powershell
# 构建（Debug / Release 都行）
dotnet build NeteaseLyric.sln -c Debug

# 跑单元测试（32 个，纯逻辑，不需要联网、不需要播放器）
dotnet run --project NeteaseLyric.Tests -c Debug

# 运行应用
dotnet .\NeteaseLyric\bin\Debug\net8.0-windows10.0.19041.0\NeteaseLyric.dll

# 部署到用户目录 + 刷新桌面快捷方式（日常更新用这个）
.\发布.cmd

# 启动后直接打开设置窗（调试设置项时方便）
.\NeteaseLyric\bin\Debug\net8.0-windows10.0.19041.0\NeteaseLyric.exe --settings
```

## 怎么验证改动

优先级从高到低，**不要只靠"代码看起来对"**：

1. **单元测试**：纯逻辑（LRC 解析、时间轴查找、校准、设置读写、weapi 加密）必须过。
   改这些模块时先写/改测试。
2. **演示模式**：没有网易云在播放时，右键菜单勾「演示模式」，用 `MockPlaybackProvider` 的
   内置时钟和示例歌词验证 UI，不依赖任何外部进程。
3. **日志**：`%LOCALAPPDATA%\NeteaseLyric\logs\app.log`，每 5 秒一条进度行，
   关键节点有「歌词已应用」「托盘图标已创建」「窗口层级」等标记。改播放/歌词逻辑先看它。
4. **截图**：WPF 窗口可用 `PrintWindow(hwnd, hdc, 2)` 抓图；UI 元素位置用 UIA 查
   （`AutomationElement`），比肉眼可靠。
5. **不要试图自动化点托盘图标**：任务栏不向 UIA 暴露托盘按钮，合成鼠标事件受折叠区和 DPI 影响，
   实测不可靠。托盘交互只能人工点一次确认。

## 目录地图

| 路径 | 作用 |
|---|---|
| `NeteaseLyric/Providers/` | 播放源：`SmtcPlaybackProvider`（正式）/ `MockPlaybackProvider`（演示） |
| `NeteaseLyric/Services/` | 加密与接口、歌词缓存与解析、校准、设置、托盘、自启、日志 |
| `NeteaseLyric/ViewModels/OverlayViewModel.cs` | 状态机：快照 → 当前行 / 偏移 / 外观，**改动最集中** |
| `NeteaseLyric/Views/` | 歌词窗（三行布局）与设置窗 |
| `NeteaseLyric.Tests/` | xunit v3 测试 |
| `docs/项目文档.md` | 架构、实现细节、**13 条踩坑记录**、路线图 |
| `技术方案.md` | v0.1 草案，**已与实现偏离**，只作历史参考 |

## 已知坑（改之前先读）

完整清单在 `docs/项目文档.md` 第 8 节，最容易被重新踩到的四条：

- **透明背景 + 拖拽**：`AllowsTransparency=True` 的窗口是逐像素 alpha，alpha=0 的像素不参与命中测试，
  背景设成全透明会导致整个面板拖不动。所以透明模式用的是 `alpha = 1` 而不是 0
  （`ViewModels/OverlayViewModel.RefreshBackground`）。
- **歌词渲染**：不要用「ItemsControl + 整体位移」那套，实测会整块被裁掉。现在是固定三行结构。
- **`BigInteger.ToString("x")`**：最高位为 1 时会补一个前导 0，导致 RSA 密文变 257 位。
  `WeapiCrypto.RsaEncrypt` 已改为按字节输出，别再改回去。
- **MiSans 字重编号**：官网两个包的 usWeightClass 不同（217MB 包是 330/380/450，51MB 包才是 400/500）。
  代码按 400/500 写，换字体包会变粗细。

## 任务队列

待办都在 [Issues](https://github.com/asceticmonkplus789-hash/netease-lyric/issues)，当前七条：

| # | 内容 | 类型 |
|---|---|---|
| [#1](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/1) | 排版可配置：字体类型与字号自由选择 | UI |
| [#2](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/2) | 去掉歌名下方的「SMTC · 网易云」标识 | UI |
| [#3](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/3) | 窗口尺寸上限、缩放时显示尺寸、内容自适应 | UI |
| [#4](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/4) | 三个控制按键改成独立圆形按钮 | UI |
| [#5](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/5) | 位置锁定开关 | UI |
| [#6](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/6) | 长歌词换行显示，不再截断 | UI |
| [#7](https://github.com/asceticmonkplus789-hash/netease-lyric/issues/7) | Release 打包：打 tag 自动产出 zip | 工程 |

每条都有验收标准与「已探明的坑」，开工前请完整读一遍。

**依赖关系**：#1 / #3 / #6 是一组（字号与换行都依赖「窗口缩放系数」这套布局模型），
建议一起设计、按 #3 → #1 → #6 的顺序做。#2 / #4 / #5 互相独立，可以随便挑。
#7 与代码改动无关，随时可做。

## 提交约定

- 提交信息用中文，首行概括改动范围（`fix: 托盘退出无效` / `feat: 逐字歌词`），正文写清动机与验证方式。
- 一次提交只做一件事；改行为的同时补测试。
- 改了用户可见行为，同步更新 `README.md` 与 `docs/项目文档.md`。
