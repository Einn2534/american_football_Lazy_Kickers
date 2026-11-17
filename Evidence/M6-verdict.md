# M6 不在と復旧 — 未完了

追記: 正常値60分はM6.3-M6H-20261116190024/verification.jsonで合格。実3604.748秒・論理3600秒・342TD/3420coin、購入/不在0、UI開始から初TD10.192秒。最終exited実保存を製品Codecで検証し、一時間PNGも視認。最小化指定起動であり、最小化状態維持・最大構成性能・実OSsleepは別確認。以下の実行中記述はこの追記で更新する。

候補配布: Builds/M6.3-1.0.0、内容1.0.0 / M6.3、Unity6000.6.9f1。ソース456e4cc6ac2f4185c735d174e6d75e686b3e9c1c。全配布/ソース指紋はM6.3-provenance.json。Build成功129,999,391bytes/13.714474秒、QA専用UI自動入力あり。

compile完了、Consoleエラー/警告0、EditMode/PlayMode117/117合格（M6.3-final-compile.json、M6.3-final-console.json、M6.3-finaltests.json）。独立レビューはM6-independent-review.md。時計逆行のP2をM6.3で修正、金額規則は不変。

M6.3-M6-20261116184938/verification.json: 10processすべてexit0。fixtureの過去入金1200/雇用支出105/財布1095から、cap不在57600+通常30→財布58725、retry1209固定+通常30→財布2334、逆行0+通常30→1125、再起動分8のみ、破損バックアップ復元、未来形式/両破損の原本ハッシュ保全、新規確認後の原本退避、復帰直後quitの57600+22→58717を確認。paused中間保存、最終exited、coin/income/offline/TD/league/seasonの各不変条件を検算。製品SaveCodecで正常32ファイルを読み戻した。

実PlayerのUI状態はM6.2でfailure/retry/未来タイトル/破損復旧時刻/確認画面を視認済み。M6.3も同じ通常Buttonイベントによる実画面・実保存を記録。wake2回目はquote/paused実保存あり、PNGなし。物理マウスとは区別する。

限界: 明示時刻・率fixtureと12秒main-thread停止は境界試験であり、実OSsleep600秒、最小化/停止の実機操作、別Windows、性能の代用にしない。M6.2-M6H-20261116183022の通常値60分は別Playerで実行中、現時点未確認。これら未確認が残るため工程/QA19/全体を合格扱いしない。

初回M6.3-M6-20261116184908はWindows PowerShell5でCLI引数の引用符が失われ、fixture作成前に中止。ゲームを起動していない。PowerShell7の直接スクリプト実行で解消し、失敗ログも保全した。
