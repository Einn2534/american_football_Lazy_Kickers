"""Independently join an earned normal clear, real 100k TD and explicit short-season reset boundaries."""
import argparse,calendar,hashlib,json,re,struct,subprocess,sys
from datetime import datetime
from decimal import Decimal
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('milestone',type=Path);p.add_argument('seasons',type=Path);a=p.parse_args()
read=lambda f:json.loads(f.read_text(encoding='utf-8-sig'))
sha=lambda f:hashlib.sha256(f.read_bytes()).hexdigest().upper()
def utc_seconds(value):
    match=re.fullmatch(r'(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(?:\.(\d+))?Z',value);assert match,value
    return Decimal(calendar.timegm(datetime.strptime(match[1],'%Y-%m-%dT%H:%M:%S').timetuple()))+Decimal('0.'+(match[2] or '0'))
mr=read(a.milestone/'run.json');sr=read(a.seasons/'run.json');source=Path(mr['sourceEvidence'])
subprocess.run([sys.executable,str(Path(__file__).with_name('verify_policy_run.py')),str(source)],check=True,capture_output=True)
sv=read(source/'verification.json');assert sv['pass'] and sv['smokeOnly'] is False and sv['policy'] in ('run','pass','balanced')
assert Path(sr['sourceEvidence']).resolve()==a.milestone.resolve()

def normalized(config):
    c=json.loads(json.dumps(config));c['verificationLabel']=c.get('verificationLabel') or ''
    for role in c['roles']:role['baseSpeed']=struct.pack('f',role['baseSpeed']).hex()
    for key in ('baseSupply','supplyGrowth','passSpeed'):c['rules'][key]=struct.pack('f',c['rules'][key]).hex()
    c['rules']['lanes']=[struct.pack('f',x).hex() for x in c['rules']['lanes']];return c

def phase(d,run,previous,boundary):
    assert run['exitCode']==0 and run['initiallyMinimized'] and run['boundary'] is boundary
    assert sha(d/'save.json')==run['saveSha256']
    for name in ('save.json','save.bak'):assert sha(d/('initial-'+name))==sha(previous/name)==run['initialHashes'][name]
    master=read(d/'production-master.json');runtime=read(d/'screens/runtime-config.json')
    assert master['buildNumber']==runtime['buildNumber']==run['build']
    expected=json.loads(json.dumps(master))
    if boundary:
        for league in expected['leagues']:league['requiredTD']=league['requiredCoins']=1;league['defenseCounts']=[0,0,0]
        expected['verificationLabel']='短縮境界検証（目標1TD/1コイン・守備0）'
    assert normalized(runtime)==normalized(expected)
    log=(d/'player.log').read_text(encoding='utf-8-sig');assert not re.search(r'QA_FAILURE|Exception:|PURCHASE ',log)
    initial=read(d/'initial-save.json');final=read(d/'save.json')
    assert initial['saveId']==final['saveId'] and final['saveRevision']>initial['saveRevision']
    seq=initial['payload']['offline']['claimSequence']+1
    q=read(d/('screens/offline-quote-%d.json'%seq));claim=read(d/('screens/offline-claim-%d-save.json'%seq))
    before=initial['payload'];claimed=claim['payload']
    assert q['originUtc']==before['accountedThroughUtc'] and not q['paused'] and not q['clockReversed']
    assert q['claimSequence']==seq and q['beforeCoins']==before['coins']
    eligible=Decimal(q['eligibleSeconds']);assert eligible==min(Decimal(28800),max(Decimal(0),utc_seconds(q['endUtc'])-utc_seconds(q['originUtc'])))
    assert q['baseCoinsNumerator']==before['offline']['baseCoinsNumerator'] and q['baseRateDenominatorTicks']==before['offline']['baseRateDenominatorTicks']
    amount=min(int(Decimal(q['baseCoinsNumerator'])*20*eligible/(q['baseRateDenominatorTicks']*2)),master['rules']['moneyCap']-before['coins'])
    assert amount==q['coins'] and claimed['coins']==before['coins']+amount
    assert claimed['lastSessionState']=='paused' and claimed['offline']['claimSequence']==seq
    for key in ('lifetimeTD','seasonTD','seasonIncome','onlineSeconds','leagues','firstClearSeconds'):assert claimed[key]==before[key],key
    assert claimed['lifetimeIncome']==before['lifetimeIncome']+amount and claimed['lifetimeOfflineIncome']==before['lifetimeOfflineIncome']+amount
    assert final['payload']['lastSessionState']=='exited'
    return initial,final,master,amount,log

mi,mf,master,mo,mlog=phase(a.milestone,mr,source,False)
b=mi['payload'];m=mf['payload'];added=m['lifetimeTD']-b['lifetimeTD'];reward=master['leagues'][7]['multiplier']*(10+b['levels'][5])
assert m['lifetimeTD']>=100000 and added>=0 and all(m['achievements'][:13])
assert m['seasonId']==b['seasonId'] and m['prestigeCount']==0 and m['champion'] and m['firstEndingSeen'] and m['seasonResultSeen']
for key in ('paidHires','levels','settings','roleUnlocked','firstClearSeconds'):assert m[key]==b[key],key
assert m['coins']==b['coins']+mo+added*reward and m['lifetimeIncome']==b['lifetimeIncome']+mo+added*reward
assert m['lifetimeOfflineIncome']==b['lifetimeOfflineIncome']+mo and m['seasonIncome']==b['seasonIncome']+added*reward
assert m['onlineSeconds']>=b['onlineSeconds'] and mr['hostElapsedSeconds']>=m['onlineSeconds']-b['onlineSeconds']
assert m['leagues'][:7]==b['leagues'][:7] and m['leagues'][7]['td']==b['leagues'][7]['td']+added
assert m['leagues'][7]['earnedCoins']==b['leagues'][7]['earnedCoins']+added*reward
assert 'QA_MILESTONE_FIRST13_COMPLETE' in mlog

si,sf,smaster,so,slog=phase(a.seasons,sr,a.milestone,True)
assert si==mf and sr['build']==mr['build'] and smaster==master
before=read(a.seasons/'screens/retained-before-update-save.json');state=before['payload'];sid=before['saveId']
assert sid==mf['saveId'] and state['lifetimeIncome']==m['lifetimeIncome']+so
assert state['lifetimeTD']==m['lifetimeTD'] and state['coins']==m['coins']+so
assert state['firstClearSeconds']==m['firstClearSeconds'] and state['seasonId']==m['seasonId']
ids=[state['seasonId']];discarded=0;earned=0;revision=before['saveRevision'];initialIncome=state['lifetimeIncome'];initialTD=state['lifetimeTD']
for n in (1,2,3):
    prior=state;discarded+=prior['coins']
    reset=read(a.seasons/('screens/prestige-%d-save.json'%n));state=reset['payload']
    assert reset['saveId']==sid and reset['saveRevision']>revision;revision=reset['saveRevision']
    assert state['prestigeCount']==n and state['seasonId'] not in ids;ids.append(state['seasonId'])
    assert state['coins']==state['seasonIncome']==state['seasonTD']==state['seasonSeconds']==0
    assert state['paidHires']==[0]*4 and state['levels']==[0]*6 and state['currentLeague']==state['highestLeague']==1
    assert state['roleUnlocked']==[True]*4 and not state['champion'] and not state['seasonResultSeen'] and state['firstEndingSeen']
    assert all(l==dict(td=0,earnedCoins=0,cleared=False) for l in state['leagues'])
    for key in ('lifetimeTD','lifetimeIncome','lifetimeOfflineIncome','roleTD','blocks','catches','passAttempts','onlineSeconds','firstClearSeconds','tutorial','tutorialAllSkipped','settings'):assert state[key]==prior[key],key
    assert all(state['achievements'][:14]) and state['achievements'][14]==(n==3)
    assert state['offline']['baseCoinsNumerator']==state['offline']['sampleTicks']==0
    result=read(a.seasons/('screens/result-%d-save.json'%n));state=result['payload']
    assert result['saveId']==sid and result['saveRevision']>revision;revision=result['saveRevision']
    expected=sum(l['multiplier']*10*(4+n)//4 for l in master['leagues']);earned+=expected
    assert state['seasonTD']==8 and state['seasonIncome']==state['coins']==expected
    assert state['lifetimeTD']==initialTD+8*n and state['lifetimeIncome']==initialIncome+earned
    assert state['seasonId']==ids[-1] and all(l['cleared'] and l['td']==1 for l in state['leagues'])
final=sf['payload'];assert sf['saveId']==sid and sf['saveRevision']>revision
assert final['prestigeCount']==3 and final['champion'] and final['firstEndingSeen'] and final['seasonResultSeen'] and all(final['achievements'])
assert final['lifetimeTD']==initialTD+24 and final['lifetimeIncome']==initialIncome+earned and final['coins']==1328
assert final['coins']==before['payload']['coins']+earned-discarded and final['firstClearSeconds']==m['firstClearSeconds']
assert final['lifetimeOfflineIncome']==m['lifetimeOfflineIncome']+so
cap_check = ('QA_M5_RESTART_AVAILABLE bonusCapped=true p=3' if master['saveReaderLevel'] >= 9
             else 'QA_M5_FOURTH_PROHIBITED uiDisabled=true backendCanPrestige=false p=3')
assert 'QA_M5_RETAINED_ALL15' in slog and cap_check in slog
report=dict(build=mr['build'],verdict='合格',sourceNormalPolicy=str(source),normalFirstClearSeconds=m['firstClearSeconds'],earnedContinuationTD=added,milestoneTD=m['lifetimeTD'],continuationOfflineCoins=mo,seasonBoundaryOfflineCoins=so,discardedWalletAtResets=discarded,shortSeasonIncome=earned,finalCoins=final['coins'],finalTD=final['lifetimeTD'],uniqueSeasonIds=len(ids),all15=True,limits='First clear and 100k TD derive from normal values/actual clock. Only the later three season reset boundaries use short 1TD/1coin/zero-defense goals. Actual continuation offline credits are separately accounted; they do not belong to the earlier no-offline initial-clear timing cohort. Production SaveCodec confirmation is separate.')
(a.seasons/'verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8');print(json.dumps(report,ensure_ascii=False))
