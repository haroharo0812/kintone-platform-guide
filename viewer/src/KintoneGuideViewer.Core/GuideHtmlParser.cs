using System.Text;
using System.Text.RegularExpressions;

namespace KintoneGuideViewer.Core;

/// <summary>
/// 調査報告書 HTML（index.html／2026-highlights.html）を読み取って <see cref="GuideDocument"/> に変換する。
/// 汎用の HTML パーサーではなく、本成果物の構造（section.ch ＞ h2/h3/h4/p/ul/ol/table/pre/div.note 等）を前提とする。
/// </summary>
public static partial class GuideHtmlParser
{
    /// <summary>HTML ファイルを読み込む。</summary>
    public static GuideDocument ParseFile(string path, DocumentKind kind)
    {
        var html = File.ReadAllText(path, Encoding.UTF8);
        return Parse(html, kind, path);
    }

    /// <summary>HTML 文字列を文書に変換する。</summary>
    public static GuideDocument Parse(string html, DocumentKind kind, string path = "")
    {
        var state = new ParseState();
        foreach (var token in HtmlTokenizer.Tokenize(html))
        {
            switch (token.Kind)
            {
                case HtmlTokenKind.StartTag:
                    state.OnStart(token);
                    break;
                case HtmlTokenKind.EndTag:
                    state.OnEnd(token.Name);
                    break;
                default:
                    state.OnText(token.Text);
                    break;
            }
        }

        state.Finish();

        var chapters = state.Chapters
            .Where(c => c.Blocks.Count > 0)
            .Select(c => new Chapter
            {
                Id = c.Id,
                Label = c.Label,
                Title = c.Title,
                Blocks = c.Blocks,
            })
            .ToList();

        return new GuideDocument
        {
            Kind = kind,
            Title = state.DocumentTitle,
            Subtitle = state.DocumentSubtitle,
            PageTitle = state.PageTitle,
            HeaderChips = state.HeaderChips,
            FilePath = path,
            Chapters = chapters,
        };
    }

    /// <summary>バッジの class から種別を判定する。</summary>
    public static BadgeKind BadgeFromClass(string cls)
    {
        if (cls.Contains("b-official")) return BadgeKind.Official;
        if (cls.Contains("b-vendor")) return BadgeKind.Vendor;
        if (cls.Contains("b-media")) return BadgeKind.Media;
        if (cls.Contains("b-comm")) return BadgeKind.Community;
        if (cls.Contains("b-unv")) return BadgeKind.Unverified;
        if (cls.Contains("b-new")) return BadgeKind.New;
        if (cls.Contains("b-wide")) return BadgeKind.Wide;
        if (cls.Contains("b-std")) return BadgeKind.Standard;
        if (cls.Contains("b-lite")) return BadgeKind.Lite;
        return BadgeKind.Other;
    }

    /// <summary>バッジ種別の表示名。</summary>
    public static string BadgeLabel(BadgeKind kind) => kind switch
    {
        BadgeKind.Official => "公式",
        BadgeKind.Vendor => "MS公式",
        BadgeKind.Media => "二次",
        BadgeKind.Community => "コミュニティ",
        BadgeKind.Unverified => "未確認",
        BadgeKind.New => "2026",
        BadgeKind.Wide => "ワイド",
        BadgeKind.Standard => "スタンダード",
        BadgeKind.Lite => "ライト",
        _ => "",
    };

    private sealed class MutableChapter(string id)
    {
        public string Id { get; } = id;

        public string Label { get; set; } = "";

        public string Title { get; set; } = "";

        public List<Block> Blocks { get; } = [];
    }

    private enum TextMode
    {
        None,
        PageTitle,
        HeaderTitle,
        HeaderSubtitle,
        HeaderChip,
        ChapterLabel,
        ChapterTitle,
        Heading3,
        Heading4,
        Paragraph,
        ListItem,
        TableCell,
        Code,
        FlowStep,
        KpiTitle,
        KpiBody,
    }

    /// <summary>開いている div の役割。</summary>
    private enum DivRole
    {
        Plain,
        Skip,
        Callout,
        Flow,
        Kpi,
        Toc,
        TableWrap,
    }

    private sealed class ParseState
    {
        private readonly List<TextRun> _runs = [];
        private readonly Stack<string> _formatStack = new();
        private readonly Stack<DivRole> _divStack = new();

        private TextMode _mode = TextMode.None;
        private bool _bold;
        private bool _code;
        private string? _href;
        private BadgeKind? _badge;

        private bool _inHeader;
        private bool _inHead;
        private int _skipDepth;              // nav/footer/header.hero 以外の読み飛ばし用（toc など）

        private MutableChapter? _current;
        private readonly Stack<(CalloutKind Kind, List<Block> Blocks)> _callouts = new();

        private List<ListItem>? _listItems;
        private bool _listOrdered;
        private bool _listIsSteps;
        private int _listDepth;

        private List<List<TableCell>>? _tableRows;
        private List<TableCell>? _tableRow;
        private bool _cellIsHeader;
        private int _cellColSpan = 1;
        private int _cellRowSpan = 1;
        private double? _cellWidth;

        private readonly StringBuilder _codeText = new();
        private List<string>? _flowSteps;
        private string _kpiTitle = "";
        private bool _pendingSourceParagraph;
        private bool _skipParagraph;

        public List<MutableChapter> Chapters { get; } = [];

        public string DocumentTitle { get; private set; } = "";

        public string DocumentSubtitle { get; private set; } = "";

        public string PageTitle { get; private set; } = "";

        public List<string> HeaderChips { get; } = [];

        private List<Block> Target => _callouts.Count > 0 ? _callouts.Peek().Blocks : (_current?.Blocks ?? _orphan);

        private readonly List<Block> _orphan = [];

        public void OnStart(HtmlToken t)
        {
            var cls = t.Attr("class");

            if (t.Name == "head")
            {
                _inHead = true;
                return;
            }

            if (_inHead)
            {
                if (t.Name == "title")
                {
                    Begin(TextMode.PageTitle);
                }

                return;
            }

            if (_skipDepth > 0)
            {
                if (t.Name == _skipTagName)
                {
                    _skipDepth++;
                }

                return;
            }

            switch (t.Name)
            {
                case "header":
                    _inHeader = true;
                    return;
                case "nav":
                case "footer":
                    _skipDepth = 1;   // footer/nav は div と同じ入れ子扱いにはしないが、終了まで無視する
                    _skipTagName = t.Name;
                    return;
                case "section":
                    FlushPending();
                    _current = new MutableChapter(t.Attr("id"));
                    Chapters.Add(_current);
                    return;
                case "h1" when _inHeader:
                    Begin(TextMode.HeaderTitle);
                    return;
                case "p" when _inHeader:
                    Begin(TextMode.HeaderSubtitle);
                    return;
                case "span" when _inHeader && _mode == TextMode.None:
                    Begin(TextMode.HeaderChip);
                    _formatStack.Push("chip");
                    return;
                case "h2":
                    FlushPending();
                    Begin(TextMode.ChapterTitle);
                    return;
                case "span" when _mode == TextMode.ChapterTitle && HasClass(cls, "num"):
                    _formatStack.Push("num");
                    _mode = TextMode.ChapterLabel;
                    return;
                case "h3":
                    FlushPending();
                    Begin(TextMode.Heading3);
                    return;
                case "h4":
                    FlushPending();
                    Begin(TextMode.Heading4);
                    return;
                case "p":
                    FlushPending();
                    if (HasClass(cls, "top-link"))
                    {
                        _skipParagraph = true;
                        _mode = TextMode.None;
                        return;
                    }

                    _pendingSourceParagraph = HasClass(cls, "src");
                    Begin(TextMode.Paragraph);
                    return;
                case "div":
                    OnDivStart(cls);
                    return;
                case "ul":
                case "ol":
                    FlushPending();
                    StartList(t.Name == "ol", cls.Contains("steps"));
                    return;
                case "li":
                    Begin(TextMode.ListItem);
                    return;
                case "table":
                    FlushPending();
                    _tableRows = [];
                    return;
                case "tr":
                    _tableRow = [];
                    return;
                case "td":
                case "th":
                    _cellIsHeader = t.Name == "th";
                    _cellColSpan = int.TryParse(t.Attr("colspan"), out var cs) ? Math.Max(1, cs) : 1;
                    _cellRowSpan = int.TryParse(t.Attr("rowspan"), out var rs) ? Math.Max(1, rs) : 1;
                    _cellWidth = ParseWidth(t.Attr("style"));
                    Begin(TextMode.TableCell);
                    return;
                case "pre":
                    FlushPending();
                    _codeText.Clear();
                    _mode = TextMode.Code;
                    return;
                case "strong":
                case "b":
                    _formatStack.Push("bold");
                    _bold = true;
                    return;
                case "code" when _mode != TextMode.Code:
                    _formatStack.Push("code");
                    _code = true;
                    return;
                case "span" when HasClass(cls, "badge"):
                    _formatStack.Push("badge");
                    _badge = BadgeFromClass(cls);
                    return;
                case "span" when _divStack.Count > 0 && _divStack.Peek() == DivRole.Flow:
                    if (HasClass(cls, "step"))
                    {
                        Begin(TextMode.FlowStep);
                        _formatStack.Push("flowstep");
                    }
                    else
                    {
                        _formatStack.Push("span");
                    }

                    return;
                case "span":
                    _formatStack.Push(cls.Contains("small") ? "small" : "span");
                    return;
                case "a":
                    _formatStack.Push("a");
                    var href = t.Attr("href");
                    _href = href.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? href : null;
                    return;
                case "br":
                    Add("\n");
                    return;
            }
        }

        private string _skipTagName = "";

        private static bool HasClass(string cls, string name)
            => cls.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(name, StringComparer.Ordinal);

        private void OnDivStart(string cls)
        {
            if (HasClass(cls, "toc"))
            {
                // 目次はリンクだけなので読み飛ばす
                _divStack.Push(DivRole.Toc);
                _skipDepth = 1;
                _skipTagName = "div";
                return;
            }

            if (HasClass(cls, "lead") || HasClass(cls, "note") || HasClass(cls, "one"))
            {
                FlushPending();
                var kind = HasClass(cls, "lead") ? CalloutKind.Lead
                    : HasClass(cls, "one") ? CalloutKind.One
                    : HasClass(cls, "red") ? CalloutKind.Danger
                    : HasClass(cls, "blue") ? CalloutKind.Note
                    : HasClass(cls, "green") ? CalloutKind.Green
                    : CalloutKind.Warn;
                _callouts.Push((kind, []));
                _divStack.Push(DivRole.Callout);
                Begin(TextMode.Paragraph);    // ボックス直下の素のテキストを段落として扱う
                return;
            }

            if (HasClass(cls, "flow"))
            {
                FlushPending();
                _flowSteps = [];
                _divStack.Push(DivRole.Flow);
                return;
            }

            if (HasClass(cls, "kpi"))
            {
                FlushPending();
                _kpiTitle = "";
                _divStack.Push(DivRole.Kpi);
                return;
            }

            if (_divStack.Count > 0 && _divStack.Peek() == DivRole.Kpi)
            {
                if (cls == "t")
                {
                    Begin(TextMode.KpiTitle);
                    _divStack.Push(DivRole.Plain);
                    return;
                }

                if (cls == "d")
                {
                    Begin(TextMode.KpiBody);
                    _divStack.Push(DivRole.Plain);
                    return;
                }
            }

            _divStack.Push(HasClass(cls, "tblwrap") ? DivRole.TableWrap : DivRole.Plain);
        }

        public void OnEnd(string name)
        {
            if (name == "head")
            {
                _inHead = false;
                return;
            }

            if (_inHead)
            {
                if (name == "title" && _mode == TextMode.PageTitle)
                {
                    PageTitle = Flush();
                }

                return;
            }

            if (_skipDepth > 0)
            {
                if (name == _skipTagName)
                {
                    _skipDepth--;
                    if (_skipDepth == 0 && name == "div" && _divStack.Count > 0 && _divStack.Peek() == DivRole.Toc)
                    {
                        _divStack.Pop();
                    }
                }

                return;
            }

            switch (name)
            {
                case "header":
                    _inHeader = false;
                    return;
                case "h1" when _mode == TextMode.HeaderTitle:
                    DocumentTitle = Flush().Replace("\n", " ");
                    return;
                case "p" when _mode == TextMode.HeaderSubtitle:
                    DocumentSubtitle = Flush();
                    return;
                case "span" when _mode == TextMode.HeaderChip:
                    HeaderChips.Add(Flush());
                    if (_formatStack.Count > 0 && _formatStack.Peek() == "chip")
                    {
                        _formatStack.Pop();
                    }

                    return;
                case "span" when _mode == TextMode.ChapterLabel:
                    if (_current is not null)
                    {
                        _current.Label = string.Concat(_runs.Select(r => r.Text)).Trim();
                    }

                    _runs.Clear();
                    _mode = TextMode.ChapterTitle;
                    PopFormat();
                    return;
                case "h2" when _mode == TextMode.ChapterTitle:
                {
                    var title = Flush();
                    if (_current is not null && _current.Title.Length == 0)
                    {
                        _current.Title = title;
                    }

                    return;
                }

                case "h3" when _mode == TextMode.Heading3:
                    Emit(new HeadingBlock(3, TakeRuns()));
                    return;
                case "h4" when _mode == TextMode.Heading4:
                    Emit(new HeadingBlock(4, TakeRuns()));
                    return;
                case "p":
                    if (_skipParagraph)
                    {
                        _skipParagraph = false;
                        return;
                    }

                    if (_mode == TextMode.Paragraph)
                    {
                        EmitParagraph();
                    }

                    // 注意喚起ボックスの中では、続く素のテキストも段落として拾う
                    if (_callouts.Count > 0)
                    {
                        Begin(TextMode.Paragraph);
                    }

                    return;
                case "li" when _mode == TextMode.ListItem:
                {
                    var runs = TakeRuns();
                    if (_listItems is not null && runs.Count > 0)
                    {
                        _listItems.Add(new ListItem(Math.Max(0, _listDepth - 1), runs));
                    }

                    _mode = TextMode.None;
                    return;
                }

                case "ul":
                case "ol":
                    EndList();
                    return;
                case "td":
                case "th":
                    if (_mode == TextMode.TableCell)
                    {
                        EndCell();
                    }

                    return;
                case "tr":
                    if (_tableRow is { Count: > 0 })
                    {
                        _tableRows?.Add(_tableRow);
                    }

                    _tableRow = null;
                    return;
                case "table":
                    if (_tableRows is { Count: > 0 })
                    {
                        Emit(new TableBlock(_tableRows.Select(r => (IReadOnlyList<TableCell>)r).ToList()));
                    }

                    _tableRows = null;
                    return;
                case "pre" when _mode == TextMode.Code:
                    Emit(new CodeBlock(_codeText.ToString().Trim('\n', '\r')));
                    _codeText.Clear();
                    _mode = TextMode.None;
                    return;
                case "div":
                    OnDivEnd();
                    return;
                case "strong":
                case "b":
                case "code":
                case "a":
                    if (name == "code" && _mode == TextMode.Code)
                    {
                        return;
                    }

                    PopFormat();
                    return;
                case "span":
                    if (_mode == TextMode.FlowStep && _formatStack.Count > 0 && _formatStack.Peek() == "flowstep")
                    {
                        _formatStack.Pop();
                        _flowSteps?.Add(Flush());
                        return;
                    }

                    PopFormat();
                    return;
            }
        }

        private void OnDivEnd()
        {
            if (_divStack.Count == 0)
            {
                return;
            }

            var role = _divStack.Pop();
            switch (role)
            {
                case DivRole.Callout:
                {
                    if (_mode == TextMode.Paragraph)
                    {
                        EmitParagraph();
                    }

                    var (kind, blocks) = _callouts.Pop();
                    Target.Add(new CalloutBlock(kind, blocks));
                    return;
                }

                case DivRole.Flow:
                    if (_flowSteps is { Count: > 0 })
                    {
                        Emit(new FlowBlock(_flowSteps));
                    }

                    _flowSteps = null;
                    _mode = TextMode.None;
                    return;
                case DivRole.Kpi:
                    _mode = TextMode.None;
                    return;
                case DivRole.Plain:
                    if (_mode == TextMode.KpiTitle)
                    {
                        _kpiTitle = Flush();
                    }
                    else if (_mode == TextMode.KpiBody)
                    {
                        Emit(new KpiBlock(_kpiTitle, TakeRuns()));
                    }

                    return;
            }
        }

        public void OnText(string text)
        {
            if (_inHead)
            {
                if (_mode == TextMode.PageTitle)
                {
                    Add(text.Trim());
                }

                return;
            }

            if (_skipDepth > 0)
            {
                return;
            }

            if (_mode == TextMode.Code)
            {
                _codeText.Append(text.Replace("\r", ""));
                return;
            }

            if (_mode == TextMode.None)
            {
                return;
            }

            var normalized = HtmlTokenizer.CollapseWhitespace(text.Replace("\r", ""));
            if (normalized.Trim().Length == 0 && _runs.Count == 0)
            {
                return;
            }

            Add(normalized);
        }

        public void Finish()
        {
            FlushPending();
        }

        private static double? ParseWidth(string style)
        {
            if (style.Length == 0)
            {
                return null;
            }

            var m = WidthPattern().Match(style);
            return m.Success && double.TryParse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
        }

        private void Begin(TextMode mode)
        {
            if (_mode == TextMode.Paragraph && _runs.Count > 0 && mode != TextMode.Paragraph)
            {
                EmitParagraph();
            }

            _mode = mode;
            _runs.Clear();
        }

        private void Add(string text)
        {
            if (text.Length == 0 || _mode == TextMode.None)
            {
                return;
            }

            _runs.Add(new TextRun(text, _bold, _code, _href, _badge));
        }

        private string Flush()
        {
            var s = string.Concat(_runs.Select(r => r.Text)).Trim();
            _runs.Clear();
            _mode = TextMode.None;
            return s;
        }

        private List<TextRun> TakeRuns()
        {
            var list = _runs.Where(r => r.Text.Length > 0).ToList();
            _runs.Clear();
            _mode = TextMode.None;
            return list;
        }

        private void Emit(Block block) => Target.Add(block);

        private void EmitParagraph()
        {
            var isSource = _pendingSourceParagraph;
            _pendingSourceParagraph = false;
            var runs = TakeRuns();
            if (runs.Count > 0 && runs.Any(r => r.Text.Trim().Length > 0))
            {
                Emit(new ParagraphBlock(runs, isSource));
            }
        }

        private void StartList(bool ordered, bool steps)
        {
            if (_mode == TextMode.ListItem && _listItems is not null)
            {
                var pending = TakeRuns();
                if (pending.Count > 0)
                {
                    _listItems.Add(new ListItem(Math.Max(0, _listDepth - 1), pending));
                }
            }

            if (_listDepth == 0)
            {
                _listItems = [];
                _listOrdered = ordered;
                _listIsSteps = steps;
            }

            _listDepth++;
            _mode = TextMode.None;
        }

        private void EndList()
        {
            _listDepth = Math.Max(0, _listDepth - 1);
            if (_listDepth != 0)
            {
                return;
            }

            if (_listItems is { Count: > 0 })
            {
                Emit(new ListBlock(_listOrdered, _listItems, _listIsSteps));
            }

            _listItems = null;
        }

        private void EndCell()
        {
            var runs = TakeRuns();
            _tableRow?.Add(new TableCell(runs, _cellIsHeader, _cellColSpan, _cellRowSpan, _cellWidth));
            _cellColSpan = 1;
            _cellRowSpan = 1;
            _cellWidth = null;
            _cellIsHeader = false;
        }

        private void PopFormat()
        {
            if (_formatStack.Count == 0)
            {
                return;
            }

            var kind = _formatStack.Pop();
            switch (kind)
            {
                case "bold":
                    _bold = _formatStack.Contains("bold");
                    break;
                case "code":
                    _code = _formatStack.Contains("code");
                    break;
                case "badge":
                    _badge = null;
                    break;
                case "a":
                    _href = null;
                    break;
            }
        }

        private void FlushPending()
        {
            if (_mode == TextMode.Paragraph)
            {
                EmitParagraph();
            }
            else if (_mode is TextMode.Heading3 or TextMode.Heading4 or TextMode.ListItem or TextMode.TableCell)
            {
                // 途中で章が切り替わることは無い前提だが、取りこぼしを防ぐ
                _runs.Clear();
                _mode = TextMode.None;
            }
        }
    }

    [GeneratedRegex(@"width:\s*([\d.]+)%")]
    private static partial Regex WidthPattern();
}
