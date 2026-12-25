using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Theme {
    public static bool Dark = true;
    public static readonly Color DefaultAccent = Color.FromArgb(99, 102, 241);
    public static Color Accent = DefaultAccent, Panel = Color.FromArgb(0); // alpha 0 = no custom panel color
    public static Color Side { get { return Panel.A > 0 ? Panel : Dark ? Color.FromArgb(32, 32, 38) : Color.FromArgb(250, 250, 252); } }
    static bool Night { get { return Side.GetBrightness() < .5f; } }
    public static Color Back { get { return Shade(Night ? -8 : -14); } }
    public static Color Field { get { return Shade(Night ? 18 : -18); } }
    public static Color Hover { get { return Shade(Night ? 36 : -40); } }
    public static Color Ink { get { return Night ? Color.FromArgb(235, 235, 240) : Color.FromArgb(28, 28, 34); } }
    public static Color On(Color c) { return c.GetBrightness() > .65f ? Color.Black : Color.White; }
    static Color Shade(int d) {
        Color c = Side;
        return Color.FromArgb(Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d)));
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

    // Dark title bar and rounded window corners; older Windows ignores these
    public static void Window(Form f, Control scroller) {
        int on = Night ? 1 : 0, round = 2;
        DwmSetWindowAttribute(f.Handle, 20, ref on, 4);
        DwmSetWindowAttribute(f.Handle, 33, ref round, 4);
        SetWindowTheme(scroller.Handle, Night ? "DarkMode_Explorer" : "Explorer", null);
    }
    public static void Fill(Graphics g, Color c, RectangleF r, float radius) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        using (var p = new GraphicsPath())
        using (var b = new SolidBrush(c)) {
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); g.FillPath(b, p);
        }
    }
}

class RoundButton : Button {
    public bool Primary; bool hover;
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);
        Color c = Primary ? (hover ? ControlPaint.Light(Theme.Accent, .2f) : Theme.Accent) : (hover || Focused ? Theme.Hover : Theme.Field);
        Theme.Fill(e.Graphics, c, new RectangleF(0, 0, Width - 1, Height - 1), 9);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Primary ? Theme.On(Theme.Accent) : Theme.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

class Toggle : CheckBox {
    public Toggle() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.Clear(Parent.BackColor);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 44, Height), Theme.Ink, TextFormatFlags.VerticalCenter);
        float y = (Height - 20) / 2f;
        Theme.Fill(g, Checked ? Theme.Accent : Theme.Hover, new RectangleF(Width - 40, y, 38, 20), 10);
        Theme.Fill(g, Checked ? Theme.On(Theme.Accent) : Color.White, new RectangleF(Width - (Checked ? 19 : 37), y + 3, 14, 14), 7);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
}

class Slider : Control {
    public int Minimum, Maximum; int value;
    public event EventHandler ValueChanged;
    public Slider() { DoubleBuffered = true; Height = 28; SetStyle(ControlStyles.Selectable, true); }
    public int Value {
        get { return value; }
        set {
            int v = Math.Max(Minimum, Math.Min(Maximum, value));
            if (v == this.value) return;
            this.value = v; Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }
    void Set(int x) { Value = Minimum + (int)((Maximum - Minimum) * (x - 8f) / (Width - 16)); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); Set(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Set(e.X); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        if (e.KeyCode == Keys.Left) Value -= 5;
        if (e.KeyCode == Keys.Right) Value += 5;
    }
    protected override void OnPaint(PaintEventArgs e) {
        float y = Height / 2f, x = 8 + (Width - 16f) * (value - Minimum) / Math.Max(1, Maximum - Minimum);
        Theme.Fill(e.Graphics, Theme.Field, new RectangleF(8, y - 3, Width - 16, 6), 3);
        Theme.Fill(e.Graphics, Theme.Accent, new RectangleF(8, y - 3, Math.Max(6, x - 8), 6), 3);
        Theme.Fill(e.Graphics, Theme.Ink, new RectangleF(x - 8, y - 8, 16, 16), 8);
    }
}

// Rounded background around a native input
class Box : Panel {
    public Box(Control c) {
        DoubleBuffered = true; Width = 210; Height = Math.Max(34, c.Height + 14);
        c.BackColor = Theme.Field; c.ForeColor = Theme.Ink;
        c.Width = 194; c.Location = new Point(8, (Height - c.Height) / 2);
        Controls.Add(c);
    }
    protected override void OnPaint(PaintEventArgs e) { Theme.Fill(e.Graphics, Theme.Field, new RectangleF(0, 0, Width - 1, Height - 1), 9); }
}
