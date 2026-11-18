"""Inspect supplementary Editor renders. Never promotes them to Player acceptance."""
import hashlib
import argparse
import json
import subprocess
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / 'Evidence/UIRefresh'
parser=argparse.ArgumentParser()
parser.add_argument('--build-number',default='M8.2')
build=parser.parse_args().build_number
read = lambda p: json.loads(p.read_text(encoding='utf-8-sig'))
sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest()
expected = {
    'M8.1-r2-1080': (1920,1080,100,21),
    'M8.1-r2-720-150': (1280,720,150,21),
    'M8.1-r2-720-100': (1280,720,100,7),
    'M8.1-r2-720-125': (1280,720,125,7),
    'M8.1-r2-max-1080': (1920,1080,100,7),
    'M8.1-r2-max-720-150': (1280,720,150,7),
    'M8.1-r2-title-1080': (1920,1080,100,4),
    'M8.1-r2-title-720-150': (1280,720,150,4),
}
expected={key.replace('M8.1',build):value for key,value in expected.items()}
records=[]
for folder,(width,height,scale,count) in expected.items():
    directory=EVIDENCE/folder
    frames=[]
    for path in sorted(directory.glob('*.json')):
        data=read(path)
        if not isinstance(data,dict) or 'texts' not in data: continue
        assert data['build']==build and data['kind'].startswith('offscreen Editor')
        assert (data['width'],data['height'],data['uiScale'])==(width,height,scale)
        png=path.with_suffix('.png')
        assert Image.open(png).size==(width,height)
        for item in data['texts']:
            if not item['text'].strip():continue
            assert not item['overflow'],(path,item)
            assert item['pixels']>=17.8,(path,item)
            if '/Hire' in item['path'] or '/Upgrade' in item['path']:
                assert item['pixels']>=21.8,(path,item)
        assert any('VersionTag' in item['path'] and build in item['text'] for item in data['texts'])
        if data['screen']=='save-error':assert data['saveError']
        if data['screen']=='save-retried':assert not data['saveError']
        if 'max-' in folder and data['screen']=='team':
            assert data['state']['paidHires']==[79,40,20,60]
            assert data['state']['currentLeague']==8
        frames.append(dict(path=path.relative_to(ROOT).as_posix(),jsonSha256=sha(path),pngSha256=sha(png),texts=len(data['texts'])))
    assert len(frames)==count,(folder,len(frames),count)
    records.extend(frames)

protected=['Assets/Scripts/Core','Assets/Scripts/Economy','Assets/Scripts/Simulation','Assets/Scripts/Progression',
           'Assets/Scripts/Save','Assets/Scripts/UI/GameAudio.cs','Assets/Resources/Audio','Packages','ProjectSettings']
files=subprocess.check_output(['git','ls-files','-z','--',*protected],cwd=ROOT).split(b'\0')
unchanged=[]
for name in files:
    if not name:continue
    path=name.decode('utf-8');before=subprocess.check_output(['git','show','cc974ca0ad0a12a1bf507b537ba9848d2bcbd4c8:'+path],cwd=ROOT)
    assert (ROOT/path).read_bytes()==before,('Protected input changed',path)
    unchanged.append(dict(path=path,sha256=sha(ROOT/path)))
before=json.loads(subprocess.check_output(['git','show','cc974ca0ad0a12a1bf507b537ba9848d2bcbd4c8:Assets/Resources/Data/game-config.json'],cwd=ROOT).decode('utf-8-sig'))
after=read(ROOT/'Assets/Resources/Data/game-config.json')
assert [key for key in before if before[key]!=after[key]]==['buildNumber']
assert before['buildNumber']=='M7.20' and after['buildNumber']==build
report=dict(result='PASS',scope='Editor render dimensions, Japanese/money text floors/overflow, stamped build, controlled save-error render, protected raw inputs only',
            screens=len(records),frames=records,protectedInputs=unchanged,masterChangedKeys=['buildNumber'],
            limits='Not actual Player, normal progression, physical input, audible mix, exit/restart, all control reachability or performance evidence. Conditional fixtures are identified per frame. Old goal acceptance is unchanged.')
destination=EVIDENCE/(build+'-editor-render-verification.json')
destination.write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('PASS',len(records),'supplementary Editor screens;',len(unchanged),'protected raw inputs unchanged. Player remains unverified.')
