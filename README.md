# CRC3D3.FieldJump

CRC 3D 3 のフィールドで、ジャンプして段差や障害物を越えられるようにする BepInEx プラグインです。

- `Space` でジャンプする。ダッシュ中はより遠くまで跳べる
- 空中でも進行方向を変えられる。移動キーを離すと徐々に減速し、着地後も少しだけ勢いが残る
- 高い場所から落ちると、主人公と同行メイドが腕を広げ、着地時に膝を曲げる
- 同行メイドは主人公の近くを歩き、ダッシュすると走ってついてくる。段差は自動で跳び越え、離れすぎると主人公の近くにワープする
- ダッシュ中とジャンプ中はスカートの揺れを抑える

## 導入と使い方

- [FieldJump のダウンロード](https://github.com/kidonaru/CRC3D3.FieldJump/releases/latest)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

zip の中身をゲームフォルダ（`CRC 3D 3.exe` のあるフォルダ）へそのまま展開してください。

初回起動後にゲームを終了し、`BepInEx\config\CRC3D3.FieldJump.cfg` を編集すると設定を変えられます。

| 設定 | 既定値 | 内容 |
|---|---|---|
| `[Input] Jump` | `Space` | ジャンプに使うキー |
| `[Jump] Height` | `1.8` | ジャンプの高さ（0.2～4 m） |
| `[Follow] WarpDistance` | `20` | 同行メイドがワープする距離（3～100 m） |
| `[Motion] ReduceSkirtSway` | `true` | ダッシュ中とジャンプ中のスカートの揺れを抑える |

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

## 開発

- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`。ゲーム本体の DLL を参照するので、`GameDir` か環境変数 `GAME_DIR` が要る
- ゲームを終了してから `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` を実行すると、DLL を `BepInEx\plugins\CRC3D3.FieldJump\` へコピーする

## リリース

GitHub CLI で `gh auth login` を済ませ、環境変数 `GAME_DIR` かリポジトリ直下の `.env` にゲームフォルダを指定する。環境変数が優先される。

1. `bump-version.bat patch` でバージョンを上げ、README の変更履歴に追加された `TODO` を書き換えてコミット・push する
2. `release.bat` で `output\` に配布用 zip を作り、中身を確かめる
3. `deploy.bat -DryRun` で公開前チェックとリリースノートを確かめ、`deploy.bat` で GitHub Releases に公開する

## 変更履歴

### v0.7.0
- 初回リリース
