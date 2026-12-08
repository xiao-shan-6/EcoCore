# -*- coding: utf-8 -*-
"""16:9 横版封面（1920x1080），B 站投稿封面用。左文右数。"""
import os
from PIL import Image, ImageDraw, ImageFont, ImageFilter

W, H = 1920, 1080
FD = r"C:\Windows\Fonts"
INK=(245,248,252); DIM=(139,149,165); FAINT=(74,82,96)
ACCENT=(56,189,248); GREEN=(74,222,128); AMBER=(251,146,60); RED=(248,88,78)
BG0=(8,9,12); BG1=(18,20,26)

def fb(n): return ImageFont.truetype(os.path.join(FD,"msyhbd.ttc"), n)
def fr(n): return ImageFont.truetype(os.path.join(FD,"msyh.ttc"), n)
def tw(d,s,f):
    b=d.textbbox((0,0),s,font=f); return b[2]-b[0]

img = Image.new("RGB",(W,H),BG0)
d = ImageDraw.Draw(img)
for y in range(H):
    t=y/H
    d.line([(0,y),(W,y)], fill=tuple(int(BG0[i]+(BG1[i]-BG0[i])*(t**1.6)) for i in range(3)))
glow = Image.new("RGB",(W,H),(0,0,0)); gd=ImageDraw.Draw(glow)
gd.ellipse([W-620,-320,W+320,480], fill=(126,54,18))
gd.ellipse([-420,H-460,420,H+240], fill=(10,44,60))
img = Image.blend(img, Image.blend(img, glow.filter(ImageFilter.GaussianBlur(140)),0.55), 0.75)
d = ImageDraw.Draw(img)

# 顶栏
d.text((96,66),"EcoCore",font=fb(34),fill=DIM)
d.rectangle([96,112,96+tw(d,"EcoCore",fb(34)),118],fill=ACCENT)
tag="实测 · 单机数据"; tf=fb(28)
d.rounded_rectangle([W-96-tw(d,tag,tf)-32,62,W-96,116],radius=27,outline=(70,78,92),width=2)
d.text((W-96-tw(d,tag,tf)-16,72),tag,font=tf,fill=DIM)

# 左：标题
d.text((96,210),"你的游戏本",font=fb(96),fill=INK)
d.text((96,330),"一半的电",font=fb(96),fill=INK)
d.text((96,452),"是白烧的",font=fb(190),fill=RED)
d.text((100,730),"同样的活，CPU 占用还是 10~12%",font=fr(36),fill=DIM)

# 右：数字
nf,uf=fb(108),fb(64)
xa=1000
d.text((xa,300),"31.4",font=nf,fill=(126,134,148))
d.text((xa+tw(d,"31.4",nf)+6,338),"W",font=uf,fill=(126,134,148))
arw = fb(72)
ax = xa + tw(d,"31.4",nf) + 6 + tw(d,"W",uf) + 46
d.text((ax,326),"→",font=arw,fill=FAINT)
xb=ax+tw(d,"→",arw)+46
d.text((xb,300),"12.4",font=nf,fill=GREEN)
d.text((xb+tw(d,"12.4",nf)+6,338),"W",font=uf,fill=GREEN)

d.text((xa,470),"−60.5%",font=fb(200),fill=GREEN)
d.text((xa+6,760),"续航 2.6 小时 → 6.6 小时",font=fb(50),fill=AMBER)

# 核格子
cw,gap=46,9; gx=xa; gy=852
for i in range(10):
    x=gx+i*(cw+gap)
    d.rounded_rectangle([x,gy,x+cw,gy+cw],radius=8,fill=(84,40,26),outline=AMBER,width=3)
d.text((gx+10*(cw+gap)+6,gy+4),"大核冲高频",font=fb(28),fill=AMBER)
gy2=gy+70
for i in range(14):
    x=gx+i*(cw+gap)
    d.rounded_rectangle([x,gy2,x+cw,gy2+cw],radius=8,fill=(20,44,34),outline=(52,120,88),width=2)
d.text((gx+2,gy2+cw+10),"小核闲着",font=fb(26),fill=(74,160,116))

img.save(r"C:\deepseek\笔记本电源优化\docs\cover-wide.png", quality=95)
print("OK wide", img.size)