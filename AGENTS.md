# 仓库协作说明

NeteaseLyric 是 Windows 上的 WPF 桌面歌词浮窗。接续开发时从 [项目架构与维护](docs/项目文档.md) 了解代码入口，再按 [开发与发布](docs/开发与发布.md) 构建和测试。用户操作见 [使用指南](docs/使用指南.md)。

## 工程约定

- Windows 构建目标为 `net8.0-windows10.0.19041.0`。保留 Windows SDK 版本和 `UseWPF`，以便引用 SMTC 的 WinRT 投影。
- 托盘使用 `TrayIcon` 的 Win32 `Shell_NotifyIcon` 实现。继续沿用 WPF 和 Win32 托盘，不引入 WinForms。
- 用户从托盘右键进入设置。`--settings` 用于启动时直达设置，浮窗本身保留播放与窗口操作。
- 更新行为时同步维护相关使用或开发文档，提交说明用中文描述改动和验证。遵循 `.gitignore`，将构建输出和运行日志留在提交之外。

## 常用命令

```powershell
dotnet build NeteaseLyric.sln -c Release
dotnet run --project NeteaseLyric.Tests -c Release --no-build
```

`NeteaseLyric.Tests` 是 xUnit v3 可执行项目，使用 `dotnet run`。歌词解析、时间轴、配置和校准的行为发生变化时，把对应场景加入测试。

## 回归验证

- 改浮窗或设置时，使用本地演示歌词检查默认尺寸、最小尺寸、长句和布局。截图记录 DPI，结合实际渲染结果判断。
- 改播放和取词时，检查真实网易云会话、暂停、切歌和跳进度。运行日志在 `%LOCALAPPDATA%\NeteaseLyric\logs\app.log`。
- 检查原生托盘菜单时用 Windows 桌面实际点击。托盘折叠区和 DPI 会影响自动化点击的可靠性。
- 改打包时检查发布 ZIP 的解包启动及两份 `Assets/tray-*.ico`。托盘从磁盘读取这些文件。

透明背景使用 alpha 值 `1` 保留鼠标命中区域。歌词固定展示前、当前、后三句。改 weapi 相关逻辑时保留 256 位小写十六进制密文约束。对应背景见 [回归检查点](docs/项目文档.md#回归检查点)。

## 任务与历史

v0.4.0 包含最初七项任务的实现。后续工作以 GitHub Issues 的讨论和状态为准。[任务列表](https://github.com/asceticmonkplus789-hash/netease-lyric/issues) · [更新记录](CHANGELOG.md)
