# -*- coding: utf-8 -*-
"""
NeteaseLyric 图标生成器。

设计：深色玻璃圆角方（对应歌词窗的暗色半透明面板）+ 三行歌词，
中间一行用 App 自带的红→紫渐变发光，表示"正在唱的那一句"。

所有几何以 1024 设计稿为基准，按目标尺寸等比缩放；小尺寸单独加粗，
避免 16px 下三行音符化成一片灰。

运行：python build_icon.py
产物：png/*.png、neteaselyric.ico、tray-*.png、preview.png
"""
from __future__ import annotations

import os
import struct
from io import BytesIO

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
PNG_DIR = os.path.join(HERE, "png")

# ---------------------------------------------------------------- 调色板
# 取自 OverlayWindow.xaml 的封面占位渐变 #FF3B30 → #AF52DE，以及暗色窗体的近黑。
ACCENT_A = (0xFF, 0x3B, 0x30)   # 红（与封面占位渐变一致）
ACCENT_B = (0xFF, 0x3B, 0x6E)   # 玫红（过渡）
ACCENT_C = (0xAF, 0x52, 0xDE)   # 紫
GLASS_TOP = (0x2B, 0x30, 0x3C)
GLASS_BOT = (0x08, 0x09, 0x0C)

# 歌词块整体缩放：1.0 = 设计稿原始比例
ZOOM = 1.08


def lerp(a, b, t):
    return tuple(int(round(x + (y - x) * t)) for x, y in zip(a, b))


def gradient_rgb(w: int, h: int, stops, horizontal=True) -> Image.Image:
    """stops: [(pos0..1, (r,g,b)), ...]"""
    pos = np.array([s[0] for s in stops], dtype=np.float64)
    cols = np.array([s[1] for s in stops], dtype=np.float64)
    n = w if horizontal else h
    t = np.linspace(0.0, 1.0, n)
    out = np.empty((n, 3))
    for c in range(3):
        out[:, c] = np.interp(t, pos, cols[:, c])
    arr = out[None, :, :] if horizontal else out[:, None, :]
    arr = np.repeat(arr, h if horizontal else w, axis=0 if horizontal else 1)
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")
    return img if horizontal else img


def linear_bg(size: int) -> Image.Image:
    """对角渐变底：左上稍亮，右下压暗。"""
    y, x = np.mgrid[0:size, 0:size].astype(np.float64)
    t = (x / max(size - 1, 1) * 0.55 + y / max(size - 1, 1) * 0.45)
    t = np.clip(t, 0, 1)[..., None]
    top = np.array(GLASS_TOP, dtype=np.float64)
    bot = np.array(GLASS_BOT, dtype=np.float64)
    arr = top * (1 - t) + bot * t
    return Image.fromarray(arr.astype(np.uint8), "RGB")


def squircle_mask(size: int, n: float = 5.0) -> Image.Image:
    """超椭圆（Windows 11 风格的圆角方）。"""
    y, x = np.mgrid[0:size, 0:size].astype(np.float64)
    cx = (x + 0.5) / size * 2.0 - 1.0
    cy = (y + 0.5) / size * 2.0 - 1.0
    f = np.abs(cx) ** n + np.abs(cy) ** n
    return Image.fromarray(((f <= 1.0) * 255).astype(np.uint8), "L")


def superellipse_inset_mask(size: int, inset_px: float, n: float = 5.0) -> Image.Image:
    """内缩一圈的超椭圆，用来做内描边。"""
    y, x = np.mgrid[0:size, 0:size].astype(np.float64)
    a = size / 2.0 - inset_px
    cx = (x + 0.5 - size / 2.0) / a
    cy = (y + 0.5 - size / 2.0) / a
    f = np.abs(cx) ** n + np.abs(cy) ** n
    return Image.fromarray(((f <= 1.0) * 255).astype(np.uint8), "L")


def bar_geometry(s: int, align: str = "center"):
    """返回 (top_bar, mid_bar, bottom_bar)，每项为 (x0, y0, x1, y1)。

    版式：上一句细而短、当前句粗而长、下一句细而中；左对齐像一段歌词，
    居中则更像居中排版的歌词窗（OverlayWindow 里的 TextAlignment 就是 Center）。
    """
    if s <= 20:
        mid_w, top_w, bot_w = 0.72, 0.40, 0.54
        mid_h, side_h, gap = 0.150, 0.140, 0.100
    elif s <= 28:
        mid_w, top_w, bot_w = 0.70, 0.38, 0.52
        mid_h, side_h, gap = 0.136, 0.116, 0.090
    elif s <= 40:
        mid_w, top_w, bot_w = 0.69, 0.36, 0.50
        mid_h, side_h, gap = 0.134, 0.078, 0.086
    elif s <= 64:
        mid_w, top_w, bot_w = 0.68, 0.34, 0.48
        mid_h, side_h, gap = 0.132, 0.070, 0.084
    else:
        mid_w, top_w, bot_w = 0.68, 0.34, 0.47
        mid_h, side_h, gap = 0.132, 0.066, 0.083

    mh, sh, g = mid_h * s * ZOOM, side_h * s * ZOOM, gap * s * ZOOM
    total = sh + g + mh + g + sh
    top_y = (s - total) / 2.0
    mid_y = top_y + sh + g
    bot_y = mid_y + mh + g

    def r(w_frac, y, h):
        w = w_frac * s * ZOOM
        x0 = (s - w) / 2.0 if align == "center" else 0.18 * s
        return (x0, y, x0 + w, y + h)

    return r(top_w, top_y, sh), r(mid_w, mid_y, mh), r(bot_w, bot_y, sh)



def rounded_bar(size, box, fill):
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    x0, y0, x1, y1 = box
    d.rounded_rectangle([x0, y0, x1, y1], radius=(y1 - y0) / 2.0, fill=fill)
    return layer


def render(size: int, ss: int | None = None, align: str = "center",
           split: float | None = None) -> Image.Image:
    """按目标尺寸渲染一张 RGBA 图标（内部超采样后缩回）。

    split: 当前句「已唱/未唱」的分界比例；None 表示整句高亮。
    """
    if ss is None:
        ss = 8 if size <= 64 else 4
    S = size * ss
    small = size <= 28

    # 1) 底：对角渐变
    base = linear_bg(S).convert("RGBA")

    top_bar, mid_bar, bot_bar = bar_geometry(size, align)
    x0, y0, x1, y1 = mid_bar
    mid_w_px = x1 - x0
    if split:
        gap = 0.030 * mid_w_px
        cut = x0 + mid_w_px * split
        grad_box, tail_box = (x0, y0, cut - gap / 2, y1), (cut + gap / 2, y0, x1, y1)
    else:
        grad_box, tail_box = mid_bar, None

    box = tuple(v * ss for v in grad_box)
    mid_w = max(1, int(round(box[2] - box[0])))
    mid_h = max(1, int(round(box[3] - box[1])))
    mid_grad = gradient_rgb(mid_w, mid_h, [
        (0.00, ACCENT_A), (0.52, ACCENT_B), (1.00, ACCENT_C)
    ]).convert("RGBA")
    mid_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    mid_layer.paste(mid_grad, (int(round(box[0])), int(round(box[1]))))
    mask = rounded_bar(S, box, (255, 255, 255, 255)).getchannel("A")
    mid_layer.putalpha(mask)

    tail_layer = None
    if tail_box is not None:
        tail_layer = rounded_bar(S, tuple(v * ss for v in tail_box),
                                 (0x33, 0x39, 0x48, 255) if not small else (0x4A, 0x52, 0x63, 255))

    # 2) 暖光：把当前歌词行纵向撑高再模糊，让光真的溢到上下两行之间
    if not small:
        h_px = box[3] - box[1]
        grow = h_px * 0.55
        glow_src = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        gw = max(1, int(round(box[2] - box[0])))
        gh = max(1, int(round(h_px + grow * 0.6)))
        glow_src.paste(mid_grad.resize((gw, gh)),
                       (int(round(box[0])), int(round(box[1] - grow * 0.3))))
        glow_mask = rounded_bar(
            S, (box[0], box[1] - grow * 0.55, box[2], box[3] + grow * 0.55),
            (255, 255, 255, 255)).getchannel("A")
        glow_src.putalpha(glow_mask)
        glow = glow_src.filter(ImageFilter.GaussianBlur(radius=0.045 * S))
        glow.putalpha(glow.getchannel("A").point(lambda v: int(v * 0.40)))
        base = Image.alpha_composite(base, glow)

        # 2b) 一层很宽的环境暖光，给面板"通电"的感觉
        amb = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        ad = ImageDraw.Draw(amb)
        cy = (box[1] + box[3]) / 2
        ad.ellipse([-0.05 * S, cy - 0.26 * S, 1.05 * S, cy + 0.26 * S],
                   fill=(0xC8, 0x46, 0x8C, 255))
        amb = amb.filter(ImageFilter.GaussianBlur(radius=0.18 * S))
        amb.putalpha(amb.getchannel("A").point(lambda v: int(v * 0.12)))
        base = Image.alpha_composite(base, amb)

    # 3) 顶部玻璃高光（很淡的一层，暗示"悬浮窗体"）
    if not small:
        hgt = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        hd = ImageDraw.Draw(hgt)
        hd.ellipse([-0.35 * S, -0.72 * S, 1.35 * S, 0.42 * S],
                   fill=(255, 255, 255, 22))
        hgt = hgt.filter(ImageFilter.GaussianBlur(radius=0.05 * S))
        base = Image.alpha_composite(base, hgt)

    # 4) 三行歌词
    if small:
        dim_a, dim_b = (0xA0, 0xAA, 0xBC, 255), (0x86, 0x91, 0xA4, 255)
    else:
        dim_a, dim_b = (0x77, 0x81, 0x92, 255), (0x5B, 0x64, 0x74, 255)

    for b, col in ((top_bar, dim_b), (bot_bar, dim_a)):
        base = Image.alpha_composite(base, rounded_bar(S, tuple(v * ss for v in b), col))

    # 中间行顶部加一点高光，避免纯色发闷
    base = Image.alpha_composite(base, mid_layer)
    if tail_layer is not None:
        base = Image.alpha_composite(base, tail_layer)
    if not small:
        sheen = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        sd = ImageDraw.Draw(sheen)
        sd.rounded_rectangle([box[0], box[1], box[2], box[1] + (box[3] - box[1]) * 0.42],
                             radius=(box[3] - box[1]) / 2.0, fill=(255, 255, 255, 34))
        sheen.putalpha(Image.composite(
            sheen.getchannel("A"), Image.new("L", (S, S), 0), mask))
        base = Image.alpha_composite(base, sheen)

    # 5) 裁成圆角方
    sq = squircle_mask(S)
    base.putalpha(sq)

    # 6) 内描边：玻璃边缘
    if size >= 40:
        rim_w = max(1.0, 0.0022 * S)
        inner = superellipse_inset_mask(S, rim_w)
        rim = Image.new("L", (S, S), 0)
        rim.paste(sq, (0, 0))
        rim = Image.composite(rim, Image.new("L", (S, S), 0), inner.point(
            lambda v: 255 - v))  # 差集
        rim_img = Image.new("RGBA", (S, S), (255, 255, 255, 255))
        rim_img.putalpha(rim.point(lambda v: int(v * 0.16)))
        base = Image.alpha_composite(base, rim_img)

    out = base.resize((size, size), Image.LANCZOS)
    return out


# ---------------------------------------------------------------- ICO 写入
def _bmp_entry(img: Image.Image) -> bytes:
    """32bpp BGRA DIB + 全零 AND 掩码（通用兼容的 ICO 子图）。"""
    w, h = img.size
    px = img.convert("RGBA")
    bgra = bytearray()
    for y in range(h - 1, -1, -1):
        for x in range(w):
            r, g, b, a = px.getpixel((x, y))
            bgra += bytes((b, g, r, a))
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(bgra), 0, 0, 0, 0)
    stride = ((w + 31) // 32) * 4
    and_mask = bytes(stride * h)
    return header + bytes(bgra) + and_mask


def _png_entry(img: Image.Image) -> bytes:
    buf = BytesIO()
    img.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


def write_ico(path: str, images: list[Image.Image]):
    entries = []
    for img in images:
        data = _png_entry(img) if max(img.size) >= 128 else _bmp_entry(img)
        entries.append((img.size[0], img.size[1], data))
    count = len(entries)
    offset = 6 + 16 * count
    header = struct.pack("<HHH", 0, 1, count)
    directory = b""
    blobs = b""
    for w, h, data in entries:
        directory += struct.pack("<BBBBHHII", 0 if w >= 256 else w,
                                 0 if h >= 256 else h, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
        blobs += data
    with open(path, "wb") as f:
        f.write(header + directory + blobs)


# ---------------------------------------------------------------- SVG 源文件
def squircle_points(size: int, n: float = 5.0, steps: int = 720):
    """采样超椭圆边界，供 SVG 生成多边形路径。"""
    t = np.linspace(0, 2 * np.pi, steps, endpoint=False)
    ct, st = np.cos(t), np.sin(t)
    x = np.sign(ct) * np.abs(ct) ** (2.0 / n) * size / 2
    y = np.sign(st) * np.abs(st) ** (2.0 / n) * size / 2
    return list(zip(x + size / 2, y + size / 2))


def build_svg(path: str):
    S = 1024
    top_bar, mid_bar, bot_bar = bar_geometry(S)
    pts = squircle_points(S)
    d_path = "M " + " L ".join(f"{x:.2f},{y:.2f}" for x, y in pts) + " Z"

    def rect(b, fill):
        x0, y0, x1, y1 = b
        return (f'<rect x="{x0:.2f}" y="{y0:.2f}" width="{x1 - x0:.2f}" '
                f'height="{y1 - y0:.2f}" rx="{(y1 - y0) / 2:.2f}" fill="{fill}"/>')

    svg = f'''<?xml version="1.0" encoding="UTF-8"?>
<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024"
     viewBox="0 0 1024 1024">
  <title>NeteaseLyric 桌面歌词图标</title>
  <defs>
    <linearGradient id="glass" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#2B303C"/>
      <stop offset="1" stop-color="#08090C"/>
    </linearGradient>
    <linearGradient id="accent" x1="0" y1="0" x2="1" y2="0">
      <stop offset="0" stop-color="#FF4B36"/>
      <stop offset="0.52" stop-color="#FF3B6E"/>
      <stop offset="1" stop-color="#B452F0"/>
    </linearGradient>
    <linearGradient id="sheen" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#FFFFFF" stop-opacity="0.16"/>
      <stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/>
    </linearGradient>
    <radialGradient id="ambient" cx="0.5" cy="0.5" r="0.5">
      <stop offset="0" stop-color="#C8468C" stop-opacity="0.30"/>
      <stop offset="1" stop-color="#C8468C" stop-opacity="0"/>
    </radialGradient>
    <filter id="glow" x="-40%" y="-120%" width="180%" height="340%">
      <feGaussianBlur stdDeviation="20"/>
    </filter>
    <clipPath id="tile">
      <path d="{d_path}"/>
    </clipPath>
  </defs>

  <g clip-path="url(#tile)">
    <rect width="1024" height="1024" fill="url(#glass)"/>
    <ellipse cx="512" cy="512" rx="470" ry="200" fill="url(#ambient)"/>
    <rect width="1024" height="420" fill="url(#sheen)"/>
    {rect(mid_bar, "url(#accent)").replace('<rect ', '<rect filter="url(#glow)" opacity="0.55" ')}
    {rect(top_bar, "#5B6474")}
    {rect(bot_bar, "#778192")}
    {rect(mid_bar, "url(#accent)")}
  </g>
  <path d="{d_path}" fill="none" stroke="#FFFFFF" stroke-opacity="0.10" stroke-width="2"/>
</svg>
'''
    with open(path, "w", encoding="utf-8") as f:
        f.write(svg)


# ---------------------------------------------------------------- 单色托盘图标
def render_mono(size: int, color=(255, 255, 255)) -> Image.Image:
    ss = 8
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    top_bar, mid_bar, bot_bar = bar_geometry(size)
    levels = ((bot_bar, 0.58), (top_bar, 0.58), (mid_bar, 1.0))
    for b, a in levels:
        box = tuple(v * ss for v in b)
        layer = rounded_bar(S, box, color + (int(255 * a),))
        img = Image.alpha_composite(img, layer)
    return img.resize((size, size), Image.LANCZOS)


# ---------------------------------------------------------------- 预览图
def _font(path, size):
    from PIL import ImageFont
    try:
        return ImageFont.truetype(path, size)
    except Exception:
        return None


def build_preview(path: str):
    W, H = 1600, 1000
    sheet = Image.new("RGB", (W, H), (0x0F, 0x11, 0x16))

    # 左侧背景：深色 + 一点暖光
    hook = Image.new("RGB", (W, H), (0, 0, 0))
    hd = ImageDraw.Draw(hook)
    hd.ellipse([-260, 60, 720, 880], fill=(48, 15, 38))
    hd.ellipse([260, 520, 900, 1100], fill=(17, 9, 32))
    hook = hook.filter(ImageFilter.GaussianBlur(150))
    sheet = Image.fromarray(np.clip(
        np.asarray(sheet, dtype=np.int32) + np.asarray(hook, dtype=np.int32), 0, 255
    ).astype(np.uint8))

    d = ImageDraw.Draw(sheet)
    f_title = _font(r"C:\Windows\Fonts\segoeuib.ttf", 54)
    f_sub = _font(r"C:\Windows\Fonts\msyh.ttc", 22)
    f_sec = _font(r"C:\Windows\Fonts\msyhbd.ttc", 21)
    f_head = _font(r"C:\Windows\Fonts\msyhbd.ttc", 18)
    f_body = _font(r"C:\Windows\Fonts\msyh.ttc", 16)
    f_small = _font(r"C:\Windows\Fonts\msyh.ttc", 14)
    f_num = _font(r"C:\Windows\Fonts\segoeui.ttf", 13)

    # ---- 左：主图标 + 字标
    ix, iy, isz = 96, 108, 320
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle(
        [ix + 10, iy + 26, ix + isz + 10, iy + isz + 26], radius=96, fill=(0, 0, 0, 210))
    shadow = shadow.filter(ImageFilter.GaussianBlur(30))
    sheet.paste(shadow, (0, 0), shadow)
    hero = render(isz)
    sheet.paste(hero, (ix, iy), hero)

    d.text((ix + 2, 508), "NeteaseLyric", font=f_title, fill=(0xF3, 0xF5, 0xF9))
    d.text((ix + 4, 582), "网易云桌面歌词 · 图标设计稿 v1", font=f_sub, fill=(0x9B, 0xA4, 0xB4))
    d.line([ix + 2, 626, ix + 500, 626], fill=(0x2A, 0x2F, 0x3A), width=1)

    notes = [
        ("暗色玻璃底", "复刻歌词窗的半透明近黑面板，任务栏上安静"),
        ("三行歌词", "上一句细、当前句粗、下一句居中"),
        ("红紫发光", "#FF3B30 → #AF52DE，随机身配色向右泛紫"),
        ("小尺寸重绘", "16–28px 单独调粗细与亮度，不机械缩放"),
    ]
    ny = 654
    for head, body in notes:
        d.ellipse([ix + 2, ny + 7, ix + 10, ny + 15], fill=(0xAF, 0x52, 0xDE))
        d.text((ix + 24, ny - 3), head, font=f_head, fill=(0xE8, 0xEB, 0xF0))
        d.text((ix + 24, ny + 25), body, font=f_small, fill=(0x79, 0x82, 0x92))
        ny += 72

    # ---- 右：尺寸阶梯
    rx, rw = 720, 820
    d.text((rx, 56), "尺寸阶梯", font=f_sec, fill=(0xB6, 0xBE, 0xCC))
    d.text((rx + 104, 62), "16px 起逐级重绘，不做机械缩放", font=f_small, fill=(0x6B, 0x74, 0x84))

    sizes = [64, 48, 32, 24, 20, 16]
    for label, bg, y, fg, outline in (
        ("深色任务栏", (0x08, 0x09, 0x0C), 100, (0x8B, 0x95, 0xA6), (0x24, 0x29, 0x33)),
        ("浅色任务栏", (0xF1, 0xF2, 0xF5), 292, (0x7C, 0x84, 0x90), (0xDD, 0xDF, 0xE4)),
    ):
        d.rounded_rectangle([rx, y, rx + rw, y + 170], radius=14, fill=bg, outline=outline)
        d.text((rx + 20, y + 13), label, font=f_small, fill=fg)
        xx = rx + 26
        for s in sizes:
            icon = render(s)
            top = y + 58
            sheet.paste(icon, (xx, top), icon)
            d.text((xx, top + s + 10), f"{s}", font=f_num, fill=fg)
            xx += s + 34

    # ---- 右：小尺寸特写
    d.text((rx, 500), "小尺寸特写", font=f_sec, fill=(0xB6, 0xBE, 0xCC))
    d.text((rx + 110, 506), "放大到接近真实显示比例，检查缩到 16px 还认不认得出",
           font=f_small, fill=(0x6B, 0x74, 0x84))
    d.rounded_rectangle([rx, 542, rx + rw, 708], radius=14, fill=(0x08, 0x09, 0x0C))
    for i, (s, mag) in enumerate(((16, 7), (24, 5), (32, 4))):
        cx = rx + 40 + i * 265
        d.text((cx, 556), f"{s} px  ×{mag}", font=f_small, fill=(0x6B, 0x74, 0x84))
        mag_img = render(s).resize((s * mag, s * mag), Image.NEAREST)
        sheet.paste(mag_img, (cx, 582 - (s * mag - 112) // 2))
        d.text((cx + s * mag + 16, 592), "实际", font=f_small, fill=(0x5A, 0x63, 0x73))
        actual = render(s)
        sheet.paste(actual, (cx + s * mag + 16, 614), actual)

    # ---- 右：托盘单色版
    d.text((rx, 728), "托盘单色版", font=f_sec, fill=(0xB6, 0xBE, 0xCC))
    d.text((rx + 130, 734), "留给之后的托盘图标：去掉底板，只留三行歌词",
           font=f_small, fill=(0x6B, 0x74, 0x84))
    half = rw // 2 - 6
    d.rounded_rectangle([rx, 768, rx + half, 916], radius=12, fill=(0x08, 0x09, 0x0C))
    d.rounded_rectangle([rx + half + 12, 768, rx + rw, 916], radius=12, fill=(0xF1, 0xF2, 0xF5))
    for k, (x, color, label_fg) in enumerate((
            (rx, (255, 255, 255), (0x6B, 0x74, 0x84)),
            (rx + half + 12, (0x1A, 0x1C, 0x22), (0x8A, 0x91, 0x9C)))):
        d.text((x + 16, 778), "深色 / 浅色任务栏", font=f_small, fill=label_fg)
        mono = render_mono(92, color)
        sheet.paste(mono, (x + 16, 802), mono)
        for j, s in enumerate((32, 24, 16)):
            im = render_mono(s, color)
            ax = x + 150 + j * 58
            sheet.paste(im, (ax, 842), im)
            d.text((ax, 878), f"{s}", font=f_num, fill=label_fg)

    d.text((rx, 938), "neteaselyric.ico  ·  16 / 20 / 24 / 32 / 40 / 48 / 64 / 96 / 128 / 256",
           font=f_small, fill=(0x5A, 0x63, 0x73))
    d.text((rx + 560, 938), "source: neteaselyric.svg", font=f_small, fill=(0x4A, 0x52, 0x60))

    sheet.save(path, "PNG")


def main():
    os.makedirs(PNG_DIR, exist_ok=True)

    for s in (1024, 512, 256, 128, 96, 64, 48, 40, 32, 24, 20, 16):
        render(s).save(os.path.join(PNG_DIR, f"icon-{s}.png"))

    write_ico(os.path.join(HERE, "neteaselyric.ico"),
              [render(s) for s in (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)])

    for s in (16, 20, 24, 32):
        render_mono(s).save(os.path.join(HERE, f"tray-mono-white-{s}.png"))
        render_mono(s, color=(0x1A, 0x1C, 0x22)).save(
            os.path.join(HERE, f"tray-mono-dark-{s}.png"))

    build_svg(os.path.join(HERE, "neteaselyric.svg"))
    build_preview(os.path.join(HERE, "preview.png"))

    probe = os.path.join(PNG_DIR, "_probe.txt")
    if os.path.exists(probe):
        os.remove(probe)
    print("done")


if __name__ == "__main__":
    main()
