using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>横断検索タブ。本文・アップデート・API・出典・未確認をまとめて探す。</summary>
internal sealed partial class MainForm
{
    private TextBox _searchQuery = null!;
    private CheckBox _searchText = null!;
    private CheckBox _searchUpdates = null!;
    private CheckBox _searchApis = null!;
    private CheckBox _searchSources = null!;
    private CheckBox _searchUnverified = null!;
    private Label _searchCount = null!;
    private DataGridView _searchGrid = null!;
    private Panel _searchDetail = null!;

    private TabPage BuildSearchTab()
    {
        var page = new TabPage("横断検索") { BackColor = Color.White, Padding = new Padding(8) };

        _searchQuery = new TextBox { Width = 360, Font = new Font(UiHelper.UiFont, 10f), PlaceholderText = "キーワード（空白区切りで AND 検索）", Margin = new Padding(3) };
        _searchQuery.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                RunSearch();
            }
        };

        var run = UiHelper.CreateButton("検索", 78);
        run.Click += (_, _) => RunSearch();

        _searchText = CreateScope("本文");
        _searchUpdates = CreateScope("アップデート");
        _searchApis = CreateScope("API");
        _searchSources = CreateScope("出典");
        _searchUnverified = CreateScope("未確認");
        _searchCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Heading);

        var jump = UiHelper.CreateButton("該当箇所へ移動", 130);
        jump.Click += (_, _) => JumpFromSearch();
        var csv = UiHelper.CreateButton("CSV 出力", 100);
        csv.Click += (_, _) => UiHelper.ExportCsv(_searchGrid, "kintone_search.csv", this);

        var toolbar = UiHelper.CreateToolbar(40);
        toolbar.Controls.AddRange(
        [
            _searchQuery, run,
            UiHelper.CreateLabel("　対象", 9f),
            _searchText, _searchUpdates, _searchApis, _searchSources, _searchUnverified,
            jump, csv, _searchCount,
        ]);

        _searchGrid = UiHelper.CreateGrid();
        _searchGrid.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "種別", Name = "kind", Width = 100 },
            new DataGridViewTextBoxColumn { HeaderText = "場所", Name = "place", Width = 320 },
            new DataGridViewTextBoxColumn { HeaderText = "見出し・項目", Name = "title", Width = 240 },
            new DataGridViewTextBoxColumn { HeaderText = "抜粋", Name = "snippet", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
        ]);
        _searchGrid.SelectionChanged += (_, _) => ShowSearchDetail();
        _searchGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                JumpFromSearch();
            }
        };

        _searchDetail = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(8, 4, 8, 8) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_searchGrid);
        split.Panel2.Controls.Add(_searchDetail);

        var header = CreateHeader(
            "横断検索",
            "本編・解説編の本文と表、アップデート履歴、API 一覧、出典、未確認事項をまとめて検索します。行をダブルクリックすると該当タブへ移動します。",
            GuideColors.Heading);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.6);
        page.Enter += (_, _) => BeginInvoke(() => _searchQuery.Focus());
        return page;
    }

    private CheckBox CreateScope(string text)
    {
        var box = new CheckBox { Text = text, Checked = true, AutoSize = true, Font = new Font(UiHelper.UiFont, 9f), Margin = new Padding(6, 8, 3, 3) };
        box.CheckedChanged += (_, _) => RunSearch();
        return box;
    }

    private void RefreshSearch()
    {
        _searchGrid.Rows.Clear();
        _searchDetail.Controls.Clear();
        _searchCount.Text = "";
        if (_searchQuery.Text.Trim().Length > 0)
        {
            RunSearch();
        }
    }

    private void RunSearch()
    {
        if (_workspace is null)
        {
            return;
        }

        var query = _searchQuery.Text.Trim();
        _searchGrid.SuspendLayout();
        _searchGrid.Rows.Clear();
        if (query.Length == 0)
        {
            _searchGrid.ResumeLayout();
            _searchCount.Text = "　キーワードを入力してください";
            _searchDetail.Controls.Clear();
            return;
        }

        var hits = SearchService.Search(
            Workspace,
            query,
            _searchText.Checked,
            _searchUpdates.Checked,
            _searchApis.Checked,
            _searchSources.Checked,
            _searchUnverified.Checked);

        foreach (var hit in hits)
        {
            var index = _searchGrid.Rows.Add(hit.KindLabel, UiHelper.Flatten(hit.Location), UiHelper.Flatten(hit.Title), UiHelper.Flatten(hit.Snippet));
            var row = _searchGrid.Rows[index];
            row.Tag = hit;
            row.Cells["kind"].Style.ForeColor = hit.Kind switch
            {
                HitKind.Text => GuideColors.ForDocument(hit.Document ?? DocumentKind.Main),
                HitKind.Update => Color.FromArgb(0x8A, 0x1C, 0x7C),
                HitKind.Api => GuideColors.Accent,
                HitKind.Source => GuideColors.Accent2,
                _ => GuideColors.Danger,
            };
        }

        _searchGrid.ResumeLayout();
        _searchCount.Text = $"　{hits.Count} 件";
        ShowSearchDetail();
    }

    private void ShowSearchDetail()
    {
        if (_searchGrid.CurrentRow?.Tag is not SearchHit hit)
        {
            _searchDetail.Controls.Clear();
            return;
        }

        var blocks = new List<Block>
        {
            new HeadingBlock(4, [new TextRun($"{hit.KindLabel}　{hit.Title}")]),
            new ParagraphBlock([new TextRun("所在：", Bold: true), new TextRun(hit.Location)]),
        };

        switch (hit.Kind)
        {
            case HitKind.Source when hit.Source is { } s:
                blocks.Add(new ParagraphBlock([new TextRun("URL：", Bold: true), new TextRun(s.Url, Href: s.Url)]));
                blocks.Add(new ListBlock(false, s.References.Select(r => new ListItem(0, [new TextRun($"{DocLabel(r.Document)}　{r.Location}")])).ToList()));
                break;
            case HitKind.Update when hit.Update is { } u:
                blocks.Add(new ParagraphBlock([new TextRun(u.Content)]));
                break;
            case HitKind.Api when hit.Api is { } a:
                blocks.Add(new ParagraphBlock([new TextRun("パス：", Bold: true), new TextRun($"{a.Method} {a.Path}".Trim(), Code: true)]));
                if (a.Note.Length > 0)
                {
                    blocks.Add(new ParagraphBlock([new TextRun(a.Note)]));
                }

                break;
            case HitKind.Unverified when hit.Unverified is { } u:
                blocks.Add(new ParagraphBlock([new TextRun(u.Text)]));
                break;
            default:
                blocks.Add(new ParagraphBlock([new TextRun("抜粋：", Bold: true), new TextRun(hit.Snippet)]));
                break;
        }

        GuideRenderer.Render(_searchDetail, blocks, Math.Max(360, _searchDetail.ClientSize.Width - 28));
    }

    private void JumpFromSearch()
    {
        if (_searchGrid.CurrentRow?.Tag is not SearchHit hit)
        {
            return;
        }

        switch (hit.Kind)
        {
            case HitKind.Text:
                JumpToChapter(hit.Document ?? DocumentKind.Main, hit.ChapterId, hit.Heading);
                break;
            case HitKind.Update when hit.Update is { } u:
                JumpToUpdate(u);
                break;
            case HitKind.Api when hit.Api is { } a:
                JumpToApi(a);
                break;
            case HitKind.Source when hit.Source is { } s:
                JumpToSource(s);
                break;
            case HitKind.Unverified when hit.Unverified is { } uv:
                JumpToUnverified(uv);
                break;
        }
    }
}
