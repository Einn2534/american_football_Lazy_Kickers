# 制作・検証状態

更新: 2026-11-17 日本時間。仕様1.0の完成版1.0.0を制作中。**未完成、目標継続**。詳細はDocs/change-log.mdとEvidence/M*-verdict.md。

## 正本・固定環境

- 正本Docs/american_football_idle_spec_v1.txt（指定原本コピー、全748行読了）。適用F:/Unity/AGENTS.md。空フォルダから制作、既存ユーザー保存を保全。Gameplay MCPを他プロジェクトから導入しない。
- 最新版指定を優先し、着手時の最新正式安定版6000.6.9f1 (8c45277fb9c5)、ugui/TMP2.6.0・test-framework1.8.0・Pipeline1.0.0と推移依存を固定。Evidence/unity-release-selection.json。自動更新なし。内容1.0.0/セーブ形式1、minimumReaderLevel現在5（後工程6..8へ）。十進固定価格の雇用18,585,375/強化35,463,838を検算。基準PCはEvidence/reference-pc.json。
- 常駐headless Editor PID33872 / Pipeline7800（利用前に実在確認）。検証Playerは全て終了。過去CUAは物理Escapeで停止し指示通り終了した。必要なら新規CUAセッションで再開。

## 保存した工程配布物

| 工程 | 採用ビルド | 結果 |
|---|---|---|
| M0 | Builds/M0-1.0.0 | 日本語起動・物理終了クリック、4件合格 |
| M1 | Builds/M1.5-1.0.0 | 実600.001秒57TD/570コイン、初球2.003秒、UI開始から初TD9.925秒、16件合格 |
| M2 | Builds/M2.1-1.0.0 | 通常値で購入60/入金110/残50→別process再開→入金130/残70、48件合格 |
| M3 | Builds/M3.2-1.0.0 | 通常値L2入場167.479秒→OL3人/51block/10TD→L1帰還、入金630/消費382/残248、60件合格 |
| M4 | Builds/M4.1-1.0.0 | 構成fixtureでRB16TD/WR15TD追加、飛行中移動直後attack0、入金7210/購入済4150/残3060、75件合格 |
| M5 | Builds/M5.2-1.0.0 | 短縮境界4シーズン/3更新/4回目禁止、32TD/入金4176/最終1328、85件合格 |

- 各Evidence/M*-verdict.mdにcompile/Console/Build/全配布・ソース指紋/実Playerログ・実保存・PNG。M5.2採用ソース3f54afe4a4e8c7197eb0335b477982d661ee5059。最新EditMode79+PlayMode6=85/85、Consoleエラー/警告0。
- QA専用の通常Button.onClick自動入力を使用。通常値M1〜3とfixture M4/短縮M5を区別し、物理マウス証拠とは呼ばない。最終配布qaHarness=false必須。
- M5.2短縮は専用Verificationの目標1TD/1coin・守備0。通常マスター不変。実Player324.921秒、7中間＋最終保存を製品SaveCodecで検証、初回結果/確認/更新後/上限PNGを直接確認。初回79.2秒は通常優勝時間へ流用しない。Evidence/M5.2-M5-20261116165455/verification.json。
- 各工程のspawn_agent読み取り独立レビュー済み。M5.1の残コマンドによる結果画面停止不能と背面keyboard再開はM5.2で修正。M5.1は82件/ビルド成功でも未採用・工程不合格と保全。詳細M5-independent-review.md。完成前に改めて全体を独立レビュー。

## 現在M6: 不在・保存復旧

- 最初にSaveStore.ResolvePendingのHashFile/Read別呼出しを修正する。間の差替えで別データをSavedと誤認するP1（M6設計レビュー確認）。ReadSnapshotの同一hash/textへ統一し、確定後読取不能/差替え回帰を追加する。最終安全性の未解消指摘であり、M5を完成品・既知重大0と扱わない。
- M6要件: 直近300/60秒の基準収益、固定候補の最大8h/50%精算、保存成功後の結果、失敗中は購入/進行/他保存を停止。起動精算はContinueGameの事前running保存より先。同processは毎更新lastProcessedUtcで29秒＋600秒sleepを600秒だけ精算。paused異常終了/手動停止sleepは0、exitedは対象。通常値60分を実測する。
- ユーザー確認中（request_user_input_async送信済み、回答待ち）: 仕様18「accountedThroughUtcを実際の確定時刻まで進める」。JSONへReplace後UTCを事前に書けないため、保存直前UTCを記録し、精算結果中をpausedで永続化してI/O待ちを再精算しない案を提示。許容差/基準の指定も可能。ユーザーの「必要仕様変更は確認」に従い、回答まで時刻基準を独断確定しない。他のM6作業は進める。
- 設計レビュー担当/root/m1_readonly_reviewは終了。固定claim候補をStore.HasPendingとは別に保持し、Failedでも再計算や通常SaveSnapshotで旧財布を上書きしない。上限に実入金した額だけをwallet/lifetimeIncome/lifetimeOfflineIncomeへ加算し、TD/league/seasonIncome/onlineSeconds等を進めない。

## 残り・完成条件

- M6後、M7で全画面/Tab・keyboard/150%レイアウト、チュートリアル、実績15、応援、最終アートと音。現在の図形・工程文言・結果画面は仮段階で完成扱いしない。
- M8で通常値/不在なしのラン・パス・均等3方針の実時間通し、中央値4〜6h調整、1920x1080標準/味方200守備30の10分p95≤20msと最大構成1h非増大を実測。別Windows/EditorなしQA28の接続手段は未取得。同PC/fixture代替は禁止。他の実行可能必須作業を先に尽くす。
- Evidence/acceptance.csvの最終QA01〜28は全て未確認、Stage列の限定合格と区別。全条件/全QA/説明書・最終仕様・マスター・履歴・配布物/自己確認・最終独立レビュー/重大既知0が揃うまで完了にしない。公開ストア登録/販売は範囲外。
