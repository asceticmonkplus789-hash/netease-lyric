# NeteaseLyric 图标

![预览](preview.png)

## 概念

图标就是这个插件的最小缩影：一个**深色玻璃面板**，上面是**三行歌词**。

| 元素 | 出处 |
|---|---|
| 深色圆角方 | `OverlayWindow.xaml` 的 `AllowsTransparency` + 近黑背景，任务栏上不刺眼 |
| 三行歌词 | 窗体的纵向结构：上一句、当前句、下一句 |
| 细 / 粗 / 中 | 对应 15px / 25px Bold / 15px 的实际字号层级 |
| 红 → 紫发光 | `#FF3B30 → #AF52DE`，直接取 XAML 里封面占位的渐变，中间那句即"正在唱的那句" |

不放文字、不放音符：16px 下都活不下来。识别靠形状层级 + 那一抹红紫。

## 规格

- **形状**：超椭圆 `|x|^5 + |y|^5 = 1`（Windows 11 风格的圆角方），满幅无外留白。
- **比例**：歌词块按 1.08 倍缩放，四周留 ≥13% 呼吸位。
- **发光**：当前句自身纵向拉伸后高斯模糊，红在左、紫在右；另叠一层很宽的环境暖光。
- **小尺寸重绘**：≤28px 时不缩放大图，而是单独渲染——三行一起加粗、提亮、缩小粗细差，
  避免 16px 缩成三条灰糊。每个尺寸都从同一套参数按比例重新绘制。

## 文件

| 文件 | 用途 |
|---|---|
| `neteaselyric.ico` | 应用图标，含 16/20/24/32/40/48/64/96/128/256 十个尺寸 |
| `neteaselyric.svg` | 可编辑矢量源（1024×1024，超椭圆路径 + 渐变 + 发光滤镜） |
| `png/icon-*.png` | 16→1024 各尺寸 PNG |
| `tray-mono-white-*.png` | 托盘图标（深色任务栏，纯白三行） |
| `tray-mono-dark-*.png` | 托盘图标（浅色任务栏，深灰三行） |
| `preview.png` | 上面这张设计稿 |
| `build_icon.py` | 生成以上全部产物的脚本 |

## 已接进项目

- `NeteaseLyric.csproj`：`<ApplicationIcon>` 写进 exe，`<Resource>` 供 WPF 引用；
- `Views/SettingsWindow.xaml`：`Icon="/Assets/neteaselyric.ico"`，标题栏与 Alt+Tab 都用它；
- 托盘图标尚未实现（见 README「还没做」），需要时直接用 `tray-mono-*`。

## 重新生成

```powershell
python build_icon.py
```

只依赖 Pillow。改配色改文件顶部的 `ACCENT_A/B/C`，改比例改 `bar_geometry()`，
改整体大小改 `ZOOM`。

## 版权

这是本插件自己的图标，没有复刻网易云音乐的商标或 logo；红紫配色只是沿用本项目 UI
里原本就有的封面占位渐变。
