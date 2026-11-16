import argparse
import hashlib
import json
import re
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('directory', type=Path)
a = p.parse_args()
d = a.directory
run = json.loads((d / 'run.json').read_text(encoding='utf-8-sig'))
raw = (d / 'save.json').read_bytes()
assert run['exitCode'] == 0
assert hashlib.sha256(raw).hexdigest().upper() == run['saveSha256']
initial = json.loads((d / 'fixture-save.json').read_text(encoding='utf-8-sig'))
final = json.loads(raw.decode('utf-8-sig'))
b, s = initial['payload'], final['payload']
assert initial['saveId'] == final['saveId'] and b['seasonId'] == s['seasonId']
assert s['currentLeague'] == 1 and s['highestLeague'] == 3
assert s['paidHires'] == b['paidHires'] == [2, 3, 3, 3]
assert s['levels'] == b['levels'] == [0, 0, 0, 0, 10, 0]
assert s['roleUnlocked'] == [True]*4
assert s['roleTD'][0] > b['roleTD'][0] and s['roleTD'][3] > b['roleTD'][3]
assert s['catches'] > 0 and s['passAttempts'] >= s['catches'] >= s['roleTD'][3]
assert s['coins'] - b['coins'] == s['lifetimeIncome'] - b['lifetimeIncome']
assert s['lifetimeIncome'] - s['coins'] == 4150
assert s['lifetimeTD'] == sum(x['td'] for x in s['leagues'])
assert s['lifetimeIncome'] == sum(x['earnedCoins'] for x in s['leagues'])
assert all(s['leagues'][i]['earnedCoins'] == s['leagues'][i]['td']*(i+1)*10 for i in range(3))
assert s['lifetimeOfflineIncome'] == s['offline']['claimSequence'] == 0
assert s['lastSessionState'] == 'exited' and final['saveRevision'] > initial['saveRevision']
log = (d / 'player.log').read_text(encoding='utf-8-sig')
assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:|PURCHASE ', log)
assert 'QA_M4_MIXED ' in log and 'QA_M4_MOVE_REQUESTED_WHILE_FLYING' in log
assert 'QA_M4_RETURNED activeAttacks=0 ' in log
assert re.findall(r'LEAGUE_MOVED target=(\d+)', log) == ['1']
result = {'build': run['build'], 'seed': run['seed'], 'verdict': '合格',
          'fixture': run['fixture'], 'input': run['input'],
          'newRbTD': s['roleTD'][0]-b['roleTD'][0], 'newWrTD': s['roleTD'][3]-b['roleTD'][3],
          'catches': s['catches'], 'attempts': s['passAttempts'],
          'coins': s['coins'], 'income': s['lifetimeIncome'], 'paidCost': 4150,
          'L3': s['leagues'][2], 'finalLeague': s['currentLeague'],
          'limits': 'Explicit boundary fixture. Real-time Player uses normal gameplay values and UI events. Does not prove from-new real-time progression or physical mouse input. Save checksum/ranges separately decoded by production SaveCodec.'}
(d / 'verification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
