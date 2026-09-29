using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>アップデート履歴タブ。月次アップデート・JavaScript API・REST API の追加履歴。</summary>
internal sealed partial class MainForm
{
    private ComboBox _updKind = null!;
    private ComboBox _updYear = null!;
    private TextBox _updSearch = null!;
    private Label _updCount = null!;
    private DataGridView _updGrid = null!;
    private Panel _updDetail = null!;

    private TabPage BuildUpdatesTab()
    {
        var page = new TabPage("アップデート履歴") { BackColor = Color.White, Padding = new Padding(8) };

        _updKind = UiHelper.CreateCombo(160, "すべて", "主なアップデート", "JavaScript API", "REST API");
        _updKind.SelectedIndexChanged += (_, _) => ApplyUpdateFilter();
        _updYear = UiHelper.CreateCombo(90, "すべて");
        _updYear.SelectedIndexChanged += (_, _) => ApplyUpdateFilter();
        _updSearch = new TextBox { Width = 300, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "キーワード（空白区切りで AND）" };
        _updSearch.TextChanged += (_, _) => ApplyUpdateFilter();
        _updCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Heading);

        var csv = UiHelper.CreateButton("CSV 出力", 100);
        csv.Click += (_, _) => UiHelper.ExportCsv(_updGrid, "kintone_updates.csv", this);

        var toolbar = UiHelper.CreateToolbar();
        toolbar.Controls.AddRange(
        [
            UiHelper.CreateLabel("種別", 9f), _updKind,
            UiHelper.CreateLabel("　年", 9f), _updYear,
            UiHelper.CreateLabel("　検索", 9f), _updSearch,
            csv, _updCount,
        ]);

        _updGrid = UiHelper.CreateGrid();
        _updGrid.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "適用日", Name = "date", Width = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "種別", Name = "kind", Width = 120 },
            new DataGridViewTextBoxColumn { HeaderText = "内容", Name = "content", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "対象", Name = "target", Width = 200 },
        ]);
        _updGrid.SelectionChanged += (_, _) => ShowUpdateDetail();

        _updDetail = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(8, 4, 8, 8) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_updGrid);
        split.Panel2.Controls.Add(_updDetail);

        var header = CreateHeader(
            "アップデート履歴",
            "本編 2-6「月次アップデート全量」、3-2(d)「JavaScript API の追加」、4-8「REST API のアップデート履歴」を 1 つの一覧にしています。行を選ぶと全文を表示します。",
            GuideColors.Accent2);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.62);
        return page;
    }

    private void RefreshUpdates()
    {
        var years = Workspace.Updates.Select(u => u.Year).Where(y => y > 0).Distinct().OrderByDescending(y => y).ToList();
        _updYear.Items.Clear();
        _updYear.Items.Add("すべて");
        foreach (var y in years)
        {
            _updYear.Items.Add(y.ToString());
        }

        _updYear.SelectedIndex = 0;
        ApplyUpdateFilter();
    }

    private void ApplyUpdateFilter()
    {
        if (_workspace is null)
        {
            return;
        }

        var kind = _updKind.SelectedIndex <= 0 ? null : _updKind.SelectedItem?.ToString();
        var year = _updYear.SelectedIndex <= 0 ? 0 : int.Parse(_updYear.SelectedItem!.ToString()!);
        var terms = SearchService.SplitTerms(_updSearch.Text);

        var list = Workspace.Updates
            .Where(u => kind is null || u.Kind == kind)
            .Where(u => year == 0 || u.Year == year)
            .Where(u => SearchService.MatchesAll(u.SearchText, terms))
            .OrderByDescending(u => u.Date ?? DateOnly.MinValue)
            .ThenBy(u => u.Kind)
            .ToList();

        _updGrid.SuspendLayout();
        _updGrid.Rows.Clear();
        foreach (var u in list)
        {
            var index = _updGrid.Rows.Add(u.DateText, u.Kind, u.Content, u.Target);
            var row = _updGrid.Rows[index];
            row.Tag = u;
            row.Cells["kind"].Style.ForeColor = u.Kind switch
            {
                "主なアップデート" => GuideColors.Accent,
                "REST API" => GuideColors.Accent2,
                _ => Color.FromArgb(0x8A, 0x1C, 0x7C),
            };
        }

        _updGrid.ResumeLayout();
        _updCount.Text = $"　{list.Count} / {Workspace.Updates.Count} 件";
        ShowUpdateDetail();
    }

    private void ShowUpdateDetail()
    {
        if (_updGrid.CurrentRow?.Tag is not UpdateEntry u)
        {
            _updDetail.Controls.Clear();
            return;
        }

        var blocks = new List<Block>
        {
            new HeadingBlock(4, [new TextRun($"{u.DateText}　{u.Kind}")]),
        };
        foreach (var part in u.Content.Split('／', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            blocks.Add(new ListBlock(false, [new ListItem(0, [new TextRun(part)])]));
        }

        if (u.Target.Length > 0)
        {
            blocks.Add(new ParagraphBlock([new TextRun("対象：", Bold: true), new TextRun(u.Target)]));
        }

        GuideRenderer.Render(_updDetail, blocks, Math.Max(360, _updDetail.ClientSize.Width - 28));
    }

    /// <summary>横断検索からアップデート行へジャンプする。</summary>
    private void JumpToUpdate(UpdateEntry entry)
    {
        _tabs.SelectedTab = _pageUpdates;
        _updKind.SelectedIndex = 0;
        _updYear.SelectedIndex = 0;
        _updSearch.Text = "";
        foreach (DataGridViewRow row in _updGrid.Rows)
        {
            if (ReferenceEquals(row.Tag, entry))
            {
                UiHelper.SelectRow(_updGrid, row);
                return;
            }
        }
    }
}
