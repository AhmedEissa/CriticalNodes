using System.Drawing.Drawing2D;
using CriticalNodes.Core;

namespace CriticalNodes.WinForms;

internal static class Theme
{
    public static readonly Color Navy = Color.FromArgb(15, 23, 42);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color Critical = Color.FromArgb(239, 68, 68);
    public static readonly Color Leaf = Color.FromArgb(245, 158, 11);
    public static readonly Color Normal = Color.FromArgb(16, 185, 129);
    public static readonly Color Isolated = Color.FromArgb(148, 163, 184);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Background = Color.FromArgb(241, 245, 249);
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static string Kind(Node n) => n.Degree == 0 ? "Isolated" : n.Critical ? "Critical" : n.Degree == 1 ? "Leaf" : "Intermediate";
    public static Color NodeColor(Node n) => n.Degree == 0 ? Isolated : n.Critical ? Critical : n.Degree == 1 ? Leaf : Normal;
    public static Label Label(string text, float size = 9.5f, bool bold = false, Color? color = null) => new()
    {
        Text = text, AutoSize = true, ForeColor = color ?? Navy,
        Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
        Margin = new Padding(0, 0, 0, 8), BackColor = Color.Transparent
    };
    public static Button Button(string text, EventHandler action, bool primary = false)
    {
        var b = new Button { Text = text, AutoSize = false, Height = 34, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Navy,
            Font = new Font("Segoe UI", 9, primary ? FontStyle.Bold : FontStyle.Regular),
            Cursor = Cursors.Hand, Margin = new Padding(0, 0, 0, 8), UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderColor = primary ? Accent : Border;
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(29, 78, 216) : Background;
        b.Click += action;
        return b;
    }
}

internal sealed class Card : Panel
{
    public Card()
    {
        DoubleBuffered = true;
        BackColor = Color.White;
        Padding = new Padding(16);
        Margin = new Padding(0, 0, 0, 12);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

internal sealed class AccuracyBar : Control
{
    private double value;
    [System.ComponentModel.DefaultValue(0d)]
    public double Value { get => value; set { this.value = Math.Clamp(value, 0, 100); Invalidate(); } }
    public AccuracyBar() { DoubleBuffered = true; Height = 12; BackColor = Color.White; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var bg = new SolidBrush(Theme.Border);
        using var fg = new SolidBrush(Theme.Accent);
        e.Graphics.FillRectangle(bg, 0, 3, Width, 7);
        e.Graphics.FillRectangle(fg, 0, 3, (float)(Width * Value / 100), 7);
    }
}
