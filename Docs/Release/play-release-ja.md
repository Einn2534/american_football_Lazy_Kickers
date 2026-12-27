# 日本のGoogle Playへの提出準備

確認日 2026年12月2日。公開名は「芝まちタッチダウン」。本体を無料配信し、任意のリワード広告と見た目を変える非消費型商品1点で収益化する。価格の設定、広告審査、ストア配信、売上の発生は、それぞれ所有者のアカウントで確認する。

## Androidと掲載素材

| 確認事項 | このゲームの提出条件 |
|---|---|
| 対象API | 新規のスマートフォン用アプリは Android 16 / API 36 以上。最終AABの `targetSdkVersion` を確認する。対応OSの下限はAPI 26、ネイティブABIはarm64-v8a。[対象API要件](https://support.google.com/googleplay/android-developer/answer/11926878?hl=ja) |
| 16 KBページ | API 35以上の64ビット用ネイティブコードが対象。AABの配置設定、生成APKのZIP境界、各 `.so` のELF LOAD境界を確認する。実行時のページサイズは端末の `adb shell getconf PAGE_SIZE` で区別する。[16 KBへの対応](https://developer.android.com/guide/practices/page-sizes) |
| 形式・署名 | 新規公開はAndroid App BundleとPlay App Signing。アップロード証明書の指紋と、配信用アプリ署名証明書の指紋を別々に記録する。[アプリ署名](https://developer.android.com/studio/publish/app-signing) |
| 日本語掲載物 | ストアアイコンは512×512の32ビットPNGで1,024 KB以下。フィーチャーグラフィックは1024×500のJPEGかアルファなし24ビットPNG。スマートフォン用は2〜8枚、各辺320〜3840px、各8MB以下、本作は縦9:16のプレイ画面。無料・順位・価格を画像に書かない。[プレビューアセット](https://support.google.com/googleplay/android-developer/answer/9866151?hl=en) |

## 所有者が用意するもの

1. Play Console で本人・組織、連絡先、販売者のお支払いプロファイルと入金手段を確認する。アプリ内購入を販売する場合は、無料で配布するアプリでもデベロッパーの住所などが表示される。日本での消費税の取り扱いは事業者の所在地で変わる。日本拠点で日本のユーザーに販売する場合、Googleはデベロッパーが消費税の算出・請求・納付を担うと案内している。[本人・販売者情報](https://support.google.com/googleplay/android-developer/answer/13628312?hl=ja)・[税の国別案内](https://support.google.com/googleplay/android-developer/answer/138000?hl=ja)
2. 新しいゲームを日本語・無料・日本配信で作成し、既存のパッケージ名 `jp.lazykickers.footballidle` を使う。新規登録・パッケージ所有権の確認が表示されたら、そのアカウントで完了する。アプリ内アイテムに `shibamachi_club_colors` と通常の「購入」オプションを1つ登録し、日本の価格と販売地域を設定して有効にする。テーマの価格表示はPlayの商品詳細に従う。[アプリの作成](https://support.google.com/googleplay/android-developer/answer/9859152?hl=ja)・[1回限りの商品](https://developer.android.com/google/play/billing/one-time-product-multi-purchase-options-offers)
3. AdMob にAndroidアプリとリワード広告ユニットを登録する。報酬は換金・譲渡できないゲーム内のコインとTD数（得点の記録）。利用者が選んだ場合だけ広告を表示し、視聴完了時に付与する。AdMobの「プライバシーとメッセージ」で対象地域向けメッセージを作成・公開し、表示地域で同意・変更を試す。公式テスト枠での視聴は収益を発生させない。[リワード広告のポリシー](https://support.google.com/admob/answer/7313578?hl=ja)・[UMPの導入](https://developers.google.com/admob/android/privacy)
4. 所有するサイトにプライバシーポリシーを公開する。原稿は `privacy-ja.html`。本作のストアで実際に使える問い合わせ先を登録し、公開ページにも同じ窓口を明示する。公開URLを未ログイン・国外から開けること、編集不能のHTMLとして読めることを確認し、ConsoleにURLを登録する。ゲーム内でも設定から本文を開けることを確認する。[ユーザーデータ](https://support.google.com/googleplay/android-developer/answer/10144311?hl=ja)
5. ストア掲載情報に所有するデベロッパーサイトを設定する。AdMobが提示する**本人の販売者ID**の行を、そのドメインの `/app-ads.txt` に掲載する。ストア掲載後にAdMobのアプリをPlayページへ関連付け、アプリの確認と準備状況の審査を確認する。広告の配信制限やフィル率はここで確認できる。非公開トラックだけではこの審査を完結できない場合がある。[app-ads.txtによる確認](https://support.google.com/admob/answer/14538460?hl=ja)・[アプリの準備状況](https://support.google.com/admob/answer/10564477?hl=ja)

## リリース署名とインストール

Unity 6000.6.9f1を使う。所有者の端末で、Unityを起動するプロセスの環境に次の**公開情報**を設定する。AdMobアプリIDは `SHIBAMACHI_ADMOB_APP_ID`、リワード広告ユニットIDは `SHIBAMACHI_REWARDED_ID`、Play Consoleに表示されるこのゲームのBase64形式の**ライセンス用RSA公開鍵**は `SHIBAMACHI_PLAY_LICENSE_PUBLIC_KEY`。ライセンス公開鍵はレシート照合に使う。アップロード用の秘密鍵やパスワードはこれらの欄に入力しない。

ビルド対象をAndroidに切り替え、Player Settings の Publishing Settings で所有者のアップロード用カスタムキーストアとエイリアスを選んでローカルでパスワードを入力する。`Build > Lazy Kickers > Google Play release AAB` で `Builds/Android/Shibamachi-release.aab` を生成する。専用入口がテスト広告ID・未設定のライセンス公開鍵・デフォルトのデバッグ署名を拒否する。出力の更新日時、SHA-256、versionCodeを記録する。Consoleに以前アップロードしたversionCodeは再使用できない。[アップロード鍵とアプリ署名鍵](https://developer.android.com/studio/publish/app-signing)

下記はJDK・Android SDK・bundletoolが利用可能な所有者のPowerShellで行う。環境変数 `BUNDLETOOL_JAR` は公式の実行可能なbundletool JARのパス。`ANDROID_SERIAL` は専用の接続端末のシリアル、`SHIBAMACHI_APKSIGNING_KEYSTORE` と `SHIBAMACHI_APKSIGNING_ALIAS` はローカルのAPKセットの署名に使うキーストアのパスとエイリアス。パスワードは表示された入力欄に入れる。テスト用の別端末または新規エミュレーターを使えば、異なる署名の既存アプリとセーブに影響しない。[bundletoolの公式手順](https://developer.android.com/tools/bundletool)

```powershell
$bundle = 'Builds/Android/Shibamachi-release.aab'
$set = 'Builds/Android/Shibamachi-release-device.apks'
Get-FileHash -Algorithm SHA256 $bundle
jarsigner -verify -verbose -certs $bundle
keytool -printcert -jarfile $bundle
java -jar $env:BUNDLETOOL_JAR validate "--bundle=$bundle"
java -jar $env:BUNDLETOOL_JAR dump manifest "--bundle=$bundle" --module=base
java -jar $env:BUNDLETOOL_JAR dump config "--bundle=$bundle"
java -jar $env:BUNDLETOOL_JAR dump resources "--bundle=$bundle" --values
java -jar $env:BUNDLETOOL_JAR build-apks "--bundle=$bundle" "--output=$set" --overwrite --connected-device "--device-id=$env:ANDROID_SERIAL" "--ks=$env:SHIBAMACHI_APKSIGNING_KEYSTORE" "--ks-key-alias=$env:SHIBAMACHI_APKSIGNING_ALIAS"
java -jar $env:BUNDLETOOL_JAR install-apks "--apks=$set" "--device-id=$env:ANDROID_SERIAL"
adb -s $env:ANDROID_SERIAL shell pm path jp.lazykickers.footballidle
adb -s $env:ANDROID_SERIAL shell dumpsys package jp.lazykickers.footballidle
adb -s $env:ANDROID_SERIAL shell monkey -p jp.lazykickers.footballidle 1
```

各コマンドの成功を確認して進む。`jarsigner` の署名検証成功と `keytool` のSHA-256を所有者のアップロード証明書と照合する。`dump resources` の `club_ads_app`、`club_reward_unit`、`club_license_public_key` が所有者の設定と一致することを確認する。テスト専用リソース名の文字列がSDK自体に含まれることがあるため、この3項目の値を読む。生成したAPKセットで新規試合・TD・増員・再開を行う。最後にPlayの内部テスト経由でも同じAABをインストールし、Play配信用証明書と実効versionCodeを照合する。ローカルのAPKセットの署名とPlayが配信するAPKの署名は異なる場合がある。以前のv5デバッグ署名APKからの上書きは配信用証明書と署名系譜が一致する場合に限る。

## 収益化の受け入れ確認

| 項目 | 所有者が残す証拠 |
|---|---|
| リワード広告 | 専用のテスト端末をAdMobに登録。表示された報酬額を控え、同意が必要な地域のフォーム、完了時だけ1回付与、中断・読み込み失敗・端末オフライン時の無付与、閉じて通常プレイを確認。本人やテスターが本番広告をクリックして収益を試すことは避ける。[公式テスト広告](https://developers.google.com/admob/android/next-gen/rewarded) |
| 購入 | 内部テストの配信対象とライセンステスターの両方にテスト用Playアカウントを追加。日本のPlayアカウントで表示価格を比較し、承認テストカードでテーマ付与。購入をキャンセルした場合と遅延決済が保留の間は付与されず、遅延承認後は再開・復元で付与されることを確認する。商品未有効・Play未接続なら購入不可の表示に戻る。[Google Play課金のテスト](https://developer.android.com/google/play/billing/test) |
| 復元・取消 | 確定後の注文番号と確認済み状態を本人のConsoleで確認する。ライセンステスターの未確認注文は約3分で返金される。別のテスト端末で同じアカウントを使って復元し、オフライン再開で取得済みテーマが維持されること、注文管理で**払い戻しと権限取り消し**を行い再照会すると解除されることを確認する。通常の注文は購入確定から3日以内の確認が必要。[1回限りの購入ライフサイクル](https://developer.android.com/google/play/billing/lifecycle/one-time) |
| 信頼範囲 | 本実装はローカルゲーム用に、Playの結果・アプリID・商品ID・レシート署名を端末で検証し、再照会で所有状態を更新する。端末のキャッシュがオフラインの間に発生した返金を即時検出する機能やサーバー側のレシート検証はない。Googleは不正対策として購入トークンを自社バックエンドから照合する方式を推奨している。[購入の保護](https://developer.android.com/google/play/billing/security) |
| 計測 | 広告の概算収入は「表示回数 ÷ 1,000 × 広告のeCPM」。課金の概算は「実売価格 × 決済成立件数」から返金・税・該当手数料等を調整する。ゲーム内のコインに円換算はない。AdMobレポートとPlayの収益レポートを同一期間・同一通貨で照合する。2026年9月30日以降の日本の新規インストールでは、通常の単発取引は標準のサービス手数料20%に対象のPlay請求手数料5%が加わる。年間売上・プログラム資格により異なる。稼働前の売上やeCPMは未測定。[Google Playの手数料](https://support.google.com/googleplay/android-developer/answer/112622?hl=ja) |

## Consoleでの申告根拠

Android用Gradleモジュール `ShibamachiStore.androidlib` はGoogle Mobile Ads Next-Gen 1.7.0、User Messaging Platform 4.0.0、Google Play Billing 9.1.0を直接参照する。第三者広告ネットワークのメディエーションアダプターを追加していない。Unityの `UnityConnectSettings.asset` ではAnalytics、Ads、Engine Diagnostics、Cloud Diagnosticsが無効。Unityプロジェクトの設定と、GoogleのSDKが実際に収集する情報の両方を根拠にする。[広告SDKの導入](https://developers.google.com/admob/android/next-gen/quick-start)・[Billingのリリースノート](https://developer.android.com/google/play/billing/release-notes)・[Unityの診断データ](https://docs.unity.com/en-us/cloud/developer-data/prerequisites)

検証用のリリース構成で生成した統合Manifestには、広告SDKの `INTERNET`、`ACCESS_NETWORK_STATE`、`READ_BASIC_PHONE_STATE`、`AD_ID`、課金SDKの `BILLING`、WorkManagerの `WAKE_LOCK` と `FOREGROUND_SERVICE`、アプリ固有のレシーバー保護権限が入る。位置・連絡先・カメラの権限はない。ゲーム進行は終了中にサービスを常駐させず、復帰時に保存時刻から計算する。提出するAABでも統合結果を取り直し、Consoleにフォアグラウンドサービスの用途が表示された場合は依存ライブラリ由来の宣言と実際の利用を確認する。[フォアグラウンドサービス申告](https://support.google.com/googleplay/android-developer/answer/13392821?hl=en)

| 項目 | 入力判断と根拠 |
|---|---|
| 広告・アクセス | 「広告あり」、アプリ内購入あり。ログインを要求する画面はない。機能の確認はタイトルから開始でき、広告とテーマ購入は任意。「広告ID」の使用は、最終AABの `com.google.android.gms.permission.AD_ID` と広告SDKの開示に合わせて「使用あり」、用途に広告・マーケティング、分析、不正防止を含める。[SDK開示](https://developers.google.com/admob/android/next-gen/privacy/play-data-disclosure) |
| 収集・共有 | 「データの収集・共有あり」。Google広告SDKが収集・共有し得るものは、IP由来のおおよその位置情報、アプリの操作（広告表示・タップ・視聴）、クラッシュログ・診断・動作性能、端末等の識別子（広告ID、アプリセットID等）、該当するアカウント識別子。広告配信・効果測定・不正防止。広告は任意。初期化時にOSの概算位置利用を無効にし、正確／概算の位置権限は求めない。UMPでは同意の状態を確認する。[広告SDKの公開項目](https://developers.google.com/admob/android/next-gen/privacy/play-data-disclosure)・[データセーフティの分類](https://support.google.com/googleplay/android-developer/answer/10787469?hl=ja) |
| 購入・決済 | 商品の照会・購入・復元・購入確認でGoogle Playが取引を処理。購入履歴は「アプリの機能」のために扱い、購入トークンとレシートを検証する。支払い情報を直接入力させる画面はない。アカウント作成なし。価格取得と復元は起動・再開時にも実行するため、全通信が任意という回答はしない。個別の収集・共有は決済サービス例外と販売者の実際の利用方法を照合する。[Androidのデータ種別](https://developer.android.com/privacy-and-security/declare-data-use)・[Google Play Billing](https://developer.android.com/google/play/billing/integrate) |
| 保存と削除 | 試合進行・設定は端末内のセーブとPlayerPrefsを利用する。広告報酬受領の記録とテーマの所有状態も端末に保持する。アプリ独自のアカウントやクラウドセーブはない。ローカル記録の削除、Googleの履歴や広告IDの個別管理をポリシーに記載した。広告SDKの転送時TLSは公式開示あり。Consoleの全データ向け暗号化・削除に関する回答は、問い合わせ窓口を含む所有者の運用とSDK設定を確認して確定する。 |
| 年齢区分 | IARC質問票は「ゲーム」。ドット絵の架空選手が競技内で接触・タックル・転倒をする。負傷・流血、武器、性的表現、賭け、換金、薬物、チャットやユーザー投稿はない。選手・設備に使うコインは試合で獲得し、テーマ購入は確定内容のデジタル商品。競技内の接触を質問文に従って区別する。広告はG相当の上限設定。本人が回答し、日本の算定結果と証明書を保管する。[IARC質問票](https://support.google.com/googleplay/android-developer/answer/9859655?hl=ja) |
| 対象年齢 | 初見プレイヤー向けのスポーツ運営ゲーム。IARCの算定結果とは別に、実際に想定する層を本人が選ぶ。子どもを対象に含める場合は、広告の対象年齢シグナルや該当SDKのFamilies適合を含めて確認し、必要な変更を行ってからその層へ配信する。G相当の広告上限だけでFamiliesへの適合を申告しない。[対象ユーザーの設定](https://support.google.com/googleplay/android-developer/answer/9867159?hl=ja) |

2023年11月13日以降に作成した新規の個人デベロッパーアカウントでは、製品版アクセス申請時に最低12人が直前の14日間継続してオプトインしたクローズドテストが必要。内部テストによる購入確認やローカルのUnityテストと区別する。[個人アカウントのテスト要件](https://support.google.com/googleplay/android-developer/answer/14151465?hl=ja)
