# 実行ノート

最終更新: 2026-11-17 08:53 JST。**制作継続中・完成判定なし**。経緯と旧工程の詳細は Docs/execution-history-20261117.md、各Evidence/M*-verdict.md、Git履歴へ保全。

## 確定事項

- ユーザーの全仕様1.0完成条件を維持。日本語/オフライン/1人用、内容1.0.0、Win11。公開ストア/販売/仕様外追加なし。
- 最新版指定でUnity6000.6.9f1(8c45277fb9c5)固定。Packages lockあり。F:/Unity/AGENTS.md適用。通常の経済数値/価格/報酬/目標は一切変更していない。
- 承認済み精算規則: 固定quote、保存直前UTC、結果中paused。失敗時候補を維持し重要処理を停止、確定不明は実ファイル同一snapshot照合。破損/未来形式の自動上書き禁止。Docs/spec-decisions.md。
- テスト50件超で一度削除する追加指示: 128件時点で12ソース/assemblyをEditorから削除。旧ソース483fcf8/削除96fae9b。**現在Edit8+Play4=12件、全合格**。旧128合格を現版へ流用しない。今後も50件超でリセット。
- ユーザー実データは保全し検証はVerificationの新規固有プロフィールのみ。時刻変更/OSsleepは現在の実時間測定が全て終了するまで禁止。

## 稼働中（停止しない）

- 通常値・seed1・不在/応援0・全案内skipの3方針実Player。M7.8ソース0767ddfbd7b5e594c1e44640cb3dcece29ea576c。開始11/17 06:40:47 JST。30秒ごと最大5単品購入、方針別重みはTools/Run-PurchasePolicy.ps1/QaPurchasePolicy.cs。
  - run PID82476/session71385、pass PID82500/session41114、balanced PID84904/session49183。
  - Evidence/M7.8-Policy-{run,pass,balanced}-20261116214047。約129分、全L8、QA_FAILUREなし。完走/中央値はまだ未確認。
- 最大200/守備30/全Lv30/標準/1920x1080の実1h MemoryOnly: M7.12 PID88508、Evidence/M7.12-Performance-M7Menu-20261116232913、開始08:29 JST。
  - Win32 private/working値は正、Unityobjects2274/音源13/atlas1で採取中。memoryPassとframePassを分離。背景なので前面p95の合格に使わない。
  - 独立レビューで終了後0.3秒のrenderedFrames上乗せを発見。M7.13で終了時に固定する修正済み。M7.12はこの境界の制限を明記し、未補正値を厳密な境界合格にしない。
- M7.13短縮4シーズン/UI150%: Evidence/M7.13-M5-20261116234615、PID79896/session32714。通常masterは不変、全league目標1TD/1coin・守備0の明示境界。実時間優勝/性能へ流用禁止。倍率1/2表示済み。
- M7.14ビルド中 session6891。source69fa28a。完了後build JSON/指紋取得と新UI実Player再確認。

## 取得済みの主要証拠と限界

- M0〜M5の段階別配布物・限定完成判定を保持。M5.2/7.4短縮4シーズン、3更新/4回目禁止、各8製品Codec保存確認済み。通常値8リーグ実時間とは区別。
- M6.3境界10phaseは実Player/実保存/Codec32保存で照合。保存候補、上限実入金、再精算防止、破損/未来保全等。通常60分 Evidence/M6.3-M6H-20261116190024 は実3604.748秒/オンライン3600秒、342TD/3420coin、off0で合格。旧M6.2の途中終了は duration不合格で保全。
- M7.4通常UI→初TD10.211秒、3TD/入金32(応援+2)/支出30/財布2。タイトル設定→別Player起動→再開の財布/設定/精算origin検算と製品Codec4保存合格。
- M7.6最大UIは後検算で3画像が1920へ変化していたため不合格へ訂正。M7.8/7.12/7.13最大UIは対象全JSON/PNG1280x720/UI150%一致、文字overflow0/18px以上、全有効項目へ同一Tab関数到達、最大額収支検算合格。物理キー入力とは呼ばない。
- 最新最大UI: Evidence/M7.13-M7Menu-20261116234527。Polish: Evidence/M7.13-M7Menu-20261116234437。後者は明示L3/QB1/WR0/供給30境界→在庫50/8球描画→通常WR/OL購入→実投球2/捕球2/WR1TD、3TD90入金200支出、財布1000→890。Tools/verify_polish_run.py合格。4組の本体/backup計8保存を製品Codecで検証(Evidence/M7.13-completed-ui-codec.json)。
- 自作アート87slice/8背景/12SFX/2BGM/jingle、13固定音源、同種0.1秒集約/TD3音程/全体音量上限。元データ/生成スクリプト/ライセンスあり。構造・clip・mute接続確認済み。モデル音声入力非対応がtoolから返ったため聴感確認済みとはしない。
- M7.9部分性能177秒は前面1frame/途中入力、M7.10は前面準備301秒失敗。OS前面化要求拒否。背景17msを性能合格へ転用しない。
- 加速予測のみ: Evidence/policy-forecast-M7.5.json、run2.76/pass2.90/balanced2.78h。実測前に調整しない。変更が必要なら数値案/経済/既存save影響を具体化し、仕様変更はユーザー確認する。

## レビューと決定

- /root/m1_readonly_reviewの読み取り独立レビューを実施。設定の成功/失敗/不明確定、TitleprefsのsaveId/revision、foreground途中drag等を修正して再試験。
- 今回のP2: 倍率通知が待ち列で失効→表示開始から期限を数える修正、コード再読で解消。M7.13実表示確認中。
- 終了後render数上乗せ→M7.13で同時cutoffへ修正。新しい保存/経済/進行P1なしとの報告。レビューを実測の代用にしない。
- M7.14は展開した説明末尾をフォーカス時に見せ、狭い説明ボタンを横書きへ修正。次版証拠を遡って付けない。

## 未完了の必須作業

1. 最新UIの通常/最大額/在庫/役割不足・不足額・全画面/更新結果/エンディング、全15実績、応援連打/保持/移動/再開、mute/軽減経済一致の実Player結合。
2. M6実QA19: 実保存29秒後→実OSsleep600秒、停止と最小化の扱い。S3能力は確認、wake/権限は未確認。現測定終了後に行う。模擬clockやmainthread12秒sleepを代用にしない。
3. 通常3方針の完走/実保存/製品Codec/収支/初回優勝中央値4〜6h調整記録。現行中央値未確認。
4. 前面最大構成10分p95<=20ms、最大構成実1hのメモリ/ID/履歴/球の非増大判定。生CSV/全観測/登録計画/図で判断、正傾向等は未確認。
5. QA28 別Windows/Editorなし起動・新規・保存再開・終了。利用可能な別環境は未取得。同PC別folderで代用しない。他の可能作業を先に尽くす。
6. QA01〜28最終正本Evidence/acceptance.csvは全て未確認。Stage限定合格と区別。説明書、最終仕様/マスター/変更履歴/制限、非QA配布物/版一致/全指紋、UnityCompile/Console/Edit/Play/実Player、自己差分・証拠確認と最終の新規spawn読み取りレビュー。

全完成条件の証拠、QA全合格、既知重大0が揃うまで完了にしない。未阻害の必須作業が残る間は継続する。
