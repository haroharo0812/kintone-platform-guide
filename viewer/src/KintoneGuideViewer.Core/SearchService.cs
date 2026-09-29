using System.Globalization;
using System.Text;

namespace KintoneGuideViewer.Core;

/// <summary>検索ヒットの種別。</summary>
public enum HitKind
{
    /// <summary>本文（本編・解説編）。</summary>
    Text,
    /// <summary>アップデート履歴。</summary>
    Update,
    /// <summary>API 一覧。</summary>
    Api,
    /// <summary>出典。</summary>
    Source,
    /// <summary>未確認事項。</summary>
    Unverified,
}

/// <summary>検索結果の 1 件。</summary>
public sealed class SearchHit
{
    /// <summary>種別。</summary>
    public required HitKind Kind { get; init; }

    /// <summary>文書（本文・未確認のみ）。</summary>
    public DocumentKind? Document { get; init; }

    /// <summary>場所（章名・分類など）。</summary>
    public required string Location { get; init; }

    /// <summary>見出し。</summary>
    public required string Title { get; init; }

    /// <summary>抜粋。</summary>
    public required string Snippet { get; init; }

    /// <summary>ジャンプ先の章 id。</summary>
    public string ChapterId { get; init; } = "";

    /// <summary>ジャンプ先の節見出し。</summary>
    public string Heading { get; init; } = "";

    /// <summary>対応する出典。</summary>
    public SourceLink? Source { get; init; }

    /// <summary>対応する未確認事項。</summary>
    public UnverifiedItem? Unverified { get; init; }

    /// <summary>対応するアップデート。</summary>
    public UpdateEntry? Update { get; init; }

    /// <summary>対応する API。</summary>
    public ApiEntry? Api { get; init; }

    /// <summary>種別の表示名。</summary>
    public string KindLabel => Kind switch
    {
        HitKind.Text => Document == DocumentKind.Highlights ? "解説編" : "本編",
        HitKind.Update => "アップデート",
        HitKind.Api => "API",
        HitKind.Source => "出典",
        _ => "未確認",
    };
}

/// <summary>調査結果の横断検索。</summary>
public static class SearchService
{
    /// <summary>検索用に正規化する（全角英数を半角へ、小文字化）。</summary>
    public static string Normalize(string s)
        => string.IsNullOrEmpty(s) ? "" : s.Normalize(NormalizationForm.FormKC).ToLower(CultureInfo.InvariantCulture);

    /// <summary>空白区切りの検索語に分解する。</summary>
    public static string[] SplitTerms(string query)
        => Normalize(query).Split([' ', '　', '\t'], StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();

    /// <summary>すべての検索語を含むか（AND 検索）。</summary>
    public static bool MatchesAll(string haystack, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        var h = Normalize(haystack);
        return terms.All(t => h.Contains(t, StringComparison.Ordinal));
    }

    /// <summary>横断検索を実行する。</summary>
    public static List<SearchHit> Search(
        GuideWorkspace ws,
        string query,
        bool includeText = true,
        bool includeUpdates = true,
        bool includeApis = true,
        bool includeSources = true,
        bool includeUnverified = true,
        int maxPerKind = 500)
    {
        var terms = SplitTerms(query);
        var hits = new List<SearchHit>();
        if (terms.Length == 0)
        {
            return hits;
        }

        if (includeText)
        {
            var added = 0;
            foreach (var doc in ws.Documents)
            {
                foreach (var chapter in doc.Chapters)
                {
                    foreach (var (block, heading) in Extractors.WalkWithHeading(chapter))
                    {
                        if (block is CalloutBlock)
                        {
                            continue;   // 中身は Flatten で個別に出てくる
                        }

                        var text = TextUtil.ToPlainText([block]);
                        if (text.Length == 0 || !MatchesAll(text, terms))
                        {
                            continue;
                        }

                        hits.Add(new SearchHit
                        {
                            Kind = HitKind.Text,
                            Document = doc.Kind,
                            Location = heading.Length > 0 ? $"{chapter.Title} ＞ {heading}" : chapter.Title,
                            Title = TextUtil.Describe(block),
                            Snippet = MakeSnippet(text, terms),
                            ChapterId = chapter.Id,
                            Heading = heading,
                        });

                        if (++added >= maxPerKind)
                        {
                            break;
                        }
                    }

                    if (added >= maxPerKind)
                    {
                        break;
                    }
                }
            }
        }

        if (includeUpdates)
        {
            foreach (var u in ws.Updates.Where(u => MatchesAll(u.SearchText, terms)).Take(maxPerKind))
            {
                hits.Add(new SearchHit
                {
                    Kind = HitKind.Update,
                    Location = $"{u.Kind}　{u.DateText}",
                    Title = u.Target.Length > 0 ? u.Target : "—",
                    Snippet = MakeSnippet(u.Content, terms),
                    Update = u,
                });
            }
        }

        if (includeApis)
        {
            foreach (var a in ws.Apis.Where(a => MatchesAll(a.SearchText, terms)).Take(maxPerKind))
            {
                hits.Add(new SearchHit
                {
                    Kind = HitKind.Api,
                    Location = $"{a.Kind}　{a.Group}",
                    Title = a.Name,
                    Snippet = MakeSnippet($"{a.Method} {a.Path}　{a.Note}", terms),
                    Api = a,
                });
            }
        }

        if (includeSources)
        {
            foreach (var s in ws.Sources.Where(s => MatchesAll(s.SearchText, terms)).Take(maxPerKind))
            {
                hits.Add(new SearchHit
                {
                    Kind = HitKind.Source,
                    Location = $"出典 {s.No}　{s.Category}",
                    Title = s.Title,
                    Snippet = s.Url,
                    Source = s,
                });
            }
        }

        if (includeUnverified)
        {
            foreach (var u in ws.Unverified.Where(u => MatchesAll(u.SearchText, terms)).Take(maxPerKind))
            {
                hits.Add(new SearchHit
                {
                    Kind = HitKind.Unverified,
                    Document = u.Document,
                    Location = u.Aspect.Length > 0 ? $"未確認一覧 ＞ {u.Aspect}" : $"{u.ChapterTitle} ＞ {u.Heading}",
                    Title = $"未確認 {u.No}",
                    Snippet = MakeSnippet(u.Text, terms),
                    Unverified = u,
                    ChapterId = u.ChapterId,
                    Heading = u.Heading,
                });
            }
        }

        return hits;
    }

    /// <summary>最初に見つかった検索語の周辺を抜き出す。</summary>
    public static string MakeSnippet(string text, string[] terms, int radius = 60)
    {
        var flat = TextUtil.Flatten(text);
        if (flat.Length == 0)
        {
            return "";
        }

        var normalized = Normalize(flat);
        var index = -1;
        foreach (var t in terms)
        {
            var i = normalized.IndexOf(t, StringComparison.Ordinal);
            if (i >= 0 && (index < 0 || i < index))
            {
                index = i;
            }
        }

        if (index < 0)
        {
            return flat.Length <= radius * 2 ? flat : flat[..(radius * 2)] + "…";
        }

        var start = Math.Max(0, Math.Min(index - radius, flat.Length - 1));
        var length = Math.Min(radius * 2, flat.Length - start);
        var sb = new StringBuilder();
        if (start > 0)
        {
            sb.Append('…');
        }

        sb.Append(flat.AsSpan(start, length));
        if (start + length < flat.Length)
        {
            sb.Append('…');
        }

        return sb.ToString();
    }
}
