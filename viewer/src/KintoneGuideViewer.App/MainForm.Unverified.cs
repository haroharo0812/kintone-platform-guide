using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>未確認事項タブ。第 8 章の一覧と本文中の「未確認」バッジ。</summary>
internal sealed partial class MainForm
{
    private ComboBox _unvMode = null!;
    private ComboBox _unvAspect = null!;
    private TextBox _unvSearch = null!;
    private Label _unvCount = null!;
    private DataGridView _unvGrid = null!;
    private Panel _unvDetail = null!;

    private TabPage BuildUnverifiedTab()
    {
        var page = new TabPage("未確認事項") { BackColor = Color.White, Padding = new Padding(8) };

        _unvMode = UiHelper.CreateCombo(200, "第8章の一覧", "本文中の「未確認」", "すべて");
        _unvMode.SelectedIndexChanged += (_, _) =>
        {
            RefreshUnverifiedAspects();
            ApplyUnverifiedFilter();
        };
        _unvAspect = UiHelper.CreateCombo(150, "すべて");
        _unvAspect.SelectedIndexChanged += (_, _) => ApplyUnverifiedFilter();
        _unvSearch = new TextBox { Width = 280, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "キーワード（空白区切りで AND）" };
        _unvSearch.TextChanged += (_, _) => ApplyUnverifiedFilter();
        _unvCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Danger);

        var jump = UiHelper.CreateButton("本文へ移動", 100);
        jump.Click += (_, _) => JumpFromUnverified();
        var csv = UiHelper.CreateButton("CSV 出力", 100);
        csv.Click += (_, _) => UiHelper.ExportCsv(_unvGrid, "kintone_unverified.csv", this);

        var toolbar = UiHelper.CreateToolbar();
        toolbar.Controls.AddRange(
        [
            UiHelper.CreateLabel("表示", 9f), _unvMode,
            UiHelper.CreateLabel("　観点", 9f), _unvAspect,
            UiHelper.CreateLabel("　検索", 9f), _unvSearch,
            jump, csv, _unvCount,
        ]);

        _unvGrid = UiHelper.CreateGrid();
        _unvGrid.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "No.", Name = "no", Width = 48 },
            new DataGridViewTextBoxColumn { HeaderText = "観点／文書", Name = "aspect", Width = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "場所", Name = "place", Width = 300 },
            new DataGridViewTextBoxColumn { HeaderText = "未確認の内容", Name = "text", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
        ]);
        _unvGrid.SelectionChanged += (_, _) => ShowUnverifiedDetail();
        _unvGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                JumpFromUnverified();
            }
        };

        _unvDetail = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(8, 4, 8, 8) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_unvGrid);
        split.Panel2.Controls.Add(_unvDetail);

        var header = CreateHeader(
            "未確認事項",
            "公式一次情報で確認できなかった事項。本編 第8章の一覧（観点別）と、本文中で【未確認】バッジが付いた文を切り替えて表示します。ダブルクリックで本文へ移動します。",
            GuideColors.Danger);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.65);
        return page;
    }

    private void RefreshUnverified()
    {
        _unvMode.SelectedIndex = 0;
        RefreshUnverifiedAspects();
        ApplyUnverifiedFilter();
    }

    private void RefreshUnverifiedAspects()
    {
        if (_workspace is null)
        {
            return;
        }

        _unvAspect.Items.Clear();
        _unvAspect.Items.Add("すべて");
        foreach (var a in Workspace.Unverified.Where(u => u.Aspect.Length > 0).Select(u => u.Aspect).Distinct())
        {
            _unvAspect.Items.Add(a);
        }

        _unvAspect.SelectedIndex = 0;
        _unvAspect.Enabled = _unvMode.SelectedIndex != 1;
    }

    private void ApplyUnverifiedFilter()
    {
        if (_workspace is null)
        {
            return;
        }

        var mode = _unvMode.SelectedIndex;
        var aspect = _unvAspect.SelectedIndex <= 0 ? null : _unvAspect.SelectedItem?.ToString();
        var terms = SearchService.SplitTerms(_unvSearch.Text);

        var list = Workspace.Unverified
            .Where(u => mode == 2 || (mode == 0 ? u.Aspect.Length > 0 : u.Aspect.Length == 0))
            .Where(u => aspect is null || u.Aspect == aspect)
            .Where(u => SearchService.MatchesAll(u.SearchText, terms))
            .ToList();

        _unvGrid.SuspendLayout();
        _unvGrid.Rows.Clear();
        foreach (var u in list)
        {
            var place = u.Aspect.Length > 0 ? "第8章 未確認事項一覧" : (u.Heading.Length > 0 ? $"{u.ChapterTitle} ＞ {u.Heading}" : u.ChapterTitle);
            var index = _unvGrid.Rows.Add(u.No.ToString(), u.Aspect.Length > 0 ? u.Aspect : DocLabel(u.Document), place, u.Text);
            _unvGrid.Rows[index].Tag = u;
        }

        _unvGrid.ResumeLayout();
        _unvCount.Text = $"　{list.Count} 件";
        ShowUnverifiedDetail();
    }

    private void ShowUnverifiedDetail()
    {
        if (_unvGrid.CurrentRow?.Tag is not UnverifiedItem u)
        {
            _unvDetail.Controls.Clear();
            return;
        }

        var blocks = new List<Block>
        {
            new HeadingBlock(4, [new TextRun($"未確認 {u.No}"), new TextRun(" 未確認", Badge: BadgeKind.Unverified)]),
            new ParagraphBlock([new TextRun(u.Text)]),
            new ParagraphBlock([new TextRun("所在：", Bold: true), new TextRun($"{DocLabel(u.Document)}　{u.ChapterTitle}" + (u.Heading.Length > 0 ? $" ＞ {u.Heading}" : ""))]),
        };
        if (u.Aspect.Length > 0)
        {
            blocks.Add(new ParagraphBlock([new TextRun("観点：", Bold: true), new TextRun(u.Aspect)]));
        }

        GuideRenderer.Render(_unvDetail, blocks, Math.Max(360, _unvDetail.ClientSize.Width - 28));
    }

    private void JumpFromUnverified()
    {
        if (_unvGrid.CurrentRow?.Tag is UnverifiedItem u)
        {
            JumpToChapter(u.Document, u.ChapterId, u.Heading);
        }
    }

    /// <summary>横断検索から未確認行へジャンプする。</summary>
    private void JumpToUnverified(UnverifiedItem item)
    {
        _tabs.SelectedTab = _pageUnverified;
        _unvMode.SelectedIndex = 2;
        _unvSearch.Text = "";
        foreach (DataGridViewRow row in _unvGrid.Rows)
        {
            if (row.Tag is UnverifiedItem u && u.No == item.No)
            {
                UiHelper.SelectRow(_unvGrid, row);
                return;
            }
        }
    }
}
