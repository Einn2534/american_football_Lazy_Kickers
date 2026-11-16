# 制作・検証状態

更新: 2026-11-16（日本時間）。目標: 仕様1.0の全条件を満たす完成版1.0.0。**未完成／目標は継続中**。

## 正本と決定

- ユーザー指定仕様を `Docs/american_football_idle_spec_v1.txt` に原文コピー。全748行を読了。添付文書内の指示は仕様として扱い、ユーザーの指示を優先。
- 適用規則: `F:/Unity/AGENTS.md`。プロジェクト固有AGENTS.mdは存在しなかった。既存ファイルは空だった。
- 最新版を使うという追記により6.3 LTSの版制約を置換。公式リリースとCLIで確認した正式安定版 **6000.6.9f1 (8c45277fb9c5)** に固定。beta/alphaを採用しない。仕様の経済・保存数値は変更しない。
- リリース根拠: https://unity.com/releases/editor/whats-new/6000.6.9f1 （2026-11-12公開）。選択時の一覧: `Evidence/unity-release-selection.json`。
- Unity CLI 1.0.0-beta.13、Editor導入済み、Personalライセンス有効。CLIのプロジェクト生成は既存空ディレクトリを拒否したため、同じEditorの `-createProject` を使用。既存ディレクトリは削除しない。
- UIはuGUI/TMPを使用。シーン・Prefab・meta/GUIDはEditorが生成。Gameplay MCPは他プロジェクトへ展開しない。
- 基準PCは `Evidence/reference-pc.json`。i7-12700F / RTX 3080 / RAM約32GB / Windows 11 Home build 26200。性能の合否は未測定。

## 現状と次の必須作業

- M0: プロジェクト・固定版・パッケージロック・3シーン生成済み。現Windowsビルド成功（`Evidence/M0-build.log` / `Evidence/latest-build.json`、115,369,431 bytes）。`Builds/M0-1.0.0/FootballIdle-1.0.0.exe` は工程用で完成品ではない。
- 初回PlayerのTMP Settings不足は修正。builtin uGUI 2.6のTMPヘルパーが物理Packagesパスを見つけないため、解決済み実パスから同じ非対話インポートbackendを使用。`Evidence/tmp-import.log` に成功。過程のPackageInfo名前衝突コンパイルエラーも完全修飾で修正。失敗ログを別名保全。
- EditMode 3/3 (`Evidence/M0-editmode.xml`)、PlayMode 1/1 (`Evidence/M0-playmode.xml`) 合格。現Playerログは `BOOT_OK`、ゲーム由来の例外なし。Editor起動ログに既存LicensingClientの初期ハンドシェイク警告があるが再接続後ビルド・テストはexit 0。
- **M0合格**: 6000.6.9f1でWindows起動、1280×720の日本語画面・版表示・終了ボタンを実Playerで確認。終了クリック後ウィンドウ消失を確認。前ターンの画面取得制約は、最新ウィンドウを選択し公開AX操作Raiseで前面化すると解消。Computer Useの画像を直接観測した（2026-11-16、window 209459064）。これはM0起動確認でありQA25等の全UI合格ではない。
- ライブEditor Console: `Evidence/M0-console-status.json`、`M0-console-errors.json`。compilationFailed=false、errors=0、warnings=0。テスト3+1合格と実起動の証拠を合わせM0を判定。
- 前ターンPlayer26320・再確認Player52248・UI操作Playerは終了済み。常駐headless Editor PID33872、Pipeline port7800が接続済み（再利用前にプロセス確認）。生成・パッケージ・ビルド・テストのbatchは終了済み。
- M1: 20Hz時計、供給、RB、移動、攻撃IDと固定球プール、一度だけの得点、再出発、財布を実装。EditMode10/10 (`Evidence/M1-editmode.json`)、PlayMode2/2 (`M1-playmode.json`)、コンパイル成功・Consoleエラー0 (`M1-compile.json` / `M1-console-errors.json`)。Windowsビルド成功115,393,335 bytes、`Builds/M1-1.0.0/FootballIdle-1.0.0.exe`、`Evidence/M1-build.json`／`M1-build-command.json`／`M1-hashes.json`。通常値の実Player初TD/無操作10分は未確認。仮図形/文言はM1工程用と表示しM7までに置換する。
- M1 Player PID50304を新しいターンで再確認し実UIからゲーム開始を観測。初TDはGame初期化後のStopwatch9.856秒、論理9.900秒、10コイン。実時間8分まで45TD/450コイン、在庫50以下、連続ログ正常。`Evidence/M1-player-10min.log`、`M1-realtime-verification.json`、`M1-verification-in-progress.md`。10分完了の最終確認は未実施。次回も同じPID/ログを確認し、消失や終了を確認するまで勝手に再起動しない。
- 独立読み取り専用レビュー（m1_readonly_review）で構成検証不足・クリック起点の時間未測定・テスト名の誤読を検出。構成検証を追加、NewGameTimingをはじめからonClick冒頭に追加、テスト名を実対象へ修正。経済数値・シミュレーション挙動は変更していない。詳細の再レビュー回答待ち。全ゲーム完成前の独立レビューは別途必須。
- 修正版 **M1.2**: `Builds/M1.2-1.0.0/FootballIdle-1.0.0.exe`、`Evidence/M1.2-build.json`（115,396,103 bytes）。EditMode13/13 (`M1.2-editmode.json`)、PlayMode2/2 (`M1.2-playmode.json`)、コンパイル成功/Consoleエラー警告0 (`M1.2-compile.json` / `M1.2-console-errors.json`)。実Player新規起動PID67532、ログ`M1.2-player-10min.log`。起動直後のCUA一覧取得で物理Escape停止が返り、このターンのUI操作を中止。「はじめから」操作・クリックから初TD・修正版10分は未確認。
- 次回はM1旧版の10分結果を保全し、修正版のクリック起点初TDと10分を実測してM1合格を判定する。`Tools/verify_m1_log.py --log Evidence/M1.2-player-10min.log --output Evidence/M1.2-realtime-verification.json --require-click-timing`。実Playerプロセスとログを先に確認し、GUI操作は新しいCUAセッションでウィンドウ再選択すること。
- 続行ターンでPID50304/67532/33872の実在を再確認。旧M1は実時間540.006秒・51TD/510コインまで正常。M1.2はタイトル待機。新しいCUAセッションでwindow53151622を選択し、M1.2タイトル表示を確認したが、「はじめから」クリック時に再び物理Escape停止。入力結果は未確定なので次回ログを先に確認。反復する阻害はGUI制御中の物理Escapeで、最小のユーザー対応はM1.2の「はじめから」を一度押し、10分放置すること（ゲーム外でのEscもComputer Use停止になるため測定開始の代行が有効）。それまで初TDクリック実測を合格にしない。
- 読み取り専用再レビュー回答: 指摘3件はコード上解消、新たな重要懸念なし。M1.2の実時間証拠と最終provenance捕捉は依然必要。レビュー自体で実測を代用しない。
- 旧M1は実時間10分まで進んだが56TD/560コインで期待57TDと不一致。浮動小数点floatの0.6秒が13tickに延びる実装不具合を発見。時間DTOをdoubleへ修正し、3TD周期9.9/20.4/30.9秒と10分57TDを回帰テストへ追加（M1.3、EditMode14/14・PlayMode2/2）。仕様値や期待値を変更していない。変更の理由と経済/保存への影響はDocs/change-log.md。旧M1は不合格として保全。旧M1と未開始M1.2の自分のPlayerは実パス一致を確認して終了、セーブ機能前なので既存保存データへの操作なし。
- 反復するCUA停止に依存せず実Playerの通常UI開始イベントを一度呼ぶ、検証ビルド限定の `-qaStart` を追加（M1.4）。実時間時計・通常値を使用し、初TDと10分の画面をScreenCaptureで保存、605秒で終了。`LAZYKICKERS_QA`がない通常ビルドには含めない。物理マウスでの開始と混同せず、最終の全操作確認は別途必須。
- M2〜M8未着手。各工程の完成条件を満たしたビルドを残してから次工程へ進む。QA03のM1境界注入は合格だが実守備の接触結合はM3で再確認する。
- QA01〜QA28: 全て未確認。自動テストだけで視認性・操作・実時間・性能・別環境を合格にしない。
- 全価格配列を `Tools/generate_master.py` で十進生成し検算一致。構成は `Assets/Resources/Data/game-config.json`。Noto CJK原本のcommitとライセンスを記録し、日本語フォントを同梱。uGUI/TMP・Test Framework・Pipelineと推移依存はロック済み。M0コミットd08c675、M1以降は未コミット。
- 配布exeは共通stubなのでexe単体SHAでは同定不足。`Tools/capture_provenance.py`で全配布ファイルとsourceBasisを捕捉。M0は`--source-ref d08c675e5febb1abe737152f209ff2421313c825`で旧ソースを明示。M1.2最終確定時にもソースcommitと全配布ハッシュを捕捉する。旧M1のprovenanceはM1.2ソースへ付け替えない。
- 完成前に自己差分確認と、指定どおり読み取り専用のspawn_agent独立レビューを行う。
- 別Windows環境への接続は現在未確認。QA28は別環境の証拠が必要。同一PCの別フォルダ起動で代替しない。他の実行可能作業を先に進める。

## 合否の原則

仮素材・仮文言・未接続操作は完成扱いしない。短縮データ・模擬時計は対象境界テスト専用。既知重大不具合0件、全QA合格、実時間3方針・性能・別PC証拠、納品物が揃うまで完了にしない。数値変更時は理由と経済・保存影響を記録。必要仕様変更はユーザー確認。
