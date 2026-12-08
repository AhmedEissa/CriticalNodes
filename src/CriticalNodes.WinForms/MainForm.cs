using System.Globalization;
using System.Text;
using CriticalNodes.Core;

namespace CriticalNodes.WinForms;

internal sealed partial class MainForm : Form
{
    private readonly Network network = new();
    private bool busy, dirty;
    private int selectedId = 1;
    private string? currentFile;
    private readonly string? shotsDirectory;
    public int SmokeTestFailures { get; private set; }
    private readonly ToolTip tips = new() { AutoPopDelay = 15000 };

    public MainForm(string? file = null, string? shots = null)
    {
        shotsDirectory = shots;
        network.RandomLayout(16, 1000, 420, 175, 59);
        InitializeComponent();
        SyncFields();
        if (file is not null) LoadNetwork(file);
        SyncFields(); AnalyzeAll();
        FormClosing += (_, e) => { if (shotsDirectory is null && !ConfirmDiscard()) e.Cancel = true; };
        Shown += (_, _) => { if (shotsDirectory is not null) BeginInvoke((Action)RunSmokeTests); };
        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.O) { OpenNetwork(); e.SuppressKeyPress = true; }
            if (e.Control && e.KeyCode == Keys.S) { SaveNetwork(); e.SuppressKeyPress = true; }
            if (e.Control && e.KeyCode == Keys.E) { ExportWorkbook(); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.F1) { ShowAbout(); e.SuppressKeyPress = true; }
        };
    }

    private static string Fmt(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Yes(bool value) => value ? "Yes" : "No";
    private void SyncFields()
    {
        widthField.Value = Math.Clamp(network.Settings.Width, widthField.Minimum, widthField.Maximum);
        heightField.Value = Math.Clamp(network.Settings.Height, heightField.Minimum, heightField.Maximum);
        countField.Value = Math.Clamp(network.Nodes.Count, countField.Minimum, countField.Maximum);
        rangeField.Value = Math.Clamp((decimal)network.Settings.Range, rangeField.Minimum, rangeField.Maximum);
    }
    private void Generate()
    {
        if (!ConfirmDiscard()) return;
        network.RandomLayout((int)countField.Value, (int)widthField.Value, (int)heightField.Value, (double)rangeField.Value);
        selectedId = 1; dirty = true; currentFile = null;
        SyncFields(); AnalyzeAll();
    }
    private void ApplySettings()
    {
        if (!nodesGrid.EndEdit()) return;
        network.Settings.Width = (int)widthField.Value;
        network.Settings.Height = (int)heightField.Value;
        network.Settings.Range = (double)rangeField.Value;
        foreach (var n in network.Nodes) n.Range = network.Settings.Range;
        dirty = true; AnalyzeAll(); SyncFields();
    }

    private void AnalyzeAll()
    {
        foreach (var n in network.Nodes)
        {
            network.Settings.Width = Math.Max(network.Settings.Width, checked((int)Math.Ceiling(n.X + 30)));
            network.Settings.Height = Math.Max(network.Settings.Height, checked((int)Math.Ceiling(n.Y + 30)));
        }
        NetworkStats stats = network.Analyze();
        selectedId = network.Nodes.Count == 0 ? 0 : Math.Clamp(selectedId, 1, network.Nodes.Count);
        busy = true;
        try
        {
            if (nodesGrid.RowCount != network.Nodes.Count) { nodesGrid.Rows.Clear(); if (network.Nodes.Count > 0) nodesGrid.Rows.Add(network.Nodes.Count); }
            foreach (var n in network.Nodes)
            {
                var row = nodesGrid.Rows[n.Id - 1];
                object[] values = [n.Id, n.X, n.Y, n.Range, Yes(n.Connected), n.Degree, Yes(n.Critical), Yes(n.Critical1), Yes(n.Critical2), Yes(n.Critical3)];
                for (int c = 0; c < values.Length; c++)
                {
                    if (!Equals(row.Cells[c].Value, values[c])) row.Cells[c].Value = values[c];
                    row.Cells[c].Style.ForeColor = c >= 6 ? (Equals(values[c], "Yes") ? Theme.Critical : Theme.Isolated) : Theme.Navy;
                }
            }
            if (selectedId > 0 && nodesGrid.CurrentRow?.Index != selectedId - 1) nodesGrid.CurrentCell = nodesGrid.Rows[selectedId - 1].Cells[0];
        }
        finally { busy = false; }
        connectionsList.BeginUpdate(); connectionsList.Items.Clear();
        foreach (var (a, b) in network.GetAllConnections()) connectionsList.Items.Add($"Node {a}    <—>    Node {b}");
        connectionsList.EndUpdate();
        labels["avg"].Text = Fmt(stats.AverageDegree);
        labels["leaf"].Text = stats.LeafNodes.ToString();
        labels["critical"].Text = stats.CriticalGlobal.ToString();
        labels["non"].Text = stats.NonCriticalGlobal.ToString();
        int[] globals = [stats.CriticalGlobal, stats.NonCriticalGlobal, stats.IntermediateGlobal];
        int[][] locals = [stats.Critical, stats.NonCritical, stats.Intermediate];
        for (int r = 0; r < 3; r++)
        {
            labels[$"metric{r}0"].Text = globals[r].ToString();
            for (int h = 0; h < 3; h++) labels[$"metric{r}{h + 1}"].Text = locals[r][h].ToString();
        }
        for (int h = 0; h < 3; h++) { bars[h].Value = stats.Accuracy[h]; labels[$"accuracy{h}"].Text = Fmt(stats.Accuracy[h]) + "%"; }
        canvas.SelectedId = selectedId;
        ShowSelected(); UpdateCanvasSize(); canvas.Invalidate();
        statusLabel.Text = $"{network.Nodes.Count} nodes    |    {network.GetAllConnections().Count} links    |    {network.Settings.Width} × {network.Settings.Height} area    |    range {Fmt(network.Settings.Range)}";
        UpdateTitle();
    }

    private void SelectNode(int id)
    {
        if (id < 1 || id > network.Nodes.Count) return;
        selectedId = id; canvas.SelectedId = id;
        busy = true;
        try { if (nodesGrid.CurrentRow?.Index != id - 1) nodesGrid.CurrentCell = nodesGrid.Rows[id - 1].Cells[0]; }
        finally { busy = false; }
        ShowSelected(); canvas.Invalidate();
    }
    private void ShowSelected()
    {
        if (selectedId == 0)
        {
            labels["nodeName"].Text = "No node selected";
            foreach (var key in new[] { "chip", "position", "range", "degree", "hop1", "hop2", "hop3" }) labels[key].Text = "";
            return;
        }
        var n = network.Nodes[selectedId - 1];
        labels["nodeName"].Text = $"Node {n.Id}";
        labels["chip"].Text = Theme.Kind(n); labels["chip"].ForeColor = Theme.NodeColor(n);
        labels["chip"].BackColor = Color.FromArgb(245, 247, 250);
        labels["position"].Text = $"Position:  ({Fmt(n.X)}, {Fmt(n.Y)})";
        labels["range"].Text = $"Range:  {Fmt(n.Range)}";
        labels["degree"].Text = $"Connections:  {n.Degree}";
        List<int>[] hops = [n.Hop1, n.Hop2, n.Hop3];
        for (int h = 0; h < 3; h++)
        {
            string list = string.Join(", ", hops[h].Where(x => x != n.Id).Distinct().Order());
            labels[$"hop{h + 1}"].Text = list.Length == 0 ? "none" : list;
            tips.SetToolTip(labels[$"hop{h + 1}"], list.Length == 0 ? "none" : list);
        }
    }
    private void UpdateCanvasSize()
    {
        canvas.FitToView = fitCheck.Checked;
        if (fitCheck.Checked) { canvas.Dock = DockStyle.Fill; viewport.AutoScrollMinSize = Size.Empty; }
        else { canvas.Dock = DockStyle.None; canvas.Location = viewport.AutoScrollPosition; canvas.Size = new Size(network.Settings.Width, network.Settings.Height); viewport.AutoScrollMinSize = canvas.Size; }
        canvas.Invalidate();
    }

    private void ValidateCell(object? sender, DataGridViewCellValidatingEventArgs e)
    {
        if (busy || e.ColumnIndex is < 1 or > 3) return;
        if (!TryNumber(e.FormattedValue?.ToString(), out _))
        {
            e.Cancel = true; nodesGrid.Rows[e.RowIndex].ErrorText = "Enter a number from 0 to 100000.";
            statusLabel.Text = "Invalid edit. Enter a number from 0 to 100000; press Esc to cancel.";
        }
    }
    private static bool TryNumber(string? text, out double value)
    {
        bool ok = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        return ok && double.IsFinite(value) && value >= 0 && value <= 100000;
    }
    private void GridChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (busy || e.RowIndex < 0 || e.RowIndex >= network.Nodes.Count || e.ColumnIndex is < 1 or > 3) return;
        if (!TryNumber(Convert.ToString(nodesGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value, CultureInfo.CurrentCulture), out double value)) return;
        var n = network.Nodes[e.RowIndex];
        if (e.ColumnIndex == 1) n.X = value;
        if (e.ColumnIndex == 2) n.Y = value;
        if (e.ColumnIndex == 3) n.Range = value;
        selectedId = n.Id; dirty = true; AnalyzeAll();
    }

    private string SamplesFolder => Path.Combine(AppContext.BaseDirectory, "Networks");
    private void OpenNetwork()
    {
        if (!nodesGrid.EndEdit() || !ConfirmDiscard()) return;
        using var dialog = new OpenFileDialog { Title = "Open network", Filter = "Network files (*.dbf;*.txt)|*.dbf;*.txt|dBASE database (*.dbf)|*.dbf|Coordinate text (*.txt)|*.txt", InitialDirectory = SamplesFolder };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        FileAction(() => LoadNetwork(dialog.FileName), "Open network");
    }
    private void LoadNetwork(string path)
    {
        bool dbf = Path.GetExtension(path).Equals(".dbf", StringComparison.OrdinalIgnoreCase);
        var nodes = dbf ? NetworkFiles.LoadDbf(path) : NetworkFiles.LoadTxt(path, (double)rangeField.Value);
        if (nodes.Count == 0) throw new InvalidDataException("The file contains no active nodes.");
        if (nodes.Any(n => Math.Abs(n.X) > 100000 || Math.Abs(n.Y) > 100000 || Math.Abs(n.Range) > 100000))
            throw new InvalidDataException("This desktop view supports coordinate and range magnitudes up to 100000. The existing network has not been changed.");
        // Commit only after the entire input has been parsed successfully.
        network.SetNodes(nodes); network.Settings.Range = nodes[0].Range;
        selectedId = 1; currentFile = Path.GetFullPath(path); dirty = false;
        SyncFields(); AnalyzeAll(); statusLabel.Text = $"Loaded {currentFile}";
    }
    private void SaveNetwork()
    {
        if (!nodesGrid.EndEdit()) return;
        using var dialog = new SaveFileDialog { Title = "Save network", Filter = "dBASE database (*.dbf)|*.dbf|Coordinate text (*.txt)|*.txt", AddExtension = true, DefaultExt = "dbf", FileName = currentFile is null ? "network.dbf" : Path.GetFileName(currentFile) };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        FileAction(() =>
        {
            if (Path.GetExtension(dialog.FileName).Equals(".txt", StringComparison.OrdinalIgnoreCase)) NetworkFiles.SaveTxt(dialog.FileName, network.Nodes);
            else NetworkFiles.SaveDbf(dialog.FileName, network.Nodes);
            currentFile = dialog.FileName; dirty = false; UpdateTitle();
            statusLabel.Text = $"Saved {dialog.FileName}";
        }, "Save network");
    }
    private void ExportWorkbook()
    {
        if (!nodesGrid.EndEdit()) return;
        using var dialog = new SaveFileDialog { Title = "Export network analysis to Excel", Filter = "Excel workbook (*.xlsx)|*.xlsx", DefaultExt = "xlsx", AddExtension = true, FileName = "network-analysis.xlsx" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        FileAction(() => { ExcelExporter.Export(dialog.FileName, network); statusLabel.Text = $"Exported {dialog.FileName}"; }, "Export to Excel");
    }
    private void FileAction(Action action, string title)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException or OverflowException)
        { MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private bool ConfirmDiscard()
    {
        if (!dirty || shotsDirectory is not null) return true;
        DialogResult answer = MessageBox.Show(this, "Save changes to the current network?", "Unsaved network", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Cancel) return false;
        if (answer == DialogResult.Yes) { SaveNetwork(); return !dirty; }
        return true;
    }
    private void UpdateTitle() => Text = $"Critical Nodes — C# / .NET{(currentFile is null ? "" : " — " + Path.GetFileName(currentFile))}{(dirty ? " *" : "")}";
    private void ShowAbout() { using var dialog = new AboutForm(); dialog.ShowDialog(this); }

    private void RunSmokeTests()
    {
        var log = new StringBuilder();
        void Check(string name, bool ok) { log.AppendLine($"{(ok ? "PASS" : "FAIL")} {name}"); if (!ok) SmokeTestFailures++; }
        string directory = Path.GetFullPath(shotsDirectory!); Directory.CreateDirectory(directory);
        try
        {
            Application.DoEvents();
            Check("startup has 16 nodes and populated table", network.Nodes.Count == 16 && nodesGrid.RowCount == 16);
            Snapshot(Path.Combine(directory, "1-main.png"));
            Size normalSize = Size; Size = MinimumSize; Application.DoEvents();
            Check("minimum window size retains graph and table", viewport.Width > 300 && viewport.Height > 100 && nodesGrid.Visible);
            Snapshot(Path.Combine(directory, "6-minimum-size.png")); Size = normalSize; Application.DoEvents();
            fitCheck.Checked = false; Application.DoEvents();
            Check("1:1 view uses original network dimensions", !canvas.FitToView && canvas.Size == new Size(network.Settings.Width, network.Settings.Height));
            fitCheck.Checked = true; Application.DoEvents();
            Check("fit view returns to viewport size", canvas.FitToView && canvas.Dock == DockStyle.Fill);
            SelectNode(5); Application.DoEvents();
            Check("selection synchronizes canvas and table", canvas.SelectedId == 5 && nodesGrid.CurrentRow?.Index == 4 && labels["nodeName"].Text == "Node 5");
            Snapshot(Path.Combine(directory, "2-selected.png"));
            double beforeX = network.Nodes[4].X;
            canvas.SimulateDrag(5, 15, 0); Application.DoEvents();
            Check("mouse drag changes node coordinates and table", network.Nodes[4].X != beforeX && Convert.ToDouble(nodesGrid.Rows[4].Cells[1].Value) == network.Nodes[4].X);
            nodesGrid.CurrentCell = nodesGrid.Rows[1].Cells[1];
            nodesGrid.BeginEdit(false);
            if (nodesGrid.EditingControl is TextBox edit) edit.Text = "700";
            nodesGrid.EndEdit(); Application.DoEvents();
            Check("real cell edit recalculates X", network.Nodes[1].X == 700);
            tabs.SelectedIndex = 1; Application.DoEvents();
            Check("connections tab matches graph links", connectionsList.Items.Count == network.GetAllConnections().Count);
            Snapshot(Path.Combine(directory, "3-connections.png")); tabs.SelectedIndex = 0;
            countField.Value = 6; generateButton.PerformClick(); Application.DoEvents();
            Check("generate button creates six nodes", network.Nodes.Count == 6 && nodesGrid.RowCount == 6);
            countField.Value = 12; rangeField.Value = 150; applyButton.PerformClick();
            Check("apply changes all ranges but retains node count", network.Nodes.Count == 6 && network.Nodes.All(n => n.Range == 150));
            LoadNetwork(Path.Combine(SamplesFolder, "net0.dbf")); Application.DoEvents();
            Check("original DBF loads and chain center is critical", network.Nodes.Count == 3 && network.Nodes[1].Critical && labels["critical"].Text == "1");
            NetworkFiles.SaveDbf(Path.Combine(directory, "roundtrip.dbf"), network.Nodes);
            NetworkFiles.SaveTxt(Path.Combine(directory, "roundtrip.txt"), network.Nodes);
            ExcelExporter.Export(Path.Combine(directory, "network-analysis.xlsx"), network);
            Check("all export files created", new[] { "roundtrip.dbf", "roundtrip.txt", "network-analysis.xlsx" }.All(name => new FileInfo(Path.Combine(directory, name)).Length > 0));
            LoadNetwork(Path.Combine(SamplesFolder, "net1.txt")); Application.DoEvents();
            Check("TXT import uses current range", network.Nodes.Count == 7 && network.Nodes.All(n => n.Range == 100));
            Snapshot(Path.Combine(directory, "4-net1.png"));
            using var about = new AboutForm(); about.Show(this); Application.DoEvents();
            using var bmp = new Bitmap(about.Width, about.Height); about.DrawToBitmap(bmp, new Rectangle(0, 0, about.Width, about.Height)); bmp.Save(Path.Combine(directory, "5-about.png")); about.Close();
            Check("about dialog renders", File.Exists(Path.Combine(directory, "5-about.png")));
        }
        catch (Exception ex) { Check("unhandled smoke test exception", false); log.AppendLine(ex.ToString()); }
        log.AppendLine($"Failures: {SmokeTestFailures}"); File.WriteAllText(Path.Combine(directory, "ui-tests.txt"), log.ToString());
        dirty = false; Close();
    }
    private void Snapshot(string path)
    {
        using var bitmap = new Bitmap(Width, Height);
        DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height)); bitmap.Save(path);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { clockTimer.Stop(); clockTimer.Dispose(); tips.Dispose(); Icon?.Dispose(); }
        base.Dispose(disposing);
    }
}
