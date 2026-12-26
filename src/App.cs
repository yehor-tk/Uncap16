// Window, tray icon and settings.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Principal; using System.Threading; using System.Windows.Forms;
[assembly: AssemblyTitle("A16 Control")] [assembly: AssemblyVersion("1.2.0.0")]

namespace A16 {
static class Look {
    public static readonly Color Back = Color.FromArgb(24, 25, 28), Card = Color.FromArgb(36, 38, 43), Line = Color.FromArgb(62, 65, 73), Text = Color.FromArgb(236, 237, 240), Dim = Color.FromArgb(158, 163, 174), Accent = Color.FromArgb(255, 138, 48), Blue = Color.FromArgb(92, 170, 255), Red = Color.FromArgb(255, 96, 88);
    public static float S = 1; public static int Px(double v) { return (int)Math.Round(v * S); }
    // Orange where the app starts to lower the CPU limit in Full power, red where it gives control back to the laptop
    public static Color Tone(double v, double warm, double stop, Color normal) { return v >= stop ? Red : v >= warm ? Accent : normal; }
    public static Font Font(float pt, bool bold) { return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt); }
}
class Slider : Control {
    public int Min, Max; int val; bool drag; public event EventHandler Moved, Committed;
    public Slider(int min, int max, int v) { Min = min; Max = max; val = v; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; }
    public int Value { get { return val; } set { val = Math.Max(Min, Math.Min(Max, value)); Invalidate(); } }
    int R { get { return Look.Px(8); } }
    void At(int x) { int v = Min + (int)Math.Round((double)(x - R) / Math.Max(1, Width - 2 * R) * (Max - Min)); v = Math.Max(Min, Math.Min(Max, v)); if (v == val) return; Value = v; if (Moved != null) Moved(this, EventArgs.Empty); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) { drag = true; At(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { if (drag) At(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { if (drag) { drag = false; Commit(); } }
    void Commit() { if (Committed != null) Committed(this, EventArgs.Empty); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { int d = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0; if (d != 0) { Value = val + d; if (Moved != null) Moved(this, EventArgs.Empty); } base.OnKeyDown(e); }
    protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right) Commit(); base.OnKeyUp(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); } protected override void OnLostFocus(EventArgs e) { Invalidate(); } protected override void OnEnabledChanged(EventArgs e) { Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor); int y = Height / 2, r = R; int x = r + (int)((double)(val - Min) / (Max - Min) * (Width - 2 * r)); Color c = Enabled ? Look.Accent : Look.Line;
        using (Pen p = new Pen(Look.Line, Look.Px(4))) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, r, y, Width - r, y); } using (Pen p = new Pen(c, Look.Px(4))) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, r, y, Math.Max(r + 1, x), y); }
        using (SolidBrush b = new SolidBrush(Enabled ? Look.Text : Look.Dim)) g.FillEllipse(b, x - r + 1, y - r + 1, 2 * r - 2, 2 * r - 2); if (Focused) using (Pen p = new Pen(Look.Accent, Look.Px(2))) g.DrawEllipse(p, x - r + 1, y - r + 1, 2 * r - 3, 2 * r - 3);
    }
}
class Tile : Control {
    public string Head = "", Big = "--", Small = ""; public Color Tone = Look.Text;
    public Tile() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); SetStyle(ControlStyles.Selectable, false); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Card); int m = Look.Px(10); TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        using (Font a = Look.Font(8.5f, false)) using (Font b = Look.Font(17f, true)) { TextRenderer.DrawText(g, Head, a, new Rectangle(m, Look.Px(7), Width - m, Look.Px(18)), Look.Dim, f); TextRenderer.DrawText(g, Big, b, new Rectangle(m - 2, Look.Px(23), Width - m, Look.Px(34)), Tone, f); TextRenderer.DrawText(g, Small, a, new Rectangle(m, Look.Px(57), Width - m - 2, Look.Px(18)), Look.Dim, f); }
    }
}
class Chart : Control {
    const int N = 300; readonly Queue<float[]> q = new Queue<float[]>();
    public Chart() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); SetStyle(ControlStyles.Selectable, false); }
    public void Add(double cpu, double gpu, double mem) { q.Enqueue(new float[] { (float)cpu, (float)gpu, (float)mem }); while (q.Count > N) q.Dequeue(); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.Clear(Look.Card); int top = Look.Px(26), bot = Height - Look.Px(8), left = Look.Px(34), right = Width - Look.Px(10); float[][] a = q.ToArray(); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (Font f = Look.Font(8f, false)) using (Pen p = new Pen(Look.Line)) {
            foreach (int v in new int[] { 0, 40, 80 }) { int y = bot - (bot - top) * v / 90; g.DrawLine(p, left, y, right, y); TextRenderer.DrawText(g, v.ToString(), f, new Rectangle(0, y - Look.Px(8), left - Look.Px(5), Look.Px(16)), Look.Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
            Color[] c = { Look.Blue, Look.Accent, Look.Dim }; string[] n = { "CPU W", "GPU W", "GPU memory °C" }; int x = left;
            for (int k = 0; k < 3; k++) { using (Pen l = new Pen(c[k], Look.Px(3))) g.DrawLine(l, x, Look.Px(14), x + Look.Px(12), Look.Px(14)); TextRenderer.DrawText(g, n[k], f, new Point(x + Look.Px(16), Look.Px(6)), Look.Dim, TextFormatFlags.NoPadding); x += Look.Px(k == 2 ? 100 : 68); }
            TextRenderer.DrawText(g, "last 5 min", f, new Rectangle(right - Look.Px(80), Look.Px(6), Look.Px(80), Look.Px(16)), Look.Dim, TextFormatFlags.Right | TextFormatFlags.NoPadding);
            if (a.Length > 1) for (int k = 2; k >= 0; k--) { List<PointF> pt = new List<PointF>(); for (int i = 0; i < a.Length; i++) if (a[i][k] >= 0) pt.Add(new PointF(right - (a.Length - 1 - i) * (float)(right - left) / (N - 1), bot - (bot - top) * Math.Min(90, a[i][k]) / 90)); if (pt.Count > 1) using (Pen l = new Pen(c[k], Look.Px(2))) { l.LineJoin = LineJoin.Round; g.DrawLines(l, pt.ToArray()); } }
        }
    }
}
class Settings {
    readonly string file; readonly Dictionary<string, string> d = new Dictionary<string, string>();
    public Settings(string f) { file = f; try { foreach (string l in File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } } catch { } }
    public string Get(string k, string v) { string r; return d.TryGetValue(k, out r) ? r : v; }
    public int Int(string k, int v, int min, int max) { int r; return int.TryParse(Get(k, ""), out r) && r >= min && r <= max ? r : v; }
    public bool Set(string k, object v) { d[k] = Convert.ToString(v); try { List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in d) l.Add(p.Key + "=" + p.Value); File.WriteAllLines(file, l.ToArray()); return true; } catch { return false; } }
}
class Main : Form {
    const int GpuFull = 70; const string Full = "Full power";
    readonly Engine eng; readonly Settings set; readonly string dir; readonly Profile[] presets = Profile.Presets(); readonly List<Button> modes = new List<Button>(); Profile mode = Profile.Idle(); bool exiting, told, batteryBusy, onAc = true, once, onceAc, slowed; int ticks, acRow;
    Tile tCpu, tGpu, tMem, tFan; Chart chart; Slider sCpu, sGpu, sBoost, sChg; Label lCpu, lGpu, lBoost, lChg, lState, lHint, lMsg, lBat; CheckBox cChg, cAuto, cOver, c60; Button bOnce; NotifyIcon tray; System.Windows.Forms.Timer timer; ToolTip tips = new ToolTip(); Overlay over; Toast toast;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w, int id, uint mod, uint key);
    int P(double v) { return Look.Px(v); }
    T Put<T>(T c, double x, double y, double w, double h) where T : Control { c.SetBounds(P(x), P(y), P(w), P(h)); Controls.Add(c); return c; }
    Label Lab(string t, double x, double y, double w, float pt, Color c, ContentAlignment a) { Label l = new Label(); l.Text = t; l.Font = Look.Font(pt, false); l.ForeColor = c; l.TextAlign = a; l.AutoEllipsis = true; l.UseMnemonic = false; return Put(l, x, y, w, 22); }
    Button But(string t, double x, double y, double w, double h) { Button b = new Button(); b.Text = t; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Look.Line; b.FlatAppearance.BorderSize = 1; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(50, 53, 60); b.BackColor = Look.Card; b.ForeColor = Look.Text; b.Font = Look.Font(9.5f, false); b.Cursor = Cursors.Hand; return Put(b, x, y, w, h); }
    CheckBox Chk(string t, double x, double y, double w) { CheckBox c = new CheckBox(); c.Text = t; c.Font = Look.Font(9.5f, false); c.ForeColor = Look.Text; c.Cursor = Cursors.Hand; return Put(c, x, y, w, 24); }

    public Main(Engine e, string folder) {
        eng = e; dir = folder; set = new Settings(Path.Combine(dir, "settings.ini")); Text = "A16 Control"; BackColor = Look.Back; ForeColor = Look.Text; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; Icon = MakeIcon();
        double m = 16, w = 508, half = 250; ClientSize = new Size(P(w + 2 * m), P(690));
        tCpu = Put(new Tile(), m, 14, 121, 82); tGpu = Put(new Tile(), m + 129, 14, 121, 82); tMem = Put(new Tile(), m + 258, 14, 121, 82); tFan = Put(new Tile(), m + 387, 14, 121, 82); tCpu.Head = "CPU"; tGpu.Head = "GPU"; tMem.Head = "GPU memory"; tFan.Head = "Fans, rpm";
        chart = Put(new Chart(), m, 104, w, 128);
        Lab("Mode", m, 242, 80, 10.5f, Look.Text, ContentAlignment.MiddleLeft); lState = Lab("", m + 60, 242, w - 60, 9f, Look.Dim, ContentAlignment.MiddleRight);
        for (int i = 0; i < 6; i++) { Profile q = presets[i]; Button b = But(q.Name, m + (i % 3) * 172, 268 + (i / 3) * 42, 164, 36); b.Click += delegate { Choose(q.Full ? Mine() : q); }; modes.Add(b); tips.SetToolTip(b, q.Help); }
        // 25 to 55 W: more overheats the CPU within seconds while the GPU is loaded too, and then the laptop takes over again
        sCpu = Row("CPU limit", 362, 25, 55, out lCpu); sGpu = Row("GPU power", 392, 30, GpuFull, out lGpu); sBoost = Row("GPU clock", 422, 0, 200, out lBoost);
        tips.SetToolTip(sCpu, "The most the CPU may use, 25 to 55 W"); tips.SetToolTip(sGpu, "The most the GPU may use. All the way up is everything it can take, about 70 W"); tips.SetToolTip(sBoost, "Raises the GPU clock at the same power, for a few more frames. Go up in steps of 25 to 50;\nif a game crashes or shows flicker, go back down. Only in Full power, gone after a restart");
        foreach (Slider s in new Slider[] { sCpu, sGpu, sBoost }) { s.Moved += delegate { Texts(); }; s.Committed += delegate { set.Set("fullCpu", sCpu.Value); set.Set("fullGpu", sGpu.Value); set.Set("fullClock", sBoost.Value); if (mode.Full) { mode = Mine(); eng.Adjust(mode); } }; }
        lHint = Lab("", m, 448, w, 9f, Look.Dim, ContentAlignment.MiddleLeft);
        Lab("Battery", m, 482, 80, 10.5f, Look.Text, ContentAlignment.MiddleLeft); lBat = Lab("reading...", m + 80, 482, w - 80, 9f, Look.Dim, ContentAlignment.MiddleRight);
        cChg = Chk("Stop charging at", m, 510, 132); sChg = Put(new Slider(60, 100, 80), m + 134, 510, 196, 24); lChg = Lab("", m + 330, 511, 46, 9.5f, Look.Text, ContentAlignment.MiddleRight); bOnce = But("100 % once", m + 390, 507, 118, 30); sChg.Moved += delegate { Texts(); }; sChg.Committed += delegate { if (cChg.Checked) Charge(); }; cChg.Click += delegate { Charge(); };
        bOnce.Click += delegate { Once(!once); }; tips.SetToolTip(bOnce, "Charges to 100 % this one time, for a trip. The limit comes back by itself when the battery is full or you unplug");
        cOver = Chk("Overlay in full-screen games", m, 546, half); cOver.Checked = set.Get("overlay", "") == "True"; cOver.Click += delegate { ShowOverlay(cOver.Checked, false); }; tips.SetToolTip(cOver, "FPS, power and temperatures in the top left corner while a full-screen or borderless game is in front.\nThe game itself is not touched; Windows reports the frames");
        c60 = Chk("Laptop screen at 60 Hz on battery", m + half, 546, w - half); c60.Checked = set.Get("hz60", "") == "True"; c60.Click += delegate { set.Set("hz60", c60.Checked); Refresh60(); }; tips.SetToolTip(c60, "Saves battery. Goes back to your normal refresh rate as soon as you plug in");
        cAuto = Chk("Start with Windows, in the tray", m, 574, half); cAuto.Checked = Autostart.On; tips.SetToolTip(cAuto, "Keeps a copy in " + Autostart.Folder + " and turns your last mode on at sign-in");
        cAuto.Click += delegate { try { Autostart.Set(cAuto.Checked); lMsg.Text = cAuto.Checked ? "Starts with Windows" : "Does not start with Windows"; } catch (Exception x) { lMsg.Text = x.Message; } cAuto.Checked = Autostart.On; };
        Lab("Ctrl+Shift+Alt and F5: next mode, O: overlay, F12: this window", m, 600, w, 8.5f, Look.Dim, ContentAlignment.MiddleLeft);
        lMsg = Lab("", m, 620, w, 9f, Look.Dim, ContentAlignment.MiddleLeft);
        Button bl = But("Logs", m, 646, 90, 32), bx = But("Exit", m + w - 90, 646, 90, 32); bl.Click += delegate { string l = Path.Combine(dir, "logs"); Directory.CreateDirectory(l); System.Diagnostics.Process.Start("explorer.exe", "\"" + l + "\""); }; bx.Click += delegate { Quit(); };
        Lab("Closing hides this in the tray. Exit restores everything.", m + 98, 651, w - 196, 8.5f, Look.Dim, ContentAlignment.MiddleCenter);
        sChg.Value = set.Int("charge", 80, 60, 100); cChg.Checked = set.Get("chargeOn", "") == "True"; Mark(mode);
        tray = new NotifyIcon(); tray.Icon = Icon; tray.Text = "A16 Control"; ContextMenuStrip menu = new ContextMenuStrip(); menu.Items.Add("Open", null, delegate { Reveal(); }); menu.Items.Add(new ToolStripSeparator());
        foreach (Profile p in presets) { Profile q = p; menu.Items.Add(p.Name, null, delegate { Choose(q.Full ? Mine() : q); }); } menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Exit", null, delegate { Quit(); });
        menu.Opening += delegate { foreach (ToolStripItem i in menu.Items) { ToolStripMenuItem x = i as ToolStripMenuItem; if (x != null) x.Checked = x.Text == mode.Name; } }; tray.ContextMenuStrip = menu; tray.MouseClick += delegate(object o, MouseEventArgs a) { if (a.Button == MouseButtons.Left) { if (Visible) Hide(); else Reveal(); } };
        eng.Message += delegate(string s) { Ui(delegate { lMsg.Text = DateTime.Now.ToString("HH:mm") + "  " + s; }); };
        timer = new System.Windows.Forms.Timer(); timer.Interval = 1000; timer.Tick += delegate { Tick(); }; timer.Start();
    }
    Slider Row(string t, double y, int min, int max, out Label v) { Lab(t, 16, y, 90, 9.5f, Look.Text, ContentAlignment.MiddleLeft); Slider s = Put(new Slider(min, max, min), 106, y, 310, 24); s.AccessibleName = t; v = Lab("", 420, y, 104, 9.5f, Look.Text, ContentAlignment.MiddleRight); return s; }
    void Ui(MethodInvoker a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
    // Full power with the values the sliders had last time
    Profile Mine() { int g = set.Int("fullGpu", GpuFull, 30, GpuFull); return Profile.FullPower(set.Int("fullCpu", 45, 25, 55), g >= GpuFull ? 0 : g, set.Int("fullClock", 0, 0, 200)); }
    Profile Named(string n) { foreach (Profile p in presets) if (p.Name == n) return p.Full ? Mine() : p; return null; }
    // The mode for this power source: the last one chosen on it. Versions before 1.2 had one "mode" with other names
    Profile Remembered(bool ac) {
        Profile p = Named(set.Get(ac ? "modeAc" : "modeDc", "")); if (p != null && (ac || !p.Full)) return p;
        if (!ac) { p = Remembered(true); return p.Full ? Named("Balanced") : p; }
        string old = set.Get("mode", ""); bool open = old == Full || old == "Custom" && set.Get("unlock", "") == "True"; return Named(open ? Full : old == "Quiet" ? "Power Saving" : old == "Balanced" ? "Balanced" : "Game");
    }
    public void Begin() {
        tray.Visible = true; bool c = eng.CanControl; onAc = Firmware.OnMains(); foreach (Control k in new Control[] { cChg, sChg, bOnce, cAuto, cOver, c60 }) k.Enabled = c; foreach (Button b in modes) b.Enabled = c;
        if (!c) { lMsg.Text = "Sensors only: " + eng.Why; return; }
        // Charging: keep what the laptop already uses unless a limit was set here
        if (set.Get("chargeOn", "") == "") { bool on = Firmware.ChargePolicy() == 4; long l = Firmware.ChargeLimit(); cChg.Checked = on; if (l >= 60 && l <= 100) sChg.Value = (int)l; } else if (cChg.Checked) eng.SetCharge(true, sChg.Value);
        toast = new Toast(); int keys = 0; if (RegisterHotKey(Handle, 1, 0x4007, 0x74)) keys++; if (RegisterHotKey(Handle, 2, 0x4007, 0x4F)) keys++; if (RegisterHotKey(Handle, 3, 0x4007, 0x7B)) keys++; if (keys < 3) lMsg.Text = "Another program already uses one of the keyboard shortcuts";
        Choose(Remembered(onAc)); Refresh60(); if (cOver.Checked) ShowOverlay(true, false);
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x312) switch (m.WParam.ToInt32()) {
            case 1: int i = Array.FindIndex(presets, delegate(Profile p) { return p.Name == mode.Name; }); Profile n = presets[(i + 1) % presets.Length]; if (n.Full && !onAc) n = presets[0]; Choose(n.Full ? Mine() : n); toast.Say(mode.Name, Short(mode)); break;
            case 2: cOver.Checked = !cOver.Checked; ShowOverlay(cOver.Checked, true); break;
            case 3: if (Visible && WindowState != FormWindowState.Minimized) Hide(); else Reveal(); break;
        }
        base.WndProc(ref m);
    }
    string Short(Profile p) { return p.Full ? "25 W rule off, full fans" : Profile.Levels[p.Level(onAc)] + " level, " + (onAc ? "plugged in" : "on battery"); }
    void Mark(Profile p) {
        mode = p; foreach (Button b in modes) { bool on = b.Text == p.Name; b.BackColor = on ? Look.Accent : Look.Card; b.ForeColor = on ? Color.Black : Look.Text; b.FlatAppearance.MouseOverBackColor = on ? Look.Accent : Color.FromArgb(50, 53, 60); }
        foreach (Slider s in new Slider[] { sCpu, sGpu, sBoost }) { s.Enabled = p.Full; s.Cursor = p.Full ? Cursors.Hand : Cursors.Default; }
        if (p.Full) { sCpu.Value = p.Cpu; sGpu.Value = p.Gpu > 0 ? p.Gpu : GpuFull; sBoost.Value = p.Boost; } else sBoost.Value = 0;
        lHint.Text = p.Full ? "Yours to set. The 25 W rule is off and the fans run at full speed" : "Locked: this mode sets them. Choose Full power to move them"; Texts();
    }
    void Choose(Profile p) {
        if (!eng.CanControl) return;
        if (p.Full && !onAc) { set.Set("modeAc", p.Name); lMsg.Text = "Full power needs the charger. It turns on when you plug in"; return; }
        set.Set(onAc ? "modeAc" : "modeDc", p.Name); Mark(p); eng.Apply(p);
    }
    // Plugged in or unplugged for two seconds: go to the mode last used there
    void Source() {
        bool ac = Firmware.OnMains(); if (ac == onAc) { acRow = 0; return; } if (++acRow < 2) return; acRow = 0; onAc = ac;
        Choose(Remembered(ac)); toast.Say(mode.Name, Short(mode)); Refresh60(); ticks = 0;
    }
    void Refresh60() {
        bool low = c60.Checked && !onAc; if (low == slowed) return; slowed = low;
        ThreadPool.QueueUserWorkItem(delegate { bool ok; try { ok = low ? Panel.To60() : Panel.Back(); } catch { ok = false; } if (!ok) Ui(delegate { lMsg.Text = low ? "The laptop screen stays at its refresh rate (off, or no 60 Hz)" : "The refresh rate was not put back. Change it in Windows display settings"; }); });
    }
    void ShowOverlay(bool on, bool key) {
        set.Set("overlay", on); if (on) { bool fps = Fps.Start(); if (over == null) over = new Overlay(); if (!fps) lMsg.Text = "The FPS counter did not start; the overlay shows power and temperatures"; } else { Fps.Stop(); if (over != null) over.Hide(); }
        if (key) toast.Say(on ? "Overlay on" : "Overlay off", on ? "Shows in full-screen games" : "");
    }
    void Once(bool on) {
        if (!eng.CanControl) return; if (on && !cChg.Checked) { lMsg.Text = "No charge limit is set, so it charges to 100 % anyway"; return; }
        once = on; onceAc = false; bool ok = eng.SetCharge(!on, sChg.Value); if (!ok) once = false; lMsg.Text = !ok ? "The laptop did not accept the charge limit" : on ? "Charging to 100 % this one time" : "Charging stops at " + sChg.Value + "% again"; ticks = 0; Texts();
    }
    void Charge() { if (!eng.CanControl) return; once = false; bool ok = eng.SetCharge(cChg.Checked, sChg.Value); lMsg.Text = ok ? (cChg.Checked ? "Charging stops at " + sChg.Value + "%" : "Charging to 100%") : "The laptop did not accept the charge limit"; if (ok) { set.Set("chargeOn", cChg.Checked); set.Set("charge", sChg.Value); } Texts(); }
    void Texts() {
        if (mode.Full) { lCpu.Text = sCpu.Value + " W"; lGpu.Text = sGpu.Value >= GpuFull ? "Full, 70 W" : sGpu.Value + " W"; lBoost.Text = "+" + sBoost.Value + " MHz"; }
        lCpu.ForeColor = lGpu.ForeColor = lBoost.ForeColor = mode.Full ? Look.Text : Look.Dim; lChg.Text = sChg.Value + "%"; bOnce.Text = once ? "Stop at " + sChg.Value + " %" : "100 % once";
    }
    // Locked sliders show what the laptop really allows: the CPU limit of the level, and the GPU limit the driver reports right now
    void Locked(Snapshot s) {
        if (mode.Full) return; lBoost.Text = "+0 MHz"; if (s.Level < 0) { lCpu.Text = lGpu.Text = "--"; return; }
        if (s.Mains) { sCpu.Value = Profile.CpuW[s.Level]; lCpu.Text = "up to " + Profile.CpuW[s.Level] + " W"; } else { sCpu.Value = sCpu.Min; lCpu.Text = "by laptop"; }
        sGpu.Value = (int)Math.Round(s.GpuLimit); lGpu.Text = s.GpuLimit > 0 ? "up to " + s.GpuLimit.ToString("0") + " W" : "by laptop";
    }
    static string N(double v, string f) { return v < 0 ? "--" : v.ToString(f); }
    void Tick() {
        Snapshot s = eng.Last; if (eng.CanControl) Source(); if (eng.GaveUp && mode.Ac >= 0) Mark(Profile.Idle()); Draw(s);
        if (over != null && cOver.Checked) { if (Fps.FullScreen()) { over.Update(s, mode.Name, Fps.Now()); if (!over.Visible) over.Show(); } else if (over.Visible) over.Hide(); }
        if (ticks++ % 15 == 0 && !batteryBusy) { batteryBusy = true; ThreadPool.QueueUserWorkItem(delegate { BatteryInfo b = Wmi.Battery(); Ui(delegate { batteryBusy = false; ShowBattery(b); }); }); }
    }
    void Draw(Snapshot s) {
        chart.Add(s.CpuW, s.GpuW, s.Mem); Locked(s);
        tCpu.Big = N(s.CpuT, "0") + " °C"; tCpu.Small = N(s.CpuW, "0") + " W · " + N(s.CpuGhz, "0.0") + " GHz"; tCpu.Tone = s.Cut ? Look.Red : Look.Tone(s.CpuT, Unlocker.CpuWarm, Unlocker.CpuStop, Look.Text); tGpu.Big = s.GpuT + " °C"; tGpu.Small = s.GpuW.ToString("0") + " W · " + s.GpuMhz + " MHz"; tGpu.Tone = Look.Tone(s.GpuT, Unlocker.GpuWarm, Unlocker.GpuStop, Look.Text);
        tMem.Big = N(s.Mem, "0") + " °C"; tMem.Tone = Look.Tone(s.Mem, Unlocker.MemWarm, Unlocker.MemStop, Look.Text); tMem.Small = s.Mem < 0 ? "not available" : s.Mem >= Unlocker.MemWarm ? "too warm" : s.Board > 0 ? "board " + s.Board + " °C" : "fine below " + Unlocker.MemWarm + " °C"; tFan.Big = N(Math.Max(s.Fan1, s.Fan2), "0"); tFan.Small = s.FansFull ? "full speed" : "automatic";
        foreach (Tile t in new Tile[] { tCpu, tGpu, tMem, tFan }) t.Invalidate();
        lState.ForeColor = s.Cut ? Look.Red : Look.Dim; lState.Text = s.Cut ? "CPU is cut to " + s.CpuW.ToString("0") + " W by the laptop" : s.Level < 0 ? "" : !mode.Full ? Short(mode) : s.Unlock == "open" ? "25 W rule off" + (s.CpuGoal < s.CpuWant ? ", CPU held at " + s.CpuGoal + " W for the heat" : "") : s.Unlock == "arming" ? "switching the 25 W rule off..." : s.Unlock == "" ? "the 25 W rule is still on" : "laptop's own protection is on (" + s.Unlock + ")";
        tray.Text = "A16 Control: " + mode.Name + "\nCPU " + N(s.CpuW, "0") + " W, GPU " + s.GpuW.ToString("0") + " W, " + s.GpuT + " °C";
    }
    void ShowBattery(BatteryInfo b) {
        lBat.Text = b.Percent < 0 ? "not available" : b.Percent + "%, " + (b.Charging ? "charging" : b.Ac ? "plugged in" : "on battery") + (Math.Abs(b.RateW) > 0.5 ? " " + Math.Abs(b.RateW).ToString("0") + " W" : "") + "   ·   Health " + N(b.Health, "0") + "% (" + b.FullWh.ToString("0") + " of " + b.DesignWh.ToString("0") + " Wh)   ·   " + b.Cycles + " cycles";
        if (once && b.Percent >= 0) { if (b.Percent >= 99 || onceAc && !b.Ac) Once(false); onceAc |= b.Ac; }
    }
    public void Reveal() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    public void Quit() { exiting = true; Close(); }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); if (!told) { told = true; tray.ShowBalloonTip(4000, "Still running", "A16 Control keeps your mode on. Use Exit to put everything back.", ToolTipIcon.Info); } return; }
        timer.Stop(); if (once) eng.SetCharge(true, sChg.Value); if (slowed) try { Panel.Back(); } catch { } Fps.Stop(); if (over != null) over.Hide();
        bool ok = eng.Close(); tray.Visible = false; if (!ok && e.CloseReason == CloseReason.UserClosing) MessageBox.Show("Some limits could not be removed. A restart clears them.", "A16 Control"); base.OnFormClosing(e);
    }
    static Icon MakeIcon() { using (Bitmap b = new Bitmap(32, 32)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (Pen p = new Pen(Look.Accent, 5)) g.DrawArc(p, 4, 5, 24, 24, 150, 240); using (Pen p = new Pen(Color.White, 4)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, 16, 18, 22, 10); } } return Icon.FromHandle(b.GetHicon()); } }
    // Pictures of the window with made-up numbers, for checking the layout: --shot file, --shot file full
    static void Picture(Control c, string file) { using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height)); b.Save(file); } }
    public void Shot(string file, bool full) {
        timer.Stop(); Random r = new Random(4); for (int i = 0; i < 280; i++) chart.Add((full ? 45 : i < 160 ? 52 : 25) + r.NextDouble() * 2, (full ? 68 : 62) + r.NextDouble() * 3, 62 + Math.Min(16, i / 9));
        Snapshot s = new Snapshot(); s.CpuW = full ? 45 : 25; s.CpuGhz = 3.4; s.CpuT = 80; s.GpuT = 81; s.GpuW = 69; s.GpuMhz = 2410; s.GpuLimit = 66; s.Mem = full ? 79 : 93; s.Board = 62; s.Fan1 = 6500; s.FansFull = full; s.Level = 2; s.Unlock = full ? "open" : ""; s.CpuWant = 45; s.CpuGoal = 45; s.Cut = !full;
        Mark(full ? Profile.FullPower(45, 0, 50) : presets[4]); Draw(s); lMsg.Text = DateTime.Now.ToString("HH:mm") + "  " + mode.Name + " mode on"; Application.DoEvents(); Picture(this, file);
        Overlay o = new Overlay(); o.Update(s, mode.Name, 87); Picture(o, file + ".overlay.png"); o.Dispose();
    }
}
static class Program {
    [STAThread] static int Main(string[] a) {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Look.S = g.DpiX / 96f;
        string dir = AppDomain.CurrentDomain.BaseDirectory, data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "A16 Control"); bool quiet = a.Length > 0 && a[0] == "--tray";
        if (a.Length > 1 && a[0] == "--autostart") { try { Autostart.Set(a[1] == "on"); return 0; } catch { return 1; } }
        if (a.Length > 1 && a[0] == "--watch") { try { return Undo.Watch(dir, a[1]); } catch { return 1; } }
        bool shot = a.Length > 1 && a[0] == "--shot"; Mutex one = null, old = null; EventWaitHandle show = null;
        if (!shot) {
            Directory.CreateDirectory(data); string oldSet = Path.Combine(dir, "settings.ini"), newSet = Path.Combine(data, "settings.ini"); try { if (File.Exists(oldSet) && !File.Exists(newSet)) File.Copy(oldSet, newSet); } catch { }
            bool mine; one = new Mutex(true, @"Global\A16Control", out mine); show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\A16ControlShow"); if (!mine) { show.Set(); return 0; }
            old = new Mutex(true, @"Global\GpuTempGuard", out mine); if (!mine) { MessageBox.Show("The old guard is still running. Close its window first, then start this again.", "A16 Control"); return 1; }
        }
        Engine eng = new Engine(dir, data); bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), model = Wmi.Model().Contains("GAMING A16 CVH");
        AppDomain.CurrentDomain.UnhandledException += delegate { eng.Close(); }; AppDomain.CurrentDomain.ProcessExit += delegate { eng.Close(); }; Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { eng.Close(); MessageBox.Show("A16 Control stopped and put everything back.\n\n" + e.Exception.Message, "A16 Control"); Application.Exit(); };
        Main f = new Main(eng, data); eng.Why = !model ? "this is not a GAMING A16 CVH" : "administrator rights are needed";
        try {
            // Right after sign-in the NVIDIA driver may need a moment
            for (int i = 0; ; i++) try { eng.Start(admin && model && !shot); break; } catch { if (!quiet || i >= 12) throw; Thread.Sleep(5000); }
        } catch (Exception e) { eng.Close(); MessageBox.Show(e.Message, "A16 Control"); return 1; }
        IntPtr made = f.Handle;
        if (shot) { f.Show(); DateTime end = DateTime.Now.AddSeconds(4); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(30); } f.Shot(a[1], a.Length > 2); eng.Close(); return 0; }
        f.Begin(); Microsoft.Win32.SystemEvents.PowerModeChanged += delegate(object o, Microsoft.Win32.PowerModeChangedEventArgs e) { if (e.Mode == Microsoft.Win32.PowerModes.Resume) eng.Reapply(); };
        Thread w = new Thread(delegate() { while (true) { show.WaitOne(); try { f.BeginInvoke((MethodInvoker)delegate { f.Reveal(); }); } catch { return; } } }); w.IsBackground = true; w.Start();
        // Lets the installer (admin rights) close the app the same way as Exit
        EventWaitHandle leave = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\A16ControlExit"); Thread x = new Thread(delegate() { leave.WaitOne(); try { f.BeginInvoke((MethodInvoker)delegate { f.Quit(); }); } catch { } }); x.IsBackground = true; x.Start();
        if (quiet) { ApplicationContext c = new ApplicationContext(); f.FormClosed += delegate { c.ExitThread(); }; Application.Run(c); } else Application.Run(f); eng.Close(); GC.KeepAlive(one); GC.KeepAlive(old); return 0;
    }
}
}
