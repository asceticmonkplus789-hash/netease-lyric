# 更新记录

## v0.4.0 · 2026-12-06

首个公开 Windows x64 ZIP。解压后双击 `NeteaseLyric.exe`，运行需要 .NET 8 Desktop Runtime。[发行页](https://github.com/asceticmonkplus789-hash/netease-lyric/releases/tag/v0.4.0)

### 界面与交互

- 浮窗可自适应缩放，拖动边缘时显示尺寸。位置与大小可锁定。
- 歌词与歌名字号可调。歌名加粗，歌手使用较小的常规字重。
- 当前句支持两行，超长内容在第二行末尾省略。
- 正常播放时收起常规状态行，继续显示校准、演示和异常提示。
- 提供模糊专辑封面背景，以及三枚无底板的播放图标。

### 构建与发布

- GitHub Actions 运行 Windows 构建和测试，推送版本标签时自动发布 ZIP。压缩包保留深浅色托盘图标。
- 发行提交的 Windows CI 通过 39 项测试。[构建记录](https://github.com/asceticmonkplus789-hash/netease-lyric/actions/runs/47661117008)

早期的播放、取词、校准与托盘实现见 [历史技术方案](技术方案.md) 和 [重整前的工程记录](https://github.com/asceticmonkplus789-hash/netease-lyric/blob/v0.4.0/docs/%E9%A1%B9%E7%9B%AE%E6%96%87%E6%A1%A3.md)。
