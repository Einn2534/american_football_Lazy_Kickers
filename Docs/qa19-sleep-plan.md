# QA19 実スリープの測定準備

通常3購入方針と全メモリ測定の完了後に実施する。現時点では計画と能力確認のみで、QA19は未確認。OS時計・セーブ時刻を操作せず、S3を実測する。

検証専用の新規プロフィール2個を通常値で開始する。60秒以上のオンライン収益を観測して自動保存し、一方は通常メニューで一時停止、他方はOS最小化のまま進行する。後者の実自動保存時刻から29秒後を開始予定とし、UTCと単調時計を残して実OSスリープを要求する。600秒後の絶対UTCへwake timerを設定する。要求が遅れた場合、API失敗、別測定Playerが残る場合は実施しない。

復帰時には実Playerのquote・候補確定・閉じる・通常進行・終了を採取する。開始直前の最終処理UTCから復帰までを精算し、保存からの約29秒を二重精算しない。一時停止側は入金0・通常TD/進捗/オンライン秒増分0であることを照合する。実S3の入口/出口をWindows電源イベントでも確認し、要求600秒、実測のUTC差・QPC差・unbiased clock差・復帰遅延を省略せず記録する。金額はquoteを信じるだけでなく、7桁小数UTC差とclaimに残る生のtick/base bucketから率を独立計算する。60秒の保存後も停止まで約29秒間サンプルが進むため、60秒時点の率で代用しない。実値が要件を満たさなければ合格にしない。

このPCはpowercfgでS3利用可能、AC wake timer有効。絶対wake timerの作成/解除とnativeError=0を確認（Evidence/wake-capability.json）。これは実復帰の証拠ではない。powercfg /waketimersの列挙は管理者権限不足で利用できなかった。電源設定は変更しない。既存のSeShutdownPrivilegeは無効で存在するため、補助process内でのみ有効にし、APIが拒否した場合は失敗を残す。

Windows 8以降の相対waitable timerは低電力中の時間を含まないため、正のFILETIMEによる絶対UTCを使う。[Microsoft SetWaitableTimer](https://learn.microsoft.com/en-us/windows/win32/api/synchapi/nf-synchapi-setwaitabletimer)。同APIは成功を返してもERROR_NOT_SUPPORTEDになり得るので成功時もlast errorを検査する。

実スリープはhibernate/force/disableWakeを全てfalseとして要求する。[Microsoft SetSuspendState](https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-setsuspendstate)。Stopwatchの基盤QPCはWindowsのスリープ時間を含むため、UTC差と独立に併記する。[Microsoft high-resolution timestamps](https://learn.microsoft.com/en-us/windows/win32/sysinfo/acquiring-high-resolution-time-stamps)。
