# Android 16でのボール位置の比較

2026年12月3日（日本時間）、専用の Android 16 エミュレーター `emulator-5570` を使い、両版とも1080×1920で撮影した。実際に遊んで2人目の走者を雇ったときの保存（3TD、手持ち0）をそれぞれの撮影前に読み込み、2人とも右へ走っているときの画面を選んだ。APKの上書き直前と起動前に取得した端末の保存は、SHA-256 `68aafcd57a42da63db95dafc8f62706b33ca282054cb7657bb91b26bf0b11413` で一致した。[撮影開始時の保存](device-profile-initial.json)・[APKと更新時の照合](install.json)

左は旧版、右は修正版。原寸画面に写った下の走者を同じ走行姿勢で揃え、122×122ピクセルずつ切り出して最近傍で3倍にした。旧版は球の中央が口に重なっている。修正版は顔が出て、球が腕とユニフォームに重なる。革の部分の中心は原寸で約23ピクセル下がった（画面上端から1181.14→1203.72）。上の走者にも各1球が見える。[左右比較](comparison.png)・[旧版の原寸](before-multiple.png)・[修正版の原寸](after-multiple.png)・[切り出し座標と検算](device-observation.json)

掲載用の5枚は、比較を終えた同じ端末のゲームデータを初期化し、新しいチームで通して撮影した。試合開始から9.905秒で最初のTDと10コインを得た。3TDの30コインで2人目を増員し、11TDの時点で80コインを使って得点報酬を10→11に強化した。L1の39TD・収益418でL2に移動し、OLを1人増やすと財布は134→54になった。[初TD](store-source/01-touchdown.png)・[初増員](store-source/02-first-recruit.png)・[報酬強化](store-source/03-reward-upgrade.png)・[L2](store-source/04-next-league.png)・[OLの増員](store-source/05-blocker.png)・[原寸とSHA](store-source-provenance.json)・[Unityログ](store-session-log.txt)
