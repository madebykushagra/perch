// Made by Kushagra
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Perch
{
    public class Settings
    {
        public const int Unset = int.MinValue;

        public static readonly string[] AccentNames = { "Electric blue", "Cyan", "Violet", "Amber", "Lime", "White", "Custom" };
        static readonly int[] Accents = { 0x2E8BFF, 0x00E5FF, 0x9A7BFF, 0xFFB038, 0x9BE636, 0xF0F0F0 };
        public static readonly string[] BackNames = { "Black", "Graphite", "Midnight blue" };
        public static readonly string[] ShakeNames = { "Low", "Medium", "High" };
        public static readonly string[] KeyNames = { "None", "Shift", "Ctrl" };
        public static readonly string[] HotkeyNames = { "Ctrl+Shift+Space", "Ctrl+Alt+P", "Win+Shift+P", "Off" };
        public static readonly string[] OpenNames = { "At the mouse", "Last place", "Left edge", "Right edge" };
        public static readonly string[] DragNames = { "Copy, Shift moves", "Windows decides" };

        // name, default, min, max
        static readonly object[][] Spec = {
            new object[] { "accent", 0, 0, 6 }, new object[] { "custom", 0x2E8BFF, 0, 0xFFFFFF },
            new object[] { "back", 0, 0, 2 }, new object[] { "opacity", 96, 50, 100 },
            new object[] { "width", 280, 220, 800 }, new object[] { "rows", 5, 2, 20 },
            new object[] { "rowheight", 38, 30, 60 }, new object[] { "corners", 12, 0, 24 },
            new object[] { "icons", 1, 0, 1 }, new object[] { "shake", 1, 0, 1 },
            new object[] { "sensitivity", 1, 0, 2 }, new object[] { "shakekey", 0, 0, 2 },
            new object[] { "hotkey", 0, 0, 3 }, new object[] { "openat", 0, 0, 3 },
            new object[] { "removeafter", 1, 0, 1 }, new object[] { "dragmode", 0, 0, 1 },
            new object[] { "hideempty", 1, 0, 1 }, new object[] { "autohide", 6, 2, 60 },
            new object[] { "remember", 1, 0, 1 }, new object[] { "sound", 0, 0, 1 },
            new object[] { "shelfzoom", 100, 60, 250 }, new object[] { "settingszoom", 100, 60, 250 },
            new object[] { "shelfx", Unset, Unset, int.MaxValue }, new object[] { "shelfy", Unset, Unset, int.MaxValue },
            new object[] { "settingsx", Unset, Unset, int.MaxValue }, new object[] { "settingsy", Unset, Unset, int.MaxValue } };

        readonly Dictionary<string, int> values = new Dictionary<string, int>();

        public Settings() { Reset(); }

        public void Reset() { foreach (object[] s in Spec) values[(string)s[0]] = (int)s[1]; }

        public int this[string name]
        {
            get { return values[name]; }
            set
            {
                foreach (object[] s in Spec)
                    if ((string)s[0] == name) values[name] = Math.Max((int)s[2], Math.Min((int)s[3], value));
            }
        }

        public bool On(string name) { return values[name] != 0; }

        public Color Accent
        {
            get { return Color.FromArgb(unchecked((int)0xFF000000) | (this["accent"] == 6 ? this["custom"] : Accents[this["accent"]])); }
        }

        public Color Back
        {
            get
            {
                if (this["back"] == 1) return Color.FromArgb(32, 32, 36);
                if (this["back"] == 2) return Color.FromArgb(10, 16, 32);
                return Color.FromArgb(10, 10, 12);
            }
        }

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Perch"); } }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                foreach (string line in File.ReadAllLines(Path.Combine(Dir, "settings.ini")))
                {
                    string[] p = line.Split('=');
                    int v;
                    if (p.Length == 2 && int.TryParse(p[1], out v) && s.values.ContainsKey(p[0])) s[p[0]] = v;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, int> p in values) lines.Add(p.Key + "=" + p.Value);
            Write("settings.ini", lines);
        }

        public static void Write(string file, List<string> lines)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(Path.Combine(Dir, file), lines.ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool StartWithWindows
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("Perch") != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("Perch", "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue("Perch", false);
                }
            }
        }
    }

    // A shake is several quick left-right turns while the left button is held.
    public class ShakeDetector
    {
        public int Sensitivity = 1;
        bool down;
        int lastX, turnX, direction;
        readonly List<int> turns = new List<int>();

        public void Down(int x) { down = true; lastX = turnX = x; direction = 0; turns.Clear(); }
        public void Up() { down = false; }

        // Returns true once, at the moment the shake is recognised. time is in milliseconds.
        public bool Move(int x, int time)
        {
            if (!down) return false;
            int need = Sensitivity == 0 ? 5 : Sensitivity == 1 ? 4 : 3;
            int stroke = Sensitivity == 0 ? 50 : Sensitivity == 1 ? 35 : 25;
            int d = Math.Sign(x - lastX);
            if (d != 0 && direction != 0 && d != direction)
            {
                if (Math.Abs(lastX - turnX) >= stroke) turns.Add(time);
                else turns.Clear();
                turnX = lastX;
            }
            if (d != 0) direction = d;
            lastX = x;
            turns.RemoveAll(delegate(int t) { return unchecked(time - t) > 900; });
            if (turns.Count < need) return false;
            down = false;
            return true;
        }
    }

    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct MouseData { public int x, y, data, flags, time; public IntPtr extra; }
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        public static bool Held(Keys key) { return (GetAsyncKeyState((int)key) & 0x8000) != 0; }
        // 23 is SM_SWAPBUTTON: left-handed mouse setup.
        public static bool DragButtonHeld() { return Held(GetSystemMetrics(23) != 0 ? Keys.RButton : Keys.LButton); }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string display;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO info, uint size, uint flags);

        public static Image FileImage(string path)
        {
            SHFILEINFO i = new SHFILEINFO();
            SHGetFileInfo(path, 0, ref i, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), 0x100);
            if (i.hIcon == IntPtr.Zero) return null;
            using (Icon icon = Icon.FromHandle(i.hIcon))
            {
                Image bmp = icon.ToBitmap();
                DestroyIcon(i.hIcon);
                return bmp;
            }
        }
    }

    // Black and white tray menu, to match the windows.
    class DarkColors : ProfessionalColorTable
    {
        static readonly Color Back = Color.FromArgb(14, 14, 16), Hover = Color.FromArgb(48, 48, 54), Line = Color.FromArgb(70, 70, 76);
        public override Color ToolStripDropDownBackground { get { return Back; } }
        public override Color ImageMarginGradientBegin { get { return Back; } }
        public override Color ImageMarginGradientMiddle { get { return Back; } }
        public override Color ImageMarginGradientEnd { get { return Back; } }
        public override Color MenuBorder { get { return Line; } }
        public override Color MenuItemBorder { get { return Hover; } }
        public override Color MenuItemSelected { get { return Hover; } }
        public override Color SeparatorDark { get { return Line; } }
        public override Color SeparatorLight { get { return Back; } }
        public override Color CheckBackground { get { return Hover; } }
        public override Color CheckSelectedBackground { get { return Hover; } }
        public override Color CheckPressedBackground { get { return Hover; } }
    }

    class DarkMenu : ToolStripProfessionalRenderer
    {
        public DarkMenu() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(14, 14, 16))) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Color.White; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            using (Pen p = new Pen(Color.White, 2))
                e.Graphics.DrawLines(p, new Point[] { new Point(r.X + 3, r.Y + r.Height / 2), new Point(r.X + r.Width / 2 - 1, r.Bottom - 4), new Point(r.Right - 3, r.Y + 4) });
        }
    }

    static class Theme
    {
        public static readonly Color Text = Color.FromArgb(240, 242, 248);
        public static readonly Color Dim = Color.FromArgb(135, 140, 155);

        public static Color Lift(Color c, int by)
        {
            return Color.FromArgb(Math.Min(255, c.R + by), Math.Min(255, c.G + by), Math.Min(255, c.B + by));
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Max(0.1f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // Black tile with a white bird-dot resting on a bar.
        public static Icon Logo()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (GraphicsPath tile = Round(new RectangleF(0, 0, 31, 31), 8))
                using (Pen edge = new Pen(Color.FromArgb(150, 150, 150), 1))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillPath(Brushes.Black, tile);
                    g.DrawPath(edge, tile);
                    g.FillEllipse(Brushes.White, 10, 6, 12, 12);
                    g.FillRectangle(Brushes.White, 6, 21, 20, 4);
                }
                IntPtr h = bmp.GetHicon();
                Icon copy = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return copy;
            }
        }
    }

    // A dark, borderless, draggable window that paints itself and remembers its clickable areas.
    public class DarkForm : Form
    {
        protected class Hit { public RectangleF R; public Action Click; public Action<int> Wheel; public string Item; }
        readonly List<Hit> hits = new List<Hit>();
        protected readonly Settings Cfg;
        protected float S = 1f;
        protected Graphics G;
        bool dragging;
        Point grab;

        public DarkForm(Settings cfg)
        {
            Cfg = cfg;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX / 96f;
            S = dpi;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
        }

        protected void Fit(int w, int h)
        {
            baseW = w; baseH = h;
            Size size = new Size((int)(w * S), (int)(h * S));
            if (ClientSize != size) ClientSize = size;
            using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, size.Width, size.Height), Cfg["corners"] * S))
            {
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            hits.Clear();
            G = e.Graphics;
            G.Clear(Cfg.Back);
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            G.ScaleTransform(S, S);
            Draw();
            DrawGrip();
        }

        // Resizing: drag any edge or corner, or hold Ctrl and turn the wheel.
        float dpi = 1f;
        int zoom = 100, sides, baseW, baseH, startZoom;
        Point startMouse;
        Rectangle startBounds;

        protected virtual int SavedZoom { get { return 100; } set { } }

        public void SetZoom(int percent)
        {
            percent = Math.Max(60, Math.Min(250, percent));
            if (baseW > 0)
            {
                Rectangle wa = Screen.FromControl(this).WorkingArea;
                int most = (int)(100 * Math.Min(wa.Width / (baseW * dpi), wa.Height / (baseH * dpi)));
                percent = Math.Min(percent, Math.Max(60, most));
            }
            zoom = percent;
            S = dpi * zoom / 100f;
            if (baseW > 0) Fit(baseW, baseH);
            Invalidate();
        }

        // 1 left, 2 right, 4 top, 8 bottom
        protected int Sides(Point p)
        {
            int edge = (int)(7 * dpi), corner = (int)(16 * dpi), w = ClientSize.Width, h = ClientSize.Height;
            bool cx = p.X < corner || p.X >= w - corner, cy = p.Y < corner || p.Y >= h - corner;
            int m = cx && cy ? corner : edge;
            return (p.X < m ? 1 : p.X >= w - m ? 2 : 0) | (p.Y < m ? 4 : p.Y >= h - m ? 8 : 0);
        }

        static Cursor CursorFor(int s)
        {
            if (s == 5 || s == 10) return Cursors.SizeNWSE;
            if (s == 6 || s == 9) return Cursors.SizeNESW;
            return (s & 3) != 0 ? Cursors.SizeWE : Cursors.SizeNS;
        }

        protected virtual void DoResize(int w, int h, int which)
        {
            float rw = w / (float)startBounds.Width, rh = h / (float)startBounds.Height;
            float ratio = (which & 3) == 0 ? rh : (which & 12) == 0 ? rw : Math.Abs(rw - 1) > Math.Abs(rh - 1) ? rw : rh;
            SetZoom((int)Math.Round(startZoom * ratio));
        }

        void ResizeTo(Point mouse)
        {
            int dx = mouse.X - startMouse.X, dy = mouse.Y - startMouse.Y;
            int w = startBounds.Width + ((sides & 2) != 0 ? dx : (sides & 1) != 0 ? -dx : 0);
            int h = startBounds.Height + ((sides & 8) != 0 ? dy : (sides & 4) != 0 ? -dy : 0);
            DoResize(w, h, sides);
            // The opposite edge stays where it was.
            Location = new Point((sides & 1) != 0 ? startBounds.Right - Width : startBounds.X,
                                 (sides & 4) != 0 ? startBounds.Bottom - Height : startBounds.Y);
        }

        void DrawGrip()
        {
            float w = ClientSize.Width / S, h = ClientSize.Height / S;
            using (Pen p = new Pen(Theme.Dim, 1))
                for (int i = 4; i <= 10; i += 3) G.DrawLine(p, w - i - 2, h - 2, w - 2, h - i - 2);
        }

        protected virtual void Draw() { }

        protected Color Card { get { return Theme.Lift(Cfg.Back, 20); } }

        protected void Label(string s, float size, Color c, RectangleF r, StringAlignment align)
        {
            using (Font f = new Font("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(c))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = align;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                G.DrawString(s, f, b, r, sf);
            }
        }

        protected void Fill(RectangleF r, Color c)
        {
            using (GraphicsPath p = Theme.Round(r, Math.Min(Cfg["corners"], 8)))
            using (SolidBrush b = new SolidBrush(c)) G.FillPath(b, p);
        }

        protected void Button(RectangleF r, string text, Color back, Color fore, Action click)
        {
            Fill(r, back);
            Label(text, 13, fore, r, StringAlignment.Center);
            OnHit(r, click);
        }

        protected void OnHit(RectangleF r, Action click) { Hit h = new Hit(); h.R = r; h.Click = click; hits.Add(h); }
        protected void OnWheel(RectangleF r, Action<int> wheel) { Hit h = new Hit(); h.R = r; h.Wheel = wheel; hits.Add(h); }
        protected void OnItem(RectangleF r, string item) { Hit h = new Hit(); h.R = r; h.Item = item; hits.Add(h); }

        // Later areas sit on top of earlier ones.
        protected Hit Find(Point p, Predicate<Hit> want)
        {
            PointF u = new PointF(p.X / S, p.Y / S);
            for (int i = hits.Count - 1; i >= 0; i--) if (want(hits[i]) && hits[i].R.Contains(u)) return hits[i];
            return null;
        }

        protected void Place(int x, int y)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (x == Settings.Unset || y == Settings.Unset) { x = wa.Right - Width - 12; y = wa.Bottom - Height - 12; }
            else wa = Screen.FromRectangle(new Rectangle(x, y, Width, Height)).WorkingArea;
            Location = new Point(Math.Max(wa.Left, Math.Min(x, wa.Right - Width)),
                                 Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Sides(e.Location) != 0)
            {
                sides = Sides(e.Location); startMouse = PointToScreen(e.Location); startBounds = Bounds; startZoom = zoom;
                base.OnMouseDown(e);
                return;
            }
            if (e.Button == MouseButtons.Left && Find(e.Location, delegate(Hit h) { return h.Click != null || h.Item != null; }) == null)
            { dragging = true; grab = e.Location; }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (sides != 0) ResizeTo(PointToScreen(e.Location));
            else if (dragging) Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y);
            else if (Sides(e.Location) != 0) Cursor = CursorFor(Sides(e.Location));
            else Cursor = Find(e.Location, delegate(Hit h) { return h.Click != null || h.Item != null; }) != null ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (sides != 0) { sides = 0; SavedZoom = zoom; Moved(); }
            if (dragging) { dragging = false; Moved(); }
            base.OnMouseUp(e);
        }

        protected virtual void Moved() { }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (Sides(e.Location) != 0) return;
            Hit h = Find(e.Location, delegate(Hit x) { return x.Click != null; });
            if (h != null && e.Button == MouseButtons.Left) { h.Click(); Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((Control.ModifierKeys & Keys.Control) != 0)
            {
                SetZoom(zoom + Math.Sign(e.Delta) * 10);
                SavedZoom = zoom;
                return;
            }
            Hit h = Find(e.Location, delegate(Hit x) { return x.Wheel != null; });
            if (h != null && e.Delta != 0) { h.Wheel(Math.Sign(e.Delta)); Invalidate(); }
        }
    }

    public class Shelf : DarkForm
    {
        public readonly List<string> Items = new List<string>();
        readonly App app;
        readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        readonly System.Windows.Forms.Timer unused = new System.Windows.Forms.Timer();
        int scroll;
        string pressed;
        Point pressedAt;
        bool draggingOut, over;

        public Shelf(App a) : base(a.Settings)
        {
            app = a; Text = "Perch"; TopMost = true; AllowDrop = true;
            if (Cfg.On("remember"))
                try { Items.AddRange(File.ReadAllLines(Path.Combine(Settings.Dir, "items.txt"))); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            // A shelf opened by a shake that never got a file closes itself.
            unused.Tick += delegate
            {
                if (Native.DragButtonHeld() || Bounds.Contains(Cursor.Position)) return;
                unused.Stop();
                if (Items.Count == 0) Hide();
            };
            Apply();
        }

        // Appearing must not steal focus from the window the file is being dragged from.
        protected override bool ShowWithoutActivation { get { return true; } }

        public void Apply()
        {
            Opacity = Cfg["opacity"] / 100.0;
            SetZoom(Cfg["shelfzoom"]);
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int room = Math.Max(2, (int)((wa.Height / S - 96) / Cfg["rowheight"]));
            if (Cfg["rows"] > room) Cfg["rows"] = room;
            int rows = Cfg["rows"];
            Fit(Cfg["width"], 44 + rows * Cfg["rowheight"] + 52);
            scroll = Math.Max(0, Math.Min(scroll, Items.Count - rows));
            Invalidate();
        }

        protected override int SavedZoom { set { Cfg["shelfzoom"] = value; Cfg.Save(); } }

        protected override void DoResize(int w, int h, int which)
        {
            if ((which & 3) != 0) Cfg["width"] = (int)Math.Round(w / S);
            if ((which & 12) != 0) Cfg["rows"] = (int)Math.Round((h / S - 96) / Cfg["rowheight"]);
            Apply();
        }

        public void Open(bool byShake)
        {
            Prune();
            Apply();
            if (!Visible)
            {
                int at = Cfg["openat"];
                Point m = Cursor.Position;
                Rectangle wa = Screen.FromPoint(m).WorkingArea;
                if (at == 0) Place(m.X + 30, m.Y - Height / 2);
                else if (at == 1) Place(Cfg["shelfx"], Cfg["shelfy"]);
                else if (at == 2) Place(wa.Left + 8, wa.Top + (wa.Height - Height) / 2);
                else Place(wa.Right - Width - 8, wa.Top + (wa.Height - Height) / 2);
                Show();
                if (Cfg.On("sound")) SystemSounds.Asterisk.Play();
            }
            unused.Stop();
            if (byShake && Items.Count == 0) { unused.Interval = Cfg["autohide"] * 1000; unused.Start(); }
        }

        public void Toggle() { if (Visible) Hide(); else Open(false); }

        public void Add(IEnumerable<string> paths)
        {
            foreach (string p in paths)
                if ((File.Exists(p) || Directory.Exists(p)) && !Items.Contains(p)) Items.Add(p);
            unused.Stop();
            Store();
        }

        void Remove(IEnumerable<string> paths)
        {
            foreach (string p in new List<string>(paths)) Items.Remove(p);
            Store();
            if (Items.Count == 0 && Cfg.On("hideempty")) Hide();
        }

        public void Clear() { Items.Clear(); Store(); }

        // Entries whose file has been moved or deleted are dropped. Files themselves are never touched.
        void Prune() { if (Items.RemoveAll(delegate(string p) { return !File.Exists(p) && !Directory.Exists(p); }) > 0) Store(); }

        public void Store()
        {
            Settings.Write("items.txt", Cfg.On("remember") ? Items : new List<string>());
            scroll = Math.Max(0, Math.Min(scroll, Items.Count - Cfg["rows"]));
            Invalidate();
        }

        protected override void Moved() { Cfg["shelfx"] = Left; Cfg["shelfy"] = Top; Cfg.Save(); }

        protected override void Draw()
        {
            float w = Cfg["width"], rh = Cfg["rowheight"];
            int rows = Cfg["rows"];
            Color acc = Cfg.Accent;
            G.FillEllipse(Brushes.White, 16, 12, 12, 12); G.FillRectangle(Brushes.White, 12, 26, 20, 3);
            Label("Perch" + (Items.Count > 0 ? "  " + Items.Count : ""), 15, Theme.Text, new RectangleF(40, 8, 120, 28), StringAlignment.Near);
            Button(new RectangleF(w - 36, 9, 26, 26), "x", Card, Theme.Text, Hide);
            Button(new RectangleF(w - 66, 9, 26, 26), "...", Card, Theme.Text, app.ShowSettings);

            OnWheel(new RectangleF(0, 44, w, rows * rh), delegate(int d)
                { scroll = Math.Max(0, Math.Min(scroll - d, Items.Count - rows)); });
            if (Items.Count == 0)
                Label("Drop files here", 14, over ? acc : Theme.Dim, new RectangleF(0, 44, w, rows * rh), StringAlignment.Center);
            for (int i = 0; i < rows && scroll + i < Items.Count; i++)
            {
                string path = Items[scroll + i];
                RectangleF r = new RectangleF(10, 44 + i * rh, w - 20, rh - 4);
                Fill(r, Card);
                OnItem(r, path);
                float left = 20;
                if (Cfg.On("icons"))
                {
                    Image img;
                    if (!images.TryGetValue(path, out img)) images[path] = img = Native.FileImage(path);
                    float side = Math.Min(24, rh - 10);
                    if (img != null) G.DrawImage(img, left, r.Y + (r.Height - side) / 2, side, side);
                    else using (SolidBrush b = new SolidBrush(acc)) G.FillRectangle(b, left + 5, r.Y + r.Height / 2 - 6, 9, 12);
                    left += side + 8;
                }
                Label(Path.GetFileName(path), 13, Theme.Text, new RectangleF(left, r.Y, w - left - 42, r.Height), StringAlignment.Near);
                Button(new RectangleF(w - 36, r.Y + (r.Height - 20) / 2, 20, 20), "x", Card, Theme.Dim,
                       delegate { Remove(new string[] { path }); });
            }

            float y = 44 + rows * rh + 8;
            if (Items.Count > 0)
            {
                RectangleF all = new RectangleF(10, y, w - 90, 34);
                Fill(all, acc);
                Label("Drag all " + Items.Count, 13, acc.GetBrightness() > 0.45f ? Color.Black : Color.White, all, StringAlignment.Center);
                OnItem(all, "*");
                Button(new RectangleF(w - 72, y, 62, 34), "Clear", Card, Theme.Text, Clear);
            }
            if (over)
                using (GraphicsPath p = Theme.Round(new RectangleF(1, 1, w - 2, 44 + rows * rh + 50), Cfg["corners"]))
                using (Pen pen = new Pen(acc, 2)) G.DrawPath(pen, p);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Hit button = Find(e.Location, delegate(Hit x) { return x.Click != null; });
            Hit item = Find(e.Location, delegate(Hit x) { return x.Item != null; });
            pressed = Sides(e.Location) == 0 && button == null && item != null && e.Button == MouseButtons.Left ? item.Item : null;
            pressedAt = e.Location;
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed == null || e.Button != MouseButtons.Left) return;
            Size slack = SystemInformation.DragSize;
            if (Math.Abs(e.X - pressedAt.X) < slack.Width && Math.Abs(e.Y - pressedAt.Y) < slack.Height) return;
            string what = pressed;
            pressed = null;
            DragOut(what == "*" ? Items.ToArray() : new string[] { what });
        }

        void DragOut(string[] paths)
        {
            Prune();
            paths = Array.FindAll(paths, delegate(string p) { return Items.Contains(p); });
            if (paths.Length == 0) return;
            DragDropEffects allowed = DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
            if (Cfg["dragmode"] == 0)
                allowed = Native.Held(Keys.ShiftKey) ? DragDropEffects.Move : DragDropEffects.Copy;
            draggingOut = true;
            DragDropEffects done;
            try { done = DoDragDrop(new DataObject(DataFormats.FileDrop, paths), allowed); }
            finally { draggingOut = false; }
            Prune();
            if (done != DragDropEffects.None && Cfg.On("removeafter")) Remove(paths);
            if (Items.Count == 0 && Cfg.On("hideempty") && done != DragDropEffects.None) Hide();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            Hit item = Find(e.Location, delegate(Hit x) { return x.Item != null; });
            if (item == null || item.Item == "*") return;
            try { Process.Start(item.Item); }
            catch (Win32Exception) { }
            catch (FileNotFoundException) { Prune(); }
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            // Never ask for Move here: the source must keep its file.
            e.Effect = DragDropEffects.None;
            if (!draggingOut && e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : e.AllowedEffect & DragDropEffects.Link;
            over = e.Effect != DragDropEffects.None;
            Invalidate();
        }

        protected override void OnDragLeave(EventArgs e) { over = false; Invalidate(); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            over = false;
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null && !draggingOut) Add(paths);
            Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            base.OnFormClosing(e);
        }
    }

    public class DialogForm : DarkForm
    {
        public DialogForm(Settings cfg, int w, int h) : base(cfg)
        {
            TopMost = true;
            Fit(w, h);
            SetZoom(cfg["settingszoom"]);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        }

        // Its size follows Settings, without changing the saved Settings size.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            if (e.KeyCode == Keys.Enter) DialogResult = DialogResult.OK;
        }

        protected void Choices(float y, float w, string yes)
        {
            float half = (w - 50) / 2;
            Button(new RectangleF(20, y, half, 34), "Cancel", Card, Theme.Text, delegate { DialogResult = DialogResult.Cancel; });
            Button(new RectangleF(30 + half, y, half, 34), yes, Cfg.Accent,
                   Cfg.Accent.GetBrightness() > 0.45f ? Color.Black : Color.White, delegate { DialogResult = DialogResult.OK; });
        }
    }

    public class ConfirmForm : DialogForm
    {
        readonly string question;
        public ConfirmForm(Settings cfg, string text) : base(cfg, 300, 120) { question = text; Text = "Perch"; }

        protected override void Draw()
        {
            Label(question, 14, Theme.Text, new RectangleF(0, 20, 300, 30), StringAlignment.Center);
            Choices(68, 300, "Reset");
        }
    }

    public class ColourForm : DialogForm
    {
        public int Rgb;
        string typed = "";

        public ColourForm(Settings cfg) : base(cfg, 320, 370) { Rgb = cfg.Accent.ToArgb() & 0xFFFFFF; Text = "Pick colour"; }

        static Color Solid(int rgb) { return Color.FromArgb(unchecked((int)0xFF000000) | rgb); }

        // Type a six-figure colour code such as 2E8BFF.
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            if (!Uri.IsHexDigit(e.KeyChar)) return;
            typed = (typed.Length >= 6 ? "" : typed) + char.ToUpper(e.KeyChar);
            if (typed.Length == 6) Rgb = Convert.ToInt32(typed, 16);
            Invalidate();
        }

        void Channel(float y, string name, int shift)
        {
            int value = (Rgb >> shift) & 255;
            Action<int> step = delegate(int d)
            {
                int v = Math.Max(0, Math.Min(255, ((Rgb >> shift) & 255) + d * 15));
                Rgb = (Rgb & ~(255 << shift)) | (v << shift);
                typed = "";
                Invalidate();
            };
            Label(name, 13, Theme.Text, new RectangleF(20, y, 90, 28), StringAlignment.Near);
            Button(new RectangleF(140, y, 28, 28), "-", Card, Theme.Text, delegate { step(-1); });
            Label(value.ToString(), 13, Theme.Text, new RectangleF(168, y, 104, 28), StringAlignment.Center);
            Button(new RectangleF(272, y, 28, 28), "+", Card, Theme.Text, delegate { step(1); });
            OnWheel(new RectangleF(140, y, 160, 28), step);
        }

        protected override void Draw()
        {
            Label("Pick colour", 16, Theme.Text, new RectangleF(20, 12, 200, 28), StringAlignment.Near);
            int[] swatches = {
                0x2E8BFF, 0x00E5FF, 0x00D4A0, 0x9BE636, 0xFFE14D, 0xFFB038, 0xFF7A30,
                0xFF4D5E, 0xFF5CA8, 0xD96BFF, 0x9A7BFF, 0x5B6CFF, 0xF0F0F0, 0x9A9AA4 };
            for (int i = 0; i < swatches.Length; i++)
            {
                int c = swatches[i];
                RectangleF r = new RectangleF(20 + (i % 7) * 41, 50 + (i / 7) * 41, 34, 34);
                Fill(r, Solid(c));
                if (c == Rgb) using (Pen p = new Pen(Theme.Text, 2)) G.DrawRectangle(p, r.X - 2, r.Y - 2, r.Width + 4, r.Height + 4);
                OnHit(r, delegate { Rgb = c; typed = ""; });
            }
            Channel(142, "Red", 16);
            Channel(176, "Green", 8);
            Channel(210, "Blue", 0);
            Fill(new RectangleF(20, 252, 280, 34), Solid(Rgb));
            Label("#" + (typed.Length > 0 && typed.Length < 6 ? typed + "_" : Rgb.ToString("X6")), 14,
                  Solid(Rgb).GetBrightness() > 0.45f ? Color.Black : Color.White, new RectangleF(20, 252, 280, 34), StringAlignment.Center);
            Label("Or type a colour code", 12, Theme.Dim, new RectangleF(0, 292, 320, 22), StringAlignment.Center);
            Choices(322, 320, "Use it");
        }
    }

    public class SettingsForm : DarkForm
    {
        readonly App app;
        int page;
        int row;
        const int W = 420;

        public SettingsForm(App a) : base(a.Settings)
        {
            app = a; Text = "Perch settings";
            Fit(W, 540);
            SetZoom(a.Settings["settingszoom"]);
            Place(Cfg["settingsx"], Cfg["settingsy"]);
        }

        protected override int SavedZoom { set { Cfg["settingszoom"] = value; Cfg.Save(); } }
        protected override void Moved() { Cfg["settingsx"] = Left; Cfg["settingsy"] = Top; Cfg.Save(); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); }

        void Changed() { Cfg.Save(); SetZoom(Cfg["settingszoom"]); app.Apply(); Invalidate(); }

        float Next(string label)
        {
            float y = 100 + row++ * 38;
            Label(label, 13, Theme.Text, new RectangleF(22, y, 210, 30), StringAlignment.Near);
            return y;
        }

        void Toggle(string label, bool on, Action flip)
        {
            float y = Next(label);
            RectangleF r = new RectangleF(W - 62, y + 5, 40, 20);
            using (GraphicsPath p = Theme.Round(r, 10))
            using (SolidBrush b = new SolidBrush(on ? Cfg.Accent : Theme.Lift(Cfg.Back, 55))) G.FillPath(b, p);
            using (SolidBrush b = new SolidBrush(on ? Cfg.Back : Theme.Text))
                G.FillEllipse(b, on ? r.X + 23 : r.X + 3, r.Y + 3, 14, 14);
            OnHit(r, delegate { flip(); Changed(); });
        }

        void Flag(string label, string key) { Toggle(label, Cfg.On(key), delegate { Cfg[key] = 1 - Cfg[key]; }); }

        void Choice(string label, string key, string[] names)
        {
            float y = Next(label);
            Action<int> step = delegate(int d) { Cfg[key] = (Cfg[key] + d + names.Length) % names.Length; Changed(); };
            RectangleF r = new RectangleF(W - 182, y + 1, 160, 28);
            Button(r, names[Cfg[key]], Card, key == "accent" ? Cfg.Accent : Theme.Text, delegate { step(1); });
            OnWheel(r, step);
        }

        void Number(string label, string key, int by, string unit)
        {
            float y = Next(label);
            Action<int> step = delegate(int d) { Cfg[key] = Cfg[key] + d * by; Changed(); };
            Button(new RectangleF(W - 182, y + 1, 28, 28), "-", Card, Theme.Text, delegate { step(-1); });
            Label(Cfg[key] + unit, 13, Theme.Text, new RectangleF(W - 154, y, 104, 30), StringAlignment.Center);
            Button(new RectangleF(W - 50, y + 1, 28, 28), "+", Card, Theme.Text, delegate { step(1); });
            OnWheel(new RectangleF(W - 182, y, 160, 30), step);
        }

        void PickColour()
        {
            using (ColourForm d = new ColourForm(Cfg))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                Cfg["custom"] = d.Rgb;
                Cfg["accent"] = 6;
            }
        }

        protected override void Draw()
        {
            row = 0;
            Label("Perch settings", 18, Theme.Text, new RectangleF(22, 14, 240, 30), StringAlignment.Near);
            Button(new RectangleF(W - 50, 16, 28, 28), "x", Card, Theme.Text, Close);
            string[] tabs = { "Look", "Opening", "Files" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                Button(new RectangleF(22 + i * 127, 56, 121, 30), tabs[i], page == i ? Cfg.Accent : Card,
                       page != i ? Theme.Text : Cfg.Accent.GetBrightness() > 0.45f ? Color.Black : Color.White,
                       delegate { page = n; });
            }

            if (page == 0)
            {
                Choice("Accent colour", "accent", Settings.AccentNames);
                float y = Next("Your own colour");
                Button(new RectangleF(W - 182, y + 1, 160, 28), "Pick colour", Card, Theme.Text,
                       delegate { PickColour(); Changed(); });
                Choice("Background", "back", Settings.BackNames);
                Number("Opacity", "opacity", 2, "%");
                Number("Shelf width", "width", 20, " px");
                Number("Files visible", "rows", 1, "");
                Number("Row height", "rowheight", 2, " px");
                Number("Corner roundness", "corners", 2, "");
                Flag("File icons", "icons");
            }
            else if (page == 1)
            {
                Toggle("Start with Windows", Settings.StartWithWindows,
                       delegate { Settings.StartWithWindows = !Settings.StartWithWindows; });
                Flag("Open by shaking while dragging", "shake");
                Choice("Shake sensitivity", "sensitivity", Settings.ShakeNames);
                Choice("Key to hold while shaking", "shakekey", Settings.KeyNames);
                Choice("Keyboard shortcut", "hotkey", Settings.HotkeyNames);
                Choice("Where it opens", "openat", Settings.OpenNames);
                Number("Close if nothing dropped", "autohide", 1, " sec");
                Flag("Sound on open", "sound");
            }
            else
            {
                Choice("Dragging out", "dragmode", Settings.DragNames);
                Flag("Remove from shelf after drag out", "removeafter");
                Flag("Close when emptied", "hideempty");
                Flag("Remember files after restart", "remember");
            }
            Button(new RectangleF(22, 492, W - 44, 30), "Reset all to default", Card, Theme.Dim, delegate
            {
                using (ConfirmForm c = new ConfirmForm(Cfg, "Reset all Perch settings?"))
                    if (c.ShowDialog(this) != DialogResult.OK) return;
                Cfg.Reset(); Changed();
            });
        }
    }

    class HotkeyWindow : NativeWindow, IDisposable
    {
        public Action Pressed;
        public HotkeyWindow() { CreateParams cp = new CreateParams(); cp.Caption = ""; CreateHandle(cp); }

        public bool Set(int choice)
        {
            Native.UnregisterHotKey(Handle, 1);
            // modifiers: 1 Alt, 2 Ctrl, 4 Shift, 8 Win
            if (choice == 0) return Native.RegisterHotKey(Handle, 1, 6, (uint)Keys.Space);
            if (choice == 1) return Native.RegisterHotKey(Handle, 1, 3, (uint)Keys.P);
            if (choice == 2) return Native.RegisterHotKey(Handle, 1, 12, (uint)Keys.P);
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x312 && Pressed != null) Pressed();
            base.WndProc(ref m);
        }

        public void Dispose() { Native.UnregisterHotKey(Handle, 1); DestroyHandle(); }
    }

    public class App : ApplicationContext
    {
        public readonly Settings Settings = Settings.Load();
        readonly Shelf shelf;
        SettingsForm settingsForm;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ShakeDetector shake = new ShakeDetector();
        readonly HotkeyWindow hotkey = new HotkeyWindow();
        readonly Native.HookProc proc;
        IntPtr hook;
        Icon icon;
        int appliedHotkey = -1;

        public App()
        {
            shelf = new Shelf(this);
            IntPtr force = shelf.Handle;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenu();
            menu.Items.Add("Show shelf", null, delegate { shelf.Open(false); });
            menu.Items.Add("Clear shelf", null, delegate { shelf.Clear(); });
            menu.Items.Add("Settings", null, delegate { ShowSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Quit(); });
            menu.Items.Add("Made by Kushagra").Enabled = false;
            tray.ContextMenuStrip = menu;
            tray.Text = "Perch";
            tray.MouseUp += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) shelf.Toggle(); };
            hotkey.Pressed = shelf.Toggle;
            proc = Mouse;
            hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);
            Apply();
            tray.Visible = true;
        }

        public void Apply()
        {
            shake.Sensitivity = Settings["sensitivity"];
            if (appliedHotkey != Settings["hotkey"])
            {
                appliedHotkey = Settings["hotkey"];
                if (!hotkey.Set(appliedHotkey))
                    tray.ShowBalloonTip(5000, "Perch", "Another app already uses that shortcut. Pick a different one.", ToolTipIcon.Warning);
            }
            Icon old = icon;
            icon = Theme.Logo();
            tray.Icon = icon;
            if (old != null) old.Dispose();
            shelf.Apply();
        }

        // Runs for every mouse event in Windows, so it does as little as possible.
        IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Settings.On("shake"))
            {
                int msg = w.ToInt32();
                if (msg == 0x201 || msg == 0x200 || msg == 0x202)
                {
                    Native.MouseData d = (Native.MouseData)Marshal.PtrToStructure(l, typeof(Native.MouseData));
                    if (msg == 0x201) shake.Down(d.x);
                    else if (msg == 0x202) shake.Up();
                    else if (shake.Move(d.x, d.time) && KeyHeld()) shelf.BeginInvoke(new Action(delegate { shelf.Open(true); }));
                }
            }
            return Native.CallNextHookEx(hook, code, w, l);
        }

        bool KeyHeld()
        {
            int k = Settings["shakekey"];
            if (k == 0) return true;
            return Native.Held(k == 1 ? Keys.ShiftKey : Keys.ControlKey);
        }

        public void ShowSettings()
        {
            if (settingsForm == null)
            {
                settingsForm = new SettingsForm(this);
                settingsForm.FormClosed += delegate { settingsForm = null; };
            }
            settingsForm.Show();
            settingsForm.Activate();
        }

        void Quit()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hotkey.Dispose();
            shelf.Store();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (Mutex m = new Mutex(true, "Perch_SingleInstance", out first))
            {
                if (!first) return;
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App());
            }
        }
    }
}
