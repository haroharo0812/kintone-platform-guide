using KintoneGuideViewer.Core;

namespace KintoneGuideViewer.Tests;

/// <summary>実際の成果物 HTML（index.html／2026-highlights.html）を 1 回だけ読み込んで共有する。</summary>
public sealed class GuideFixture
{
    /// <summary>成果物フォルダー。</summary>
    public string Folder { get; }

    /// <summary>読み込み結果。</summary>
    public GuideWorkspace Workspace { get; }

    /// <summary>本編。</summary>
    public GuideDocument Main => Workspace.Main;

    /// <summary>解説編。</summary>
    public GuideDocument Highlights => Workspace.Highlights ?? throw new InvalidOperationException("解説編が読み込まれていません。");

    public GuideFixture()
    {
        Folder = GuideWorkspaceLoader.ResolveFolder(null, AppContext.BaseDirectory)
            ?? throw new InvalidOperationException("kintone-platform-guide フォルダーが見つかりません。テストは成果物と同じリポジトリ内で実行してください。");
        Workspace = GuideWorkspaceLoader.Load(Folder);
    }

    /// <summary>章 id で本編の章を引く。</summary>
    public Chapter MainChapter(string id) => Main.Chapters.Single(c => c.Id == id);

    /// <summary>章 id で解説編の章を引く。</summary>
    public Chapter HighlightsChapter(string id) => Highlights.Chapters.Single(c => c.Id == id);
}

[CollectionDefinition("guide")]
public sealed class GuideCollection : ICollectionFixture<GuideFixture>;
