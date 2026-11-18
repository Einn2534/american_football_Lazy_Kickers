"""Check maximum-configuration UI evidence against its archived source master and actual saves."""
import argparse
import hashlib
import json
import re
import struct
import subprocess
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('directory',type=Path);a=p.parse_args();d=a.directory
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
run=read(d/'run.json')
if re.fullmatch(r'M8\.[234]',run['build']):
    from verify_build_origin import ROOT, verify
    verify(ROOT/'Builds'/(run['build']+'-1.0.0'),run['build'],qa=True)
    master=read(ROOT/'Assets/Resources/Data/game-config.json')
else:
    provenance=read(d.parent/(run['build']+'-provenance.json'))
    ref=re.fullmatch(r'Git commit ([0-9a-f]{40}) \(normalized blobs\)',provenance['sourceBasis'])[1]
    master=json.loads(subprocess.check_output(['git','show',ref+':Assets/Resources/Data/game-config.json']))
assert run['build']==master['buildNumber'] and run['maximumUiFixture'] and run['exitCode']==0
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper()==run['saveSha256']
fixture=read(d.parent/(run['profileTag']+'-max-ui-fixture.json'))
spent=sum(sum(r['prices']) for r in master['roles'])+sum(sum(u['prices']) for u in master['upgrades'])
assert fixture['build']==run['build'] and fixture['spent']==spent
assert fixture['paid']==[79,40,20,60] and fixture['levels']==[30]*6
final=read(d/'save.json')['payload']
assert final['paidHires']==fixture['paid'] and final['levels']==fixture['levels']
assert final['coins']==final['lifetimeIncome']-spent and final['lastSessionState']=='exited'
assert final['lifetimeIncome']==fixture['coins']+spent+final['leagues'][7]['earnedCoins']
assert final['lifetimeOfflineIncome']==0 and final['currentLeague']==8 and final['offline']['claimSequence']==1
assert read(d/'screens/sweep-result.json')['unscriptedInputs']==0
failures=[];sizes=[]
for f in sorted((d/'screens').glob('*.json')):
    screen=read(f)
    if 'width' not in screen:continue
    assert screen['build']==run['build']
    png=struct.unpack('>II',f.with_suffix('.png').read_bytes()[16:24])
    sizes.append(dict(screen=f.stem,width=screen['width'],height=screen['height'],uiScale=screen['uiScale'],png=list(png)))
    if png!=(screen['width'],screen['height']):failures.append('JSON/PNG geometry mismatch: '+f.stem)
    if f.stem.endswith('-150') or f.stem in ['settings-muted-reduced','final-pause']:
        if (screen['width'],screen['height'],screen['uiScale'])!=(1280,720,150):failures.append('Required 1280x720/UI150 not observed: '+f.stem)
    if screen['failures']!=0:failures.append('Native screen assertions failed: '+f.stem)
    for text in screen['text']:
        if text['pixels']<17.8 or text['overflow']:failures.append('Text visibility: '+f.stem+' '+text['path'])
    if screen['audioSources']!=13 or screen['listeners']!=1:failures.append('Audio pool/listener: '+f.stem)
result=dict(build=run['build'],pass_=not failures,fixture=True,spent=spent,finalCoins=final['coins'],sizes=sizes,failures=failures,limits='Synthetic maximum roster/near-cap money UI boundary; not earned progression or performance evidence. No claim about cause of externally observed window size changes.')
result['pass']=result.pop('pass_');(d/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
raise SystemExit(0 if not failures else 1)
