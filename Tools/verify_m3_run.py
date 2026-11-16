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
assert hashlib.sha256(raw).hexdigest().upper() == run['saveSha256']
assert run['exitCode'] == 0
envelope = json.loads(raw.decode('utf-8-sig'))
s = envelope['payload']
log = (d / 'player.log').read_text(encoding='utf-8-sig')
assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:', log)
assert s['currentLeague'] == 1 and s['highestLeague'] == 2
assert s['roleUnlocked'] == [True, True, False, False]
assert s['paidHires'][0] >= 2 and s['paidHires'][1] >= 3 and s['paidHires'][2:] == [0, 0]
assert s['levels'] == [0, 0, 0, 0, 1, 0]
assert s['leagues'][0]['cleared'] and s['leagues'][1]['td'] >= 5
assert s['blocks'] >= 20 and s['lastSessionState'] == 'exited'
assert s['lifetimeOfflineIncome'] == s['offline']['claimSequence'] == 0
assert s['lifetimeTD'] == sum(x['td'] for x in s['leagues'])
assert s['lifetimeIncome'] == sum(x['earnedCoins'] for x in s['leagues'])
assert s['lifetimeIncome'] == s['leagues'][0]['td'] * 10 + s['leagues'][1]['td'] * 20
receipts = re.findall(r'PURCHASE kind=(\w+) index=(\d+) count=(\d+) cost=(\d+) coins=(\d+)', log)
spent = sum(int(r[3]) for r in receipts)
assert s['coins'] == s['lifetimeIncome'] - spent
counts = {'Hire': [0]*4, 'Upgrade': [0]*6}
for kind, index, count, cost, coins in receipts:
    assert int(coins) >= 0
    counts[kind][int(index)] += int(count)
assert counts['Hire'] == s['paidHires'] and counts['Upgrade'] == s['levels']
moves = re.findall(r'LEAGUE_MOVED target=(\d+) coins=(\d+) defenses=(\d+)', log)
assert [r[0] for r in moves] == ['2', '1']
assert [r[2] for r in moves] == ['3', '0']
entered = float(re.search(r'QA_M3_L2_ENTERED wall=([\d.]+)', log)[1])
result = {'build': run['build'], 'seed': run['seed'], 'verdict': '合格',
          'L2EnteredWallSeconds': entered, 'coins': s['coins'], 'td': s['lifetimeTD'],
          'income': s['lifetimeIncome'], 'spent': spent, 'blocks': s['blocks'],
          'paidHires': s['paidHires'], 'leagues': s['leagues'][:2],
          'input': run['input'], 'limits': 'Real time and normal values. Automatic Button.onClick events, not physical clicks. Save checksum/ranges separately decoded by production SaveCodec.'}
(d / 'verification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
