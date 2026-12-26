// Colors, fonts and the controls of the window. Everything is painted here, so the window follows the dark or light setting of Windows.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Runtime.InteropServices; using System.Windows.Forms;

namespace A16 {
static class Look {
    // Blue and green only say "CPU" and "GPU". Amber = too warm, red = the CPU is cut or the app is about to hand back to the laptop
    public static Color Back, Line, Track, Hover, Text, Dim, Pick, OnPick, Cpu, Gpu, Battery, Warn, Crit, CritFill; public static bool Dark = true;
    public static readonly Color Glass = Color.FromArgb(18, 20, 24), GlassText = Color.FromArgb(238, 240, 243), GlassDim = Color.FromArgb(167, 174, 185), GlassWarn = Color.FromArgb(251, 179, 21), GlassCrit = Color.FromArgb(255, 122, 117);
    public static float S = 1; public static int Px(double v) { return (int)Math.Round(v * S); }
    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    static Look() { Use(true); }
    static Color C(int rgb) { return Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255); }
    public static void Use(bool dark) {
        Dark = dark; Back = C(dark ? 0x1b1e23 : 0xfbfcfd); Line = C(dark ? 0x30353d : 0xdde1e7); Track = C(dark ? 0x363c46 : 0xdbe0e7); Hover = C(dark ? 0x282d35 : 0xeceff3); Text = C(dark ? 0xeef0f3 : 0x191c21); Dim = C(dark ? 0xa7aeb9 : 0x59616d);
        Pick = C(dark ? 0xeef0f3 : 0x23272e); OnPick = C(dark ? 0x16181c : 0xffffff); Cpu = C(dark ? 0x338ced : 0x257de0); Gpu = C(dark ? 0x00a888 : 0x00a383); Battery = C(dark ? 0xa7aeb9 : 0x6b7482); Warn = C(dark ? 0xfbb315 : 0x8a5a00); Crit = C(dark ? 0xff7a75 : 0xc02e30); CritFill = C(dark ? 0xeb6263 : 0xdc3c3d);
    }
    // "AppsUseLightTheme" for windows, "SystemUsesLightTheme" for the taskbar
    public static bool Light(string what) { try { object v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", what, 0); return v is int && (int)v == 1; } catch { return false; } }
    public static Color Tone(double v, double warm, double stop, Color normal) { return v >= stop ? Crit : v >= warm ? Warn : normal; }
    public static Color GlassTone(double v, double warm, double stop) { return v >= stop ? GlassCrit : v >= warm ? GlassWarn : GlassText; }
    // Sizes are pixels at 100 % scaling. Fonts are kept, never disposed
    public static Font Font(double px, bool bold) {
        string k = px + (bold ? "b" : ""); Font f; if (!fonts.TryGetValue(k, out f)) fonts[k] = f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", (float)(px * S), FontStyle.Regular, GraphicsUnit.Pixel); return f;
    }
    public const TextFormatFlags Left = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter, Right = Left | TextFormatFlags.Right, Middle = Left | TextFormatFlags.HorizontalCenter;
    static readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1));
    public static int Wide(string t, double px, bool bold) { return TextRenderer.MeasureText(ruler, t, Font(px, bold), new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width; }
    public static void Write(Graphics g, string t, Rectangle r, double px, bool bold, Color c, TextFormatFlags f) { TextRenderer.DrawText(g, t, Font(px, bold), r, c, f); }
    public static GraphicsPath Round(RectangleF r, float radius) {
        GraphicsPath p = new GraphicsPath(); float d = Math.Min(2 * radius, Math.Min(r.Width, r.Height)); if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    public static void Fill(Graphics g, RectangleF r, double radius, Color c) { if (r.Width <= 0 || r.Height <= 0) return; g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Round(r, (float)(radius * S))) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p); }
    public static void Frame(Graphics g, Rectangle r, double radius, Color c, float width) { g.SmoothingMode = SmoothingMode.AntiAlias; using (GraphicsPath p = Round(new RectangleF(r.X + width / 2, r.Y + width / 2, r.Width - width, r.Height - width), (float)(radius * S))) using (Pen n = new Pen(c, width)) g.DrawPath(n, p); }
    public static void Focus(Graphics g, Control c) { Frame(g, c.ClientRectangle, 6, Text, Px(2)); }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int v, int size);
    static void Dwm(IntPtr w, int what, int v) { try { DwmSetWindowAttribute(w, what, ref v, 4); } catch { } }
    // Title bar in the color of the window
    public static void Title(IntPtr w) { Dwm(w, 20, Dark ? 1 : 0); Dwm(w, 35, ColorTranslator.ToWin32(Back)); Dwm(w, 36, ColorTranslator.ToWin32(Text)); }
    // Rounded corners from Windows itself, without a border line
    public static void Corners(IntPtr w) { Dwm(w, 33, 2); Dwm(w, 34, unchecked((int)0xFFFFFFFE)); }
}

// A page of the window: the texts and lines are painted, only what can be clicked is a control. Tip gives the tooltip for a painted text
class Page : System.Windows.Forms.Panel {
    public Action<Graphics> Draw; public Func<Point, string> Tip; public ToolTip Tips; string shown = "";
    public Page() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Look.Back); if (Draw != null) Draw(e.Graphics); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); string t = Tip == null ? "" : Tip(e.Location); if (t != shown) { shown = t; Tips.SetToolTip(this, t); } }
}

class PushButton : Button {
    bool over; public string Glyph = "";     // "-", "+" or "back" is drawn, anything else is text
    public PushButton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
    protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); Invalidate(); } protected override void OnMouseLeave(EventArgs e) { over = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Back); Rectangle r = ClientRectangle; bool back = Glyph == "back"; if (over && Enabled) Look.Fill(g, r, 6, Look.Hover); if (!back) Look.Frame(g, r, 6, Look.Line, Look.Px(1));
        Color c = Enabled ? Look.Text : Look.Dim; int x = Width / 2, y = Height / 2, d = Look.Px(5);
        if (Glyph == "") Look.Write(g, Text, r, Height < Look.Px(30) ? 12 : 13, false, c, Look.Middle);
        else using (Pen p = new Pen(c, 1.5f * Look.S)) {
            if (back) { d = Look.Px(6); p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.DrawLine(p, x - d, y, x + d, y); g.DrawLines(p, new Point[] { new Point(x - Look.Px(1), y - Look.Px(5)), new Point(x - d, y), new Point(x - Look.Px(1), y + Look.Px(5)) }); }
            else { g.SmoothingMode = SmoothingMode.None; g.DrawLine(p, x - d, y, x + d, y); if (Glyph == "+") g.DrawLine(p, x, y - d, x, y + d); }
        }
        if (Focused && ShowFocusCues) Look.Focus(g, this);
    }
}

// One of the three modes: a name and what it is about. Not a RadioButton: that one clicks itself as soon as it gets the focus, and a mode must not change by accident
class ModeButton : Button {
    bool over, on; public string Sub = ""; public bool Faint;
    public ModeButton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.RadioButton; }
    public bool Checked { get { return on; } set { on = value; AccessibleDescription = Sub + (value ? ", selected" : ""); Invalidate(); } }
    protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); Invalidate(); } protected override void OnMouseLeave(EventArgs e) { over = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Hover); if (Checked) Look.Fill(g, ClientRectangle, 7, Look.Pick); else if (over && Enabled) Look.Fill(g, ClientRectangle, 7, Look.Track);
        Color c = Checked ? Look.OnPick : Faint || !Enabled ? Look.Dim : Look.Text; Look.Write(g, Text, new Rectangle(0, Look.Px(6), Width, Look.Px(19)), 14, true, c, Look.Middle); Look.Write(g, Sub, new Rectangle(0, Look.Px(25), Width, Look.Px(16)), 12, false, c, Look.Middle);
        if (Focused && ShowFocusCues) Look.Frame(g, ClientRectangle, 7, Checked ? Look.Dim : Look.Text, Look.Px(2));
    }
}

// Two lines of text (or one) with an on/off switch
class Switch : CheckBox {
    public string Sub = ""; public bool SwitchLeft;
    public Switch() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Back); int w = Look.Px(36), h = Look.Px(20), k = Look.Px(14), m = Look.Px(3), x = SwitchLeft ? 0 : Width - w - 1, y = (Height - h) / 2, tx = SwitchLeft ? w + Look.Px(10) : 0; bool on = Checked && Enabled;
        Look.Fill(g, new RectangleF(x, y, w, h), 10, on ? Look.Text : Look.Track); Look.Fill(g, new RectangleF(on ? x + w - m - k : x + m, y + m, k, k), 7, on ? Look.Back : Look.Dim);
        int tw = (SwitchLeft ? Width : x - Look.Px(12)) - tx; Color c = Enabled ? Look.Text : Look.Dim;
        if (Sub == "") Look.Write(g, Text, new Rectangle(tx, 0, tw, Height), 13, false, c, Look.Left);
        else { int top = Height / 2 - Look.Px(19); Look.Write(g, Text, new Rectangle(tx, top, tw, Look.Px(20)), 14, false, c, Look.Left); Look.Write(g, Sub, new Rectangle(tx, top + Look.Px(21), tw, Look.Px(17)), 12, false, Look.Dim, Look.Left); }
        if (Focused && ShowFocusCues) Look.Focus(g, this);
    }
}

// Reading and limit in one bar: the colored part is what is used now, the handle is the most that may be used.
// Scale is the full length; the handle moves from Min to Max. Locked shows a thin mark instead of the handle, Mark below 0 shows nothing
class Gate : Control {
    public int Min, Max; readonly double scale; int val; bool drag; double fill = -1, mark = -1; bool locked = true; Color color; public string Unit = "W"; public event EventHandler Moved, Committed;
    public Gate(double full, int min, int max, int v) { scale = full; Min = min; Max = max; val = v; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); TabStop = false; AccessibleRole = AccessibleRole.Slider; }
    public int Value { get { return val; } set { int v = Math.Max(Min, Math.Min(Max, value)); if (v == val) return; val = v; Invalidate(); AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1); } }
    public bool Dragging { get { return drag; } }
    public bool Locked { get { return locked; } set { locked = value; TabStop = !value; Cursor = value ? Cursors.Default : Cursors.SizeWE; if (value) drag = false; Invalidate(); } }
    public void Show(double used, Color c, double limit) { if (used == fill && c == color && limit == mark) return; fill = used; color = c; mark = limit; Invalidate(); }
    // The bar keeps half a handle free on both sides
    float Edge { get { return Look.Px(4); } }
    float X(double v) { return Edge + (float)(Math.Max(0, Math.Min(1, v / scale)) * (Width - 2 * Edge)); }
    void At(int x) { int v = Math.Max(Min, Math.Min(Max, (int)Math.Round((x - Edge) / Math.Max(1, Width - 2 * Edge) * scale))); if (v == val) return; Value = v; if (Moved != null) Moved(this, EventArgs.Empty); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (locked || e.Button != MouseButtons.Left) return; Focus(); drag = true; At(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (drag) At(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (drag) { drag = false; Commit(); } }
    void Commit() { if (Committed != null) Committed(this, EventArgs.Empty); }
    static int Way(Keys k) { return k == Keys.Left || k == Keys.Down ? -1 : k == Keys.Right || k == Keys.Up ? 1 : 0; }
    protected override bool IsInputKey(Keys k) { return Way(k) != 0 || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (!locked && Way(e.KeyCode) != 0) { Value = val + Way(e.KeyCode); if (Moved != null) Moved(this, EventArgs.Empty); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (!locked && Way(e.KeyCode) != 0) Commit(); base.OnKeyUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); } protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Back); float h = Look.Px(8), y = (Height - h) / 2f, end = X(scale);
        Look.Fill(g, new RectangleF(Edge, y, end - Edge, h), 4, Look.Track); if (fill > 0) Look.Fill(g, new RectangleF(Edge, y, Math.Max(h, X(fill) - Edge), h), 4, color);
        if (locked) { if (mark >= 0) using (SolidBrush b = new SolidBrush(Look.Dim)) { g.SmoothingMode = SmoothingMode.None; g.FillRectangle(b, X(mark) - Look.Px(1), (Height - Look.Px(18)) / 2, Look.Px(2), Look.Px(18)); } return; }
        float w = Look.Px(8), t = Look.Px(24), x = X(val) - w / 2, top = (Height - t) / 2f, gap = Look.Px(3); using (SolidBrush b = new SolidBrush(Look.Back)) { g.SmoothingMode = SmoothingMode.None; g.FillRectangle(b, x - gap, y - 1, w + 2 * gap, h + 2); }
        Look.Fill(g, new RectangleF(x, top, w, t), 4, Look.Text); if (Focused && ShowFocusCues) Look.Focus(g, this);
    }
    protected override AccessibleObject CreateAccessibilityInstance() { return new Reader(this); }
    class Reader : ControlAccessibleObject { readonly Gate o; public Reader(Gate g) : base(g) { o = g; } public override string Value { get { return o.locked ? "" : o.val + " " + o.Unit; } set { } } }
}

// The last five minutes, either watts or degrees. The mouse shows the values at any point
class Chart : Control {
    const int N = 300; readonly Queue<float[]> q = new Queue<float[]>(); bool heat; int at = -1; readonly PushButton flip = new PushButton();
    public Chart() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; AccessibleName = "Last five minutes";
        flip.Text = "Show °C"; flip.Click += delegate { Heat = !heat; }; Controls.Add(flip);
    }
    public bool Heat { get { return heat; } set { heat = value; flip.Text = heat ? "Show watts" : "Show °C"; Invalidate(); } }
    protected override void OnResize(EventArgs e) { base.OnResize(e); flip.SetBounds(Width - Look.Px(80), 0, Look.Px(80), Look.Px(26)); }
    public void Clear() { q.Clear(); }
    // CPU W, GPU W, CPU, GPU and GPU memory temperature; below 0 = not known
    public void Add(double cpuW, double gpuW, double cpuT, double gpuT, double mem) { q.Enqueue(new float[] { (float)cpuW, (float)gpuW, (float)cpuT, (float)gpuT, (float)mem }); while (q.Count > N) q.Dequeue(); Invalidate(); }
    int L { get { return Look.Px(26); } } float Step { get { return (float)(Width - 1 - L) / (N - 1); } }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = q.Count - 1 - (int)Math.Round((Width - 1 - e.X) / Step); i = e.X < L || e.Y < Look.Px(28) || i < 0 || i >= q.Count ? -1 : i; if (i != at) { at = i; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); at = -1; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Back); float[][] a = q.ToArray(); int top = Look.Px(38), bot = Height - Look.Px(6), row = Look.Px(26); int lo = heat ? 30 : 0, hi = heat ? 100 : 80; bool look = at >= 0 && at < a.Length;
        using (Pen p = new Pen(Look.Line)) foreach (int v in new int[] { lo, hi }) { int y = v == lo ? bot : top; g.DrawLine(p, L, y, Width, y); Look.Write(g, v.ToString(), new Rectangle(0, y - Look.Px(8), L - Look.Px(6), Look.Px(16)), 11, false, Look.Dim, Look.Right); }
        int[] k = heat ? new int[] { 2, 3, 4 } : new int[] { 0, 1 }; string[] names = { "CPU", "GPU", "Mem" }; Color[] colors = { Look.Cpu, Look.Gpu, Look.Dim }; int x = 0;
        for (int i = k.Length - 1; i >= 0; i--) using (Pen p = Line(colors[i], i == 2)) {
            List<PointF> run = new List<PointF>(); g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int j = 0; j <= a.Length; j++) { if (j < a.Length && a[j][k[i]] >= 0) run.Add(new PointF(Width - 1 - (a.Length - 1 - j) * Step, bot - (bot - top) * (Math.Max(lo, Math.Min(hi, a[j][k[i]])) - lo) / (hi - lo))); else { if (run.Count > 1) g.DrawLines(p, run.ToArray()); run.Clear(); } }
        }
        for (int i = 0; i < k.Length; i++) {
            using (Pen p = Line(colors[i], i == 2)) g.DrawLine(p, x, row / 2, x + Look.Px(14), row / 2); string t = names[i] + (look && a[at][k[i]] >= 0 ? " " + a[at][k[i]].ToString("0") + (heat ? " °C" : " W") : "");
            int w = Look.Wide(t, 12, false); Look.Write(g, t, new Rectangle(x + Look.Px(19), 0, w + 2, row), 12, false, Look.Text, Look.Left); x += w + Look.Px(29);
        }
        int ago = look ? a.Length - 1 - at : 0; string when = look ? ago == 0 ? "Now" : ago / 60 + ":" + (ago % 60).ToString("00") + " ago" : (heat ? "°C" : "Watts") + ", last 5 min";
        Look.Write(g, when, new Rectangle(x, 0, Width - Look.Px(90) - x, row), 12, false, Look.Dim, Look.Right);
        if (look) { g.SmoothingMode = SmoothingMode.None; float cx = Width - 1 - ago * Step; using (Pen p = new Pen(Look.Text)) g.DrawLine(p, cx, top - Look.Px(4), cx, bot); }
    }
    static Pen Line(Color c, bool dashed) { Pen p = new Pen(c, 2 * Look.S); p.LineJoin = LineJoin.Round; if (dashed) p.DashPattern = new float[] { 1.5f, 1.5f }; return p; }
}
}
