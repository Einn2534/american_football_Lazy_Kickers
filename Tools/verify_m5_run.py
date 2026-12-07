import argparse
import hashlib
import json
import re
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('directory', type=Path)
a = p.parse_args()
d = a.directory
read = lambda path: json.loads(path.read_text(encoding='utf-8-sig'))
run = read(d / 'run.json')
assert run['exitCode'] == 0
assert hashlib.sha256((d/'save.json').read_bytes()).hexdigest().upper() == run['saveSha256']
master = read(d/'production-master.json')
assert master['leagues'][0]['requiredTD'] == 30 and master['leagues'][0]['requiredCoins'] == 400
assert master['leagues'][7]['requiredTD'] == 50000 and master['leagues'][7]['requiredCoins'] == 50000000
assert [sum(l['defenseCounts']) for l in master['leagues']] == [0,3,6,9,12,18,24,30]
log = (d/'player.log').read_text(encoding='utf-8-sig')
assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:|PURCHASE ', log)
assert 'QA_CONFIG_BOUNDARY requiredTD=1 requiredCoins=1 defenses=0 productionMasterUnchanged=true' in log
cap_check = ('QA_M5_RESTART_AVAILABLE bonusCapped=true p=3' if master['saveReaderLevel'] >= 9
             else 'QA_M5_FOURTH_PROHIBITED uiDisabled=true backendCanPrestige=false p=3')
assert cap_check in log
assert re.findall(r'PRESTIGE_COMMITTED p=(\d+)', log) == ['1','2','3']
assert len(re.findall(r'LEAGUE_MOVED target=', log)) == 28
results = [read(d/'screens'/('result-%d-save.json'%n)) for n in range(4)]
prestiges = [read(d/'screens'/('prestige-%d-save.json'%n)) for n in range(1,4)]
final = read(d/'save.json')
save_id = final['saveId']
first_clear = results[0]['payload']['firstClearSeconds']
assert first_clear > 0
ids = set()
income_before, td_before = 0, 0
last_revision = 0
per_season = []
for n, envelope in enumerate(results):
    s = envelope['payload']
    assert envelope['saveId'] == save_id and envelope['saveRevision'] > last_revision
    last_revision = envelope['saveRevision']
    assert s['prestigeCount'] == n and s['champion'] and s['firstEndingSeen'] and s['seasonResultSeen']
    assert s['currentLeague'] == s['highestLeague'] == 8
    assert s['seasonId'] not in ids
    ids.add(s['seasonId'])
    assert s['paidHires'] == [0]*4 and s['levels'] == [0]*6 and s['roleUnlocked'] == [True]*4
    assert all(x['td'] >= 1 and x['cleared'] for x in s['leagues'])
    earned = [s['leagues'][i]['td'] * (master['leagues'][i]['multiplier']*10*(4+n)//4) for i in range(8)]
    assert earned == [x['earnedCoins'] for x in s['leagues']]
    assert s['coins'] == s['seasonIncome'] == sum(earned)
    assert s['seasonTD'] == sum(x['td'] for x in s['leagues'])
    assert s['lifetimeIncome'] == income_before+s['seasonIncome']
    assert s['lifetimeTD'] == td_before+s['seasonTD']
    assert s['roleTD'] == [s['lifetimeTD'],0,0,0] and s['seasonRoleTD'] == [s['seasonTD'],0,0,0]
    assert s['firstClearSeconds'] == first_clear
    assert s['lifetimeOfflineIncome'] == s['offline']['claimSequence'] == 0
    per_season.append({'prestigeCount': n, 'td': s['seasonTD'], 'income': s['seasonIncome'], 'seasonId': s['seasonId']})
    income_before, td_before = s['lifetimeIncome'], s['lifetimeTD']
    if n < 3:
        e = prestiges[n]
        r = e['payload']
        assert e['saveId'] == save_id and e['saveRevision'] > last_revision
        last_revision = e['saveRevision']
        assert r['prestigeCount'] == n+1 and r['seasonId'] != s['seasonId']
        assert r['coins'] == r['seasonTD'] == r['seasonIncome'] == r['seasonSeconds'] == 0
        assert not r['champion'] and not r['seasonResultSeen'] and r['firstEndingSeen']
        assert r['currentLeague'] == r['highestLeague'] == 1
        assert r['paidHires'] == [0]*4 and r['levels'] == [0]*6 and r['roleUnlocked'] == [True]*4
        assert r['seasonRoleTD'] == [0]*4
        assert all(x == {'td':0,'earnedCoins':0,'cleared':False} for x in r['leagues'])
        assert r['lifetimeIncome'] == income_before and r['lifetimeTD'] == td_before
        assert r['firstClearSeconds'] == first_clear
        assert r['offline']['baseCoinsPerSecond'] == r['offline']['sampleSeconds'] == 0
        assert results[n+1]['payload']['seasonId'] == r['seasonId']
s = final['payload']
assert s['prestigeCount'] == 3 and s['champion'] and s['seasonResultSeen'] and s['firstEndingSeen']
assert s['seasonId'] == results[3]['payload']['seasonId']
assert s['lastSessionState'] == 'exited' and final['saveRevision'] > last_revision
assert s['lifetimeTD'] >= td_before and s['lifetimeIncome'] >= income_before
assert s['coins'] == s['seasonIncome']
result = {'build': run['build'], 'verdict': '合格', 'seed': run['seed'], 'fixture': run['fixture'],
          'input': run['input'], 'seasons': per_season, 'prestigeCount': 3, 'uniqueSeasonIds': len(ids),
          'finalTD': s['lifetimeTD'], 'finalIncome': s['lifetimeIncome'], 'finalCoins': s['coins'],
          'fixtureFirstClearSeconds': first_clear, 'checkpoints': 7,
          'limits': 'Shortened boundary configuration; not normal-value progression, first-clear timing, defense, performance or physical-click evidence. Production SaveCodec confirmation is recorded separately; this script checks JSON arithmetic and state transitions.'}
(d/'verification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
