"""Original town-ground key art and flying-ball emblem. Render with Pillow."""
from pathlib import Path
import math
import random
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Assets/Resources/Art"
STORE = ROOT / "Docs/Release/graphics"
BRAND = ROOT / "Assets/Brand"
INK = "#142c40"
CREAM = "#fff2c7"


def ball(size):
    # The cream seams, persimmon panels and three grass-blade trails form the club mark.
    tile = Image.new("RGBA", (84, 76))
    d = ImageDraw.Draw(tile)
    for shape, color in [
        ([(2,39),(36,30),(44,36),(8,45),(20,39)], "#79ddb2"),
        ([(4,52),(39,40),(38,47),(10,58),(15,52)], CREAM),
        ([(12,64),(43,50),(37,58),(19,67)], "#40b996"),
        ([(22,51),(22,38),(29,26),(42,16),(56,11),(73,11),(75,23),(70,38),(59,50),(44,57),(28,58)], INK),
        ([(26,49),(26,39),(32,29),(44,20),(58,15),(70,15),(70,24),(65,37),(55,46),(43,52),(30,54)], "#bc503c"),
        ([(26,45),(29,36),(37,27),(50,19),(64,16),(68,17),(59,25),(45,31),(36,40)], "#ffac72"),
        ([(29,34),(32,29),(44,44),(40,48)], CREAM),
        ([(57,16),(62,15),(69,24),(67,29)], CREAM),
    ]:
        d.polygon(shape, color)
    d.line((38,33,57,22), fill=INK,width=3)
    for x,y in [(42,31),(47,28),(52,25)]:
        d.line((x-2,y-3,x+2,y+3),fill=CREAM,width=2)
    return tile.resize((size, round(size*76/84)), Image.Resampling.NEAREST)


def town():
    w,h=384,256
    im=Image.new("RGB",(w,h)); d=ImageDraw.Draw(im)
    rng=random.Random(24)
    bands=[(0,"#16394e"),(28,"#386277"),(55,"#6c8790"),(79,"#c4a795"),(105,"#efa97d"),(142,"#ffd392")]
    for i,(y,c) in enumerate(bands):
        d.rectangle((0,y,w,(bands[i+1][0]-1 if i+1<len(bands) else h)),fill=c)
    d.ellipse((249,52,311,114),fill="#ffdfa7")
    for x in range(-12,w,7):
        ht=int(10+9*math.sin(x*.04)+8*math.cos(x*.07))
        d.rectangle((x,131-ht,x+8,148),fill="#71878a")
    for x in range(-3,w,13):
        top=rng.randint(108,128)
        d.rectangle((x,top,x+11,147), fill="#465968")
        d.polygon([(x-2,top),(x+4,top-4),(x+13,top)],fill="#30485a")
        for wy in range(top+4,143,6):
            for wx in [x+2,x+7]:
                if rng.random()<.68:d.rectangle((wx,wy,wx+2,wy+1),fill="#e6b581")
    for x in [18,91,333,372]:
        d.line((x,146,x,87),fill=INK,width=2)
        d.rectangle((x-5,87,x+6,90),fill="#223e50")
        for offset in [-4,0,4]:d.rectangle((x+offset,86,x+offset+1,87),fill=CREAM)
    d.rectangle((0,143,w,156),fill="#203a48")
    for x in range(0,w,4):
        d.rectangle((x,145+rng.randrange(3),x+1,150),fill=rng.choice(["#8da39e","#efb37c","#556e76"]))
    d.rectangle((0,154,w,158),fill="#f1cc91")
    d.rectangle((0,159,w,h),fill="#227560")
    for y in [164,178,201,237]:
        d.rectangle((0,y,w,y+int((y-148)*.13)),fill="#31866a")
    for x in [-230,-90,55,197,340,485,630]:
        d.line((192+(x-192)*.5,159,x,255),fill="#a5cd9f",width=2)
    d.rectangle((0,238,w,239),fill="#b7d5a8")
    for x in range(1,w,9):d.rectangle((x,203,x+1,206),fill="#8abd91")
    for x in [348]:
        d.line((x,185,x,155),fill="#f3c266",width=3)
        d.line((x-13,134,x-13,154,x+13,154,x+13,134),fill="#ffdd88",width=3)
    for filename,frame,x,y,s in [("OL",1,46,165,45),("QB",6,108,175,59),("RBHolding",2,214,150,94)]:
        sheet=Image.open(ART/(filename+".png")).convert("RGBA")
        player=sheet.crop((frame*64,0,frame*64+64,64)).resize((s,s),Image.Resampling.NEAREST)
        im.paste(player,(x,y),player)
    return im


def main():
    STORE.mkdir(parents=True,exist_ok=True); BRAND.mkdir(parents=True,exist_ok=True)
    scene=town()
    scene.resize((768,512),Image.Resampling.NEAREST).save(ART/"ShibamachiGround.png")
    icon=Image.new("RGBA",(128,128),"#153e4c"); d=ImageDraw.Draw(icon)
    for y,c in [(71,"#1b655b"),(86,"#247963"),(99,"#2c886a"),(114,"#206757")]:
        d.rectangle((0,y,127,127),fill=c)
    d.ellipse((32,18,100,86),fill="#f6bf71")
    for y in [65,72,79]:d.rectangle((29,y,102,y+2),fill="#1b655b")
    icon.alpha_composite(ball(97),(14,24))
    icon=icon.resize((512,512),Image.Resampling.NEAREST)
    icon.save(BRAND/"AppIcon.png"); icon.save(STORE/"icon-512.png")
    banner=scene.crop((0,44,384,236)).resize((1024,500),Image.Resampling.NEAREST).convert("RGBA")
    shade=Image.new("RGBA",banner.size)
    sd=ImageDraw.Draw(shade)
    for x in range(700):sd.line((x,0,x,500),fill=(12,36,49,round(220*min(1,max(0,(700-x)/310)))))
    banner=Image.alpha_composite(banner,shade); d=ImageDraw.Draw(banner)
    fontpath=str(ROOT/"Tools/FontSources/NotoSansCJKjp-Regular.otf")
    for x,y,words,sz,col in [(86,87,"芝まち",82,"#f9c576"),(80,194,"タッチダウン",75,CREAM)]:
        f=ImageFont.truetype(fontpath,sz)
        d.text((x+3,y+5),words,font=f,fill="#102c3e",stroke_width=3)
        d.text((x,y),words,font=f,fill=col,stroke_width=2)
    d.rectangle((87,341,148,347),fill="#7ddcaa")
    d.text((84,362),"選手を増やす、アメフト放置ゲーム",font=ImageFont.truetype(fontpath,23),fill=CREAM)
    banner.convert("RGB").save(STORE/"feature-1024x500.png")


if __name__=="__main__":
    main()
