"""実PlayerのM1実測ログを検査。論理加速のテスト結果から実時間を推測しない。"""
import argparse
import json
import re
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('--log', default='Evidence/M1-player-10min.log')
parser.add_argument('--output', default='Evidence/M1-realtime-verification.json')
parser.add_argument('--require-click-timing', action='store_true')
args = parser.parse_args()
source = Path(args.log)
text = source.read_text(encoding='utf-8-sig', errors='replace')
pattern = re.compile(r'(M1_FIRST_TD|M1_HEARTBEAT|M1_EXIT) wall=([0-9.]+) sim=([0-9.]+) td=(\d+) coins=(\d+) stock=(\d+) active=(\d+)')
rows = [dict(event=m[0], wall=float(m[1]), simulation=float(m[2]), td=int(m[3]),
             coins=int(m[4]), stock=int(m[5]), active=int(m[6])) for m in pattern.findall(text)]
failures = []
first = next((row for row in rows if row['event'] == 'M1_FIRST_TD'), None)
build_match = re.search(r'M1_NEW_GAME build=(\S+)', text)
click_match = re.search(r'FIRST_TD_FROM_NEW_GAME_CLICK seconds=([0-9.-]+)', text)
click_seconds = float(click_match[1]) if click_match else None
if args.require_click_timing and first and (click_seconds is None or not 0 < click_seconds <= 12):
    failures.append('新規開始クリックからの初TD実測がない、または12秒を超過')
if text.count('M1_NEW_GAME') > 1:
    failures.append('同じログに複数の実測セッションがあります')
if re.search(r'Exception:|error CS\d+', text):
    failures.append('実Playerの例外を検出')
if first and not (0 < first['wall'] <= 12 and first['td'] == 1 and first['coins'] == 10):
    failures.append('初TDの時間または経済値が不一致')
previous = None
for row in rows:
    if not (0 <= row['stock'] <= 50 and 0 <= row['active'] <= 1 and row['coins'] == row['td'] * 10):
        failures.append('在庫・攻撃上限またはTDと入金が不一致')
    if abs(row['wall'] - row['simulation']) > .25:
        failures.append('無操作連続進行中の実時間と論理時間が乖離')
    if previous and (row['wall'] < previous['wall'] or row['td'] < previous['td']):
        failures.append('時系列が逆行')
    previous = row
heartbeats = [row for row in rows if row['event'] == 'M1_HEARTBEAT']
for i, row in enumerate(heartbeats):
    if abs(row['wall'] - (i + 1) * 60) > 1:
        failures.append('1分ごとの連続証拠が欠落')
complete = first is not None and len(heartbeats) >= 10 and heartbeats[9]['wall'] >= 600
if complete and heartbeats[9]['td'] != 57:
    failures.append('600秒の独立計算期待値57TDと不一致')
result = dict(build='1.0.0/'+(build_match[1] if build_match else 'M1'), log=str(source), normalValues=True, randomDraws=False,
              verdict='不合格' if failures else ('合格' if complete else '未確認'),
              scope='M1の初TDと通常値・無操作10分。全QA/性能/保存の合格を意味しない',
              firstTD=first, clickToFirstTDSeconds=click_seconds, latest=rows[-1] if rows else None,
              minutesRecorded=len(heartbeats), failures=failures)
Path(args.output).write_text(json.dumps(result, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(json.dumps(result, ensure_ascii=False, indent=2))
raise SystemExit(1 if failures else 0)
