# -*- coding: utf-8 -*-
"""EcoCore 视频封面（1080×1440，竖版 3:4）。

设计原则：缩略图尺寸下只有三样能看清 —— 一个巨大的数字、一句巨大的话、一组对比。
其余全部压低对比度或砍掉，避免信息流里糊成一团。
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1080, 1440
BG0 = (8, 9, 12)
BG1 = (18, 20, 26)
INK = (245, 248, 252)
DIM = (139, 149, 165)
FAINT = (74, 82, 96)
ACCENT = (56, 189, 248)
GREEN = (74, 222, 128)
AMBER = (251, 146, 60)
RED = (248, 88, 78)

FD = r"C:\Windows\Fonts"


def fb(size):
    return ImageFont.truetype(os.path.join(FD, "msyhbd.ttc"), size)


def fr(size):
    return ImageFont.truetype(os.path.join(FD, "msyh.ttc"), size)


def tw(d, s, ft):
    box = d.textbbox((0, 0), s, font=ft)
    return box[2] - box[0]


def center(d, y, s, ft, fill):
    d.text(((W - tw(d, s, ft)) / 2, y), s, font=ft, fill=fill)


def clamp(d, s, size, maxw):
    ft = fb(size)
    while tw(d, s, ft) > maxw and size > 20:
        size -= 4
        ft = fb(size)
    return ft


def bg():
    img = Image.new("RGB", (W, H), BG0)
    d = ImageDraw.Draw(img)
    for y in range(H):
        t = y / H
        c = tuple(int(BG0[i] + (BG1[i] - BG0[i]) * (t ** 1.6)) for i in range(3))
        d.line([(0, y), (W, y)], fill=c)

    glow = Image.new("RGB", (W, H), (0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([W - 460, -300, W + 300, 460], fill=(126, 54, 18))
    gd.ellipse([-360, H - 460, 400, H + 240], fill=(10, 44, 60))
    glow = glow.filter(ImageFilter.GaussianBlur(130))
    img = Image.blend(img, Image.blend(img, glow, 0.55), 0.75)
    return img, ImageDraw.Draw(img)


def watts(d, y, num, unit_color, num_color, unit="W"):
    """数字 + 单位，单位用小一号字，基线对齐。"""
    nf = fb(116)
    uf = fb(62)
    nw, uw = tw(d, num, nf), tw(d, unit, uf)
    return nf, uf, nw, uw


def draw_watts(d, x, y, num, num_color, unit_color):
    nf, uf = fb(116), fb(62)
    d.text((x, y), num, font=nf, fill=num_color)
    d.text((x + tw(d, num, nf) + 4, y + 46), "W", font=uf, fill=unit_color)
    return tw(d, num, nf) + 4 + tw(d, "W", uf)


def main(out):
    img, d = bg()

    # ── 顶栏 ──
    d.text((64, 62), "EcoCore", font=fb(34), fill=DIM)
    d.rectangle([64, 108, 64 + tw(d, "EcoCore", fb(34)), 114], fill=ACCENT)

    tag = "实测 · 单机"
    tf = fb(28)
    tx = W - 64 - tw(d, tag, tf) - 32
    d.rounded_rectangle([tx, 58, W - 64, 112], radius=27, outline=(70, 78, 92), width=2)
    d.text((tx + 16, 68), tag, font=tf, fill=DIM)

    # ── 主标题 ──
    center(d, 186, "你的游戏本", fb(86), INK)
    center(d, 286, "一半的电", fb(86), INK)
    center(d, 384, "是白烧的", clamp(d, "是白烧的", 196, W - 100), RED)

    # ── 数字对比 ──
    y = 648
    nf, uf = fb(112), fb(66)
    w_a = tw(d, "31.4", nf) + 4 + tw(d, "W", uf)
    w_b = tw(d, "12.4", nf) + 4 + tw(d, "W", uf)
    w_arrow = tw(d, "→", fb(64))
    total = w_a + 34 + w_arrow + 34 + w_b
    x = (W - total) / 2
    d.text((x, y), "31.4", font=nf, fill=(126, 134, 148))
    d.text((x + tw(d, "31.4", nf) + 6, y + 38), "W", font=uf, fill=(126, 134, 148))
    x += w_a + 34
    d.text((x, y + 24), "→", font=fb(64), fill=FAINT)
    x += w_arrow + 34
    d.text((x, y), "12.4", font=nf, fill=GREEN)
    d.text((x + tw(d, "12.4", nf) + 6, y + 38), "W", font=uf, fill=GREEN)

    # ── 主角：降幅 ──
    center(d, 828, "−60.5%", clamp(d, "−60.5%", 190, W - 260), GREEN)

    # ── 续航 ──
    center(d, 1052, "续航 2.6 小时 → 6.6 小时", fb(54), AMBER)

    # ── 核格子示意 ──
    cw, gap = 56, 10
    gx = 150
    gy = 1152
    for i in range(8):
        x = gx + i * (cw + gap)
        d.rounded_rectangle([x, gy, x + cw, gy + cw], radius=9, fill=(84, 40, 26), outline=AMBER, width=3)
    d.text((gx + 8 * (cw + gap) + 6, gy + 6), "大核全在冲高频", font=fb(30), fill=AMBER)

    gy2 = gy + 84
    for i in range(12):
        x = gx + i * (cw + gap)
        d.rounded_rectangle([x, gy2, x + cw, gy2 + cw], radius=9, fill=(20, 44, 34), outline=(52, 120, 88), width=2)
    d.text((gx + 2, gy2 + cw + 8), "小核在闲着", font=fb(28), fill=(74, 160, 116))

    # ── 落款 ──
    center(d, H - 74, "同样的活，CPU 占用还是 10~12%", fr(32), DIM)

    img.save(out, quality=95)
    print("OK", out, img.size)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else r"C:\deepseek\笔记本电源优化\docs\cover.png")
