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
- M1: 供給、RB、移動、得点、再出発、財布とQA01〜04を実装・検証する。M2〜M8未着手。各工程の完成条件を満たしたビルドを残してから次工程へ進む。
- QA01〜QA28: 全て未確認。自動テストだけで視認性・操作・実時間・性能・別環境を合格にしない。
- 全価格配列を `Tools/generate_master.py` で十進生成し検算一致。構成は `Assets/Resources/Data/game-config.json`。Noto CJK原本のcommitとライセンスを記録し、日本語フォントを同梱。uGUI/TMP・Test Framework・Pipelineと推移依存はロック済み。git初期化済み、まだコミットなし。
- 完成前に自己差分確認と、指定どおり読み取り専用のspawn_agent独立レビューを行う。
- 別Windows環境への接続は現在未確認。QA28は別環境の証拠が必要。同一PCの別フォルダ起動で代替しない。他の実行可能作業を先に進める。

## 合否の原則

仮素材・仮文言・未接続操作は完成扱いしない。短縮データ・模擬時計は対象境界テスト専用。既知重大不具合0件、全QA合格、実時間3方針・性能・別PC証拠、納品物が揃うまで完了にしない。数値変更時は理由と経済・保存影響を記録。必要仕様変更はユーザー確認。
