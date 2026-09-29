using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>kintone 調査結果ビューアーのメイン画面。</summary>
internal sealed partial class MainForm : Form
{
    private const string AppTitle = "kintone 調査結果ビューアー";

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly string? _initialFolder;

    private GuideWorkspace? _workspace;

    private TabControl _tabs = null!;
    private ToolStripStatusLabel _statusFolder = null!;
    private ToolStripStatusLabel _statusCounts = null!;

    private TabPage _pageHome = null!;
    private TabPage _pageMain = null!;
    private TabPage _pageHighlights = null!;
    private TabPage _pageUpdates = null!;
    private TabPage _pageApis = null!;
    private TabPage _pageTables = null!;
    private TabPage _pageSources = null!;
    private TabPage _pageUnverified = null!;
    private TabPage _pageSearch = null!;

    /// <summary>画面を生成する。</summary>
    /// <param name="initialFolder">起動引数で指定された成果物フォルダー。</param>
    public MainForm(string? initialFolder)
    {
        _initialFolder = initialFolder;
        BuildUi();
        Load += (_, _) => InitialLoad();
    }

    /// <summary>読み込み済みの調査結果。未読み込みの場合は例外。</summary>
    private GuideWorkspace Workspace => _workspace ?? throw new InvalidOperationException("調査結果が読み込まれていません。");

    private void BuildUi()
    {
        Text = AppTitle;
        Icon = LoadAppIcon() ?? Icon;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1360, 900);
        MinimumSize = new Size(1060, 700);
        Font = new Font(UiHelper.UiFont, 9f);
        BackColor = Color.White;

        _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6), Font = new Font(UiHelper.UiFont, 9.75f) };

        _pageHome = BuildHomeTab();
        _pageMain = BuildGuideTab(DocumentKind.Main, out _mainView);
        _pageHighlights = BuildGuideTab(DocumentKind.Highlights, out _highlightsView);
        _pageUpdates = BuildUpdatesTab();
        _pageApis = BuildApisTab();
        _pageTables = BuildTablesTab();
        _pageSources = BuildSourcesTab();
        _pageUnverified = BuildUnverifiedTab();
        _pageSearch = BuildSearchTab();

        _tabs.TabPages.AddRange([_pageHome, _pageMain, _pageHighlights, _pageUpdates, _pageApis, _pageTables, _pageSources, _pageUnverified, _pageSearch]);

        var status = new StatusStrip { SizingGrip = false, Font = new Font(UiHelper.UiFont, 9f) };
        _statusFolder = new ToolStripStatusLabel("未読み込み") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        _statusCounts = new ToolStripStatusLabel("");
        status.Items.AddRange([_statusFolder, _statusCounts]);

        var menu = BuildMenu();

        // Dock=Fill のコントロールを先に追加しないと Top/Bottom に隠れる
        Controls.AddRange([_tabs, status, menu]);
        MainMenuStrip = menu;
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { Font = new Font(UiHelper.UiFont, 9f) };

        var file = new ToolStripMenuItem("ファイル(&F)");
        file.DropDownItems.AddRange(
        [
            new ToolStripMenuItem("成果物フォルダーを開く(&O)...", null, (_, _) => ChooseFolder()) { ShortcutKeys = Keys.Control | Keys.O },
            new ToolStripMenuItem("再読み込み(&R)", null, (_, _) => ReloadCurrent()) { ShortcutKeys = Keys.F5 },
            new ToolStripMenuItem("本編をブラウザーで開く(&B)", null, (_, _) => OpenDocument(DocumentKind.Main)),
            new ToolStripMenuItem("解説編をブラウザーで開く(&H)", null, (_, _) => OpenDocument(DocumentKind.Highlights)),
            new ToolStripMenuItem("成果物フォルダーをエクスプローラーで開く(&E)", null, (_, _) =>
            {
                if (_workspace is not null)
                {
                    UiHelper.OpenExternal(_workspace.RootPath, this);
                }
            }),
            new ToolStripSeparator(),
            new ToolStripMenuItem("終了(&X)", null, (_, _) => Close()),
        ]);

        var view = new ToolStripMenuItem("表示(&V)");
        var names = TabNames;
        for (var i = 0; i < names.Length; i++)
        {
            var index = i;
            view.DropDownItems.Add(new ToolStripMenuItem(names[i], null, (_, _) => _tabs.SelectedIndex = index)
            {
                ShortcutKeys = Keys.Control | (Keys)((int)Keys.D1 + i),
            });
        }

        var help = new ToolStripMenuItem("ヘルプ(&H)");
        help.DropDownItems.Add(new ToolStripMenuItem("バージョン情報(&A)", null, (_, _) => ShowAbout()));

        menu.Items.AddRange([file, view, help]);
        return menu;
    }

    /// <summary>タブ名（Ctrl+1〜9 の順）。</summary>
    private static readonly string[] TabNames =
        ["ホーム", "本編", "解説編", "アップデート履歴", "API 一覧", "表一覧", "出典", "未確認事項", "横断検索"];

    private void ShowAbout()
    {
        var lines = new List<string>
        {
            AppTitle,
            "",
            "kintone-platform-guide の HTML 成果物（本編・解説編）を読み込んで、",
            "章・表・API・出典・未確認事項を横断的に確認します。",
            "",
            $"読み込み元: {_workspace?.RootPath ?? "未読み込み"}",
        };

        if (_workspace is not null)
        {
            lines.Add($"章: {_workspace.Documents.Sum(d => d.Chapters.Count)} ／ 表: {_workspace.Tables.Count} ／ API: {_workspace.Apis.Count}");
            lines.Add($"出典: {_workspace.Sources.Count} URL ／ 未確認: {_workspace.Unverified.Count} 件");
            if (_workspace.BaselineDate is { } d)
            {
                lines.Add($"調査基準日: {d:yyyy-MM-dd}");
            }
        }

        MessageBox.Show(this, string.Join(Environment.NewLine, lines), "バージョン情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void InitialLoad()
    {
        var folder = GuideWorkspaceLoader.ResolveFolder(_initialFolder ?? _settings.LastFolder);
        if (folder is null)
        {
            _statusFolder.Text = "成果物フォルダーが見つかりません。［ファイル］＞［成果物フォルダーを開く］で指定してください。";
            MessageBox.Show(
                this,
                "kintone-platform-guide フォルダー（index.html のある場所）が見つかりませんでした。" + Environment.NewLine +
                "［ファイル］＞［成果物フォルダーを開く］で指定してください。",
                "フォルダーの指定",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        LoadFolder(folder);
    }

    private void ChooseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "kintone-platform-guide フォルダー（index.html のある場所）を選択してください。",
            UseDescriptionForTitle = true,
            SelectedPath = _workspace?.RootPath ?? "",
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        if (!GuideWorkspaceLoader.LooksLikeGuideFolder(dialog.SelectedPath))
        {
            MessageBox.Show(this, "そのフォルダーには index.html（kintone 総合調査報告書）が見つかりません。", "フォルダーの指定", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        LoadFolder(dialog.SelectedPath);
    }

    private void ReloadCurrent()
    {
        if (_workspace is null)
        {
            InitialLoad();
            return;
        }

        LoadFolder(_workspace.RootPath);
    }

    private void LoadFolder(string folder)
    {
        Cursor = Cursors.WaitCursor;
        try
        {
            _workspace = GuideWorkspaceLoader.Load(folder);
            _settings.LastFolder = folder;
            _settings.Save();

            RefreshHome();
            _mainView.Bind(_workspace.Main);
            _highlightsView.Bind(_workspace.Highlights);
            RefreshUpdates();
            RefreshApis();
            RefreshTables();
            RefreshSources();
            RefreshUnverified();
            RefreshSearch();

            _statusFolder.Text = $"読み込み元: {folder}";
            ShowStatusCounts();

            if (_workspace.Warnings.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, _workspace.Warnings), "読み込み", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"読み込みに失敗しました。{Environment.NewLine}{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void OpenDocument(DocumentKind kind)
    {
        var doc = _workspace?.Find(kind);
        if (doc is null)
        {
            MessageBox.Show(this, "文書が読み込まれていません。", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        UiHelper.OpenExternal(doc.FilePath, this);
    }

    private static Icon? LoadAppIcon()
    {
        using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("KintoneGuideViewer.App.app.ico");
        return stream is null ? null : new Icon(stream);
    }

    private void ShowStatusCounts()
    {
        if (_workspace is null)
        {
            _statusCounts.Text = "";
            return;
        }

        _statusCounts.Text =
            $"章 {_workspace.Documents.Sum(d => d.Chapters.Count)} ／ 表 {_workspace.Tables.Count} ／ API {_workspace.Apis.Count} ／ " +
            $"出典 {_workspace.Sources.Count} ／ 未確認 {_workspace.Unverified.Count}";
    }

    /// <summary>上部に見出しと説明を置いた共通ヘッダーを作る。</summary>
    private static Panel CreateHeader(string title, string description, Color accent)
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(10, 6, 10, 4) };
        var titleLabel = new Label
        {
            Text = title,
            AutoSize = true,
            Font = new Font(UiHelper.UiFont, 12f, FontStyle.Bold),
            ForeColor = accent,
            Location = new Point(12, 6),
        };
        var descLabel = new Label
        {
            Text = description,
            AutoSize = true,
            Font = new Font(UiHelper.UiFont, 8.5f),
            ForeColor = GuideColors.SubText,
            Location = new Point(14, 30),
        };
        var rule = new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = accent };
        panel.Controls.AddRange([titleLabel, descLabel, rule]);
        return panel;
    }

    /// <summary>文書の種別の短い表示名。</summary>
    private static string DocLabel(DocumentKind? kind) => kind switch
    {
        DocumentKind.Main => "本編",
        DocumentKind.Highlights => "解説編",
        _ => "",
    };

    /// <summary>章を表示する（横断検索などからのジャンプ）。</summary>
    private void JumpToChapter(DocumentKind kind, string chapterId, string heading)
    {
        if (kind == DocumentKind.Main)
        {
            _tabs.SelectedTab = _pageMain;
            _mainView.Select(chapterId, heading);
        }
        else
        {
            _tabs.SelectedTab = _pageHighlights;
            _highlightsView.Select(chapterId, heading);
        }
    }

    /// <summary>全タブを順に開いて PNG に保存する（画面確認用）。</summary>
    /// <returns>保存した枚数。</returns>
    public int CaptureAllTabs(string directory)
    {
        Directory.CreateDirectory(directory);
        var count = 0;

        void Shot(string name)
        {
            Application.DoEvents();
            Thread.Sleep(150);
            Application.DoEvents();
            using var bmp = new Bitmap(Width, Height);
            DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
            bmp.Save(Path.Combine(directory, $"{++count:00}_{name}.png"), ImageFormat.Png);
        }

        _tabs.SelectedTab = _pageHome;
        Shot("home");

        _tabs.SelectedTab = _pageMain;
        _mainView.Select("ch2", "");
        Shot("main_ch2");
        _mainView.Select("ch6", "6-2. 各 AI 機能の内容と操作手順");
        Shot("main_ch6_ai");

        _tabs.SelectedTab = _pageHighlights;
        _highlightsView.Select("c3", "");
        Shot("highlights_c3");

        _tabs.SelectedTab = _pageUpdates;
        Shot("updates");

        _tabs.SelectedTab = _pageApis;
        Shot("apis");

        _tabs.SelectedTab = _pageTables;
        Shot("tables");

        _tabs.SelectedTab = _pageSources;
        Shot("sources");

        _tabs.SelectedTab = _pageUnverified;
        Shot("unverified");

        _tabs.SelectedTab = _pageSearch;
        _searchQuery.Text = "MCP";
        RunSearch();
        Shot("search");

        return count;
    }
}
