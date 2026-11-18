"""Export approved specification and current masters; never declares release acceptance."""
import csv
import hashlib
import io
import json
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Docs' / 'ReleaseReference'
OUT.mkdir(parents=True, exist_ok=True)
original = ROOT / 'Docs' / 'american_football_idle_spec_v1.txt'
master = ROOT / 'Assets' / 'Resources' / 'Data' / 'game-config.json'
config = json.loads(master.read_text(encoding='utf-8-sig'))
assert config['contentVersion'] == '1.0.0' and config['saveReaderLevel'] == 8
assert config['rules']['supplyGrowth'] == 1.10
text = original.read_text(encoding='utf-8-sig')
changes = [
    ('基準画面1920×1080では、上部100pxに財布・リーグ・収益、中央左1380×830pxにフィールド、右側500pxにチームと設備、下部150pxに目標・応援・通知を配置する。1280×720では同じ比率を基準に、右パネルをタブ式で表示する。フィールドをUIで覆わない。',
     '2026-11-18承認の見た目改修により、上部に財布・リーグ・収益と進捗、中央にフィールド、下部にチーム・設備・リーグの購入帯を置く。通常幅は役割4列、狭い実幅または論理幅では2列とスクロールを使う。UI100/125/150%で日本語18px・重要金額22px以上の基準を維持する。案内はタブと購入一覧の間の専用行に置く。表示中もフィールド全体と購入操作へアクセスできる。'),
    ('フィールドは論理座標100対60の縦横比を保って表示枠へ収める。メインのメニューボタンから「記録と実績」「遊び方」「設定」「シーズン更新」を開ける。シーズン更新は優勝後に有効になり、結果画面を閉じた後もここから再び開ける。',
     'フィールドは表示枠いっぱいへ描画し、論理座標100対60・3レーンは不変とする。選手の絵の寸法と装飾オフセットは表示専用で、動作や得点判定に使わない。メインのメニューボタンから「記録と実績」「遊び方」「設定」「シーズン更新」を開ける。シーズン更新は優勝後に有効になり、結果画面を閉じた後もここから再び開ける。役割の現在値と次Lv値は「説明」で下部のスクロール面へ表示し、戻る/Escで購入一覧へ戻れる。'),
    ('Unity 6.3 LTS系の安定パッチとC#。着手時にパッチ番号とパッケージを固定する[2]。',
     'Unity 6000.6.9f1 (8c45277fb9c5)とC#。ユーザーの最新版指定により着手時の最新正式安定版へ固定。パッケージはPackages/manifest.jsonとpackages-lock.jsonで固定する。'),
    ('供給速度は0.5×1.12の供給レベル乗', '供給速度は0.5×1.10の供給レベル乗'),
    ('成功時はaccountedThroughUtcを実際の確定時刻まで進め、停止していた精算待ち時間も再受取の対象から除く。',
     '成功時のaccountedThroughUtcには保存内容を確定する直前のUTCを記録する。計算終了時刻と金額は初回に固定し、再試行では金額を変えず保存直前UTCだけを更新する。候補をlastSessionState=pausedで保存し、結果表示中も停止することでI/O待ち・結果表示時間の二重精算を防ぐ。'),
    ('Unity 6.3 LTSの安定パッチを1本に固定し、ProjectVersionとパッケージのロック情報を管理する[2]。',
     'Unity 6000.6.9f1 (8c45277fb9c5)を固定し、ProjectVersionとパッケージのロック情報を管理する。'),
    ('供給Lv30は約14.98球／秒。', '供給Lv30は約8.72球／秒。'),
]
for before, after in changes:
    assert text.count(before) == 1, before
    text = text.replace(before, after)
header = ('承認変更反映版・仕様1.0／内容1.0.0\n'
          '受入未完了。完成版の出荷承認やQA全合格を意味しない。\n'
          '原文は../american_football_idle_spec_v1.txtで保全。変更理由・承認は../spec-decisions.md。\n'
          'Unity版、精算確定時刻、供給成長率と2026-11-18のUI配置見直しを承認に従い反映し、関連する供給Lv30の算出例を更新。\n'
          '原文末尾のUnity 6.3参考URLは原文参照記録として維持。\n\n')
(OUT / '仕様1.0_承認変更反映.txt').write_text(header + text, encoding='utf-8')
(OUT / 'game-config.json').write_bytes(master.read_bytes())

def write_csv(name, rows):
    data = io.StringIO(newline='')
    writer = csv.writer(data)
    writer.writerows(rows)
    (OUT / name).write_text(data.getvalue(), encoding='utf-8-sig', newline='')

write_csv('価格.csv', [['区分', 'ID', '購入前の有料人数またはLv', '単品価格']] + [
    [kind, item['id'], index, price]
    for key, kind in [('roles', '増員'), ('upgrades', '強化')]
    for item in config[key] for index, price in enumerate(item['prices'])])
for key in ['roles', 'upgrades', 'leagues', 'achievements', 'defenses']:
    (OUT / (key + '.json')).write_text(json.dumps(config[key], ensure_ascii=False, indent=2) + '\n', encoding='utf-8')

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

paths = [p for p in OUT.iterdir() if p.is_file() and p.name != 'reference-manifest.json']
manifest = dict(
    generatedUtc=datetime.now(timezone.utc).isoformat(), build=config['buildNumber'],
    contentVersion=config['contentVersion'], status='受入未完了・完成判定なし',
    originalSpecSha256=digest(original), gameMasterSha256=digest(master),
    approvedChanges=[dict(before=b, after=a) for b, a in changes],
    files=[dict(path=p.name, bytes=p.stat().st_size, sha256=digest(p)) for p in sorted(paths)],
    limits='Current approved reference export, not a final binary or acceptance certificate. Regenerate after any approved master change.')
(OUT / 'reference-manifest.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print('Approved specification and master exported for', config['buildNumber'], '; acceptance remains incomplete.')
