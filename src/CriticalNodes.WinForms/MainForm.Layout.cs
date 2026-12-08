namespace CriticalNodes.WinForms;

internal sealed partial class MainForm
{
    private readonly NumericUpDown widthField = Number(200, 100000);
    private readonly NumericUpDown heightField = Number(150, 100000);
    private readonly NumericUpDown countField = Number(1, 300);
    private readonly NumericUpDown rangeField = Number(1, 100000, 2);
    private readonly DataGridView nodesGrid = new();
    private readonly ListBox connectionsList = new();
    private readonly TabControl tabs = new();
    private readonly NetworkCanvas canvas = new();
    private readonly Panel viewport = new();
    private readonly CheckBox fitCheck = new() { Text = "Fit to view", Checked = true, AutoSize = true };
    private readonly Dictionary<string, Label> labels = [];
    private readonly AccuracyBar[] bars = [new(), new(), new()];
    private readonly ToolStripStatusLabel statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel clockLabel = new();
    private readonly System.Windows.Forms.Timer clockTimer = new() { Interval = 1000 };
    private Button generateButton = null!;
    private Button applyButton = null!;

    private static NumericUpDown Number(decimal min, decimal max, int decimals = 0) => new()
    {
        Minimum = min, Maximum = max, DecimalPlaces = decimals, Width = 92,
        Height = 28, TextAlign = HorizontalAlignment.Right, ThousandsSeparator = false,
        Margin = new Padding(0), Font = new Font("Segoe UI", 9.5f)
    };
    private Label Remember(string key, Label label) { labels[key] = label; return label; }
    private static FlowLayoutPanel Vertical() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, BackColor = Color.Transparent, Margin = new Padding(0)
    };
    private static TableLayoutPanel Grid(int columns) => new()
    {
        Dock = DockStyle.Fill, ColumnCount = columns, Margin = new Padding(0), Padding = new Padding(0),
        BackColor = Color.Transparent
    };

    private void InitializeComponent()
    {
        Text = "Critical Nodes — C# / .NET";
        Font = new Font("Segoe UI", 9.5f);
        ForeColor = Theme.Navy;
        BackColor = Theme.Background;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        MinimumSize = new Size(1180, 720);
        ClientSize = new Size(1460, 880);
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        Icon = CreateIcon();

        var root = Grid(1);
        root.RowCount = 3;
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.Controls.Add(BuildHeader(), 0, 0);
        var body = Grid(3);
        body.Padding = new Padding(16, 14, 16, 12);
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        body.Controls.Add(BuildLeft(), 0, 0);
        var center = BuildCenter(); center.Margin = new Padding(12, 0, 12, 0);
        body.Controls.Add(center, 1, 0);
        body.Controls.Add(BuildRight(), 2, 0);
        root.Controls.Add(body, 0, 1);
        var status = new StatusStrip { Dock = DockStyle.Fill, BackColor = Color.White, SizingGrip = false, Margin = new Padding(0) };
        statusLabel.ForeColor = Theme.Muted; clockLabel.ForeColor = Theme.Muted;
        status.Items.AddRange([statusLabel, clockLabel]);
        root.Controls.Add(status, 0, 2);
        Controls.Add(root);
        clockTimer.Tick += (_, _) => clockLabel.Text = DateTime.Now.ToString("dd MMM yyyy    HH:mm:ss");
        clockTimer.Start();
        clockLabel.Text = DateTime.Now.ToString("dd MMM yyyy    HH:mm:ss");
    }

    private Control BuildHeader()
    {
        var header = Grid(3); header.BackColor = Theme.Navy; header.Padding = new Padding(20, 12, 20, 12);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var logo = Theme.Label("CN", 13, true, Color.White);
        logo.AutoSize = false; logo.Size = new Size(42, 42); logo.BackColor = Theme.Accent; logo.TextAlign = ContentAlignment.MiddleCenter;
        header.Controls.Add(logo, 0, 0);
        var title = Vertical(); title.AutoScroll = false;
        var name = Theme.Label("Critical Nodes", 17, true, Color.White); name.Margin = new Padding(0);
        title.Controls.Add(name);
        title.Controls.Add(Theme.Label("Network connectivity analysis", 9, false, Theme.Isolated));
        header.Controls.Add(title, 1, 0);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, BackColor = Theme.Navy };
        Button open = HeaderButton("Open", 76, (_, _) => OpenNetwork());
        Button save = HeaderButton("Save", 76, (_, _) => SaveNetwork());
        Button export = HeaderButton("Export to Excel", 130, (_, _) => ExportWorkbook());
        Button about = HeaderButton("About", 76, (_, _) => ShowAbout());
        actions.Controls.AddRange([open, save, export, about]);
        header.Controls.Add(actions, 2, 0);
        return header;
    }
    private static Button HeaderButton(string text, int width, EventHandler click)
    {
        var b = Theme.Button(text, click); b.Width = width; b.Margin = new Padding(8, 7, 0, 0);
        b.BackColor = Theme.Navy; b.ForeColor = Color.FromArgb(226, 232, 240); b.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59); return b;
    }

    private Control BuildLeft()
    {
        var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(0) };
        var flow = Vertical();
        flow.Controls.Add(Theme.Label("Network", 11, true));
        flow.Controls.Add(Theme.Label("Area, size and radio range", 9, false, Theme.Muted));
        var form = new TableLayoutPanel { Width = 226, Height = 144, ColumnCount = 2, RowCount = 4, Margin = new Padding(0, 3, 0, 10) };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        string[] captions = ["Width (px)", "Height (px)", "Number of nodes", "Transmission range"];
        NumericUpDown[] inputs = [widthField, heightField, countField, rangeField];
        for (int i = 0; i < 4; i++)
        {
            form.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            var label = Theme.Label(captions[i], 9, false, Theme.Muted); label.Anchor = AnchorStyles.Left;
            form.Controls.Add(label, 0, i); inputs[i].Dock = DockStyle.Fill; inputs[i].Anchor = AnchorStyles.Left | AnchorStyles.Right; form.Controls.Add(inputs[i], 1, i);
        }
        flow.Controls.Add(form);
        generateButton = Theme.Button("Generate random network", (_, _) => Generate(), true); generateButton.Width = 226;
        applyButton = Theme.Button("Apply area and range", (_, _) => ApplySettings()); applyButton.Width = 226;
        flow.Controls.Add(generateButton); flow.Controls.Add(applyButton);
        var selectedTitle = Theme.Label("Selected node", 11, true); selectedTitle.Margin = new Padding(0, 12, 0, 8); flow.Controls.Add(selectedTitle);
        flow.Controls.Add(Remember("nodeName", Theme.Label("Node 1", 17, true)));
        var chip = Remember("chip", Theme.Label("", 9, true)); chip.Padding = new Padding(8, 4, 8, 4); flow.Controls.Add(chip);
        foreach (string key in new[] { "position", "range", "degree" }) flow.Controls.Add(Remember(key, Theme.Label("", 9.5f)));
        for (int h = 1; h <= 3; h++)
        {
            flow.Controls.Add(Theme.Label($"{h}-hop neighbors", 9, false, Theme.Muted));
            var neighborText = Remember($"hop{h}", Theme.Label("none", 9));
            neighborText.AutoSize = false; neighborText.Size = new Size(220, 30); neighborText.AutoEllipsis = true;
            flow.Controls.Add(neighborText);
        }
        var note = Theme.Label("Click a node or select a table row.\nDrag nodes to update the analysis.\nEdit X, Y or Range in the table.", 8.5f, false, Theme.Muted);
        note.Margin = new Padding(0, 8, 0, 0); flow.Controls.Add(note);
        card.Controls.Add(flow);
        return card;
    }

    private Control BuildCenter()
    {
        var center = Grid(1); center.RowCount = 2;
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 62)); center.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
        var view = new Card { Dock = DockStyle.Fill, Padding = new Padding(12) };
        var layout = Grid(1); layout.RowCount = 3;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        var top = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(Theme.Label("Network view", 11, true), 0, 0);
        fitCheck.ForeColor = Theme.Muted; fitCheck.Font = new Font("Segoe UI", 9); fitCheck.CheckedChanged += (_, _) => UpdateCanvasSize();
        top.Controls.Add(fitCheck, 1, 0); layout.Controls.Add(top, 0, 0);
        viewport.Dock = DockStyle.Fill; viewport.AutoScroll = true; viewport.BackColor = Color.FromArgb(248, 250, 252); viewport.Margin = new Padding(0);
        canvas.Dock = DockStyle.Fill; canvas.Network = network; viewport.Controls.Add(canvas);
        viewport.Resize += (_, _) => UpdateCanvasSize();
        canvas.NodeSelected += SelectNode;
        canvas.NodeMoved += (id, x, y) => { var n = network.Nodes[id - 1]; if (n.X == x && n.Y == y) return; n.X = x; n.Y = y; dirty = true; AnalyzeAll(); };
        layout.Controls.Add(viewport, 0, 1);
        var legend = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 5, 0, 0) };
        foreach (var (text, color) in new[] { ("● Critical", Theme.Critical), ("● Intermediate", Theme.Normal), ("● Leaf", Theme.Leaf), ("● Isolated", Theme.Isolated) })
        { var l = Theme.Label(text, 8.5f, false, color); l.Margin = new Padding(0, 0, 12, 0); legend.Controls.Add(l); }
        layout.Controls.Add(legend, 0, 2); view.Controls.Add(layout);
        center.Controls.Add(view, 0, 0);
        var table = new Card { Dock = DockStyle.Fill, Padding = new Padding(6), Margin = new Padding(0) };
        tabs.Dock = DockStyle.Fill; tabs.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        var nodesPage = new TabPage("Nodes") { BackColor = Color.White, Padding = new Padding(0) };
        var connectionsPage = new TabPage("Connections") { BackColor = Color.White, Padding = new Padding(0) };
        ConfigureGrid(); nodesPage.Controls.Add(nodesGrid);
        connectionsList.Dock = DockStyle.Fill; connectionsList.BorderStyle = BorderStyle.None; connectionsList.Font = new Font("Segoe UI", 9.5f);
        connectionsList.ItemHeight = 26; connectionsList.HorizontalScrollbar = true; connectionsPage.Controls.Add(connectionsList);
        tabs.TabPages.AddRange([nodesPage, connectionsPage]); table.Controls.Add(tabs); center.Controls.Add(table, 0, 1);
        return center;
    }

    private void ConfigureGrid()
    {
        nodesGrid.Dock = DockStyle.Fill; nodesGrid.BackgroundColor = Color.White; nodesGrid.BorderStyle = BorderStyle.None;
        nodesGrid.AllowUserToAddRows = false; nodesGrid.AllowUserToDeleteRows = false; nodesGrid.AllowUserToResizeRows = false;
        nodesGrid.RowHeadersVisible = false; nodesGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; nodesGrid.MultiSelect = false;
        nodesGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None; nodesGrid.CellBorderStyle = DataGridViewCellBorderStyle.None;
        nodesGrid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; nodesGrid.EnableHeadersVisualStyles = false;
        nodesGrid.ColumnHeadersHeight = 34; nodesGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        nodesGrid.RowTemplate.Height = 30; nodesGrid.Font = new Font("Segoe UI", 9);
        nodesGrid.DefaultCellStyle.ForeColor = Theme.Navy; nodesGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
        nodesGrid.DefaultCellStyle.SelectionForeColor = Theme.Navy; nodesGrid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
        nodesGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
        nodesGrid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Background; nodesGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        nodesGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        string[] headings = ["ID", "X", "Y", "Range", "Connected", "Degree", "Critical", "1-Hop", "2-Hop", "3-Hop"];
        int[] widths = [42, 64, 64, 68, 84, 62, 65, 61, 61, 61];
        for (int i = 0; i < headings.Length; i++)
        {
            var col = new DataGridViewTextBoxColumn { Name = headings[i], HeaderText = headings[i], Width = widths[i], ReadOnly = i < 1 || i > 3, SortMode = DataGridViewColumnSortMode.NotSortable };
            if (i >= 1 && i <= 3) col.ToolTipText = "Editable — enter a non-negative number to recalculate the network.";
            nodesGrid.Columns.Add(col);
        }
        nodesGrid.SelectionChanged += (_, _) => { if (!busy && nodesGrid.CurrentRow is not null) SelectNode(nodesGrid.CurrentRow.Index + 1); };
        nodesGrid.CellValidating += ValidateCell;
        nodesGrid.CellEndEdit += (_, e) => { if (e.RowIndex >= 0) nodesGrid.Rows[e.RowIndex].ErrorText = ""; };
        nodesGrid.CellValueChanged += GridChanged;
        nodesGrid.DataError += (_, e) => { e.ThrowException = false; statusLabel.Text = "Invalid value. Enter a non-negative number."; };
    }

    private Control BuildRight()
    {
        var flow = Vertical(); flow.AutoScroll = true;
        var kpis = new TableLayoutPanel { Width = 310, Height = 192, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 0, 0, 12) };
        kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        kpis.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); kpis.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        var definitions = new[] { ("avg", "Avg. node degree", Theme.Accent), ("leaf", "Leaf nodes", Theme.Leaf), ("critical", "Critical nodes", Theme.Critical), ("non", "Non-critical nodes", Theme.Normal) };
        for (int i = 0; i < 4; i++)
        {
            var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(12), Margin = new Padding(i % 2 == 0 ? 0 : 6, i >= 2 ? 6 : 0, i % 2 == 0 ? 6 : 0, 0) };
            var contents = Vertical(); contents.AutoScroll = false;
            var d = definitions[i]; var val = Remember(d.Item1, Theme.Label("0", 25, true, d.Item3)); val.Margin = new Padding(0);
            contents.Controls.Add(val); contents.Controls.Add(Theme.Label(d.Item2, 8.5f, false, Theme.Muted)); card.Controls.Add(contents);
            kpis.Controls.Add(card, i % 2, i / 2);
        }
        flow.Controls.Add(kpis);
        var breakdown = new Card { Width = 310, Height = 176 };
        var breakdownLayout = Grid(1); breakdownLayout.RowCount = 2;
        breakdownLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); breakdownLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        breakdownLayout.Controls.Add(Theme.Label("Breakdown by method", 11, true), 0, 0);
        var metrics = Grid(5); metrics.RowCount = 4;
        metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 94));
        for (int c = 0; c < 4; c++) metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        string[] heads = ["", "Global", "1-hop", "2-hop", "3-hop"];
        for (int c = 0; c < 5; c++) { var l = Theme.Label(heads[c], 8, true, Theme.Muted); l.Anchor = AnchorStyles.Right; metrics.Controls.Add(l, c, 0); }
        string[] names = ["Critical", "Non-critical", "Intermediate"];
        for (int r = 0; r < 3; r++)
        {
            var title = Theme.Label(names[r], 9, false, Theme.Muted); title.Anchor = AnchorStyles.Left; metrics.Controls.Add(title, 0, r + 1);
            for (int c = 0; c < 4; c++) { var l = Remember($"metric{r}{c}", Theme.Label("0", 9)); l.Anchor = AnchorStyles.Right; metrics.Controls.Add(l, c + 1, r + 1); }
        }
        breakdownLayout.Controls.Add(metrics, 0, 1); breakdown.Controls.Add(breakdownLayout); flow.Controls.Add(breakdown);
        var accuracy = new Card { Width = 310, Height = 187 };
        var acc = Grid(1); acc.RowCount = 3;
        acc.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); acc.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); acc.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        acc.Controls.Add(Theme.Label("Detection accuracy", 11, true), 0, 0);
        acc.Controls.Add(Theme.Label("Compared with the global result", 8.5f, false, Theme.Muted), 0, 1);
        var rows = Grid(3); rows.RowCount = 3;
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50)); rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
        for (int h = 0; h < 3; h++)
        {
            rows.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3333f));
            var l = Theme.Label($"{h + 1}-hop", 9, false, Theme.Muted); l.Anchor = AnchorStyles.Left; rows.Controls.Add(l, 0, h);
            bars[h].Dock = DockStyle.Fill; rows.Controls.Add(bars[h], 1, h);
            var pct = Remember($"accuracy{h}", Theme.Label("0%", 9)); pct.Anchor = AnchorStyles.Right; rows.Controls.Add(pct, 2, h);
        }
        acc.Controls.Add(rows, 0, 2); accuracy.Controls.Add(acc); flow.Controls.Add(accuracy);
        var hint = Theme.Label("Original Ring calculation rules\nTXT / DBF compatible • Excel-free export", 8.5f, false, Theme.Muted); hint.Margin = new Padding(4, 4, 0, 0); flow.Controls.Add(hint);
        return flow;
    }

    private static Icon CreateIcon()
    {
        using var bitmap = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.Accent);
            using var pen = new Pen(Color.White, 3); using var brush = new SolidBrush(Color.White);
            g.DrawLine(pen, 18, 44, 32, 20); g.DrawLine(pen, 32, 20, 47, 44); g.DrawLine(pen, 18, 44, 47, 44);
            g.FillEllipse(brush, 12, 38, 12, 12); g.FillEllipse(brush, 26, 14, 12, 12); g.FillEllipse(brush, 41, 38, 12, 12);
        }
        IntPtr handle = bitmap.GetHicon();
        try { using var temp = Icon.FromHandle(handle); return (Icon)temp.Clone(); }
        finally { DestroyIcon(handle); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
