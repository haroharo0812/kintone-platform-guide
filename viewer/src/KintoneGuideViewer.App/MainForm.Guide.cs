using System.Drawing;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;
using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.App;

/// <summary>本編・解説編タブ（同じ部品を 2 つ置く）。</summary>
internal sealed partial class MainForm
{
    private GuideView _mainView = null!;
    private GuideView _highlightsView = null!;

    private TabPage BuildGuideTab(DocumentKind kind, out GuideView view)
    {
        var isMain = kind == DocumentKind.Main;
        var page = new TabPage(isMain ? "本編" : "解説編") { BackColor = Color.White, Padding = new Padding(8) };
        view = new GuideView(this, kind) { Dock = DockStyle.Fill };

        var header = CreateHeader(
            isMain ? "本編 — kintone 総合調査報告書" : "解説編 — 2026年の5大変化",
            isMain
                ? "左の章・節を選ぶと本文を表示します。表・手順・コード・注意喚起は HTML と同じ内容です。下段にはその章が引用している出典が並びます。"
                : "サマリーの 5 項目を「何なのか・なぜ重要か・どう使うか」で噛み砕いた補足資料です。",
            GuideColors.ForDocument(kind));

        page.Controls.AddRange([view, header]);
        return page;
    }

    /// <summary>章ツリー＋本文＋出典リストの複合コントロール。</summary>
    private sealed class GuideView : UserControl
    {
        private readonly MainForm _owner;
        private readonly DocumentKind _kind;
        private readonly TextBox _filter;
        private readonly Label _filterInfo;
        private readonly TreeView _tree;
        private readonly Label _title;
        private readonly Panel _content;
        private readonly ListView _sourceList;
        private readonly System.Windows.Forms.Timer _resizeTimer;

        private GuideDocument? _doc;
        private Chapter? _current;
        private Dictionary<string, Control> _anchors = [];
        private int _renderedWidth;

        public GuideView(MainForm owner, DocumentKind kind)
        {
            _owner = owner;
            _kind = kind;

            _filter = new TextBox { Width = 260, Font = new Font(UiHelper.UiFont, 9f), PlaceholderText = "章・節を絞り込む（空白区切りで AND）" };
            _filter.TextChanged += (_, _) => PopulateTree();
            _filterInfo = UiHelper.CreateLabel("", 8.5f, false, GuideColors.SubText);

            _tree = new TreeView
            {
                Dock = DockStyle.Fill,
                Font = new Font(UiHelper.UiFont, 9f),
                HideSelection = false,
                ShowLines = true,
                ShowRootLines = true,
                BorderStyle = BorderStyle.FixedSingle,
            };
            _tree.AfterSelect += TreeAfterSelect;

            var expand = UiHelper.CreateButton("すべて展開", 90);
            expand.Click += (_, _) => _tree.ExpandAll();
            var collapse = UiHelper.CreateButton("すべて折りたたむ", 110);
            collapse.Click += (_, _) => _tree.CollapseAll();
            var openBrowser = UiHelper.CreateButton("ブラウザーで開く", 120);
            openBrowser.Click += (_, _) =>
            {
                if (_doc is { } doc)
                {
                    var target = _current is { } cur ? $"{doc.FilePath}#{cur.Id}" : doc.FilePath;
                    UiHelper.OpenExternal(target, _owner);
                }
            };

            var toolbar = UiHelper.CreateToolbar();
            toolbar.Controls.AddRange([UiHelper.CreateLabel("絞り込み", 9f), _filter, _filterInfo, expand, collapse, openBrowser]);


            _title = new Label
            {
                Dock = DockStyle.Top,
                Height = 34,
                Font = new Font(UiHelper.UiFont, 11.5f, FontStyle.Bold),
                ForeColor = GuideColors.ForDocument(kind),
                Padding = new Padding(6, 6, 0, 0),
                AutoEllipsis = true,
                Text = "",
            };

            _content = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(10, 4, 10, 10) };
            _resizeTimer = new System.Windows.Forms.Timer { Interval = 220 };
            _resizeTimer.Tick += (_, _) =>
            {
                _resizeTimer.Stop();
                if (_current is not null && Math.Abs(ContentWidth() - _renderedWidth) > 12)
                {
                    RenderCurrent();
                }
            };
            _content.SizeChanged += (_, _) =>
            {
                _resizeTimer.Stop();
                _resizeTimer.Start();
            };

            _sourceList = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                Font = new Font(UiHelper.UiFont, 8.5f),
                BorderStyle = BorderStyle.FixedSingle,
            };
            _sourceList.Columns.Add("この章の出典（ダブルクリックでブラウザーを開く）", 420);
            _sourceList.Columns.Add("区分", 130);
            _sourceList.Columns.Add("URL", 600);
            _sourceList.DoubleClick += (_, _) =>
            {
                if (_sourceList.SelectedItems.Count > 0 && _sourceList.SelectedItems[0].Tag is SourceLink s)
                {
                    UiHelper.OpenExternal(s.Url, _owner);
                }
            };

            var rightSplit = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 6 };
            rightSplit.Panel1.Controls.AddRange([_content, _title]);
            rightSplit.Panel2.Controls.Add(_sourceList);

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6 };
            split.Panel1.Controls.Add(_tree);
            split.Panel2.Controls.Add(rightSplit);

            Controls.AddRange([split, toolbar]);
            UiHelper.ApplySplitRatio(split, 0.24);
            UiHelper.ApplySplitRatio(rightSplit, 0.82);
        }

        /// <summary>文書を結び付ける（null なら空表示）。</summary>
        public void Bind(GuideDocument? doc)
        {
            _doc = doc;
            _current = null;
            PopulateTree();
        }

        /// <summary>章（と節）を選ぶ。</summary>
        public void Select(string chapterId, string heading)
        {
            _filter.Text = "";
            foreach (TreeNode node in _tree.Nodes)
            {
                if (node.Tag is not Chapter c || c.Id != chapterId)
                {
                    continue;
                }

                if (heading.Length > 0)
                {
                    foreach (TreeNode child in node.Nodes)
                    {
                        if (child.Tag is HeadingAnchor a && a.Heading == heading)
                        {
                            _tree.SelectedNode = child;
                            child.EnsureVisible();
                            return;
                        }
                    }
                }

                _tree.SelectedNode = node;
                node.EnsureVisible();
                return;
            }
        }

        private int ContentWidth() => Math.Max(360, _content.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 24);

        private void PopulateTree()
        {
            _tree.BeginUpdate();
            _tree.Nodes.Clear();
            if (_doc is null)
            {
                _tree.EndUpdate();
                _title.Text = _kind == DocumentKind.Highlights ? "解説編（2026-highlights.html）が見つかりません" : "";
                _content.Controls.Clear();
                _sourceList.Items.Clear();
                _filterInfo.Text = "";
                return;
            }

            var terms = SearchService.SplitTerms(_filter.Text);
            var shown = 0;
            foreach (var chapter in _doc.Chapters)
            {
                var text = chapter.Title + " " + TextUtil.ToPlainText(chapter.Blocks);
                if (!SearchService.MatchesAll(text, terms))
                {
                    continue;
                }

                shown++;
                var label = chapter.Label.Length > 0 ? $"{chapter.Label}　{chapter.Title}" : chapter.Title;
                var node = new TreeNode(label) { Tag = chapter };
                foreach (var heading in chapter.Headings)
                {
                    node.Nodes.Add(new TreeNode(heading) { Tag = new HeadingAnchor(chapter, heading) });
                }

                _tree.Nodes.Add(node);
            }

            _tree.EndUpdate();
            _filterInfo.Text = terms.Length == 0 ? $"　{_doc.Chapters.Count} 章" : $"　{shown} / {_doc.Chapters.Count} 章が該当";

            if (_tree.Nodes.Count > 0)
            {
                _tree.SelectedNode = _tree.Nodes[0];
                _tree.Nodes[0].Expand();
            }
            else
            {
                _current = null;
                _title.Text = "該当する章がありません";
                _content.Controls.Clear();
                _sourceList.Items.Clear();
            }
        }

        private void TreeAfterSelect(object? sender, TreeViewEventArgs e)
        {
            switch (e.Node?.Tag)
            {
                case Chapter c:
                    Show(c);
                    break;
                case HeadingAnchor a:
                    Show(a.Chapter);
                    if (_anchors.TryGetValue(a.Heading, out var control))
                    {
                        // 節見出しが最上部に来るように位置を直接指定する（ScrollControlIntoView は最小限しか動かない）
                        var y = control.Top - _content.AutoScrollPosition.Y - 4;
                        _content.AutoScrollPosition = new Point(0, Math.Max(0, y));
                    }

                    break;
            }
        }

        private void Show(Chapter chapter)
        {
            if (ReferenceEquals(_current, chapter))
            {
                return;
            }

            _current = chapter;
            RenderCurrent();
            PopulateSources();
        }

        private void RenderCurrent()
        {
            if (_current is null)
            {
                return;
            }

            _title.Text = _current.Label.Length > 0 ? $"{_current.Label}　{_current.Title}" : _current.Title;
            _renderedWidth = ContentWidth();
            _content.AutoScrollPosition = new Point(0, 0);
            _anchors = GuideRenderer.Render(_content, _current.Blocks, _renderedWidth);
        }

        private void PopulateSources()
        {
            _sourceList.BeginUpdate();
            _sourceList.Items.Clear();
            if (_current is not null && _owner._workspace is { } ws)
            {
                foreach (var s in ws.Sources.Where(s => s.References.Any(r => r.Document == _kind && r.ChapterId == _current.Id)))
                {
                    var item = new ListViewItem(s.Title) { Tag = s };
                    item.SubItems.Add(s.Category);
                    item.SubItems.Add(s.Url);
                    _sourceList.Items.Add(item);
                }
            }

            _sourceList.EndUpdate();
        }

        private sealed record HeadingAnchor(Chapter Chapter, string Heading);
    }
}
