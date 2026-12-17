// Emergency 4 Launcher - single-file WinForms app (.NET Framework 4.x)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;

[assembly: AssemblyTitle("Emergency 4 Launcher")]
[assembly: AssemblyProduct("Emergency 4 Launcher")]
[assembly: AssemblyDescription("Launcher for Emergency 4 mods")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Em4Launcher
{
    // ------------------------------------------------------------------ settings
    public class GameInstall
    {
        public string Name { get; set; }
        public string ExePath { get; set; }
        public override string ToString() { return Name ?? ""; }
        [XmlIgnore] public string Folder { get { return Path.GetDirectoryName(ExePath) ?? ""; } }
    }

    public class Settings
    {
        public List<GameInstall> Games = new List<GameInstall>();
        public List<string> Favorites = new List<string>();   // "<game folder>|<mod folder>", lower-case
        public string SelectedGame;
        public bool FavoritesOnly;
        public bool AllInstalls;
        public bool CloseOnLaunch;
        public bool SafeMode;
        public bool VSync;
        public string LastModKey;   // last selected mod (see ModEntry.Key)
        public string Theme = "System";   // System (follow Windows), Light or Dark
        public int WindowWidth, WindowHeight;

        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Emergency 4 Launcher"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.xml"); } }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var s = File.OpenRead(FilePath))
                        return (Settings)new XmlSerializer(typeof(Settings)).Deserialize(s);
            }
            catch { }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = FilePath + ".tmp";
                using (var s = File.Create(tmp))
                    new XmlSerializer(typeof(Settings)).Serialize(s, this);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save settings:\n" + ex.Message, "Emergency 4 Launcher", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    public class ModEntry
    {
        public string Name;        // mod folder name, passed to -mod
        public string Folder;      // full path to mod folder
        public GameInstall Game;
        public bool IsNone;        // "(No Mods)" entry: start the plain game/editor
        public string Title;       // name from e4mod.info (falls back to folder name)
        public string Author, Comment, Version;
        public string Display { get { return string.IsNullOrEmpty(Title) ? Name : Title; } }
        public string Key { get { return (Game.Folder.TrimEnd('\\', '/') + "|" + (IsNone ? "<none>" : Name)).ToLowerInvariant(); } }
    }

    // e4mod.info: UTF-16 XML like <e4mod><mod name=".." author=".." major="1" minor="0" comment=".." /></e4mod>
    // Read leniently - some files contain unescaped '&' and would break a strict XML parser.
    static class ModInfo
    {
        static readonly System.Text.RegularExpressions.Regex Attr =
            new System.Text.RegularExpressions.Regex("([A-Za-z_]+)\\s*=\\s*\"([^\"]*)\"");

        public static void Read(ModEntry m)
        {
            try
            {
                string text;
                using (var r = new StreamReader(Path.Combine(m.Folder, "e4mod.info"), System.Text.Encoding.UTF8, true))
                    text = r.ReadToEnd();
                int i = text.IndexOf("<mod", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return;
                int j = text.IndexOf('>', i);
                string tag = j > i ? text.Substring(i, j - i) : text.Substring(i);
                var a = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (System.Text.RegularExpressions.Match x in Attr.Matches(tag))
                    a[x.Groups[1].Value] = Unescape(x.Groups[2].Value).Trim();
                string v;
                if (a.TryGetValue("name", out v) && v.Length > 0) m.Title = v;
                if (a.TryGetValue("author", out v) && v.Length > 0) m.Author = v;
                if (a.TryGetValue("comment", out v) && v.Length > 0) m.Comment = v;
                string major, minor;
                if (a.TryGetValue("major", out major) && major.Length > 0)
                    m.Version = major + (a.TryGetValue("minor", out minor) && minor.Length > 0 ? "." + minor : "");
            }
            catch { }
        }

        static string Unescape(string s)
        {
            return s.Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&amp;", "&");
        }
    }

    // ------------------------------------------------------------------ main form
    static class Ui
    {
        public static float Scale = 1f;
        public static int S(int v) { return (int)Math.Round(v * Scale); }

        public static Color FormBack { get { return Theme.FormBack; } }
        public static Color SectionBack { get { return Theme.SectionBack; } }
        public static Color SectionBorder { get { return Theme.SectionBorder; } }
        public static Color ButtonBack { get { return Theme.ButtonBack; } }
        public static Color ButtonHover { get { return Theme.ButtonHover; } }
        public static Color ButtonDown { get { return Theme.ButtonDown; } }
        public static readonly Color Gold = Color.FromArgb(230, 170, 0);

        // tooltips drawn in the theme's colours
        public static ToolTip MakeTip(ToolTip t = null)
        {
            t = t ?? new ToolTip();
            t.OwnerDraw = true;
            t.Draw += (s, e) =>
            {
                using (var br = new SolidBrush(Theme.TipBack)) e.Graphics.FillRectangle(br, e.Bounds);
                using (var p = new Pen(Theme.TipBorder)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                var r = new Rectangle(e.Bounds.X + 3, e.Bounds.Y + 2, e.Bounds.Width - 4, e.Bounds.Height - 3);
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, r, Theme.TipText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            };
            return t;
        }

        public static Button MakeButton(string text, EventHandler click)
        {
            var b = new Button
            {
                Text = text, FlatStyle = FlatStyle.Flat, BackColor = ButtonBack, ForeColor = Theme.Text, Tag = "uibutton",
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(S(14), S(6), S(14), S(6)), UseVisualStyleBackColor = false, Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Theme.ButtonBorder;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = ButtonHover;
            b.FlatAppearance.MouseDownBackColor = ButtonDown;
            if (click != null) b.Click += click;
            return b;
        }

        public static Button ColorButton(bool plus, Color back, Color hover)
        {
            var b = new Button
            {
                Text = "", FlatStyle = FlatStyle.Flat, BackColor = back, Padding = new Padding(0),
                Margin = new Padding(S(6), 0, 0, 0), UseVisualStyleBackColor = false, Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.Black;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = hover;
            b.FlatAppearance.MouseDownBackColor = hover;
            b.Paint += (s, e) =>
            {
                int arm = Math.Max(4, Math.Min(b.Width, b.Height) / 4);
                float th = Math.Max(2f, S(3));
                int cx = b.Width / 2, cy = b.Height / 2;
                var col = b.Enabled ? Color.White : Color.FromArgb(200, 255, 255, 255);
                using (var br = new SolidBrush(col))
                {
                    e.Graphics.FillRectangle(br, cx - arm, cy - th / 2f, arm * 2, th);
                    if (plus) e.Graphics.FillRectangle(br, cx - th / 2f, cy - arm, th, arm * 2);
                }
            };
            return b;
        }
    }

    // ------------------------------------------------------------------ theme (light / dark)
    // Light keeps the launcher's normal look; Dark recolours every window. "System" follows
    // Windows (Settings > Personalisation > Colours > Choose your app mode).
    static class Theme
    {
        public static string Mode = "System";   // System, Light or Dark
        public static bool Dark;

        public static bool WindowsDark()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        public static void Resolve() { Dark = Mode == "Dark" || (Mode != "Light" && WindowsDark()); }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        public static Color FormBack { get { return Dark ? C(32, 33, 36) : C(226, 226, 226); } }
        public static Color SectionBack { get { return Dark ? C(43, 45, 49) : C(247, 247, 245); } }
        public static Color SectionBorder { get { return Dark ? C(72, 75, 81) : C(190, 190, 190); } }
        public static Color ButtonBack { get { return Dark ? C(56, 59, 65) : C(252, 252, 252); } }
        public static Color ButtonHover { get { return Dark ? C(68, 74, 84) : C(229, 238, 250); } }
        public static Color ButtonDown { get { return Dark ? C(47, 90, 148) : C(204, 222, 245); } }
        public static Color ButtonBorder { get { return Dark ? C(112, 116, 124) : Color.Black; } }
        public static Color Text { get { return Dark ? C(228, 228, 228) : Color.Black; } }
        public static Color DisabledText { get { return Dark ? C(128, 131, 138) : SystemColors.GrayText; } }
        public static Color Muted { get { return Dark ? C(150, 153, 160) : C(125, 125, 125); } }
        public static Color InputBack { get { return Dark ? C(28, 29, 32) : SystemColors.Window; } }
        public static Color InputText { get { return Dark ? C(228, 228, 228) : SystemColors.WindowText; } }
        public static Color ListBack { get { return Dark ? C(28, 29, 32) : Color.White; } }
        public static Color HeaderBack { get { return Dark ? C(43, 45, 49) : SystemColors.Control; } }
        public static Color SelFocused { get { return Dark ? C(47, 90, 148) : SystemColors.Highlight; } }
        public static Color SelFocusedText { get { return Dark ? Color.White : SystemColors.HighlightText; } }
        public static Color SelUnfocused { get { return Dark ? C(58, 63, 71) : C(217, 225, 236); } }
        public static Color NoneText { get { return Dark ? C(140, 143, 150) : C(140, 140, 140); } }
        public static Color Icon { get { return Dark ? C(215, 215, 215) : C(50, 50, 50); } }
        public static Color IconDisabled { get { return Dark ? C(95, 98, 104) : C(170, 170, 170); } }
        public static Color IconHover { get { return Dark ? C(62, 66, 74) : C(225, 232, 242); } }
        public static Color IconDown { get { return Dark ? C(47, 90, 148) : C(204, 222, 245); } }
        public static Color SwitchText { get { return Dark ? C(205, 205, 205) : C(80, 80, 80); } }
        public static Color SwitchOff { get { return Dark ? C(86, 89, 96) : C(200, 200, 200); } }
        public static Color SwitchOffBorder { get { return Dark ? C(122, 126, 134) : C(150, 150, 150); } }
        public static Color TipBack { get { return Dark ? C(50, 52, 57) : SystemColors.Info; } }
        public static Color TipText { get { return Dark ? C(236, 236, 236) : SystemColors.InfoText; } }
        public static Color TipBorder { get { return Dark ? C(96, 99, 106) : C(118, 118, 118); } }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        // dark or light title bar (Windows 10 1809+ / 11)
        public static void TitleBar(Form f)
        {
            if (!f.IsHandleCreated) return;
            try
            {
                int on = Dark ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
            }
            catch { }
        }

        // dark scrollbars / drop-down lists for native controls
        static void NativeTheme(Control c, string darkName)
        {
            if (c.IsHandleCreated)
                try { SetWindowTheme(c.Handle, Dark ? darkName : null, null); } catch { }
        }

        static readonly HashSet<Control> hooked = new HashSet<Control>();

        public static void Apply(Control c)
        {
            ApplyOne(c);
            foreach (Control ch in c.Controls) Apply(ch);
        }

        static void ApplyOne(Control c)
        {
            string tag = c.Tag as string;
            if (tag == "skip") return;
            var f = c as Form;
            if (f != null)
            {
                f.BackColor = f is MainForm ? FormBack : SectionBack;
                f.ForeColor = Text;
                TitleBar(f);
                return;
            }
            if (c is Section) { c.BackColor = SectionBack; c.ForeColor = Text; return; }
            if (tag == "formback") { c.BackColor = FormBack; return; }
            if (tag == "muted") { c.ForeColor = Muted; return; }
            if (tag == "uibutton")
            {
                var b = (Button)c;
                b.BackColor = ButtonBack;
                b.ForeColor = Text;
                b.FlatAppearance.BorderColor = ButtonBorder;
                b.FlatAppearance.MouseOverBackColor = ButtonHover;
                b.FlatAppearance.MouseDownBackColor = ButtonDown;
                return;
            }
            if (tag == "iconbutton")
            {
                var b = (Button)c;
                b.FlatAppearance.MouseOverBackColor = IconHover;
                b.FlatAppearance.MouseDownBackColor = IconDown;
                b.Invalidate();
                return;
            }
            if (c is ToggleSwitch) { c.ForeColor = SwitchText; c.Invalidate(); return; }
            if (c is TextBox) { c.BackColor = InputBack; c.ForeColor = InputText; Hook(c, "DarkMode_CFD"); return; }
            var cb = c as ComboBox;
            if (cb != null)
            {
                cb.FlatStyle = Dark ? FlatStyle.Flat : FlatStyle.Standard;
                cb.BackColor = InputBack;
                cb.ForeColor = InputText;
                Hook(c, "DarkMode_CFD");
                return;
            }
            var lv = c as ListView;
            if (lv != null) { lv.BackColor = ListBack; lv.ForeColor = Text; Hook(c, "DarkMode_Explorer"); lv.Invalidate(); return; }
            var ss = c as StatusStrip;
            if (ss != null)
            {
                ss.BackColor = FormBack;
                ss.ForeColor = Text;
                if (Dark) ss.Renderer = new DarkStripRenderer();
                else ss.RenderMode = ToolStripRenderMode.ManagerRenderMode;
                foreach (ToolStripItem it in ss.Items)
                {
                    it.ForeColor = Text;
                    var dd = it as ToolStripDropDownItem;
                    if (dd != null)
                    {
                        dd.DropDown.BackColor = Dark ? SectionBack : SystemColors.Menu;
                        foreach (ToolStripItem sub in dd.DropDownItems) sub.ForeColor = Dark ? Text : SystemColors.MenuText;
                        if (Dark) dd.DropDown.Renderer = new DarkStripRenderer();
                        else dd.DropDown.RenderMode = ToolStripRenderMode.ManagerRenderMode;
                    }
                }
                return;
            }
            if (c is CheckBox || c is Label) { c.ForeColor = Text; return; }
        }

        // native look (dark scrollbars etc.) applied now and whenever the handle is (re)created
        static void Hook(Control c, string darkName)
        {
            NativeTheme(c, darkName);
            if (hooked.Add(c)) c.HandleCreated += delegate { NativeTheme(c, darkName); };
        }
    }

    // status bar and its menu in dark mode
    class DarkStripRenderer : ToolStripProfessionalRenderer
    {
        public DarkStripRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Theme.Text; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Text; base.OnRenderArrow(e); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown) using (var p = new Pen(Theme.SectionBorder)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        class DarkColors : ProfessionalColorTable
        {
            public override Color StatusStripGradientBegin { get { return Theme.FormBack; } }
            public override Color StatusStripGradientEnd { get { return Theme.FormBack; } }
            public override Color ToolStripDropDownBackground { get { return Theme.SectionBack; } }
            public override Color ImageMarginGradientBegin { get { return Theme.SectionBack; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.SectionBack; } }
            public override Color ImageMarginGradientEnd { get { return Theme.SectionBack; } }
            public override Color MenuItemSelected { get { return Theme.ButtonHover; } }
            public override Color MenuItemBorder { get { return Theme.SectionBorder; } }
            public override Color MenuBorder { get { return Theme.SectionBorder; } }
            public override Color ButtonSelectedHighlight { get { return Theme.ButtonHover; } }
            public override Color ButtonSelectedGradientBegin { get { return Theme.ButtonHover; } }
            public override Color ButtonSelectedGradientMiddle { get { return Theme.ButtonHover; } }
            public override Color ButtonSelectedGradientEnd { get { return Theme.ButtonHover; } }
            public override Color ButtonSelectedBorder { get { return Theme.SectionBorder; } }
            public override Color ButtonPressedGradientBegin { get { return Theme.ButtonDown; } }
            public override Color ButtonPressedGradientMiddle { get { return Theme.ButtonDown; } }
            public override Color ButtonPressedGradientEnd { get { return Theme.ButtonDown; } }
            public override Color CheckBackground { get { return Theme.ButtonDown; } }
            public override Color CheckSelectedBackground { get { return Theme.ButtonDown; } }
            public override Color CheckPressedBackground { get { return Theme.ButtonDown; } }
            public override Color SeparatorDark { get { return Theme.SectionBorder; } }
            public override Color SeparatorLight { get { return Theme.SectionBorder; } }
            public override Color GripDark { get { return Theme.SectionBorder; } }
            public override Color GripLight { get { return Theme.FormBack; } }
        }
    }

    static class Icons
    {
        public static Button RefreshButton(EventHandler click)
        {
            int sz = Ui.S(20);
            var b = new Button { Size = new Size(sz, sz), FlatStyle = FlatStyle.Flat, BackColor = Color.Transparent, Text = "", Cursor = Cursors.Hand, UseVisualStyleBackColor = false, TabStop = false, Tag = "iconbutton" };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.IconHover;
            b.FlatAppearance.MouseDownBackColor = Theme.IconDown;
            b.Click += click;
            b.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                float r = b.Width * 0.26f, cx = b.Width / 2f, cy = b.Height / 2f;
                var col = b.Enabled ? Theme.Icon : Theme.IconDisabled;
                using (var pen = new Pen(col, Math.Max(1.4f, 1.5f * Ui.Scale)))
                    g.DrawArc(pen, cx - r, cy - r, 2 * r, 2 * r, -60, 290);
                // arrow head at the arc start (angle -60 deg), pointing clockwise
                double a = -60 * Math.PI / 180;
                float ex = cx + r * (float)Math.Cos(a), ey = cy + r * (float)Math.Sin(a);
                float h = r * 0.75f;
                double t = a + Math.PI / 2;                 // tangent direction (clockwise)
                double nx = Math.Cos(a), ny = Math.Sin(a);  // radial direction
                var tip = new PointF(ex + (float)(Math.Cos(t) * h * 0.9), ey + (float)(Math.Sin(t) * h * 0.9));
                var p1 = new PointF(ex + (float)(nx * h * 0.6), ey + (float)(ny * h * 0.6));
                var p2 = new PointF(ex - (float)(nx * h * 0.6), ey - (float)(ny * h * 0.6));
                using (var br = new SolidBrush(col)) g.FillPolygon(br, new[] { tip, p1, p2 });
            };
            return b;
        }

        public static void Star(Graphics g, Rectangle cell, Color color)
        {
            float R = Math.Min(cell.Width, cell.Height) * 0.36f, r = R * 0.45f;
            float cx = cell.X + cell.Width / 2f, cy = cell.Y + cell.Height / 2f + R * 0.06f;
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double ang = -Math.PI / 2 + i * Math.PI / 5;
                float rad = (i % 2 == 0) ? R : r;
                pts[i] = new PointF(cx + rad * (float)Math.Cos(ang), cy + rad * (float)Math.Sin(ang));
            }
            var old = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var br = new SolidBrush(color)) g.FillPolygon(br, pts);
            g.SmoothingMode = old;
        }
    }

    // Small on/off switch with a label
    public class ToggleSwitch : Control
    {
        bool on;
        public event EventHandler CheckedChanged;
        public bool Checked { get { return on; } set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); } }
        int TrackW { get { return Ui.S(28); } }
        int TrackH { get { return Ui.S(15); } }

        public ToggleSwitch(string text)
        {
            Text = text;
            Font = new Font("Segoe UI", 9f);
            ForeColor = Theme.SwitchText;
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = GetPreferredSize(Size.Empty);
        }

        public override Size GetPreferredSize(Size proposed)
        {
            var t = TextRenderer.MeasureText(Text, Font);
            return new Size(TrackW + Ui.S(7) + t.Width, Math.Max(TrackH, t.Height) + Ui.S(4));
        }

        protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int y = (Height - TrackH) / 2;
            var track = new RectangleF(0.5f, y + 0.5f, TrackW - 1, TrackH - 1);
            Color fill = on ? Color.FromArgb(40, 160, 70) : Theme.SwitchOff;
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                float d = track.Height;
                path.AddArc(track.X, track.Y, d, d, 90, 180);
                path.AddArc(track.Right - d, track.Y, d, d, 270, 180);
                path.CloseFigure();
                using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                using (var pen = new Pen(on ? Color.FromArgb(30, 120, 50) : Theme.SwitchOffBorder)) g.DrawPath(pen, path);
            }
            float k = TrackH - Ui.S(5);
            float kx = on ? track.Right - k - Ui.S(2) - 0.5f : track.X + Ui.S(2);
            using (var br = new SolidBrush(Color.White)) g.FillEllipse(br, kx, y + (TrackH - k) / 2f, k, k);
            var tr = new Rectangle(TrackW + Ui.S(7), 0, Width - TrackW - Ui.S(7), Height);
            TextRenderer.DrawText(g, Text, Font, tr, ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(tr.X - 2, 1, Math.Min(tr.Width + 2, Width - tr.X + 1), Height - 2));
        }
    }

    // CheckBox whose greyed-out text stays readable in dark mode (Windows draws it too dark)
    public class ThemedCheckBox : CheckBox
    {
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Enabled || !Theme.Dark) return;
            int box = System.Windows.Forms.VisualStyles.VisualStyleRenderer.IsSupported
                ? CheckBoxRenderer.GetGlyphSize(e.Graphics, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedDisabled).Width
                : Ui.S(13);
            var r = new Rectangle(box + Ui.S(2), 0, Width - box - Ui.S(2), Height);
            using (var br = new SolidBrush(Parent != null ? Parent.BackColor : BackColor)) e.Graphics.FillRectangle(br, r);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(r.X + 1, r.Y, r.Width, r.Height), Theme.DisabledText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // Off-white panel with a bold title and a thin border.
    public class Section : TableLayoutPanel
    {
        public readonly Control Body;
        public Section(string title, Control body, bool fill, Control titleExtra = null)
        {
            Body = body;
            BackColor = Ui.SectionBack;
            Padding = new Padding(Ui.S(14), Ui.S(10), Ui.S(14), Ui.S(14));
            Margin = new Padding(0, 0, 0, Ui.S(12));
            Dock = DockStyle.Fill;
            AutoSize = !fill;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            RowCount = 2;
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            var lbl = new Label { Text = title, AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 0, 0, Ui.S(8)) };
            body.Dock = DockStyle.Fill;
            body.Margin = new Padding(0);
            if (titleExtra == null) Controls.Add(lbl, 0, 0);
            else
            {
                var head = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 0, 0, Ui.S(6)) };
                lbl.Margin = new Padding(0, Ui.S(3), 0, 0);
                lbl.Anchor = AnchorStyles.Left;
                titleExtra.Anchor = AnchorStyles.Left;
                titleExtra.Margin = new Padding(Ui.S(6), 0, 0, 0);
                head.Controls.Add(lbl);
                head.Controls.Add(titleExtra);
                Controls.Add(head, 0, 0);
            }
            Controls.Add(body, 0, 1);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Ui.SectionBorder))
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    // ------------------------------------------------------------------ main form
    public class MainForm : Form
    {
        readonly Settings settings;
        List<ModEntry> allMods = new List<ModEntry>();

        ComboBox cboGame;
        Button btnAdd, btnRemove;
        Label lblPath;
        TextBox txtSearch;
        CheckBox chkFav, chkAll;
        ListView lvMods;
        Button btnStart, btnEditor, btnFav, btnModFolder, btnGameFolder, btnRefresh;
        ToolStripStatusLabel status;
        ToggleSwitch swClose, swSafe, swVSync, swTheme;
        ToolTip swTips;
        ToolTip modTip;
        Timer hoverTimer;
        ListViewItem hoverItem;
        bool tipShown;
        readonly Dictionary<string, long> sizeCache = new Dictionary<string, long>();
        readonly HashSet<string> sizeBusy = new HashSet<string>();
        Panel modeBar;
        Label modeBarText;

        bool loading, starColShown;

        public MainForm()
        {
            settings = Settings.Load();
            Theme.Mode = settings.Theme ?? "System";
            NormaliseTheme();
            Theme.Resolve();
            Text = "Emergency 4 Launcher";
            AutoScaleMode = AutoScaleMode.None;   // sizes come from the font and Ui.S()
            Font = new Font("Segoe UI", 10f);
            BackColor = Ui.FormBack;
            Padding = new Padding(Ui.S(16), Ui.S(14), Ui.S(16), Ui.S(4));
            MinimumSize = new Size(Ui.S(960), Ui.S(600));
            Size = new Size(settings.WindowWidth > 0 ? settings.WindowWidth : Ui.S(1060),
                            settings.WindowHeight > 0 ? settings.WindowHeight : Ui.S(800));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();

            loading = true;
            chkFav.Checked = settings.FavoritesOnly;
            chkAll.Checked = settings.AllInstalls;
            loading = false;
            RefreshGameList(settings.SelectedGame);
            ScanMods(settings.LastModKey);   // reselect last session's mod if it still exists
            Theme.Apply(this);
            // "Same as Windows": follow Windows when its app mode changes
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            FormClosed += delegate { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged; };
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.TitleBar(this); }

        void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            try { BeginInvoke((MethodInvoker)delegate { NormaliseTheme(); bool was = Theme.Dark; Theme.Resolve(); if (was != Theme.Dark) ReTheme(); else UpdateThemeToggle(); }); } catch { }
        }

        // a chosen mode that is the same as Windows' is simply "follow Windows"
        void NormaliseTheme()
        {
            bool winDark = Theme.WindowsDark();
            if ((Theme.Mode == "Dark" && winDark) || (Theme.Mode == "Light" && !winDark) ||
                (Theme.Mode != "Dark" && Theme.Mode != "Light"))
            {
                if (Theme.Mode != "System") { Theme.Mode = "System"; settings.Theme = "System"; settings.Save(); }
            }
        }

        void SetTheme(string mode)
        {
            settings.Theme = mode;
            settings.Save();
            Theme.Mode = mode;
            Theme.Resolve();
            ReTheme();
        }

        void ReTheme()
        {
            Theme.Apply(this);
            UpdateModeBar();
            UpdateThemeToggle();
            Invalidate(true);
        }

        // the toggle reads the opposite of Windows' mode and is on while that opposite is used
        void UpdateThemeToggle()
        {
            if (swTheme == null) return;
            bool winDark = Theme.WindowsDark();
            string text = winDark ? "Light mode" : "Dark mode";
            if (swTheme.Text != text) { swTheme.Text = text; swTheme.Size = swTheme.GetPreferredSize(Size.Empty); }
            bool was = loading;
            loading = true;
            swTheme.Checked = Theme.Mode == (winDark ? "Light" : "Dark");
            loading = was;
            if (swTips != null)
                swTips.SetToolTip(swTheme, text + "\nThe launcher follows Windows' " + (winDark ? "dark" : "light") +
                    " mode. Turn this on to use " + (winDark ? "light" : "dark") + " mode instead.");
        }

        // ---------------------------------------------------------- layout
        void BuildUi()
        {
            // --- Game install section
            var gameBody = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 2 };
            gameBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            gameBody.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            gameBody.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cboGame = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0), };
            cboGame.SelectedIndexChanged += delegate
            {
                if (loading) return;
                var g = cboGame.SelectedItem as GameInstall;
                settings.SelectedGame = g == null ? null : g.Name;
                settings.Save();
                UpdatePathLabel();
                ScanMods();
            };
            btnAdd = Ui.ColorButton(true, Color.FromArgb(40, 160, 70), Color.FromArgb(30, 130, 55));
            btnRemove = Ui.ColorButton(false, Color.FromArgb(205, 50, 50), Color.FromArgb(170, 35, 35));
            btnAdd.Click += delegate { AddGame(); };
            btnRemove.Click += delegate { RemoveGame(); };
            var tips = Ui.MakeTip();
            tips.SetToolTip(btnAdd, "Add a game install");
            tips.SetToolTip(btnRemove, "Remove the selected game install from the list");
            int lineH = TextRenderer.MeasureText("Ag", Font).Height;
            var pathFont = new Font("Segoe UI", 8.5f);
            lblPath = new Label { AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Font = pathFont, Height = TextRenderer.MeasureText("Ag", pathFont).Height + Ui.S(2), ForeColor = Theme.Muted, Tag = "muted", Margin = new Padding(Ui.S(2), Ui.S(6), 0, 0), TextAlign = ContentAlignment.MiddleLeft };
            gameBody.Controls.Add(cboGame, 0, 0);
            gameBody.Controls.Add(btnAdd, 1, 0);
            gameBody.Controls.Add(btnRemove, 2, 0);
            gameBody.Controls.Add(lblPath, 0, 1);
            gameBody.SetColumnSpan(lblPath, 3);
            EventHandler sizePm = delegate
            {
                var sz = new Size(Math.Max(Ui.S(36), cboGame.Height + Ui.S(6)), cboGame.Height);
                btnAdd.Size = sz; btnRemove.Size = sz;
            };
            cboGame.SizeChanged += sizePm;
            sizePm(null, EventArgs.Empty);
            var secGame = new Section("EM4 Game Install", gameBody, false);

            // --- Search section
            var searchBody = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, RowCount = 1 };
            searchBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 1; i++) searchBody.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            txtSearch = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0) };
            txtSearch.TextChanged += delegate { FillList(); };
            txtSearch.HandleCreated += delegate { try { SendMessage(txtSearch.Handle, 0x1501, (IntPtr)1, "Search for mod"); } catch { } };
            var optFont = new Font("Segoe UI", 9f);
            chkFav = new ThemedCheckBox { Text = "List favorites only", AutoSize = true, Font = optFont, Margin = new Padding(0, 0, 0, Ui.S(2)) };
            chkAll = new ThemedCheckBox { Text = "List mods from all installs", AutoSize = true, Font = optFont, Margin = new Padding(0) };
            var opts = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.S(22), 0, Ui.S(4), 0) };
            opts.Controls.Add(chkFav);
            opts.Controls.Add(chkAll);
            chkFav.CheckedChanged += delegate { if (loading) return; settings.FavoritesOnly = chkFav.Checked; settings.Save(); FillList(); };
            chkAll.CheckedChanged += delegate { if (loading) return; settings.AllInstalls = chkAll.Checked; settings.Save(); ScanMods(); };
            searchBody.Controls.Add(txtSearch, 0, 0);
            searchBody.Controls.Add(opts, 1, 0);
            var secSearch = new Section("Search", searchBody, false);

            // --- Mods section
            lvMods = new ListView
            {
                View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.None, OwnerDraw = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.ListBack
            };
            // taller rows
            lvMods.SmallImageList = new ImageList { ImageSize = new Size(1, lineH + Ui.S(8)) };
            lvMods.SelectedIndexChanged += delegate { UpdateButtons(); SyncGameToSelection(); RememberSelection(); lvMods.Invalidate(); };
            lvMods.DrawColumnHeader += (s, e) =>
            {
                if (!Theme.Dark) { e.DrawDefault = true; return; }
                using (var br = new SolidBrush(Theme.HeaderBack)) e.Graphics.FillRectangle(br, e.Bounds);
                using (var p = new Pen(Theme.SectionBorder))
                {
                    e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                    e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                }
                var r = new Rectangle(e.Bounds.X + Ui.S(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Ui.S(8)), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, lvMods.Font, r, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            };
            lvMods.DrawItem += (s, e) => { };
            lvMods.DrawSubItem += DrawModCell;
            lvMods.GotFocus += delegate { lvMods.Invalidate(); };
            lvMods.LostFocus += delegate { lvMods.Invalidate(); };
            lvMods.DoubleClick += delegate { Launch(false); };
            modTip = Ui.MakeTip(new ToolTip { UseFading = true });
            hoverTimer = new Timer { Interval = 2000 };
            hoverTimer.Tick += delegate { hoverTimer.Stop(); ShowModTip(); };
            lvMods.MouseMove += (s, e) =>
            {
                var it = lvMods.GetItemAt(e.X, e.Y);
                if (it == hoverItem) return;
                HideModTip();
                hoverItem = it;
                if (it != null) { StartSizeScan(it.Tag as ModEntry); hoverTimer.Start(); }
            };
            lvMods.MouseLeave += delegate { HideModTip(); hoverItem = null; };
            lvMods.MouseDown += delegate { HideModTip(); };
            lvMods.MouseWheel += delegate { HideModTip(); hoverItem = null; };
            lvMods.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Launch(false); e.Handled = true; } };
            lvMods.Resize += delegate { FitColumns(); };
            lvMods.ColumnWidthChanging += (s, e) => { if (starColShown && e.ColumnIndex == 0) { e.Cancel = true; e.NewWidth = lvMods.Columns[0].Width; } };
            btnRefresh = Icons.RefreshButton(delegate { ScanMods(); SetStatus("Mod list refreshed."); });
            tips.SetToolTip(btnRefresh, "Refresh the mod list (F5)");
            var secMods = new Section("Mods", lvMods, true, btnRefresh);
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.F5) { ScanMods(); SetStatus("Mod list refreshed."); e.Handled = true; } };

            // --- Buttons row
            var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 0, 0, Ui.S(8)) };
            btnStart = Ui.MakeButton("Start Game", delegate { Launch(false); });
            btnEditor = Ui.MakeButton("Start Editor", delegate { Launch(true); });
            btnFav = Ui.MakeButton("Mark Favorite", delegate { ToggleFavorite(); });
            btnFav.MinimumSize = new Size(TextRenderer.MeasureText("Unmark Favorite", Font).Width + btnFav.Padding.Horizontal + Ui.S(8), 0);
            btnModFolder = Ui.MakeButton("Open Mod Folder", delegate { var m = SelectedMod(); if (m != null) OpenFolder(m.Folder); });
            btnGameFolder = Ui.MakeButton("Open Game Folder", delegate { OpenGameFolder(); });
            foreach (var b in new[] { btnStart, btnEditor, btnFav, btnModFolder, btnGameFolder })
            {
                b.Margin = new Padding(0, 0, Ui.S(10), Ui.S(4));
                b.MinimumSize = new Size(Math.Max(Ui.S(130), b.MinimumSize.Width), 0);
                buttons.Controls.Add(b);
            }
            btnStart.Font = new Font(Font, FontStyle.Bold);

            // --- root layout
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, BackColor = Ui.FormBack, Tag = "formback" };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(secGame, 0, 0);
            root.Controls.Add(secSearch, 0, 1);
            root.Controls.Add(secMods, 0, 2);
            var bottom = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0) };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            swTips = Ui.MakeTip(new ToolTip { AutoPopDelay = 15000, InitialDelay = 400 });
            swSafe = new ToggleSwitch("Safe mode") { Margin = new Padding(0, 0, Ui.S(22), 0) };
            swVSync = new ToggleSwitch("VSync") { Margin = new Padding(0, 0, Ui.S(22), 0) };
            swClose = new ToggleSwitch("Close on launch") { Margin = new Padding(0) };
            // the opposite of Windows' app mode: "Light mode" when Windows is dark, "Dark mode" when it is light
            swTheme = new ToggleSwitch(Theme.WindowsDark() ? "Light mode" : "Dark mode") { Anchor = AnchorStyles.Right, Margin = new Padding(0, 0, 0, Ui.S(6)) };
            UpdateThemeToggle();
            swTheme.CheckedChanged += delegate
            {
                if (loading) return;
                SetTheme(swTheme.Checked ? (Theme.WindowsDark() ? "Light" : "Dark") : "System");
            };
            swSafe.Checked = settings.SafeMode && !settings.VSync;
            swVSync.Checked = settings.VSync && !settings.SafeMode;
            swClose.Checked = settings.CloseOnLaunch;
            swSafe.CheckedChanged += delegate { if (swSafe.Checked) swVSync.Checked = false; SaveModes(); };
            swVSync.CheckedChanged += delegate { if (swVSync.Checked) swSafe.Checked = false; SaveModes(); };
            swClose.CheckedChanged += delegate { settings.CloseOnLaunch = swClose.Checked; settings.Save(); };
            swTips.SetToolTip(swSafe, "Safe mode (-safe)\nStarts the game with safe graphics settings: 800x600, 16-bit colour,\nshadows off and low detail. Use it if the game won't start or display properly.\nApplies to Start Game only, not the editor.");
            swTips.SetToolTip(swVSync, "VSync (-video)\nStarts the game with vertical sync on, which caps the frame rate\nto your monitor's refresh rate and can stop screen tearing.\nApplies to Start Game only, not the editor.");
            swTips.SetToolTip(swClose, "Close on launch\nCloses this launcher once the game or editor has been started.\nIf starting fails, the launcher stays open.");
            var swStack = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Left, Margin = new Padding(Ui.S(2), 0, 0, Ui.S(6)) };
            swStack.Controls.Add(swSafe);
            swStack.Controls.Add(swVSync);
            swStack.Controls.Add(swClose);
            buttons.Anchor = AnchorStyles.Left;
            buttons.Dock = DockStyle.None;
            bottom.Controls.Add(swStack, 0, 0);
            bottom.Controls.Add(swTheme, 1, 0);       // far right of the switches row
            bottom.Controls.Add(buttons, 0, 1);
            bottom.SetColumnSpan(buttons, 2);

            modeBar = new Panel { Dock = DockStyle.Bottom, Height = TextRenderer.MeasureText("Ag", Font).Height + Ui.S(8), Visible = false };
            modeBarText = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Tag = "skip" };   // coloured by UpdateModeBar
            modeBar.Controls.Add(modeBarText);
            root.Controls.Add(bottom, 0, 3);

            var strip = new StatusStrip { SizingGrip = true, BackColor = Ui.FormBack, Padding = new Padding(Ui.S(14), 0, Ui.S(4), 0) };
            status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(status);

            Controls.Add(root);
            Controls.Add(modeBar);
            Controls.Add(strip);
            UpdateModeBar();

            ActiveControl = lvMods;
            // make sure the button row always fits on one line
            int needW = Math.Max(buttons.GetPreferredSize(Size.Empty).Width, swStack.GetPreferredSize(Size.Empty).Width + swTheme.Width + Ui.S(30)) + Padding.Horizontal + Ui.S(40);
            if (MinimumSize.Width < needW) MinimumSize = new Size(needW, MinimumSize.Height);
            if (Width < needW) Width = needW;
            ResizeEnd += delegate { if (WindowState == FormWindowState.Normal) { settings.WindowWidth = Width; settings.WindowHeight = Height; settings.Save(); } };
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        // ---------------------------------------------------------- games
        GameInstall CurrentGame { get { return cboGame.SelectedItem as GameInstall; } }

        void RefreshGameList(string select)
        {
            loading = true;
            cboGame.Items.Clear();
            foreach (var g in settings.Games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
                cboGame.Items.Add(g);
            var pick = settings.Games.FirstOrDefault(g => string.Equals(g.Name, select, StringComparison.OrdinalIgnoreCase));
            if (pick != null) cboGame.SelectedItem = pick;
            else if (cboGame.Items.Count > 0) cboGame.SelectedIndex = 0;
            loading = false;
            var cur = CurrentGame;
            settings.SelectedGame = cur == null ? null : cur.Name;
            UpdatePathLabel();
        }

        void UpdatePathLabel()
        {
            var g = CurrentGame;
            bool hasGame = g != null;
            txtSearch.Enabled = chkFav.Enabled = hasGame;
            // "all installs" only makes sense with more than one install; keep the saved choice for later
            bool multi = settings.Games.Count > 1;
            chkAll.Enabled = hasGame && multi;
            bool was = loading;
            loading = true;
            chkAll.Checked = multi && settings.AllInstalls;
            loading = was;
            btnRemove.Enabled = g != null;
            if (g == null) lblPath.Text = "No game added yet - click + to add your EM4 executable.";
            else lblPath.Text = File.Exists(g.ExePath) ? g.ExePath : g.ExePath + "   (file not found)";
        }

        // In "all installs" mode, selecting a mod switches the dropdown to that mod's install.
        void SyncGameToSelection()
        {
            var m = SelectedMod();
            if (m == null || !chkAll.Checked || CurrentGame == m.Game) return;
            loading = true;
            cboGame.SelectedItem = m.Game;
            loading = false;
            settings.SelectedGame = m.Game.Name;
            settings.Save();
            UpdatePathLabel();
        }

        void AddGame()
        {
            using (var dlg = new AddGameDialog(settings.Games))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                settings.Games.Add(new GameInstall { Name = dlg.GameName, ExePath = dlg.ExePath });
                settings.SelectedGame = dlg.GameName;
                settings.Save();
                RefreshGameList(dlg.GameName);
                ScanMods();
                SetStatus("Added game: " + dlg.GameName);
            }
        }

        void RemoveGame()
        {
            var g = CurrentGame;
            if (g == null) return;
            var answer = MessageBox.Show(this,
                "Remove \"" + g.Name + "\" from the list?\n\n" + g.ExePath + "\n\nNo game or mod files are deleted.",
                "Remove Game Install", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
            settings.Games.Remove(g);
            settings.Save();
            RefreshGameList(null);
            ScanMods();
            SetStatus("Removed game: " + g.Name);
        }

        // ---------------------------------------------------------- mods
        static IEnumerable<ModEntry> FindMods(GameInstall g)
        {
            string modsDir = Path.Combine(g.Folder, "Mods");
            if (!Directory.Exists(modsDir)) yield break;
            string[] dirs;
            try { dirs = Directory.GetDirectories(modsDir); } catch { yield break; }
            foreach (var d in dirs)
            {
                // A valid EM4 mod folder contains an e4mod.info file
                bool valid;
                try { valid = File.Exists(Path.Combine(d, "e4mod.info")); } catch { valid = false; }
                if (!valid) continue;
                var m = new ModEntry { Name = Path.GetFileName(d), Folder = d, Game = g };
                ModInfo.Read(m);
                yield return m;
            }
        }

        List<GameInstall> scopeGames = new List<GameInstall>();

        void ScanMods(string preferKey = null)
        {
            var sel = SelectedMod();
            var selKey = preferKey ?? (sel == null ? null : sel.Key);
            var games = chkAll.Checked ? settings.Games : (CurrentGame == null ? new List<GameInstall>() : new List<GameInstall> { CurrentGame });
            lock (sizeCache) sizeCache.Clear();
            HideModTip(); hoverItem = null;
            scopeGames = games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            var seen = new HashSet<string>();
            allMods = new List<ModEntry>();
            foreach (var g in games)
                foreach (var m in FindMods(g))
                    if (seen.Add(m.Key)) allMods.Add(m);
            allMods = allMods.OrderBy(m => m.Display, StringComparer.CurrentCultureIgnoreCase)
                             .ThenBy(m => m.Game.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            FillList(selKey);
        }

        bool IsFav(ModEntry m) { return settings.Favorites.Contains(m.Key); }

        void FillList(string selectKey = null)
        {
            if (selectKey == null && SelectedMod() != null) selectKey = SelectedMod().Key;
            string q = txtSearch.Text.Trim();
            var shown = allMods.Where(m => (!chkFav.Checked || IsFav(m)) &&
                                           (q.Length == 0 || m.Display.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || m.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            starColShown = shown.Any(IsFav);
            var none = (chkFav.Checked || q.Length > 0) ? new List<ModEntry>() : scopeGames.Select(g => new ModEntry { Name = "(No Mods)", Folder = g.Folder, Game = g, IsNone = true }).ToList();
            int modCount = shown.Count;
            shown.InsertRange(0, none);
            bool gameCol = chkAll.Checked;

            lvMods.BeginUpdate();
            lvMods.Items.Clear();
            lvMods.Columns.Clear();
            lvMods.HeaderStyle = gameCol ? ColumnHeaderStyle.Nonclickable : ColumnHeaderStyle.None;
            if (starColShown) lvMods.Columns.Add("", Ui.S(32), HorizontalAlignment.Center);
            lvMods.Columns.Add("", Ui.S(300));
            if (gameCol) lvMods.Columns.Add("Game Install", Ui.S(220));

            ListViewItem toSelect = null;
            foreach (var m in shown)
            {
                var cells = new List<string>();
                if (starColShown) cells.Add(IsFav(m) ? "★" : "");
                cells.Add(m.Display);
                if (gameCol) cells.Add(m.Game.Name);
                var it = new ListViewItem(cells.ToArray()) { Tag = m, UseItemStyleForSubItems = false };
                lvMods.Items.Add(it);
                if (selectKey != null && m.Key == selectKey) toSelect = it;
            }
            FitColumns();
            lvMods.EndUpdate();
            if (toSelect != null) { toSelect.Selected = true; toSelect.Focused = true; toSelect.EnsureVisible(); }

            if (!chkAll.Checked && CurrentGame == null) SetStatus("Add a game install to get started.");
            else if (allMods.Count == 0) SetStatus("No mods found (looking for Mods\\<name>\\e4mod.info).");
            else SetStatus(string.Format("{0} of {1} mods shown.", modCount, allMods.Count));
            UpdateButtons();
        }

        void DrawModCell(object sender, DrawListViewSubItemEventArgs e)
        {
            var m = e.Item.Tag as ModEntry;
            bool sel = e.Item.Selected;
            Color back = sel ? (lvMods.Focused ? Theme.SelFocused : Theme.SelUnfocused) : lvMods.BackColor;
            Color fore = sel && lvMods.Focused ? Theme.SelFocusedText
                       : (m != null && m.IsNone ? Theme.NoneText : Theme.Text);
            using (var br = new SolidBrush(back)) e.Graphics.FillRectangle(br, e.Bounds);
            if (starColShown && e.ColumnIndex == 0)
            {
                if (m != null && !m.IsNone && IsFav(m)) Icons.Star(e.Graphics, e.Bounds, Ui.Gold);
                return;
            }
            var r = new Rectangle(e.Bounds.X + Ui.S(6), e.Bounds.Y, Math.Max(0, e.Bounds.Width - Ui.S(8)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lvMods.Font, r, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        void FitColumns()
        {
            if (lvMods.Columns.Count == 0) return;
            int total = lvMods.ClientSize.Width;
            int nameIdx = starColShown ? 1 : 0;
            int used = starColShown ? lvMods.Columns[0].Width : 0;
            if (chkAll.Checked && lvMods.Columns.Count > nameIdx + 1)
            {
                int gw = Math.Max(Ui.S(160), total / 3);
                lvMods.Columns[nameIdx + 1].Width = gw;
                used += gw;
            }
            lvMods.Columns[nameIdx].Width = Math.Max(Ui.S(120), total - used - 2);
        }

        ModEntry SelectedMod()
        {
            return lvMods != null && lvMods.SelectedItems.Count > 0 ? lvMods.SelectedItems[0].Tag as ModEntry : null;
        }

        void UpdateButtons()
        {
            bool has = SelectedMod() != null;
            var sel = SelectedMod();
            btnStart.Enabled = btnEditor.Enabled = has;
            btnFav.Enabled = btnModFolder.Enabled = has && !sel.IsNone;
            btnFav.Text = (has && !sel.IsNone && IsFav(sel)) ? "Unmark Favorite" : "Mark Favorite";
            btnGameFolder.Enabled = has || CurrentGame != null;
        }

        void ToggleFavorite()
        {
            var m = SelectedMod();
            if (m == null || m.IsNone) return;
            string msg;
            if (IsFav(m)) { settings.Favorites.Remove(m.Key); msg = "Removed from favorites: " + m.Name; }
            else { settings.Favorites.Add(m.Key); msg = "Added to favorites: " + m.Name; }
            settings.Save();
            FillList(m.Key);
            SetStatus(msg);
        }

        // ---------------------------------------------------------- actions
        void Launch(bool editor)
        {
            var m = SelectedMod();
            if (m == null) return;
            if (!File.Exists(m.Game.ExePath))
            {
                MessageBox.Show(this, "Game executable not found:\n" + m.Game.ExePath, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            // EM4 needs -game to go through the normal start-up; without it -mod drops straight into an empty map.
            string mode = editor ? "-editor" : settings.SafeMode ? "-safe" : settings.VSync ? "-video" : "-game";
            string args = mode + (m.IsNone ? "" : " -mod \"" + m.Name + "\"");
            try
            {
                Process.Start(new ProcessStartInfo(m.Game.ExePath, args) { WorkingDirectory = m.Game.Folder, UseShellExecute = true });
                string what = editor ? "editor" : settings.SafeMode ? "game in safe mode" : settings.VSync ? "game with VSync" : "game";
                SetStatus(m.IsNone ? string.Format("Started {0} without mods  ({1})", what, m.Game.Name)
                                  : string.Format("Started {0} with mod: {1}  ({2})", what, m.Name, m.Game.Name));
                if (settings.CloseOnLaunch) Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not start the game:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void OpenGameFolder()
        {
            var m = SelectedMod();
            var g = (chkAll.Checked && m != null) ? m.Game : (CurrentGame ?? (m != null ? m.Game : null));
            if (g != null) OpenFolder(g.Folder);
        }

        void OpenFolder(string path)
        {
            if (!Directory.Exists(path)) { SetStatus("Folder not found: " + path); return; }
            try { Process.Start("explorer.exe", "\"" + path + "\""); SetStatus("Opened " + path); }
            catch (Exception ex) { SetStatus("Could not open folder: " + ex.Message); }
        }

        // ---------------------------------------------------------- hover popup
        void HideModTip()
        {
            hoverTimer.Stop();
            if (tipShown) { modTip.Hide(lvMods); tipShown = false; }
        }

        void ShowModTip()
        {
            if (hoverItem == null || hoverItem.ListView == null) return;
            var m = hoverItem.Tag as ModEntry;
            if (m == null) return;
            var p = lvMods.PointToClient(Cursor.Position);
            modTip.Show(TipText(m).Replace("&", "&&"), lvMods, p.X + Ui.S(14), p.Y + Ui.S(18), 20000);
            tipShown = true;
        }

        string TipText(ModEntry m)
        {
            if (m.IsNone)
                return "Base game without mods\nStarts " + m.Game.Name + " with no mod loaded.";
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(m.Display);
            sb.AppendLine("Folder: " + m.Name);
            if (!string.IsNullOrEmpty(m.Author)) sb.AppendLine("Author: " + m.Author);
            if (!string.IsNullOrEmpty(m.Version)) sb.AppendLine("Version: " + m.Version);
            if (!string.IsNullOrEmpty(m.Comment)) sb.AppendLine("Comment: " + Wrap(m.Comment, 60, "              "));
            long size;
            bool known;
            lock (sizeCache) known = sizeCache.TryGetValue(m.Key, out size);
            sb.Append("Size: " + (known ? FormatSize(size) : "calculating..."));
            return sb.ToString();
        }

        static string FormatSize(long bytes)
        {
            double mb = bytes / (1024.0 * 1024.0), gb = mb / 1024.0;
            return string.Format("{0:N1} MB ({1:N2} GB)", mb, gb);
        }

        static string Wrap(string text, int width, string indent)
        {
            var lines = new List<string>();
            var line = new System.Text.StringBuilder();
            foreach (var w in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + w.Length > width) { lines.Add(line.ToString()); line.Clear(); }
                if (line.Length > 0) line.Append(' ');
                line.Append(w);
            }
            if (line.Length > 0) lines.Add(line.ToString());
            return string.Join("\n" + indent, lines.ToArray());
        }

        // Folder size is worked out in the background (big mods can have thousands of files)
        void StartSizeScan(ModEntry m)
        {
            if (m == null || m.IsNone) return;
            string key = m.Key, folder = m.Folder;
            lock (sizeCache) { if (sizeCache.ContainsKey(key) || !sizeBusy.Add(key)) return; }
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                long total = FolderSize(folder);
                lock (sizeCache) { sizeCache[key] = total; sizeBusy.Remove(key); }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        // refresh the popup if it is showing this mod
                        var cur = hoverItem == null ? null : hoverItem.Tag as ModEntry;
                        if (tipShown && cur != null && cur.Key == key) ShowModTip();
                    });
                }
                catch { }
            });
        }

        static long FolderSize(string root)
        {
            long total = 0;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var dir = stack.Pop();
                try { foreach (var f in new DirectoryInfo(dir).GetFiles()) total += f.Length; } catch { }
                try { foreach (var sub in Directory.GetDirectories(dir)) stack.Push(sub); } catch { }
            }
            return total;
        }

        // Remember the selected mod so it is selected again on the next launch
        void RememberSelection()
        {
            var m = SelectedMod();
            if (m == null || m.Key == settings.LastModKey) return;
            settings.LastModKey = m.Key;
            settings.Save();
        }

        void SaveModes()
        {
            settings.SafeMode = swSafe.Checked;
            settings.VSync = swVSync.Checked;
            settings.Save();
            UpdateModeBar();
        }

        void UpdateModeBar()
        {
            if (modeBar == null) return;
            if (settings.SafeMode)
            {
                modeBar.BackColor = Theme.Dark ? Color.FromArgb(150, 82, 0) : Color.FromArgb(245, 150, 30);
                modeBarText.ForeColor = Theme.Dark ? Color.White : Color.Black;
                modeBarText.Text = "Safe mode is on: Start Game uses safe graphics settings (-safe)";
            }
            else if (settings.VSync)
            {
                modeBar.BackColor = Theme.Dark ? Color.FromArgb(28, 58, 92) : Color.FromArgb(214, 234, 252);
                modeBarText.ForeColor = Theme.Dark ? Color.FromArgb(200, 225, 255) : Color.FromArgb(20, 60, 110);
                modeBarText.Text = "VSync is on: Start Game uses vertical sync (-video)";
            }
            modeBar.Visible = settings.SafeMode || settings.VSync;
        }

        void SetStatus(string s) { status.Text = s; }
    }

    // ------------------------------------------------------------------ add dialog
    public class AddGameDialog : Form
    {
        static readonly string[] Presets = { "Emergency 4", "911: First Responders", "Emergency 4 Deluxe" };
        readonly List<GameInstall> existing;
        TextBox txtPath;
        ComboBox cboName;
        TableLayoutPanel root;
        bool nameEdited;

        public string ExePath { get { return txtPath.Text.Trim().Trim('"'); } }
        public string GameName { get { return cboName.Text.Trim(); } }

        public AddGameDialog(List<GameInstall> existing)
        {
            this.existing = existing;
            Text = "Add Game Install";
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 10f);
            BackColor = Ui.SectionBack;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Padding = new Padding(Ui.S(18), Ui.S(16), Ui.S(18), Ui.S(14));

            root = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 3, RowCount = 3 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var lblPath = new Label { Text = "Executable:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, Ui.S(10), Ui.S(12)) };
            txtPath = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, Ui.S(12)) };
            var btnBrowse = Ui.MakeButton("Browse...", delegate { Browse(); });
            btnBrowse.Anchor = AnchorStyles.Left;
            btnBrowse.Margin = new Padding(Ui.S(8), 0, 0, Ui.S(12));
            txtPath.TextChanged += delegate { SuggestName(); };

            var lblName = new Label { Text = "Name:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, Ui.S(10), 0) };
            cboName = new ComboBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0), DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.CustomSource };
            cboName.Items.AddRange(Presets);
            cboName.AutoCompleteCustomSource.AddRange(Presets);
            cboName.TextUpdate += delegate { nameEdited = true; };
            cboName.SelectionChangeCommitted += delegate { nameEdited = true; };

            var btnRow = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0, Ui.S(20), 0, 0), WrapContents = false };
            var btnCancel = Ui.MakeButton("Cancel", null);
            btnCancel.DialogResult = DialogResult.Cancel;
            var btnSave = Ui.MakeButton("Save", delegate { TrySave(); });
            btnSave.Font = new Font(Font, FontStyle.Bold);
            foreach (var b in new[] { btnCancel, btnSave }) { b.MinimumSize = new Size(Ui.S(100), 0); b.Margin = new Padding(Ui.S(10), 0, 0, 0); }
            btnRow.Controls.Add(btnCancel);
            btnRow.Controls.Add(btnSave);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            root.Controls.Add(lblPath, 0, 0);
            root.Controls.Add(txtPath, 1, 0);
            root.Controls.Add(btnBrowse, 2, 0);
            root.Controls.Add(lblName, 0, 1);
            root.Controls.Add(cboName, 1, 1);
            root.Controls.Add(btnRow, 0, 2);
            root.SetColumnSpan(btnRow, 3);
            Controls.Add(root);

            int w = Ui.S(600);
            ClientSize = new Size(w, root.GetPreferredSize(new Size(w - Padding.Horizontal, 0)).Height + Padding.Vertical);
            Theme.Apply(this);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.TitleBar(this); }

        void Browse()
        {
            using (var ofd = new OpenFileDialog { Title = "Select your EM4 executable", Filter = "Executables (*.exe)|*.exe|All files (*.*)|*.*" })
            {
                try { if (File.Exists(ExePath)) ofd.InitialDirectory = Path.GetDirectoryName(ExePath); } catch { }
                if (ofd.ShowDialog(this) == DialogResult.OK) txtPath.Text = ofd.FileName;
            }
        }

        void SuggestName()
        {
            if (nameEdited) return;
            string dir = "", exe = "";
            try { dir = Path.GetFileName(Path.GetDirectoryName(ExePath).TrimEnd('\\', '/')).ToLowerInvariant(); } catch { }
            try { exe = Path.GetFileNameWithoutExtension(ExePath).ToLowerInvariant(); } catch { }
            // Prefer the install folder name, fall back to the exe name
            string guess = GuessFrom(dir);
            if (guess.Length == 0) guess = exe.Contains("deluxe") ? "Emergency 4 Deluxe" : exe.StartsWith("em4") ? "Emergency 4" : "";
            if (guess.Length > 0) guess = Unique(guess);
            cboName.Text = guess;
        }

        static string GuessFrom(string folder)
        {
            if (folder.Contains("911") && folder.Contains("first responders")) return "911: First Responders";
            if (folder.Contains("emergency 4") && folder.Contains("deluxe")) return "Emergency 4 Deluxe";
            if (folder.Contains("emergency 4")) return "Emergency 4";
            return "";
        }

        string Unique(string name)
        {
            if (!Taken(name)) return name;
            for (int i = 2; ; i++) if (!Taken(name + " (" + i + ")")) return name + " (" + i + ")";
        }

        bool Taken(string name) { return existing.Any(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)); }

        void TrySave()
        {
            string err = null;
            if (ExePath.Length == 0) err = "Please choose the game executable.";
            else if (!File.Exists(ExePath)) err = "That file does not exist:\n" + ExePath;
            else if (!ExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) err = "Please choose an .exe file.";
            else if (GameName.Length == 0) err = "Please enter a name for this game install.";
            else if (Taken(GameName)) err = "A game install named \"" + GameName + "\" already exists. Names must be unique.";
            if (err != null) { MessageBox.Show(this, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            txtPath.Text = Path.GetFullPath(ExePath);
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = g.DpiX / 96f; } catch { }
            Application.Run(new MainForm());
        }
    }
}
