using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace ProxyGen;

internal static class AppTheme
{
    public static readonly Color Navy = Color.FromArgb(10, 31, 68);
    public static readonly Color NavySoft = Color.FromArgb(17, 47, 94);
    public static readonly Color Blue = Color.FromArgb(0, 103, 192);
    public static readonly Color BlueHover = Color.FromArgb(0, 91, 171);
    public static readonly Color Cyan = Color.FromArgb(30, 207, 255);
    public static readonly Color Mint = Color.FromArgb(36, 220, 164);
    public static readonly Color Canvas = Color.FromArgb(243, 246, 250);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(222, 228, 236);
    public static readonly Color Text = Color.FromArgb(24, 32, 43);
    public static readonly Color Muted = Color.FromArgb(101, 112, 128);
    public static readonly Color Danger = Color.FromArgb(196, 43, 55);

    public static Font Display(float size, FontStyle style = FontStyle.Regular) =>
        NewFont("Segoe UI Variable Display", size, style);
    public static Font Body(float size, FontStyle style = FontStyle.Regular) =>
        NewFont("Segoe UI Variable Text", size, style);

    private static Font NewFont(string family, float size, FontStyle style)
    {
        try { return new Font(family, size, style, GraphicsUnit.Point); }
        catch { return new Font("Segoe UI", size, style, GraphicsUnit.Point); }
    }
}

internal class RoundedPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 16;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = AppTheme.Border;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int BorderWidth { get; set; } = 1;

    public RoundedPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Padding = new Padding(1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = ClientRectangle;
        rect.Width -= 1;
        rect.Height -= 1;
        using var path = Rounded(rect, Radius);
        using var fill = new SolidBrush(ForeColor);
        e.Graphics.FillPath(fill, path);
        if (BorderWidth > 0)
        {
            using var pen = new Pen(BorderColor, BorderWidth);
            e.Graphics.DrawPath(pen, path);
        }
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        using var path = Rounded(ClientRectangle, Radius);
        Region = new Region(path);
    }

    internal static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class FluentButton : Button
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 9;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color NormalColor { get; set; } = AppTheme.Blue;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = AppTheme.BlueHover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DisabledColor { get; set; } = Color.FromArgb(198, 205, 215);
    private bool _hovered;

    public FluentButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor = Color.White;
        Cursor = Cursors.Hand;
        Font = AppTheme.Body(9.5f, FontStyle.Bold);
        Height = 42;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
        var color = !Enabled ? DisabledColor : _hovered ? HoverColor : NormalColor;
        using var path = RoundedPanel.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var brush = new SolidBrush(color);
        e.Graphics.FillPath(brush, path);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class StatusOrb : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 45 };
    private float _phase;
    private bool _active;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => _active;
        set { _active = value; _timer.Enabled = value; Invalidate(); }
    }

    public StatusOrb()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = AppTheme.Navy;
        Size = new Size(70, 70);
        _timer.Tick += (_, _) => { _phase += .08f; Invalidate(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var pulse = Active ? (float)((Math.Sin(_phase) + 1) * 3) : 0;
        var halo = RectangleF.Inflate(new RectangleF(14, 14, 42, 42), pulse, pulse);
        using var haloBrush = new SolidBrush(Color.FromArgb(Active ? 34 : 18,
            Active ? AppTheme.Mint : Color.White));
        e.Graphics.FillEllipse(haloBrush, halo);
        using var outer = new SolidBrush(Color.FromArgb(Active ? 54 : 24,
            Active ? AppTheme.Mint : Color.White));
        e.Graphics.FillEllipse(outer, 18, 18, 34, 34);
        using var inner = new SolidBrush(Active ? AppTheme.Mint : Color.FromArgb(135, 153, 178));
        e.Graphics.FillEllipse(inner, 27, 27, 16, 16);
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        pevent.Graphics.Clear(AppTheme.Navy);
    }
}
