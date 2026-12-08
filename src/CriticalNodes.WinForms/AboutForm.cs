namespace CriticalNodes.WinForms;

internal sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About Critical Nodes"; StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(590, 350); FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; BackColor = Theme.Background; AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10); ForeColor = Theme.Navy;
        var header = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Theme.Navy, Padding = new Padding(24, 20, 24, 16) };
        var title = Theme.Label("Critical Nodes", 20, true, Color.White); title.Dock = DockStyle.Fill;
        header.Controls.Add(title);
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 20, 24, 16), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        body.Controls.Add(Theme.Label("Network connectivity analysis", 12, true));
        var description = Theme.Label("Finds the nodes whose removal splits a wireless network,\ncomparing the global result with 1-hop, 2-hop and 3-hop rules.", 10); description.Margin = new Padding(0, 0, 0, 20); body.Controls.Add(description);
        body.Controls.Add(Theme.Label("©2026 AppOne Microservices UK Limited. All rights reserved.", 10));
        body.Controls.Add(Theme.Label("info@app-one.co.uk", 9, false, Theme.Muted));
        body.Controls.Add(Theme.Label("C# / .NET 10 WinForms port of the Ring / RingQt application.", 9.5f));
        body.Controls.Add(Theme.Label("MIT License · No Ring, Qt or Microsoft Excel required.", 9, false, Theme.Muted));
        var close = Theme.Button("Close", (_, _) => Close(), true); close.Width = 100; close.Margin = new Padding(0, 14, 0, 0); close.DialogResult = DialogResult.OK;
        body.Controls.Add(close); AcceptButton = close; CancelButton = close;
        Controls.Add(body); Controls.Add(header);
    }
}
