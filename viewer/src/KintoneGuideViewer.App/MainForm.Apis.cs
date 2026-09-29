using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>API 一覧タブ。REST API・User API・JavaScript イベント／API・MCP ツール。</summary>
internal sealed partial class MainForm
{
    private ComboBox _apiKind = null!;
    private ComboBox _apiGroup = null!;
    private TextBox _apiSearch = null!;
    private Label _apiCount = null!;
    private DataGridView _apiGrid = null!;
    private Panel _apiDetail = null!;

    private TabPage BuildApisTab()
    {
        var page = new TabPage("API 一覧") { BackColor = Color.White, Padding = new Padding(8) };

        _apiKind = UiHelper.CreateCombo(170, "すべて");
        _apiKind.SelectedIndexChanged += (_, _) =>
        {
            RefreshApiGroups();
            ApplyApiFilter();
        };
        _apiGroup = UiHelper.CreateCombo(220, "すべて");
        _apiGroup.SelectedIndexChanged += (_, _) => ApplyApiFilter();
        _apiSearch = new TextBox { Width = 280, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "名称・パス・備考（空白区切りで AND）" };
        _apiSearch.TextChanged += (_, _) => ApplyApiFilter();
        _apiCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Heading);

        var csv = UiHelper.CreateButton("CSV 出力", 100);
        csv.Click += (_, _) => UiHelper.ExportCsv(_apiGrid, "kintone_apis.csv", this);

        var toolbar = UiHelper.CreateToolbar();
        toolbar.Controls.AddRange(
        [
            UiHelper.CreateLabel("種別", 9f), _apiKind,
            UiHelper.CreateLabel("　分類", 9f), _apiGroup,
            UiHelper.CreateLabel("　検索", 9f), _apiSearch,
            csv, _apiCount,
        ]);

        _apiGrid = UiHelper.CreateGrid();
        _apiGrid.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "種別", Name = "kind", Width = 120 },
            new DataGridViewTextBoxColumn { HeaderText = "分類", Name = "group", Width = 150 },
            new DataGridViewTextBoxColumn { HeaderText = "名称", Name = "name", Width = 220 },
            new DataGridViewTextBoxColumn { HeaderText = "Method", Name = "method", Width = 90 },
            new DataGridViewTextBoxColumn { HeaderText = "パス・API", Name = "path", Width = 300 },
            new DataGridViewTextBoxColumn { HeaderText = "認証", Name = "auth", Width = 90 },
            new DataGridViewTextBoxColumn { HeaderText = "権限・制限・備考", Name = "note", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
        ]);
        _apiGrid.SelectionChanged += (_, _) => ShowApiDetail();

        _apiDetail = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(8, 4, 8, 8) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_apiGrid);
        split.Panel2.Controls.Add(_apiDetail);

        var header = CreateHeader(
            "API 一覧",
            "本編 4-3「REST API 全一覧」、4-4「User API」、3-2「JavaScript イベント／API」、6-5「MCP ツール」の表を 1 つの一覧にしています。",
            GuideColors.Accent);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.66);
        return page;
    }

    private void RefreshApis()
    {
        _apiKind.Items.Clear();
        _apiKind.Items.Add("すべて");
        foreach (var k in Workspace.Apis.Select(a => a.Kind).Distinct())
        {
            _apiKind.Items.Add(k);
        }

        _apiKind.SelectedIndex = 0;
        RefreshApiGroups();
        ApplyApiFilter();
    }

    private void RefreshApiGroups()
    {
        if (_workspace is null)
        {
            return;
        }

        var kind = _apiKind.SelectedIndex <= 0 ? null : _apiKind.SelectedItem?.ToString();
        _apiGroup.Items.Clear();
        _apiGroup.Items.Add("すべて");
        foreach (var g in Workspace.Apis.Where(a => kind is null || a.Kind == kind).Select(a => a.Group).Distinct())
        {
            _apiGroup.Items.Add(g);
        }

        _apiGroup.SelectedIndex = 0;
    }

    private void ApplyApiFilter()
    {
        if (_workspace is null)
        {
            return;
        }

        var kind = _apiKind.SelectedIndex <= 0 ? null : _apiKind.SelectedItem?.ToString();
        var group = _apiGroup.SelectedIndex <= 0 ? null : _apiGroup.SelectedItem?.ToString();
        var terms = SearchService.SplitTerms(_apiSearch.Text);

        var list = Workspace.Apis
            .Where(a => kind is null || a.Kind == kind)
            .Where(a => group is null || a.Group == group)
            .Where(a => SearchService.MatchesAll(a.SearchText, terms))
            .ToList();

        _apiGrid.SuspendLayout();
        _apiGrid.Rows.Clear();
        foreach (var a in list)
        {
            var index = _apiGrid.Rows.Add(a.Kind, a.Group, a.Name, a.Method, a.Path, a.Auth, a.Note);
            var row = _apiGrid.Rows[index];
            row.Tag = a;
            row.Cells["kind"].Style.ForeColor = a.Kind switch
            {
                "REST API" => GuideColors.Accent,
                "User API" => GuideColors.Accent2,
                "MCP ツール" => Color.FromArgb(0x8A, 0x1C, 0x7C),
                _ => GuideColors.Heading,
            };
        }

        _apiGrid.ResumeLayout();
        _apiCount.Text = $"　{list.Count} / {Workspace.Apis.Count} 件";
        ShowApiDetail();
    }

    private void ShowApiDetail()
    {
        if (_apiGrid.CurrentRow?.Tag is not ApiEntry a)
        {
            _apiDetail.Controls.Clear();
            return;
        }

        var blocks = new List<Block>
        {
            new HeadingBlock(4, [new TextRun($"{a.Kind}　{a.Group}　—　{a.Name}")]),
        };
        if (a.Method.Length > 0 || a.Path.Length > 0)
        {
            blocks.Add(new ParagraphBlock([new TextRun("パス：", Bold: true), new TextRun($"{a.Method} {a.Path}".Trim(), Code: true)]));
        }

        if (a.Auth.Length > 0)
        {
            blocks.Add(new ParagraphBlock([new TextRun("認証：", Bold: true), new TextRun(a.Auth)]));
        }

        if (a.Note.Length > 0)
        {
            foreach (var part in a.Note.Split('　', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                blocks.Add(new ListBlock(false, [new ListItem(0, [new TextRun(part)])]));
            }
        }

        GuideRenderer.Render(_apiDetail, blocks, Math.Max(360, _apiDetail.ClientSize.Width - 28));
    }

    /// <summary>横断検索から API 行へジャンプする。</summary>
    private void JumpToApi(ApiEntry entry)
    {
        _tabs.SelectedTab = _pageApis;
        _apiKind.SelectedIndex = 0;
        _apiSearch.Text = "";
        foreach (DataGridViewRow row in _apiGrid.Rows)
        {
            if (ReferenceEquals(row.Tag, entry))
            {
                UiHelper.SelectRow(_apiGrid, row);
                return;
            }
        }
    }
}
