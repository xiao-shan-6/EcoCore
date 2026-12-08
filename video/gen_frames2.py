# -*- coding: utf-8 -*-
"""EcoCore 宣传片 v2 —— 面向「工科大学生 + 游戏本 + 上课耗电快」。

v1 的问题：太平铺直叙、没有焦虑钩子、信息密度低。v2 改成：
快切（每屏一个信息点，3~7 秒）、大字号、痛点先行、结论硬砸。
每屏只有一句话和一个视觉主体，其余全部砍掉。
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

W, H = 1920, 1080
BG = (12, 13, 17)
INK = (240, 243, 248)
DIM = (128, 138, 155)
LINE = (38, 43, 54)
ACCENT = (56, 189, 248)
GREEN = (74, 222, 128)
AMBER = (251, 146, 60)
RED = (239, 68, 68)
PURPLE = (129, 140, 248)

FD = r"C:\Windows\Fonts"


def f(name, size):
    return ImageFont.truetype(os.path.join(FD, name), size)


def font_bold(size):
    return f("msyhbd.ttc", size)


def font_reg(size):
    return f("msyh.ttc", size)


def tw(d, s, ft):
    b = d.textbbox((0, 0), s, font=ft)
    return b[2] - b[0]


def center(d, y, s, ft, fill):
    d.text(((W - tw(d, s, ft)) // 2, y), s, font=ft, fill=fill)


def clamp_font(d, s, size, maxw, bold=True):
    ft = font_bold(size) if bold else font_reg(size)
    while tw(d, s, ft) > maxw and size > 24:
        size -= 4
        ft = font_bold(size) if bold else font_reg(size)
    return ft


def canvas(idx, total):
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    # 左侧竖线：每屏的"节拍锚点"
    d.rectangle([0, 0, 8, H], fill=ACCENT)
    # 品牌
    d.text((72, 46), "EcoCore", font=font_bold(30), fill=DIM)
    # 右下角进度：细线，随进度增长
    y = H - 26
    d.rectangle([72, y, W - 72, y + 4], fill=LINE)
    ratio = (idx + 1) / total
    d.rectangle([72, y, 72 + int((W - 144) * ratio), y + 4], fill=ACCENT)
    return img, d


def kicker(d, text, color=DIM, y=150):
    """小标签行：给每个信息点一个分类，方便观众跟节奏。"""
    d.text((72, y), text, font=font_bold(34), fill=color)


# ───────────────────────── 分镜 ─────────────────────────

def c_hook(img, d):
    kicker(d, "上午 · 第二节课", DIM)
    center(d, 250, "你的游戏本", font_bold(96), INK)
    center(d, 380, "还剩 34%", font_bold(230), AMBER)
    center(d, 700, "插座在哪？", font_bold(76), INK)
    # 电量条
    x0, y0, w, h = 360, 830, 1200, 34
    d.rounded_rectangle([x0, y0, x0 + w, y0 + h], radius=17, fill=(30, 34, 42))
    d.rounded_rectangle([x0, y0, x0 + int(w * 0.34), y0 + h], radius=17, fill=AMBER)


def c_contrast(img, d):
    kicker(d, "同一个教室", DIM)
    center(d, 230, "同学：轻薄本 78%", font_bold(78), GREEN)
    center(d, 360, "你：游戏本 34%", font_bold(78), AMBER)
    center(d, 560, "他一天不用充电", font_bold(64), INK)
    center(d, 660, "你三节课就要找插座", font_bold(64), AMBER)
    center(d, 800, "差的不是电池，是电被烧掉了", font_bold(52), DIM)


def c_course(img, d):
    kicker(d, "工科生的课表长这样", DIM)
    chips = ["MATLAB", "SolidWorks", "VS Code", "Chrome ×20", "微信 / 钉钉", "PPT 录屏"]
    x, y = 200, 280
    ft = font_bold(58)
    for i, c in enumerate(chips):
        w = tw(d, c, ft) + 80
        col = 2 if i % 2 == 0 else 0
        bx = 200 + (i % 2) * 780
        by = 280 + (i // 2) * 150
        d.rounded_rectangle([bx, by, bx + 700, by + 110], radius=18, fill=(24, 27, 35), outline=LINE, width=2)
        d.text((bx + 40, by + 22), c, font=ft, fill=INK if col == 0 else (200, 210, 225))
    center(d, 780, "这些程序 CPU 只用了一点点 —— 但它们在「半忙」", font_reg(46), DIM)


def c_mechanism(img, d):
    """不写死核数：Intel 与 AMD 都画成「性能核 / 能效核」两组，只标数量因型号而异。"""
    kicker(d, "问题不在活多，在谁来干", DIM)

    y = 280
    d.text((200, y - 58), "性能核 —— Intel P 核 / AMD Zen4·Zen5 大核", font=font_bold(42), fill=AMBER)
    for i in range(5):
        x = 200 + i * 84
        d.rounded_rectangle([x, y, x + 64, y + 64], radius=12, fill=(70, 40, 32), outline=AMBER, width=3)
    d.text((200 + 5 * 84 + 6, y + 4), "…", font=font_bold(52), fill=AMBER)
    d.text((200 + 5 * 84 + 60, y + 10), "← 后台的活被丢在这里", font=font_bold(38), fill=AMBER)

    y2 = y + 180
    d.text((200, y2 - 58), "能效核 —— Intel E 核 / AMD Zen4c·Zen5c", font=font_bold(42), fill=GREEN)
    for i in range(8):
        x = 200 + i * 84
        d.rounded_rectangle([x, y2, x + 64, y2 + 64], radius=12, fill=(22, 56, 42), outline=GREEN, width=3)
    d.text((200 + 8 * 84 + 6, y2 + 4), "…", font=font_bold(52), fill=GREEN)
    d.text((200 + 8 * 84 + 60, y2 + 10), "← 这些核几乎在闲着", font=font_bold(38), fill=GREEN)

    center(d, 620, "画的是示意 —— 具体几个核，看你的 CPU，工具自己认", font_reg(38), DIM)
    center(d, 760, "性能核为单核性能把频率拉到顶：两颗就烧 30 W", font_bold(56), AMBER)


def c_compat(img, d):
    kicker(d, "你的机器算哪一类", ACCENT, 150)
    rows = [
        ("Intel", "12 代以后 / Core Ultra", "有能效核 → 绑核生效", "P 核 + E 核，两套微架构", (129, 140, 248)),
        ("AMD", "Ryzen AI 300（Zen5 + Zen5c）", "有能效核 → 绑核生效", "同架构紧凑核，如 AI 9 HX 370", (251, 146, 60)),
        ("AMD", "HX / HS 游戏本（7945HX、9955HX、8845HS…）", "全是大核 → 只压频率", "没有能效核，绑核无从下手", (239, 68, 68)),
    ]
    y = 215
    for name, gen, verdict, note, linec in rows:
        d.rounded_rectangle([150, y, 1770, y + 155], radius=18, fill=(22, 25, 32), outline=LINE, width=2)
        d.rectangle([150, y, 158, y + 155], fill=linec)
        d.text((192, y + 26), name, font=font_bold(48), fill=linec)
        d.text((192, y + 92), gen, font=font_reg(32), fill=DIM)
        d.text((1010, y + 30), verdict, font=font_bold(44), fill=INK)
        d.text((1010, y + 92), note, font=font_reg(30), fill=DIM)
        y += 172

    center(d, 780, "没有能效核 ≠ 没用：压频率上限 / 睿频 / EPP 一样省，只是省得少", font_bold(44), AMBER)
    center(d, 860, "有没有能效核，它自己读系统上报的等级判断 —— 不猜型号", font_reg(38), DIM)


def c_twist(img, d):
    kicker(d, "所以", DIM)
    center(d, 330, "你不是电量不够", font_bold(104), INK)
    center(d, 470, "是电被烧掉了", font_bold(150), RED)
    center(d, 720, "同样的作业，别人用 12 W，你用 31 W", font_reg(52), DIM)


def c_what(img, d):
    kicker(d, "解法：把后台赶到小核", DIM)
    rows = [
        ("把后台进程绑到能效核", GREEN),
        ("打上效率模式标记，别急着升频", GREEN),
        ("留一个大核给系统：桌面与音频", ACCENT),
        ("压低频率上限 / 睿频 / EPP", ACCENT),
    ]
    y = 280
    for i, (t, col) in enumerate(rows):
        d.rounded_rectangle([200, y, 1720, y + 118], radius=16, fill=(22, 25, 32), outline=LINE, width=2)
        d.rectangle([200, y, 208, y + 118], fill=col)
        d.text((250, y + 32), t, font=font_bold(52), fill=INK)
        y += 140
    center(d, 860, "前台窗口、IDE、编译、视频 都不压制", font_reg(46), DIM)


def c_result(img, d):
    kicker(d, "实测（这台机器，2 个后台线程）", DIM)
    d.text((260, 300), "31.4 W", font=font_bold(150), fill=DIM)
    d.text((900, 262), "→", font=font_bold(150), fill=LINE)
    d.text((1140, 300), "12.4 W", font=font_bold(150), fill=GREEN)
    center(d, 520, "−60.5%", font_bold(210), GREEN)
    center(d, 790, "CPU 占用率还是 10~12% —— 活一点没少干", font_reg(48), DIM)


def c_battery(img, d):
    kicker(d, "82 Wh 电池，估算续航", DIM)
    d.text((300, 290), "2.6 h", font=font_bold(160), fill=DIM)
    d.text((900, 252), "→", font=font_bold(160), fill=LINE)
    d.text((1140, 290), "6.6 h", font=font_bold(160), fill=GREEN)
    center(d, 540, "三节课 → 一整天", font_bold(120), INK)
    center(d, 720, "带出去不用再找插座", font_reg(56), DIM)


def c_honest(img, d):
    kicker(d, "两句实话，先说明白", AMBER, 150)
    d.text((200, 280), "①  空闲时几乎没差别", font=font_bold(60), fill=INK)
    d.text((200, 360), "11.09 W 对 11.10 W —— 大核本来就在低频", font=font_reg(46), fill=DIM)
    d.text((200, 500), "②  别关厂家自带的省电模式", font=font_bold(60), fill=INK)
    d.text((200, 580), "关掉之后收益从 −60% 掉到 −15%", font=font_reg(46), fill=DIM)
    center(d, 740, "它的价值在「有后台活干」的时候，而上课就是这样", font_bold(52), GREEN)


def c_rec_who(img, d):
    kicker(d, "谁该装它", ACCENT, 150)
    rows = [
        ("带游戏本去上课", "四节课下来，电池撑不到最后一节"),
        ("在图书馆抢插座", "插座永远在别人的桌子底下"),
        ("每天背充电器出门", "两斤的砖，配一块更重的砖"),
    ]
    y = 250
    for i, (t, sub) in enumerate(rows):
        d.rounded_rectangle([200, y, 1720, y + 170], radius=18, fill=(22, 25, 32), outline=LINE, width=2)
        d.ellipse([250, y + 52, 300, y + 102], fill=GREEN)
        # 手绘对勾，避免字体缺字形变成方块
        d.line([(262, y + 78), (273, y + 89)], fill=(10, 14, 18), width=7)
        d.line([(273, y + 89), (291, y + 65)], fill=(10, 14, 18), width=7)
        d.text((340, y + 30), t, font=font_bold(58), fill=INK)
        d.text((340, y + 104), sub, font=font_reg(40), fill=DIM)
        y += 196
    center(d, 860, "对上一条，就值得花三分钟装", font_bold(52), GREEN)


def c_rec_why(img, d):
    kicker(d, "为什么推荐它", GREEN, 150)
    rows = [
        ("开源免费", "MIT 协议，无广告、无会员、不弹窗"),
        ("解压即用", "不用装运行时，不用注册账号"),
        ("只管后台", "前台游戏、IDE、视频都不压"),
        ("一键还原", "退出或关机，自动切回原电源方案"),
    ]
    y = 240
    for i, (t, sub) in enumerate(rows):
        col = GREEN if i % 2 == 0 else ACCENT
        d.rounded_rectangle([200, y, 1720, y + 150], radius=16, fill=(22, 25, 32), outline=LINE, width=2)
        d.rectangle([200, y, 208, y + 150], fill=col)
        d.text((250, y + 22), t, font=font_bold(54), fill=col)
        d.text((250, y + 90), sub, font=font_reg(40), fill=DIM)
        y += 172
    center(d, 960, "实测 −60%，不是文案", font_bold(46), DIM)


def c_cta(img, d):
    kicker(d, "开源 · MIT · 零第三方依赖", DIM)
    u = "github.com/xiao-shan-6/EcoCore"
    ft = clamp_font(d, u, 96, W - 400)
    center(d, 300, u, ft, ACCENT)
    center(d, 470, "Release 页下 EcoCore-win-x64.zip", font_bold(56), INK)
    center(d, 560, "解压即用，不会被 SmartScreen 拦", font_reg(48), DIM)
    center(d, 700, "Win10 2004+ / Win11 x64 · 自带运行时 · 50 MB", font_reg(44), DIM)
    center(d, 810, "不要钱，也不用注册", font_bold(56), GREEN)


# id, 绘制函数, 旁白(edge-tts), 字幕
SEG = [
    ("c1", c_hook, "上午第二节课，你的游戏本，还剩百分之三十四。", "第二节课 · 还剩 34%"),
    ("c2", c_contrast, "同学的轻薄本还剩七十八。他一天不用充，你三节课就找插座。", "同学 78%，你 34%"),
    ("c3", c_course, "工科生的课表：MATLAB、SolidWorks、二十个浏览器标签，全都在跑。", "这些程序什么都只干一点"),
    ("c4", c_mechanism, "这点活，Windows 丢给性能核。性能核一冲频，两颗就三十瓦。", "后台被丢给性能核，冲高频=烧电"),
    ("c5", c_twist, "所以你不是电量不够，是电被烧掉了。", "电被烧掉了"),
    ("c6", c_what, "把后台压到能效核，留一个性能核给系统。", "四件事，把电抢回来"),
    ("c7", c_compat, "它认的不是型号，是有没有能效核。Intel 十二代以后有，AMD 的 Ryzen AI 三百有；但 AMD 那些 HX 游戏本是全大核，没有能效核，只能压频率，省得没这么多。", "有没有能效核，决定省多少"),
    ("c8", c_result, "同样的活，三十一点四瓦，变成十二点四瓦。", "31.4 W → 12.4 W"),
    ("c9", c_battery, "八十二瓦时电池：续航从两点六小时，变成六点六小时。", "2.6 h → 6.6 h"),
    ("c10", c_honest, "两句实话：空闲时没差别；别关掉厂家的省电模式。", "空闲无差别 · 别关系统省电"),
    ("c11", c_rec_who, "带游戏本上课、抢不到插座、天天背充电器——对上一条，就装。", "带游戏本上课的人，值得装"),
    ("c12", c_rec_why, "为什么推荐：开源免费，解压即用，只管后台，一键还原。", "开源免费 · 解压即用 · 一键还原"),
    ("c13", c_cta, "开源免费，GitHub 搜 EcoCore。", "github.com/xiao-shan-6/EcoCore"),
]


def main():
    base = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(base, "frames2")
    os.makedirs(out, exist_ok=True)
    meta = []
    for i, (sid, fn, narration, caption) in enumerate(SEG):
        img, d = canvas(i, len(SEG))
        fn(img, d)
        p = os.path.join(out, sid + ".png")
        img.save(p, "PNG")
        meta.append({"id": sid, "frame": p, "narration": narration, "caption": caption})
    with open(os.path.join(base, "segments2.json"), "w", encoding="utf-8") as fh:
        json.dump(meta, fh, ensure_ascii=False, indent=2)
    print(f"OK {len(meta)} frames -> {out}")


if __name__ == "__main__":
    sys.exit(main())
