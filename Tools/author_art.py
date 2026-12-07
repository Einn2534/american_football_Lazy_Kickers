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

# A leather body, highlight, laces and underside at the same pixel scale as the glove.
TUCKED_BALL = (
    '     ####  ',
    '   ##hhbb# ',
    '  #bbwwbbb#',
    ' #bbwbwbbb#',
    '#bbbbbbbb# ',
    '#bddddd##  ',
    ' ######    ',
)
LEATHER = {'#': '#452d25', 'h': '#e4a166', 'b': '#b76a41', 'd': '#86432e', 'w': PAPER}

def athlete(role, frame, holding=False):
    # Original 32px block silhouettes enlarged with nearest-neighbour sampling.
    # Football helmets, pads, jersey numbers and role marks are drawn from coordinates.
    im = Image.new('RGBA', (32, 32)); d = ImageDraw.Draw(im)
    blue = ['#268bd4', '#2463a7', '#4759be', '#199bb4', '#c54943'][role]
    light = ['#8cdbf6', '#91b8d4', '#c0bbff', '#93f0e1', '#ffb37b'][role]
    dark = '#192323'; white = '#f4edd6'
    d.ellipse((6,27,27,30), fill=(8,22,10,110))
    if frame == 7:
        d.rectangle((7,22,24,27), fill=dark);d.rectangle((8,23,23,25),fill=blue)
        d.rectangle((4,26,14,28),fill=white);d.rectangle((3,27,7,29),fill=dark)
        d.rectangle((21,16,29,24),fill=dark);d.rectangle((22,17,28,22),fill=blue)
        d.rectangle((27,20,31,24),fill=white)
        return im.resize((64,64),Image.Resampling.NEAREST)
    bob=[0,-1,0,1,0,-1,-1][frame]; y=17+bob
    stride=[(-2,2),(0,0),(2,-2),(0,0),(0,0),(-1,1),(1,-1)][frame]
    for x,delta in [(12,stride[0]),(20,stride[1])]:
        d.rectangle((x-2+delta,y+6,x+1+delta,28),fill=dark)
        d.rectangle((x-1+delta,y+7,x+delta,26),fill=white)
        d.rectangle((x-3+delta,28,x+2+delta,29),fill=dark)
    shoulder=3 if role==1 else 0
    d.rectangle((8-shoulder,y,24+shoulder,y+5),fill=dark)
    d.rectangle((9-shoulder,y+1,23+shoulder,y+4),fill=blue)
    d.rectangle((11,y+3,22,y+9),fill=dark);d.rectangle((12,y+3,21,y+7),fill=blue)
    d.rectangle((12,y+8,21,y+8),fill=white)
    # Five different jersey glyphs, readable at the intended game scale.
    glyphs=[[(14,0),(15,0),(15,1),(14,2),(14,3),(15,3)],[(14,0),(15,0),(15,1),(14,2),(14,3)],[(14,0),(14,1),(14,2),(14,3)],[(14,0),(15,0),(14,1),(15,1),(14,2),(15,2),(14,3),(15,3)],[(14,0),(15,0),(14,1),(15,2),(14,3),(15,3)]]
    for x,yy in glyphs[role]:d.point((x,y+2+yy),fill=white);d.point((x+4,y+2+yy),fill=white)
    if holding:
        # The near arm wraps under the ball. Keep the far arm swinging with the stride.
        d.rectangle((7,y+3,10,y+7+stride[0]//2),fill=dark)
        d.rectangle((8,y+3,9,y+6+stride[0]//2),fill=light)
    elif frame in (5,6):
        if role==2:
            d.line((23,y+2,27,y-3,24 if frame==5 else 30,y-6),fill=dark,width=4)
            d.line((23,y+2,27,y-3,24 if frame==5 else 30,y-6),fill=light,width=2)
        elif role in (1,4):
            d.rectangle((23,y+1,30,y+4),fill=dark);d.rectangle((24,y+2,30,y+3),fill=light)
        else:
            d.line((9,y+2,6,y-3,8,y-6),fill=dark,width=4);d.line((9,y+2,6,y-3,8,y-6),fill=light,width=2)
            d.line((23,y+2,27,y-4,26,y-7),fill=dark,width=4);d.line((23,y+2,27,y-4,26,y-7),fill=light,width=2)
    else:
        d.rectangle((7,y+3,10,y+7+stride[0]//2),fill=dark);d.rectangle((8,y+3,9,y+6+stride[0]//2),fill=light)
        d.rectangle((23,y+2,26,y+6-stride[0]//2),fill=dark);d.rectangle((24,y+3,25,y+5-stride[0]//2),fill=light)
    # Oversized stepped helmet with a clearly visible eye and metal facemask.
    d.polygon([(9,3+bob),(23,3+bob),(27,7+bob),(27,16+bob),(23,19+bob),(10,18+bob),(6,14+bob),(6,7+bob)],fill=dark)
    d.polygon([(10,4+bob),(22,4+bob),(25,7+bob),(25,14+bob),(21,17+bob),(10,16+bob),(8,13+bob),(8,8+bob)],fill=blue)
    d.rectangle((11,5+bob,21,6+bob),fill=light);d.rectangle((9,7+bob,10,11+bob),fill=light)
    d.rectangle((21,9+bob,27,15+bob),fill='#eab785');d.rectangle((24,10+bob,26,12+bob),fill=dark)
    d.line((26,8+bob,29,10+bob,29,17+bob,22,17+bob),fill=dark,width=2)
    d.line((25,15+bob,30,15+bob),fill=white,width=1)
    if role==0:d.polygon([(15,8+bob),(20,8+bob),(17,11+bob),(20,11+bob),(14,15+bob),(16,11+bob),(13,11+bob)],fill=white)
    elif role==1:
        d.rectangle((13,8+bob,20,13+bob),outline=white,width=2);d.rectangle((5,y+1,8,y+3),fill=white)
    elif role==2:
        d.ellipse((13,8+bob,20,14+bob),outline=white,width=2);d.rectangle((18,13+bob,21,15+bob),fill=white)
    elif role==3:d.polygon([(13,8+bob),(20,11+bob),(13,15+bob),(15,11+bob)],fill=white)
    else:d.polygon([(13,8+bob),(21,8+bob),(19,14+bob),(16,16+bob),(13,13+bob)],fill=white)
    if holding:
        # Anchor the ball and glove to the bobbing shoulder in the same animation cell.
        # A passer brings the ball up beside the facemask on the release pose.
        release = role == 2 and frame == 6
        bx, by = (26,y+2) if release else (22,y+5)
        d.line((23,y+2,27,y+5,bx+2,by+3),fill=dark,width=3)
        for dy, row in enumerate(TUCKED_BALL):
            for dx, pixel in enumerate(row):
                if pixel != ' ':
                    d.point((bx-5+dx,by-3+dy),fill=LEATHER[pixel])
        d.line((27,y+5,bx+4,by+2,bx+2,by+3),fill=light,width=1)
    return im.resize((64,64),Image.Resampling.NEAREST)

names = ['RB', 'OL', 'QB', 'WR', 'Defense']
contact = Image.new('RGBA', (512, 320), '#20334c')
for role, name in enumerate(names):
    sheet = Image.new('RGBA', (512,64))
    for frame in range(8):
        sheet.alpha_composite(athlete(role,frame), (frame*64,0))
    sheet.save(OUT / f'{name}.png')
    if role in (0,2,3):
        carried = Image.new('RGBA', sheet.size)
        for frame in range(8):
            carried.alpha_composite(athlete(role,frame,holding=True), (frame*64,0))
        alpha=carried.getchannel('A')
        edge=alpha.filter(ImageFilter.MaxFilter(5))
        outlined=Image.new('RGBA',sheet.size,GOLD);outlined.putalpha(edge)
        outlined.alpha_composite(carried);outlined.save(OUT/f'{name}Holding.png')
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
    if k==0:
        # A coin for earned TD feedback, distinct from catch rings and block impact.
        d.ellipse((ox+17,8,ox+47,54),fill='#e6a318',outline=INK,width=3)
        d.ellipse((ox+21,11,ox+43,50),fill=GOLD,outline='#fff0a1',width=3)
        d.line((ox+32,18,ox+32,43),fill='#a86c19',width=4)
        d.line((ox+27,23,ox+35,23),fill='#fff0a1',width=2)
    elif k in (3,4):
        for i in range(8):
            a=i*math.pi/4;r=22 if i%2 else 26
            x,y=ox+32+math.cos(a)*r,32+math.sin(a)*r
            d.line((ox+32+math.cos(a)*15,32+math.sin(a)*15,x,y),fill=color,width=3)
        d.ellipse((ox+23,23,ox+41,41),outline=color,width=3)
    else:
        d.polygon([(ox+31,7),(ox+37,24),(ox+55,18),(ox+45,33),(ox+57,43),(ox+37,43),(ox+32,58),(ox+26,42),(ox+8,47),(ox+19,32),(ox+8,19),(ox+26,24)],fill=color,outline=INK)
effects.save(OUT/'Effects.png')

# Authored turf, stands and American football markings; deterministic decorative texture.
palettes=[('#273a29','#39842e','#8de0e7'),('#32412b','#3c7e31','#d3e48b'),('#393246','#34783d','#cfb1e2'),('#493e2a','#477e2d','#efc16e'),('#283b49','#377b41','#a3d3ee'),('#474128','#4b8130','#f1db8a'),('#43323c','#3c753c','#e9b5c4'),('#29342b','#357e37','#ffe4a0')]
for league,(stand,turf,flag) in enumerate(palettes,1):
    im=Image.new('RGB',(960,540),stand);d=ImageDraw.Draw(im)
    grass=tuple(int(turf[i:i+2],16) for i in (1,3,5))
    d.rectangle((0,52,959,539),fill=turf)
    for yard in range(10):
        if yard%2==0:d.rectangle((48+yard*86,53,48+(yard+1)*86,539),fill=tuple(min(255,v+9) for v in grass))
    for n in range(22000):
        x=(n*197+league*19)%960;y=53+(n*73+n//960*41)%487
        shift=(-5,-2,3,6)[n%4];d.point((x,y),fill=tuple(max(0,min(255,v+shift)) for v in grass))
    for row in range(3):
        yy=2+row*15;d.rectangle((0,yy+12,959,yy+14),fill='#1a2421')
        for col in range(80):
            xx=col*12+(row%2)*5;shirt=[flag,'#e5d7b2','#688aa1','#ac5451','#6c914e'][((col*7+row*3+league)%5)]
            d.rectangle((xx+2,yy+2,xx+7,yy+6),fill='#c4a37d');d.rectangle((xx+1,yy+7,xx+8,yy+11),fill=shirt)
            d.line((xx,yy+5,xx+2,yy+8,xx+8,yy+8,xx+10,yy+4),fill=shirt,width=2)
    d.rectangle((0,46,959,51),fill='#a6aaa0');d.line((0,47,959,47),fill='#e3e4cf',width=2)
    d.rectangle((0,52,47,539),fill='#284d61');d.rectangle((913,52,959,539),fill='#a4b1a1')
    for y in range(62,531,24):
        d.line((0,y,47,y+20),fill='#48788a',width=4);d.line((913,y,959,y+20),fill='#ced2ba',width=4)
    d.rectangle((47,53,913,538),outline='#e5e5ca',width=3)
    for yard in range(1,10):
        x=47+yard*86.6;d.line((x,55,x,536),fill='#d5ddba',width=2)
        for y in (75,509):d.text((x-6,y),str(min(yard,10-yard)*10),fill='#f0eed2',stroke_width=0)
        for y in (213,377):d.line((x-4,y,x+4,y),fill='#e6e6ca',width=2)
    for y in (215,378):d.line((49,y,911,y),fill='#84a96e',width=1)
    d.line((936,231,953,231,953,188),fill='#eed264',width=4)
    d.rectangle((457,275,503,315),outline='#cad7b6',width=2)
    d.polygon([(480,281),(496,295),(480,309),(464,295)],outline='#cad7b6')
    im.save(OUT/f'Field{league}.png')

contact.save(OUT.parents[2]/'Evidence/UIRefresh/art-character-overview.png')
print(f'Authored {len(list(OUT.glob("*.png")))} original art files in {OUT}')
