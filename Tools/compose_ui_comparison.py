"""Assemble source/before/after evidence; does not edit game assets or certify Player QA."""
import argparse
import hashlib
import html
import json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT=Path(__file__).resolve().parents[1]
E=ROOT/'Evidence/UIRefresh'
p=argparse.ArgumentParser();p.add_argument('--build-number',default='M8.2');build=p.parse_args().build_number
cases=[
 ('main-1080','reference/steam-08.jpg','before-full-1080/team.png',f'{build}-r2-1080/team.png','画面構成・購入帯・情報密度','本家の通常メイン画面。競技と進行状態は異なる。'),
 ('team-720','reference/steam-09.jpg','before-full-720-150/team.png',f'{build}-r2-720-150/team.png','チームと購入導線','本家の購入帯。720p/UI150%で4列から2列へ切り替える。'),
 ('league-720','reference/steam-03.jpg','before-full-720-150/league.png',f'{build}-r2-720-150/league.png','リーグ一覧・枠・配色','本家のランキングと本作の8リーグは別仕様。見出しと行の階層を比較。'),
 ('maximum-720','reference/steam-00.jpg','before-M7.20-max-720-150/team.png',f'{build}-r2-max-720-150/team.png','選手・フィールド・保持/ブロック','本作はL8/200味方/30守備/Lv30/財布上限を注入。本家の人数は未計数。動作中の識別/性能は未確認。'),
 ('title-720','reference/trailer-06.jpg','before-title-720-150/title.png',f'{build}-r2-title-720-150/title.png','タイトルとアートの連続性','公式動画のロゴ画面をスタイル参照。本家タイトルメニューと同じ画面という主張ではない。'),
]
more=[('equipment','設備'),('records','記録と実績'),('help','遊び方'),('settings','設定'),('pause','一時停止'),
      ('role0-explanation','役割説明'),('guidance','案内'),('champion','優勝'),('season-confirmation','シーズン更新確認'),
      ('offline-result','不在結果'),('save-error','保存エラー'),('save-retried','保存再試行')]
for name,label in more:
 cases.append((name,'reference/steam-03.jpg',f'before-full-720-150/{name}.png',f'{build}-r2-720-150/{name}.png',label,
               '本家の同一補助画面は公開一次資料で未確認。銀枠/見出し/配色のみのスタイル参照。優勝/不在/エラーは明示fixtureで通常進行ではない。'))
out=E/(build+'-comparison');out.mkdir(exist_ok=True)
rows=[];manifest=[]
for key,source,before,after,title,note in cases:
 paths=[E/source,E/before,E/after]
 assert all(x.is_file() for x in paths),paths
 board=Image.new('RGB',(1920,410),'#172019');d=ImageDraw.Draw(board)
 for i,(path,label) in enumerate(zip(paths,['OFFICIAL PUBLIC REFERENCE','BEFORE: M7.20 / EDITOR FIXTURE',f'AFTER: {build} / EDITOR FIXTURE'])):
  im=Image.open(path).convert('RGB');im.thumbnail((640,360));x=i*640+(640-im.width)//2;y=(360-im.height)//2
  board.paste(im,(x,y));d.text((i*640+12,368),label,fill='white')
 d.text((12,392),'Supplementary comparison only. NOT Player acceptance. Full-resolution originals linked in index.html.',fill='#e9c46a')
 result=out/(key+'.jpg');board.save(result,quality=93)
 cells=''.join(f'<td><a href="../{html.escape(v)}"><img src="../{html.escape(v)}" loading="lazy"></a></td>' for v in [source,before,after])
 rows.append(f'<section><h2>{html.escape(title)}</h2><p>{html.escape(note)}</p><table><tr><th>本家・公開一次資料</th><th>改修前 M7.20 / Editor</th><th>改修後 {html.escape(build)} / Editor</th></tr><tr>{cells}</tr></table><p><a href="{key}.jpg">対応比較画像</a></p></section>')
 manifest.append(dict(key=key,source=source,before=before,after=after,note=note,
  files=[dict(path=x.relative_to(ROOT).as_posix(),sha256=hashlib.sha256(x.read_bytes()).hexdigest()) for x in paths+[result]]))
page='<!doctype html><html lang="ja"><meta charset="utf-8"><title>'+build+' UI比較</title><style>body{background:#172019;color:#f0f0dc;font:16px/1.6 sans-serif;margin:24px}a{color:#f4d46e}table{table-layout:fixed;width:100%;border-collapse:collapse}td,th{width:33.33%;padding:6px;border:1px solid #728579}img{width:100%;height:auto}section{margin:36px 0}p{max-width:1100px}</style><h1>'+build+' 本家 / 改修前 / 改修後</h1><p>ゲーム本体への公式素材の転用はありません。各画像をクリックすると原寸を表示します。補助Editorレンダーであり、実Player・通常進行・物理入力・保存再開・描画性能の合格ではありません。fixture条件と保存結果は各PNGと同名のJSONに記録しています。</p><p>一次資料: <a href="https://store.steampowered.com/app/4613890/Lazy_Kickers/">開発者のSteam</a> / <a href="https://sos.itch.io/lazy-kickers">開発者itch.io</a>。各URLとSHAは ../reference/source-manifest.json。</p>'+''.join(rows)+'</html>'
(out/'index.html').write_text(page,encoding='utf-8')
(out/'manifest.json').write_text(json.dumps(dict(build=build,scope='Supplementary sourced visual comparison; Player and final acceptance unverified',cases=manifest),ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print('Created',len(cases),'sourced comparison groups:',out/'index.html')
