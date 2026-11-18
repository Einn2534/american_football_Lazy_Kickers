"""Check the real normal-value Player trace through defense, catch, and receiver scoring."""
import argparse
import csv
import hashlib
import json
import re
import struct
from pathlib import Path

from verify_build_origin import ROOT

parser = argparse.ArgumentParser()
parser.add_argument('directory', type=Path)
d = parser.parse_args().directory
read = lambda path: json.loads(path.read_text(encoding='utf-8-sig'))
sha = lambda path: hashlib.sha256(path.read_bytes()).hexdigest().upper()
run = read(d/'run.json')
log = (d/'player.log').read_text(encoding='utf-8-sig')
master = read(d/'production-master.json')
runtime = read(d/'screens/runtime-config.json')

def normalized(config):
    for role in config['roles']:
        role['baseSpeed'] = struct.pack('f', role['baseSpeed']).hex()
    for key in ['baseSupply', 'supplyGrowth', 'passSpeed']:
        config['rules'][key] = struct.pack('f', config['rules'][key]).hex()
    config['rules']['lanes'] = [struct.pack('f', x).hex() for x in config['rules']['lanes']]
    config['verificationLabel'] = config.get('verificationLabel') or ''
    return config

assert run['exitCode'] == 0 and run['saveSha256'] == sha(d/'save.json')
assert run['build'] == runtime['buildNumber'] == master['buildNumber']
assert run['build'] in ('M8.2', 'M8.3', 'M8.4')
build_directory = ROOT/'Builds'/(run['build']+'-1.0.0')
origin = read(build_directory/'build-origin.json')
artifact = next(x for x in origin['artifactFiles'] if x['path'] == 'FootballIdle-1.0.0.exe')
assert origin['build'] == run['build'] and origin['qaHarness'] is True
assert run['exeSha256'] == artifact['sha256'].upper() == sha(build_directory/artifact['path'])
assert normalized(runtime) == normalized(master) and not runtime['verificationLabel']
assert 'QA_INPUT source=automatic-ui-event action=NewGame' in log
assert f"QA_POLICY_START policy={run.get('policy', 'balanced')} seed=1" in log
assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:|QA_POLICY_UNSCRIPTED_INPUT|QA_CONFIG_BOUNDARY', log)
first_td = float(re.search(r'FIRST_TD_FROM_UI_ACTION seconds=([0-9.]+) build='+re.escape(run['build']), log)[1])
initial = read(d/'screens/initial-save.json')
second = read(d/'screens/league-2-save.json')
third = read(d/'screens/league-3-save.json')
observed = read(d/'goal-observed-save.json')
final = read(d/'save.json')
assert len({snapshot['saveId'] for snapshot in [initial, second, third, observed, final]}) == 1
assert initial['saveRevision'] == 1 < second['saveRevision'] < third['saveRevision'] <= observed['saveRevision'] < final['saveRevision']
i = initial['payload']
assert all(i[key] == 0 for key in ('coins', 'lifetimeIncome', 'lifetimeTD', 'onlineSeconds', 'blocks', 'catches', 'passAttempts'))
assert i['paidHires'] == [0]*4 and i['levels'] == [0]*6 and i['highestLeague'] == 1
assert i['currentLeague'] == 1
assert second['payload']['currentLeague'] == 2 and third['payload']['currentLeague'] == 3
assert 'LEAGUE_MOVED target=2' in log and 'LEAGUE_MOVED target=3' in log
for checkpoint, league in [(second, 1), (third, 2)]:
    for index in range(league):
        state = checkpoint['payload']['leagues'][index]
        definition = master['leagues'][index]
        assert state['cleared'] and state['td'] >= definition['requiredTD'] and state['earnedCoins'] >= definition['requiredCoins']

paid, levels, spent = [0]*4, [0]*6, 0
with (d/'screens/purchases.csv').open(encoding='utf-8-sig', newline='') as purchases:
    rows = list(csv.DictReader(purchases))
for row in rows:
    idx = int(row['index'])
    assert row['kind'] in ('Hire', 'Upgrade') and int(row['count']) == 1
    counts, table = (paid, master['roles']) if row['kind'] == 'Hire' else (levels, master['upgrades'])
    price = table[idx]['prices'][counts[idx]]
    assert int(row['cost']) == price
    counts[idx] += 1
    spent += price
    assert spent == int(row['totalSpent']) == int(row['income'])-int(row['coins'])
s = final['payload']
assert paid == s['paidHires'] and levels == s['levels'] and sum(levels) > 0 and all(paid)
assert s['lastSessionState'] == 'exited' and s['coins'] == s['lifetimeIncome']-spent
assert s['offline']['claimSequence'] == s['lifetimeOfflineIncome'] == s['prestigeCount'] == 0
assert s['lifetimeTD'] == sum(s['roleTD']) == sum(l['td'] for l in s['leagues'])
assert s['lifetimeIncome'] == sum(l['earnedCoins'] for l in s['leagues']) == s['seasonIncome']
for key in ['blocks','catches','passAttempts']:
    assert s[key] >= observed['payload'][key] >= 1
assert s['roleTD'][3] >= observed['payload']['roleTD'][3] >= 1
assert 'GAME_EXIT' in log and 'session=exited' in log
report = dict(build=run['build'], result='PASS', firstTdSeconds=first_td, actualOnlineSeconds=s['onlineSeconds'],
              moves=[2,3], purchases=len(rows), spent=spent, paid=paid, upgrades=levels, blocks=s['blocks'],
              passAttempts=s['passAttempts'], catches=s['catches'], receiverTd=s['roleTD'][3], finalCoins=s['coins'],
              scope='Normal-value, real-time Player from a new isolated profile, normal gameplay UI events and native window close. No earned first-clear, physical input or frame-rate claim.')
(d/'verification.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(json.dumps(report, ensure_ascii=False))
