using System.Drawing;
using System.Net;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>出典タブ。本文中の外部リンクを URL ごとに一覧にする。</summary>
internal sealed partial class MainForm
{
    private static readonly HttpClient HttpClient = CreateHttpClient();

    private ComboBox _srcCategory = null!;
    private TextBox _srcSearch = null!;
    private Label _srcCount = null!;
    private Button _srcCheckButton = null!;
    private DataGridView _srcGrid = null!;
    private Panel _srcDetail = null!;
    private CancellationTokenSource? _srcCheckCts;

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = true, AutomaticDecompression = DecompressionMethods.All };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) KintoneGuideViewer/1.0");
        return client;
    }

    private TabPage BuildSourcesTab()
    {
        var page = new TabPage("出典") { BackColor = Color.White, Padding = new Padding(8) };

        _srcCategory = UiHelper.CreateCombo(200, "すべて");
        _srcCategory.SelectedIndexChanged += (_, _) => ApplySourceFilter();
        _srcSearch = new TextBox { Width = 300, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "タイトル・URL・参照箇所（空白区切りで AND）" };
        _srcSearch.TextChanged += (_, _) => ApplySourceFilter();
        _srcCount = UiHelper.CreateLabel("", 9f, true, GuideColors.Heading);

        var open = UiHelper.CreateButton("URL を開く", 100);
        open.Click += (_, _) =>
        {
            if (_srcGrid.CurrentRow?.Tag is SourceLink s)
            {
                UiHelper.OpenExternal(s.Url, this);
            }
        };
        _srcCheckButton = UiHelper.CreateButton("URL 疎通確認", 120);
        _srcCheckButton.Click += async (_, _) => await CheckSourceUrlsAsync();
        var csv = UiHelper.CreateButton("CSV 出力", 100);
        csv.Click += (_, _) => UiHelper.ExportCsv(_srcGrid, "kintone_sources.csv", this);

        var toolbar = UiHelper.CreateToolbar();
        toolbar.Controls.AddRange(
        [
            UiHelper.CreateLabel("区分", 9f), _srcCategory,
            UiHelper.CreateLabel("　検索", 9f), _srcSearch,
            open, _srcCheckButton, csv, _srcCount,
        ]);

        _srcGrid = UiHelper.CreateGrid();
        _srcGrid.Columns.AddRange(
        [
            new DataGridViewTextBoxColumn { HeaderText = "No.", Name = "no", Width = 48 },
            new DataGridViewTextBoxColumn { HeaderText = "区分", Name = "cat", Width = 150 },
            new DataGridViewTextBoxColumn { HeaderText = "リンク文字列", Name = "title", Width = 280 },
            new DataGridViewTextBoxColumn { HeaderText = "URL", Name = "url", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "参照箇所", Name = "refs", Width = 60 },
            new DataGridViewTextBoxColumn { HeaderText = "状態", Name = "state", Width = 90 },
        ]);
        _srcGrid.SelectionChanged += (_, _) => ShowSourceDetail();
        _srcGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _srcGrid.Rows[e.RowIndex].Tag is SourceLink s)
            {
                UiHelper.OpenExternal(s.Url, this);
            }
        };

        _srcDetail = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(8, 4, 8, 8) };

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
        split.Panel1.Controls.Add(_srcGrid);
        split.Panel2.Controls.Add(_srcDetail);

        var header = CreateHeader(
            "出典",
            "本文が引用している外部リンクを URL ごとに 1 件にまとめています。行をダブルクリックすると既定のブラウザーで開きます。［URL 疎通確認］で到達可否をまとめて確認できます（インターネットへ接続します）。",
            GuideColors.Accent2);

        page.Controls.AddRange([split, toolbar, header]);
        UiHelper.ApplySplitRatio(split, 0.6);
        return page;
    }

    private void RefreshSources()
    {
        _srcCategory.Items.Clear();
        _srcCategory.Items.Add("すべて");
        foreach (var c in Workspace.Sources.Select(s => s.Category).Distinct())
        {
            _srcCategory.Items.Add(c);
        }

        _srcCategory.SelectedIndex = 0;
        ApplySourceFilter();
    }

    private void ApplySourceFilter()
    {
        if (_workspace is null)
        {
            return;
        }

        var category = _srcCategory.SelectedIndex <= 0 ? null : _srcCategory.SelectedItem?.ToString();
        var terms = SearchService.SplitTerms(_srcSearch.Text);
        var list = Workspace.Sources
            .Where(s => category is null || s.Category == category)
            .Where(s => SearchService.MatchesAll(s.SearchText, terms))
            .ToList();

        _srcGrid.SuspendLayout();
        _srcGrid.Rows.Clear();
        foreach (var s in list)
        {
            var index = _srcGrid.Rows.Add(s.No.ToString(), s.Category, s.Title, s.Url, s.References.Count.ToString(), "");
            _srcGrid.Rows[index].Tag = s;
        }

        _srcGrid.ResumeLayout();
        _srcCount.Text = $"　{list.Count} / {Workspace.Sources.Count} 件";
        ShowSourceDetail();
    }

    private void ShowSourceDetail()
    {
        if (_srcGrid.CurrentRow?.Tag is not SourceLink s)
        {
            _srcDetail.Controls.Clear();
            return;
        }

        var blocks = new List<Block>
        {
            new HeadingBlock(4, [new TextRun($"出典 {s.No}　{s.Title}")]),
            new ParagraphBlock([new TextRun("URL：", Bold: true), new TextRun(s.Url, Href: s.Url)]),
            new ParagraphBlock([new TextRun("区分：", Bold: true), new TextRun(s.Category), new TextRun("　ドメイン：", Bold: true), new TextRun(s.Host)]),
            new ParagraphBlock([new TextRun("参照している箇所：", Bold: true)]),
            new ListBlock(false, s.References.Select(r => new ListItem(0, [new TextRun($"{DocLabel(r.Document)}　{r.Location}")])).ToList()),
        };

        GuideRenderer.Render(_srcDetail, blocks, Math.Max(360, _srcDetail.ClientSize.Width - 28));
    }

    private async Task CheckSourceUrlsAsync()
    {
        if (_srcCheckCts is not null)
        {
            await _srcCheckCts.CancelAsync();
            return;
        }

        var rows = _srcGrid.Rows.Cast<DataGridViewRow>().Where(r => r.Tag is SourceLink).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        var confirm = MessageBox.Show(
            this,
            $"表示中の {rows.Count} 件の URL に接続して到達可否を確認します。" + Environment.NewLine + "インターネットへ接続します。よろしいですか。",
            "URL 疎通確認",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.OK)
        {
            return;
        }

        _srcCheckCts = new CancellationTokenSource();
        _srcCheckButton.Text = "中止";
        var done = 0;

        try
        {
            using var gate = new SemaphoreSlim(4);
            var tasks = rows.Select(async row =>
            {
                var item = (SourceLink)row.Tag!;
                await gate.WaitAsync(_srcCheckCts.Token);
                try
                {
                    var result = await ProbeAsync(item.Url, _srcCheckCts.Token);
                    row.Cells["state"].Value = result.Text;
                    row.Cells["state"].Style.ForeColor = result.Ok ? Color.FromArgb(0x0F, 0x6B, 0x4D) : GuideColors.Danger;
                }
                finally
                {
                    gate.Release();
                    done++;
                    _statusCounts.Text = $"URL 疎通確認 {done} / {rows.Count}";
                }
            });

            await Task.WhenAll(tasks);
            var ng = rows.Count(r => r.Cells["state"].Value is string v && !v.StartsWith("200", StringComparison.Ordinal));
            MessageBox.Show(this, $"確認しました。{Environment.NewLine}到達 {rows.Count - ng} 件 ／ 要確認 {ng} 件", "URL 疎通確認", MessageBoxButtons.OK, ng == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (OperationCanceledException)
        {
            _statusCounts.Text = "URL 疎通確認を中止しました";
        }
        finally
        {
            _srcCheckCts.Dispose();
            _srcCheckCts = null;
            _srcCheckButton.Text = "URL 疎通確認";
        }
    }

    private static async Task<(bool Ok, string Text)> ProbeAsync(string url, CancellationToken token)
    {
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await HttpClient.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.IsSuccessStatusCode)
            {
                return (true, $"{(int)response.StatusCode} OK");
            }

            using var get = new HttpRequestMessage(HttpMethod.Get, url);
            using var response2 = await HttpClient.SendAsync(get, HttpCompletionOption.ResponseHeadersRead, token);
            return (response2.IsSuccessStatusCode, $"{(int)response2.StatusCode} {(response2.IsSuccessStatusCode ? "OK" : response2.ReasonPhrase)}");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return (false, "タイムアウト");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (false, ex.GetType().Name);
        }
    }

    /// <summary>横断検索から出典行へジャンプする。</summary>
    private void JumpToSource(SourceLink item)
    {
        _tabs.SelectedTab = _pageSources;
        _srcSearch.Text = "";
        _srcCategory.SelectedIndex = 0;
        foreach (DataGridViewRow row in _srcGrid.Rows)
        {
            if (row.Tag is SourceLink s && s.No == item.No)
            {
                UiHelper.SelectRow(_srcGrid, row);
                return;
            }
        }
    }
}
