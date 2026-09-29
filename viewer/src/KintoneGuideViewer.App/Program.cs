using System.Windows.Forms;

namespace KintoneGuideViewer.App;

/// <summary>アプリケーションのエントリーポイント。</summary>
internal static class Program
{
    /// <summary>起動する。</summary>
    /// <param name="args">
    /// 省略可。第 1 引数に成果物フォルダー（kintone-platform-guide）を指定できる。
    /// <c>--shots [出力フォルダー]</c> を付けると全タブを PNG に保存して終了する（画面確認用）。
    /// </param>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);

        var shotsIndex = Array.FindIndex(args, a => a.Equals("--shots", StringComparison.OrdinalIgnoreCase));
        var folder = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal) && (shotsIndex < 0 || Array.IndexOf(args, a) != shotsIndex + 1));

        if (shotsIndex >= 0)
        {
            var dir = shotsIndex + 1 < args.Length && !args[shotsIndex + 1].StartsWith("--", StringComparison.Ordinal)
                ? args[shotsIndex + 1]
                : Path.Combine(AppContext.BaseDirectory, "shots");
            return RunCapture(folder, dir);
        }

        Application.ThreadException += (_, e) => ReportFatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportFatal(e.ExceptionObject as Exception);

        try
        {
            Application.Run(new MainForm(folder));
            return 0;
        }
        catch (Exception ex)
        {
            ReportFatal(ex);
            return 1;
        }
    }

    private static int RunCapture(string? folder, string directory)
    {
        try
        {
            using var form = new MainForm(folder);
            form.Show();
            Application.DoEvents();
            var count = form.CaptureAllTabs(directory);
            form.Close();
            Console.WriteLine($"{count} 枚を保存しました: {directory}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 9;
        }
    }

    private static void ReportFatal(Exception? ex)
    {
        MessageBox.Show(
            $"想定外のエラーが発生しました。{Environment.NewLine}{Environment.NewLine}{ex}",
            "kintone 調査結果ビューアー",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}
