# 制作・検証状態

更新: 2026-11-17（日本時間）。目標は仕様1.0の全条件を満たす完成版1.0.0。**未完成／目標継続中**。

## 正本・固定環境

- 仕様原文: `Docs/american_football_idle_spec_v1.txt`（全748行読了、ユーザー指定原本をコピー）。ユーザー指示を文書内指示より優先。
- 適用規則: `F:/Unity/AGENTS.md`。着手時は空フォルダ、プロジェクト固有AGENTSなし。既存ユーザーデータを変更しない。Gameplay MCPを他プロジェクトから展開しない。
- 最新版指定の追記を優先し、公式で確認した最新正式安定版 **6000.6.9f1 (8c45277fb9c5)** に固定。根拠: `Evidence/unity-release-selection.json`、https://unity.com/releases/editor/whats-new/6000.6.9f1 。以降の自動更新なし。
- uGUI/TMP 2.6.0、Test Framework1.8.0、Pipeline1.0.0と推移依存をロック。基準PC: `Evidence/reference-pc.json`（i7-12700F / RTX3080 / 約32GB / Windows11 Home26200）。性能は未判定。
- 版表示は内容1.0.0、セーブ形式1、工程番号を追加表示。価格は十進生成した固定配列。全雇用18,585,375・全強化35,463,838の検算一致。

## 完了した工程

- **M0合格**: 固定版のWindows起動、日本語画面、版表示、終了クリックとウィンドウ消失を実Playerで確認。`Builds/M0-1.0.0`、`Evidence/M0-verdict.md`、EditMode3/3・PlayMode1/1、ライブConsoleエラー/警告0。M0ソースcommit `d08c675`。
- 初回TMP不足、builtinリソースインポートの実パス問題、PackageInfo型衝突は解消。失敗ログを別名保全。M0の全配布manifestはM0コミットからソースを捕捉した `M0-provenance.json`。

## M1・M2 完了／現在M3へ移行

- 20Hz、供給、RB、攻撃IDと160球プール、TD一意確定、再出発、財布を実装。仮図形・工程文言はM7までに置換し、完成品と扱わない。
- 旧M1の実時間10分は **56TD/560コイン**、期待57TDに不一致。floatの0.6秒が13tickに延びる不具合を発見してdoubleへ修正。旧版の不合格ログを保全。仕様値や期待値を緩めていない。
- M1.2: 構成異常チェックと新規開始UIイベント起点の計測を追加。M1.3: 待機時間精度を修正。M1.4: QA限定の通常UI開始イベント自動起動を追加。非表示Playerは撮影できず、表示ありへ切替。M1.5: シーン遷移前のフレーム時間を持ち込まない単調時計へ修正。理由と経済/保存影響は `Docs/change-log.md`。
- **現在の検証ビルド M1.5**: `Builds/M1.5-1.0.0/FootballIdle-1.0.0.exe`。ソースcommit `30c99f91f3f71caa056cc0fdc69359d5d66251e2`。EditMode14 + PlayMode2 =16/16合格 (`M1.5-alltests.json`)、コンパイル成功・Console0 (`M1.5-compile.json` / `M1.5-console-status.json`)。`M1.5-build.json`、全配布ハッシュ `M1.5-provenance.json`。
- **M1合格**: `Evidence/M1-verdict.md`。実Player600.001秒で57TD/570コイン、在庫50、初球2.003秒、UI開始イベントから初TD9.925秒。`M1.5-player-10min.log`、`M1.5-realtime-verification.json`（合格）、`M1.5-run.json`（終了605.018秒/exit0）、初TD/10分画像を直接確認。Player33444と監視session23366は終了済み。
- 起動は `Tools/Run-M1Validation.ps1 -BuildNumber M1.5`。通常値・実時間・通常のNewGame button.onClickを1回呼ぶ **automatic-ui-event** であり物理クリックではない。QAは時間/コイン/進捗を改変しない。`LAZYKICKERS_QA`なしの通常ビルドには含めず、最終配布はqaHarness=false必須。初TD/600秒撮影、605秒で正常終了予定。
- 完了後に `python Tools/verify_m1_log.py --log Evidence/M1.5-player-10min.log --output Evidence/M1.5-realtime-verification.json --require-click-timing`、画像の直接確認、終了コードを確認する。600秒57TD/570コイン、在庫50以下・攻撃0/1を期待。未実行のログは未確認とする。
- 旧Player50304/67532/63844/67384は自分の実パス一致を確認して終了済み。セーブ機能導入前でユーザー保存データへの操作なし。常駐headless Editor PID33872 / Pipeline7800（利用前に実在確認）。

## レビュー・残作業

- 読み取り専用独立レビュー `m1_readonly_review` を実施。構成検証・計測起点・テスト名・配布ハッシュの指摘を解消。再レビューでfloat修正、QAが時計/経済を迂回しないこと、通常ビルドへの混入防止を確認。`Evidence/M1-independent-review.md`。M1.5単調時計修正は回帰テストで検証。全ゲーム完成前に改めて独立レビューを行う。
- **M2合格**: 全購入共通処理（1/10/MAX・上限/解放/残高再確認）、増員・強化、保存基盤・30秒自動保存・終了と再開。QA10/11と実ファイル再開を検証して工程ビルドを残す。M4合格、M5へ移行。M6〜M8は未着手。保存設計は `Docs/save-transaction-design.md`。重要操作は保存成功後にメモリ確定し、破損/未来形式を自動上書きしない。
- M2.1実装済み部分: EconomyService・GameSession入力列、追加RBが既存の球を消さず増える処理、全保存DTO、SaveCodec/SaveStore、プロフィール排他、Titleの新規確認/続き/保存場所、購入画面・設備・保存して終了。M2.1配布ビルドを保存済み。実Playerの新規75秒で11TD・110入金・60消費・残50、別プロセス再開初期値一致、20秒後13TD・130入金・残70。両保存のSaveCodec検証合格。`Evidence/M2-verdict.md`と`M2.1-M2-20261116155909`。
- M2テスト: EditMode46 + PlayMode2 =48/48合格 (`Evidence/M2-alltests.json`)、コンパイル成功・Consoleエラー警告0 (`M2-ui-compile.json` / `M2-console-status.json`)。価格比較全10品目、残高/上限、実ファイル書込/置換/退避失敗、確定後エラー、確定不明凍結、未来/未知形式、2MB/深さ上限、Read直後差替え、バックアップ復旧、二重所有を含む。
- M2独立レビューでP1分類不能本体の誤復旧、P2壊れたbackupで正常mainの再開不能、P1読取と分類Hashの競合を発見し回帰ケース付きで修正。再レビューで解消確認済み (`M2-independent-review.md`)。後工程保存はminimumReaderLevelを3..8へ上げて旧工程から保護すること。値/版の意味はDocs/change-log.md。
- QA01〜QA28の最終判定は全て未確認。M1の境界テストを全ゲームの証拠へ流用しない。QA03はM3で実タックル経路への境界注入を検証（守備x100を置くfixtureであり通常配置の実時間接触ではない）。
- 別Windows環境への接続なし。QA28の同一PC代用は禁止。他の実行可能な必須作業を先に尽くす。
- CUAはユーザーの物理Escapeで繰り返し停止した。指示どおり各該当ターンのUI操作を停止。必要な実UI操作を再開するときは新しいセッションと最新ウィンドウを使う。現在はコード内の検証機能で実Player測定を継続している。

## M3 合格／現在M4へ移行

- 守備3種の配置/追跡、OL予約/拘束/休憩/耐性、突破乱数と1攻撃最大30守備履歴、L1クリア→L2解放、保存成功後の無料移動とOL永続解放を実装。パス妨害はM4。仮図形と工程説明はM7までに置換。
- 採用候補M3.2ソース `20fc36f8a0a7b96c27b8870b47d4c1293721974e`。`Builds/M3.2-1.0.0`、全配布/ソース指紋 `Evidence/M3.2-provenance.json`。EditMode58+PlayMode2=60/60、コンパイル成功、Console0 (`M3.2-alltests.json` / `M3.2-compile.json` / `M3.2-console-status.json`)。
- 独立レビューの既クリアリーグから後工程の次リーグを解放できない反例、8秒の予約期限丸めを修正し回帰済み。財布上限時に実入金以上を収益に入れる自己指摘も修正。通常値は不変。再レビューで解消確認済み (`Evidence/M3-independent-review.md`)。履歴はDocs/change-log.md。
- seed12345・1200シミュ秒でOLなし269TD、OL3人364TD/ブロック1453。実時間性能の代用にしない。
- M3.1通常値Player完走: L2入場167.481秒、OL3人購入、ブロック51/L2TD10、L1帰還、保存終了exit0。最終53TD/総入金630/消費382/残248。`Evidence/M3.1-M3-20261116161224/verification.json`。修正前の補助証拠として保全。初回ビルドはコンパイル中の発行で失敗し、待機後成功。失敗ログも保全。
- **M3.2合格**: `Evidence/M3-verdict.md`。通常値/実時間/通常UIイベントのPlayerは227.859秒で正常終了exit0、L2入場167.479秒、ブロック51/L2TD10、帰還後3TD追加、最終53TD/総入金630/消費382/残248。`Evidence/M3.2-M3-20261116161703/verification.json`、実保存のSaveCodec検証・画像直接確認も合格。Player11140/監視session11684は終了済み。QA08のパス妨害分はM4で追加する。
- M6保存監査で、ResolvePendingの指紋/内容読取もReadSnapshotでまとめられるか確認する（分類読取は同一バイト対応済み）。現段階のcooperativeな二重起動はprofile.lockで拒否。
## M4 合格／現在M5へ移行

- QB/WRの共有FIFO・一意予約・準備・飛行・捕球、guardの区間/状態判定、古い球とリンクのID照合を実装。L3まで利用可、readerLevel4、価格/報酬/確率は仕様値。ソース `048e5b2bf6aed4a656b1ff401865522d1a5aee64`、`Builds/M4.1-1.0.0`、`Evidence/M4.1-provenance.json`。
- コンパイル成功、EditMode73+PlayMode2=75/75、Console0 (`M4-alltests.json`, `M4-compile.json`, `M4-console-status.json`)。L3守備が混ざってRB供給テスト1件失敗した履歴を保全し、合法なL1帰還へfixtureを分離して同じ期待値で合格。独立レビューで重大反例なし (`M4-independent-review.md`)。
- seed12345・600シミュ秒: RB75TD/WR86TD/catches183/attempts208。実時間・新規通し・性能の代用にしない。
- 実Player67640/監視session73943は完了・exit0。`Evidence/M4.1-M4-20261116163259/verification.json`。72.185秒で追加RB16TD/WR15TD/catch21/pass23、飛行中L1移動直後attack0。最終371TD/総入金7210/購入済4150/残3060・revision7、初期/最終保存のSaveCodec検証と画像確認合格。Editor専用の境界fixtureで、新規通常値実時間通しとは区別。
- **M4合格**: `Evidence/M4-verdict.md`。工程配布物を保存した。M5は全8リーグ・優勝・初回終了・シーズン3回と4回目禁止を実装する。
## 完成判定

全QA合格、全進行・保存・再開の実ファイル証拠、実時間3方針、性能10分/1時間、別PC、最終アートと音・説明書・最終マスター・配布物、既知重大不具合0件が揃うまで完了にしない。短縮データと模擬時計を実時間/性能/別環境の代用にしない。必要仕様変更は確認する。
