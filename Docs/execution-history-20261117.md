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
