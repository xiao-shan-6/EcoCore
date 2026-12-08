# -*- coding: utf-8 -*-
"""EcoCore 极简封面：只有四行字，没有任何装饰。

缩略图尺寸下能看清的东西本来就只有一两样，所以这里干脆只放：
一句钩子、一个降幅、一行数据、一个角标。
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

FD = r"C:\Windows\Fonts"
BG = (11, 12, 16)
INK = (243, 246, 251)
DIM = (138, 148, 164)
GREEN = (74, 222, 128)
RED = (244, 82, 74)


def fb(n):
    return ImageFont.truetype(os.path.join(FD, "msyhbd.ttc"), n)


def fr(n):
    return ImageFont.truetype(os.path.join(FD, "msyh.ttc"), n)


def tw(d, s, f):
    b = d.textbbox((0, 0), s, font=f)
    return b[2] - b[0]


def render(w, h, out, scale):
    img = Image.new("RGB", (w, h), BG)
    d = ImageDraw.Draw(img)

    def c(y, s, f, fill):
        d.text(((w - tw(d, s, f)) / 2, y), s, font=f, fill=fill)

    top = h * 0.16

    c(top, "你的游戏本", fb(int(58 * scale)), DIM)
    c(top + 120 * scale, "一半的电是白烧的", fb(int(112 * scale)), INK)
    c(top + 300 * scale, "−60.5%", fb(int(280 * scale)), GREEN)
    c(top + 680 * scale, "31.4W → 12.4W　·　2.6h → 6.6h", fb(int(46 * scale)), DIM)

    d.text((w * 0.055, h * 0.045), "EcoCore", font=fb(int(30 * scale)), fill=(96, 104, 118))
    d.text((w - w * 0.055 - tw(d, "实测 · 单机", fr(int(26 * scale))), h * 0.048),
           "实测 · 单机", font=fr(int(26 * scale)), fill=(96, 104, 118))

    img.save(out, quality=95)
    print("OK", out, img.size)


if __name__ == "__main__":
    render(1920, 1080, r"C:\deepseek\笔记本电源优化\docs\cover-wide.png", 1.0)
    render(1080, 1440, r"C:\deepseek\笔记本电源优化\docs\cover.png", 0.78)
