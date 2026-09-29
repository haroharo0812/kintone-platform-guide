using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>表一覧タブ。両文書のすべての表を一覧にし、選んだ表をグリッドで見る。</summary>
internal sealed partial class MainForm
{
    private ComboBox _tblDoc = null!;
    private TextBox _tblSearch = null!;
    private Label _tblCount = null!;
    private DataGridView _tblIndex = null!;
    private DataGridView _tblContent = null!;
    private TextBox _tblContentFilter = null!;
    private Label _tblContentInfo = null!;
    private TableEntry? _tblCurrent;

    private TabPage BuildTablesTab()
    {
        var page = new TabPage("表一覧") { BackColor = Color.White, Padding = new Padding(8) };

        _tblDoc = UiHelper.CreateCombo(120, "すべて", "本編", "解説編");
        _tblDoc.SelectedIndexChanged += (_, _) => ApplyTableFilter();
        _tblSearch = new TextBox { Width = 300, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "章・節・表の中身（空白区切りで AND）" };
        _tblSearch.TextChanged += (_, _) => ApplyTableFilter();
        _tblCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Heading);

        var jump = UiHelper.CreateButton("本文へ移動", 100);
        jump.Click += (_, _) =>
        {
            if (_tblCurrent is { } t)
            {
                JumpToChapter(t.Document, t.ChapterId, t.Heading);
            }
        };
        var csv = UiHelper.CreateButton("表を CSV 出力", 120);
        csv.Click += (_, _) => UiHelper.ExportCsv(_tblContent, "kintone_table.csv", this);

        var toolbar = UiHelper.CreateToolbar();
        toolbar.Controls.AddRange(
        [
            UiHelper.CreateLabel("文書", 9f), _tblDoc,
            UiHelper.CreateLabel("　検索", 9f), _tblSearch,
            jump, csv, _tblCount,
        ]);

        _tblIndex = UiHelper.CreateGrid();
        _tblIndex.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "No.", Name = "no", Width = 48 },
            new DataGridViewTextBoxColumn { HeaderText = "文書", Name = "doc", Width = 60 },
            new DataGridViewTextBoxColumn { HeaderText = "章", Name = "chapter", Width = 230 },
            new DataGridViewTextBoxColumn { HeaderText = "節", Name = "heading", Width = 260 },
            new DataGridViewTextBoxColumn { HeaderText = "列", Name = "cols", Width = 40 },
            new DataGridViewTextBoxColumn { HeaderText = "行", Name = "rows", Width = 40 },
            new DataGridViewTextBoxColumn { HeaderText = "見出し行", Name = "header", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
        ]);
        _tblIndex.SelectionChanged += (_, _) => ShowTableContent();
        _tblIndex.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _tblIndex.Rows[e.RowIndex].Tag is TableEntry t)
            {
                JumpToChapter(t.Document, t.ChapterId, t.Heading);
            }
        };

        _tblContentFilter = new TextBox { Width = 260, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "この表の行を絞り込む" };
        _tblContentFilter.TextChanged += (_, _) => ShowTableContent();
        _tblContentInfo = UiHelper.CreateLabel("", 9f, true, GuideColors.Accent);
        var contentBar = UiHelper.CreateToolbar(34);
        contentBar.Controls.AddRange([UiHelper.CreateLabel("行の絞り込み", 9f), _tblContentFilter, _tblContentInfo]);

        _tblContent = UiHelper.CreateGrid();
        _tblContent.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _tblContent.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _tblContent.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
        _tblContent.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

        var lower = new Panel { Dock = DockStyle.Fill };
        lower.Controls.AddRange([_tblContent, contentBar]);

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_tblIndex);
        split.Panel2.Controls.Add(lower);

        var header = CreateHeader(
            "表一覧",
            "本編・解説編に含まれる表をすべて列挙します。上で表を選ぶと下にその内容を表示し、行の絞り込みと CSV 出力ができます。ダブルクリックで本文へ移動します。",
            GuideColors.Heading);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.42);
        return page;
    }

    private void RefreshTables()
    {
        _tblDoc.SelectedIndex = 0;
        ApplyTableFilter();
    }

    private void ApplyTableFilter()
    {
        if (_workspace is null)
        {
            return;
        }

        DocumentKind? doc = _tblDoc.SelectedIndex switch { 1 => DocumentKind.Main, 2 => DocumentKind.Highlights, _ => null };
        var terms = SearchService.SplitTerms(_tblSearch.Text);
        var list = Workspace.Tables
            .Where(t => doc is null || t.Document == doc)
            .Where(t => SearchService.MatchesAll(t.SearchText, terms))
            .ToList();

        _tblIndex.SuspendLayout();
        _tblIndex.Rows.Clear();
        foreach (var t in list)
        {
            var index = _tblIndex.Rows.Add(t.No.ToString(), DocLabel(t.Document), t.ChapterTitle, t.Heading, t.ColumnCount.ToString(), t.DataRowCount.ToString(), t.HeaderText);
            _tblIndex.Rows[index].Tag = t;
        }

        _tblIndex.ResumeLayout();
        _tblCount.Text = $"　{list.Count} / {Workspace.Tables.Count} 表";
        ShowTableContent();
    }

    private void ShowTableContent()
    {
        if (_tblIndex.CurrentRow?.Tag is not TableEntry t)
        {
            _tblCurrent = null;
            _tblContent.Columns.Clear();
            _tblContentInfo.Text = "";
            return;
        }

        var changed = !ReferenceEquals(_tblCurrent, t);
        _tblCurrent = t;
        var flat = t.Table.Flatten();
        var header = flat[0];
        var terms = SearchService.SplitTerms(_tblContentFilter.Text);

        _tblContent.SuspendLayout();
        if (changed || _tblContent.Columns.Count != header.Count)
        {
            _tblContent.Columns.Clear();
            for (var i = 0; i < header.Count; i++)
            {
                _tblContent.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = header[i].Length > 0 ? header[i] : $"列{i + 1}",
                    Name = $"c{i}",
                    Width = Math.Max(90, Math.Min(420, 1100 / Math.Max(1, header.Count))),
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                });
            }

            _tblContent.Columns[^1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _tblContent.Columns[^1].MinimumWidth = 160;
        }
        else
        {
            _tblContent.Rows.Clear();
        }

        var shown = 0;
        foreach (var row in flat.Skip(1))
        {
            if (!SearchService.MatchesAll(string.Join(" ", row), terms))
            {
                continue;
            }

            _tblContent.Rows.Add(row.Select(c => (object)c).ToArray());
            shown++;
        }

        _tblContent.ResumeLayout();
        _tblContentInfo.Text = $"　{DocLabel(t.Document)}　{t.ChapterTitle} ＞ {t.Heading}　（{shown} / {t.DataRowCount} 行）";
    }
}
