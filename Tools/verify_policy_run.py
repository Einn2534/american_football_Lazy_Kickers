"""Independent checks of real Player policy traces, initial/terminal saves, and runtime master."""
import argparse
import csv
import hashlib
import json
import re
import struct
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('directory',type=Path);a=p.parse_args();d=a.directory
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
run=read(d/'run.json');r=read(d/'screens/policy-result.json');runtime=read(d/'screens/runtime-config.json');master=read(d/'production-master.json')
assert run['exitCode']==0 and r['failures']==r['unscriptedInputs']==0
assert run['build']==r['build']==runtime['buildNumber']==master['buildNumber']
assert run['policy']==r['policy'] and run['smokeOnly']==r['smokeOnly']
assert run['seed']==r['seed']==1 and run['decisionSeconds']==30 and run['maxPurchasesPerVisit']==5
assert r['onlineSeconds']<=r['wallSeconds']+.25<=run['hostElapsedSeconds']+1
assert run['hostElapsedSeconds']<12*3600+60

def normalize(config):
    config=json.loads(json.dumps(config))
    for role in config['roles']:role['baseSpeed']=struct.pack('f',role['baseSpeed']).hex()
    rules=config['rules']
    for key in ['baseSupply','supplyGrowth','passSpeed']:rules[key]=struct.pack('f',rules[key]).hex()
    rules['lanes']=[struct.pack('f',v).hex() for v in rules['lanes']]
    # JsonUtility emits null string fields as empty strings.
    config['verificationLabel']=config.get('verificationLabel') or ''
    return config
assert normalize(runtime)==normalize(master)
assert not runtime['verificationLabel'] and runtime['availableLeagues']==8
assert master['leagues'][0]['requiredTD']==30 and master['leagues'][7]['requiredTD']==50000
initial=read(d/'screens/initial-save.json');i=initial['payload']
assert initial['saveRevision']==1 and initial['contentVersion']=='1.0.0'
for key in ['coins','lifetimeIncome','lifetimeTD','lifetimeOfflineIncome','onlineSeconds','prestigeCount','seasonSeconds','seasonTD','seasonIncome','cheerCooldownRemaining']:assert i[key]==0
assert i['paidHires']==[0]*4 and i['levels']==[0]*6 and i['currentLeague']==i['highestLeague']==1
assert i['firstClearSeconds']==-1 and i['offline']['claimSequence']==0 and not i['champion']
assert all(l==dict(td=0,earnedCoins=0,cleared=False) for l in i['leagues'])
log=(d/'player.log').read_text(encoding='utf-8-sig')
assert 'QA_INPUT source=automatic-ui-event action=NewGame' in log
assert 'QA_POLICY_BACKGROUND iconic=True inputActive=False' in log
assert not re.search(r'QA_FAILURE|Exception:|QA_SETUP_FAILED',log)
counts=[0]*4;levels=[0]*6;spent=0;rows=list(csv.DictReader((d/'screens/purchases.csv').open(encoding='utf-8-sig',newline='')))
for row in rows:
    index=int(row['index']);hire=row['kind']=='Hire';assert hire or row['kind']=='Upgrade'
    current=counts if hire else levels;prices=master['roles' if hire else 'upgrades'][index]['prices']
    assert int(row['count'])==1 and int(row['cost'])==prices[current[index]]
    current[index]+=1;spent+=int(row['cost'])
    assert spent==int(row['totalSpent'])==int(row['income'])-int(row['coins'])
assert spent==r['spent'] and len(rows)==r['purchases']
envelope=read(d/'save.json');s=envelope['payload'];snapshot=read(d/'screens/final-state.json')
assert envelope['saveId']==initial['saveId'] and envelope['saveRevision']>1 and s['lastSessionState']=='exited'
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper()==run['saveSha256']
for key,value in snapshot.items():
    if key=='settings':
        assert set(s[key])==set(value)
        for setting,expected in value.items():
            if setting.endswith('Volume'):assert struct.pack('f',s[key][setting])==struct.pack('f',expected)
            else:assert s[key][setting]==expected
    elif key not in ['savedAtUtc','accountedThroughUtc','lastSessionState']:assert s[key]==value, key
assert s['paidHires']==counts and s['levels']==levels and s['coins']==s['lifetimeIncome']-spent
assert s['coins']==r['coins'] and s['lifetimeIncome']==r['income'] and s['lifetimeTD']==r['td']
assert s['lifetimeOfflineIncome']==s['offline']['claimSequence']==s['prestigeCount']==s['cheerCooldownRemaining']==0
assert s['tutorialAllSkipped'] and s['settings']['masterVolume']==0
assert s['lifetimeTD']==sum(s['roleTD'])==sum(l['td'] for l in s['leagues'])
assert s['lifetimeIncome']==sum(l['earnedCoins'] for l in s['leagues'])==s['seasonIncome']
if run['smokeOnly']:
    assert s['onlineSeconds']>=95 and not s['champion'] and s['firstClearSeconds']==-1
else:
    assert s['champion'] and s['firstEndingSeen'] and s['seasonResultSeen'] and s['highestLeague']==s['currentLeague']==8
    assert 0<s['firstClearSeconds']==r['firstClearSeconds']<=s['onlineSeconds']
    assert all(l['cleared'] and l['td']>=definition['requiredTD'] and l['earnedCoins']>=definition['requiredCoins'] for l,definition in zip(s['leagues'],master['leagues']))
    for league in range(2,9):
        checkpoint=read(d/'screens'/('league-%d-save.json'%league))
        assert checkpoint['saveId']==initial['saveId'] and checkpoint['payload']['currentLeague']==league
result=dict(build=run['build'],policy=run['policy'],pass_=True,smokeOnly=run['smokeOnly'],hostElapsedSeconds=run['hostElapsedSeconds'],onlineSeconds=s['onlineSeconds'],firstClearSeconds=s['firstClearSeconds'],spent=spent,purchases=len(rows),td=s['lifetimeTD'],coins=s['coins'],limits='Smoke does not establish full clear; muted ordinary UI automation is not physical input, performance or another Windows environment.')
result['pass']=result.pop('pass_');(d/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(result,ensure_ascii=False))
