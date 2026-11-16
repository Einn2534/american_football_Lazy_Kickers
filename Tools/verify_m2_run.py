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
states = []
for phase in run['phases']:
    mode = phase['mode']
    assert phase['exitCode'] == 0
    raw = (d / (mode + '-save.json')).read_bytes()
    assert hashlib.sha256(raw).hexdigest().upper() == phase['saveSha256']
    envelope = json.loads(raw.decode('utf-8-sig'))
    state = envelope['payload']
    assert state['paidHires'] == [1, 0, 0, 0]
    assert state['levels'] == [0, 0, 0, 0, 1, 0]
    assert state['roleUnlocked'] == [True, False, False, False]
    assert state['coins'] == state['lifetimeIncome'] - 60
    assert state['lifetimeIncome'] == state['lifetimeTD'] * 10
    assert state['seasonIncome'] == state['leagues'][0]['earnedCoins'] == state['lifetimeIncome']
    assert state['seasonTD'] == state['leagues'][0]['td'] == state['lifetimeTD']
    assert state['lifetimeOfflineIncome'] == state['offline']['claimSequence'] == 0
    assert state['lastSessionState'] == 'exited'
    log = (d / (mode + '-player.log')).read_text(encoding='utf-8-sig')
    assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception', log)
    if mode == 'new':
        purchases = re.findall(r'PURCHASE kind=(\w+) index=(\d+) count=(\d+) cost=(\d+) coins=(\d+)', log)
        assert [x[:4] for x in purchases] == [('Hire', '0', '1', '30'), ('Upgrade', '4', '1', '30')]
    states.append(envelope)
first, second = states
assert first['saveId'] == second['saveId']
assert first['payload']['seasonId'] == second['payload']['seasonId']
assert first['saveRevision'] < second['saveRevision']
assert second['payload']['lifetimeTD'] > first['payload']['lifetimeTD']
expected = 'QA_INITIAL_STATE mode=continue coins={coins} paidRB=1 supply=1 td={lifetimeTD} runtimeStock=0'.format(**first['payload'])
assert expected in (d / 'continue-player.log').read_text(encoding='utf-8-sig')
result = {'build': run['build'], 'profileTag': run['profileTag'], 'verdict': '合格',
          'new': {k: first['payload'][k] for k in ('coins', 'lifetimeTD', 'lifetimeIncome')},
          'continue': {k: second['payload'][k] for k in ('coins', 'lifetimeTD', 'lifetimeIncome')},
          'spent': 60, 'revision': [first['saveRevision'], second['saveRevision']],
          'input': 'automatic normal UI events; real time; normal economy; no state injection',
          'limits': 'Boundary price/cap evidence in Unity tests; checksums/ranges separately decoded with production SaveCodec.'}
(d / 'verification.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
print(json.dumps(result, ensure_ascii=False))
