using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using KintoneGuideViewer.App.Rendering;

namespace KintoneGuideViewer.App;

/// <summary>画面部品の共通処理。</summary>
internal static class UiHelper
{
    /// <summary>画面共通のフォント名。</summary>
    public const string UiFont = "Yu Gothic UI";

    /// <summary>一覧表の見た目を統一する。</summary>
    public static DataGridView CreateGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            RowHeadersVisible = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            EnableHeadersVisualStyles = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 30,
            RowTemplate = { Height = 24 },
            Font = new Font(UiFont, 9f),
        };

        grid.ColumnHeadersDefaultCellStyle.BackColor = GuideColors.TableHeader;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = GuideColors.Heading;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(UiFont, 9f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 0, 0);
        grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0xCC, 0xDD, 0xF3);
        grid.DefaultCellStyle.SelectionForeColor = Color.Black;
        grid.AlternatingRowsDefaultCellStyle.BackColor = GuideColors.TableZebra;
        grid.GridColor = GuideColors.Line;
        return grid;
    }

    /// <summary>説明用のラベルを作る。</summary>
    public static Label CreateLabel(string text, float size = 9f, bool bold = false, Color? color = null)
        => new()
        {
            AutoSize = true,
            Text = text,
            Font = new Font(UiFont, size, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color ?? Color.Black,
            Margin = new Padding(3, 6, 3, 3),
        };

    /// <summary>ボタンを作る。</summary>
    public static Button CreateButton(string text, int width = 130)
        => new()
        {
            Text = text,
            Width = width,
            Height = 27,
            Font = new Font(UiFont, 9f),
            UseVisualStyleBackColor = true,
            Margin = new Padding(3),
        };

    /// <summary>ドロップダウンを作る。</summary>
    public static ComboBox CreateCombo(int width, params string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Font = new Font(UiFont, 9f) };
        combo.Items.AddRange(items);
        if (items.Length > 0)
        {
            combo.SelectedIndex = 0;
        }

        return combo;
    }

    /// <summary>ツールバー用の横並びパネルを作る。</summary>
    public static FlowLayoutPanel CreateToolbar(int height = 38)
        => new()
        {
            Dock = DockStyle.Top,
            Height = height,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(4, 4, 0, 0),
        };

    /// <summary>既定のアプリで URL やファイルを開く。</summary>
    public static bool OpenExternal(string target, IWin32Window? owner = null)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, $"開けませんでした。{Environment.NewLine}{target}{Environment.NewLine}{ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    /// <summary>グリッドの内容を CSV として保存する。</summary>
    public static void ExportCsv(DataGridView grid, string suggestedName, IWin32Window? owner = null)
    {
        if (grid.Rows.Count == 0)
        {
            MessageBox.Show(owner, "出力できる行がありません。", "CSV 出力", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dialog = new SaveFileDialog { Filter = "CSV ファイル (*.csv)|*.csv", FileName = suggestedName, DefaultExt = "csv" };
        if (dialog.ShowDialog(owner) != DialogResult.OK)
        {
            return;
        }

        File.WriteAllText(dialog.FileName, ToCsv(grid), new UTF8Encoding(true));
        MessageBox.Show(owner, $"保存しました。{Environment.NewLine}{dialog.FileName}", "CSV 出力", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>グリッドの内容を CSV 文字列にする。</summary>
    public static string ToCsv(DataGridView grid)
    {
        var sb = new StringBuilder();
        var columns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
        sb.AppendLine(string.Join(",", columns.Select(c => Quote(c.HeaderText))));
        foreach (DataGridViewRow row in grid.Rows)
        {
            sb.AppendLine(string.Join(",", columns.Select(c => Quote(row.Cells[c.Index].Value?.ToString() ?? ""))));
        }

        return sb.ToString();

        static string Quote(string s) => "\"" + s.Replace("\"", "\"\"").Replace("\r\n", " ").Replace('\n', ' ') + "\"";
    }

    /// <summary>分割位置を割合で指定する（実際のサイズが決まってから適用する）。</summary>
    public static void ApplySplitRatio(SplitContainer split, double ratio)
    {
        void Apply(object? sender, EventArgs e)
        {
            var total = split.Orientation == Orientation.Horizontal ? split.Height : split.Width;
            var min = split.Panel1MinSize;
            var max = total - split.Panel2MinSize - split.SplitterWidth;
            if (total <= 0 || max < min)
            {
                return;
            }

            split.SplitterDistance = Math.Clamp((int)(total * ratio), min, max);
            split.SizeChanged -= Apply;
        }

        split.SizeChanged += Apply;
        Apply(split, EventArgs.Empty);
    }

    /// <summary>1 行に収まるよう改行を空白へ置き換える。</summary>
    public static string Flatten(string s) => s.Replace("\r", "").Replace('\n', ' ');

    /// <summary>グリッドの行を選択して見える位置へスクロールする。</summary>
    public static void SelectRow(DataGridView grid, DataGridViewRow row)
    {
        grid.ClearSelection();
        row.Selected = true;
        grid.CurrentCell = row.Cells[0];
        grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - 4);
    }
}
