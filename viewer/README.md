# kintone 調査結果ビューアー（WinForms）

`kintone-platform-guide` の調査報告書（本編 `index.html`・解説編 `2026-highlights.html`）を
読み込んで、1 つの画面で確認するための Windows フォームアプリケーションです。

成果物 HTML をそのまま読み込むため、HTML を更新すれば F5（再読み込み）で内容が入れ替わります。
アプリ側に調査結果のコピーは持っていません。外部パッケージは使っていません（.NET 10 / WinForms のみ）。

## 起動

```
start.cmd
```

または

```
dotnet build KintoneGuideViewer.slnx -c Release
src\KintoneGuideViewer.App\bin\Release\net10.0-windows\KintoneGuideViewer.App.exe
```

デスクトップのショートカット「kintone 調査結果ビューアー」からも起動できます
（`tools\create-shortcut.ps1` で作成。Release ビルドの EXE を直接指しています）。
アイコンは `build\make-icon.ps1` が生成した `app.ico` を EXE に埋め込んでいます。

成果物フォルダーは次の順で自動的に探します。見つからない場合は
［ファイル］＞［成果物フォルダーを開く］で指定してください。

1. 起動引数（第 1 引数）
2. 前回読み込んだフォルダー（`%APPDATA%\KintoneGuideViewer\settings.json`）
3. 実行ファイルの上位 8 階層までにある `index.html`、または `kintone-platform-guide` フォルダー
4. `%USERPROFILE%\Desktop\Calude\kintone-platform-guide`

## 画面

| タブ | 内容 |
| --- | --- |
| ホーム | 調査基準日・章数・表数・API 数・出典 URL 数・未確認件数の集計、ファイル一覧（ダブルクリックでブラウザーを開く）、本編 第1章「エグゼクティブサマリー」 |
| 本編 | 左の章ツリー（節まで展開）＋本文。表（結合セル含む）・手順・コード・注意喚起・要点カードを HTML と同じ体裁で描画。下段にその章が引用している出典を一覧（ダブルクリックでブラウザーを開く） |
| 解説編 | 「2026年の5大変化」を同じ部品で表示 |
| アップデート履歴 | 本編 2-6「月次アップデート全量」、3-2(d)「JavaScript API の追加」、4-8「REST API のアップデート履歴」を 1 つの一覧に。種別・年・キーワードで絞り込み |
| API 一覧 | 4-3「REST API 全一覧」、4-4「User API」、3-2「JavaScript イベント／API」、6-5「MCP ツール」を 1 つの一覧に。種別・分類・キーワードで絞り込み |
| 表一覧 | 両文書のすべての表（50 表）を所在つきで列挙。選んだ表をグリッドで表示し、行の絞り込みと CSV 出力ができる |
| 出典 | 本文が引用している外部リンクを URL ごとに 1 件（166 件）。区分（公式／MS公式／GitHub／二次）とキーワードで絞り込み。［URL 疎通確認］で到達可否をまとめて確認（この操作のときだけインターネットへ接続します） |
| 未確認事項 | 本編 第8章の一覧（観点別）と、本文中で【未確認】バッジが付いた文。ダブルクリックで本文の該当章・節へ移動 |
| 横断検索 | 本文・表・アップデート・API・出典・未確認を空白区切りの AND で検索。行のダブルクリックで該当タブへ移動 |

キーボード: `Ctrl+O` フォルダー選択 ／ `F5` 再読み込み ／ `Ctrl+1`〜`Ctrl+9` タブ切り替え。
各一覧は CSV 出力（Excel で開けるよう BOM 付き UTF-8）に対応しています。

## 画面の確認（自動撮影）

```
KintoneGuideViewer.App.exe --shots docs\screenshots
```

全タブを順に開いて PNG を保存し、そのまま終了します（`docs\screenshots` に 10 枚）。

## 構成

```
viewer/
  KintoneGuideViewer.slnx
  start.cmd                          起動（未ビルドなら Release ビルドしてから起動）
  build/make-icon.ps1                アイコン生成
  tools/create-shortcut.ps1          デスクトップにショートカットを作る
  src/KintoneGuideViewer.Core/       HTML の読み取り・抽出・検索（UI に依存しない）
    HtmlTokenizer.cs                 最小限のトークナイザー
    GuideHtmlParser.cs               section/h2/h3/h4/p/ul/ol/table/pre/div.note 等を本文モデルへ
    Model.cs, TextUtil.cs            本文モデル・結合セルの展開
    Extractors.cs                    出典・未確認・アップデート・API・表の抽出
    SearchService.cs                 横断検索
    GuideWorkspaceLoader.cs          フォルダーの解決と読み込み
  src/KintoneGuideViewer.App/        WinForms（タブごとに partial class）
    Rendering/                       RTF 組み立て・ブロック描画・配色
  tests/KintoneGuideViewer.Tests/    xUnit（実際の成果物 HTML を読んで検証）
```

## テスト

```
dotnet test KintoneGuideViewer.slnx -c Release
```

パーサー・抽出・検索の 72 件。成果物と同じリポジトリ内で実行してください
（テストは上位階層の `index.html` を探して読みます）。
