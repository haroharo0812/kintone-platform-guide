using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App.Rendering;

/// <summary>ホイール操作を親のスクロールパネルへ転送する読み取り専用 RichTextBox。</summary>
internal sealed class ContentRichTextBox : RichTextBox
{
    private const int WmMouseWheel = 0x020A;

    /// <inheritdoc />
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmMouseWheel && Parent is not null)
        {
            _ = NativeMethods.SendMessage(GetScrollHost().Handle, WmMouseWheel, m.WParam, m.LParam);
            return;
        }

        base.WndProc(ref m);
    }

    private Control GetScrollHost()
    {
        var c = Parent;
        while (c is not null)
        {
            if (c is Panel { AutoScroll: true })
            {
                return c;
            }

            c = c.Parent;
        }

        return Parent ?? this;
    }
}

/// <summary>本文ブロックを WinForms のコントロールに描画する。</summary>
internal static class GuideRenderer
{
    /// <summary>本文フォント。</summary>
    public const string BodyFont = "Yu Gothic UI";

    /// <summary>等幅フォント。</summary>
    public const string MonoFont = "Consolas";

    private const float BodyPoints = 9.75f;

    /// <summary>ブロック列をスクロール可能なパネルへ描画する。</summary>
    /// <returns>節見出し（h3）の文字列と、その見出しから始まるコントロールの対応。</returns>
    public static Dictionary<string, Control> Render(Panel host, IReadOnlyList<Block> blocks, int contentWidth)
    {
        host.SuspendLayout();
        foreach (Control c in host.Controls)
        {
            c.Dispose();
        }

        host.Controls.Clear();

        var usable = host.ClientSize.Width - host.Padding.Horizontal - 2;
        if (usable > 240)
        {
            contentWidth = usable;
        }

        var stack = new List<Control>();
        var anchors = new Dictionary<string, Control>(StringComparer.Ordinal);
        RtfBuilder? builder = null;
        string? pendingAnchor = null;

        void FlushText()
        {
            if (builder is null || builder.IsEmpty)
            {
                builder = null;
                return;
            }

            var box = CreateTextBox(builder.Build(), contentWidth, host.BackColor);
            if (pendingAnchor is not null)
            {
                anchors[pendingAnchor] = box;
                pendingAnchor = null;
            }

            stack.Add(box);
            builder = null;
        }

        RtfBuilder Current() => builder ??= new RtfBuilder(BodyFont, MonoFont, BodyPoints);

        foreach (var block in blocks)
        {
            switch (block)
            {
                case HeadingBlock h:
                    if (h.Level == 3)
                    {
                        FlushText();
                        pendingAnchor = TextUtil.ToPlainTextWithoutBadges(h.Runs);
                        stack.Add(CreateSectionHeading(h, contentWidth));
                        anchors[pendingAnchor] = stack[^1];
                        pendingAnchor = null;
                    }
                    else
                    {
                        Current().AddHeading(h.Runs, GuideColors.Heading, 10.5f);
                    }

                    break;

                case ParagraphBlock p:
                    if (p.IsSource)
                    {
                        Current().AddParagraph(p.Runs, color: GuideColors.SubText, pointSize: 8.5f, spaceAfterTwips: 120);
                    }
                    else
                    {
                        Current().AddParagraph(p.Runs);
                    }

                    break;

                case ListBlock l:
                    AddList(Current(), l);
                    break;

                case FlowBlock f:
                    Current().AddParagraph(
                        f.Steps.SelectMany((s, i) => i == 0
                            ? new[] { new TextRun(s, Bold: true) }
                            : [new TextRun("  →  "), new TextRun(s, Bold: true)]).ToList(),
                        color: GuideColors.Heading,
                        spaceAfterTwips: 120);
                    break;

                case KpiBlock k:
                    FlushText();
                    stack.Add(CreateKpi(k, contentWidth));
                    break;

                case CodeBlock code:
                    FlushText();
                    stack.Add(CreateCode(code, contentWidth));
                    break;

                case TableBlock t:
                    FlushText();
                    stack.Add(CreateTable(t, contentWidth));
                    break;

                case CalloutBlock c:
                    FlushText();
                    stack.Add(CreateCallout(c, contentWidth));
                    break;
            }
        }

        FlushText();

        // Dock=Top は後に追加したものが上に来るため、逆順で追加する
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            stack[i].Dock = DockStyle.Top;
            host.Controls.Add(stack[i]);
        }

        host.ResumeLayout(true);
        return anchors;
    }

    private static void AddList(RtfBuilder builder, ListBlock l)
    {
        var n = 0;
        foreach (var item in l.Items)
        {
            n++;
            if (l.IsSteps)
            {
                builder.AddListItem(item.Runs, item.Level, $"({n})", bulletBold: true, bulletColor: GuideColors.Accent);
            }
            else if (l.Ordered)
            {
                builder.AddListItem(item.Runs, item.Level, $"{n}.");
            }
            else
            {
                builder.AddListItem(item.Runs, item.Level, item.Level == 0 ? "・" : "－");
            }
        }
    }

    private static Control CreateSectionHeading(HeadingBlock h, int width)
    {
        var panel = new Panel
        {
            Width = width,
            Height = 34,
            BackColor = GuideColors.HeadingBack,
            Margin = new Padding(0, 14, 0, 6),
            Padding = new Padding(10, 6, 6, 4),
        };
        var bar = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = GuideColors.Accent };
        var label = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Text = TextUtil.ToPlainText(h.Runs),
            Font = new Font(BodyFont, 11f, FontStyle.Bold),
            ForeColor = GuideColors.Heading,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        panel.Controls.Add(label);
        panel.Controls.Add(bar);
        return panel;
    }

    private static Control CreateTextBox(string rtf, int width, Color back)
    {
        var rtb = new ContentRichTextBox
        {
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            TabStop = false,
            BackColor = back,
            ScrollBars = RichTextBoxScrollBars.None,
            Width = width,
            Height = 40,
            Margin = new Padding(0),
            DetectUrls = false,
        };

        rtb.ContentsResized += (_, e) => rtb.Height = e.NewRectangle.Height + 6;
        rtb.Rtf = rtf;
        rtb.Enter += (_, _) => rtb.Parent?.Focus();
        return rtb;
    }

    private static Control CreateCode(CodeBlock code, int width)
    {
        var builder = new RtfBuilder(BodyFont, MonoFont, 9f);
        builder.AddCode(code.Text, GuideColors.CodeFore);
        var box = CreateTextBox(builder.Build(), width - 24, GuideColors.CodeBack);
        box.Dock = DockStyle.Top;

        var outer = new Panel
        {
            Width = width,
            BackColor = GuideColors.CodeBack,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 4, 0, 12),
        };
        outer.Controls.Add(box);
        outer.Height = box.Height + 22;
        box.SizeChanged += (_, _) => outer.Height = box.Height + 22;
        return outer;
    }

    private static Control CreateKpi(KpiBlock k, int width)
    {
        var builder = new RtfBuilder(BodyFont, MonoFont, BodyPoints);
        builder.AddHeading([new TextRun(k.Title)], GuideColors.Heading, 10f);
        builder.AddParagraph(k.Runs, color: GuideColors.SubText, spaceAfterTwips: 40);

        var box = CreateTextBox(builder.Build(), width - 30, Color.FromArgb(0xF6, 0xF8, 0xFB));
        box.Dock = DockStyle.Top;

        var outer = new Panel
        {
            Width = width,
            BackColor = Color.FromArgb(0xF6, 0xF8, 0xFB),
            Padding = new Padding(12, 4, 12, 6),
            Margin = new Padding(0, 2, 0, 8),
        };
        var accent = new Panel { Dock = DockStyle.Left, Width = 3, BackColor = GuideColors.Accent2 };
        outer.Controls.Add(box);
        outer.Controls.Add(accent);
        outer.Height = box.Height + 12;
        box.SizeChanged += (_, _) => outer.Height = box.Height + 12;
        return outer;
    }

    private static Control CreateCallout(CalloutBlock callout, int width)
    {
        var (bar, back, label) = GuideColors.ForCallout(callout.Kind);

        var outer = new Panel
        {
            Width = width,
            BackColor = back,
            Padding = new Padding(10, 8, 8, 8),
            Margin = new Padding(0, 4, 0, 10),
        };

        var accent = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = bar };
        var inner = new RtfBuilder(BodyFont, MonoFont, BodyPoints);
        if (callout.Kind is not CalloutKind.One and not CalloutKind.Lead)
        {
            inner.AddHeading([new TextRun($"【{label}】")], GuideColors.Heading, 9.5f);
        }

        foreach (var b in callout.Blocks)
        {
            switch (b)
            {
                case ParagraphBlock p:
                    inner.AddParagraph(p.Runs, spaceAfterTwips: 60);
                    break;
                case ListBlock l:
                    AddList(inner, l);
                    break;
                case HeadingBlock h:
                    inner.AddHeading(h.Runs, GuideColors.Heading, 10f);
                    break;
                case FlowBlock f:
                    inner.AddParagraph([new TextRun(string.Join("  →  ", f.Steps), Bold: true)], color: GuideColors.Heading);
                    break;
            }
        }

        var text = CreateTextBox(inner.Build(), width - 30, back);
        text.Dock = DockStyle.Top;
        outer.Controls.Add(text);
        outer.Controls.Add(accent);
        outer.Height = text.Height + 18;
        text.SizeChanged += (_, _) => outer.Height = text.Height + 18;

        // 表を含む注意喚起は稀だが、含まれていれば下に続けて描く
        foreach (var t in callout.Blocks.OfType<TableBlock>())
        {
            var table = CreateTable(t, width - 30);
            table.Dock = DockStyle.Bottom;
            outer.Controls.Add(table);
            outer.Height += table.Height + 8;
        }

        return outer;
    }

    private static Control CreateTable(TableBlock table, int width)
    {
        var (cells, columnCount) = TableFlattener.Layout(table);
        var widths = ComputeColumnWidths(table, cells, columnCount, width);

        var tlp = new TableLayoutPanel
        {
            ColumnCount = columnCount,
            RowCount = table.Rows.Count,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            Margin = new Padding(0, 2, 0, 12),
            Width = width,
            BackColor = GuideColors.Line,
        };

        tlp.ColumnStyles.Clear();
        foreach (var w in widths)
        {
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, w));
        }

        tlp.RowStyles.Clear();
        for (var r = 0; r < table.Rows.Count; r++)
        {
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        var headerRows = new HashSet<int>();
        for (var r = 0; r < table.Rows.Count; r++)
        {
            if (table.Rows[r].All(c => c.IsHeader))
            {
                headerRows.Add(r);
            }
        }

        foreach (var placed in cells)
        {
            var span = Math.Max(1, Math.Min(placed.Cell.ColSpan, columnCount - placed.Column));
            var rowSpan = Math.Max(1, Math.Min(placed.Cell.RowSpan, table.Rows.Count - placed.Row));
            var cellWidth = 0;
            for (var k = 0; k < span; k++)
            {
                cellWidth += widths[Math.Min(placed.Column + k, widths.Length - 1)];
            }

            var label = CreateCellLabel(placed.Cell, cellWidth, headerRows.Contains(placed.Row), placed.Row);
            tlp.Controls.Add(label, placed.Column, placed.Row);
            if (span > 1)
            {
                tlp.SetColumnSpan(label, span);
            }

            if (rowSpan > 1)
            {
                tlp.SetRowSpan(label, rowSpan);
            }
        }

        return tlp;
    }

    private static Control CreateCellLabel(TableCell cell, int cellWidth, bool isHeaderRow, int rowIndex)
    {
        const int padding = 12;
        var header = isHeaderRow || cell.IsHeader;
        var back = header
            ? GuideColors.TableHeader
            : (rowIndex % 2 == 1 ? GuideColors.TableZebra : Color.White);

        var text = TextUtil.ToPlainText(cell.Runs);
        var hasBold = cell.Runs.Any(r => r.Bold);
        var hasUnverified = cell.Runs.Any(r => r.Badge == BadgeKind.Unverified);

        return new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            MaximumSize = new Size(Math.Max(40, cellWidth - padding), 0),
            Text = text,
            BackColor = back,
            Margin = new Padding(0),
            Padding = new Padding(5, 4, 5, 4),
            Font = new Font(BodyFont, 9f, header || hasBold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = hasUnverified ? GuideColors.SubText : GuideColors.Ink,
            TextAlign = ContentAlignment.TopLeft,
        };
    }

    private static int[] ComputeColumnWidths(TableBlock table, IReadOnlyList<PlacedCell> cells, int columnCount, int totalWidth)
    {
        var percents = new double?[columnCount];
        foreach (var p in cells)
        {
            if (p.Cell.ColSpan == 1 && p.Cell.WidthPercent is { } w && p.Column < columnCount && percents[p.Column] is null)
            {
                percents[p.Column] = w;
            }
        }

        // 幅指定のない列は、見出しのないセルの文字数の平均で按分する（表の見た目を HTML に近づける）
        var lengths = new double[columnCount];
        var counts = new int[columnCount];
        foreach (var p in cells)
        {
            if (p.Cell.ColSpan == 1 && p.Column < columnCount)
            {
                lengths[p.Column] += Math.Min(120, TextUtil.ToPlainText(p.Cell.Runs).Length);
                counts[p.Column]++;
            }
        }

        var known = percents.Where(p => p is not null).Sum(p => p!.Value);
        var unknown = Enumerable.Range(0, columnCount).Where(i => percents[i] is null).ToList();
        var remaining = Math.Max(100 - known, unknown.Count * 6);
        if (unknown.Count > 0)
        {
            var weights = unknown.Select(i => Math.Max(4, counts[i] == 0 ? 8 : lengths[i] / counts[i])).ToList();
            var sumW = weights.Sum();
            for (var k = 0; k < unknown.Count; k++)
            {
                percents[unknown[k]] = remaining * weights[k] / sumW;
            }
        }

        var final = percents.Select(p => p ?? 1).ToArray();
        var sum = final.Sum();
        var widths = final.Select(p => Math.Max(52, (int)Math.Round(p / sum * totalWidth))).ToArray();
        var diff = totalWidth - widths.Sum();
        widths[^1] = Math.Max(52, widths[^1] + diff);
        return widths;
    }
}

/// <summary>Win32 呼び出し。</summary>
internal static class NativeMethods
{
    /// <summary>ウィンドウメッセージを送る。</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessageW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
