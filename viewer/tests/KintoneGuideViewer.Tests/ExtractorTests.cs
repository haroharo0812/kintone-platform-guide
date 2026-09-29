using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.Tests;

/// <summary>出典・未確認・アップデート・API・表の抽出を確かめる。</summary>
[Collection("guide")]
public sealed class ExtractorTests(GuideFixture fx)
{
    // ------------------------------------------------------------ 出典

    [Fact]
    public void 出典はURLごとに1件にまとまる()
    {
        var sources = fx.Workspace.Sources;
        Assert.InRange(sources.Count, 166, 184);   // 本編 166 URL ＋ 解説編で新たに増えた分
        Assert.Equal(sources.Count, sources.Select(s => s.Url).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, sources.Count), sources.Select(s => s.No));
    }

    [Fact]
    public void 本編だけなら166URL()
    {
        var sources = Extractors.ExtractSources([fx.Main]);
        Assert.Equal(166, sources.Count);
    }

    [Fact]
    public void 出典には参照箇所が付く()
    {
        var credit = fx.Workspace.Sources.Single(s => s.Url == "https://jp.kintone.help/k/ja/ai/ai_credit");
        Assert.True(credit.References.Count >= 3);
        Assert.Contains(credit.References, r => r.Document == DocumentKind.Main && r.ChapterId == "ch6");
        Assert.Contains(credit.References, r => r.Document == DocumentKind.Highlights);
        Assert.Contains("＞", credit.References[0].Location);
        Assert.Equal("公式（サイボウズ）", credit.Category);
        Assert.Equal("jp.kintone.help", credit.Host);
    }

    [Fact]
    public void リンク文字列が最初に現れたものになる()
    {
        var price = fx.Workspace.Sources.Single(s => s.Url == "https://kintone.cybozu.co.jp/price/");
        Assert.Equal("kintone 料金ページ", price.Title);
    }

    [Theory]
    [InlineData("jp.kintone.help", "公式（サイボウズ）")]
    [InlineData("cybozu.dev", "公式（サイボウズ）")]
    [InlineData("topics.cybozu.co.jp", "公式（サイボウズ）")]
    [InlineData("blog.cybozu.io", "公式（サイボウズ）")]
    [InlineData("learn.microsoft.com", "MS公式")]
    [InlineData("github.com", "GitHub")]
    [InlineData("ascii.jp", "二次（報道・パートナー）")]
    public void ドメインから出典区分を判定する(string host, string expected)
        => Assert.Equal(expected, Extractors.CategoryForHost(host));

    [Fact]
    public void 出典区分の内訳に公式が最も多い()
    {
        var byCategory = fx.Workspace.Sources.GroupBy(s => s.Category).ToDictionary(g => g.Key, g => g.Count());
        Assert.True(byCategory["公式（サイボウズ）"] > byCategory.Where(kv => kv.Key != "公式（サイボウズ）").Sum(kv => kv.Value));
        Assert.True(byCategory.ContainsKey("MS公式"));
    }

    // ------------------------------------------------------------ 未確認

    [Fact]
    public void 第8章の一覧は観点ごとに分解される()
    {
        var summary = fx.Workspace.Unverified.Where(u => u.Aspect.Length > 0).ToList();
        Assert.Equal(["料金・契約", "制限値", "開発", "API連携", "管理", "AI"], summary.Select(u => u.Aspect).Distinct());
        Assert.True(summary.Count >= 40, $"summary={summary.Count}");
        Assert.Contains(summary, u => u.Aspect == "AI" && u.Text.Contains("リモート MCP"));
        Assert.All(summary, u => Assert.Equal("ch8", u.ChapterId));
    }

    [Fact]
    public void 本文中の未確認バッジも拾う()
    {
        var body = fx.Workspace.Unverified.Where(u => u.Aspect.Length == 0).ToList();
        Assert.True(body.Count >= 25, $"body={body.Count}");
        Assert.Contains(body, u => u.ChapterId == "ch4" && u.Text.Contains("PKCE"));
        Assert.Contains(body, u => u.Document == DocumentKind.Highlights);
        Assert.All(body, u => Assert.DoesNotContain("【未確認】", u.Text));
        Assert.All(body, u => Assert.False(u.ChapterId == "ch8"));
    }

    [Fact]
    public void 未確認の番号は第8章の一覧を先頭にした通し番号()
    {
        var all = fx.Workspace.Unverified;
        Assert.Equal(Enumerable.Range(1, all.Count), all.Select(u => u.No));
        Assert.True(all[0].Aspect.Length > 0);
        var firstBody = all.First(u => u.Aspect.Length == 0).No;
        Assert.All(all.Where(u => u.No >= firstBody), u => Assert.Equal("", u.Aspect));
    }

    // ------------------------------------------------------------ アップデート

    [Fact]
    public void アップデート履歴は3種類の表から集まる()
    {
        var updates = fx.Workspace.Updates;
        Assert.Equal(22, updates.Count(u => u.Kind == "主なアップデート"));
        Assert.Equal(12, updates.Count(u => u.Kind == "JavaScript API"));
        Assert.Equal(8, updates.Count(u => u.Kind == "REST API"));
        Assert.Equal(42, updates.Count);
    }

    [Fact]
    public void 月次アップデートは日付と対象を持つ()
    {
        var june = fx.Workspace.Updates.Single(u => u.Kind == "主なアップデート" && u.DateText == "2026-06-14");
        Assert.Equal(new DateOnly(2026, 6, 14), june.Date);
        Assert.Contains("kintone AI 正式提供", june.Content);
        Assert.Contains("スタンダード", june.Target);
        Assert.Equal(2026, june.Year);
    }

    [Fact]
    public void CybozuDaysの行は日付が読み取れる()
    {
        var days = fx.Workspace.Updates.Single(u => u.Kind == "主なアップデート" && u.DateText.Contains("Cybozu Days"));
        Assert.Equal(new DateOnly(2025, 10, 27), days.Date);
        Assert.Contains("ワイド", days.Target);
    }

    [Theory]
    [InlineData("2026-06-23（APIラボ）→ 2026-08-09（正式）", 2026, 6, 23)]
    [InlineData("2025-10-27 （Cybozu Days）", 2025, 10, 27)]
    public void 適用日の原文から日付を読む(string text, int y, int m, int d)
        => Assert.Equal(new DateOnly(y, m, d), Extractors.ParseDate(text));

    [Fact]
    public void 日付が無い行はnull()
    {
        Assert.Null(Extractors.ParseDate("2026年6月14日以降"));
    }

    // ------------------------------------------------------------ API

    [Fact]
    public void REST_APIは5つの分類から集まる()
    {
        var rest = fx.Workspace.Apis.Where(a => a.Kind == "REST API").ToList();
        Assert.True(rest.Count >= 40, $"rest={rest.Count}");
        Assert.Equal(["レコード", "ファイル", "アプリ設定（取得は運用環境と preview の両方、変更は原則 preview → deploy）", "スペース・ゲスト（パスワード／セッション認証のみ）", "プラグイン・API 情報・APIラボ"], rest.Select(a => a.Group).Distinct());
    }

    [Fact]
    public void 一括リクエストの行が正しく分解される()
    {
        var bulk = fx.Workspace.Apis.Single(a => a.Kind == "REST API" && a.Name == "一括リクエスト");
        Assert.Equal("POST", bulk.Method);
        Assert.Equal("bulkRequest.json", bulk.Path);
        Assert.Equal("P/T/S", bulk.Auth);
        Assert.Contains("最大20リクエスト", bulk.Note);
        Assert.Contains("必要権限:", bulk.Note);
    }

    [Fact]
    public void UserAPIは4分類()
    {
        var user = fx.Workspace.Apis.Where(a => a.Kind == "User API").ToList();
        Assert.Equal(["ユーザー", "組織", "グループ", "CSV"], user.Select(a => a.Group));
        Assert.Contains("users.json", user[0].Path);
    }

    [Fact]
    public void JavaScriptイベントは12行でモバイル対応の有無が分かる()
    {
        var events = fx.Workspace.Apis.Where(a => a.Kind == "JavaScript イベント").ToList();
        Assert.Equal(12, events.Count);
        var print = events.Single(e => e.Group.StartsWith("印刷画面"));
        Assert.Equal("app.record.print.show", print.Path);
        Assert.Equal("モバイル: なし", print.Note);
        var index = events.Single(e => e.Group == "一覧 表示後");
        Assert.Contains("mobile.app.record.index.show", index.Note);
    }

    [Fact]
    public void JavaScriptAPIは接頭辞つきの個別名になる()
    {
        var apis = fx.Workspace.Apis.Where(a => a.Kind == "JavaScript API").Select(a => a.Name).ToList();
        Assert.Contains("kintone.app.record.setFieldStyle", apis);
        Assert.Contains("kintone.app.getQueryCondition", apis);
        Assert.Contains("kintone.user.getGroups()", apis);
        Assert.Contains("kintone.getPageType()", apis);
        Assert.Contains("kintone.mobile.createBottomSheet()", apis);
        Assert.Contains("kintone.$PLUGIN_ID", apis);
        Assert.Equal(apis.Count, apis.Distinct().Count());
        Assert.True(apis.Count >= 100, $"js api={apis.Count}");
    }

    [Fact]
    public void MCPツールは26本()
    {
        var tools = fx.Workspace.Apis.Where(a => a.Kind == "MCP ツール").ToList();
        Assert.Equal(26, tools.Count);
        Assert.Contains(tools, t => t.Name == "kintone-get-apps");
        Assert.Contains(tools, t => t.Name == "kintone-add-app" && t.Note.Contains("動作テスト環境"));
        Assert.Contains(tools, t => t.Name == "kintone-delete-space");
    }

    [Theory]
    [InlineData("kintone.events.on()／kintone.events.off()", null, new[] { "kintone.events.on()", "kintone.events.off()" })]
    [InlineData("getId／get／set", "kintone.app.record", new[] { "kintone.app.record.getId", "kintone.app.record.get", "kintone.app.record.set" })]
    [InlineData("kintone.user.getCustomFields()／getGroups()／kintone.getPageType()／getUiVersion()", null, new[] { "kintone.user.getCustomFields()", "kintone.user.getGroups()", "kintone.getPageType()", "kintone.getUiVersion()" })]
    [InlineData("kintone.showLoading()。モバイル: kintone.mobile.showNotification()／showLoading()", null, new[] { "kintone.showLoading()", "kintone.mobile.showNotification()", "kintone.mobile.showLoading()" })]
    public void API名の並びを分解する(string text, string? prefix, string[] expected)
        => Assert.Equal(expected, Extractors.SplitApiNames(text, prefix));

    [Theory]
    [InlineData("(a) レコード", "レコード")]
    [InlineData("(e) プラグイン・API 情報・APIラボ", "プラグイン・API 情報・APIラボ")]
    [InlineData("レコード", "レコード")]
    public void 小見出しの記号を外す(string input, string expected)
        => Assert.Equal(expected, Extractors.StripParenLabel(input));

    // ------------------------------------------------------------ 表

    [Fact]
    public void 表一覧は所在つきで50表()
    {
        var tables = fx.Workspace.Tables;
        Assert.Equal(50, tables.Count);
        Assert.Equal(44, tables.Count(t => t.Document == DocumentKind.Main));
        var limits = tables.Single(t => t.Heading.StartsWith("2-4."));
        Assert.Equal(3, limits.ColumnCount);
        Assert.True(limits.DataRowCount >= 20);
        Assert.Contains("区分 ／ 項目 ／ 制限値", limits.HeaderText);
    }

    [Fact]
    public void コースx機能の対応表は4列()
    {
        var matrix = fx.Workspace.Tables.Single(t => t.Heading.StartsWith("7-2."));
        Assert.Equal(4, matrix.ColumnCount);
        var flat = matrix.Table.Flatten();
        var ai = flat.Single(r => r[0].StartsWith("kintone AI"));
        Assert.Equal("×", ai[1]);
        Assert.Contains("500クレジット", ai[2]);
    }

    // ------------------------------------------------------------ 基準日・読み込み

    [Fact]
    public void 調査基準日はヘッダーから読める()
    {
        Assert.Equal(new DateOnly(2026, 9, 9), fx.Workspace.BaselineDate);
        Assert.Contains("調査基準日 2026-09-09", fx.Main.HeaderChips);
        Assert.Equal(5, fx.Main.HeaderChips.Count);
    }

    [Fact]
    public void チップが無ければ副題の日本語日付から読む()
    {
        var doc = GuideHtmlParser.Parse("<header class=\"hero\"><h1>T</h1><p>2026年9月9日時点の状態</p></header><section id=\"a\"><h2>x</h2><p>y</p></section>", DocumentKind.Main);
        Assert.Empty(doc.HeaderChips);
        Assert.Equal(new DateOnly(2026, 9, 9), Extractors.ExtractBaselineDate(doc));
        var none = GuideHtmlParser.Parse("<header class=\"hero\"><h1>T</h1><p>日付なし</p></header><section id=\"a\"><h2>x</h2><p>y</p></section>", DocumentKind.Main);
        Assert.Null(Extractors.ExtractBaselineDate(none));
    }

    [Fact]
    public void 読み込みに警告はない()
    {
        Assert.Empty(fx.Workspace.Warnings);
        Assert.NotNull(fx.Workspace.Highlights);
        Assert.Equal(2, fx.Workspace.Documents.Count);
    }

    [Fact]
    public void フォルダー解決は上位階層から見つける()
    {
        var found = GuideWorkspaceLoader.ResolveFolder(null, AppContext.BaseDirectory);
        Assert.NotNull(found);
        Assert.True(File.Exists(Path.Combine(found!, "index.html")));
        Assert.Equal(found, GuideWorkspaceLoader.ResolveFolder(found, AppContext.BaseDirectory));
        Assert.False(GuideWorkspaceLoader.LooksLikeGuideFolder(Path.GetTempPath()));
    }

    [Fact]
    public void 解説編が無いフォルダーは警告つきで読める()
    {
        var temp = Path.Combine(Path.GetTempPath(), "kgv-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            File.Copy(Path.Combine(fx.Folder, "index.html"), Path.Combine(temp, "index.html"));
            var ws = GuideWorkspaceLoader.Load(temp);
            Assert.Null(ws.Highlights);
            Assert.Single(ws.Warnings);
            Assert.Equal(166, ws.Sources.Count);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }
}
