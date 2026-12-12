# CRC3D3.FieldJump

CRC 3D 3 のフィールドで、ジャンプして段差や障害物を越えられるようにする BepInEx プラグインです。

- `Space` でジャンプする。ダッシュ中はより遠くまで跳べる
- 同行メイドは段差を自動で跳び越え、主人公から離れすぎると近くにワープする
- ダッシュ中とジャンプ中はスカートの揺れを抑える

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
