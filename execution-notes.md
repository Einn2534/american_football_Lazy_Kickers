# 実行ノート

## 2026-12-05　余ったOLがブロックに加勢

守備を担当していないOLは、自分のレーンで味方が担当している守備へ寄り、ブロックに加勢する。加勢が増えると拘束が延びる。守備のゲージに金色の「＋」を付け、OLの詳細で意味を読めるようにした。ブロック1回につき加勢人数の最大値で一度だけ差分を加え、同じ人数が出入りしても時間を繰り返し足さない。加勢分は最大1.8秒未満で、終わったあとの守備の耐性0.8秒はそのまま。[試合処理](Assets/Scripts/Simulation/DefenseSimulation.cs)・[ゲージ](Assets/Scripts/UI/FieldGraphic.cs)

- 守備が3人のL2で、走者と守備の条件をそろえて検査。OL3人で1.45秒、6人で2.05秒、9人で2.35秒、40人で3.01秒（40人のうち14人がいるレーン）。追加のOLを試合中に同期すると、担当レーンで進行中のブロックだけが延びる。同じプレーのブロック記録は1回。[回帰テスト](Assets/Tests/FocusedEditMode/CoreBoundaryTests.cs)
- 試合コードでL2の300秒を100乱数シードずつ実行。走者6人、強化0、購入・応援なし。OL3・6・9人のTD平均は90.26・131.93・109.68。守備1人が止まっていた時間の割合は58.0%・68.1%・71.5%。加勢で止めている時間は伸びるが、走者が通るタイミングによってTD数は変わる。[試算CSV](Evidence/AndroidPlay/OLSupport/l2-simulation.csv)
- 検証用APKは32,016,346 B。直前の転生版（32,011,198 B）から5,148 B増（Unityデータ1,811 B、ネイティブ3,340 B、ZIP等−3 B）、30.1 MBのv5から1,897,869 B増。APKとAABの検証用署名、APKの16 KBアラインメントを検査。AABは34,518,655 B。指定のマイドライブに保存し、ローカルとDriveのSHA-256が一致。[容量・SHA-256](Evidence/AndroidPlay/OLSupport/package-verification.json)・[APK](https://drive.google.com/file/d/11HUqHvoctl6S7kp24a1Ft_hdgqNgeroX/view?usp=drivesdk)
- Unity 6000.6.9f1で全69件合格。最初の実行では `-qaProfile` に絶対パスを渡したため破損セーブのUIテストが失敗した。指定を短い検証用プロフィール名に直して再実行。[テスト結果](Evidence/AndroidPlay/OLSupport/final-unity-tests.json)
- Android 16エミュレーターのL2で前版への上書き時に検証用セーブの全バイトを保持。実際に3人雇ってOL3→6人とし、守備のゲージに金色の「＋」が出ることを確認した。検証用AABをbundletoolで分割インストールし、端末と生成物のSHA-256、OL6人のセーブバイトが一致。続行後も加勢が出た。x86_64エミュレーターではホストGPUとOpenGL ES指定で確認した。公開用署名とPlay配信の検証は本人操作が必要。[OLの詳細と加勢](Evidence/AndroidPlay/OLSupport/05-ol-details.png)・[購入後の保存](Evidence/AndroidPlay/OLSupport/06-six-ol-save.json)・[分割インストール](Evidence/AndroidPlay/OLSupport/bundle-install.json)・[試合画面](Evidence/AndroidPlay/OLSupport/09-bundle-support.png)

## 2026-12-04　L1から回数制限なしで転生

ユーザーの指定に合わせて編成選択を外し、Lazy Kickersのポイント強化を参考にした。メニュー・リーグ一覧・優勝画面から転生を開き、★を割り振る。次の★に必要な通算TD、次の初TD収入、開始コイン、補給倍率を確認できる。「転生を確認」と最終確定の位置をずらし、確認時は「戻る」にフォーカスする。確定前に戻っても選手や所持金は失わない。[競合の根拠](Docs/Release/competition.md)・[操作](Docs/操作と保存.md)・[確認画面の実装](Assets/Scripts/UI/ProgressionPresentation.cs)

- 無料で何度でも転生でき、0 TDでもL1・走者1人から再開できる。通算TDが1、10、30、60、100、300、600、1,000、3,000、6,000、10,000、30,000、60,000、100,000、300,000に届くたび★1、計15個。未使用分は持ち越す。転生前に配分を自由に変更できる。通算TDが同じなら★の総数は増えない。
- TD報酬は各段階＋20%、ボール補給は各段階＋10%。開始コインは0・30・100・300・1,000・3,000。L8優勝後の転生では優勝特典が1.25 → 1.50 → 1.75倍と上がる。早期転生で優勝特典や優勝実績は進まない。TD報酬と優勝特典は掛け合わせ、最後に整数へ切り捨てる。開始金は財布にだけ設定し、リーグ収益や通算収入には加算しない。[計算](Assets/Scripts/Core/GameState.cs)・[初期化](Assets/Scripts/Progression/ProgressionService.cs)
- 旧セーブでは過去の通算TDから★を算出し、配分は0から始める。★を配分すると読込互換レベル9を要求して旧版による上書きを防止。転生を新しいシーズンIDで保存し、保存が確定してからフィールド・直近収入・不在収益サンプルを切り替える。[セーブ](Assets/Scripts/Save/SaveStore.cs)・[セッション](Assets/Scripts/Simulation/GameSession.cs)
- ★1の使い道を現行の試合・購入コードで試算。L1、通算1 TD、優勝特典なし、乱数シード1、応援・広告なし、毎ステップ買える限り走者を購入。L1クリアは温存120.30秒、TD報酬107.25秒、補給120.15秒、開始コイン95.90秒。開始コインなら2人目を0秒で雇える。ボール待ちの少ない序盤は補給の効果が小さい。終盤・全シーズンの短縮時間、初見プレイヤーの理解度は未測定。
- Unity 6000.6.9f1で64件合格。保存前の失敗、保存結果の確認待ちからの再試行、連打、上限、取消、旧版の読込を含む。初回テストでは単精度の供給成長率を小数定数と直接比較して誤差が出たため、設定値から元の速度を計算して1.10倍を検査した。[最終テスト結果](Evidence/AndroidPlay/AnySeason/build/final-test-results.json)

- Android 16（専用エミュレーター、1080×1920）。前版に今回のAPKを上書きし、起動前のセーブ14,966 Bが全バイト一致。通算63 TDで★4を確認。各Lv1にして確認を取り消すと、所持金7,320・走力Lv10・走者5人を保持。確定後は通算63 TD、今季0 TD、走者1人、所持金30、各Lv1、持ち越し★1で保存した。[上書き](Evidence/AndroidPlay/AnySeason/install-update.json)・[配分](Evidence/AndroidPlay/AnySeason/03-allocation.png)・[確認](Evidence/AndroidPlay/AnySeason/04-review.png)・[取消時の保存](Evidence/AndroidPlay/AnySeason/06-cancelled.json)・[転生後の保存](Evidence/AndroidPlay/AnySeason/08-reborn.json)
- APK 32,011,198 B（直前比＋12,816 B、内訳はUnityデータ＋10,811、ネイティブライブラリ＋2,003、ZIP等＋2）。30.1 MBのv5から＋1,892,721 B。v5との差は広告・課金を含むDEXの増加とUnityデータの縮小が主因。AAB 34,513,502 B。両者はローカル検証用署名、同じゲームコードとメタデータ。bundletool検証、16 KB整列に合格。公開用署名・Play配信は本人の操作が必要。[署名・容量・SHA-256](Evidence/AndroidPlay/AnySeason/build/package-verification.json)
- 指定のマイドライブへ共有なしで保存。サイズとSHA-256 `4c01661737bb540dca2efe448e27f84d2eba3afe3eb8fcb984f6f5b102fb28ad` がローカル・端末・Driveで一致。[検証用APK](https://drive.google.com/file/d/1_uyE7AhSIU1qNHQnUcYpGT2w30tP8TsU/view?usp=drivesdk)

- アプリ再起動後も各Lv1を保持。2度目の転生で★4をTD報酬Lv2・補給Lv0・開始コインLv2へ振り直すと、100コインから初TDで114コインに増え、リーグ収益は14になった。独立レビューでは標準倍率の画面・保存・パッケージを照合し、重大な指摘なし。[再開](Evidence/AndroidPlay/AnySeason/10-resumed.json)・[再転生](Evidence/AndroidPlay/AnySeason/14-second-season.json)・[初TD](Evidence/AndroidPlay/AnySeason/15-boosted-td.json)
- 新規開始でも最初のTDで10コインと★1を確認。開始コインLv1で転生すると残高30、通算収益10、今季・リーグ収益0になった。[初TD](Evidence/AndroidPlay/AnySeason/17-first-td.png)・[最初の★](Evidence/AndroidPlay/AnySeason/19-first-point.png)・[転生の保存](Evidence/AndroidPlay/AnySeason/21-first-cash.json)

- 同じローカルAABから基本・ARM64の2ファイルを生成。Android 16へ上書きインストールし、双方のSHA-256と転生後の保存が一致。続行後に114コイン・Lv2/0/2を確認。初TDの検証セーブも分割版で開き、開始金30コインで走者を1人から2人に増員して残高0を確認。起動ログにはUnityから `AssetPackManager` クラス欠落の記録がある。AABのモジュールは基本部分のみで、両形式で起動・試合・保存が完了した。[分割インストール](Evidence/AndroidPlay/AnySeason/bundle-install.json)・[続行](Evidence/AndroidPlay/AnySeason/24-bundle-continued.json)・[増員結果](Evidence/AndroidPlay/AnySeason/26-hired.png)・[保存](Evidence/AndroidPlay/AnySeason/26-hired.json)・[起動ログ](Evidence/AndroidPlay/AnySeason/fresh.log)

## 2026-12-03　転生の競合調査

スポーツ系4作・隣接する放置ゲーム2作を比較。シーズン更新後の開幕編成を2つから選ぶ案を現行の試合・購入コードで試算した。購入なしのL1は現行356.4秒、ラン型125.4秒、パス型123.5秒。走者だけを追加する方針ではL3到達に約16%の差が出る。ゲームへの採用は検討段階。周回全体の効果・人による操作感・収益への影響は未確認。[公式資料・プレイヤーの声・試算条件](Docs/Release/competition.md)

## 2026-12-03　×10の走力強化を2行に収める

直前の縦画面では「走力強化」「×10」「6,333コイン」に折り返され、価格のコンマがボタンの下枠にかかっていた。チームの増員・強化で共通の組み方を使用。倍率を操作名の横に小さく添え、価格の前だけで改行し、下側を広めに空けた。狭い画面や長い一括価格では文字サイズを自動調整する。[実装](Assets/Scripts/UI/PhoneStadiumSkin.cs)・[価格の表示](Assets/Scripts/UI/PhoneMatchPresentation.cs)

- 画面幅480・720の縦持ちレイアウトで×10とMAXを描画し、2行、左右の収まり、下余白8以上（Unity UI座標）を確認。×10では1行目「走力強化 ×10」、2行目「6,333コイン」の文字列を検査し、購入後のLv10と6,333コインの支出も照合した。Unity 6000.6.9f1の全56件が合格。[回帰テスト](Assets/Tests/FocusedPlayMode/RoleExplanationTests.cs)・[全件結果](Evidence/AndroidPlay/PriceRows/build/final-test-results.json)

- Android 16エミュレーター（1080×1920）の同じ6,333コインのボタンで比較。旧版は価格が下枠の内縁を4 px越えていた。新しい×10・MAX（×12）の両方で、価格の最下点（y=1256）と枠線（y=1278）の間に21 pxの余白がある。[比較](Evidence/AndroidPlay/PriceRows/comparison.png)・[×10](Evidence/AndroidPlay/PriceRows/ten.png)・[MAX](Evidence/AndroidPlay/PriceRows/max.png)・[計測方法と結果](Evidence/AndroidPlay/PriceRows/measurements.json)
- 直前版に価格検証時のセーブを戻し、APKを上書き。起動前の14,965 Bのセーブは全バイト一致。再開して×10を購入するとLv0からLv10になり、13,653コインから6,333コインを引いた7,320コインが保存された。[上書き結果](Evidence/AndroidPlay/PriceRows/install-update.json)・[購入直後](Evidence/AndroidPlay/PriceRows/receipt.png)・[保存結果](Evidence/AndroidPlay/PriceRows/purchased.json)
- 検証用署名のAPKは31,998,382 B。直前版から6,384 B増（ネイティブコード6,068 B、Unityデータ314 B、ZIPなど2 B）、30.1 MBのv5から1,879,905 B増。ローカルAABは34,500,697 B。両形式の署名とゲームコードの一致、bundletoolによるAAB検証、16 KBアラインメントを確認した。公開用署名とPlay配信後の検証は本人の鍵・Console設定が必要。[容量内訳と検証結果](Evidence/AndroidPlay/PriceRows/build/package-verification.json)
- 指定のマイドライブに検証用APKを別名で保存。共有なし。Driveから取得した容量とSHA-256（`3a12e81c6c7b2ffc1cc35c2f8232928fd5515d584617ad81ead0b9d89085fc02`）がローカルと一致した。[APK](https://drive.google.com/file/d/139uhaJzxUQkFLfsJ4u262sg6GeKvjviM/view?usp=drivesdk)

- 同じ検証用AABから基本APKとARM64用APKを生成してインストール。端末から取得した両ファイルのSHA-256が生成物と一致し、購入後の保存も引き継いだ。[分割インストール結果](Evidence/AndroidPlay/PriceRows/bundle-install.json)・[起動画面](Evidence/AndroidPlay/PriceRows/bundle-title.png)
- 読み取り専用の独立レビューで×10・MAX・購入直後の3画面を再計測。別の色判定でも×10とMAXの余白は21 px。購入直後の価格も2行目に収まり、下余白17 px。重大な指摘なし。

## 2026-12-03　試合と購入画面のラベル整理

直前版では初TDの通知の2行目が、真下の増員ボタンと同じ操作・価格を繰り返していた。チーム・設備の購入一覧にも常設のヒントがあり、縦画面ではTD報酬の購入ボタンを見るのにスクロールを要した。[修正前の初TD](Evidence/AndroidPlay/LeanUI/before/02-first-td-shortfall.png)・[修正前の設備](Evidence/AndroidPlay/LeanUI/before/04-equipment-no-purchase.png)

- 得点時の案内は実際の入金額を表示する。直下の増員ボタンに人数の変化、価格、不足額を集めた。通知がない時は固定枠を空にする。試合結果を示す数字とリーグの2つの目標はスコアボードに残した。[案内](Assets/Scripts/UI/GuidancePresentation.cs)・[試合と購入の配置](Assets/Scripts/UI/PhoneMatchPresentation.cs)
- チームの選手名に詳細を開く矢印を置き、未解放時は解放リーグを表示する。設備は同じ行で性能の変化と購入ボタンを比較できる。購入時の差分は購入した行に5秒間表示し、表示前後で一覧の行位置を変えない。設定・ヘルプ・購入確認で必要な条件は各画面から読める。[購入の表示](Assets/Scripts/UI/GamePresentation.cs)
- タイトルは新規時と継続時で主ボタンを切り替え、正常読込の定型文と副題は表示しない。データの復元・異常・新規上書き確認は表示する。モバイルのポーズメニューでは保存再試行は異常時、シーズン更新は利用可能な時に追加する。[タイトル](Assets/Scripts/UI/Bootstrap.cs)・[タイトルの配置](Assets/Scripts/UI/TitleMenuPresentation.cs)
- 独立レビューで、1,079コインの設備が1.0Kと表示される問題を発見した。費用と不足額には正確な整数を使う。1,078コインの時は「あと 1」、1,079なら購入後の残額0、MAX購入なら価格表の合計と同じ金額が収まることを検査。Unity 6000.6.9f1でEditMode 36件とPlayMode 19件、全55件合格。[Unity結果](Evidence/AndroidPlay/LeanUI/build/final-test-results.json)
- Android 16エミュレーターの1080×1920画面で、新規、初TD（財布10・不足20）、30コインで1人→2人、80コインでTD報酬を10→11に強化、その後の11コインの入金を確認。設備の一覧が84px上に広がり、両方の購入ボタンがスクロールせずに見える。購入直後と6秒後でカード位置は同じで、実際の変化のチェック表示だけが消える。6種類の試合画面で芝の下端y=1299、増員ボタン上端y=1494を確認。前回APKへ上書きした直後の生セーブ14,909 Bも全バイト一致。Androidの画面確認は標準倍率、150%の表示はUnityで検査。初見の人を対象にしたユーザーテストは未実施。[試合画面の比較](Evidence/AndroidPlay/LeanUI/match-comparison.png)・[設備画面の比較](Evidence/AndroidPlay/LeanUI/shop-comparison.png)・[位置計測](Evidence/AndroidPlay/LeanUI/geometry.json)・[更新と保存](Evidence/AndroidPlay/LeanUI/install-update.json)
- APKは31,991,998 B（直前版比＋604 B、v5の30,118,477 Bから＋1,873,521 B）。圧縮後の内訳はIL2CPP＋651 B、Unityランタイム−210 B、メタデータ＋167 B、起動設定＋1 B、ZIP構造分−5 B。ローカル検証用AABは34,494,304 B。マイドライブのAPKはSHA-256 `a804b7a6558d64a3e10997dca63b5e172e86489cbb3dafc2522b2b608881bbdf` でローカルと一致。[修正版APK](https://drive.google.com/file/d/1HC38SjwV8_WFWNYnurT1IMjIoHoJukTT/view?usp=drivesdk)
- ストア掲載5枚を最終APKの同一新規プロフィールで撮り直した。初TD、初増員、TD報酬の強化、L2進出、OL初雇用の各1080×1920原寸。掲載用ZIPを展開して5枚の元PNGと全バイト照合、全10項目の整合性を確認。ZIPのSHA-256は `ec6750b67d8722d85a83bf20a4e8e900cd6fd3e07d960e5b783eb441911323bb`。[5枚の実画面](Evidence/AndroidPlay/LeanUI/store-source)・[掲載用ZIP](Artifacts/Shibamachi-Play-JP.zip)・[APK/AAB検査](Evidence/AndroidPlay/LeanUI/build/package-verification.json)
- Androidで×10の実購入費を確認。走力強化の「6,333コイン」は全桁読めるが、ボタン内で3行となり下端の余白は狭い。[実端末相当の検証記録](Evidence/AndroidPlay/LeanUI/android-verification.md)

## 2026-12-03　空から届く補給球と常設のお知らせ欄

初期の走者が受け取る補給球と、後のリーグでQBがWRに投げるパスの両方を対象にした。走者が実際に割り当てられた球はフィールド上端から約0.78秒でその選手の手元へ落ち、着地すると胸に抱えた走行絵に切り替わる。足元の金色の目印で受取人を示す。空いている選手がいなければ在庫棚の球が上から入り、QBへの補給は投球準備の時間に合わせて短くした。パスはQBとWRそれぞれの描画位置に合わせた弧を描く。選手の所有、供給速度、得点、セーブ形式はこれまでどおり。[ボールの割当](Assets/Scripts/Simulation/FootballSimulation.cs)・[フィールド描画](Assets/Scripts/UI/FieldGraphic.cs)

試合画面は開始時からお知らせ欄の高さを確保する。空欄には「現在、お知らせはありません」を表示し、通知が来たらその場所で文と操作ボタンを切り替える。縦持ちの芝・増員ボタン、横持ち・PCの購入欄の位置は、通知の出現・期限切れ・手動で閉じる操作に依存しない。[案内の表示](Assets/Scripts/UI/GuidancePresentation.cs)・[縦持ちの配置](Assets/Scripts/UI/PhoneMatchPresentation.cs)

- 最終APKの通常速度の録画で、初球が下側の走者の胸に収まり、次の余剰球が左上の棚に落ちるまでを確認。初TDは試合開始9.919秒で10コイン。2走者の別々のレーンへの補給、L3でQBからWRへのパス成功3回（セーブの累計試投・捕球とも2→5）も確認した。[補給の短い動画](Evidence/AndroidPlay/BallDrop/supply-preview.mp4)・[棚への着地](Evidence/AndroidPlay/BallDrop/stock-detail.mp4)・[投球から捕球まで](Evidence/AndroidPlay/BallDrop/pass-sequence.png)・[端末検証の記録](Evidence/AndroidPlay/BallDrop/device-check.md)
- Android 16の1080×1920画面で、開始直後、空欄、初TD、通知を閉じた後、昇格前、3行の昇格通知、「残る」を押した後を比較。旧版で芝の下端はy=1299と1477を行き来した。最終版は7枚すべてで芝がy=397～1299、増員ボタンが1494～1674、下部3ボタンが1693～1843。独立レビュー担当も各PNGから芝の境界を再計測し、昇格の両ボタンが1行に収まることを目視確認した。[画面の比較](Evidence/AndroidPlay/BallDrop/notifications/geometry-comparison.png)・[原寸座標](Evidence/AndroidPlay/BallDrop/notifications/geometry.json)・[3行の実画面](Evidence/AndroidPlay/BallDrop/notifications/after-06-promotion-three-lines.png)
- Unity 6000.6.9f1でEditMode 36件・PlayMode 18件、合計54件すべて合格。新規の実メッシュで落下中と保持中のボールが重複しないことを検査し、480×1000の縦レイアウトで空欄・3行・閉じた後の通知枠、フィールド、増員ボタンを比較した。初回は3行通知が高さを超えたため行間を調整。昇格を見送るボタンも「残る」に短縮し、縦画面で1行に収まることを実メッシュで検査した。[全件結果](Evidence/AndroidPlay/BallDrop/build/final-test-results.json)・[修正前のテスト結果](Evidence/AndroidPlay/BallDrop/build/first-test-results.json)
- テスト用APK 31,991,394 B（直前比＋3,544 B、30.1 MBのv5比＋1,872,917 B）。直前との差は圧縮済みのUnityデータ＋3,143 B、IL2CPP＋402 B、ZIP構造−1 B。AABは34,493,700 B。両形式とも同じAndroid Debug証明書で、bundletool検査と16 KBページ対応を確認。Driveから読み戻したファイル情報と、インストール後に端末から取り出したAPKのSHA-256は `0426d10f379c55d6a829cc9388a7011b62aa025162b39e42afe4f48d7b3881fc` で一致。上書き前後の保存も全バイト一致。今回の画面検証はAndroid 16エミュレーターで実施した。[パッケージ検証](Evidence/AndroidPlay/BallDrop/build/package-verification.json)・[上書きと保存の比較](Evidence/AndroidPlay/BallDrop/after-install.json)・[マイドライブのAPK](https://drive.google.com/file/d/1ywkcCVvEOD5ZAU4eCGIg7xfhV4w8vke7/view?usp=drivesdk)

## 2026-12-03　試合中に押せないボタンが明滅する不具合

旧APK（ボールの保持位置修正版）では、試合画面を触らずに見ている間も、資金不足の増員ボタンが約0.2秒周期で明るくなっていた。画面の定期更新でボタンを一度有効にし、同じフレームで価格・クールダウンなどを照合して再び無効にしていた。Unityの色遷移はこの2回の書き込みで再生され、最終状態が「無効」のままでも明滅した。[旧版の画面録画](Evidence/AndroidPlay/ButtonFlicker/before.mp4)

- 購入・クールダウン・リーグ解放などの条件を持つボタンは、その条件で直接状態を確定。実際のタップ時のフィードバック、購入可能になったときの色切り替え、モーダル／保存中の入力制限を維持した。縦画面の応援の残り時間は秒単位で切り上げ、表示が変わる頻度を抑えた。[画面更新](Assets/Scripts/UI/GamePresentation.cs)・[スマートフォンの増員](Assets/Scripts/UI/PhoneMatchPresentation.cs)
- 新しいPlayModeテストは、購入不能・応援再使用待ちの間に表示の色遷移が再開しないことと、購入可能になった場合の色変更・再開後の操作を検査する。Unity 6000.6.9f1のEditMode 36件・PlayMode 16件、52件すべて合格。[全件結果](Evidence/AndroidPlay/ButtonFlicker/unity-tests.json)

- Android 16のエミュレーターで同じセーブから同じ操作を再生。無操作の9秒間に増員ボタンが明るくなった回数は43回から0回。応援の再使用待ち5.4秒は25回から0回、購入できない走力強化の3.9秒は19回から0回。独立レビュー担当が録画と測定値を照合した。修正版でも35コインで走者を2人から3人に増やせた。物理端末での見え方は未確認。[測定結果](Evidence/AndroidPlay/ButtonFlicker/pulse-summary.json)・[比較映像](Evidence/AndroidPlay/ButtonFlicker/comparison.mp4)・[検証方法](Evidence/AndroidPlay/ButtonFlicker/device-check.md)
- 直前のAPKに上書きし、初回起動前の保存ファイルが更新直前と全バイト一致することを確認。今回のAndroid Debug署名のAPKは31,987,850 B（直前比＋10,952 B、30.1 MB基準のv5比＋1,869,373 B）。直前との差はAPK内の圧縮後でIL2CPPコード＋10,824 B、メタデータ＋125 B、ビルド識別子＋1 B、ZIP構造分＋2 B。AABは34,490,140 B。配布用に指定されたマイドライブへAPKを別名で保存し、Driveとインストール済みAPKのSHA-256 `5744bfb46bada78eef8497d436a9f2cd6d64d3b23297a55fa4544df3ebccd842` を照合した。[保存・上書き確認](Evidence/AndroidPlay/ButtonFlicker/after-install.json)・[パッケージ検査](Evidence/AndroidPlay/ButtonFlicker/package/verification.json)・[Driveの修正版APK](https://drive.google.com/file/d/1EGSmV-i4Z7Xe1j70WEcwoqXBrJDN4vNL/view)

## 2026-12-03　走者がボールを抱える位置の修正

ユーザーの実画面では、走者が右を向くとボールがフェイスガードと口元を覆っていた。旧版は選手・腕のアニメーションを描いた後、球だけを選手の中心から一定のオフセットで上描きしていた。保持用のRB・WR・QBシートで革、縫い目、前腕を各ポーズに合わせて描き、保持球の上描きを削除した。走行中は胸と前腕で球を抱え、投球直前にはQBが手元を上げる。飛球は既存の4コマ回転と放物線を使用する。[作画原稿](Tools/author_art.py)・[描画コード](Assets/Scripts/UI/FieldGraphic.cs)・[Android比較画像、左が旧版](Evidence/AndroidPlay/BallCarry/comparison.png)

- 同じAndroid 16の専用端末、同じプロフィールで上書きを検証。修正前後の端末内APKはそれぞれ旧版と新しく作ったAPKのSHAに一致。インストール直前・直後のセーブも全バイト一致。同じ走者がボールを運ぶ旧版・新版の原寸を保存した。比較は同じ姿勢の122px四方を最近傍3倍に拡大した。独立レビュー担当は実画面から、球が顔を覆わず胸・前腕に沿うことを確認した。[更新記録](Evidence/AndroidPlay/BallCarry/install.json)・[旧版原寸](Evidence/AndroidPlay/BallCarry/before-multiple.png)・[新版原寸](Evidence/AndroidPlay/BallCarry/after-multiple.png)
- Unity 6000.6.9f1でEditMode 36件・PlayMode 15件、計51件すべて合格。エラー0。前候補のビルド入力から変化したのは保持絵3枚と描画コード1ファイル。APKとAABを展開し、修正3シートの各32,768画素と、両パッケージのIL2CPPバイナリの一致を照合。今回の動作試験はエミュレーター。物理端末、実際の広告配信・決済は再試験していない。[テスト](Evidence/AndroidPlay/BallCarry/unity-tests.json)・[変更入力](Evidence/AndroidPlay/BallCarry/changed-inputs-sha256.json)・[パッケージ内テクスチャ](Evidence/AndroidPlay/BallCarry/package/asset-provenance.json)
- 検証APK 31,976,898 B（直前比−2,576 B、v5比＋1,858,421 B）、SHA-256 `b2ec8e8b3f4e486aa118c87cb45a8e3d9d3ef0d49d44830fc465780858722567`。検証AAB 34,479,199 B、SHA-256 `baaf75740ea99ad0eb0fea5bd03d2218be99ba2e365874bbfb8b9ad38b2343db`。bundletool検証、16 KB整列、APKと分割のAndroid Debug署名を確認。今回の実行端末への上書きは単体APKを使用。オーナー用署名と提出は12月2日の記録と同じ手順。[ビルド・署名検証](Evidence/AndroidPlay/BallCarry/package/packages.json)・[オーナー用提出手順](Docs/Release/play-release-ja.md)
- 修正版APKはユーザーが指定したマイドライブに `Shibamachi-20261203.apk` としてアップロードし、Driveのファイル名・サイズを照合した。12月2日のAPKとAABは `Builds/Android/20261202/`、同日の掲載用ZIPも同じフォルダに保全。
- 修正APKの新規開始から初TD・初増員・設備強化・L2・OLを撮影し、公開用5枚と[掲載素材ZIP](Artifacts/Shibamachi-Play-JP.zip)を差し替えた。5枚とも1080×1920で元の全RGB画素と一致。[原本とSHAの対応](Evidence/AndroidPlay/BallCarry/store-graphics.json)

## 2026-12-02　芝まちタッチダウン・日本向けAndroid公開候補

本体無料。試合、増員、設備強化、全8リーグの進行に広告視聴・購入条件はない。本人が選んで最後まで見た動画にゲーム内コインを付与し、非消費型商品「サポーター・クラブカラー」でフィールドの「宵の芝」を購入・復元できる。検証にはGoogleのテスト広告を使った。広告枠への実収益、実売価格、販売・返金は所有者のアカウントで確認する。

### 判断と実装

- Gridiron Idle、Football Clicker、Football Head Coach 27、Idle Eleven、Idle Five、サッカークラブ物語の6作を比較。公式掲載・画面、公式映像の該当秒、掲載名と日付のある投稿を示した。Gridiron Idleの利用者レビューは確認できず、直接競合の利用者の声はFootball Clickerで補った。片手の操作域、初回、育成・復帰、収益化の根拠と未確認事項を各作別に記録した。[競合表と反例](Docs/Release/competition.md)
- 旧画面でも保持者の金縁と右ゴールは追えた。得点演出が0.7秒で消える点は、試合も十分に読めるという仮説への反例。購入表に価格や人数はあり、足りなかったのは「何を買うと、試合の何が変わるか」だった。育成判断を優先し、得点の実入金と次の30コイン目標を画面に残した。増員は同じボタンで1人→2人、直後に同時に運べる球と「設備へ」を案内する。設備は購入前後を球/秒またはコイン/TDで表示する。[最初のTD](Evidence/AndroidPlay/Release35/03-first-td.png)・[初増員](Evidence/AndroidPlay/Release35/05-hired.png)・[設備](Evidence/AndroidPlay/Release35/08-upgraded.png)
- 日本Playの検索で「芝まちタッチダウン」の完全一致タイトルは確認できなかった。街並み・飛ぶボールの紋章・新タイトル背景を描き起こし、本作の選手原画と組み合わせた。収録UIパーツとフォントは出典と許諾を同梱。第三者の商標についての法的なクリアランスは未確認。[名称検索](Evidence/AndroidPlay/name-search-jp.json)・[作画元](Tools/author_shibamachi_art.py)・[素材ライセンス](Docs/Licenses)
- 収益化にはGoogle Mobile Ads Next-Gen 1.7.0、UMP 4.0.0、Play Billing 9.1.0を使用。広告受領を端末に保存し、再開時に同じ報酬を二重付与しない。購入済み配色は所有状態の照会で復元し、保留時は付与しない。価格は日本のPlay商品から取得する。Playの商品がない検証環境では金額の断定や購入成功表示を避け、復元・価格再取得を用意した。[申告根拠と購入試験手順](Docs/Release/play-release-ja.md)

### 最終候補で確認した操作

ゲーム内の通常ボタンだけで進めた。API 35の新規開始→リーグ2→広告は同一プロフィール。API 36は同じAABからv5引き継ぎ、不在、保存終了、別の新規プロフィールを試した。Release35・Release36の各操作欄からリンクしたセーブは、Androidが実際に書き出したファイル。初TD直後に取得したAPI 35の初回コピーはディスク更新前のため、初TDの保存証拠はAPI 36の保存成功後のコピーを採用した。

| 関門 | 観測値と証拠 |
| --- | --- |
| 開始と初TD | 初期は1人・0コイン。API 35の開始操作から10.700秒、右端への初TDで10コイン。案内の次目標は30。API 36でも開始操作から11.199秒で1TD・10コイン・走者1、3TDで30を支払い、走者2・所持0の保存成功まで確認。[開始](Evidence/AndroidPlay/Release35/02-new-game.json)・[試合ログ](Evidence/AndroidPlay/Release35/unity-log.txt)・[初TD保存](Evidence/AndroidPlay/Release36/fresh/03-score.json) |
| 最初の雇用と強化 | 所持30で金色の増員が有効。API 35ではタップ時点で50から30を払い20、運ぶ選手2人。案内から設備を開き、所持160から80を使い80、Lv0→1、報酬10→11コイン/TD。購入後もL1の累計収益は190。[増員可能](Evidence/AndroidPlay/Release35/04-before-hire.png)・[増員保存](Evidence/AndroidPlay/Release35/05-hired.json)・[強化前](Evidence/AndroidPlay/Release35/07-before-upgrade.png)・[強化保存](Evidence/AndroidPlay/Release35/08-upgraded.json) |
| 昇格と新職種 | L1目標の30TD・累計400を通常プレイで達成。移動時49TD・L1累計520、財布236。L2の守備を確認し、80コインで「道を開ける」選手を雇用。運ぶ選手6人＋道を開ける選手1人、財布156。ここまで広告視聴・現金購入は0件。[解放](Evidence/AndroidPlay/Release35/11-league-unlocked.png)・[移動保存](Evidence/AndroidPlay/Release35/12-league-two.json)・[初OL](Evidence/AndroidPlay/Release35/14-blocker.png) |
| 広告からの復帰 | L2・強化後の提示額22。Googleの全画面テスト広告に「Reward granted」が出て閉じるとショップに直接戻り「＋22コインを保存しました」。財布156→178、49TD、L1収益520、L2収益0。保存された受領IDを確認。途中候補で先に表示された不在0の画面は再現しなかった。保存終了と再起動のタイトル時にも財布178の生保存がバイト一致。[視聴前](Evidence/AndroidPlay/Release35/15-before-ad.json)・[Googleのテスト広告](Evidence/AndroidPlay/Release35/17-test-ad.png)・[帰還画面](Evidence/AndroidPlay/Release35/18-ad-return.png)・[帰還保存](Evidence/AndroidPlay/Release35/18-ad-return.json)・[同一プロフィールの差分検算](Evidence/AndroidPlay/Release35/flows-verified.json) |
| v5から更新 | 同一パッケージ・同じ検証署名のv5実セーブを用意。上書き前・上書き直後・新タイトル時に保存ファイルのSHA-256一致。続行後も同一ID・5TD・2人・財布20。v5はAndroidのversionCodeを指す。Playで別のアプリ署名鍵を使う場合は、この私家配布版を上書きできない。アンインストールすると端末内の進行が消える。[更新順と保存](Evidence/AndroidPlay/Release36/run.md)・[Android版の説明](Docs/Android版.md) |
| 終了・再開・不在 | 引き継いだ試合で40コイン・7TDからHome→プロセス強制停止→起動→続行。32.498954秒×毎秒1/3×50%を切り捨てて5、財布45。閉じても45、請求連番に二重加算なし。「保存してタイトルへ」→強制停止→新タイトル時の保存はバイト一致。停止していた分は0、45を維持。[実画面と各生保存](Evidence/AndroidPlay/Release36/run.md)・[独立した計算結果](Evidence/AndroidPlay/Release36/flows-verified.json) |
| Unityテスト | Unity 6000.6.9f1、EditMode 36/36、PlayMode 15/15。51件合格、スキップ0。初回導線、広告レシートの再送・保存失敗・強制終了前後、購入済み配色の描画、広告からの復帰と通常の中断の違いを含む。Editorの採取時エラー0。Editorセッションの警告にはSDK探索先にある重複ツール、既存フォントのImporter、旧候補のコンパイル要求、IL2CPPによるTMPのコード分割がある。[全51件](Evidence/AndroidPlay/ReleasePackage/unity-tests.json)・[Editor](Evidence/AndroidPlay/ReleasePackage/editor-console-errors.json)・[警告](Evidence/AndroidPlay/ReleasePackage/editor-console-warnings.json) |

### サイズ・署名・提出物

| 対象 | 実測 |
| --- | --- |
| v5単体APK | 30,118,477 B。SHA-256 `25e89d89d104cee93a8eb43e336ea60b4b4a571bdf5a61d3ce2565877ce75de5` |
| 最終単体APK | 31,979,474 B。**＋1,860,997 B（＋6.18%）**。SHA-256 `263b42ec8ea14926bad57e5fb82a2d644b3216a2be34e4a755b86077ac7473fd` |
| 最終ローカル検証AAB | 34,481,775 B。SHA-256 `13feb7cb9c88684d2acf197d397c8c569045eb65f076afe7e5cf2ea84d13d521`。非Development・IL2CPP・ARM64。API 26以上／target 36、versionCode 6。検証証明書はAndroid Debug。 |
| 端末配信形態 | bundletoolで基本＋arm64の2分割に変換。API 35・36向けAPKSのSHA-256は共に `deaf80457a8761937d37f920b38ce7920ceb57a5e492f9d995f052b2e6341331`。API 35向け圧縮ダウンロード見積30,847,797 B。端末にインストールした各splitの署名とzipalignを確認。 |

容量増の中心は広告・同意・課金SDK等を含むDEXの＋2,120,860 B、Androidリソース／メタデータの＋242,230 B。Unityデータは−497,802 B、ネイティブライブラリは−63,077 B、その他＋46,948 B、ZIPヘッダー・整列・署名＋11,838 B。単体APK同士の比較には10進MBを使用した。AABの配布サイズは端末で変わる。[容量と5本のELF各LOAD区間](Evidence/AndroidPlay/ReleasePackage/size-and-alignment.json)・[2分割](Evidence/AndroidPlay/ReleasePackage/installed-bundle.json)・[配信量](Evidence/AndroidPlay/ReleasePackage/download-size.csv)

最終AABのバンドル設定はPAGE_ALIGNMENT_16K。arm64の5ライブラリの全LOAD区間と、端末用2分割のZIP境界を確認した。さらに公式Android 15の16 KBシステムイメージで実測16,384 B、配信arm64の分割をインストールし、タイトルから新規開始→初TD・10コイン→2TD・20コインを確認した。10TDで初増員30コインを実行し、所持70、走者2人の保存を確認した。[16 KB端末の保存値抜粋](Evidence/AndroidPlay/Release16K/save-after-hire.json)。専用AVDの初回OSセットアップ中はメモリ圧迫でAndroidがプロセスを終了し、同じ構成で再起動後は試合まで動作。x86_64上のARM64変換で、物理ARM64端末の検証は未実施。[16 KB環境・実行ログ](Evidence/AndroidPlay/Release16K/probe.json)・[実画面](Evidence/AndroidPlay/Release16K/gameplay.png)・[初回終了理由](Evidence/AndroidPlay/Release16K/first-launch-exit.txt)

日本向け掲載文、購入商品原稿、申告の判断表、ポリシーHTML、512×512アイコン、1024×500フィーチャーグラフィック、1080×1920の実画面5枚を準備。スクリーンショットは最終AABからインストールして撮影した元PNGとRGB全画素一致。広告事業者のテスト素材を掲載画像に使っていない。ZIP全10ファイルは展開バイトと原本を照合済み。[提出素材ZIP](Artifacts/Shibamachi-Play-JP.zip)・[元画像・ハッシュ対応表](Evidence/AndroidPlay/ReleasePackage/store-graphics.json)・[掲載文](Docs/Release/store-ja.md)

### 修正履歴と独立レビュー

競合調査と最終候補の読み取り専用レビューを別々のエージェントに依頼した。レビューで購入情報取得と保留時の扱い、広告完了直後のプロセス死亡に備えた報酬の永続化、広告から戻る時の不在0画面の優先表示、起動途中のキャプチャの混入を点検。広告レシートの再処理・失敗時の再試行、正常な広告復帰に限った0精算の自動終了を修正し、UnityテストとAndroidの実画面で再確認した。

初版AAB（`3e91e5…945fd`）とv5は専用Android 15でUnityのSwappy初期化中に起動停止。同じエミュレーター・描画APIでフレームペーシング最適化のみを無効にした候補（`9cab39…e110a`）で起動し、初TD・テスト広告＋10を確認。この候補では広告の後で不在0が先に出た。今回の最終版で直接ショップへ返ることを再試験した。試験対象はスマートフォンの縦画面で、端末の回転が有効な場合は横画面のレイアウトにも切り替わる。過去候補のログ・比較画面は `Evidence/AndroidPlay/` 直下と `Final35/Final36/FinalPackage`。最終検証は `Release35/Release36/ReleasePackage/Release16K` にまとめている。[API 35の旧候補クラッシュ](Evidence/AndroidPlay/api35-vulkan-crash.txt)・[修正前の広告復帰](Evidence/AndroidPlay/Final35/06-return-from-ad.png)

独立担当は最終SHAのビルドと証拠について、初TDの生保存、広告報酬、同一署名のv5、不在報酬、16 KB実行、掲載画像の全画素を再照合し、追加修正不要と判定した。[読み取り専用レビューの結果](Evidence/AndroidPlay/ReleasePackage/independent-review.md)

ビルド入力393ファイルのハッシュを記録し、所有していたEditorを閉じた後に全バイトの一致を再確認した。専用AVDは停止した。16 KB用のSDK・AVDは再帰削除が自動承認レビューで拒否されたため、再検証用に `D:/CodexData/Shiba16K-20261202` に保持している（ファイル論理長の合計約10.07 GB）。[入力一覧](Evidence/AndroidPlay/ReleasePackage/build-inputs-sha256.json)

### 本人の操作と未確認点

1. Play Consoleで本体の価格を無料、日本向け掲載に設定。本人情報、問い合わせ先・プライバシーURL、支払いプロファイル、対象年齢・IARC・データセーフティを確定する。子どもを対象に含める場合はFamiliesの適合確認が必要。公式要件・SDK別のデータ用途・競技内接触の申告根拠は[提出手順と判断表](Docs/Release/play-release-ja.md)に記載した。
2. 本人のAdMobアプリ・リワード枠・同意フォーム、デベロッパーサイトのapp-ads.txtを設定。Playの商品 `shibamachi_club_colors` を販売対象にして日本の価格を設定する。販売者の入金口座、Google Playの手数料・返金・税を含めた収益の確認方法も手順書に記載した。売上やeCPMは未測定。
3. 本人のカスタムアップロード鍵をUnityのPublishing Settingsで選び、本人のAdMobの2つのIDとPlayライセンス公開鍵を設定して「Google Play release AAB」を生成。未設定時のガードが停止することを確認した。ローカル検証証明書のSHA-256は `470dbff9155432bacd9112e9fc396d172dd07fac3528da6b31f0fe47ad25d1db`。所有者鍵のAABはまだ生成していない。[未設定時の実行結果](Evidence/AndroidPlay/release-signing-check.json)・[検証AAB証明書](Evidence/AndroidPlay/ReleasePackage/aab-certificate.txt)
4. 手順書のコマンドで本人AABの署名指紋・SHA、対象API・16KB対応、端末別APKSの生成・インストールを再確認する。Playの内部テストで配信用証明書と日本円価格、承認・キャンセル・保留→承認、別端末で復元、返金・権限取消、同意フォームを確認。該当する新規個人アカウントではクローズドテスト要件も満たしてから、本人が審査送信・公開する。[本人の確認順](Docs/Release/play-release-ja.md)
5. この作業ではGoogle Play配信版の決済、実配信の広告収入、第三者による商標審査、競技未経験者を募集した理解率・片手到達率の測定は行っていない。端末操作の証拠は専用Androidエミュレーターで、物理スマートフォンは未確認。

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
2. 1.10のrun/pass/balancedを新規から実時間で再測定。（2026-12-27: Run-PurchasePolicyとverify_policy_runは8リーグ前提で動かないため削除。必要なら815223eを元に作り直す） 通常Run-PurchasePolicyの例外時finallyを追加し元process/SafeHandleを保持、PID再取得を廃止。実finally ASTへ例外注入しheadless子2個のうち対象だけ終了することを確認（policy-runner-cleanup.json）。実Player再開時の結合確認は残る。非アクティブdesktop起動案は安全上の指摘により不採用。実Playerでの実行は時間相談が必要。中央値4〜6h目標。全実測中OSsleep禁止。
3. 最大200/30・1920x1080標準の前面600s p95<=20ms、実1h memory/ID/history/ball非継続増加を最終値で測る。過去2hourは未確認のまま原因/計測を調査し、新規証拠を取る。
4. 最新通常/最大UI・実績日本語・負例UI150の再読、全操作/応援連打・移動・再開/quiet reducedの実Player結合、最新Codec全保存確認（M7.17負例とM7.16保持通しは完了）。
5. 別Windows/EditorなしQA28は利用可能環境未取得。Sandbox/VMware/VirtualBox既知実行環境なし。同PC別folder代用禁止。他の可能作業を尽くしてから最小ユーザー対応。
6. packagerの版一般化とbuild/source/testの出所結合は完了。追加準備中のSource課題で完成範囲を狭めない。QA01〜28正本acceptance.csvのStage欄を最新証拠へ更新、最終版欄は全て未確認（Stage限定と区別）。Docs/ReleaseReferenceへ承認変更反映仕様/同一SHAのmaster/全379価格/役割・強化・league・実績・守備を出力し、受入未完を明記。最終仕様/masters/変更履歴/操作保存制限/非QA配布版一致/全指紋、自己差分と証拠確認、最後に新規spawnで読み取り独立レビュー。

全完成証拠・QA全合格・重大既知0でのみ完了。未阻害必須作業が残る間は継続。必要な仕様変更は確認する。実時間・性能・別PCの証拠を模擬で置換しない。


## 阻害監査

M7.19診断準備、M7.20出所修正、今回監査の連続3 goal turnで、時間合意/別Windows環境の未取得が同じ条件として継続。前回turnは成果物と出所是正を進めたprogress。今回はorigin・binding・archive・全28受入を再読し、14要求群の完了未証明をM7.20-completion-audit.jsonへ記録。現在Player0、既知ローカルVM/Sandboxコマンド/実行ファイルなし（他の環境不存在の断定ではない）。質問への新回答なし。

独立read-only監査では、今すぐの必須コード修正や模擬の追加を必須化する根拠なし。残った一覧/18件表現/変更履歴の3記録を整備した。今後の必須進展は実Player新観測に依存する。未確認を合格にせず全scope保持。最小ユーザー対応は、前面/音/スリープを許せるPC非使用の開始日時と、別Windows環境の利用可否。これらが得られるまでgoalはblocked判定対象で、未完成のまま保全する。
