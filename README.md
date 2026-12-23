# Avatar Auto Thumbnailer

![](https://brsk2099.github.io/avatar-auto-thumbnailer/cover.png)

VRChatアバターのサムネイルをUnity上で撮影し、VRChatに登録済みの画像を差し替えるエディター拡張です。
自分のアバターのサムネを全部同じ見た目に揃えたくて作りました。

## 導入方法

### VCC経由で入れる方法

https://brsk2099.github.io/avatar-auto-thumbnailer/ を開いて「VCC に追加」を押し、VPMリポジトリを追加します。そのあと、VCCのプロジェクト管理画面で Avatar Auto Thumbnailer をインストールしてください。ALCOMでも同じ手順で入ります。

### unitypackageで入れる方法

[BOOTH](https://booth.pm/ja/items/9490390)か[Releases](https://github.com/Brsk2099/avatar-auto-thumbnailer/releases)からunitypackageをダウンロードし、Unityにドラッグしてインポートします。

## 動作環境

- Unity 2022.3
- VRChat SDK - Avatars 3.10.6以上
- RigのAnimation TypeがHumanoidのアバター
- Build TargetがWindows

Build TargetがAndroid / iOSのときは撮影できません。Build SettingsでWindowsに切り替えてください。

## 使い方

1. VRC Avatar Descriptorが付いているGameObjectに、Add Componentから Avatar Auto Thumbnailer を追加します。追加すると撮影が始まり、1200×900のPNGがプロジェクト直下の `AvatarThumbnails` フォルダに保存されます。
2. Inspectorでポーズと背景を選びます。背景の変更はすぐに反映されます。ポーズ、カメラ、写さない物の名前を変えたときは「サムネを撮り直す」を押してください。
3. 「VRChatのサムネを差し替える」を押すと、VRChatに登録されている画像だけを更新します。アバターの再アップロードは不要です。

Blueprint IDがまだないアバターでは差し替えできません。先にアバターをアップロードしてください。

### ポーズ

待機 / まっすぐ立つ / ピース / 両手ピース / 手を振る / ほっぺに手 / 腰に手 / 手を後ろに / 自分のアニメーション

腕の位置はHumanoidボーンの位置から計算します。「自分のアニメーション」では、任意のAnimation Clipと使う時点（0〜1）を指定できます。

### 背景

スタジオ / ホワイト / ピンク / ミント / ラベンダー / 夕焼け / 星空 / 水玉 / ストライプ / キラキラ / 好きな色 / 好きな画像

「影をつける」をオフにすると、アバターの後ろの影を消せます。

### カメラ

角度、ズーム、高さを変えられます。「頭が切れないように引く」がオンのときは、耳や帽子が画像の上端にかかると自動でカメラを引きます。

## 自動更新

「アップロードしたら、サムネも自動で更新する」がオンのとき（初期設定はオン）は、Windows版のアップロードが終わるたびに撮影し直し、登録済みの画像と差があれば差し替えます。**確認ダイアログは表示されません。** 不要な場合はオフにしてください。

- Android / iOS版のアップロードでは動作しません。
- 差し替え前の画像は `AvatarThumbnails/_old` に保存されます。
- 撮影ごとのわずかな違いで更新し続けないように、画像全体の平均で色の差が1.5未満（0〜255）のときは更新しません。小さなアクセサリーだけを変えた場合などは、手動で差し替えてください。

## ほかのツールとの併用

- Modular AvatarなどのNDMF対応ツール：NDMFの処理を適用したあとの状態を撮影します。撮影には複製を使うので、シーン上のアバターは変わりません。
- Avatar Optimizer：1.0.1以降は、未知のコンポーネントの警告が出ません。
- PCSS For VRC（リアル影）：撮影時だけ通常のlilToonに置き換えます。リアル影はサムネイルに写りません。
- Light Limit Changer：lilToonの明るさの上限を1.0にして撮影するので、アバターに設定した上限の影響を受けません。
- Poiyomi：初回の撮影時にシェーダーのコンパイルが入り、1分ほどかかることがあります。

コンポーネントはIEditorOnlyなので、アップロードされるアバターには含まれません。

## 撮影できないとき

| 表示 | 対処 |
|---|---|
| ビルド対象をPC（Windows）にしてから撮影してください | Build SettingsでWindowsに切り替える |
| VRC Avatar Descriptorと同じオブジェクトに付けてください | コンポーネントをアバターのルートに付け直す |
| Humanoidのアバターではないので撮影できません | FBXのRig設定でAnimation TypeをHumanoidにする |
| シェーダーエラーでピンク色に写っています | Unityを再起動する。直らないときは、使っているシェーダーを入れ直す |
| TexTransToolの準備が終わりませんでした | Unityを再起動する |

写したくないオブジェクトがあるときは、「そのほか」の「写さない物の名前」にGameObjectの名前を入れてください。

## 通信について

VRChatへの接続にはVRChat SDKのAPIとログイン情報を使います。通信先はVRChatだけで、このツールがパスワードを保存したり、ほかのサーバーに送ったりすることはありません。

## ライセンス

MIT License

[BOOTH](https://booth.pm/ja/items/9490390)の「コーヒー代」も、中身は無料版と同じです。
個人制作の非公式ツールで、VRChat Inc. とは関係ありません。

画像のモデル：[オリジナル3Dモデル「rurune」-ルルネ-](https://booth.pm/ja/items/5957830) ©Paryi（IKUSIA）
