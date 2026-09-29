using System.Globalization;
using System.Text.RegularExpressions;

namespace KintoneGuideViewer.Core;

/// <summary>本文モデルから「出典」「未確認事項」「アップデート履歴」「API 一覧」「表一覧」を取り出す。</summary>
public static partial class Extractors
{
    /// <summary>章の中を、直前の節見出し（h3）と一緒に列挙する。</summary>
    public static IEnumerable<(Block Block, string Heading)> WalkWithHeading(Chapter chapter)
    {
        var heading = "";
        foreach (var (block, _) in Flatten(chapter.Blocks))
        {
            if (block is HeadingBlock { Level: 3 } h)
            {
                heading = TextUtil.ToPlainTextWithoutBadges(h.Runs);
            }

            yield return (block, heading);
        }
    }

    /// <summary>注意喚起ボックスの中も含めて平らに列挙する。</summary>
    public static IEnumerable<(Block Block, CalloutBlock? Parent)> Flatten(IEnumerable<Block> blocks, CalloutBlock? parent = null)
    {
        foreach (var b in blocks)
        {
            yield return (b, parent);
            if (b is CalloutBlock c)
            {
                foreach (var inner in Flatten(c.Blocks, c))
                {
                    yield return inner;
                }
            }
        }
    }

    /// <summary>ブロックが持つ断片を「1 つの文の単位」（段落・項目・セル）ごとに列挙する。</summary>
    public static IEnumerable<IReadOnlyList<TextRun>> RunUnits(Block block)
    {
        switch (block)
        {
            case HeadingBlock h:
                yield return h.Runs;
                break;
            case ParagraphBlock p:
                yield return p.Runs;
                break;
            case ListBlock l:
                foreach (var it in l.Items)
                {
                    yield return it.Runs;
                }

                break;
            case TableBlock t:
                foreach (var row in t.Rows)
                {
                    // 表は行単位で 1 つの文とみなす（列をまたいだ文脈を保つため）
                    yield return row.SelectMany(c => c.Runs.Append(new TextRun(" ／ "))).ToList();
                }

                break;
            case KpiBlock k:
                yield return k.Runs;
                break;
        }
    }

    // ------------------------------------------------------------ 出典

    /// <summary>ドメインから出典の区分を判定する。</summary>
    public static string CategoryForHost(string host)
    {
        host = host.ToLowerInvariant();
        if (host.EndsWith("kintone.help") || host.EndsWith("cybozu.help") || host.EndsWith("cybozu.dev")
            || host.EndsWith("cybozu.co.jp") || host.EndsWith("cybozu.com") || host.EndsWith("kintone.dev")
            || host.EndsWith("cybozu.io") || host.EndsWith("kintone.com") || host == "days.cybozu.co.jp")
        {
            return "公式（サイボウズ）";
        }

        if (host.EndsWith("microsoft.com"))
        {
            return "MS公式";
        }

        if (host == "github.com" || host.EndsWith("github.io"))
        {
            return "GitHub";
        }

        return "二次（報道・パートナー）";
    }

    /// <summary>全文書から外部リンクを集め、URL ごとに 1 件にまとめる。</summary>
    public static List<SourceLink> ExtractSources(IEnumerable<GuideDocument> documents)
    {
        var map = new Dictionary<string, (string Title, List<SourceRef> Refs)>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var doc in documents)
        {
            foreach (var chapter in doc.Chapters)
            {
                foreach (var (block, heading) in WalkWithHeading(chapter))
                {
                    foreach (var unit in RunUnits(block))
                    {
                        // 同じリンクの断片が続く場合は 1 つにまとめる
                        string? lastHref = null;
                        var title = "";
                        foreach (var run in unit)
                        {
                            if (run.Href is null)
                            {
                                if (lastHref is not null)
                                {
                                    Register(lastHref, title);
                                }

                                lastHref = null;
                                title = "";
                                continue;
                            }

                            if (lastHref is not null && lastHref != run.Href)
                            {
                                Register(lastHref, title);
                                title = "";
                            }

                            lastHref = run.Href;
                            title += run.Text;
                        }

                        if (lastHref is not null)
                        {
                            Register(lastHref, title);
                        }

                        void Register(string href, string linkTitle)
                        {
                            var key = href.Trim();
                            if (!map.TryGetValue(key, out var entry))
                            {
                                entry = (linkTitle.Trim(), []);
                                map[key] = entry;
                                order.Add(key);
                            }
                            else if (entry.Title.Length == 0 && linkTitle.Trim().Length > 0)
                            {
                                map[key] = (linkTitle.Trim(), entry.Refs);
                                entry = map[key];
                            }

                            var reference = new SourceRef(doc.Kind, chapter.Id, chapter.Title, heading);
                            if (!entry.Refs.Contains(reference))
                            {
                                entry.Refs.Add(reference);
                            }
                        }
                    }
                }
            }
        }

        var list = new List<SourceLink>();
        var no = 0;
        foreach (var url in order)
        {
            var (title, refs) = map[url];
            var host = Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "";
            list.Add(new SourceLink
            {
                No = ++no,
                Url = url,
                Title = title.Length > 0 ? title : url,
                Host = host,
                Category = CategoryForHost(host),
                References = refs,
            });
        }

        return list;
    }

    // ------------------------------------------------------------ 未確認事項

    /// <summary>「未確認」バッジのある文と、第 8 章の一覧表から未確認事項を集める。</summary>
    public static List<UnverifiedItem> ExtractUnverified(IEnumerable<GuideDocument> documents)
    {
        var list = new List<UnverifiedItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var doc in documents)
        {
            foreach (var chapter in doc.Chapters)
            {
                var isSummaryChapter = chapter.Title.Contains("未確認事項一覧");

                foreach (var (block, heading) in WalkWithHeading(chapter))
                {
                    if (isSummaryChapter && block is TableBlock summary)
                    {
                        foreach (var row in summary.Rows.Skip(1))
                        {
                            if (row.Count < 2)
                            {
                                continue;
                            }

                            var aspect = TextUtil.ToPlainText(row[0].Runs);
                            var text = TextUtil.ToPlainTextWithoutBadges(row[1].Runs);
                            foreach (var part in text.Split('／', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                            {
                                AddItem(doc, chapter, heading, part, aspect);
                            }
                        }

                        continue;
                    }

                    if (isSummaryChapter)
                    {
                        continue;
                    }

                    foreach (var unit in RunUnits(block))
                    {
                        if (!unit.Any(r => r.Badge == BadgeKind.Unverified))
                        {
                            continue;
                        }

                        var text = TextUtil.ToPlainTextWithoutBadges(unit).Replace(" ／ ", " ／ ").Trim(' ', '／');
                        AddItem(doc, chapter, heading, text, "");
                    }
                }
            }
        }

        // 第 8 章の一覧を先頭に、続けて本文中のバッジ由来を並べて通し番号を振り直す
        var ordered = list.Where(u => u.Aspect.Length > 0).Concat(list.Where(u => u.Aspect.Length == 0)).ToList();
        return ordered.Select((u, i) => new UnverifiedItem
        {
            No = i + 1,
            Document = u.Document,
            ChapterId = u.ChapterId,
            ChapterTitle = u.ChapterTitle,
            Heading = u.Heading,
            Text = u.Text,
            Aspect = u.Aspect,
        }).ToList();

        void AddItem(GuideDocument doc, Chapter chapter, string heading, string text, string aspect)
        {
            text = TextUtil.Flatten(text);
            if (text.Length == 0)
            {
                return;
            }

            var key = $"{doc.Kind}|{chapter.Id}|{aspect}|{text}";
            if (!seen.Add(key))
            {
                return;
            }

            list.Add(new UnverifiedItem
            {
                No = list.Count + 1,
                Document = doc.Kind,
                ChapterId = chapter.Id,
                ChapterTitle = chapter.Title,
                Heading = heading,
                Text = text,
                Aspect = aspect,
            });
        }
    }

    // ------------------------------------------------------------ アップデート履歴

    [GeneratedRegex(@"(\d{4})-(\d{2})-(\d{2})")]
    private static partial Regex IsoDatePattern();

    /// <summary>適用日の原文から日付を読み取る（「2026-06-23（APIラボ）→ 2026-08-09」のような場合は先頭）。</summary>
    public static DateOnly? ParseDate(string text)
    {
        var m = IsoDatePattern().Match(text);
        if (!m.Success)
        {
            return null;
        }

        return DateOnly.TryParseExact(m.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }

    /// <summary>本編の「月次アップデート」「JavaScript API 追加」「REST API アップデート」の表を 1 つの一覧にする。</summary>
    public static List<UpdateEntry> ExtractUpdates(GuideDocument main)
    {
        var list = new List<UpdateEntry>();

        foreach (var chapter in main.Chapters)
        {
            foreach (var (block, heading) in WalkWithHeading(chapter))
            {
                if (block is not TableBlock table || table.Rows.Count < 2)
                {
                    continue;
                }

                var header = table.Rows[0].Select(c => TextUtil.ToPlainText(c.Runs)).ToList();
                if (header.Count < 2 || !header[0].Contains("適用日"))
                {
                    continue;
                }

                var kind = heading.Contains("月次アップデート") ? "主なアップデート"
                    : heading.Contains("REST API") ? "REST API"
                    : heading.Contains("JavaScript") ? "JavaScript API"
                    : heading;

                foreach (var row in table.Rows.Skip(1))
                {
                    if (row.Count < 2)
                    {
                        continue;
                    }

                    var dateText = TextUtil.Flatten(TextUtil.ToPlainText(row[0].Runs));
                    list.Add(new UpdateEntry
                    {
                        Kind = kind,
                        DateText = dateText,
                        Date = ParseDate(dateText),
                        Content = TextUtil.Flatten(TextUtil.ToPlainTextWithoutBadges(row[1].Runs)),
                        Target = row.Count > 2 ? TextUtil.Flatten(TextUtil.ToPlainTextWithoutBadges(row[2].Runs)) : "",
                    });
                }
            }
        }

        return list;
    }

    // ------------------------------------------------------------ API 一覧

    /// <summary>本編第 3 章・第 4 章・第 6 章の表から API を集める。</summary>
    public static List<ApiEntry> ExtractApis(GuideDocument main)
    {
        var list = new List<ApiEntry>();
        var restGroup = "";

        foreach (var chapter in main.Chapters)
        {
            var currentH4 = "";
            foreach (var (block, heading) in WalkWithHeading(chapter))
            {
                if (block is HeadingBlock { Level: 4 } h4)
                {
                    currentH4 = TextUtil.ToPlainTextWithoutBadges(h4.Runs);
                    continue;
                }

                if (block is not TableBlock table || table.Rows.Count < 2)
                {
                    continue;
                }

                var header = table.Rows[0].Select(c => TextUtil.ToPlainText(c.Runs)).ToList();
                var flat = table.Flatten();

                // REST API 全一覧（4-3）
                if (heading.StartsWith("4-3", StringComparison.Ordinal) && header[0] == "API")
                {
                    restGroup = StripParenLabel(currentH4);
                    var iMethod = header.FindIndex(x => x.Contains("Method"));
                    var iPath = header.FindIndex(x => x.Contains("パス"));
                    var iAuth = header.FindIndex(x => x.Contains("認証"));
                    foreach (var row in flat.Skip(1))
                    {
                        var rest = header.Select((h, i) => (h, i))
                            .Where(x => x.i != 0 && x.i != iMethod && x.i != iPath && x.i != iAuth)
                            .Select(x => $"{x.h}: {Cell(row, x.i)}")
                            .Where(s => !s.EndsWith(": ", StringComparison.Ordinal));
                        list.Add(new ApiEntry
                        {
                            Kind = "REST API",
                            Group = restGroup,
                            Name = Cell(row, 0),
                            Method = Cell(row, iMethod),
                            Path = Cell(row, iPath),
                            Auth = Cell(row, iAuth),
                            Note = string.Join("　", rest),
                        });
                    }

                    continue;
                }

                // User API（4-4）
                if (heading.StartsWith("4-4", StringComparison.Ordinal) && header.Count >= 2 && header[1].Contains("エンドポイント"))
                {
                    foreach (var row in flat.Skip(1))
                    {
                        list.Add(new ApiEntry
                        {
                            Kind = "User API",
                            Group = Cell(row, 0),
                            Name = Cell(row, 0),
                            Path = Cell(row, 1),
                            Auth = "APIトークン／パスワード／セッション／Basic／証明書",
                        });
                    }

                    continue;
                }

                // JavaScript イベント（3-2 (b)）
                if (heading.StartsWith("3-2", StringComparison.Ordinal) && header.Count >= 3 && header[1] == "PC" && header[2].Contains("モバイル"))
                {
                    foreach (var row in flat.Skip(1))
                    {
                        list.Add(new ApiEntry
                        {
                            Kind = "JavaScript イベント",
                            Group = Cell(row, 0),
                            Name = Cell(row, 0),
                            Path = Cell(row, 1),
                            Note = Cell(row, 2).Length > 0 && Cell(row, 2) != "—" ? "モバイル: " + Cell(row, 2) : "モバイル: なし",
                        });
                    }

                    continue;
                }

                // JavaScript API 一覧（3-2 (c)）
                if (heading.StartsWith("3-2", StringComparison.Ordinal) && header.Count == 2 && header[0] == "分類" && header[1] == "API")
                {
                    foreach (var row in flat.Skip(1))
                    {
                        var group = TextUtil.Flatten(Cell(row, 0));
                        var prefixMatch = GroupPrefixPattern().Match(group);
                        var initialPrefix = prefixMatch.Success ? prefixMatch.Groups[1].Value : null;
                        foreach (var api in SplitApiNames(Cell(row, 1), initialPrefix))
                        {
                            list.Add(new ApiEntry
                            {
                                Kind = "JavaScript API",
                                Group = group,
                                Name = api,
                                Path = api,
                            });
                        }
                    }

                    continue;
                }

                // MCP ツール（6-5）
                if (heading.StartsWith("6-5", StringComparison.Ordinal) && header.Count == 2 && header[0] == "項目")
                {
                    foreach (var row in flat.Skip(1))
                    {
                        if (!Cell(row, 0).StartsWith("ツール", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        var body = Cell(row, 1);
                        var end = body.IndexOf('。');
                        var names = (end > 0 ? body[..end] : body).Split('／', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        foreach (var n in names)
                        {
                            var name = n.Contains('（') ? n[..n.IndexOf('（')] : n;
                            list.Add(new ApiEntry
                            {
                                Kind = "MCP ツール",
                                Group = "kintone MCPサーバー",
                                Name = name.StartsWith("kintone-", StringComparison.Ordinal) ? name : "kintone-" + name,
                                Path = name,
                                Note = n.Contains('（') ? n[n.IndexOf('（')..] : "",
                            });
                        }
                    }
                }
            }
        }

        return list;

        static string Cell(IReadOnlyList<string> row, int index)
            => index >= 0 && index < row.Count ? TextUtil.Flatten(row[index]) : "";
    }

    /// <summary>「(a) レコード」→「レコード」。</summary>
    public static string StripParenLabel(string s)
    {
        var m = ParenLabelPattern().Match(s);
        return m.Success ? m.Groups[1].Value.Trim() : s;
    }

    [GeneratedRegex(@"^\([a-z]\)\s*(.+)$")]
    private static partial Regex ParenLabelPattern();

    [GeneratedRegex(@"（(kintone[\w.$]*)\.\*）")]
    private static partial Regex GroupPrefixPattern();

    /// <summary>「kintone.app.record.getId／get／set」のような並びを個々の API 名に分ける。</summary>
    /// <param name="text">API 名の並び。</param>
    /// <param name="initialPrefix">分類名に「（kintone.app.record.*）」とある場合の接頭辞。</param>
    public static List<string> SplitApiNames(string text, string? initialPrefix = null)
    {
        var result = new List<string>();
        var parts = text.Replace("\n", " ").Split(['／', '、', '。'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var prefix = initialPrefix;
        foreach (var raw in parts)
        {
            var p = raw.Trim();
            if (p.StartsWith("変数 ", StringComparison.Ordinal))
            {
                p = p[3..].Trim();
            }

            var paren = p.IndexOf('（');
            if (paren > 0)
            {
                p = p[..paren].Trim();
            }

            if (p.Length == 0)
            {
                continue;
            }

            // 「モバイル: kintone.mobile.x」の前置きは落とす
            var colon = p.IndexOf(':');
            if (colon > 0 && colon < 12)
            {
                p = p[(colon + 1)..].Trim();
            }

            if (p.Contains('.'))
            {
                prefix = p[..p.LastIndexOf('.')];
                result.Add(p);
            }
            else if (prefix is not null && !p.Contains(' '))
            {
                result.Add(prefix + "." + p);
            }
            else
            {
                result.Add(p);
            }
        }

        return result.Select(s => s.TrimEnd('。')).Distinct().ToList();
    }

    // ------------------------------------------------------------ 表一覧

    /// <summary>すべての表を所在つきで列挙する。</summary>
    public static List<TableEntry> ExtractTables(IEnumerable<GuideDocument> documents)
    {
        var list = new List<TableEntry>();
        foreach (var doc in documents)
        {
            foreach (var chapter in doc.Chapters)
            {
                foreach (var (block, heading) in WalkWithHeading(chapter))
                {
                    if (block is TableBlock t && t.Rows.Count > 0)
                    {
                        list.Add(new TableEntry
                        {
                            No = list.Count + 1,
                            Document = doc.Kind,
                            ChapterId = chapter.Id,
                            ChapterTitle = chapter.Title,
                            Heading = heading,
                            Table = t,
                        });
                    }
                }
            }
        }

        return list;
    }

    // ------------------------------------------------------------ 基準日

    [GeneratedRegex(@"調査基準日\s*(\d{4})-(\d{2})-(\d{2})")]
    private static partial Regex BaselinePattern();

    [GeneratedRegex(@"(\d{4})年(\d{1,2})月(\d{1,2})日時点")]
    private static partial Regex JapaneseAsOfPattern();

    /// <summary>ヘッダーのチップ「調査基準日 YYYY-MM-DD」、無ければ副題の「YYYY年M月D日時点」から基準日を読み取る。</summary>
    public static DateOnly? ExtractBaselineDate(GuideDocument doc)
    {
        foreach (var chip in doc.HeaderChips)
        {
            var m = BaselinePattern().Match(chip);
            if (m.Success && TryDate(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, out var d))
            {
                return d;
            }
        }

        var text = doc.Subtitle + " " + string.Concat(doc.Chapters.Take(1).Select(c => TextUtil.ToPlainText(c.Blocks)));
        var m2 = BaselinePattern().Match(text);
        if (m2.Success && TryDate(m2.Groups[1].Value, m2.Groups[2].Value, m2.Groups[3].Value, out var d2))
        {
            return d2;
        }

        var m3 = JapaneseAsOfPattern().Match(text);
        if (m3.Success && TryDate(m3.Groups[1].Value, m3.Groups[2].Value, m3.Groups[3].Value, out var d3))
        {
            return d3;
        }

        return null;

        static bool TryDate(string y, string m, string d, out DateOnly date)
        {
            date = default;
            if (int.TryParse(y, out var yy) && int.TryParse(m, out var mm) && int.TryParse(d, out var dd)
                && yy is >= 2000 and <= 2100 && mm is >= 1 and <= 12 && dd is >= 1 and <= 31)
            {
                date = new DateOnly(yy, mm, dd);
                return true;
            }

            return false;
        }
    }
}
