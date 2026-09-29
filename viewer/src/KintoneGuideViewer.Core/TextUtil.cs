using System.Text;

namespace KintoneGuideViewer.Core;

/// <summary>本文モデルからプレーンテキストを取り出す。</summary>
public static class TextUtil
{
    /// <summary>断片を連結する。バッジは【 】で囲む。</summary>
    public static string ToPlainText(IEnumerable<TextRun> runs)
    {
        var sb = new StringBuilder();
        foreach (var r in runs)
        {
            if (r.Badge is not null)
            {
                sb.Append('【').Append(r.Text.Trim()).Append('】');
            }
            else
            {
                sb.Append(r.Text);
            }
        }

        return sb.ToString().Trim();
    }

    /// <summary>バッジを除いた本文だけを連結する。</summary>
    public static string ToPlainTextWithoutBadges(IEnumerable<TextRun> runs)
        => string.Concat(runs.Where(r => r.Badge is null).Select(r => r.Text)).Trim();

    /// <summary>ブロック配下のテキストを再帰的に連結する。</summary>
    public static string ToPlainText(IEnumerable<Block> blocks)
    {
        var sb = new StringBuilder();
        Walk(blocks, sb);
        return sb.ToString().Trim();

        static void Walk(IEnumerable<Block> items, StringBuilder sb)
        {
            foreach (var b in items)
            {
                switch (b)
                {
                    case HeadingBlock h:
                        sb.AppendLine(ToPlainText(h.Runs));
                        break;
                    case ParagraphBlock p:
                        sb.AppendLine(ToPlainText(p.Runs));
                        break;
                    case ListBlock l:
                        foreach (var it in l.Items)
                        {
                            sb.AppendLine(ToPlainText(it.Runs));
                        }

                        break;
                    case TableBlock t:
                        foreach (var row in t.Rows)
                        {
                            sb.AppendLine(string.Join(" | ", row.Select(c => ToPlainText(c.Runs))));
                        }

                        break;
                    case CalloutBlock c:
                        Walk(c.Blocks, sb);
                        break;
                    case CodeBlock code:
                        sb.AppendLine(code.Text);
                        break;
                    case FlowBlock f:
                        sb.AppendLine(string.Join(" → ", f.Steps));
                        break;
                    case KpiBlock k:
                        sb.Append(k.Title).Append('：').AppendLine(ToPlainText(k.Runs));
                        break;
                }
            }
        }
    }

    /// <summary>ブロックの種類を短く言い表す（検索結果の見出し用）。</summary>
    public static string Describe(Block block) => block switch
    {
        HeadingBlock h => ToPlainText(h.Runs),
        TableBlock => "（表）",
        ListBlock { IsSteps: true } => "（手順）",
        ListBlock => "（箇条書き）",
        CodeBlock => "（コード）",
        FlowBlock => "（流れ）",
        KpiBlock k => k.Title,
        CalloutBlock c => c.Kind switch
        {
            CalloutKind.Danger => "【注意】",
            CalloutKind.Warn => "【注意】",
            CalloutKind.Lead => "【要旨】",
            CalloutKind.One => "【ひとことで】",
            _ => "【補足】",
        },
        ParagraphBlock { IsSource: true } => "（出典）",
        _ => "（本文）",
    };

    /// <summary>1 行に収まるよう改行を空白へ置き換える。</summary>
    public static string Flatten(string s)
        => s.Replace("\r", "").Replace('\n', ' ').Trim();
}

/// <summary>表の中で配置が決まったセル。</summary>
public sealed record PlacedCell(TableCell Cell, int Row, int Column);

/// <summary>結合セルを解決して表を平らにする。</summary>
public static class TableFlattener
{
    /// <summary>rowspan／colspan を考慮して各セルの行・列位置を決める。</summary>
    public static (IReadOnlyList<PlacedCell> Cells, int ColumnCount) Layout(TableBlock table)
    {
        var occupied = new HashSet<(int Row, int Col)>();
        var placed = new List<PlacedCell>();
        var columnCount = 0;

        for (var r = 0; r < table.Rows.Count; r++)
        {
            var col = 0;
            foreach (var cell in table.Rows[r])
            {
                while (occupied.Contains((r, col)))
                {
                    col++;
                }

                placed.Add(new PlacedCell(cell, r, col));
                for (var dr = 0; dr < cell.RowSpan; dr++)
                {
                    for (var dc = 0; dc < cell.ColSpan; dc++)
                    {
                        occupied.Add((r + dr, col + dc));
                    }
                }

                col += cell.ColSpan;
                columnCount = Math.Max(columnCount, col);
            }

            // 行末が前行からの結合セルで埋まっている場合も列数に含める
            while (occupied.Contains((r, col)))
            {
                col++;
                columnCount = Math.Max(columnCount, col);
            }
        }

        return (placed, Math.Max(1, columnCount));
    }

    /// <summary>rowspan／colspan を展開し、各行が同じ列数になる文字列の表を返す。結合セルは左上以外を空欄にする。</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Flatten(TableBlock table)
    {
        var (cells, columnCount) = Layout(table);
        var grid = new List<string[]>();
        for (var r = 0; r < table.Rows.Count; r++)
        {
            var line = new string[columnCount];
            Array.Fill(line, "");
            grid.Add(line);
        }

        foreach (var p in cells)
        {
            if (p.Row < grid.Count && p.Column < columnCount)
            {
                grid[p.Row][p.Column] = TextUtil.ToPlainText(p.Cell.Runs);
            }
        }

        return grid;
    }

    /// <summary>結合を考慮した列数。</summary>
    public static int ColumnCount(TableBlock table) => Layout(table).ColumnCount;
}
