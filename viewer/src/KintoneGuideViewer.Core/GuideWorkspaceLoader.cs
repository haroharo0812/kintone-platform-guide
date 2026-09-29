namespace KintoneGuideViewer.Core;

/// <summary>調査報告書フォルダーを見つけて読み込む。</summary>
public static class GuideWorkspaceLoader
{
    /// <summary>本編のファイル名。</summary>
    public const string MainFileName = "index.html";

    /// <summary>解説編のファイル名。</summary>
    public const string HighlightsFileName = "2026-highlights.html";

    /// <summary>成果物フォルダーの名前。</summary>
    public const string FolderName = "kintone-platform-guide";

    /// <summary>指定フォルダーに本編 HTML があるか。</summary>
    public static bool LooksLikeGuideFolder(string? folder)
        => !string.IsNullOrWhiteSpace(folder)
           && Directory.Exists(folder)
           && File.Exists(Path.Combine(folder, MainFileName))
           && File.ReadAllText(Path.Combine(folder, MainFileName)).Contains("kintone", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 読み込み元フォルダーを決める。優先順: 指定値 → 実行ファイルの上位（viewer の親）→ 上位 8 階層までの
    /// kintone-platform-guide → Desktop\Calude\kintone-platform-guide。
    /// </summary>
    public static string? ResolveFolder(string? preferred, string? baseDirectory = null)
    {
        if (LooksLikeGuideFolder(preferred))
        {
            return Path.GetFullPath(preferred!);
        }

        var start = baseDirectory ?? AppContext.BaseDirectory;
        var dir = new DirectoryInfo(start);
        for (var i = 0; i < 8 && dir is not null; i++)
        {
            if (LooksLikeGuideFolder(dir.FullName))
            {
                return dir.FullName;
            }

            var candidate = Path.Combine(dir.FullName, FolderName);
            if (LooksLikeGuideFolder(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        var desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop", "Calude", FolderName);
        return LooksLikeGuideFolder(desktop) ? desktop : null;
    }

    /// <summary>フォルダーを読み込む。</summary>
    public static GuideWorkspace Load(string folder)
    {
        var warnings = new List<string>();
        var mainPath = Path.Combine(folder, MainFileName);
        if (!File.Exists(mainPath))
        {
            throw new FileNotFoundException($"{MainFileName} が見つかりません。", mainPath);
        }

        var main = GuideHtmlParser.ParseFile(mainPath, DocumentKind.Main);

        GuideDocument? highlights = null;
        var hlPath = Path.Combine(folder, HighlightsFileName);
        if (File.Exists(hlPath))
        {
            try
            {
                highlights = GuideHtmlParser.ParseFile(hlPath, DocumentKind.Highlights);
            }
            catch (Exception ex)
            {
                warnings.Add($"{HighlightsFileName} の読み込みに失敗しました: {ex.Message}");
            }
        }
        else
        {
            warnings.Add($"{HighlightsFileName} が見つかりません（解説編は表示されません）。");
        }

        var docs = highlights is null ? new[] { main } : [main, highlights];
        return new GuideWorkspace
        {
            RootPath = folder,
            Main = main,
            Highlights = highlights,
            Sources = Extractors.ExtractSources(docs),
            Unverified = Extractors.ExtractUnverified(docs),
            Updates = Extractors.ExtractUpdates(main),
            Apis = Extractors.ExtractApis(main),
            Tables = Extractors.ExtractTables(docs),
            Warnings = warnings,
            BaselineDate = Extractors.ExtractBaselineDate(main),
        };
    }
}
