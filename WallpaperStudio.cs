using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Studio : Form {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(int a, int p, string v, int f);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);

    static readonly string[] Exts = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" };
    class Cfg {
        public object Clone() { return MemberwiseClone(); }
        public Screen screen; public Bitmap src;
        public int zoom = 100, cols = 1, rows = 1, gap = 0, bw = 24;
        public bool mono, above = true;
        public string text = "", style = "None";
        public Font font = new Font("Segoe UI", 48, FontStyle.Bold);
        public Color textColor = Color.White, borderColor = Color.Gold;
        public PointF pan = new PointF(.5f, .5f), textPos = new PointF(.5f, .5f);
    }
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    Cfg[] all; Cfg cur; bool loading; ComboBox monitor;
    readonly PictureBox view = new PictureBox();
    readonly FlowLayoutPanel side = new FlowLayoutPanel();
    Slider zoom; NumericUpDown cols, rows, gap, bw;
    CheckBox mono, above; ComboBox style; TextBox text;
    Point last;

    [STAThread]
    static void Main(string[] args) {
        try { if (!SetProcessDpiAwarenessContext(new IntPtr(-3))) SetProcessDPIAware(); }
        catch (EntryPointNotFoundException) { SetProcessDPIAware(); }
        Application.EnableVisualStyles();
        if (args.Length > 0 && args[0] == "/install") { Register(true); return; }
        if (args.Length > 0 && args[0] == "/uninstall") { Register(false); return; }
        Application.Run(new Studio(args.Length > 0 ? args[0] : null));
    }

    // Overrides Explorer's built-in verb for the current user only (no admin needed)
    static void Register(bool on) {
        foreach (string ext in Exts) {
            string key = @"Software\Classes\SystemFileAssociations\" + ext + @"\shell\setdesktopwallpaper";
            if (on) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key + @"\command")) {
                k.SetValue("", "\"" + Application.ExecutablePath + "\" \"%1\"");
                k.SetValue("DelegateExecute", "");
            }
            else Registry.CurrentUser.DeleteSubKeyTree(key, false);
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        MessageBox.Show(on ? "Installed. Right-click an image > Set as desktop background." : "Removed. Windows default restored.");
    }

    Studio(string path) {
        Text = "Wallpaper Studio"; var area = Screen.PrimaryScreen.WorkingArea;
        ClientSize = new Size(Math.Min(1100, area.Width - 40), Math.Min(760, area.Height - 60));
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; Font = new Font("Segoe UI", 9); BackColor = Theme.Back; ForeColor = Theme.Ink;
        side.BackColor = Theme.Side; StartPosition = FormStartPosition.CenterScreen;
        side.Dock = DockStyle.Right; side.Width = 250; side.AutoScroll = true; side.Padding = new Padding(10);
        side.FlowDirection = FlowDirection.TopDown; side.WrapContents = false;
        view.Dock = DockStyle.Fill; view.BackColor = Theme.Back; view.Padding = new Padding(16); view.SizeMode = PictureBoxSizeMode.Zoom;
        Controls.Add(view); Controls.Add(side);

        all = Array.ConvertAll(Screen.AllScreens, x => new Cfg { screen = x });
        cur = all[Math.Max(0, Array.FindIndex(all, x => x.screen.Primary))];
        Label("Monitor to edit");
        monitor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
        for (int i = 0; i < all.Length; i++) {
            var sc = all[i].screen;
            monitor.Items.Add((i + 1) + ": " + sc.Bounds.Width + " x " + sc.Bounds.Height + (sc.Primary ? " (main)" : ""));
        }
        monitor.SelectedIndex = Array.IndexOf(all, cur);
        monitor.SelectedIndexChanged += delegate { cur = all[monitor.SelectedIndex]; LoadControls(); };
        monitor.FlatStyle = FlatStyle.Flat; side.Controls.Add(new Box(monitor));
        Button("Open image for this monitor...", delegate { Open(null); });
        Button("Copy this design to all monitors", delegate {
            for (int i = 0; i < all.Length; i++) {
                if (all[i] == cur) continue;
                var copy = (Cfg)cur.Clone(); copy.screen = all[i].screen; all[i] = copy;
            }
        });
        Label("Zoom (drag preview to move crop)");
        zoom = new Slider { Minimum = 100, Maximum = 500, Value = 100, Width = 210 };
        zoom.ValueChanged += Changed; side.Controls.Add(zoom);
        cols = Number("Grid columns", 1, 12, 1);
        rows = Number("Grid rows", 1, 12, 1);
        gap = Number("Grid gap (px)", 0, 100, 0);
        mono = Check("Monochrome", false);
        Label("Text (right-click preview to place)");
        text = new TextBox { BorderStyle = BorderStyle.None, Multiline = true, Width = 210, Height = 50 }; text.TextChanged += Changed; side.Controls.Add(new Box(text));
        Button("Font...", delegate {
            using (var d = new FontDialog { Font = cur.font }) if (d.ShowDialog() == DialogResult.OK) { cur.font = d.Font; Redraw(); }
        });
        Button("Text color...", delegate { Pick(ref cur.textColor); });
        Label("Border style");
        style = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Width = 210 };
        style.Items.AddRange(new object[] { "None", "Solid", "Double", "Dashed", "Dotted", "Rounded", "Fade" });
        style.SelectedIndex = 0; style.SelectedIndexChanged += Changed; side.Controls.Add(new Box(style));
        bw = Number("Border width (px)", 1, 200, 24);
        Button("Border color...", delegate { Pick(ref cur.borderColor); });
        above = Check("Keep border above taskbar", true);
        Button("Save as PNG...", delegate {
            using (var d = new SaveFileDialog { Filter = "PNG|*.png" })
                if (cur.src != null && d.ShowDialog() == DialogResult.OK) using (var b = Compose()) b.Save(d.FileName, ImageFormat.Png);
        });
        Button("SET AS WALLPAPER", delegate { Apply(); });

        AppearanceControls(); ApplyLook();
        view.MouseDown += delegate(object s, MouseEventArgs e) { last = e.Location; if (e.Button == MouseButtons.Right) PlaceText(e.Location); };
        view.MouseMove += delegate(object s, MouseEventArgs e) {
            if (e.Button == MouseButtons.Right) PlaceText(e.Location);
            if (e.Button != MouseButtons.Left || cur.src == null) return;
            cur.pan.X = Clamp(cur.pan.X - (e.X - last.X) / 300f);
            cur.pan.Y = Clamp(cur.pan.Y - (e.Y - last.Y) / 300f);
            last = e.Location; Redraw();
        };
        view.MouseWheel += delegate(object s, MouseEventArgs e) { Wheel(e.Delta); };
        view.MouseEnter += delegate { view.Focus(); };
        view.Resize += Changed;
        Restore(path != null); LoadControls();
        if (path != null) Open(path);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.Window(this, side); }
    void Wheel(int d) { zoom.Value = Math.Max(zoom.Minimum, Math.Min(zoom.Maximum, zoom.Value + d / 12)); }
    static float Clamp(float v) { return Math.Max(0, Math.Min(1, v)); }
    void Label(string t) { side.Controls.Add(new Label { Text = t, AutoSize = true, Margin = new Padding(3, 8, 3, 2) }); }
    void Button(string t, EventHandler h) { var b = new RoundButton { Text = t, Width = 210, Height = 34, Primary = t == "SET AS WALLPAPER" }; b.Click += h; side.Controls.Add(b); }
    NumericUpDown Number(string t, int min, int max, int v) {
        Label(t); var n = new NumericUpDown { BorderStyle = BorderStyle.None, Minimum = min, Maximum = max, Value = v, Width = 210 };
        n.ValueChanged += Changed; side.Controls.Add(new Box(n)); return n;
    }
    CheckBox Check(string t, bool v) { var c = new Toggle { Text = t, Checked = v, Width = 210, Height = 30 }; c.CheckedChanged += Changed; side.Controls.Add(c); return c; }
    void Changed(object s, EventArgs e) { Redraw(); }
    void Pick(ref Color c) { using (var d = new ColorDialog { Color = c, FullOpen = true }) if (d.ShowDialog() == DialogResult.OK) { c = d.Color; Redraw(); } }

    void Open(string path) {
        if (path == null) using (var d = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff" }) {
            if (d.ShowDialog() != DialogResult.OK) return; path = d.FileName;
        }
        try {
            using (var img = Image.FromFile(path)) {
                if (Array.IndexOf(img.PropertyIdList, 0x0112) >= 0) { // camera rotation
                    int o = img.GetPropertyItem(0x0112).Value[0];
                    if (o == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone);
                    if (o == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone);
                    if (o == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
                }
                cur.src = new Bitmap(img);
            }
            cur.pan = new PointF(.5f, .5f); zoom.Value = 100;
            foreach (var c in all) if (c.src == null) c.src = cur.src;
            Redraw();
        } catch (Exception ex) { MessageBox.Show("Could not open image: " + ex.Message); }
    }

    void PlaceText(Point p) {
        if (view.Image == null) return;
        float k = Math.Min((view.Width - 32f) / view.Image.Width, (view.Height - 32f) / view.Image.Height);
        cur.textPos.X = Clamp((p.X - (view.Width - view.Image.Width * k) / 2) / (view.Image.Width * k));
        cur.textPos.Y = Clamp((p.Y - (view.Height - view.Image.Height * k) / 2) / (view.Image.Height * k));
        Redraw();
    }

    void Store() {
        cur.zoom = zoom.Value; cur.cols = (int)cols.Value; cur.rows = (int)rows.Value;
        cur.gap = (int)gap.Value; cur.bw = (int)bw.Value; cur.mono = mono.Checked;
        cur.above = above.Checked; cur.text = text.Text; cur.style = (string)style.SelectedItem;
    }
    void LoadControls() {
        loading = true;
        zoom.Value = cur.zoom; cols.Value = cur.cols; rows.Value = cur.rows;
        gap.Value = cur.gap; bw.Value = cur.bw; mono.Checked = cur.mono;
        above.Checked = cur.above; text.Text = cur.text; style.SelectedItem = cur.style;
        loading = false; Redraw();
    }

    void Redraw() {
        if (loading || above == null) return;
        Store();
        var old = view.Image; view.Image = null;
        if (cur.src != null && view.Width > 40 && view.Height > 40) {
            var size = cur.screen.Bounds.Size;
            view.Image = Render(cur, Math.Min(1f, Math.Min((view.Width - 32f) / size.Width, (view.Height - 32f) / size.Height)));
        }
        if (old != null) old.Dispose();
    }

    // All monitors on one canvas laid out like the Windows desktop
    Bitmap Compose() {
        var v = SystemInformation.VirtualScreen;
        var bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bmp))
            foreach (var c in all)
                using (var b = Render(c, 1f))
                    g.DrawImage(b, new Rectangle(c.screen.Bounds.X - v.X, c.screen.Bounds.Y - v.Y, b.Width, b.Height));
        return bmp;
    }

    // k = 1 renders at monitor resolution; smaller k is the preview
    Bitmap Render(Cfg o, float k) {
        var screen = o.screen.Bounds.Size; var src = o.src;
        int W = Math.Max(1, (int)(screen.Width * k)), H = Math.Max(1, (int)(screen.Height * k));
        var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(bmp))
        using (var ia = new ImageAttributes()) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            ia.SetWrapMode(WrapMode.TileFlipXY);
            if (o.mono) ia.SetColorMatrix(new ColorMatrix(new float[][] {
                new float[] {.299f,.299f,.299f,0,0}, new float[] {.587f,.587f,.587f,0,0},
                new float[] {.114f,.114f,.114f,0,0}, new float[] {0,0,0,1,0}, new float[] {0,0,0,0,1} }));

            int c = o.cols, r = o.rows;
            float space = o.gap * k, cw = (W - space * (c - 1)) / c, ch = (H - space * (r - 1)) / r;
            float sw = Math.Min(src.Width, src.Height * cw / ch) * 100f / o.zoom, sh = sw * ch / cw;
            float sx = (src.Width - sw) * o.pan.X, sy = (src.Height - sh) * o.pan.Y;
            for (int y = 0; y < r; y++)
                for (int x = 0; x < c; x++) {
                    float dx = x * (cw + space), dy = y * (ch + space);
                    var pts = new[] { new PointF(dx, dy), new PointF(dx + cw, dy), new PointF(dx, dy + ch) };
                    g.DrawImage(src, pts, new RectangleF(sx, sy, sw, sh), GraphicsUnit.Pixel, ia);
                }
            DrawBorder(g, o, W, H, k);
            if (o.text.Length > 0)
                using (var f = new Font(o.font.FontFamily, o.font.SizeInPoints * 96f / 72f * k, o.font.Style, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(o.textColor))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(o.text, f, b, new PointF(W * o.textPos.X, H * o.textPos.Y), sf);
        }
        return bmp;
    }

    void DrawBorder(Graphics g, Cfg o, int W, int H, float k) {
        string s = o.style; var borderColor = o.borderColor;
        if (s == "None") return;
        var area = new RectangleF(0, 0, W, H);
        if (o.above) {
            var wa = o.screen.WorkingArea; var sc = o.screen.Bounds;
            area = new RectangleF((wa.X - sc.X) * k, (wa.Y - sc.Y) * k, wa.Width * k, wa.Height * k);
        }
        float t = Math.Max(1, o.bw * k);
        if (s == "Fade") {
            int n = (int)Math.Ceiling(t);
            for (int i = 0; i < n; i++)
                using (var p = new Pen(Color.FromArgb(255 * (n - i) / n, borderColor)))
                    g.DrawRectangle(p, area.X + i, area.Y + i, area.Width - 2 * i - 1, area.Height - 2 * i - 1);
            return;
        }
        if (s == "Rounded") {
            var q = RectangleF.Inflate(area, -t, -t);
            float d = Math.Min(t * 3, Math.Min(q.Width, q.Height));
            using (var path = new GraphicsPath())
            using (var b = new SolidBrush(borderColor)) {
                path.AddRectangle(new RectangleF(0, 0, W, H));
                path.AddArc(q.X, q.Y, d, d, 180, 90); path.AddArc(q.Right - d, q.Y, d, d, 270, 90);
                path.AddArc(q.Right - d, q.Bottom - d, d, d, 0, 90); path.AddArc(q.X, q.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(b, path);
            }
            return;
        }
        float w = s == "Double" ? t / 3 : t;
        using (var p = new Pen(borderColor, w)) {
            if (s == "Dashed") p.DashStyle = DashStyle.Dash;
            if (s == "Dotted") p.DashStyle = DashStyle.Dot;
            Action<float> line = i => g.DrawRectangle(p, area.X + i, area.Y + i, area.Width - 2 * i, area.Height - 2 * i);
            line(w / 2);
            if (s == "Double") line(t - w / 2);
        }
    }

    void Apply() {
        if (cur.src == null) return;
        try {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WallpaperStudio");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "wallpaper.bmp");
            using (var b = Compose()) b.Save(file, ImageFormat.Bmp);
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true)) {
                k.SetValue("WallpaperStyle", "22"); k.SetValue("TileWallpaper", "0");
            }
            if (!SystemParametersInfo(20, 0, file, 3)) throw new Exception("Windows rejected the wallpaper.");
            SaveDesigns();
            Close();
        } catch (Exception ex) { MessageBox.Show(ex.Message); }
    }
}
