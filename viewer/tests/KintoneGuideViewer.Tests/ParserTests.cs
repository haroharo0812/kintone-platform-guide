using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.Tests;

/// <summary>HTML パーサーが実際の成果物を正しく構造化できることを確かめる。</summary>
[Collection("guide")]
public sealed class ParserTests(GuideFixture fx)
{
    [Fact]
    public void 本編は10章に分かれる()
    {
        Assert.Equal(10, fx.Main.Chapters.Count);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => $"ch{i}"), fx.Main.Chapters.Select(c => c.Id));
    }

    [Fact]
    public void 解説編は目次を除く5章に分かれる()
    {
        Assert.Equal(["c1", "c2", "c3", "c4", "c5"], fx.Highlights.Chapters.Select(c => c.Id));
    }

    [Fact]
    public void 章ラベルと見出しが分離される()
    {
        var ch3 = fx.MainChapter("ch3");
        Assert.Equal("CHAPTER 3", ch3.Label);
        Assert.StartsWith("開発観点", ch3.Title);
        Assert.DoesNotContain("CHAPTER", ch3.Title);
    }

    [Fact]
    public void 文書タイトルと副題とページタイトルが取れる()
    {
        Assert.Contains("kintone 総合調査報告書", fx.Main.Title);
        Assert.Contains("4観点", fx.Main.Title);
        Assert.Contains("公式一次情報", fx.Main.Subtitle);
        Assert.Contains("kintone 総合調査報告書", fx.Main.PageTitle);
        Assert.Contains("5大変化", fx.Highlights.Title);
    }

    [Fact]
    public void 第4章の節見出しは9つ()
    {
        var headings = fx.MainChapter("ch4").Headings;
        Assert.Equal(9, headings.Count);
        Assert.StartsWith("4-1.", headings[0]);
        Assert.StartsWith("4-9.", headings[8]);
    }

    [Fact]
    public void 節見出しにバッジは含まれない()
    {
        var h = fx.MainChapter("ch3").Blocks.OfType<HeadingBlock>().First(b => b.Level == 3 && TextUtil.ToPlainText(b.Runs).StartsWith("3-2."));
        Assert.Contains(h.Runs, r => r.Badge == BadgeKind.Official);
        Assert.DoesNotContain("公式", TextUtil.ToPlainTextWithoutBadges(h.Runs));
        Assert.Contains("3-2. JavaScript / CSS カスタマイズ", fx.MainChapter("ch3").Headings);
    }

    [Fact]
    public void 表の数はHTMLのtable要素数と一致する()
    {
        Assert.Equal(44, fx.Main.Chapters.Sum(c => Extractors.Flatten(c.Blocks).Count(b => b.Block is TableBlock)));
        Assert.Equal(6, fx.Highlights.Chapters.Sum(c => Extractors.Flatten(c.Blocks).Count(b => b.Block is TableBlock)));
    }

    [Fact]
    public void 制限値の表はrowspanを解決して3列になる()
    {
        var table = FindTable(fx.MainChapter("ch2"), "2-4.");
        var flat = table.Flatten();
        Assert.All(flat, row => Assert.Equal(3, row.Count));
        Assert.Equal("添付・検索", flat[1][0]);
        Assert.Equal("", flat[2][0]);                 // rowspan で埋まった列は空欄
        Assert.Equal("検索ボックス／検索対象", flat[2][1]);
        Assert.Equal(3, TableFlattener.ColumnCount(table));
    }

    [Fact]
    public void コース別比較の表にはcolspanが含まれる()
    {
        var table = FindTable(fx.MainChapter("ch2"), "2-2.");
        var disk = table.Rows.Single(r => TextUtil.ToPlainText(r[0].Runs).StartsWith("ディスク容量"));
        Assert.Equal(2, disk.Count);
        Assert.Equal(3, disk[1].ColSpan);
        Assert.Equal(4, table.Flatten()[0].Count);
    }

    [Fact]
    public void 注意喚起ボックスの種別が区別される()
    {
        var ch0 = fx.MainChapter("ch0").Blocks.OfType<CalloutBlock>().ToList();
        Assert.Contains(ch0, c => c.Kind == CalloutKind.Lead);

        var ch1 = fx.MainChapter("ch1").Blocks.OfType<CalloutBlock>().ToList();
        Assert.Contains(ch1, c => c.Kind == CalloutKind.Note);   // 解説編への案内（note blue）
        Assert.Contains(ch1, c => c.Kind == CalloutKind.Warn);   // 注意（note）

        var c1 = fx.HighlightsChapter("c1").Blocks.OfType<CalloutBlock>().ToList();
        Assert.Contains(c1, c => c.Kind == CalloutKind.One);
        Assert.Contains("kintone の中に", TextUtil.ToPlainText(c1.First(c => c.Kind == CalloutKind.One).Blocks));

        var c3 = fx.HighlightsChapter("c3").Blocks.OfType<CalloutBlock>().ToList();
        Assert.Contains(c3, c => c.Kind == CalloutKind.Danger);
    }

    [Fact]
    public void コードブロックは等幅テキストとして取り出される()
    {
        var codes = fx.MainChapter("ch3").Blocks.OfType<CodeBlock>().ToList();
        Assert.True(codes.Count >= 2);
        Assert.Contains(codes, c => c.Text.Contains("kintone.events.on("));
        Assert.Contains(codes, c => c.Text.Contains("\"manifest_version\": 1"));
        Assert.DoesNotContain(codes, c => c.Text.Contains("&gt;"));   // 実体参照は解決済み

        Assert.Equal(4, fx.MainChapter("ch4").Blocks.OfType<CodeBlock>().Count());
    }

    [Fact]
    public void 手順リストはstepsとして番号付きになる()
    {
        var steps = fx.MainChapter("ch3").Blocks.OfType<ListBlock>().Where(l => l.IsSteps).ToList();
        Assert.NotEmpty(steps);
        var enable = steps.First();
        Assert.True(enable.Ordered);
        Assert.Equal(5, enable.Items.Count);
        Assert.Contains("JavaScript / CSSでカスタマイズ", TextUtil.ToPlainText(enable.Items[0].Runs));
    }

    [Fact]
    public void 流れ図は工程の並びになる()
    {
        var flow = fx.MainChapter("ch3").Blocks.OfType<FlowBlock>().First();
        Assert.Equal(5, flow.Steps.Count);
        Assert.StartsWith("① ノーコード設定", flow.Steps[0]);
        Assert.Contains("外部連携", flow.Steps[4]);
    }

    [Fact]
    public void 要点カードは8枚ある()
    {
        var kpis = fx.MainChapter("ch1").Blocks.OfType<KpiBlock>().ToList();
        Assert.Equal(8, kpis.Count);
        Assert.Contains(kpis, k => k.Title.Contains("kintone AI 正式提供"));
        Assert.Contains(kpis, k => k.Runs.Any(r => r.Badge == BadgeKind.Official));
    }

    [Fact]
    public void バッジの種別が判定される()
    {
        Assert.Equal(BadgeKind.Official, GuideHtmlParser.BadgeFromClass("badge b-official"));
        Assert.Equal(BadgeKind.Unverified, GuideHtmlParser.BadgeFromClass("badge b-unv"));
        Assert.Equal(BadgeKind.Wide, GuideHtmlParser.BadgeFromClass("badge b-wide"));
        Assert.Equal(BadgeKind.Other, GuideHtmlParser.BadgeFromClass("badge"));
        Assert.Equal("未確認", GuideHtmlParser.BadgeLabel(BadgeKind.Unverified));
    }

    [Fact]
    public void 出典段落はIsSourceになり本文段落と区別される()
    {
        var ch2 = fx.MainChapter("ch2");
        var sources = ch2.Blocks.OfType<ParagraphBlock>().Where(p => p.IsSource).ToList();
        Assert.NotEmpty(sources);
        Assert.All(sources, p => Assert.Contains(p.Runs, r => r.Href is not null));
        Assert.Contains(ch2.Blocks.OfType<ParagraphBlock>(), p => !p.IsSource);
    }

    [Fact]
    public void 目次と戻るリンクは本文に含まれない()
    {
        var text = TextUtil.ToPlainText(fx.MainChapter("ch0").Blocks);
        Assert.DoesNotContain("▲ 目次へ", text);
        Assert.DoesNotContain("エグゼクティブサマリー（2026年の主要変化）", text);   // .toc の項目
        Assert.Contains("0-3. 目次", text);   // 見出し自体は残る
    }

    [Fact]
    public void 外部リンクだけがHrefとして残る()
    {
        var runs = fx.Main.Chapters.SelectMany(c => Extractors.Flatten(c.Blocks)).SelectMany(b => Extractors.RunUnits(b.Block)).SelectMany(r => r).ToList();
        Assert.Contains(runs, r => r.Href is not null && r.Href.StartsWith("https://"));
        Assert.DoesNotContain(runs, r => r.Href is not null && r.Href.StartsWith("#"));
    }

    [Fact]
    public void 太字とコードの書式が断片に付く()
    {
        var ch4 = fx.MainChapter("ch4");
        var runs = ch4.Blocks.SelectMany(b => Extractors.RunUnits(b)).SelectMany(r => r).ToList();
        Assert.Contains(runs, r => r.Code && r.Text.Contains("X-Cybozu-API-Token"));
        Assert.Contains(runs, r => r.Bold && r.Text.Contains("発行手順"));
    }

    [Fact]
    public void 小さなHTMLでも構造どおりに読める()
    {
        const string html = """
            <html><head><title>T</title></head><body>
            <header class="hero"><div class="inner"><h1>タイトル<br>2行目</h1><p>副題</p></div></header>
            <section class="ch" id="x1"><h2><span class="num">CHAPTER 1</span>章名</h2>
            <div class="lead">要旨</div>
            <h3>1-1. 節<span class="badge b-official">公式</span></h3>
            <p>本文 <b>強調</b> <code>code</code> <a href="https://example.com/a">リンク</a></p>
            <ol class="steps"><li>手順1</li><li>手順2</li></ol>
            <div class="tblwrap"><table><tr><th>A</th><th>B</th></tr><tr><td rowspan="2">1</td><td>2</td></tr><tr><td>3</td></tr></table></div>
            <pre><code>a &lt; b</code></pre>
            <div class="note red"><b>注意</b>赤</div>
            <p class="top-link"><a href="#x1">▲</a></p>
            </section><footer>フッター <a href="https://example.com/f">f</a></footer></body></html>
            """;

        var doc = GuideHtmlParser.Parse(html, DocumentKind.Main);
        Assert.Equal("T", doc.PageTitle);
        Assert.Equal("タイトル 2行目", doc.Title);
        Assert.Equal("副題", doc.Subtitle);
        var ch = Assert.Single(doc.Chapters);
        Assert.Equal("CHAPTER 1", ch.Label);
        Assert.Equal("章名", ch.Title);
        Assert.Equal(["1-1. 節"], ch.Headings);

        Assert.IsType<CalloutBlock>(ch.Blocks[0]);
        Assert.Equal(CalloutKind.Lead, ((CalloutBlock)ch.Blocks[0]).Kind);
        var p = ch.Blocks.OfType<ParagraphBlock>().First(x => !x.IsSource);
        Assert.Contains(p.Runs, r => r.Bold && r.Text == "強調");
        Assert.Contains(p.Runs, r => r.Code && r.Text == "code");
        Assert.Contains(p.Runs, r => r.Href == "https://example.com/a");
        var steps = ch.Blocks.OfType<ListBlock>().Single();
        Assert.True(steps.IsSteps);
        Assert.Equal(2, steps.Items.Count);
        var table = ch.Blocks.OfType<TableBlock>().Single();
        Assert.Equal([["A", "B"], ["1", "2"], ["", "3"]], table.Flatten().Select(r => r.ToArray()).ToArray());
        Assert.Equal("a < b", ch.Blocks.OfType<CodeBlock>().Single().Text);
        Assert.Equal(CalloutKind.Danger, ch.Blocks.OfType<CalloutBlock>().Last().Kind);
        Assert.DoesNotContain("フッター", TextUtil.ToPlainText(ch.Blocks));
        Assert.DoesNotContain("▲", TextUtil.ToPlainText(ch.Blocks));
    }

    private static TableBlock FindTable(Chapter chapter, string headingPrefix)
        => Extractors.WalkWithHeading(chapter).First(x => x.Heading.StartsWith(headingPrefix) && x.Block is TableBlock).Block as TableBlock
           ?? throw new InvalidOperationException();
}
