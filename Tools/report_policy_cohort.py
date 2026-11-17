"""Summarize observed real-time cohorts; keep old balance and model predictions separate."""
import argparse
import csv
import hashlib
import json
import math
import statistics
from decimal import Decimal
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('directories', nargs=3, type=Path)
p.add_argument('--output', required=True, type=Path)
a = p.parse_args()
read = lambda path: json.loads(path.read_text(encoding='utf-8-sig'))
sha = lambda path: hashlib.sha256(path.read_bytes()).hexdigest()
cohort = []
for directory in a.directories:
    verification = read(directory / 'verification.json')
    run = read(directory / 'run.json')
    result = read(directory / 'screens' / 'policy-result.json')
    state = read(directory / 'save.json')['payload']
    master = read(directory / 'production-master.json')
    assert verification['pass'] and not verification['smokeOnly'] and not run['smokeOnly']
    assert sha(directory / 'save.json').upper() == run['saveSha256']
    assert state['lifetimeOfflineIncome'] == state['offline']['claimSequence'] == 0
    assert state['tutorialAllSkipped'] and state['cheerCooldownRemaining'] == 0
    assert state['champion'] and state['firstEndingSeen'] and state['firstClearSeconds'] == result['firstClearSeconds']
    checkpoints = [read(directory / 'screens' / ('league-%d-save.json' % n))['payload'] for n in range(2, 9)]
    checkpoints.append(state)
    leagues = []
    entered = 0
    for index, checkpoint in enumerate(checkpoints):
        exited = checkpoint['onlineSeconds']
        league = checkpoint['leagues'][index]
        assert exited > entered and league['cleared']
        assert state['leagues'][index] == league
        leagues.append(dict(league=index+1, enteredOnlineSeconds=entered, exitedOnlineSeconds=exited,
                            durationSeconds=exited-entered, td=league['td'], coins=league['earnedCoins'],
                            tdPerMinute=league['td']*60/(exited-entered)))
        entered = exited
    purchases = list(csv.DictReader((directory / 'screens' / 'purchases.csv').open(encoding='utf-8-sig', newline='')))
    moments = [float(row['seconds']) for row in purchases]
    assert len(moments) == 379 and sum(int(row['cost']) for row in purchases) == 54049213
    exact_moments = [Decimal(row['seconds']) for row in purchases]
    gaps = [b-begin for begin, b in zip([Decimal(0)]+exact_moments, exact_moments)]
    long_waits = []
    for index, gap in enumerate(gaps):
        if gap >= 300:
            paid, levels = [0]*4, [0]*6
            for bought in purchases[:index]:
                (paid if bought['kind'] == 'Hire' else levels)[int(bought['index'])] += int(bought['count'])
            long_waits.append(dict(seconds=float(gap), previous=purchases[index-1] if index else None, next=purchases[index], paidHiresBeforeNext=paid, levelsBeforeNext=levels))
    slots = sorted(set(math.floor(moment/30) for moment in moments))
    slot_gaps = [30*(b-begin) for begin, b in zip(slots, slots[1:])]
    inputs = [directory / 'run.json', directory / 'save.json', directory / 'production-master.json', directory / 'verification.json', directory / 'screens' / 'purchases.csv']
    inputs += [directory / 'screens' / ('league-%d-save.json' % n) for n in range(2, 9)]
    cohort.append(dict(policy=run['policy'], build=run['build'], seed=run['seed'], supplyGrowth=master['rules']['supplyGrowth'],
                       firstClearSeconds=state['firstClearSeconds'], hostSeconds=run['hostElapsedSeconds'],
                       firstHireSeconds=moments[0], lastPurchaseSeconds=moments[-1],
                       maxPurchaseGapSeconds=float(max(gaps)), purchaseWaitsAtLeast300Seconds=long_waits,
                       thirtySecondSlotsWithPurchases=len(slots), medianPurchasedSlotGapSeconds=statistics.median(slot_gaps),
                       maxPurchasedSlotGapSeconds=max(slot_gaps), allMaxToFirstClearSeconds=state['firstClearSeconds']-moments[-1],
                       l1Through3OnlineSeconds=checkpoints[2]['onlineSeconds'], leagues=leagues,
                       inputs=[dict(path=path.as_posix(), sha256=sha(path)) for path in inputs]))
assert {r['policy'] for r in cohort} == {'run', 'pass', 'balanced'}
assert len({(r['build'], r['supplyGrowth'], r['seed']) for r in cohort}) == 1
median = statistics.median(r['firstClearSeconds'] for r in cohort)
report = dict(build=cohort[0]['build'], supplyGrowth=cohort[0]['supplyGrowth'], seed=cohort[0]['seed'],
              medianFirstClearSeconds=median, medianFirstClearHours=median/3600,
              targetHours=[4, 6], meetsAdjustmentTarget=4*3600 <= median <= 6*3600,
              runs=cohort, limits='Observed one-seed cohort. Rates include the online wait for the next ordinary league-move decision. No offline/cheer. Tail after all purchases are maxed is reported separately, not called unaffordable purchase wait. Later approved supply and model forecasts are not measured by this report. Failure-reason/OL-hold/ball-wait time series were not recorded in this cohort.')
a.output.mkdir(parents=True, exist_ok=True)
(a.output / 'cohort.json').write_text(json.dumps(report, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
names = {'run':'ラン中心', 'pass':'パス中心', 'balanced':'均等'}
lines = ['# 通常値3購入方針の実測記録', '',
         '対象: %s / 供給成長率%.2f / seed%d / 応援0・不在報酬0・案内全スキップ。各30秒枠で最大5単品購入。' % (report['build'], report['supplyGrowth'], report['seed']), '',
         '初回優勝中央値は%.3f時間。4〜6時間の調整目標は%s。新しい承認値の実測と混同しない。' % (median/3600, '範囲内' if report['meetsAdjustmentTarget'] else '範囲外'), '',
         '| 方針 | 初回優勝h | L1〜3分 | 最初の増員秒 | 最大購入間隔秒 | 購入完了後〜優勝秒 |',
         '|---|---:|---:|---:|---:|---:|']
for row in cohort:
    lines.append('|%s|%.3f|%.2f|%.2f|%.2f|%.2f|' % (names[row['policy']], row['firstClearSeconds']/3600, row['l1Through3OnlineSeconds']/60, row['firstHireSeconds'], row['maxPurchaseGapSeconds'], row['allMaxToFirstClearSeconds']))
lines += ['', '各方針とも379購入、支出54,049,213コイン。購入間隔は最初の待ちを含む実CSVの差。全購入が上限に達した後の待ちは資金不足と区別した。5分以上はDecimalの実CSV差で判定し、内訳をcohort.jsonへ残す。', '',
          '| 方針 | リーグ | 滞在オンライン分 | TD | TD/分 | 獲得コイン |', '|---|---:|---:|---:|---:|---:|']
for row in cohort:
    for league in row['leagues']:
        lines.append('|%s|L%d|%.2f|%d|%.2f|%d|' % (names[row['policy']], league['league'], league['durationSeconds']/60, league['td'], league['tdPerMinute'], league['coins']))
lines += ['', '滞在は入場から次の入場（L8は最終保存）までのオンライン時間で、目標達成後の次の操作待ちを含む。初回優勝時刻は別に保存されたfirstClearSecondsを用いる。1 seedずつの3方針であり、seed母集団の分布ではない。', '',
          '失敗理由・OL拘束時間・球待ちの個別時系列はこの旧コホートでは採取していない。未観測の値を推測で補わない。入力ファイルのSHA256と全リーグ明細はcohort.jsonへ記録。']
(a.output / '通し確認記録.md').write_text('\n'.join(lines)+'\n', encoding='utf-8')
print(json.dumps(dict(build=report['build'], supplyGrowth=report['supplyGrowth'], medianHours=median/3600, meetsTarget=report['meetsAdjustmentTarget'], output=str(a.output)), ensure_ascii=False))
