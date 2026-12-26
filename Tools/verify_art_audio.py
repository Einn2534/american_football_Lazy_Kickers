"""Asset structure and signal checks; does not substitute for in-game visual/listening QA."""
from pathlib import Path
from PIL import Image
import numpy as np
import hashlib,json,sys,wave

root=Path(__file__).resolve().parents[1]
art=root/'Assets/Resources/Art';audio=root/'Assets/Resources/Audio'
records=[]
for name,count in [('RB',8),('OL',8),('QB',8),('WR',8),('Defense',8),('Ball',4),('Icons',14),('Effects',5),('RBHolding',8),('QBHolding',8),('WRHolding',8)]:
    path=art/f'{name}.png';im=Image.open(path).convert('RGBA')
    assert im.size==(count*64,64),(name,im.size)
    frames=[im.crop((i*64,0,(i+1)*64,64)) for i in range(count)]
    assert all(frame.getbbox() for frame in frames),name
    assert len({frame.tobytes() for frame in frames})==count,name
    records.append({'asset':str(path.relative_to(root)),'frames':count,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
fields=[art/f'Field{i}.png' for i in range(1,9)]
assert all(Image.open(p).size==(960,540) for p in fields)
assert len({p.read_bytes() for p in fields})==8
for path in sorted(audio.glob('*.wav')):
    with wave.open(str(path),'rb') as w:
        assert w.getnchannels()==1 and w.getsampwidth()==2 and w.getframerate()==44100
        data=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').astype(float)/32768
        duration=len(data)/44100;peak=float(np.max(np.abs(data)));rms=float(np.sqrt(np.mean(data**2)))
        assert 0<peak<.83 and rms>.002 and abs(float(np.mean(data)))<.01,path.name
        assert duration>55 if path.stem.startswith('Bgm') else duration>=.1
        records.append({'asset':str(path.relative_to(root)),'seconds':duration,'peak':peak,'rms':rms,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
assert len(list(audio.glob('*.wav')))==15
report={'result':'pass','checks':records,'fieldPalettes':8,'limits':'Structure, distinct frames and non-silent unclipped PCM only. In-game appearance, audible mix and accessibility require Player verification.'}
# An optional file name keeps the evidence of earlier versions intact.
(root/'Evidence'/(sys.argv[1] if len(sys.argv)>1 else 'art-audio-structure.json')).write_text(json.dumps(report,indent=2),encoding='utf-8')
print('PASS: 63 base frames plus 24 holding outlines, 8 fields, 15 non-silent unclipped audio files.')
