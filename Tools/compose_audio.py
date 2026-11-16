"""Original score and sound design, generated from editable note/event definitions.
No external samples. 22050 Hz PCM mono. Output has headroom; runtime also caps voices.
"""
from pathlib import Path
import numpy as np
import wave

OUT=Path(__file__).resolve().parents[1]/'Assets/Resources/Audio'
OUT.mkdir(parents=True,exist_ok=True)
SR=22050
RNG=np.random.default_rng(7419)

def tone(midi,duration,kind='lead',volume=.22):
    n=int(duration*SR);t=np.arange(n)/SR
    f=440*2**((midi-69)/12)
    if kind=='bass':y=np.sin(2*np.pi*f*t)+.22*np.sin(4*np.pi*f*t)
    elif kind=='bell':y=np.sin(2*np.pi*f*t)+.3*np.sin(2*np.pi*f*3*t)*np.exp(-t*12)
    elif kind=='pad':y=np.sin(2*np.pi*f*t)+.18*np.sin(4*np.pi*f*t)
    else:y=np.sin(2*np.pi*f*t)+.3*np.sin(4*np.pi*f*t)+.12*np.sin(6*np.pi*f*t)
    attack=min(.012,duration/6);release=min(.07,duration/3)
    env=np.minimum(t/attack,1)*np.minimum((duration-t)/release,1)
    if kind=='bell':env*=np.exp(-t*4)
    return y*env*volume

def add(buf,event,start):
    i=int(start*SR);end=min(len(buf),i+len(event))
    if end>i:buf[i:end]+=event[:end-i]

def write(name,buf):
    buf=np.clip(buf,-.82,.82)
    with wave.open(str(OUT/f'{name}.wav'),'wb') as w:
        w.setnchannels(1);w.setsampwidth(2);w.setframerate(SR)
        w.writeframes((buf*32767).astype('<i2').tobytes())

def percussion(kind,duration=.12):
    t=np.arange(int(duration*SR))/SR
    if kind=='kick':return np.sin(2*np.pi*(58*t+55*(1-np.exp(-t*35))/35))*np.exp(-t*27)*.18
    if kind=='snare':return (RNG.uniform(-1,1,len(t))*.11+np.sin(2*np.pi*180*t)*.05)*np.exp(-t*30)
    return RNG.uniform(-1,1,len(t))*.045*np.exp(-t*75)

# Four-bar phrases, eighth-note melody. -1 denotes a breath.
themes=[
 [[72,-1,76,79,76,74,72,-1],[69,-1,72,76,74,72,69,-1],[65,69,72,-1,74,72,69,65],[67,-1,71,74,79,77,74,71],
  [76,79,84,-1,83,79,76,74],[72,-1,76,81,79,76,72,-1],[77,76,74,72,69,72,74,77],[79,-1,77,74,71,74,79,-1]],
 [[74,78,81,-1,83,81,78,74],[71,-1,74,78,81,78,74,-1],[67,71,74,78,79,78,74,71],[69,-1,73,76,81,79,76,73],
  [81,-1,86,85,83,81,78,74],[78,81,83,-1,86,83,81,78],[79,78,74,71,74,78,79,83],[81,79,76,73,69,-1,73,76]]
]
progressions=[[(48,52,55),(45,48,52),(41,45,48),(43,47,50)],[(50,54,57),(47,50,54),(43,47,50),(45,49,52)]]
for track in range(2):
    beat=60/(120 if track==0 else 128);bar=beat*4
    buf=np.zeros(int(bar*32*SR))
    for b in range(32):
        chord=progressions[track][b%4]
        phrase=themes[track][b%8]
        for j,midi in enumerate(phrase):
            if midi>=0:add(buf,tone(midi+(-12 if b in range(16,24) else 0),beat*.42,'lead',.10),b*bar+j*beat/2)
        for j,midi in enumerate(chord):
            add(buf,tone(midi+12,bar*.90,'pad',.031),b*bar)
        for bt in range(4):
            bass=chord[0] if bt%2==0 else chord[2]
            add(buf,tone(bass-12,beat*.6,'bass',.13),b*bar+bt*beat)
            add(buf,percussion('kick' if bt%2==0 else 'snare'),b*bar+bt*beat)
            add(buf,percussion('hat',.06),b*bar+(bt+.5)*beat)
    write(f'Bgm{track+1}',buf)

jingle=np.zeros(SR*6)
for i,(note,length) in enumerate([(72,.18),(76,.18),(79,.18),(84,.5),(79,.18),(84,.18),(88,.7),(86,.25),(88,.25),(91,1.2)]):
    start=[0,.22,.44,.66,1.3,1.52,1.74,2.6,2.9,3.2][i]
    for interval in (0,-12,-19):add(jingle,tone(note+interval,length,'lead',.095),start)
write('ChampionJingle',jingle)

events={
 'Button':[(76,0,.065),(81,.04,.09)],
 'Denied':[(45,0,.11),(42,.10,.13)],
 'Hire':[(67,0,.10),(72,.08,.10),(79,.16,.19)],
 'Upgrade':[(72,0,.08),(76,.07,.08),(79,.14,.08),(84,.21,.22)],
 'Supply':[(55,0,.05),(67,.05,.09)],
 'Throw':[(76,0,.045),(79,.035,.045),(84,.07,.075)],
 'Catch':[(81,0,.065),(88,.06,.12)],
 'Fail':[(62,0,.08),(57,.07,.10),(50,.15,.12)],
 'Block':[(43,0,.09),(55,.015,.07)],
 'TD':[(72,0,.09),(76,.09,.09),(79,.18,.09),(84,.27,.30)],
 'Promote':[(67,0,.14),(72,.14,.14),(76,.28,.14),(79,.42,.35)],
 'Champion':[(72,0,.12),(76,.12,.12),(79,.24,.12),(84,.36,.4)]}
for name,notes in events.items():
    duration=max(s+d for _,s,d in notes)+.06
    buf=np.zeros(int(duration*SR))
    for note,start,duration in notes:add(buf,tone(note,duration,'bell' if name in ('Button','Catch','Hire') else 'lead',.19),start)
    if name in ('Block','Fail'):add(buf,percussion('snare'),0)
    peak=float(np.max(np.abs(buf)))
    if peak:buf*=.76/peak
    write(name,buf)
print(f'Composed {len(list(OUT.glob("*.wav")))} original WAV files.')
