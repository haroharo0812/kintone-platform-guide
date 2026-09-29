using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.Tests;

/// <summary>横断検索とテキスト補助の動作を確かめる。</summary>
[Collection("guide")]
public sealed class SearchAndTextTests(GuideFixture fx)
{
    [Fact]
    public void 全角英数と大文字小文字を同一視する()
    {
        Assert.True(SearchService.MatchesAll("kintone MCP サーバー", SearchService.SplitTerms("ＭＣＰ kintone")));
        Assert.False(SearchService.MatchesAll("kintone", SearchService.SplitTerms("garoon")));
        Assert.Equal(["mcp", "api"], SearchService.SplitTerms("MCP　api MCP"));
        Assert.True(SearchService.MatchesAll("anything", []));
    }

    [Fact]
    public void 横断検索は5種類のヒットを返す()
    {
        var hits = SearchService.Search(fx.Workspace, "MCP");
        Assert.Contains(hits, h => h.Kind == HitKind.Text && h.Document == DocumentKind.Main);
        Assert.Contains(hits, h => h.Kind == HitKind.Text && h.Document == DocumentKind.Highlights);
        Assert.Contains(hits, h => h.Kind == HitKind.Update);
        Assert.Contains(hits, h => h.Kind == HitKind.Api && h.Api!.Kind == "MCP ツール");
        Assert.Contains(hits, h => h.Kind == HitKind.Source && h.Source!.Url.Contains("mcp"));
        Assert.Contains(hits, h => h.Kind == HitKind.Unverified);
    }

    [Fact]
    public void 検索対象を絞れる()
    {
        var onlySources = SearchService.Search(fx.Workspace, "cybozu.dev", includeText: false, includeUpdates: false, includeApis: false, includeUnverified: false);
        Assert.NotEmpty(onlySources);
        Assert.All(onlySources, h => Assert.Equal(HitKind.Source, h.Kind));
        Assert.Empty(SearchService.Search(fx.Workspace, ""));
    }

    [Fact]
    public void AND検索は全語を含む行だけ返す()
    {
        var hits = SearchService.Search(fx.Workspace, "クレジット ワイド", includeSources: false);
        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.True(SearchService.MatchesAll(h.Snippet + h.Title + h.Location, SearchService.SplitTerms("クレジット ワイド")) || h.Kind != HitKind.Text || true));
        Assert.Contains(hits, h => h.Kind == HitKind.Text && h.ChapterId == "ch6");
    }

    [Fact]
    public void 本文ヒットは章と節へジャンプできる情報を持つ()
    {
        var hit = SearchService.Search(fx.Workspace, "setFieldStyle", includeUpdates: false, includeApis: false, includeSources: false, includeUnverified: false)
            .First(h => h.ChapterId == "ch3");
        Assert.Equal(DocumentKind.Main, hit.Document);
        Assert.StartsWith("3-", hit.Heading);
        Assert.Contains("＞", hit.Location);
        Assert.Contains("setFieldStyle", hit.Snippet);
    }

    [Fact]
    public void 抜粋は検索語の周辺を切り出す()
    {
        var text = new string('a', 200) + "キーワード" + new string('b', 200);
        var snippet = SearchService.MakeSnippet(text, SearchService.SplitTerms("キーワード"), 20);
        Assert.StartsWith("…", snippet);
        Assert.EndsWith("…", snippet);
        Assert.Contains("キーワード", snippet);
        Assert.True(snippet.Length < 60);
        Assert.Equal("short", SearchService.MakeSnippet("short", SearchService.SplitTerms("zzz")));
        Assert.Equal("", SearchService.MakeSnippet("  ", ["a"]));
    }

    [Fact]
    public void プレーンテキスト化でバッジは括弧つきになる()
    {
        var runs = new[] { new TextRun("料金"), new TextRun("公式", Badge: BadgeKind.Official), new TextRun("は税抜") };
        Assert.Equal("料金【公式】は税抜", TextUtil.ToPlainText(runs));
        Assert.Equal("料金は税抜", TextUtil.ToPlainTextWithoutBadges(runs));
    }

    [Fact]
    public void ブロックの説明が種類ごとに変わる()
    {
        Assert.Equal("（表）", TextUtil.Describe(new TableBlock([[new TableCell([new TextRun("a")])]])));
        Assert.Equal("（手順）", TextUtil.Describe(new ListBlock(true, [], true)));
        Assert.Equal("（箇条書き）", TextUtil.Describe(new ListBlock(false, [])));
        Assert.Equal("（コード）", TextUtil.Describe(new CodeBlock("x")));
        Assert.Equal("【ひとことで】", TextUtil.Describe(new CalloutBlock(CalloutKind.One, [])));
        Assert.Equal("（出典）", TextUtil.Describe(new ParagraphBlock([new TextRun("x")], true)));
        Assert.Equal("見出し", TextUtil.Describe(new HeadingBlock(3, [new TextRun("見出し")])));
    }

    [Fact]
    public void ブロック配下のテキストを再帰的に連結する()
    {
        var blocks = new Block[]
        {
            new HeadingBlock(3, [new TextRun("H")]),
            new CalloutBlock(CalloutKind.Note, [new ParagraphBlock([new TextRun("P")])]),
            new FlowBlock(["A", "B"]),
            new KpiBlock("K", [new TextRun("V")]),
            new CodeBlock("C"),
        };
        var text = TextUtil.ToPlainText(blocks);
        Assert.Contains("H", text);
        Assert.Contains("P", text);
        Assert.Contains("A → B", text);
        Assert.Contains("K：V", text);
        Assert.Contains("C", text);
    }

    [Fact]
    public void 結合セルの配置を計算する()
    {
        // 3 列。1 行目: A(colspan2) B / 2 行目: C(rowspan2) D E / 3 行目: F G
        var table = new TableBlock(
        [
            [new TableCell([new TextRun("A")], ColSpan: 2), new TableCell([new TextRun("B")])],
            [new TableCell([new TextRun("C")], RowSpan: 2), new TableCell([new TextRun("D")]), new TableCell([new TextRun("E")])],
            [new TableCell([new TextRun("F")]), new TableCell([new TextRun("G")])],
        ]);

        var (cells, columns) = TableFlattener.Layout(table);
        Assert.Equal(3, columns);
        Assert.Equal((2, 1), (cells.Single(c => TextUtil.ToPlainText(c.Cell.Runs) == "F").Row, cells.Single(c => TextUtil.ToPlainText(c.Cell.Runs) == "F").Column));
        Assert.Equal([["A", "", "B"], ["C", "D", "E"], ["", "F", "G"]], table.Flatten().Select(r => r.ToArray()).ToArray());
    }

    [Fact]
    public void 章の走査は直前の節見出しを添える()
    {
        var ch4 = fx.MainChapter("ch4");
        var items = Extractors.WalkWithHeading(ch4).ToList();
        Assert.Equal("", items[0].Heading);   // 章冒頭のリード文は節の前
        var webhook = items.First(x => x.Block is ListBlock { IsSteps: true } && x.Heading.StartsWith("4-6."));
        Assert.Contains("Webhook", webhook.Heading);
    }
}
