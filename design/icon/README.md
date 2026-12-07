# 应用图标与托盘资源

![应用图标与深浅色托盘预览](preview.png)

应用图标用深色圆角面板和三条歌词线对应浮窗的三行结构。当前句使用红紫渐变，小尺寸按比例重新绘制，保持任务栏上的识别度。托盘使用相同的三行结构，分别提供适合深色和浅色任务栏的单色图案。

## 设计文件

| 文件 | 用途 |
| --- | --- |
| [neteaselyric.svg](neteaselyric.svg) | 可编辑矢量稿，使用超椭圆轮廓、渐变和发光滤镜 |
| [neteaselyric.ico](neteaselyric.ico) | 多尺寸应用图标，含 16、20、24、32、40、48、64、96、128、256 像素帧 |
| [png](png/) | 16 到 1024 像素的应用图标 PNG |
| `tray-mono-white-*.png` | 深色任务栏用的白色图案 |
| `tray-mono-dark-*.png` | 浅色任务栏用的深色图案 |
| [build_icon.py](build_icon.py) | 生成矢量、应用图标、单色 PNG 和预览的脚本 |

## 程序使用的文件

| 资源 | 用途 |
| --- | --- |
| [Assets/neteaselyric.ico](../../NeteaseLyric/Assets/neteaselyric.ico) | 编入 exe，供浮窗和设置窗口加载 |
| [Assets/tray-light.ico](../../NeteaseLyric/Assets/tray-light.ico) | 白色图案，用于深色任务栏 |
| [Assets/tray-dark.ico](../../NeteaseLyric/Assets/tray-dark.ico) | 深色图案，用于浅色任务栏 |

应用启动时读取系统任务栏主题，按上表从磁盘加载托盘图标。常规构建和 Release ZIP 都保留这两个文件。[项目资源配置](../../NeteaseLyric/NeteaseLyric.csproj) · [托盘实现](../../NeteaseLyric/Services/TrayIcon.cs)

## 重新生成设计资源

安装 Pillow 后，在本目录运行 `python build_icon.py`。脚本将结果写入设计目录。更新程序资源时，再将所需应用图标同步到 `NeteaseLyric/Assets/`。托盘 ICO 需要将对应的单色 PNG 尺寸另行合成，同步后核对两种任务栏主题和发布 ZIP。

图标为本项目原创，跟随仓库许可发布。[MIT 许可证](../../LICENSE)
