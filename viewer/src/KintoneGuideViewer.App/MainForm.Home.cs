using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>ホームタブ。件数の集計・ファイル一覧・4観点の要旨。</summary>
internal sealed partial class MainForm
{
    private FlowLayoutPanel _homeCards = null!;
    private DataGridView _homeFiles = null!;
    private Panel _homeSummary = null!;
    private Label _homeTitle = null!;

    private TabPage BuildHomeTab()
    {
        var page = new TabPage("ホーム") { BackColor = Color.White, Padding = new Padding(8) };

        _homeTitle = new Label
        {
            Dock = DockStyle.Top,
            Height = 56,
            Font = new Font(UiHelper.UiFont, 13f, FontStyle.Bold),
            ForeColor = GuideColors.Heading,
            Padding = new Padding(10, 10, 0, 0),
            Text = "",
        };

        _homeCards = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 96,
            Padding = new Padding(6, 4, 6, 4),
            WrapContents = false,
            BackColor = Color.White,
        };

        _homeFiles = UiHelper.CreateGrid();
        _homeFiles.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "文書", Name = "kind", Width = 80 },
            new DataGridViewTextBoxColumn { HeaderText = "タイトル", Name = "title", Width = 520 },
            new DataGridViewTextBoxColumn { HeaderText = "章数", Name = "chapters", Width = 60 },
            new DataGridViewTextBoxColumn { HeaderText = "ファイル", Name = "path", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
        ]);
        _homeFiles.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _homeFiles.Rows[e.RowIndex].Tag is GuideDocument d)
            {
                UiHelper.OpenExternal(d.FilePath, this);
            }
        };

        var filesPanel = new Panel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(6, 0, 6, 4) };
        filesPanel.Controls.Add(_homeFiles);

        _homeSummary = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(10, 4, 10, 10) };

        var header = CreateHeader(
            "ホーム",
            "読み込んだ調査報告書の全体像。ファイルの行をダブルクリックすると既定のブラウザーで HTML を開きます。下段は本編 第1章「エグゼクティブサマリー」です。",
            GuideColors.Accent);

        page.Controls.AddRange([_homeSummary, filesPanel, _homeCards, _homeTitle, header]);
        return page;
    }

    private void RefreshHome()
    {
        var ws = Workspace;
        _homeTitle.Text = ws.Main.Title;

        _homeCards.Controls.Clear();
        var baseline = ws.BaselineDate is { } d ? d.ToString("yyyy-MM-dd") : "—";
        AddCard("調査基準日", baseline, GuideColors.Accent);
        AddCard("章", ws.Documents.Sum(x => x.Chapters.Count).ToString(), GuideColors.Heading);
        AddCard("節（h3）", ws.Documents.Sum(x => x.Chapters.Sum(c => c.Headings.Count)).ToString(), GuideColors.Heading);
        AddCard("表", ws.Tables.Count.ToString(), GuideColors.Heading);
        AddCard("API 一覧", ws.Apis.Count.ToString(), GuideColors.Accent2);
        AddCard("アップデート", ws.Updates.Count.ToString(), GuideColors.Accent2);
        AddCard("出典 URL", ws.Sources.Count.ToString(), GuideColors.Accent);
        AddCard("未確認事項", ws.Unverified.Count.ToString(), GuideColors.Danger);

        _homeFiles.Rows.Clear();
        foreach (var doc in ws.Documents)
        {
            var index = _homeFiles.Rows.Add(doc.KindLabel, doc.Title, doc.Chapters.Count.ToString(), doc.FilePath);
            _homeFiles.Rows[index].Tag = doc;
        }

        var summary = ws.Main.Chapters.FirstOrDefault(c => c.Id == "ch1") ?? ws.Main.Chapters.FirstOrDefault();
        if (summary is not null)
        {
            var blocks = new List<Block> { new HeadingBlock(3, [new TextRun(summary.Title)]) };
            blocks.AddRange(summary.Blocks);
            GuideRenderer.Render(_homeSummary, blocks, Math.Max(400, _homeSummary.ClientSize.Width - 30));
        }

        void AddCard(string title, string value, Color color)
        {
            var card = new Panel
            {
                Width = 150,
                Height = 78,
                BackColor = Color.FromArgb(0xF6, 0xF8, 0xFB),
                Margin = new Padding(4),
                Padding = new Padding(10, 6, 6, 4),
            };
            var bar = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = color };
            var t = new Label { Text = title, Dock = DockStyle.Top, Height = 22, Font = new Font(UiHelper.UiFont, 8.5f), ForeColor = GuideColors.SubText };
            var v = new Label { Text = value, Dock = DockStyle.Fill, Font = new Font(UiHelper.UiFont, 16f, FontStyle.Bold), ForeColor = color, TextAlign = ContentAlignment.MiddleLeft };
            card.Controls.AddRange([v, t, bar]);
            _homeCards.Controls.Add(card);
        }
    }
}
