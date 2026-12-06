# 网易云桌面歌词（NeteaseLyric）

[![build](https://github.com/asceticmonkplus789-hash/netease-lyric/actions/workflows/build.yml/badge.svg)](https://github.com/asceticmonkplus789-hash/netease-lyric/actions/workflows/build.yml)

<img src="design/icon/png/icon-96.png" width="72" align="right" alt="应用图标">

Windows 上的网易云音乐桌面歌词浮窗：WPF / .NET 8，读取系统媒体控件（SMTC）拿到正在播放的歌与实时进度，
从网易云接口取歌词，逐行显示在屏幕上；支持透明背景、窗口层级切换、托盘常驻、开机自启。

> 工程记录（架构 / 关键实现 / 踩坑 13 条）见 [docs/项目文档.md](docs/项目文档.md)；
> 初期设计与取舍见 [技术方案.md](技术方案.md)。

![歌词窗](docs/overlay.png)

## 特性

- **真实进度**：进度来自 SMTC 时间轴，不是歌词文件自己的时间轴；没有时间轴时退回内置计时器。
- **自动取词**：按歌曲 ID 调 `weapi` 取 LRC，切歌即换，结果按 `songId` 落盘缓存。
- **歌词校准**：全局偏移 + 按曲记忆的单曲偏移，`Ctrl+Alt+Shift+←/→` 实时 ±0.5 秒。
- **外观**：可设置背景色、模糊专辑封面、透明背景、不透明度及字体字号。拖动窗口边缘时显示尺寸，内容会随窗口缩放。
- **播放控制和窗口锁定**：浮窗用三枚白色图标控制上一首、播放暂停和下一首，中间图标更大。约三秒无交互后自动隐藏。锁定后保留窗口位置和大小，右上角显示锁形标记。
- **托盘常驻**：关闭窗口 = 隐藏到托盘；托盘右键是唯一的设置入口。
- **窗口层级**：始终置顶，或「仅桌面」（被其他应用窗口遮挡）。
- **开机自启**：设置内开关，写当前用户启动项，静默到托盘。
- **单实例**：重复启动会激活已有窗口，不会开出第二个。

![设置](docs/settings.png)

## 快速开始

需要 **.NET 8 Desktop Runtime**（构建需要 .NET 8 SDK 或更高）。

有已发布版本时，可在 [Releases](https://github.com/asceticmonkplus789-hash/netease-lyric/releases) 下载 `NeteaseLyric-<版本>-win-x64.zip`，保留解压后的目录结构并双击 `NeteaseLyric.exe`。适用于 Windows x64。

```powershell
git clone https://github.com/asceticmonkplus789-hash/netease-lyric.git
cd netease-lyric
dotnet build NeteaseLyric.sln -c Release
.\NeteaseLyric\bin\Release\net8.0-windows10.0.19041.0\NeteaseLyric.exe
```

或者跑 `发布.cmd`：构建 Release → 部署到 `%LOCALAPPDATA%\NeteaseLyric\app\` → 在桌面生成快捷方式，
之后双击桌面图标即可启动。

### 开发

```powershell
# 单元测试（LRC 解析 / 时间轴查找 / 校准 / 设置读写 / weapi 加密），不需要联网和播放器
dotnet run --project NeteaseLyric.Tests -c Debug
```

> 测试项目是 xunit v3 的可执行项目，**用 `dotnet run` 跑，不要用 `dotnet test`**。
> 接续开发前请先读 [AGENTS.md](AGENTS.md)：里面有硬约束、验证方式和已知坑。

> 目标框架是 `net8.0-windows10.0.19041.0`，因为只有带 Windows SDK 版本的 TFM 才能引用
> `Windows.Media.Control`（SMTC）的 WinRT 投影。首次构建需要联网拉
> `Microsoft.Windows.SDK.NET.Ref`，之后就离线可用。

## 使用

| 操作 | 说明 |
|---|---|
| 拖动窗口 | 按住面板任意位置拖动 |
| 调整大小 | 八向拖动窗口边缘，尺寸范围为 `440 × 280` 到 `1200 × 720`，拖动时居中显示宽高 |
| 锁定窗口 | 在设置、浮窗右键菜单或托盘菜单勾选「锁定窗口位置和大小」，重启后保留。 |
| 歌词提前 / 延后 | `Ctrl+Alt+Shift+←` / `Ctrl+Alt+Shift+→`，或托盘菜单 |
| 显示 / 隐藏 | 左键点托盘图标 |
| 设置 | 右键托盘图标 → 设置（或启动参数 `--settings`） |
| 退出 | 托盘菜单 → 退出（点窗口的 × 只是隐藏到托盘） |

正常播放时标题下方收起状态行。校准歌词时会短暂显示偏移提示，演示标记和播放异常仍会显示。

在设置中勾选「使用模糊专辑封面作背景」，浮窗会随切歌更新背景。没有封面时恢复所选背景色，开启「透明背景」时隐藏封面背景。

## 依赖的第三方组件

网易云 Win32 客户端自身**不发布 SMTC 时间轴**，需要两个第三方插件配合（本仓库不分发）：

1. [BetterNCM](https://github.com/std-microblock/BetterNCM) —— 客户端插件加载器；
2. [InfLink-rs](https://github.com/apoint123/inflink-rs) —— 把歌曲信息与时间轴写进 SMTC。

装好后 SMTC 还会额外提供歌曲 ID（放在「流派」字段，格式 `NCM-{id}`）——这是精确取词的关键。

**没装也能用**：仍然能读到歌名/歌手/封面，只是进度走内置计时器（播放暂停准确，拖动进度条后会偏）。

卸载插件：删掉客户端目录下的 `msimg32.dll` 和 `C:\betterncm`。

## 排版

| 元素 | 默认字体 | 字重 | 默认基础字号 | 颜色 |
|---|---|---|---|---|
| 歌词（当前句） | MiSans | 500 | 28 | `#F5F5F5` |
| 歌词（上/下句） | MiSans | 400 | 18 | `#66F5F5F5` |
| 歌名 | MiSans | 700 | 20 | `#AAAAAF` |
| 歌手 | MiSans | 400 | 16 | `#AAAAAF` |

打开托盘设置可选择已安装的字体，调整歌词基础字号（16–48）和歌名基础字号（12–32）。歌手字号随歌名字号按八成调整。改动即时生效并保存。界面优先使用所选字体，默认选用 MiSans，字体缺失时使用系统回退字体。

字号与窗口尺寸采用 WPF 逻辑单位。较小窗口按可用空间缩放以保留封面、歌词和控制栏。当前句最多显示两行，超过两行时在第二行末尾显示省略号。上句和下句各保留一行。

## 代码结构

| 目录 | 职责 |
|---|---|
| `Providers/` | 播放源适配层：`IPlaybackProvider` / `SmtcPlaybackProvider` / `MockPlaybackProvider` |
| `Services/` | 加密与接口（`WeapiCrypto`、`NeteaseLyricClient`）、歌词（`LyricService`、`LyricCache`、`LrcParser`）、校准、设置、托盘（`TrayIcon`）、自启（`StartupService`）、日志 |
| `Models/` | `LyricLine`、`PlaybackSnapshot`、`TrackInfo` |
| `ViewModels/` | `OverlayViewModel`（播放快照 → 当前歌词行、偏移、外观） |
| `Views/` | 桌面歌词窗、设置窗 |

逐文件说明见 [docs/项目文档.md](docs/项目文档.md)。

运行数据都在 `%LOCALAPPDATA%\NeteaseLyric\`：`settings.json`、`lyrics\`、`logs\app.log`、`logs\crash.log`。

## 已知限制

- 只做逐行歌词，没有逐字（yrc）与双语翻译（翻译已取回并缓存，尚未渲染）；
- 依赖第三方注入，网易云客户端大版本升级后可能需要等插件适配；
- Windows 11 默认把新托盘图标折叠进「^」，需要手动拖到任务栏才会常驻；
- 独占全屏游戏下不显示（所有 overlay 的通病，无边框窗口化才行）。

## 许可

[MIT](LICENSE)。第三方组件（BetterNCM、InfLink-rs、MiSans 字体）不在本仓库内，遵循各自的许可。
本项目与网易云音乐、小米公司均无隶属关系。
