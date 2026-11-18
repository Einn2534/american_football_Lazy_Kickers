# 実行ノート

## 2026-11-18 UI・アート改修 M8.4

- ユーザーの「今からいいよ」を受け、11:30頃から約90分の合意枠で可視Playerを使用。すべて隔離Verificationプロフィール。OSスリープなし。M8.2時間待ちの記録は履歴に保全。
- M8.2の新規通常値を初TD10.774秒、L2の守備ブロック、L3の投球3/捕球3/WR TD1、保存終了まで観測。比較実機レビューで必要修正2件を特定。720/UI150%で案内が右得点端を隠し、説明画面の開閉で旧フォーカス枠が残った。
- M8.3で案内を専用行へ移し非表示時の枠を解除。PlayModeの案内test初回は保存なしのfixtureから書込を期待し失敗、修正後30/30。別の試行はEditor再ロードとコマンドの間で接続待ちに失敗、同じ版で再試行。実Playerで案内中の小さい購入カードに価格/条件のあふれが再現し、M8.3は不採用。M8.3の通常収集は保存して中止。失敗記録を保全。
- M8.4は案内をタブと一覧の間へ。購入カードの文字サイズを維持し、案内がある間は一覧を短くしてホイール/Tabで到達。説明の戻るに固定実寸を保持。製品ソース `3d4ef34168253742e9cc8ae3336b77839053c7f2`。master値差はbuildNumberのみ、保護104ファイルraw一致。Unity6000.6.9f1・UPM固定。Edit24/Play6=30/30、Console0/0。Editor補助78画像/17比較群。Editorの一部説明戻りに古い枠が映ったため、Playerで実際の単一枠を別撮り。
- M8.4の通常メニューは初TD10.153秒、15画面/操作の巡回で失敗0。別プロセスのタイトルで保存SHA同一。続行で不在4コイン、最終財布46コイン、同じ保存ID/設定。短縮リーグの優勝4・更新3・4回目禁止、UI150%18画面。不在/保存エラーの10試行も確定・再試行・保全を照合。正常保存37件を製品Codecで読取。全証拠の条件は `Evidence/UIRefresh/M8.4-player-verification.md`。
- 720/UI150%の物理操作。零状態fixtureから案内中のRB30コイン/供給30コインを画面で確定。通常到達L3のコピーで案内7・8、QB500/WR120、Tabで表示・Enterで戻り、WRのみに枠。保存終了時投球/捕球/WR TD各3。M7.20/M8.4で同じ最大200対30の初期保存を使用し、保持・飛球・ブロック・TD、守備3種、16桁の財布を視認。ドラッグ試行は移動を観測できず、ホイール/Tabを合格経路とした。
- M8.4非QA配布ZIP作成、217件・52,520,584 bytes、SHA256 `69b53a3b7670bb96c4d6c8787a066933c3e0f93d891d0c6122ff39ccc9b625d7`。CRC/全SHA照合。実Player証拠は同源のQAビルド。旧目標の全受入・長時間メモリ・実OSスリープ・別Windowsは引き続き保全。
- M8.4通常値の新規実Playerは初TD10.811秒、L2到達210.15秒、L3到達600.15秒（320ブロック）。最終1,142.45オンライン秒、92購入・25,433支出、774ブロック・投球3・捕球3・WR TD1、財布171、同一保存IDで正常終了。補助Editor・短縮条件を混ぜず検算。
- 最大構成の1080p計測はM7.20/M8.4各600.05オンライン秒、全36,033/36,034フレームが前面。同一バイト初期保存と同じ実行環境。p95 16.9725→16.9683 ms（各20ms以下）。720pは実Playerの動作表示を比較。1080p物理確認は同寸ディスプレイでウィンドウ枠が下を隠すため全画面で行い、設定で元に戻して保存終了。方向キーのスクロールと応援、16桁金額、4役割・3守備も確認。1080p保存エラーの再試行前SHA、5,999コイン一度の入金を別途照合。
- Editor終了時にTMPがフォントを再保存したため、build入力とSHAおよびバイト数が一致するGit blobでフォント1ファイルを復元。再生成内容を配布時入力と混ぜない。独立再レビューで通常・最大・画面・CSV・ZIPを照合し、新たな重大指摘なし。QB単独時の中間投球数は生保存未保全のため結果記録から外し、成功した購入順と最終保存を掲載。
- 1080pでも短縮リーグの優勝4・更新3・禁止と15枚を照合。12:45 JSTにPlayerと所有Editorが0。配布r2は更新説明と表示条件を反映し、r1からの差は文書とマニフェスト。`Artifacts/FootballIdle-1.0.0-M8.4-ReleaseCandidate-r2.zip` 52,521,907 bytes・217件、SHA256 `247eaf67aca77a369e021b30d4588992b34c0831f9a5116817c956ae5441b470`。CRCと全SHA確認。
- **今回のUI・アート改修範囲は検証完了。** `M8.4-completion-audit.json` に自己確認、`M8.4-independent-player-review.md` に独立レビューと対応。720pで到達した経路はホイールとTab、スクロールバーの物理ドラッグは未確認。1080pの実操作は全画面を使用。数値計測は1080p、720pは動作表示比較。旧目標の受入欄、全通し・1時間・実OSスリープ・別Windowsの未確認は保全。

## 2026-11-18 UI・アート改修 M8.2（履歴）

- 現目標はUI/アートの本家公開画面への接近とWindows配布。旧目標の未確認/不合格は以下に保全し、今回の合格に置き換えない。
- 着手HEAD `cc974ca0ad0a12a1bf507b537ba9848d2bcbd4c8`、clean。F:/Unity/AGENTS.md、原仕様/承認反映仕様/spec-decisions/本ノートと現実装を確認。Unity6000.6.9f1/UPM固定。ゲーム/経済/進行/音/保存は不変。
- **変更前に比較基準を記録**: `Docs/ui-refresh-comparison.md`。公式Steam画像11枚、公式動画の3秒間隔6フレーム、開発者itch HTML/APIを`Evidence/UIRefresh/reference`に保全。5観点の現状差/到達基準/対応画面と公開根拠のない画面を明示。本家素材は参考証拠のみ、Assets/配布へ転用禁止。
- 可視Player/前面/音/スリープなし。headless Editor24884をHiddenで起動、audioMasterMute=true確認。最初の-noUpm起動はNewtonsoft未解決で失敗、ログ保全しUPM有効で復旧。manifest/lockは変更なし。
- 非干渉のEditor offscreen比較取得を準備。実Presentationをメモリfixture/SaveStoreなしで描画する補助証拠。実Player/通常進行/保存検証の代替にはしない。
- 実装中M8.1: 下部の購入帯/狭幅2列、選択タブ/1・10・MAXの明示、共通自作銀枠、スタジアム付きタイトル。選手4役割を自作32px原画から64pxへ、芝の縞/粒/密な観客/8配色/TDコインを制作。描画座標だけ余白と個体ずれを調整、ロジック座標は不変。masterはbuildNumberのみM7.20→M8.1（UIRefresh/M8.1-master-metadata-change.json）。
- M8.1-UIFirstは既存24Edit+4Play=28/28、Console0/0。ただし後続変更前の限定結果。art構造検査は87frame/8field/15audioを通過（UIRefreshへ新記録を保全、旧Evidence/art-audio-structure.jsonは元バイトへ戻した）。
- 独立read-only reviewerからP2三件: 720/UI100の価格欄、説明展開で全カード巨大化、説明Enter時のフォーカス欠落。物理最小寸法/2列判定を補正し、説明を購入帯内の独立スクロール面＋戻るへ変更、選択イベント中のフォーカス移送は次フレームへ遅延。回帰テスト1件追加（計29、50件以下）。
- 初回29件runは追加testがCanvasRenderer欠落例外で失敗。native結果をM8.1-RoleNavigation-native-test-status.jsonへ保全。失敗時にCLI statusがsuccess=falseとなり既存observerが待機し続けたため、テスト終了を確認してobserver32324だけ停止。Actor layers/FieldEffects生成にCanvasRendererを明示し再試験中。**失敗を合格として数えない**。
- draft6までにタイトル/設定/credits/新規確認、チーム/設備/league/記録/help/pause/4説明と戻り/案内/優勝/更新確認/不在/保存エラー・再試行をEditor描画。最後のタイトル版表示1件のあふれを補正。各JSONのfixture/保存失敗条件を明記。draft画像はPlayerや完成版の証拠ではなく、後続変更後の最終確認も未実施。
- **現候補M8.2**: M8.1のゲームUI/アートを維持し、Editorタイトル収集コードのprofile.lock/quit delegate解放を明示化。Edit modeではOnDestroyが保証されずロックが残ったため修正。M8.1ビルド/失敗/全draftは保全。M8.2タイトル2条件の収集後にFileShare.Noneで即座に開き直し、解放を確認。通常プロフィールには触れない。
- M8.2-ReleaseCandidate-Bound: 24Edit+5Play=29/29、Console0/0、fresh recompile/コードconfig結合。UI/アートと版表示の補助Editorレンダーは`M8.2-r2-*`8条件78画像/JSON、全寸法/本文18/重要22px/あふれ0/版表示を検算（M8.2-editor-render-verification.json）。protected104ファイルは着手版とraw一致、master差分はbuildNumberのみ。実Player/物理入力/動作中識別/保存再開/性能は未確認。
- 本家/改修前/後の17比較群: `Evidence/UIRefresh/M8.2-comparison/index.html`と対応JPG/manifest。公式同一画面が未確認の補助画面は枠/配色の参照のみと明記。改修前タイトル/結果/不在/エラーは着手commitの隔離worktreeをHidden Editorで描画、元ゲームcode/art/data/PackagesのGit差分なし。baseline-origin/helper条件を保全。baseline Editor12284は終了。
- read-only独立再レビューでは前回3P2の修正/29件試験と78画像SHA/全codeconfig/protected104一致を確認、新たに成立するP1/P2なし。全画面プレビューでのタブ遮蔽疑いは同一画像の拡大で撤回。`M8.1-independent-review.md`に履歴。Player完了判定には使わない。
- M8.2非QA/QA Windowsビルド成功（134699327/134788927bytes）、6 DLL静的検査/340入力/178成果物の照合PASS、post-build Console0/0、Player未起動。非QA ZIP `Artifacts/FootballIdle-1.0.0-M8.2-ReleaseCandidate.zip`、52519364bytes/217files、SHA `a63d448f4099e8a64a771dce0a13c81970519ea667ff6331d4ff428e77dd0e71`、全CRC/SHA・source/test binding照合。source commit `c8a35378e841bd54eda036ed8d696c1718555bb7`、branch codex/ui-art-refresh。
- 最終M8.2のread-only再監査も新P1/P2なし。17比較群のリンク/SHA、78画像/全描画入力/29試験結合、非QA指紋を独立照合。`M8.2-independent-review.md`。4本の画面/結果/不在runnerをM8版にも適用できる識別子へ拡張し、構文と時間合意なしの起動前拒否を実測。再開runnerの検査呼び出し2回は引数名の誤指定で失敗し、-Menusで正しくguardを確認。Playerは起動していない。
- 所有headless Editor24884/12284は終了。quitコマンドの接続終了応答はinvalid responseだったが、両PIDの終了を確認。可視Player/前面化/音/OSsleepなし。実Player用に連続約90分の開始日時をasync質問し回答待ち。無回答/経過を許可にしない。旧目標の阻害履歴とは区別し、今回目標は未完成・activeのまま。
- 配布・証拠checkpointを梱包済み。`Artifacts/LazyKickers-project-evidence-20261118T001640Z.zip`、159753951bytes/4012files、SHA `3df486123a057d09767ec16e16eb36f63f15ce701ad5dabb9aca7f2235d202cf`、全CRC/各payload SHA PASS。09:16 JST頃の作業ツリー/証拠で、後から生成した自分自身のsnapshot報告やpre-player auditは元プロジェクト側に置く。Builds/cache/Git履歴を含めない。Windows候補は別ZIP。現残項目は`Evidence/UIRefresh/M8.2-pre-player-audit.json`、最新配布参照はArtifacts/README.md。
- 自動継続1: 前回turnは改修/実装/証拠/梱包を進めたprogress。現在のclean状態とPlayer0を再確認。実Player時間合意は未取得で、会話への回答待ちを実行中processのverified waitとは扱わない。追加の非干渉作業として、メニュー/再開runnerのtimeout時Player残留を修正。元Process/SafeHandleを保持するfinallyを追加し、PowerShell7/5それぞれで実finally ASTの実行中例外/終了済み/起動前失敗を各2runner・計6ケース検証。所有子のみ終了、対照子生存、起動前時間guardを確認。新規`Tools/Test-UiRunnerCleanup.ps1`、証拠`M8.2-runner-cleanup-20261118002329`/`20261118002403`。ゲームは起動していない。read-only reviewerも成立する指摘なし、340入力/178成果物不変を再照合。
- 自動継続2の阻害監査: 最初の改修turn/自動継続1/今回の連続3 goal turnで、実Player用の時間合意未取得が継続。前回はrunner是正のprogress、今回はclean作業ツリー・Player/所有Editor0・両M8.2 buildの340入力/178成果物・配布ZIPと最新project ZIPのSHA/サイズを再確認。未阻害の必要実装や実行中jobはなく、残る通常導線/各画面操作/保存終了再開/動作中最大構成と描画/その証拠レビューは実Player新観測に依存する。`M8.2-blocked-audit.json`に証拠/未確認/判定。最小ユーザー対応は、前面表示・入力・音を伴う検証へ使える約90分のPC非使用枠の開始日時。無回答を許可にせず、blocked判定で未完成を保全する。最新project checkpointは`LazyKickers-project-evidence-20261118T002606Z.zip`（159761684bytes/4018files、SHA5071df83036c7e718945552605ad918e40fddfc4e41079ab8200d873ffe27f62）。
- 残: 実Playerの時間合意→通常導線/全画面/保存終了再開/動作中最大構成と描画退行→証拠レビューと最終判定。Windows候補/比較/プロジェクトcheckpointは作成済み。旧目標の実時間/実S3/別Windows未確認を合格へ変更しない。全条件確認まで未完成。

更新: 2026-11-17 13:11 JST。**制作継続中。完成判定なし**。経緯はDocs/execution-history-20261117.md、工程verdict、Git履歴へ保全。

## 確定・保全

- 全仕様1.0/QA01〜28/各工程/Win11配布・証拠・説明書を範囲とする。仕様外機能/販売/公開なし。既存データを保全し検証は固有Verificationプロフィールのみ。
- Unity最新版指定により6000.6.9f1(8c45277fb9c5)固定、UPM lockあり。F:/Unity/AGENTS.mdを適用。
- 承認済み: 固定quote・保存直前UTC・結果中paused。失敗/確定不明は候補固定・重要処理停止、同一snapshotで照合。破損/未来形式の自動上書き禁止。
- **供給成長率1.10へ変更して再測定をユーザー承認済み**。仕様06の1.12→1.10、初期0.5/価格/報酬/目標/人数Lvは不変。財布や過去の観測率を再計算せず保持、新たな観測は通常窓で更新。最低reader8、形式1/内容1.0.0。Docs/balance-proposal-supply110.md/spec-decisions.md/change-log.md、Evidence/M7.17-master-change.json（差分3箇所）、生成master一致。
- テスト50件超で一度削除: 128件時点で削除、旧ソース483fcf8/削除96fae9b。**現Edit24+Play4=28/28合格**、Console現行0/0。今後も50件超でリセット。旧128を現版合格へ流用しない。archiveから基本8契約を選択し、場再構築/財布capの2境界を追加。全件一括復元はせず現在28件。

## 最新版・現在の状態

- 最新M7.20: 非QA候補134698047bytes/3.54秒、QA134787647bytes/6.62秒build成功、未起動。BuildFingerprintはPrepare後/BuildPipeline前に全Assets/Packages/ProjectSettings/Docs-Licensesのraw入力を捕捉し、終了後同一を要求、成功した配布物とbuild-origin.jsonを記録。既存非空build folder拒否。
- package一般化の独立review P2（旧binaryに新commitを付けられる）を解消。originとの現入力/全core artifact照合＋commit全入力集合/OIDでsourceRefを拘束。stale source/変更DLL/余分DLL/欠落fileをTempコピーで拒否。Git内にCRLFで保持されていたC#4個はindexだけ正規化し、実build入力raw不変を確認。
- test bindingの独立review P2（Refreshせず旧loaded assemblyを新sourceへ帰属）も解消。schema3: fresh recompile/import要求・完了待ち・前後code/config一致・fresh command/result/consoleのSHA。M7.20-ReleaseCandidate-Boundは28/28、Console0/0。art/scene視認・実Playerはscope外。
- テスト後のdynamic font保存でbuild-input照合が拒否した。既存FontSetup.Generateを再実行すると実build時rawへ完全一致した。wrapperはbinding確定後にcanonical生成を行い、packageはorigin一致しなければ拒否。視認合格には広げない。
- 最新配布候補: Artifacts/FootballIdle-1.0.0-M7.20-ReleaseCandidate.zip、52330575bytes/216files、SHA 408a16b4a4aab9da61f89bb578fcd1b0ba5c766dc5fdf4f1b3807ed3fec2ac3b。全CRC/SHAとbuild/source/test bindingを照合。静的6DLLからQA/Editor/Test依存なし。未完成・未起動、全最終QA未確認。旧17r2/19候補は保全。19の旧出所結合の限界はreview-limitへ明記。

- M7.19検証用Windows build成功134787647bytes/16.39s、qaHarness=true。未起動。任意CategoryCountersで12種・各容量1のメモリ内訳を採り、OFF時は追加Recorderなし。run/env/10分/1hのモードと主CSVの件数・時刻を検算し、QA26閾値不変。Editorのみ0.6秒3採取/12種を確認、Release能力は未確認。28/28（post-build）、Console0/0。M7.19-master-metadata-change.jsonはbuildNumberだけ17→19、供給1.10/reader8/価格/ルール不変。
- フォントEditor再生成ではglyph/文字metadataは同一だが4MB中640pixelが変化し最大alpha差174。表示同等の証明にはせず視認未確認。M7.19-font-regeneration.json。既存候補17r2とsnapshotはその時点のまま保全。
- M7.19診断差分は同じ読み取りreviewerが確認し新たなP1/P2なし。欠測/0/一定値を安定判定へ広げない。4種の不正counter入力を拒否、performance runnerの実finallyをheadless子2個で確認。Player結合は未確認。

- M7.17: game source51bd78bd25b979768f2e18fc2809d6863fcf4be8、Win build成功134778511bytes、全175配布指紋M7.17-provenance.json。sourceBasis dec205b（Power helper改善後、Assets/Packages/ProjectSettingsがbuild時51bdと同一であることを確認）。その後の変更は外部検証tool/記録のみ。ゲームの実行時ソース/Resources/Packages/ProjectSettingsは51bdと同一、Assets/Testsのみ10境界を追加。
- M7.17は供給1.10/reader8、日本語実績条件（内部ID表示を修正）。新規QA helper参照不足のcompile失敗はEvidenceへ保全し修正済み。当時18件、現在は24Edit+4Play=28/28（M7.17-core-boundary-tests.json）、Console現行0/0。実Player/実時間/性能の代替にしない。旧7保存4個を製品reader8で読み、金融payload全体が同値・raw不変を確認（Evidence/M7.17-legacy-preservation.json）。
- 旧3購入方針・M7.12/M7.14の1h・M7.16継続通し・M7.17負例10phaseは全て終了。現在Playerなし。**使用中PCを突然スリープさせたことをユーザーが禁止。時間相談までOSsleep/前面化/可視Player/予期しない音を伴う検証を行わない。** 全13本のPlayer起動scriptはUserTimeAgreedなしで起動前に拒否。構文解析と実際の拒否13件をEvidence/pc-use-guards.jsonへ記録。フラグ自体は許可の代わりではなく、実際に時間合意後のみ指定する。新1.10の実3方針は未開始。
- M7.18案は未採用。非アクティブdesktopは音声を隔離せず、旧binaryでsilent flagが無効となるP1と例外時Player残留P2を独立レビューが指摘。起動せず提案を取り下げ、ゲーム/masterはM7.17へ戻した。新しい隠し起動機構を追加せず、Run-PurchasePolicyも時間合意なしで起動前に拒否する。M7.18準備時18/18・Console0/0は実施記録のまま保持し、存在しない配布版の合格へ使わない。

- 非QA配布候補: Builds/M7.17-ReleaseCandidate-1.0.0、内容1.0.0/M7.17、134697871bytes/37.12秒build成功。6ゲームDLLからQa/Editor/Test型依存がないことをCecilで検査し各DLLSHAを拘束。Player未起動。最初のmetadata検査はCecil二重参照で失敗し保全、reflectionによる読取で修正。
- 配布候補r2: Artifacts/FootballIdle-1.0.0-M7.17-ReleaseCandidate-r2.zip、52281247bytes/209files、SHA a642f392337e1f8f83fa8c270d80507fa1b28dc4194b9a2ab54dc2c493bf94f7。全CRC/SHA検証済み。provided UI/Pipeline license通知を追加しr1を保全して改訂。ゲームbinary不変。説明書/承認仕様/master/価格/未確認一覧を同梱。完成版・起動合格ではない。
- 新規spawnのm7_release_readonly_reviewは保存/経済/進行/UI/証拠/追加10境界を読取のみ確認し、新たに成立するP1/P2なし。財布capの実入金1とbaseRewardサンプル10の区別は仕様10/18に整合。最終全QA未確認のまま。review記録を保全。

- プロジェクト＋取得済みEvidence snapshot: Artifacts/LazyKickers-project-evidence-20261117T024951Z.zip、82729336bytes/2720files、SHA 05e82183a6721eaf48274a35a72d38ba782d648db25522249f3a2981605cfe48。全CRC/個別SHA照合。Builds/cache/Git履歴を除外した11:49時点の未完成checkpointで、Windows候補は別zip。Artifacts/README.mdに両方の参照を記載。
- その後、Evidence/原仕様/承認参照をGitの改行変換対象外へ指定。2332ファイルがworking treeとcommitted blobでバイト一致（git-exact-byte-inspection.json）。最初の照合は新規生成snapshot metadata未追跡で停止し、その理由を保全、追跡後batchで全件照合。snapshot自体のrawは変更していない。最終snapshotでは追加した.gitattributesも含める。

## 主要な取得証拠

- M0〜M5段階別build/verdictを維持。M6.3通常1hは実3604.748秒/online3600秒、342TD/3420coin、off0、Codec合格（Evidence/M6.3-M6H-20261116190024）。旧途中終了は不合格で保全。
- 通常値1.12/seed1/no-cheer/no-offline/all-skipの3方針完走: Evidence/M7.8-Policy-{run,pass,balanced}-20261116214047。各379購入/支出54,049,213、初回結果・終了保存・独立検算合格。run9966.80s/pass10479.20s/balanced10002.95s、中央値2.779h。調整前実測として保全。加速候補1.10は中央値4.809hの予測で、実時間証拠ではない。旧cohortのL1〜3は21.5〜24.5分、5分以上購入間隔はパスの300.000秒1件（最後の報酬Lv30、他は全上限）と調査。M7.8-cohort-reportに各league TD/分と購入待ちをrawから記録。
- 正常値runのセーブを3者SHA一致で複製し、実2313TD追加→100000TD/初13実績、続けて短縮境界の3更新/4回目禁止/全15実績/firstClear保持/4seasonID/最終1328coinを独立検算。Evidence/M7.16-earned-100k-M5-20261117002746、M7.16-retained-seasons-M5-20261117003059。継続不在230219+61573は別勘定で、no-offline初回時間へ混ぜない。reader8製品Codecで中間/終了28保存のschema/checksum/state/raw不変を確認（M7.17-retained-codec-inspection.json）。
- M7.13短縮4season/UI150は18画面の実JSON/PNG1280x720/18px以上/overflow0、確認初期Back、倍率1/2/3通知を検算。ending-0/confirm-2 PNG視認。Normal時間/性能へ流用禁止。
- 最大UI: M7.14-M7Menu-20261116235521、stock/QB-only: M7.14-M7Menu-20261116235614、通常UI: M7.14-M7Menu-20261116235427。全valid操作到達/実寸/収支検算、後者初TD10.503s。別Playerタイトル読戻し・再開で財布12+不在21+2TD20=53、保存/設定/UTC整合。物理キー入力とは呼ばない。
- M7.17-M6-20261117010709: 10phaseをUI150%で再実行、Native QA_FAILURE/Exception0、Python金融検算合格。破損/未来/両破損/明示newの退避、最大8h半額、再試行/再加算防止等。独立再読36JSONすべて1280x720/UI150/最小19.85px/overflow0、31PNGの寸法一致。resumed-initial.pngが5枚欠落し、完全な視覚証拠は未確認。retry結果/corrupt復元表示/reset確認の3PNGを視認。製品Codec58正常/想定保護8拒否。12秒mainthread停止はOSsleepの代用にしない。
- M7.16-M6-20261117002307は同負例10phase+製品Codec58保存合格/想定保護8件の拒否を確認。想定外のDecode失敗は許さない方式。
- 自作87slice/8背景/12SFX/2BGM/jingle。13固定音源、同種0.1s/TD3音程、clip/mute/接続検査。モデル音声入力非対応のため聴感確認済みとはしない。

## 性能の判定と阻害候補

- M7.9部分試行177秒とM7.10前面準備301秒は不合格/不成立。OS前面化要求が拒否。前面10分p95は未確認、背景17msを代用しない。
- M7.12-Performance-M7Menu-20261116232913は実3606.231s/online3600。描画数cutoff旧不備+privateのOLS正で未確認。M7.14-Performance-M7Menu-20261116235728は修正版実1h完了だがprivate/unityAllocatedの正傾向で未確認。他の有界構造・heap等が安定でも全体を合格にしない。図/生CSV/全失敗を保全。
- 登録基準はDocs/performance-measurement-plan.mdを維持。tail中央値/高水位だけへ緩和する案は独立レビューの微小連続増加の反例があり**不採用**。観測1hに限定し、CIが0を跨ぐだけで不存在を言わない。次は新1.10で測定/必要なら計測負荷やnative割当の原因を調査。診断用カテゴリcounter実装とEditor能力確認は完了。Releaseでの取得・原因同定・実機検証は時間合意後。再分析でobjects2274一定、allocated12段階の増分を記録したが原因未特定。Docs/memory-investigation.md、Editorでのcounter名列挙はPlayerの代用にしない。

## 次の必須作業

1. 使用中PCの検証時間と別Windows環境の有無をasync質問済み、回答未取得。時間の推定や無回答を合意にしない。実S3はユーザーと実行時間を相談するまで停止。Evidence/M7.17-RealSleep-20261117012308はAPI成功だが約16.827秒でUSB controllerにより早期復帰、600秒不成立で不合格。wake timer解除・検証Player2個終了済み。時計/電源設定/入力機器設定は変更しない。再測定には実低電力区間のPower events/QPC/unbiasedとquote/raw ring/実保存の独立照合が必要。
2. 1.10のrun/pass/balancedを新規から実時間で再測定。 通常Run-PurchasePolicyの例外時finallyを追加し元process/SafeHandleを保持、PID再取得を廃止。実finally ASTへ例外注入しheadless子2個のうち対象だけ終了することを確認（policy-runner-cleanup.json）。実Player再開時の結合確認は残る。非アクティブdesktop起動案は安全上の指摘により不採用。実Playerでの実行は時間相談が必要。中央値4〜6h目標。全実測中OSsleep禁止。
3. 最大200/30・1920x1080標準の前面600s p95<=20ms、実1h memory/ID/history/ball非継続増加を最終値で測る。過去2hourは未確認のまま原因/計測を調査し、新規証拠を取る。
4. 最新通常/最大UI・実績日本語・負例UI150の再読、全操作/応援連打・移動・再開/quiet reducedの実Player結合、最新Codec全保存確認（M7.17負例とM7.16保持通しは完了）。
5. 別Windows/EditorなしQA28は利用可能環境未取得。Sandbox/VMware/VirtualBox既知実行環境なし。同PC別folder代用禁止。他の可能作業を尽くしてから最小ユーザー対応。
6. packagerの版一般化とbuild/source/testの出所結合は完了。追加準備中のSource課題で完成範囲を狭めない。QA01〜28正本acceptance.csvのStage欄を最新証拠へ更新、最終版欄は全て未確認（Stage限定と区別）。Docs/ReleaseReferenceへ承認変更反映仕様/同一SHAのmaster/全379価格/役割・強化・league・実績・守備を出力し、受入未完を明記。最終仕様/masters/変更履歴/操作保存制限/非QA配布版一致/全指紋、自己差分と証拠確認、最後に新規spawnで読み取り独立レビュー。

全完成証拠・QA全合格・重大既知0でのみ完了。未阻害必須作業が残る間は継続。必要な仕様変更は確認する。実時間・性能・別PCの証拠を模擬で置換しない。


## 阻害監査

M7.19診断準備、M7.20出所修正、今回監査の連続3 goal turnで、時間合意/別Windows環境の未取得が同じ条件として継続。前回turnは成果物と出所是正を進めたprogress。今回はorigin・binding・archive・全28受入を再読し、14要求群の完了未証明をM7.20-completion-audit.jsonへ記録。現在Player0、既知ローカルVM/Sandboxコマンド/実行ファイルなし（他の環境不存在の断定ではない）。質問への新回答なし。

独立read-only監査では、今すぐの必須コード修正や模擬の追加を必須化する根拠なし。残った一覧/18件表現/変更履歴の3記録を整備した。今後の必須進展は実Player新観測に依存する。未確認を合格にせず全scope保持。最小ユーザー対応は、前面/音/スリープを許せるPC非使用の開始日時と、別Windows環境の利用可否。これらが得られるまでgoalはblocked判定対象で、未完成のまま保全する。
