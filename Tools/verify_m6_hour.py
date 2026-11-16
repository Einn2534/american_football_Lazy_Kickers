import argparse
import hashlib
import json
import re
from pathlib import Path

p=argparse.ArgumentParser()
p.add_argument('directory',type=Path)
a=p.parse_args()
d=a.directory
read=lambda path:json.loads(path.read_text(encoding='utf-8-sig'))
run=read(d/'run.json')
hour=read(d/'screens/hour-reached.json')
assert run['exitCode']==0
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper()==run['saveSha256']
# The observation happens after a complete frame: at most five 50ms updates.
# This bound comes from the fixed catch-up limit, not the measured result.
assert hour['wallSeconds']>=3600 and 3600<=hour['simulationSeconds']<=3600.25
assert hour['touchdowns']==342 and hour['coins']==3420
assert hour['offlineIncome']==hour['claimSequence']==0
assert hour['inventory']<=50 and hour['activeAttacks']<=160
s=read(d/'save.json')['payload']
assert s['lastSessionState']=='exited' and s['paidHires']==[0]*4 and s['levels']==[0]*6
assert s['lifetimeOfflineIncome']==s['offline']['claimSequence']==0
assert s['coins']==s['lifetimeIncome']==s['lifetimeTD']*10
assert 342<=s['lifetimeTD']<=343
assert s['leagues'][0]['earnedCoins']==s['coins'] and s['leagues'][0]['td']==s['lifetimeTD']
log=(d/'player.log').read_text(encoding='utf-8-sig')
assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:|PURCHASE |OFFLINE_PANEL|INTERRUPTION_SETTLEMENT',log)
assert len(re.findall(r'GAME_HEARTBEAT ',log))>=60
first=float(re.search(r'FIRST_TD_FROM_UI_ACTION seconds=([\d.]+)',log)[1])
assert first<=12
result={'build':run['build'],'verdict':'合格','hour':hour,'firstTDFromUiSeconds':first,
        'finalCoins':s['coins'],'finalTD':s['lifetimeTD'],
        'limits':'Actual normal-value hour with no purchases or offline rewards. Not the maximum-configuration performance or memory test. UI startup uses one normal Button.onClick event.'}
(d/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
