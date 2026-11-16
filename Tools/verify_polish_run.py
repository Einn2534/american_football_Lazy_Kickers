"""Check native QB-only/stock/amount-detail UI boundary evidence and exact saved ledger."""
import argparse,hashlib,json,re,struct,subprocess
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('directory',type=Path);d=p.parse_args().directory
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
run=read(d/'run.json');proof=read(d.parent/(run['build']+'-provenance.json'))
ref=re.fullmatch(r'Git commit ([0-9a-f]{40}) \(normalized blobs\)',proof['sourceBasis'])[1]
master=json.loads(subprocess.check_output(['git','show',ref+':Assets/Resources/Data/game-config.json']))
fixture=read(d.parent/(run['profileTag']+'-polish-fixture.json'))
assert run['exitCode']==0 and run['build']==master['buildNumber']==fixture['build']
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper()==run['saveSha256']
result=read(d/'screens/sweep-result.json');assert result['failures']==result['unscriptedInputs']==0
final=read(d/'save.json')['payload'];beforeIncome=fixture['coins']+fixture['spent']
spent=fixture['spent']+master['roles'][1]['prices'][0]+master['roles'][3]['prices'][0]
assert final['paidHires']==[0,1,1,1] and final['levels']==[0,0,0,0,30,0]
assert final['currentLeague']==3 and final['lifetimeOfflineIncome']==0 and final['offline']['claimSequence']==1
assert final['lastSessionState']=='exited' and final['tutorialAllSkipped'] and all(t['skipped'] for t in final['tutorial'])
assert final['coins']==final['lifetimeIncome']-spent
assert final['lifetimeIncome']==beforeIncome+final['leagues'][2]['earnedCoins']
assert final['leagues'][2]['earnedCoins']==final['leagues'][2]['td']*30
assert final['roleTD'][3]>0 and final['catches']>0 and final['passAttempts']>=final['catches']
stock=read(d/'screens/stock-full-150.json')
assert stock['state']['paidHires']==[0,0,1,0] and stock['state']['passAttempts']==0
assert any('在庫50/50' in t['text'] for t in stock['text'])
for role in (2,3):
    screen=read(d/('screens/role%d-focus-150.json'%role))
    assert any('パスにはQBとWRが各1人必要' in t['text'] and '強化で' in t['text'] for t in screen['text'])
amounts=read(d/'screens/amounts-150.json')
assert any('財布 1,000 コイン' in t['text'] for t in amounts['text'])
screens=[]
for path in sorted((d/'screens').glob('*-150.json')):
    screen=read(path);png=struct.unpack('>II',path.with_suffix('.png').read_bytes()[16:24])
    assert (screen['width'],screen['height'],screen['uiScale'])==(1280,720,150) and png==(1280,720)
    assert screen['failures']==0 and all(not t['overflow'] and t['pixels']>=17.8 for t in screen['text'])
    screens.append(path.stem)
evidence=dict(build=run['build'],verdict='合格',coins=final['coins'],lifetimeIncome=final['lifetimeIncome'],totalSpent=spent,tdAdded=final['leagues'][2]['td'],wrTD=final['roleTD'][3],catches=final['catches'],passes=final['passAttempts'],screens=screens,limits='Explicit synthetic L3/QB-only/supply30 boundary; normal time, prices and purchases. Eight drawn stock balls were checked by the native harness and screenshot, not inferred from saved runtime inventory. Production SaveCodec validation is separate.')
(d/'verification.json').write_text(json.dumps(evidence,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(evidence,ensure_ascii=False))
