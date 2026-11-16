import argparse
import calendar
import hashlib
import json
import re
from datetime import datetime
from decimal import Decimal, ROUND_FLOOR, getcontext
from pathlib import Path

getcontext().prec = 60
p = argparse.ArgumentParser()
p.add_argument('directory', type=Path)
a = p.parse_args()
d = a.directory
read = lambda path: json.loads(path.read_text(encoding='utf-8-sig'))
sha = lambda path: hashlib.sha256(path.read_bytes()).hexdigest().upper()
def utc_seconds(value):
    match = re.fullmatch(r'(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(?:\.(\d+))?Z', value)
    assert match, value
    return Decimal(calendar.timegm(datetime.strptime(match[1], '%Y-%m-%dT%H:%M:%S').timetuple())) + Decimal('0.'+(match[2] or '0'))

run = read(d/'run.json')
expected_names = {'cap','duplicate','repeat','retry','rollback','corrupt','future','both-corrupt','reset-future','wake-quit'}
assert {r['name'] for r in run['records']} == expected_names
summaries = []
for record in run['records']:
    name = record['name']
    phase = d/name
    assert record['exitCode'] == 0
    for filename, digest in record['initialHashes'].items():
        assert sha(phase/('initial-'+filename)) == digest
    for filename, digest in record['finalHashes'].items():
        assert sha(phase/('final-'+filename)) == digest
    log = (phase/'player.log').read_text(encoding='utf-8-sig')
    assert not re.search(r'QA_FAILURE|QA_SETUP_FAILED|Exception:', log)
    if name == 'duplicate':
        assert 'duplicate=True' in log
        summaries.append({'phase':name,'result':'second owner rejected and exited'})
        continue
    if name in ('future','both-corrupt'):
        assert record['initialHashes']['save.json'] == record['finalHashes']['save.json']
        assert record['initialHashes']['save.bak'] == record['finalHashes']['save.bak']
        assert ('status=Future' if name == 'future' else 'status=Corrupt') in log
        assert 'canContinue=False' in log
        summaries.append({'phase':name,'result':'main and backup preserved byte for byte'})
        continue
    final = read(phase/'final-save.json')
    s = final['payload']
    assert s['lastSessionState'] == 'exited'
    archives = {sha(path) for path in (phase/'archives').glob('*.json')}
    if name == 'reset-future':
        assert record['initialHashes']['save.json'] in archives
        assert record['initialHashes']['save.bak'] in archives
        assert 'action=ConfirmNewGame' in log
        assert final['saveId'] != read(phase/'initial-fixture-valid-save.json')['saveId']
        assert s['coins'] == s['lifetimeIncome'] == s['lifetimeTD']*10
        assert s['paidHires'] == [0]*4 and s['levels'] == [0]*6
        summaries.append({'phase':name,'result':'confirmed new game; both originals archived','coins':s['coins']})
        continue
    initial = read(phase/('initial-save.bak' if name == 'corrupt' else 'initial-save.json'))
    b = initial['payload']
    assert initial['saveId'] == final['saveId'] and b['seasonId'] == s['seasonId']
    assert s['paidHires'] == b['paidHires'] == [3,0,0,0]
    assert s['levels'] == b['levels'] == [0]*6 and s['currentLeague'] == 1
    quotes = sorted((read(path) for path in (phase/'screens').glob('offline-quote-*.json')), key=lambda q:q['claimSequence'])
    assert quotes
    credited = 0
    for q in quotes:
        sequence = q['claimSequence']
        claim = read(phase/'screens'/('offline-claim-%s-save.json'%sequence))['payload']
        seconds = Decimal(q['eligibleSeconds'])
        elapsed = utc_seconds(q['endUtc'])-utc_seconds(q['originUtc'])
        assert seconds == (Decimal(0) if q['clockReversed'] or q['paused'] else min(Decimal(28800),max(Decimal(0),elapsed)))
        # M6.3 quotes retain their original exact rate even after a later rollback
        # correctly discards the saved samples. Older evidence predates these fields.
        rate = q if 'baseRateDenominatorTicks' in q else claim['offline']
        amount = Decimal(0) if q['clockReversed'] or q['paused'] else (
            Decimal(rate['baseCoinsNumerator'])*20*seconds/2/rate['baseRateDenominatorTicks'] if rate['baseRateDenominatorTicks'] else Decimal(q['rate'])*seconds/2)
        expected = min(int(amount.to_integral_value(rounding=ROUND_FLOOR)),9000000000000000-q['beforeCoins'])
        assert q['coins'] == expected
        assert claim['lastSessionState'] == 'paused' and claim['offline']['claimSequence'] == sequence
        assert claim['coins']-q['coins'] == q['beforeCoins']
        credited += q['coins']
        online = (claim['lifetimeTD']-b['lifetimeTD'])*10
        assert claim['coins'] == b['coins']+credited+online
        assert claim['lifetimeIncome'] == b['lifetimeIncome']+credited+online
        assert claim['lifetimeOfflineIncome'] == b['lifetimeOfflineIncome']+credited
    if name == 'wake-quit':
        assert 'QA_M6_REAL_MAIN_THREAD_SUSPEND seconds=12' in log
        assert 'source=native-quit-request' in log
        assert s['offline']['claimSequence'] == b['offline']['claimSequence']+2
        if len(quotes) == 1:  # M6.1 ended in the native quit callback before its next QA Update.
            match = re.search(r'INTERRUPTION_SETTLEMENT seconds=([\d.]+) paused=False coins=(\d+)', log)
            assert match and Decimal(match[1]) >= 12
            rate = s['offline']
            expected = int((Decimal(rate['baseCoinsNumerator'])*20*Decimal(match[1])/2/rate['baseRateDenominatorTicks']).to_integral_value(rounding=ROUND_FLOOR))
            assert int(match[2]) == expected
            credited += expected
        else:
            assert len(quotes) == 2
    if name == 'cap': assert quotes[0]['coins'] == 57600
    if name == 'repeat': assert quotes[0]['coins'] < 100 and Decimal(quotes[0]['eligibleSeconds']) < 60
    if name == 'rollback': assert quotes[0]['clockReversed'] and quotes[0]['coins'] == 0
    if name == 'retry':
        assert 'QA_M6_WRITE_FAILURE_VISIBLE coins=1095' in log
        assert sha(phase/'screens/before-offline-retry-save.json') == record['initialHashes']['save.json']
        amounts = re.findall(r'QA_M6_QUOTE seq=1 coins=(\d+)', log)
        assert len(amounts) >= 2 and len(set(amounts)) == 1
    if name == 'corrupt': assert record['initialHashes']['save.json'] in archives
    online = (s['lifetimeTD']-b['lifetimeTD'])*10
    assert s['coins'] == b['coins']+credited+online
    assert s['lifetimeIncome'] == b['lifetimeIncome']+credited+online
    assert s['lifetimeOfflineIncome'] == b['lifetimeOfflineIncome']+credited
    assert s['leagues'][0]['earnedCoins'] == b['leagues'][0]['earnedCoins']+online
    assert s['seasonIncome'] == b['seasonIncome']+online
    assert s['coins'] == s['lifetimeIncome']-105
    summaries.append({'phase':name,'offlineCredited':credited,'onlineCredited':online,'coins':s['coins'],'income':s['lifetimeIncome']})
result = {'build':run['build'],'verdict':'合格','phases':summaries,
          'limits':'Explicit time/income fixtures and normal UI events. Wake test is a real 12-second main-thread suspension, not an OS sleep. Does not prove normal-value hour, performance, physical mouse input or another Windows environment.'}
(d/'verification.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(result,ensure_ascii=False))
