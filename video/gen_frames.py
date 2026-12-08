# -*- coding: utf-8 -*-
"""生成 EcoCore 介绍视频的分镜画面（1920x1080 PNG）。

每一屏 = 一张静态图，交给 ffmpeg 做缓慢推进；字幕直接烧在图里，
所以成片不依赖播放器的字幕支持。
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

W, H = 1920, 1080
BG = (16, 18, 24)
PANEL = (24, 27, 35)
PANEL2 = (31, 35, 45)
BORDER = (45, 51, 64)
TEXT = (226, 232, 240)
DIM = (138, 149, 167)
ACCENT = (56, 189, 248)
GREEN = (74, 222, 128)
AMBER = (251, 191, 36)
RED = (248, 113, 113)

FONT_DIR = r"C:\Windows\Fonts"


def font(name, size):
    return ImageFont.truetype(os.path.join(FONT_DIR, name), size)


F_HUGE = font("msyhbd.ttc", 168)
F_BIG = font("msyhbd.ttc", 108)
F_MID = font("msyhbd.ttc", 62)
F_SUB = font("msyh.ttc", 42)
F_BODY = font("msyh.ttc", 36)
F_SMALL = font("msyh.ttc", 28)
F_MONO = font("consola.ttf", 30)
F_LOGO = font("msyhbd.ttc", 30)
F_SUB_BAR = font("msyh.ttc", 38)


def text_w(draw, s, f):
    box = draw.textbbox((0, 0), s, font=f)
    return box[2] - box[0]


def center(draw, y, s, f, fill):
    draw.text(((W - text_w(draw, s, f)) // 2, y), s, font=f, fill=fill)


def new_canvas(idx, total_seg):
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    # 顶部一条渐变条，避免纯黑显得廉价
    for y in range(6):
        c = int(24 + y * 5)
        d.line([(0, y), (W, y)], fill=(c, c + 2, c + 6))
    # 左上角品牌
    d.text((104, 56), "节能核心 EcoCore", font=F_LOGO, fill=DIM)
    d.line([(104, 100), (104 + text_w(d, "节能核心 EcoCore", F_LOGO) + 8, 96)], fill=ACCENT, width=3)
    # 右上角进度点
    for i in range(total_seg):
        cx = W - 104 - (total_seg - 1 - i) * 26
        col = ACCENT if i == idx else BORDER
        d.ellipse([cx - 6, 62, cx + 6, 74], fill=col)
    return img, d


def card(d, xy, wh, fill=PANEL, outline=BORDER, r=18, width=2):
    d.rounded_rectangle([xy[0], xy[1], xy[0] + wh[0], xy[1] + wh[1]], radius=r, fill=fill, outline=outline, width=width)


def subtitle_bar(img, d, line):
    """底部字幕条：深色半透明 + 白字，保证任何播放器都能看清。"""
    if not line:
        return
    pad_x, bar_h = 90, 96
    y0 = H - bar_h - 44
    overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    od = ImageDraw.Draw(overlay)
    od.rounded_rectangle([pad_x, y0, W - pad_x, y0 + bar_h], radius=16, fill=(8, 10, 14, 205))
    img.paste(Image.alpha_composite(img.convert("RGBA"), overlay).convert("RGB"), (0, 0))
    d2 = ImageDraw.Draw(img)
    tw = text_w(d2, line, F_SUB_BAR)
    d2.text(((W - tw) // 2, y0 + (bar_h - 46) // 2), line, font=F_SUB_BAR, fill=TEXT)


def bar(d, x, y, w, h, ratio, color):
    d.rounded_rectangle([x, y, x + w, y + h], radius=h // 2, fill=PANEL2)
    if ratio > 0:
        d.rounded_rectangle([x, y, x + max(h, int(w * ratio)), y + h], radius=h // 2, fill=color)


def seg_hook(img, d):
    card(d, (140, 230), (W - 280, 470))
    center(d, 282, "什么都没干，功耗 42 瓦", F_MID, TEXT)
    center(d, 392, "42 W", F_HUGE, AMBER)
    center(d, 610, "只是开了两个程序 —— 8 个大核在冲高频", F_SUB, DIM)


def seg_result(img, d):
    card(d, (140, 215), (W - 280, 540))
    center(d, 251, "同样的活，功耗", F_MID, TEXT)
    left, right = "31.4 W", "12.4 W"
    x0 = 300
    d.text((x0, 360), left, font=F_BIG, fill=DIM)
    d.text((x0 + text_w(d, left, F_BIG) + 60, 340), "→", font=F_BIG, fill=BORDER)
    d.text((x0 + text_w(d, left, F_BIG) + 210, 360), right, font=F_BIG, fill=GREEN)
    center(d, 510, "−60.5%", F_BIG, GREEN)
    center(d, 648, "CPU 占用率前后都是 10~12%：不是少干活", F_SUB, TEXT)


def seg_battery(img, d):
    card(d, (140, 215), (W - 280, 540))
    center(d, 251, "82 Wh 电池，估算续航", F_MID, TEXT)
    x0 = 400
    d.text((x0, 360), "2.6 h", font=F_BIG, fill=DIM)
    d.text((x0 + text_w(d, "2.6 h", F_BIG) + 60, 340), "→", font=F_BIG, fill=BORDER)
    d.text((x0 + text_w(d, "2.6 h", F_BIG) + 210, 360), "6.6 h", font=F_BIG, fill=GREEN)
    center(d, 510, "同一台机器、同一批负载、同样亮度", F_SUB, DIM)
    center(d, 648, "三回合配对：−47.8% / −62.2% / −68.1%", F_SUB, TEXT)


def seg_why(img, d):
    card(d, (140, 150), (W - 280, 210), PANEL)
    center(d, 190, "问题出在调度：后台的活被丢给大核", F_MID, TEXT)

    # 8 个大核 / 16 个小核示意
    y = 470
    d.text((200, y - 52), "P 核 × 8（性能核）", font=F_BODY, fill=DIM)
    for i in range(8):
        x = 200 + i * 78
        d.rounded_rectangle([x, y, x + 58, y + 58], radius=10, fill=(60, 45, 88), outline=(129, 140, 248), width=2)
    y2 = y + 140
    d.text((200, y2 - 52), "E 核 × 16（能效核）", font=F_BODY, fill=DIM)
    for i in range(16):
        x = 200 + i * 78
        d.rounded_rectangle([x, y2, x + 58, y2 + 58], radius=10, fill=(24, 64, 48), outline=GREEN, width=2)

    card(d, (300, 790), (W - 600, 110), PANEL2)
    center(d, 816, "移动端大核为单核性能把频率拉到顶：两颗就吃掉 30 W", F_SUB, AMBER)


def seg_what(img, d):
    card(d, (140, 170), (W - 280, 690))
    center(d, 196, "它做了四件事", F_MID, TEXT)
    rows = [
        ("1", "把后台进程的 CPU Set 限制到 E 核", GREEN),
        ("2", "打上效率模式标记（EcoQoS），让调度器别急着升频", GREEN),
        ("3", "留一个大核给系统：桌面合成与音频钉在上面", ACCENT),
        ("4", "复制一份电源方案，压低频率上限 / 睿频 / EPP", ACCENT),
    ]
    y = 300
    for num, label, col in rows:
        d.ellipse([190, y + 4, 236, y + 50], fill=col)
        nw = text_w(d, num, F_BODY)
        d.text((213 - nw // 2, y + 6), num, font=F_BODY, fill=(12, 14, 18))
        d.text((272, y + 4), label, font=F_BODY, fill=TEXT)
        y += 118
    center(d, 760, "前台窗口、游戏、视频不受压制", F_SUB, DIM)


def seg_modes(img, d):
    card(d, (140, 175), (W - 280, 700))
    center(d, 200, "四个方案实测（2 忙线程，提权）", F_MID, TEXT)
    data = [("原样", 31310, AMBER), ("轻度省电", 14262, DIM), ("均衡", 11349, ACCENT), ("极致省电", 10717, GREEN)]
    base_x, base_y, max_w = 330, 340, 1150
    for i, (name, mw, col) in enumerate(data):
        y = base_y + i * 118
        d.text((base_x - 220, y + 12), name, font=F_SUB, fill=TEXT)
        bar(d, base_x, y, max_w, 44, mw / 31310, col)
        d.text((base_x + max_w + 26, y + 10), f"{mw/1000:.1f} W", font=F_SUB, fill=col)
    center(d, 800, "均衡和极致只差 0.6 W —— 日常用均衡就够", F_SUB, DIM)


def seg_honest(img, d):
    card(d, (140, 175), (W - 280, 700))
    center(d, 200, "两句实话", F_MID, AMBER)

    d.text((220, 300), "① 空闲时没差别", font=F_SUB, fill=TEXT)
    d.text((220, 366), "11.09 W 对 11.10 W —— 大核本来就在低频，没得压", font=F_BODY, fill=DIM)

    d.text((220, 470), "② 关掉厂家省电模式，只省 15%", font=F_SUB, fill=TEXT)
    d.text((220, 536), "42.5 W → 36.2 W。大头在系统限频，两个叠着用才有效", font=F_BODY, fill=DIM)

    d.text((220, 640), "它的价值在「有后台活干」的时候，不在空转的时候", font=F_SUB, fill=GREEN)


def seg_download(img, d):
    card(d, (140, 175), (W - 280, 660))
    center(d, 205, "开源 MIT，零第三方依赖", F_MID, TEXT)
    url = "github.com/xiao-shan-6/EcoCore"
    f = F_BIG
    while text_w(d, url, f) > W - 480 and f.size > 40:
        f = font("msyhbd.ttc", f.size - 4)
    center(d, 320 + (108 - f.size) // 2, url, f, ACCENT)
    center(d, 470, "Release 页下 EcoCore-win-x64.zip —— 解压即用，不会被 SmartScreen 拦", F_SUB, TEXT)
    center(d, 540, "Win10 2004+ / Win11 x64，自带运行时，50 MB 单文件", F_SUB, DIM)
    center(d, 645, "进程绑核与效率模式不需要管理员；频率上限 / EPP 需要提权", F_BODY, AMBER)


SEGMENTS = [
    ("s1", seg_hook, "这台笔记本什么都没干，只是开了两个程序，功耗四十二瓦。", "2 个忙线程 · 电池供电 · 亮度 51%"),
    ("s2", seg_result, "我把它压到十二瓦，干的活一模一样。降幅百分之六十，CPU 占用率前后都是百分之十，一点没少。", "同一批负载、同一亮度，交替测量"),
    ("s3", seg_battery, "八十二瓦时的电池，估算续航从二点六小时变成六点六小时。", "82 Wh 电池 · 三回合配对"),
    ("s4", seg_why, "原因在调度。Windows 会把有点忙的后台进程丢给大核，而移动端的大核为了单核性能会把频率拉到顶，两颗就吃掉三十瓦。", "后台被丢给大核，大核冲高频"),
    ("s5", seg_what, "我做了四件事：把后台进程绑到小核，打上效率模式标记，留一个大核给系统，再压低频率上限。", "四件事：绑小核 / 效率模式 / 留大核 / 压上限"),
    ("s6", seg_modes, "四个方案实测，均衡和极致省电只差零点六瓦，日常用均衡就够。", "提权 · 2 忙线程 · 每阶段 75 秒"),
    ("s7", seg_honest, "两句实话：空闲时开不开都一样，十一瓦对十一瓦；关掉厂家的省电模式，它只能省百分之十五。", "空闲无差别；关了系统省电只省 15%"),
    ("s8", seg_download, "开源 MIT，链接在简介。下 zip 那个，解压即用。", "Win10 2004+ / Win11 x64 · 自带运行时"),
]


def main():
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "frames")
    os.makedirs(out, exist_ok=True)
    meta = []
    for i, (sid, fn, narration, caption) in enumerate(SEGMENTS):
        img, d = new_canvas(i, len(SEGMENTS))
        fn(img, d)
        subtitle_bar(img, d, caption)
        path = os.path.join(out, sid + ".png")
        img.save(path, "PNG")
        meta.append({"id": sid, "frame": path, "narration": narration, "caption": caption})
    with open(os.path.join(os.path.dirname(out), "segments.json"), "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)
    print(f"OK {len(meta)} frames -> {out}")


if __name__ == "__main__":
    sys.exit(main())
