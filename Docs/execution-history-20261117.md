# 制作・検証状態

更新: 2026-11-17 日本時間。仕様1.0の完成版1.0.0を制作中。**未完成、目標継続**。詳細はDocs/change-log.mdとEvidence/M*-verdict.md。

## 正本・固定環境

- 正本Docs/american_football_idle_spec_v1.txt（指定原本コピー、全748行読了）。適用F:/Unity/AGENTS.md。空フォルダから制作、既存ユーザー保存を保全。Gameplay MCPを他プロジェクトから導入しない。
- 最新版指定を優先し、着手時の最新正式安定版6000.6.9f1 (8c45277fb9c5)、ugui/TMP2.6.0・test-framework1.8.0・Pipeline1.0.0と推移依存を固定。Evidence/unity-release-selection.json。自動更新なし。内容1.0.0/セーブ形式1、minimumReaderLevel現在5（後工程6..8へ）。十進固定価格の雇用18,585,375/強化35,463,838を検算。基準PCはEvidence/reference-pc.json。
- 常駐headless Editor PID33872 / Pipeline7800（利用前に実在確認）。所有Playerは終了。M6.2の1h試行は実1584.417秒/150TDで正常終了、原因入力不明のため未達。M6.3再実行は実3604.748秒/論理3600秒/342TD/3420coin、購入・不在0で合格。Evidence/M6.3-M6H-20261116190024/verification.json、製品Codec読み戻し・PNG視認。最小化指定で起動したが状態維持は別測定。最大構成性能/OSsleepの代用にしない。過去CUAは物理Escapeで停止し指示通り終了した。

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

- SaveStore.ResolvePendingのHashFile/Read別呼出しを修正済み。間の差替えで別データをSavedと誤認するP1（M6設計レビュー確認）。ReadSnapshotの同一hash/textへ統一し、確定後読取不能/差替え回帰を追加する。同一Snapshot照合と実保存回帰で解消し、再レビューも確認。M6工程はまだ未完成。
- M6要件: 直近300/60秒の基準収益、固定候補の最大8h/50%精算、保存成功後の結果、失敗中は購入/進行/他保存を停止。起動精算はContinueGameの事前running保存より先。同processは毎更新lastProcessedUtcで29秒＋600秒sleepを600秒だけ精算。paused異常終了/手動停止sleepは0、exitedは対象。通常値60分を実測する。
- ユーザーが「保存直前UTC＋精算結果中paused」を承認済み。Docs/spec-decisions.mdに記録。以後はこの基準を使い、再確認しない。
- 設計レビュー担当/root/m1_readonly_reviewは終了。固定claim候補をStore.HasPendingとは別に保持し、Failedでも再計算や通常SaveSnapshotで旧財布を上書きしない。上限に実入金した額だけをwallet/lifetimeIncome/lifetimeOfflineIncomeへ加算し、TD/league/seasonIncome/onlineSeconds等を進めない。

## 残り・完成条件

- M6後、M7で全画面/Tab・keyboard/150%レイアウト、チュートリアル、実績15、応援、最終アートと音。現在の図形・工程文言・結果画面は仮段階で完成扱いしない。
- M8で通常値/不在なしのラン・パス・均等3方針の実時間通し、中央値4〜6h調整、1920x1080標準/味方200守備30の10分p95≤20msと最大構成1h非増大を実測。別Windows/EditorなしQA28の接続手段は未取得。同PC/fixture代替は禁止。他の実行可能必須作業を先に尽くす。
- Evidence/acceptance.csvの最終QA01〜28は全て未確認、Stage列の限定合格と区別。全条件/全QA/説明書・最終仕様・マスター・履歴・配布物/自己確認・最終独立レビュー/重大既知0が揃うまで完了にしない。公開ストア登録/販売は範囲外。

- M6.2境界10phaseは実Player/実保存/保存指紋照合が合格。Evidence/M6.2-M6-20261116183022/verification.json、製品Codec32保存読み戻し、独立SHA照合も一致。明示時刻・収益fixtureと12秒main-thread中断であり、実OSsleep・物理入力の代用にしない。2回目wake-quitはquote/実保存あり、PNGなし。
- M6.3で独立レビューP2（精算I/O後UTC上書き、起動購読前、結果中終了の逆行見逃し）を修正。認識済み終端をViewへ継承、追加逆行のアンカーを保全し、固定quote/入金を変えずサンプルを次候補で破棄する。5回帰追加、117/117合格、Console0。金額・時刻規則は変更なし。quote証拠へ開始時の正確な分子/分母を追加。最新版最終再試験/ビルド/境界実測は作業中。reader6。
- M3以後の並行アート制作: Tools/author_art.pyで自作5×8キャラ/4球/14icon/5VFX/8背景、compose_audio.pyで自作12SFX/2BGM/優勝jingle。Sprite Editor Data Providerの能力検査と安定IDを使い63slice取込。公式com.unity.2d.sprite@1.0.0追加固定。画像一覧と背景を視認、音の構造/無音/clip検査合格。最終ゲーム内統合/試聴/UI/音量検証はM7未実施。

## 2026-11-17 テスト削除の追加指示

- ユーザーが「EditMode／PlayModeテストが50件超えたらいったん削除」を指定。128/128実行済み時点で、一度テストコード12ファイルとテスト用assembly/folderをEditor AssetDatabase経由で削除。削除前ソース483fcf8a64b503691155ae98afcbe127eb8f628e、既存実行証拠は維持。その後の重要変更に絞った新規Edit6+Play2=8件をAssets/Testsへ追加し8/8合格。旧128件は現コードへ流用しない。以後も50件超でリセット。完成条件/QAは軽減しない。
- M7途中: 応援3秒/20秒CD/整数25%・不在基準除外、15実績・案内条件を追加し、削除前120→128件合格。UIのTab/Enter独自navigationを追加、Compile確認済み・UI統合検証は未実施。Spaceが購入のSubmitへ流れないようEventSystemの標準navigationを止める。M7.1/reader7作業中。M6.3は別ビルドとして保全。

## 現在M7: 統合と画面検証

- M7.2ソースc4279acd8aea44582bc2a21b3938e65efaa21f57、Builds/M7.2-1.0.0、全配布指紋M7.2-provenance.json。自作pixel5×8・球4・icon14・FX5・8背景・12SFX/2BGM/jingle、13固定音源/12FX音、同種0.1秒/TD3音程を接続。UIFontを共有し507字/1atlasへ事前生成。M7.3はQB保持縁取りも含め87slice、失敗転倒とTD後待機を分離、MaskableGraphicで場内表示。
- 全画面/解像度/UI100/125/150、音量3、軽減/揺れ/数値、記録・実績・遊び方・全8案内/skip、応援、条件/現在次能力/必要不足額を接続。右ScrollとTab/Enter、前面scope、Spaceの購入流入防止。recordsは進行、Settings/Helpは停止。実機検証はまだ途中。
- M7.2-M7Menu-20261116201457は実Player3TD/入金32(応援+2)/雇用30/残2が合致、初TD UIから10.136秒。通常UI/同一navigation関数の自動イベント。150%目標欄のText overflowを同じ原因で8画面検出し**不合格**。画像/JSON/実保存を保全しM7.3で欄高を修正。全操作再実測とタイトル設定→終了→別process読戻しはこれから。
- 独立レビューのP2四件を修正: Title正常終了候補へ設定を同梱、保留prefsにsaveId/revision照合とconsume、失敗した絶対設定値のretry保持（Titleで誤Continueしない）、起動時Screen適用。設定は候補成功後だけ公開。確定不明後のrate reset/設定もApplySaveMetadataへ引継ぎ。上記8回帰に保存失敗/不明/新入金保全/時計逆行/再通知防止/軽減時経済一致を含む。最終再レビューは未。
- M7.3作業中。初回結果へ実人数の4役割と1.2秒導入・6秒jingleを追加（即継続可）。通常マスター価格/報酬/目標は変更なし。M7通し操作再試験、全役割/守備表示、実音、8リーグ/3更新の結合、最大額150%表示、QA15/24/25/27と説明書は残る。

## 2026-11-17 M7.4 再実測

- ソース1f0fcc2a5eb6ed6983863a0b95e0d5bad3a145d7、Builds/M7.4-1.0.0、配布全175ファイルの指紋M7.4-provenance.json。Edit6+Play3=9/9、Console現行エラー/警告0。追加テストの初回失敗はテスト後処理の破棄済みCanvas参照で、修正後再試験。失敗記録も保全。50件超の削除方針を維持。
- M7.4-M7Menu-20261116210429: 通常UIイベント通し失敗0/予定外入力0、UI開始→初TD10.211秒。応援+2を含む入金32/雇用30/財布2。1280x720/UI150%で各画面・前面scope・Tabと同一経路の全有効操作へ到達、採取Textの欠け0/18px以上、音量0の全13音源volume0。設定/チーム/タイトル設定PNG視認。これは初期L1構成の範囲で、最大額・結果・全解放状態や実音品質の証明は残る。
- 別Player2232でタイトル設定100%/.25/1280x720を復元、金融保存の前後SHA不変。別Player65724でContinue: 前回exitedのaccountedThroughUtcを精算originへ継承、実不在60.2644361秒/基準0/精算0/sequence1、閉じる→2TD/20coin→終了でTD5/入金52/購入30/財布22。設定維持。Tools/verify_m7_run.pyと製品Codec4保存読戻し合格。フォルダ末尾の識別子は実時刻の代用にせず、run/log UTCを正本とする。
- タイトル設定成功時はSettingsErrorだけを消去し、金融Errorは残す。読み取り独立レビューで追加P1/P2なし、別process証拠を要求され上記を取得。自動UI通しは予定外入力非0を不合格にする。M7.3失敗原因は未確定のまま保全し採用しない。
- M7.4の短縮4シーズン再検証を独立Verificationプロフィールで実行中。通常マスター/実時間優勝/性能/別Windowsへの流用は禁止。

## M7.5〜7.7の継続作業

- M7.4-M5-20261116210630は短縮4シーズン/3更新/4回目禁止まで合格。実326.519秒/論理317.05秒、TD32/通算4176/財布1328、製品Codec8保存検証。ending-0とresult-3のPNGを視認（result-3は保存後のメイン復帰であり結果画面証拠はending-*を使う）。M7.5以降は初回1.2秒導入完了後を撮れるようQA待機を延長。
- TMP既定のClearDynamicDataOnBuildで事前生成atlasが1pxへ消去されることを発見し、Editor SerializedObjectでfalseへ設定、再生成をBuild.Prepareへ接続。M7.5はテスト後も2048x2048/510文字を保持。価格/報酬/保存形式不変。
- M7.5最大UI試行の唯一の失敗は、paused検証保存を読んだ後にResumeせずPauseを押した検証手順。M7.6で修正し、Evidence/M7.6-M7Menu-20261116212625は200人/守備30/全Lv30/16桁財布、1280x720/UI150%の通しfailures0/予定外入力0。M7.5失敗も保全。独立検算/Codec読戻しと追加PNG視認はこれから。
- Tools/forecast-policies.csの加速予測は通常マスター/seed1/30秒ごと最大5購入。run2.76h/pass2.90h/balanced2.78h、全379購入。中央値4〜6hより短い予測だが実測前に数値を変えない。Evidence/policy-forecast-M7.5.json。実時間/Player合格の代用にしない。
- M7.6ソース544288a4ec85206e8af8b232edf77f070598df0f、9/9、Windowsビルド/全指紋あり。QA専用QaPurchasePolicyとRun-PurchasePolicy.ps1は通常UIで全案内skip/音量0/応援なし/購入・昇格を行う。独立レビュー指摘（購入中優勝の偽失敗、失敗時UIで終了できない、実master/実保存/Host単調時計/新規状態/保存エラー照合不足）を修正。Tools/verify_policy_run.pyで終了後に別途検算。95秒smokeは完走と分ける。
- M7.6-Policy-balanced-20261116212616は28秒で予定外入力1を検出して不合格終了（購入前、TD2/20coin）。入力内容/経路は未確定。M7.7で通常ゲームのキーボード入力をApplication.isFocusedのときだけ処理し、測定Player自身のShowWindow(6)→IsIconic/非focus確認を追加。他アプリの入力では経済を操作せず、focused予定外入力は引き続き不合格。GameClockは背景でも通常進行。M7.7再compile/9件テスト中、まだbuild未作成。CUAは使用していない。
- Docs/操作と保存.mdを作成。制作中の説明書と明記し、最終配布へは完成後に版・制限・既知問題を確定して同梱する。

## M7.8実測とM7.9準備（2026-11-17 07時台）

- M7.6最大UIは後検算でequipment/league/final-pauseが1920x1080へ変化していたため、1280全操作の証拠として**不合格**へ修正。verification.jsonへ全JSON/PNG実寸を記録し、原因未確定。M7.8で全Captureの1280x720/UI150%必須チェックを追加。
- M7.7ではOS IsIconic=TrueでもUnity isFocused=Trueを実測。M7.8ソース0767ddfbd7b5e594c1e44640cb3dcece29ea576cでWin前面PID+IsIconicを入力基準にし、背景のキー/マウスを抑止、Clockは継続。smoke Evidence/M7.8-Policy-balanced-20261116213726は実online95.05秒/9TD/90入金/60購入/30財布、全案内skip/応援0/不在0、master・初期rev1・終保存・Host単調時計の独立検算合格。最小化OS実測、Unityfocusはtrueのままだがnative inputActive=false。
- 最大UI単独再実行Evidence/M7.8-M7Menu-20261116214006はNative0失敗/予定外入力0。全対象画面のJSON/PNGが1280x720/UI150%、文字欠け0/18px以上、全操作到達、全200/30/6Lv30・16桁財布の終保存検算合格。Tools/verify_max_ui_run.pyはGit正本masterも照合。製品Codec読戻し/新PNG追加視認はこれから。
- **実時間3方針が稼働中**。全てBuilds/M7.8-1.0.0（配布/ソース指紋保全）、UTC開始2026-11-16T21:40:47。run PID82476/session71385、pass PID82500/session41114、balanced PID84904/session49183。各Evidence/M7.8-Policy-{方針}-20261116214047。通常値/seed1/全案内skip/応援なし/不在なし、30秒ごと最大5購入、実UIイベント、音量0、OS最小化確認済み。23分時点runL4/1284TD、passL3/954TD、balancedL4/1250TDでQA_FAILUREなし。稼働中はOSsleepや時計変更を行わない。全完走判定はまだ未確認。
- M7.9未build: 独立レビューP2の途中drag残留を修正。非前面のpointerPress/dragへup/endDragを送り取消す。PlayMode1追加で現Edit6+Play4=10/10。50件超削除方針は維持。性能QAはwarm60s→実/online600s→実/online3600s、突然の入力/停止/精算/保存失敗はinvalid、正規優勝Continueだけ例外記録。初期精算の期限10s、失敗証拠/正常quit、拒否時は検証所有Playerだけ監視側で終了する。実測はまだ未開始。
- Docs/performance-measurement-plan.mdに測定前基準を登録。生フレーム全件/nearest-rank p95<=20ms/実前面>=99%、メモリ等毎分CSV、有界IDs/履歴/球/音源/font、tail30分5分中央値の正傾向はCIが0を跨いでも未確認。強制GCなし、probe/PNG負荷をフレームから除外しない。Tools/verify_performance_run.pyで独立検算・標準plot予定。Python3.7環境はライブラリ非対応だったため、既存3.11で.qa-venv311を作成、依存をTools/qa-requirements.txtへ全固定。.qa-venvの再帰削除は実行policy拒否、残してignore。Nativeゲームの依存にはしない。
## M7.12 現在の判定（2026-11-17 08:39 JST）

- 現在Edit8+Play4=12/12合格。旧128件削除の指示を維持。M7.12ソース83cdbd76eb3c3d2b26e625abe82bad06f9648382でWindows build成功、provenanceあり。新たなUI差分は次版で再compile/試験/実Player確認する。
- M7.12最大UI Evidence/M7.12-M7Menu-20261116233329 はnative failures0/予定外入力0。独立検算・視認前の限定結果。財布K/M/B切捨表示+コイン詳細、8球在庫表示、QB/WR不足案内、フォーカス説明、更新後案内抑止/BGM再選択を接続。経済数値と保存形式は変更なし。
- M7.9部分性能試行177秒とM7.10前面準備失敗301秒は不合格/測定不成立として保全。OSの前面化要求が拒否され、前面10分p95は未確認。背景の17ms値を代用しない。
- M7.12 MemoryOnly PID88508、Evidence/M7.12-Performance-M7Menu-20261116232913 は08:29 JSTから実1hを測定中。Win32 private約817MB等の正値取得を確認。memoryPassとframePassを分離し、背景測定でQA26全体を合格にしない。
- 3購入方針の実時間走行は引き続きM7.8固定。開始06:40 JST、現在約113分、全てL8に到達し進行中。終了までOSsleep/時計変更は禁止。通常値/応援0/不在0。中央値は完走後に判定する。
- 音素材の構造/clip/接続検査はあるが、このモデルの音声入力はtoolから非対応と通知されたため、聴感を確認済みとはしない。

### 10:19 JST以前の実行ノート保全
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



## 2026-11-17 11:48 JST 更新前ノートの保全

# 実行ノート

更新: 2026-11-17 11:17 JST。**制作継続中。完成判定なし**。経緯はDocs/execution-history-20261117.md、工程verdict、Git履歴へ保全。

## 確定・保全

- 全仕様1.0/QA01〜28/各工程/Win11配布・証拠・説明書を範囲とする。仕様外機能/販売/公開なし。既存データを保全し検証は固有Verificationプロフィールのみ。
- Unity最新版指定により6000.6.9f1(8c45277fb9c5)固定、UPM lockあり。F:/Unity/AGENTS.mdを適用。
- 承認済み: 固定quote・保存直前UTC・結果中paused。失敗/確定不明は候補固定・重要処理停止、同一snapshotで照合。破損/未来形式の自動上書き禁止。
- **供給成長率1.10へ変更して再測定をユーザー承認済み**。仕様06の1.12→1.10、初期0.5/価格/報酬/目標/人数Lvは不変。財布や過去の観測率を再計算せず保持、新たな観測は通常窓で更新。最低reader8、形式1/内容1.0.0。Docs/balance-proposal-supply110.md/spec-decisions.md/change-log.md、Evidence/M7.17-master-change.json（差分3箇所）、生成master一致。
- テスト50件超で一度削除: 128件時点で削除、旧ソース483fcf8/削除96fae9b。**現Edit14+Play4=18/18合格**、Console現行0/0。今後も50件超でリセット。旧128を現版合格へ流用しない。

## 最新版・現在の状態

- M7.17: game source51bd78bd25b979768f2e18fc2809d6863fcf4be8、Win build成功134778511bytes、全175配布指紋M7.17-provenance.json。sourceBasis dec205b（Power helper改善後、Assets/Packages/ProjectSettingsがbuild時51bdと同一であることを確認）。その後の変更は外部検証tool/記録のみ。ゲームAssets/Packages/ProjectSettingsは51bdと同一。
- M7.17は供給1.10/reader8、日本語実績条件（内部ID表示を修正）。新規QA helper参照不足のcompile失敗はEvidenceへ保全し修正済み。18件/Console0が最終状態。旧7保存4個を製品reader8で読み、金融payload全体が同値・raw不変を確認（Evidence/M7.17-legacy-preservation.json）。
- 旧3購入方針・M7.12/M7.14の1h・M7.16継続通し・M7.17負例10phaseは全て終了。現在Playerなし。**使用中PCを突然スリープさせたことをユーザーが禁止。時間相談までOSsleep/前面化/可視Player/予期しない音を伴う検証を行わない。** 全13本のPlayer起動scriptはUserTimeAgreedなしで起動前に拒否。構文解析と実際の拒否13件をEvidence/pc-use-guards.jsonへ記録。フラグ自体は許可の代わりではなく、実際に時間合意後のみ指定する。新1.10の実3方針は未開始。
- M7.18案は未採用。非アクティブdesktopは音声を隔離せず、旧binaryでsilent flagが無効となるP1と例外時Player残留P2を独立レビューが指摘。起動せず提案を取り下げ、ゲーム/masterはM7.17へ戻した。新しい隠し起動機構を追加せず、Run-PurchasePolicyも時間合意なしで起動前に拒否する。M7.18準備時18/18・Console0/0は実施記録のまま保持し、存在しない配布版の合格へ使わない。

## 主要な取得証拠

- M0〜M5段階別build/verdictを維持。M6.3通常1hは実3604.748秒/online3600秒、342TD/3420coin、off0、Codec合格（Evidence/M6.3-M6H-20261116190024）。旧途中終了は不合格で保全。
- 通常値1.12/seed1/no-cheer/no-offline/all-skipの3方針完走: Evidence/M7.8-Policy-{run,pass,balanced}-20261116214047。各379購入/支出54,049,213、初回結果・終了保存・独立検算合格。run9966.80s/pass10479.20s/balanced10002.95s、中央値2.779h。調整前実測として保全。加速候補1.10は中央値4.809hの予測で、実時間証拠ではない。
- 正常値runのセーブを3者SHA一致で複製し、実2313TD追加→100000TD/初13実績、続けて短縮境界の3更新/4回目禁止/全15実績/firstClear保持/4seasonID/最終1328coinを独立検算。Evidence/M7.16-earned-100k-M5-20261117002746、M7.16-retained-seasons-M5-20261117003059。継続不在230219+61573は別勘定で、no-offline初回時間へ混ぜない。reader8製品Codecで中間/終了28保存のschema/checksum/state/raw不変を確認（M7.17-retained-codec-inspection.json）。
- M7.13短縮4season/UI150は18画面の実JSON/PNG1280x720/18px以上/overflow0、確認初期Back、倍率1/2/3通知を検算。ending-0/confirm-2 PNG視認。Normal時間/性能へ流用禁止。
- 最大UI: M7.14-M7Menu-20261116235521、stock/QB-only: M7.14-M7Menu-20261116235614、通常UI: M7.14-M7Menu-20261116235427。全valid操作到達/実寸/収支検算、後者初TD10.503s。別Playerタイトル読戻し・再開で財布12+不在21+2TD20=53、保存/設定/UTC整合。物理キー入力とは呼ばない。
- M7.17-M6-20261117010709: 10phaseをUI150%で再実行、Native QA_FAILURE/Exception0、Python金融検算合格。破損/未来/両破損/明示newの退避、最大8h半額、再試行/再加算防止等。独立再読36JSONすべて1280x720/UI150/最小19.85px/overflow0、31PNGの寸法一致。resumed-initial.pngが5枚欠落し、完全な視覚証拠は未確認。retry結果/corrupt復元表示/reset確認の3PNGを視認。製品Codec58正常/想定保護8拒否。12秒mainthread停止はOSsleepの代用にしない。
- M7.16-M6-20261117002307は同負例10phase+製品Codec58保存合格/想定保護8件の拒否を確認。想定外のDecode失敗は許さない方式。
- 自作87slice/8背景/12SFX/2BGM/jingle。13固定音源、同種0.1s/TD3音程、clip/mute/接続検査。モデル音声入力非対応のため聴感確認済みとはしない。

## 性能の判定と阻害候補

- M7.9部分試行177秒とM7.10前面準備301秒は不合格/不成立。OS前面化要求が拒否。前面10分p95は未確認、背景17msを代用しない。
- M7.12-Performance-M7Menu-20261116232913は実3606.231s/online3600。描画数cutoff旧不備+privateのOLS正で未確認。M7.14-Performance-M7Menu-20261116235728は修正版実1h完了だがprivate/unityAllocatedの正傾向で未確認。他の有界構造・heap等が安定でも全体を合格にしない。図/生CSV/全失敗を保全。
- 登録基準はDocs/performance-measurement-plan.mdを維持。tail中央値/高水位だけへ緩和する案は独立レビューの微小連続増加の反例があり**不採用**。観測1hに限定し、CIが0を跨ぐだけで不存在を言わない。次は新1.10で測定/必要なら計測負荷やnative割当の原因を調査。

## 次の必須作業

1. 実S3はユーザーと実行時間を相談するまで停止。Evidence/M7.17-RealSleep-20261117012308はAPI成功だが約16.827秒でUSB controllerにより早期復帰、600秒不成立で不合格。wake timer解除・検証Player2個終了済み。時計/電源設定/入力機器設定は変更しない。再測定には実低電力区間のPower events/QPC/unbiasedとquote/raw ring/実保存の独立照合が必要。
2. 1.10のrun/pass/balancedを新規から実時間で再測定。 通常Run-PurchasePolicyの例外時finallyを追加し元process/SafeHandleを保持、PID再取得を廃止。実finally ASTへ例外注入しheadless子2個のうち対象だけ終了することを確認（policy-runner-cleanup.json）。実Player再開時の結合確認は残る。非アクティブdesktop起動案は安全上の指摘により不採用。実Playerでの実行は時間相談が必要。中央値4〜6h目標。全実測中OSsleep禁止。
3. 最大200/30・1920x1080標準の前面600s p95<=20ms、実1h memory/ID/history/ball非継続増加を最終値で測る。過去2hourは未確認のまま原因/計測を調査し、新規証拠を取る。
4. 最新通常/最大UI・実績日本語・負例UI150の再読、全操作/応援連打・移動・再開/quiet reducedの実Player結合、最新Codec全保存確認（M7.17負例とM7.16保持通しは完了）。
5. 別Windows/EditorなしQA28は利用可能環境未取得。Sandbox/VMware/VirtualBox既知実行環境なし。同PC別folder代用禁止。他の可能作業を尽くしてから最小ユーザー対応。
6. QA01〜28正本acceptance.csvのStage欄を最新証拠へ更新、最終版欄は全て未確認（Stage限定と区別）。Docs/ReleaseReferenceへ承認変更反映仕様/同一SHAのmaster/全379価格/役割・強化・league・実績・守備を出力し、受入未完を明記。最終仕様/masters/変更履歴/操作保存制限/非QA配布版一致/全指紋、自己差分と証拠確認、最後に新規spawnで読み取り独立レビュー。

全完成証拠・QA全合格・重大既知0でのみ完了。未阻害必須作業が残る間は継続。必要な仕様変更は確認する。実時間・性能・別PCの証拠を模擬で置換しない。
