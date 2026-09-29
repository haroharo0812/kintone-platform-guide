namespace KintoneGuideViewer.Core;

/// <summary>文書の種別。</summary>
public enum DocumentKind
{
    /// <summary>本編（総合調査報告書）。</summary>
    Main,
    /// <summary>解説編（2026年の5大変化）。</summary>
    Highlights,
}

/// <summary>注意喚起ボックスの種別。HTML の class に対応する。</summary>
public enum CalloutKind
{
    /// <summary>リード文（lead）。</summary>
    Lead,
    /// <summary>注意（note）。</summary>
    Warn,
    /// <summary>注意・赤（note red）。</summary>
    Danger,
    /// <summary>補足・青（note blue）。</summary>
    Note,
    /// <summary>補足・緑（note green）。</summary>
    Green,
    /// <summary>ひとことで（one）。</summary>
    One,
}

/// <summary>出典の区分（バッジの class に対応）。</summary>
public enum BadgeKind
{
    /// <summary>公式（b-official）。</summary>
    Official,
    /// <summary>MS公式（b-vendor）。</summary>
    Vendor,
    /// <summary>二次（b-media）。</summary>
    Media,
    /// <summary>コミュニティ（b-comm）。</summary>
    Community,
    /// <summary>未確認（b-unv）。</summary>
    Unverified,
    /// <summary>2026 の新機能（b-new）。</summary>
    New,
    /// <summary>ワイド（b-wide）。</summary>
    Wide,
    /// <summary>スタンダード（b-std）。</summary>
    Standard,
    /// <summary>ライト（b-lite）。</summary>
    Lite,
    /// <summary>その他。</summary>
    Other,
}

/// <summary>書式付きの文字列断片。</summary>
public sealed record TextRun(
    string Text,
    bool Bold = false,
    bool Code = false,
    string? Href = null,
    BadgeKind? Badge = null);

/// <summary>本文を構成するブロックの基底。</summary>
public abstract record Block;

/// <summary>見出し（h3＝節、h4＝小見出し）。</summary>
public sealed record HeadingBlock(int Level, IReadOnlyList<TextRun> Runs) : Block;

/// <summary>段落。<paramref name="IsSource"/> は出典行（p.src）。</summary>
public sealed record ParagraphBlock(IReadOnlyList<TextRun> Runs, bool IsSource = false) : Block;

/// <summary>箇条書きの 1 項目。</summary>
public sealed record ListItem(int Level, IReadOnlyList<TextRun> Runs);

/// <summary>箇条書き。<paramref name="IsSteps"/> は手順（ol.steps）。</summary>
public sealed record ListBlock(bool Ordered, IReadOnlyList<ListItem> Items, bool IsSteps = false) : Block;

/// <summary>表のセル。</summary>
public sealed record TableCell(
    IReadOnlyList<TextRun> Runs,
    bool IsHeader = false,
    int ColSpan = 1,
    int RowSpan = 1,
    double? WidthPercent = null);

/// <summary>表。</summary>
public sealed record TableBlock(IReadOnlyList<IReadOnlyList<TableCell>> Rows) : Block
{
    /// <summary>行・列の占有を解決した「平らな」表。結合セルは左上以外を空欄で埋める。</summary>
    public IReadOnlyList<IReadOnlyList<string>> Flatten()
        => TableFlattener.Flatten(this);
}

/// <summary>注意喚起ボックス。</summary>
public sealed record CalloutBlock(CalloutKind Kind, IReadOnlyList<Block> Blocks) : Block;

/// <summary>コードブロック（pre）。</summary>
public sealed record CodeBlock(string Text) : Block;

/// <summary>流れ図（div.flow）。矢印で区切られた工程。</summary>
public sealed record FlowBlock(IReadOnlyList<string> Steps) : Block;

/// <summary>要点カード（div.kpi）。</summary>
public sealed record KpiBlock(string Title, IReadOnlyList<TextRun> Runs) : Block;

/// <summary>章（section）。</summary>
public sealed class Chapter
{
    /// <summary>HTML の section id（ch0〜ch9、toc、c1〜c5）。</summary>
    public required string Id { get; init; }

    /// <summary>章ラベル（CHAPTER 3 など）。</summary>
    public string Label { get; init; } = "";

    /// <summary>見出し（ラベルを除いた部分）。</summary>
    public required string Title { get; init; }

    /// <summary>本文ブロック。</summary>
    public required IReadOnlyList<Block> Blocks { get; init; }

    /// <summary>節見出し（h3）の一覧。</summary>
    public IReadOnlyList<string> Headings => Blocks.OfType<HeadingBlock>().Where(h => h.Level == 3).Select(h => TextUtil.ToPlainTextWithoutBadges(h.Runs)).ToList();

    /// <inheritdoc />
    public override string ToString() => Title;
}

/// <summary>1 冊の文書。</summary>
public sealed class GuideDocument
{
    /// <summary>種別。</summary>
    public required DocumentKind Kind { get; init; }

    /// <summary>文書名（ヘッダーの h1）。</summary>
    public required string Title { get; init; }

    /// <summary>副題（ヘッダーの説明文）。</summary>
    public string Subtitle { get; init; } = "";

    /// <summary>ページタイトル（title 要素）。</summary>
    public string PageTitle { get; init; } = "";

    /// <summary>ヘッダーの丸いチップ（「調査基準日 2026-09-09」など）。</summary>
    public IReadOnlyList<string> HeaderChips { get; init; } = [];

    /// <summary>読み込み元のファイルパス。</summary>
    public required string FilePath { get; init; }

    /// <summary>章。</summary>
    public required IReadOnlyList<Chapter> Chapters { get; init; }

    /// <summary>種別の表示名。</summary>
    public string KindLabel => Kind == DocumentKind.Main ? "本編" : "解説編";

    /// <inheritdoc />
    public override string ToString() => Title;
}

/// <summary>本文中で参照している外部リンク（出典）。</summary>
public sealed class SourceLink
{
    /// <summary>通し番号（URL ごとに 1 つ）。</summary>
    public required int No { get; init; }

    /// <summary>URL。</summary>
    public required string Url { get; init; }

    /// <summary>リンク文字列（最初に現れたもの）。</summary>
    public required string Title { get; init; }

    /// <summary>ドメイン。</summary>
    public required string Host { get; init; }

    /// <summary>出典の区分（ドメインから判定）。</summary>
    public required string Category { get; init; }

    /// <summary>参照している箇所（文書・章・節）。</summary>
    public required IReadOnlyList<SourceRef> References { get; init; }

    /// <summary>検索用の全文。</summary>
    public string SearchText => $"{No} {Title} {Url} {Host} {Category} {string.Join(' ', References.Select(r => r.Location))}";
}

/// <summary>出典を参照している箇所。</summary>
public sealed record SourceRef(DocumentKind Document, string ChapterId, string ChapterTitle, string Heading)
{
    /// <summary>表示用の場所。</summary>
    public string Location => Heading.Length > 0 ? $"{ChapterTitle} ＞ {Heading}" : ChapterTitle;
}

/// <summary>未確認事項。</summary>
public sealed class UnverifiedItem
{
    /// <summary>通し番号。</summary>
    public required int No { get; init; }

    /// <summary>文書。</summary>
    public required DocumentKind Document { get; init; }

    /// <summary>章 id。</summary>
    public required string ChapterId { get; init; }

    /// <summary>章名。</summary>
    public required string ChapterTitle { get; init; }

    /// <summary>節見出し。</summary>
    public required string Heading { get; init; }

    /// <summary>該当箇所の本文。</summary>
    public required string Text { get; init; }

    /// <summary>第 8 章「未確認事項一覧」の観点（本文中のバッジ由来の場合は空）。</summary>
    public string Aspect { get; init; } = "";

    /// <summary>検索用の全文。</summary>
    public string SearchText => $"{Aspect} {ChapterTitle} {Heading} {Text}";
}

/// <summary>月次アップデート・API 更新履歴の 1 行。</summary>
public sealed class UpdateEntry
{
    /// <summary>種別（主なアップデート／JavaScript API／REST API）。</summary>
    public required string Kind { get; init; }

    /// <summary>適用日の原文。</summary>
    public required string DateText { get; init; }

    /// <summary>並べ替え用の日付（読み取れない場合は null）。</summary>
    public DateOnly? Date { get; init; }

    /// <summary>内容。</summary>
    public required string Content { get; init; }

    /// <summary>対象コース。</summary>
    public string Target { get; init; } = "";

    /// <summary>年（読み取れない場合は 0）。</summary>
    public int Year => Date?.Year ?? 0;

    /// <summary>検索用の全文。</summary>
    public string SearchText => $"{Kind} {DateText} {Content} {Target}";
}

/// <summary>API 一覧の 1 行。</summary>
public sealed class ApiEntry
{
    /// <summary>種別（REST API／User API／JavaScript イベント／JavaScript API／MCP ツール）。</summary>
    public required string Kind { get; init; }

    /// <summary>分類（レコード、アプリ設定、一覧 表示後 など）。</summary>
    public required string Group { get; init; }

    /// <summary>名称。</summary>
    public required string Name { get; init; }

    /// <summary>HTTP メソッド（REST のみ）。</summary>
    public string Method { get; init; } = "";

    /// <summary>パス・API 名。</summary>
    public string Path { get; init; } = "";

    /// <summary>認証。</summary>
    public string Auth { get; init; } = "";

    /// <summary>権限・制限・備考。</summary>
    public string Note { get; init; } = "";

    /// <summary>検索用の全文。</summary>
    public string SearchText => $"{Kind} {Group} {Name} {Method} {Path} {Auth} {Note}";
}

/// <summary>表の所在つき一覧。</summary>
public sealed class TableEntry
{
    /// <summary>通し番号。</summary>
    public required int No { get; init; }

    /// <summary>文書。</summary>
    public required DocumentKind Document { get; init; }

    /// <summary>章 id。</summary>
    public required string ChapterId { get; init; }

    /// <summary>章名。</summary>
    public required string ChapterTitle { get; init; }

    /// <summary>節見出し。</summary>
    public required string Heading { get; init; }

    /// <summary>表。</summary>
    public required TableBlock Table { get; init; }

    /// <summary>見出し行のテキスト。</summary>
    public string HeaderText => string.Join(" ／ ", Table.Rows[0].Select(c => TextUtil.ToPlainText(c.Runs)));

    /// <summary>データ行数（見出し行を除く）。</summary>
    public int DataRowCount => Math.Max(0, Table.Rows.Count - 1);

    /// <summary>列数。</summary>
    public int ColumnCount => Table.Rows.Max(r => r.Sum(c => c.ColSpan));

    /// <summary>検索用の全文。</summary>
    public string SearchText => $"{ChapterTitle} {Heading} {TextUtil.ToPlainText([Table])}";
}

/// <summary>読み込んだ調査結果一式。</summary>
public sealed class GuideWorkspace
{
    /// <summary>読み込み元フォルダー。</summary>
    public required string RootPath { get; init; }

    /// <summary>本編。</summary>
    public required GuideDocument Main { get; init; }

    /// <summary>解説編（無い場合は null）。</summary>
    public GuideDocument? Highlights { get; init; }

    /// <summary>読み込めた文書。</summary>
    public IReadOnlyList<GuideDocument> Documents => Highlights is null ? [Main] : [Main, Highlights];

    /// <summary>出典（URL ごと）。</summary>
    public required IReadOnlyList<SourceLink> Sources { get; init; }

    /// <summary>未確認事項。</summary>
    public required IReadOnlyList<UnverifiedItem> Unverified { get; init; }

    /// <summary>アップデート履歴。</summary>
    public required IReadOnlyList<UpdateEntry> Updates { get; init; }

    /// <summary>API 一覧。</summary>
    public required IReadOnlyList<ApiEntry> Apis { get; init; }

    /// <summary>表の一覧。</summary>
    public required IReadOnlyList<TableEntry> Tables { get; init; }

    /// <summary>読み込み時の警告。</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>調査基準日（ヘッダーの「調査基準日 YYYY-MM-DD」から）。</summary>
    public DateOnly? BaselineDate { get; init; }

    /// <summary>種別から文書を引く。</summary>
    public GuideDocument? Find(DocumentKind kind) => Documents.FirstOrDefault(d => d.Kind == kind);
}
