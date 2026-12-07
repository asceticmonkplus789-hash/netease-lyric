# 网易云桌面歌词 · NeteaseLyric

[![Windows 构建](https://github.com/asceticmonkplus789-hash/netease-lyric/actions/workflows/build.yml/badge.svg)](https://github.com/asceticmonkplus789-hash/netease-lyric/actions/workflows/build.yml)

NeteaseLyric 是一个 Windows 桌面歌词浮窗。它从 Windows 媒体会话读取网易云音乐的播放信息，按当前进度显示歌词，并支持按歌曲微调时序。

![v0.4.0 浮窗示例，显示三行歌词、模糊封面背景和三枚播放图标](docs/images/overlay-v0.4.png)

## 下载使用

1. 安装 **.NET 8 Desktop Runtime（Windows x64）**。[微软下载页](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
2. 下载并解压 Windows x64 ZIP，双击 `NeteaseLyric.exe`。[下载 v0.4.0 ZIP](https://github.com/asceticmonkplus789-hash/netease-lyric/releases/download/v0.4.0/NeteaseLyric-v0.4.0-win-x64.zip) · [所有发布版本](https://github.com/asceticmonkplus789-hash/netease-lyric/releases)
3. 在 Windows 版网易云音乐里播放歌曲。托盘左键切换显示，右键打开设置。也可在浮窗右键菜单开启演示模式。

如果浮窗提示缺少实时进度或歌曲 ID，可参照使用指南配置 InfLink-rs，并检查网易云客户端版本与运行环境。[使用指南](docs/使用指南.md)

### 用 Agent 快速安装

如果你的 Agent 能在这台 Windows 电脑上执行命令，可以把以下提示直接发给它。

```text
请在这台 Windows x64 电脑上帮我安装并启动网易云桌面歌词。
项目：https://github.com/asceticmonkplus789-hash/netease-lyric

1. 阅读使用指南和最新 GitHub Release，检查本机是否安装了发行版要求的 x64 Desktop Runtime。如需安装，使用微软官方来源。
2. 如果已有旧版，先退出旧进程并备份程序目录，保留 %LOCALAPPDATA%\NeteaseLyric 下的设置和歌词缓存。
3. 下载 Release 的 Windows x64 ZIP，完整解压并启动 NeteaseLyric.exe。核对进程和托盘状态，再告诉我如何打开设置和用演示模式试用。
```

需要用 Agent 从源码构建或接续开发时，可先让它读仓库协作说明。[AGENTS.md](AGENTS.md)

## 主要功能

- **逐行歌词与校准**。显示前一句、当前句和后一句，长句最多两行。可单独调整一首歌，也可设定全局歌词偏移。
- **可定制的浮窗**。支持选择系统字体、调整字号、设置透明背景或模糊封面背景。窗口可缩放、锁定，也可切换是否置顶。
- **播放控制与托盘**。浮窗可控制上一首、播放暂停和下一首，支持托盘常驻及开机自启。

## 文档

| 想了解什么 | 去哪里看 |
| --- | --- |
| 安装、外观、快捷键和故障排查 | [安装与使用](docs/使用指南.md) |
| 构建、测试、ZIP 打包和发版 | [开发与发布](docs/开发与发布.md) |
| 播放、歌词和窗口的实现方式 | [项目架构与维护](docs/项目文档.md) |
| 版本变化 | [更新记录](CHANGELOG.md) |

项目采用 MIT 许可。网易云音乐及相关插件由各自的项目提供。[许可证](LICENSE)
