"""Original, editable pixel artwork. Coordinates are authored here, no downloaded imagery.
Run with Python + Pillow. Unity owns all import metadata and sprite identifiers.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import math

OUT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Art'
OUT.mkdir(parents=True, exist_ok=True)
INK = '#14233c'
PAPER = '#edf8ff'
GOLD = '#ffce58'

def athlete(role, frame):
    im = Image.new('RGBA', (64, 64))
    d = ImageDraw.Draw(im)
    defense = role == 4
    blue = ['#268ef2', '#3176cf', '#386fe6', '#3d9cda', '#e65358'][role]
    light = ['#7cd9ff', '#8fbfff', '#9db9ff', '#88ecf1', '#ff9f84'][role]
    def box(xy, fill, width=2):
        d.rectangle(xy, fill=fill, outline=INK, width=width)
    def limb(points, color, width=6):
        d.line(points, fill=INK, width=width+4)
        d.line(points, fill=color, width=width)
    d.ellipse((12, 54, 51, 60), fill=(8, 23, 41, 65))
    if frame == 7:
        # Sideways recovery pose, visibly distinct from running and waiting.
        box((11, 41, 39, 50), blue)
        limb([(15, 47), (7, 51), (6, 47)], PAPER)
        limb([(20, 48), (30, 55), (39, 54)], PAPER)
        d.ellipse((34, 29, 55, 49), fill=blue, outline=INK, width=2)
        box((46, 38, 58, 45), PAPER)
        d.line((49, 36, 49, 46), fill=INK, width=2)
        return im
    bob = [0, -1, 0, 1, 0, -1, -2][frame]
    y = 30 + bob
    stride = [(-6, 6), (0, 0), (6, -6), (1, -1), (0, 0), (-3, 2), (3, -2)][frame]
    limb([(27, y+13), (25+stride[0], 49), (23+stride[0], 54)], PAPER)
    limb([(35, y+13), (38+stride[1], 49), (40+stride[1], 54)], '#bccfe5')
    box((18+stride[0], 53, 29+stride[0], 57), INK, 1)
    box((36+stride[1], 53, 47+stride[1], 57), INK, 1)
    shoulder = 5 if role == 1 else 2
    box((20-shoulder, y-2, 41+shoulder, y+8), blue)
    box((23, y+3, 39, y+17), blue)
    d.rectangle((24, y+13, 38, y+15), fill=PAPER)
    # Jersey numerals are pixel glyphs, also different silhouette markers on helmets.
    numbers = ['21', '70', '12', '88', '55']
    d.text((25, y+2), numbers[role], fill=PAPER, stroke_width=0)
    if frame in (5, 6):
        if role == 2:
            limb([(39, y), (45, y-10), (39 if frame==5 else 54, y-18)], light)
            if frame == 5:
                d.ellipse((34, y-23, 45, y-15), fill='#b96c42', outline=INK, width=2)
        elif role in (1, 4):
            limb([(40, y+2), (48, y), (54, y-5)], light)
            limb([(24, y+4), (38, y+8), (51, y+3)], light)
        elif role == 3:
            limb([(40, y+2), (47, y-8), (49, y-16)], light)
            limb([(24, y+1), (30, y-9), (42, y-16)], light)
        else:
            limb([(40, y+1), (46, y+9), (39, y+10)], light)
            d.ellipse((37, y+3, 50, y+11), fill='#b96c42', outline=INK, width=2)
            d.line((41, y+5, 46, y+8), fill=PAPER, width=1)
    else:
        swing = stride[1]//2
        limb([(20, y+2), (17, y+8+swing), (22, y+12+swing)], light)
        limb([(41, y+1), (46, y+7-swing), (41, y+11-swing)], light)
    # Helmet: rounded crown, dark facemask, visible face and a blue/red chin guard.
    d.rounded_rectangle((21, 8+bob, 45, 31+bob), radius=8, fill=blue, outline=INK, width=2)
    d.rectangle((37, 17+bob, 45, 27+bob), fill='#f2be8c')
    d.rectangle((41, 19+bob, 44, 21+bob), fill=INK)
    d.line((43, 17+bob, 50, 21+bob, 50, 28+bob, 39, 28+bob), fill=INK, width=2)
    d.line((45, 24+bob, 50, 24+bob), fill=INK, width=2)
    d.rectangle((25, 11+bob, 28, 24+bob), fill=light)
    if role == 0:
        d.polygon([(30,15+bob),(37,15+bob),(32,20+bob),(36,20+bob),(29,26+bob),(31,20+bob),(28,20+bob)], fill=PAPER)
    elif role == 1:
        d.rectangle((29, 7+bob, 35, 12+bob), fill=PAPER, outline=INK, width=1)
        d.rectangle((17, y-1, 21, y+4), fill=PAPER)
    elif role == 2:
        d.rectangle((30, 14+bob, 36, 20+bob), fill=PAPER)
        d.rectangle((32, 16+bob, 34, 18+bob), fill=blue)
        d.rectangle((35, 20+bob, 38, 23+bob), fill=PAPER)
    elif role == 3:
        d.polygon([(30,14+bob),(37,17+bob),(30,22+bob),(32,18+bob)], fill=PAPER)
    else:
        d.polygon([(30,14+bob),(37,14+bob),(35,23+bob),(32,25+bob),(29,22+bob)], fill=PAPER)
    return im

names = ['RB', 'OL', 'QB', 'WR', 'Defense']
contact = Image.new('RGBA', (512, 320), '#20334c')
for role, name in enumerate(names):
    sheet = Image.new('RGBA', (512,64))
    for frame in range(8):
        sheet.alpha_composite(athlete(role,frame), (frame*64,0))
    sheet.save(OUT / f'{name}.png')
    if role in (0,3):
        alpha=sheet.getchannel('A')
        edge=alpha.filter(ImageFilter.MaxFilter(5))
        outlined=Image.new('RGBA',sheet.size,GOLD);outlined.putalpha(edge)
        outlined.alpha_composite(sheet);outlined.save(OUT/f'{name}Holding.png')
    contact.alpha_composite(sheet, (0, role*64))

balls = Image.new('RGBA', (256,64))
for f, angle in enumerate((0,30,60,90)):
    ball=Image.new('RGBA',(64,64)); d=ImageDraw.Draw(ball)
    d.ellipse((16,24,48,40),fill='#ac573a',outline=INK,width=2)
    d.arc((19,25,45,38),180,330,fill='#e7a366',width=2)
    d.line((25,31,40,31),fill=PAPER,width=2)
    for x in (28,32,36):d.line((x,28,x,34),fill=PAPER,width=1)
    balls.alpha_composite(ball.rotate(angle,resample=Image.Resampling.NEAREST),(f*64,0))
balls.save(OUT/'Ball.png')

icon_names=['RB','OL','QB','WR','Supply','Reward','Coin','TD','League','Achievement','Settings','Cheer','Save','Back']
icons=Image.new('RGBA',(896,64))
for k,name in enumerate(icon_names):
    im=Image.new('RGBA',(64,64));d=ImageDraw.Draw(im)
    line=lambda points,fill=PAPER,w=4:d.line(points,fill=fill,width=w,joint='curve')
    if k<4:
        im.alpha_composite(athlete(k,4).crop((14,5,53,37)).resize((54,44),Image.Resampling.NEAREST),(5,10))
    elif k==4:
        d.rounded_rectangle((10,30,54,53),radius=4,fill='#347aab',outline=PAPER,width=3)
        d.ellipse((20,11,44,31),fill='#b96c42',outline=GOLD,width=3);line([(26,21),(38,21)])
    elif k in (5,6):
        d.ellipse((10,9,54,55),fill=GOLD,outline=INK,width=3)
        d.ellipse((16,15,48,49),outline='#b57926',width=2)
        line([(37,20),(26,20),(24,27),(38,36),(36,43),(25,43)],INK,3)
        line([(32,16),(32,48)],INK,2)
        if k==5:line([(44,13),(44,26),(57,26)],PAPER,4)
    elif k==7:
        line([(10,13),(10,29),(54,29),(54,13)],GOLD,5);line([(32,29),(32,55)],PAPER,5)
        d.ellipse((24,3,40,17),fill='#b96c42',outline=PAPER,width=2)
    elif k in (8,9):
        d.polygon([(19,13),(45,13),(42,36),(32,43),(22,36)],fill=GOLD,outline=INK)
        line([(19,17),(11,17),(11,28),(23,31)],GOLD,4);line([(45,17),(53,17),(53,28),(41,31)],GOLD,4)
        line([(32,43),(32,51),(22,51),(42,51)],PAPER,4)
        if k==9:d.polygon([(32,17),(35,24),(42,25),(37,30),(38,37),(32,33),(26,37),(27,30),(22,25),(29,24)],fill=PAPER)
    elif k==10:
        for a in range(8):
            x,y=32+22*math.cos(a*math.pi/4),32+22*math.sin(a*math.pi/4)
            line([(32,32),(x,y)],PAPER,9)
        d.ellipse((15,15,49,49),fill=PAPER);d.ellipse((24,24,40,40),fill=INK)
    elif k==11:
        d.polygon([(12,26),(42,12),(42,49),(12,38)],fill=GOLD,outline=INK)
        line([(20,38),(25,53),(32,53),(28,38)],PAPER,4)
        line([(49,22),(57,16)],PAPER,3);line([(50,31),(60,31)],PAPER,3);line([(49,40),(57,46)],PAPER,3)
    elif k==12:
        d.rounded_rectangle((12,10,52,54),radius=3,fill='#6fb9e6',outline=PAPER,width=3)
        d.rectangle((21,10,43,25),fill=INK);d.rectangle((22,36,43,53),fill=PAPER);d.rectangle((36,13,39,22),fill=PAPER)
    else:
        line([(31,15),(14,32),(31,49)],PAPER,5);line([(15,32),(51,32)],PAPER,5)
    icons.alpha_composite(im,(k*64,0))
icons.save(OUT/'Icons.png')

effects=Image.new('RGBA',(320,64))
for k in range(5):
    d=ImageDraw.Draw(effects)
    ox=k*64
    color=[GOLD,'#a4e9ff','#ffac8b','#83f5df','#e6b0ff'][k]
    if k in (0,3,4):
        for i in range(8):
            a=i*math.pi/4;r=22 if i%2 else 26
            x,y=ox+32+math.cos(a)*r,32+math.sin(a)*r
            d.line((ox+32+math.cos(a)*15,32+math.sin(a)*15,x,y),fill=color,width=3)
        d.ellipse((ox+23,23,ox+41,41),outline=color,width=3)
    else:
        d.polygon([(ox+31,7),(ox+37,24),(ox+55,18),(ox+45,33),(ox+57,43),(ox+37,43),(ox+32,58),(ox+26,42),(ox+8,47),(ox+19,32),(ox+8,19),(ox+26,24)],fill=color,outline=INK)
effects.save(OUT/'Effects.png')

# Shared painted stadium geometry. League differences are explicit crowd, flag and palette changes.
palettes=[('#142e4d','#287e69','#66cad1'),('#223a53','#36745a','#a1d274'),('#3c3158','#326f64','#cb93d9'),('#553a35','#56784b','#efa65c'),('#273c64','#2b677d','#79b8fa'),('#51432d','#557e59','#f4d26d'),('#3d234c','#526476','#ed9fbb'),('#16273e','#27796e','#ffe58a')]
for league,(sky,turf,flag) in enumerate(palettes,1):
    im=Image.new('RGB',(960,540),sky);d=ImageDraw.Draw(im)
    for row in range(3):
        yy=8+row*15;d.rectangle((0,yy+8,959,yy+12),fill='#34435a')
        for col in range(63):
            xx=col*16+((row%2)*8)
            crowd=[flag,'#d4e0e8','#6483ad',sky][(col*7+row*3+league)%4]
            d.rectangle((xx,yy,xx+5,yy+6),fill=crowd)
    for x in (36,240,720,924):
        d.line((x,4,x,51),fill='#b0c7d3',width=2);d.polygon([(x+1,5),(x+29,10),(x+1,20)],fill=flag)
    d.rectangle((0,52,959,539),fill=turf)
    d.rectangle((0,52,46,539),fill='#244d60');d.rectangle((913,52,959,539),fill=flag)
    for lane in range(3):
        y0=53+lane*162
        if lane%2==0:d.rectangle((47,y0,912,y0+161),fill=tuple(int(turf[i:i+2],16)+5 for i in (1,3,5)))
        d.line((47,y0,913,y0),fill='#a7d4bf',width=2)
    d.rectangle((46,52,913,539),outline='#edf8ee',width=3)
    for yard in range(1,10):
        x=46+yard*86.7;d.line((x,53,x,539),fill='#b3d9c4',width=2)
        for y in (80,499):d.text((x-5,y),str(min(yard,10-yard)*10),fill='#e4f1d8',stroke_width=0)
        for y in (166,214,328,376):d.line((x-5,y,x+5,y),fill='#d1ead4',width=2)
    d.line((930,230,950,230,950,190),fill='#735a26',width=4)
    im.save(OUT/f'Field{league}.png')

contact.save(OUT.parents[2]/'Evidence/art-character-overview.png')
print(f'Authored {len(list(OUT.glob("*.png")))} original art files in {OUT}')
