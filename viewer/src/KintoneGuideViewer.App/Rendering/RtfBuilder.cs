using System.Drawing;
using System.Globalization;
using System.Text;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App.Rendering;

/// <summary><see cref="TextRun"/> の並びから RichTextBox 用の RTF を組み立てる。</summary>
internal sealed class RtfBuilder
{
    private readonly StringBuilder _body = new();
    private readonly List<Color> _colors = [];
    private readonly string _bodyFont;
    private readonly string _monoFont;
    private readonly int _fontHalfPoints;

    /// <summary>ビルダーを生成する。</summary>
    public RtfBuilder(string bodyFont, string monoFont, float pointSize)
    {
        _bodyFont = bodyFont;
        _monoFont = monoFont;
        _fontHalfPoints = (int)Math.Round(pointSize * 2);
        _colors.Add(Color.Black);
    }

    /// <summary>本文が空かどうか。</summary>
    public bool IsEmpty => _body.Length == 0;

    /// <summary>段落を追加する。</summary>
    public void AddParagraph(IReadOnlyList<TextRun> runs, int indentTwips = 0, int spaceAfterTwips = 90, Color? color = null, float? pointSize = null)
    {
        _body.Append("\\pard");
        if (indentTwips > 0)
        {
            _body.Append(CultureInfo.InvariantCulture, $"\\li{indentTwips}");
        }

        _body.Append(CultureInfo.InvariantCulture, $"\\sa{spaceAfterTwips}\\sl-270\\slmult0 ");
        if (pointSize is { } ps)
        {
            _body.Append(CultureInfo.InvariantCulture, $"\\fs{(int)Math.Round(ps * 2)} ");
        }

        AppendRuns(runs, color);
        if (pointSize is not null)
        {
            _body.Append(CultureInfo.InvariantCulture, $"\\fs{_fontHalfPoints} ");
        }

        _body.Append("\\par\n");
    }

    /// <summary>箇条書きの 1 項目を追加する。</summary>
    public void AddListItem(IReadOnlyList<TextRun> runs, int level, string bullet, bool bulletBold = false, Color? bulletColor = null)
    {
        var indent = 200 + (level * 260);
        var hang = bullet.Length > 2 ? 360 : 220;
        _body.Append(CultureInfo.InvariantCulture, $"\\pard\\li{indent + hang}\\fi-{hang}\\sa60\\sl-270\\slmult0 ");
        AppendText(bullet + " ", bulletBold, false, bulletColor, false);
        AppendRuns(runs, null);
        _body.Append("\\par\n");
    }

    /// <summary>見出しを追加する。</summary>
    public void AddHeading(IReadOnlyList<TextRun> runs, Color color, float pointSize)
    {
        var size = (int)Math.Round(pointSize * 2);
        _body.Append(CultureInfo.InvariantCulture, $"\\pard\\sb160\\sa80\\sl-300\\slmult0\\b\\fs{size}\\cf{ColorIndex(color)} ");
        foreach (var run in runs)
        {
            if (run.Badge is { } b)
            {
                AppendBadge(run.Text, b);
                continue;
            }

            AppendText(run.Text, false, run.Code, null, false);
        }

        _body.Append(CultureInfo.InvariantCulture, $"\\b0\\fs{_fontHalfPoints}\\cf0\\par\n");
    }

    /// <summary>コードを等幅で追加する。</summary>
    public void AddCode(string code, Color fore)
    {
        _body.Append(CultureInfo.InvariantCulture, $"\\pard\\sa0\\sl-250\\slmult0\\f1\\fs{_fontHalfPoints - 1}\\cf{ColorIndex(fore)} ");
        Escape(code.Replace("\r", ""), _body);
        _body.Append(CultureInfo.InvariantCulture, $"\\cf0\\f0\\fs{_fontHalfPoints}\\par\n");
    }

    /// <summary>完成した RTF 文字列を返す。</summary>
    public string Build()
    {
        var sb = new StringBuilder();
        sb.Append("{\\rtf1\\ansi\\ansicpg65001\\deff0");
        sb.Append("{\\fonttbl{\\f0\\fnil\\fcharset128 ").Append(_bodyFont).Append(";}");
        sb.Append("{\\f1\\fmodern\\fcharset0 ").Append(_monoFont).Append(";}}");
        sb.Append("{\\colortbl ;");
        foreach (var c in _colors.Skip(1))
        {
            sb.Append(CultureInfo.InvariantCulture, $"\\red{c.R}\\green{c.G}\\blue{c.B};");
        }

        sb.Append('}');
        sb.Append(CultureInfo.InvariantCulture, $"\\f0\\fs{_fontHalfPoints}\n");
        sb.Append(_body);
        sb.Append('}');
        return sb.ToString();
    }

    private void AppendRuns(IReadOnlyList<TextRun> runs, Color? color)
    {
        foreach (var run in runs)
        {
            if (run.Badge is { } b)
            {
                AppendBadge(run.Text, b);
                continue;
            }

            var c = run.Href is not null ? GuideColors.Link : color;
            AppendText(run.Text, run.Bold, run.Code, c, run.Href is not null);
        }
    }

    private void AppendBadge(string text, BadgeKind kind)
    {
        var label = text.Trim();
        if (label.Length == 0)
        {
            return;
        }

        _body.Append(CultureInfo.InvariantCulture, $"\\b\\cf{ColorIndex(GuideColors.ForBadge(kind))}\\fs{Math.Max(14, _fontHalfPoints - 3)} ");
        Escape("【" + label + "】", _body);
        _body.Append(CultureInfo.InvariantCulture, $"\\fs{_fontHalfPoints}\\cf0\\b0 ");
    }

    private void AppendText(string text, bool bold, bool code, Color? color, bool underline)
    {
        if (text.Length == 0)
        {
            return;
        }

        if (bold)
        {
            _body.Append("\\b ");
        }

        if (code)
        {
            _body.Append("\\f1 ");
        }

        if (underline)
        {
            _body.Append("\\ul ");
        }

        if (color is { } c)
        {
            _body.Append(CultureInfo.InvariantCulture, $"\\cf{ColorIndex(c)} ");
        }

        Escape(text, _body);

        if (color is not null)
        {
            _body.Append("\\cf0 ");
        }

        if (underline)
        {
            _body.Append("\\ulnone ");
        }

        if (code)
        {
            _body.Append("\\f0 ");
        }

        if (bold)
        {
            _body.Append("\\b0 ");
        }
    }

    private int ColorIndex(Color color)
    {
        for (var i = 1; i < _colors.Count; i++)
        {
            if (_colors[i].ToArgb() == color.ToArgb())
            {
                return i;
            }
        }

        _colors.Add(color);
        return _colors.Count - 1;
    }

    /// <summary>RTF の特殊文字と非 ASCII をエスケープする。</summary>
    internal static void Escape(string text, StringBuilder sb)
    {
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '{':
                    sb.Append("\\{");
                    break;
                case '}':
                    sb.Append("\\}");
                    break;
                case '\n':
                    sb.Append("\\line ");
                    break;
                case '\r':
                    break;
                default:
                    if (ch < 128)
                    {
                        sb.Append(ch);
                    }
                    else
                    {
                        sb.Append(CultureInfo.InvariantCulture, $"\\u{(short)ch}?");
                    }

                    break;
            }
        }
    }
}
