# Avatar Auto Thumbnailer

![](https://brsk2099.github.io/avatar-auto-thumbnailer/cover.png)

VRChatアバターのサムネをUnityで撮って、そのまま登録するツールです。
自分のアバターのサムネを全部同じ見た目に揃えたくて作りました。

## 入れ方

### VCC経由で入れる方法

https://brsk2099.github.io/avatar-auto-thumbnailer/ を開いて「VCC に追加」を押します。そのあと、VCCのプロジェクト画面で Avatar Auto Thumbnailer を追加してください。

### unitypackageで入れる方法

unitypackageをUnityにドラッグして、Importを押します。[BOOTH](https://booth.pm/ja/items/9490390)か[Releases](https://github.com/Brsk2099/avatar-auto-thumbnailer/releases)からダウンロードできます。

## 動作環境

Unity 2022.3 と VRChat SDK - Avatars 3.10.6 以上が必要です。

## 使い方

アバターのルート（VRC Avatar Descriptorが付いているオブジェクト）に、Add Componentから Avatar Auto Thumbnailer を付けると撮影が始まります。

ポーズと背景はInspectorのボタンで選びます。背景は押すとすぐ変わります。ポーズやカメラを変えたときは「サムネを撮り直す」を押してください。手持ちのアニメーションや画像も使えます。

アップロード済みのアバターは「VRChatのサムネを差し替える」でサムネだけ更新できます。アバター本体をアップロードし直す必要はありません。

## 自動更新

「アップロードしたら、サムネも自動で更新する」にチェックが入っていると、PC版をアップロードするたびにサムネを撮り直して、見た目が変わっていればVRChat側も差し替えます。**このとき確認は出ません。** 勝手に変わると困る人はチェックを外してください。

差し替える前のサムネは、プロジェクトの `AvatarThumbnails/_old` に残っています。

ほんの少しの変更だと、変わっていないと判断されることがあります。そのときは手動で差し替えてください。

## うまく撮れないとき

- Quest（Android）やiOS向けの設定では撮れません。Windowsに切り替えてください。
- Humanoidのアバター専用です。
- Poiyomiのアバターは、最初の1回だけ1分くらいかかることがあります。
- リアル影（PCSS）やLight Limit Changerが入っていても撮れますが、リアル影はサムネには写りません。
- 写ってほしくない物があるときは、Inspectorの「そのほか」にオブジェクトの名前を入れてください。

## そのほか

ログインはVRChat SDKのものをそのまま使っています。パスワードを入力する場所はありません。

個人で作ったもので、VRChat Inc. とは関係ありません。

MIT Licenseです。

[BOOTH](https://booth.pm/ja/items/9490390)でも配布しています。「コーヒー代」の方も中身は同じです。

画像のモデル：[オリジナル3Dモデル「rurune」-ルルネ-](https://booth.pm/ja/items/5957830) ©Paryi（IKUSIA）
