# FieldJump の紹介画像を撮り直す

Docs のトップページと専用ページ、共有用カードに使う横向きのダッシュジャンプを撮影する。撮影ツールは開発用で、プラグインの配布 DLL には含めない。

## 撮影前の準備

- CRC 3D 3 に撮影対象の FieldJump と DevBridge を入れておく。雲を写す場合は FieldTweaks の雲とゲームのポストプロセスを有効にする。FieldJump の `ReduceSkirtSway` と `AdjustFollow` はオンにする。
- 観覧車のあるフィールドでメイドを1人連れ、手をつないでいない状態で立ち止まる。メニューを閉じ、撮影が終わるまで移動キーやカメラを操作しない。撮影中は主人公とメイドが一時的に移動する。
- 以下では FieldJump リポジトリを作業ディレクトリとする。ゲームの場所が異なる場合は PowerShell と C# のパスを変更する。

```powershell
dotnet build tools/capture/Capture.csproj -c Release -p:GameDir="D:\CRC 3D 3"
```

## DevBridge で連写する

CRC3D3.DevBridge の `eval_csharp` に次のコードをまとめて渡す。撮影用 DLL はメモリに読み込むので、BepInEx へのコピーやゲームの再起動は不要。

```csharp
var root = @"D:\CRC 3D 3\work\CRC3D3.FieldJump";
var dll = root + @"\tools\capture\bin\Release\netstandard2.1\FieldJumpCapture.dll";
var shot = System.Reflection.Assembly.Load(System.IO.File.ReadAllBytes(dll)).GetType("JumpPhoto");
var folder = root + @"\obj\photo\" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss");
shot.GetMethod("Take").Invoke(null, new object[]{ folder });
shot.GetField("Status").GetValue(null)
```

数秒後、同じセッションで次の式を評価し、保存枚数とフォルダを確認する。

```csharp
shot.GetField("Status").GetValue(null)
```

撮影ツールは終了時に段差を消し、撮影前の位置、向き、カメラ、時間設定を復元する。追従を再開したメイドは移動することがある。撮り直すときは前の撮影が終わってから実行する。0 枚の場合はフィールド、同行状態、障害物の有無を確認する。

## 構図とカットの選び方

[JumpPhoto.cs](JumpPhoto.cs) の `Shoot` で高さ 1 m の段差を置き、ゲームの追従処理でメイドに跳び越えさせる。`Render` では雲とポストプロセスを残すために `Camera.main` を使う。

| 項目 | 設定 |
| --- | --- |
| 段差の基準位置、進行方向 | (-34.937, -0.99998, -121.265)、Y 軸回り 29° |
| 開始位置 | 段差から主人公は前方 10 m、メイドは後方 3.5 m |
| カメラ | メイドの進行位置から右 3.25 m、前 0.65 m、基準面から高さ 0.77 m |
| 注視点、画角 | 前 0.28 m、高さ 2.98 m、垂直画角 35° |
| 連写 | 1920 × 1080、60 fps 換算で 2 フレームごとに最大 16 枚 |

前回は `p36-8.jpg`（9 枚目）を採用した。踏み切りのタイミングや雲の位置は毎回変わる。番号を固定せず、後ろ脚とつま先が伸び、頭から靴まで空を背景に収まるカットを選ぶ。スカートの乱れや通行人の写り込みも確認する。

```powershell
# 保存先は DevBridge が返したフォルダに合わせる
$folder = 'obj/photo/20261212-191827'
ffmpeg -i "$folder/%02d.jpg" -vf "scale=360:-1,tile=4x4" -frames:v 1 "$folder/一覧.jpg"
```

## Docs に反映する

隣の `CRC3D3.Docs` で依存関係をインストールし、Chrome と FFmpeg を使える状態にする。次の例は 9 枚目を選んだ場合。WebP はトップページと専用ページで共用する。

```powershell
ffmpeg -y -i "$folder/08.jpg" -c:v libwebp -quality 92 ../CRC3D3.Docs/docs/public/home/field-jump.webp
if ($LASTEXITCODE) { throw 'WebP への変換に失敗しました' }
Set-Location ../CRC3D3.Docs/scripts/card
# render.mjs の処理対象をメモリ上で FieldJump に絞る
$source = Get-Content -Raw -Encoding UTF8 render.mjs
$loop = 'for (const card of cards)'
if (!$source.Contains($loop)) { throw 'render.mjs のループを確認してください' }
$source = $source.Replace($loop, 'for (const card of cards.filter(c => c.file.endsWith("field-jump.jpg")))')
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$source | node --input-type=module
if ($LASTEXITCODE) { throw 'カード生成に失敗しました' }
Set-Location ../..
npm.cmd run build
git status --short
```

`npm.cmd run card` は全カードを再生成するため、上の例では対象を絞っている。`docs/public/card/field-jump.jpg` が更新され、頭やつま先が切れていないか確認する。ここまでの作業では公開しない。
