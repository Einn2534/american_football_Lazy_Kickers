# M0 基盤 — 合格

2026-11-16（日本時間）、内容1.0.0／工程M0／Unity6000.6.9f1。完成版ではない。

- Windows x64ビルド: `M0-build.log`、`M0-build.json`。115,369,431 bytes。3シーンと固定Editor・固定パッケージ。
- EditMode: `M0-editmode.xml` 3/3合格。構成数・十進価格合計、不正ID・不均等守備の拒否。
- PlayMode: `M0-playmode.xml` 1/1合格。EventSystem1件、ボタンの操作可能状態と初期フォーカス。実クリックは別途下記で確認。
- Console: `M0-console-status.json`／`M0-console-errors.json`。コンパイル失敗false、Consoleエラー0・警告0。
- 実Player: 1280×720で日本語タイトル、1.0.0/M0表示、制作中表示、終了ボタンを直接観測。Computer Useでwindow209459064のAX Raise後に画面取得。終了ボタン中央(640,542)をクリックし、次のウィンドウ一覧で消失を確認。
- 失敗履歴: 初回PlayerはTMP Settings不足。`M0-player-attempt1.log`。builtinパッケージを正しい実パスから非対話インポートして解消。`tmp-import.log`。途中のコンパイルエラーも修正済み。

M0の「固定版で空のWindowsビルドが起動」を満たす。QA01〜28、ゲーム完成・保存・性能・別環境をこの証拠で合格にはしない。
