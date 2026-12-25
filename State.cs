using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using System.Xml.Linq;
using Microsoft.Win32;

partial class Studio {
    static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WallpaperStudio");
    static readonly string StateFile = Path.Combine(DataDir, "settings.xml");

    static XElement ReadState() {
        try { if (File.Exists(StateFile)) return XElement.Load(StateFile); } catch { }
        return new XElement("state");
    }
    static void WriteState(XElement x) { Directory.CreateDirectory(DataDir); x.Save(StateFile); }

    static Bitmap LoadCopy(string file) {
        try { using (var img = Image.FromFile(file)) return new Bitmap(img); } catch { return null; }
    }

    // Saves every monitor's editable settings plus a private copy of its unedited image
    void SaveDesigns() {
        var x = ReadState(); x.Elements("monitor").Remove();
        for (int i = 0; i < all.Length; i++) {
            var m = new XElement("monitor", new XAttribute("name", all[i].screen.DeviceName));
            foreach (var f in typeof(Cfg).GetFields()) {
                if (f.Name == "screen" || f.Name == "src") continue;
                object v = f.GetValue(all[i]);
                string t = v is PointF
                    ? ((PointF)v).X.ToString(CultureInfo.InvariantCulture) + " " + ((PointF)v).Y.ToString(CultureInfo.InvariantCulture)
                    : System.ComponentModel.TypeDescriptor.GetConverter(f.FieldType).ConvertToInvariantString(v);
                m.SetAttributeValue(f.Name, t);
            }
            if (all[i].src != null) {
                Directory.CreateDirectory(DataDir);
                all[i].src.Save(Path.Combine(DataDir, "source_" + i + ".png"), ImageFormat.Png);
                m.SetAttributeValue("image", "source_" + i + ".png");
            }
            x.Add(m);
        }
        WriteState(x);
    }

    void Restore(bool incoming) {
        var current = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string ?? "";
        bool ours = string.Equals(current, Path.Combine(DataDir, "wallpaper.bmp"), StringComparison.OrdinalIgnoreCase);
        // Wallpaper was changed outside this app: edit that picture instead
        if (!incoming && !ours && File.Exists(current)) {
            var b = LoadCopy(current);
            if (b != null) { foreach (var c in all) c.src = b; return; }
        }
        var x = ReadState();
        foreach (var c in all)
            foreach (var m in x.Elements("monitor")) {
                if ((string)m.Attribute("name") != c.screen.DeviceName) continue;
                try {
                    foreach (var f in typeof(Cfg).GetFields()) {
                        var t = (string)m.Attribute(f.Name);
                        if (t == null) continue;
                        if (f.FieldType == typeof(PointF)) {
                            var p = t.Split(' ');
                            f.SetValue(c, new PointF(float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture)));
                        } else f.SetValue(c, System.ComponentModel.TypeDescriptor.GetConverter(f.FieldType).ConvertFromInvariantString(t));
                    }
                    var img = (string)m.Attribute("image");
                    if (img != null) c.src = LoadCopy(Path.Combine(DataDir, img));
                } catch { }
            }
        var any = Array.Find(all, q => q.src != null);
        var fallback = any != null ? any.src : (!incoming && File.Exists(current) ? LoadCopy(current) : null);
        foreach (var c in all) if (c.src == null) c.src = fallback;
    }

    void AppearanceControls() {
        var x = ReadState();
        Theme.Dark = (bool?)x.Attribute("dark") ?? true;
        Theme.Accent = Color.FromArgb((int?)x.Attribute("accent") ?? Theme.DefaultAccent.ToArgb());
        Theme.Panel = Color.FromArgb((int?)x.Attribute("panel") ?? 0);
        Label("Appearance");
        var dark = new Toggle { Text = "Dark mode", Checked = Theme.Dark, Width = 210, Height = 30 };
        dark.CheckedChanged += delegate { Theme.Dark = dark.Checked; Theme.Panel = Color.FromArgb(0); SaveLook(); };
        side.Controls.Add(dark);
        Button("Accent color...", delegate { var c = Theme.Accent; Pick(ref c); Theme.Accent = c; SaveLook(); });
        Button("Panel color...", delegate { var c = Theme.Side; Pick(ref c); Theme.Panel = c; SaveLook(); });
        Button("Reset colors", delegate { Theme.Accent = Theme.DefaultAccent; Theme.Panel = Color.FromArgb(0); SaveLook(); });
    }

    void SaveLook() {
        var x = ReadState();
        x.SetAttributeValue("dark", Theme.Dark);
        x.SetAttributeValue("accent", Theme.Accent.ToArgb());
        x.SetAttributeValue("panel", Theme.Panel.ToArgb());
        try { WriteState(x); } catch (Exception ex) { MessageBox.Show(ex.Message); }
        ApplyLook();
    }

    void ApplyLook() {
        BackColor = view.BackColor = Theme.Back; ForeColor = Theme.Ink; side.BackColor = Theme.Side;
        Recolor(side);
        if (IsHandleCreated) Theme.Window(this, side);
        Invalidate(true);
    }
    static void Recolor(Control parent) {
        foreach (Control c in parent.Controls) {
            if (c is TextBox || c is ComboBox || c is NumericUpDown) { c.BackColor = Theme.Field; c.ForeColor = Theme.Ink; }
            else { c.ForeColor = Theme.Ink; Recolor(c); }
        }
    }
}
