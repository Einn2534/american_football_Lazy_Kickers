"""Verify native short-season ending/confirmation UI captures without claiming normal clear timing."""
import argparse,json,struct
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('directory',type=Path);d=p.parse_args().directory
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
run=read(d/'run.json');screens=[]
for path in sorted((d/'screens').glob('*-ui.json')):
    screen=read(path);png=path.with_name(path.name.replace('-ui.json','.png'))
    assert screen['build']==run['build']
    assert (screen['width'],screen['height'],screen['uiScale'])==(1280,720,150)
    assert struct.unpack('>II',png.read_bytes()[16:24])==(1280,720)
    assert all(not t['overflow'] and t['pixels']>=17.8 for t in screen['text'])
    if path.name.startswith('confirm-'):assert screen['selected']=='CancelPrestige'
    screens.append(png.name)
assert all('ending-%d.png'%n in screens for n in range(4))
assert all('confirm-%d.png'%n in screens for n in range(3))
for n in range(1,4):
    screen=read(d/('screens/multiplier-%d-ui.json'%n))
    labels = ('優勝特典 %d/3'%n, 'シーズン更新 %d/3'%n)
    assert any(any(label in t['text'] for label in labels) and ('%.2f'%((4+n)/4))+'倍' in t['text'] for t in screen['text'])
result=dict(build=run['build'],verdict='合格',screens=screens,limits='Explicit short-league boundary, not normal-value first-clear or performance evidence. Initial Back focus and actual geometry/text verified. Full-fade artwork quality is separately inspected visually.')
(d/'ui150-verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
