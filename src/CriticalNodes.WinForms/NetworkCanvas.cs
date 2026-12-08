using System.Drawing.Drawing2D;
using CriticalNodes.Core;

namespace CriticalNodes.WinForms;

internal sealed class NetworkCanvas : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Network? Network { get; set; }
    [System.ComponentModel.DefaultValue(1)]
    public int SelectedId { get; set; } = 1;
    [System.ComponentModel.DefaultValue(true)]
    public bool FitToView { get; set; } = true;
    public event Action<int>? NodeSelected;
    public event Action<int, double, double>? NodeMoved;
    private bool dragging;
    private float scale = 1, offsetX, offsetY;
    private PointF dragOffset;

    public NetworkCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.FromArgb(248, 250, 252);
        Cursor = Cursors.Hand;
        TabStop = true;
        AccessibleName = "Interactive wireless network. Click a node to select it and drag to reposition.";
    }

    private void Transform()
    {
        if (Network is null) return;
        scale = FitToView ? Math.Max(0.001f, Math.Min((ClientSize.Width - 16f) / Network.Settings.Width, (ClientSize.Height - 16f) / Network.Settings.Height)) : 1;
        offsetX = FitToView ? (ClientSize.Width - Network.Settings.Width * scale) / 2 : 0;
        offsetY = FitToView ? (ClientSize.Height - Network.Settings.Height * scale) / 2 : 0;
    }
    public Point NodeScreenPoint(int id)
    {
        Transform();
        var n = Network!.Nodes[id - 1];
        return new Point((int)Math.Round(offsetX + n.X * scale), (int)Math.Round(offsetY + n.Y * scale));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Network is null) return;
        Transform();
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(offsetX, offsetY);
        g.ScaleTransform(scale, scale);
        int w = Network.Settings.Width, h = Network.Settings.Height;
        using var white = new SolidBrush(Color.White);
        g.FillRectangle(white, 0, 0, w, h);
        using var grid = new Pen(Color.FromArgb(238, 242, 247), 1 / scale);
        // Limit grid lines for unusually large imported networks.
        int step = Math.Max(50, (int)(50 / scale / 50) * 50);
        for (int x = 0; x <= w; x += step) g.DrawLine(grid, x, 0, x, h);
        for (int y = 0; y <= h; y += step) g.DrawLine(grid, 0, y, w, y);
        using var border = new Pen(Color.FromArgb(203, 213, 225), 1 / scale);
        g.DrawRectangle(border, 0, 0, w - 1, h - 1);
        Node? selected = Network.Nodes.FirstOrDefault(n => n.Id == SelectedId);
        if (selected is not null && selected.Range > 0)
        {
            using var rangeFill = new SolidBrush(Color.FromArgb(26, Theme.Accent));
            using var rangePen = new Pen(Color.FromArgb(140, Theme.Accent), 1 / scale) { DashStyle = DashStyle.Dash };
            float r = (float)selected.Range;
            g.FillEllipse(rangeFill, (float)selected.X - r, (float)selected.Y - r, r * 2, r * 2);
            g.DrawEllipse(rangePen, (float)selected.X - r, (float)selected.Y - r, r * 2, r * 2);
        }
        var links = Network.GetAllConnections();
        foreach (bool highlight in new[] { false, true })
        {
            using var linkPen = new Pen(highlight ? Theme.Accent : Color.FromArgb(182, 194, 209), (highlight ? 2.5f : 1.5f) / scale);
            foreach (var (a, b) in links)
            {
                if ((a == SelectedId || b == SelectedId) != highlight) continue;
                var na = Network.Nodes[a - 1]; var nb = Network.Nodes[b - 1];
                g.DrawLine(linkPen, (float)na.X, (float)na.Y, (float)nb.X, (float)nb.Y);
            }
        }
        using var font = new Font("Segoe UI", 9, FontStyle.Bold);
        using var text = new SolidBrush(Color.White);
        using var outline = new Pen(Color.White, 2 / scale);
        using var ring = new Pen(Theme.Navy, 2.5f / scale);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float radius = Math.Max(14, 10 / scale);
        foreach (var n in Network.Nodes)
        {
            float x = (float)n.X, y = (float)n.Y;
            if (n.Id == SelectedId) g.DrawEllipse(ring, x - radius - 5 / scale, y - radius - 5 / scale, radius * 2 + 10 / scale, radius * 2 + 10 / scale);
            using var fill = new SolidBrush(Theme.NodeColor(n));
            var bounds = new RectangleF(x - radius, y - radius, radius * 2, radius * 2);
            g.FillEllipse(fill, bounds); g.DrawEllipse(outline, bounds);
            g.DrawString(n.Id.ToString(), font, text, bounds, format);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || Network is null) return;
        Focus(); Transform();
        double x = (e.X - offsetX) / scale, y = (e.Y - offsetY) / scale;
        double best = Math.Max(20, 14 / scale), dist = best;
        Node? hit = null;
        foreach (var n in Network.Nodes)
        {
            double d = Math.Sqrt((n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y));
            if (d <= dist) { hit = n; dist = d; }
        }
        if (hit is null) return;
        SelectedId = hit.Id;
        dragOffset = new PointF((float)(hit.X - x), (float)(hit.Y - y));
        dragging = true; Capture = true;
        NodeSelected?.Invoke(hit.Id); Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!dragging || Network is null) return;
        Transform();
        double x = Math.Clamp(Math.Round((e.X - offsetX) / scale + dragOffset.X), 0, Network.Settings.Width);
        double y = Math.Clamp(Math.Round((e.Y - offsetY) / scale + dragOffset.Y), 0, Network.Settings.Height);
        NodeMoved?.Invoke(SelectedId, x, y);
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); dragging = false; Capture = false; }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) dragging = false; }

    internal void SimulateDrag(int id, int dx, int dy)
    {
        Point p = NodeScreenPoint(id);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0));
        OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, p.X + dx, p.Y + dy, 0));
        OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, p.X + dx, p.Y + dy, 0));
    }
}
