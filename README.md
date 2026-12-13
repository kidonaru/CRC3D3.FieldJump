# CRC3D3.FieldJump

CRC 3D 3 のフィールドで段差や障害物を跳び越えられるようにする BepInEx プラグインです。

- `Space` でジャンプする。ダッシュ中はより遠くまで跳べる
- 主人公が歩き出したときや再びダッシュしたときに、同行メイドがすぐに反応する。遅れると加速し、近づくと減速する（`[Follow]` の `AdjustFollow` で切り替え可能）
- 同行メイドは段差を自動で跳び越える。距離が開きすぎると主人公の近くにワープする
- ダッシュ中とジャンプ中はスカートの揺れを抑える
- フィールドの三人称視点で壁が主人公を遮るとカメラが近づき、壁を抜けると元のズーム距離に戻る（`[Camera]` の `AvoidWalls` で切り替え可能。既定は `true`）

## 導入と使い方

導入方法・使い方・設定は、ドキュメントサイトにまとめています。

- [FieldJump のページ](https://kidonaru.github.io/CRC3D3.Docs/plugins/field-jump)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

## 開発

- `dotnet build -p:GameDir="D:\CRC 3D 3"` でビルドする。ゲーム本体の DLL を参照するため、`GameDir` または環境変数 `GAME_DIR` でゲームフォルダを指定する
- ゲームを終了してから `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` を実行すると、DLL が `BepInEx\plugins\CRC3D3.FieldJump\` にコピーされる

## リリース

`gh auth login` で GitHub CLI にログインする。ゲームフォルダは環境変数 `GAME_DIR` またはリポジトリ直下の `.env` で指定する。両方に設定した場合は環境変数が優先される。

1. `bump-version.bat patch` でバージョンを上げ、README の変更履歴に追加された `TODO` を書き換えてコミット・push する
2. `release.bat` で `output\` に配布用 zip を作り、中身を確かめる
3. `deploy.bat -DryRun` で公開前のチェック結果とリリースノートを確認し、`deploy.bat` で GitHub Releases に公開する

## 変更履歴

### 2026/12/13 v0.8.0
- フィールドの三人称視点で、主人公とカメラの間に壁があるとカメラが主人公に近づきます。壁を離れると元のズーム距離に戻ります。
- 壁の回避は初期設定で有効です。無効にするには、設定ファイルの `[Camera]` で `AvoidWalls = false` にします。

### v0.7.0
- 初回リリース
