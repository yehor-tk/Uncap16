// Window, tray icon and settings.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.Reflection; using System.Security.Principal; using System.Threading; using System.Windows.Forms;
[assembly: AssemblyTitle("A16 Control")] [assembly: AssemblyVersion("1.1.1.0")]

namespace A16 {
static class Look {
    public static readonly Color Back = Color.FromArgb(24, 25, 28), Card = Color.FromArgb(36, 38, 43), Line = Color.FromArgb(62, 65, 73), Text = Color.FromArgb(236, 237, 240), Dim = Color.FromArgb(158, 163, 174), Accent = Color.FromArgb(255, 138, 48), Blue = Color.FromArgb(92, 170, 255), Red = Color.FromArgb(255, 96, 88);
    public static float S = 1; public static int Px(double v) { return (int)Math.Round(v * S); }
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
    const int CpuOff = 71, GpuOff = 81, GpuMaxPos = 82;
    readonly Engine eng; readonly Settings set; readonly string dir; readonly Profile[] presets = Profile.Presets(); readonly List<Button> modes = new List<Button>(); string mode = "Normal"; bool exiting, told, batteryBusy; int ticks;
    Tile tCpu, tGpu, tMem, tFan; Chart chart; Slider sCpu, sGpu, sChg; Label lCpu, lGpu, lChg, lState, lMsg, lBat, lTune; CheckBox cGuard, cUnlock, cChg, cAuto; Button bTune; readonly Button[] fanB = new Button[3]; int fan; NotifyIcon tray; System.Windows.Forms.Timer timer; ToolTip tips = new ToolTip();
    int P(double v) { return Look.Px(v); }
    T Put<T>(T c, double x, double y, double w, double h) where T : Control { c.SetBounds(P(x), P(y), P(w), P(h)); Controls.Add(c); return c; }
    Label Lab(string t, double x, double y, double w, float pt, Color c, ContentAlignment a) { Label l = new Label(); l.Text = t; l.Font = Look.Font(pt, false); l.ForeColor = c; l.TextAlign = a; l.AutoEllipsis = true; l.UseMnemonic = false; return Put(l, x, y, w, 22); }
    Button But(string t, double x, double y, double w, double h) { Button b = new Button(); b.Text = t; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = Look.Line; b.FlatAppearance.BorderSize = 1; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(50, 53, 60); b.BackColor = Look.Card; b.ForeColor = Look.Text; b.Font = Look.Font(9.5f, false); b.Cursor = Cursors.Hand; return Put(b, x, y, w, h); }
    CheckBox Chk(string t, double x, double y, double w) { CheckBox c = new CheckBox(); c.Text = t; c.Font = Look.Font(9.5f, false); c.ForeColor = Look.Text; c.Cursor = Cursors.Hand; return Put(c, x, y, w, 24); }

    public Main(Engine e, string folder) {
        eng = e; dir = folder; set = new Settings(Path.Combine(dir, "settings.ini")); Text = "A16 Control"; BackColor = Look.Back; ForeColor = Look.Text; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; Icon = MakeIcon();
        double m = 16, w = 508; ClientSize = new Size(P(w + 2 * m), P(728));
        tCpu = Put(new Tile(), m, 14, 121, 82); tGpu = Put(new Tile(), m + 129, 14, 121, 82); tMem = Put(new Tile(), m + 258, 14, 121, 82); tFan = Put(new Tile(), m + 387, 14, 121, 82); tCpu.Head = "CPU"; tGpu.Head = "GPU"; tMem.Head = "GPU memory"; tFan.Head = "Fans, rpm";
        chart = Put(new Chart(), m, 104, w, 128);
        Lab("Mode", m, 242, 80, 10.5f, Look.Text, ContentAlignment.MiddleLeft); lState = Lab("", m + 90, 242, w - 90, 9f, Look.Dim, ContentAlignment.MiddleRight);
        string[] help = { "Everything as the laptop came: no limits, automatic fans", "CPU 25 W, GPU 25 W, automatic fans", "CPU 40 W, GPU up to 40 W, full fans, safeguard on", "CPU 25 W, the GPU gets as much as temperature allows, full fans", "CPU 45 W and GPU 70 W together, full fans. Switches off the laptop's own rule that cuts the CPU to 25 W, and watches the temperatures instead" };
        for (int i = 0; i < 6; i++) { string n = i < 5 ? presets[i].Name : "Custom"; Button b = But(n, m + (i % 3) * 172, 268 + (i / 3) * 42, 164, 36); int k = i; b.Click += delegate { if (k < 5) Choose(presets[k]); else Custom(); }; modes.Add(b); tips.SetToolTip(b, i < 5 ? help[i] : "Your own values from the sliders below"); }
        sCpu = Row("CPU limit", 362, 20, CpuOff, out lCpu); sGpu = Row("GPU power", 392, 22, GpuMaxPos, out lGpu); Lab("Fans", m, 425, 90, 9.5f, Look.Text, ContentAlignment.MiddleLeft);
        string[] fn = { "Automatic", "Full when hot", "Full" }, ft = { "The laptop's own fan control", "Full speed under load, automatic again after a cool minute", "Full speed all the time. This laptop has no speeds in between" };
        for (int i = 0; i < 3; i++) { int k = i; fanB[i] = But(fn[i], m + 90 + i * 141, 422, 136, 28); fanB[i].Click += delegate { fan = k; if (k != 2) cUnlock.Checked = false; Custom(); }; tips.SetToolTip(fanB[i], ft[i]); }
        foreach (Slider s in new Slider[] { sCpu, sGpu }) { s.Moved += delegate { Texts(); }; s.Committed += delegate { Custom(); }; }
        cGuard = Chk("Safeguard: ease the GPU before the CPU gets cut to 25 W", m, 454, w); cGuard.Click += delegate { if (cGuard.Checked) cUnlock.Checked = false; Custom(); };
        cUnlock = Chk("Switch off the laptop's 25 W rule (full fans, plugged in only)", m, 478, w); cUnlock.Click += delegate { if (cUnlock.Checked) { cGuard.Checked = false; fan = 2; } Custom(); };
        tips.SetToolTip(cUnlock, "The laptop cuts the CPU to 25 W when the GPU reaches 76 to 78 °C. With this on, A16 Control lowers the CPU limit gradually from 86 °C instead,\nand gives control back to the laptop if anything gets too hot");
        bTune = But("Auto-tune GPU", m, 510, 164, 36); bTune.Click += delegate { ToggleTune(); }; tips.SetToolTip(bTune, "Start this inside a game. It raises GPU power step by step at your CPU limit until the CPU gets cut, then settles just below"); lTune = Lab("Finds the best GPU power for your CPU limit while you play", m + 176, 517, w - 176, 9f, Look.Dim, ContentAlignment.MiddleLeft);
        Lab("Battery", m, 564, 80, 10.5f, Look.Text, ContentAlignment.MiddleLeft); lBat = Lab("reading...", m + 80, 564, w - 80, 9f, Look.Dim, ContentAlignment.MiddleRight);
        cChg = Chk("Stop charging at", m, 592, 140); sChg = Put(new Slider(60, 100, 80), m + 140, 592, 290, 24); lChg = Lab("", m + 438, 593, 70, 9.5f, Look.Text, ContentAlignment.MiddleRight); sChg.Moved += delegate { Texts(); }; sChg.Committed += delegate { if (cChg.Checked) Charge(); }; cChg.Click += delegate { Charge(); };
        cAuto = Chk("Start with Windows, in the tray", m, 624, w); cAuto.Checked = Autostart.On; tips.SetToolTip(cAuto, "Keeps a copy in " + Autostart.Folder + " and turns your last mode on at sign-in");
        cAuto.Click += delegate { try { Autostart.Set(cAuto.Checked); lMsg.Text = cAuto.Checked ? "Starts with Windows" : "Does not start with Windows"; } catch (Exception x) { lMsg.Text = x.Message; } cAuto.Checked = Autostart.On; };
        lMsg = Lab("", m, 654, w, 9f, Look.Dim, ContentAlignment.MiddleLeft);
        Button bl = But("Logs", m, 682, 90, 32), bx = But("Exit", m + w - 90, 682, 90, 32); bl.Click += delegate { string l = Path.Combine(dir, "logs"); Directory.CreateDirectory(l); System.Diagnostics.Process.Start("explorer.exe", "\"" + l + "\""); }; bx.Click += delegate { Quit(); };
        Lab("Closing hides this in the tray. Exit restores everything.", m + 98, 687, w - 196, 8.5f, Look.Dim, ContentAlignment.MiddleCenter);
        ClientSize = new Size(P(w + 2 * m), P(728));
        LoadCustom(); Show(presets[0]); sChg.Value = set.Int("charge", 80, 60, 100); cChg.Checked = set.Get("chargeOn", "") == "True"; Texts();
        tray = new NotifyIcon(); tray.Icon = Icon; tray.Text = "A16 Control"; ContextMenuStrip menu = new ContextMenuStrip(); menu.Items.Add("Open", null, delegate { Reveal(); }); menu.Items.Add(new ToolStripSeparator());
        foreach (Profile p in presets) { Profile q = p; menu.Items.Add(p.Name, null, delegate { Choose(q); }); } menu.Items.Add("Custom", null, delegate { LoadCustom(); Custom(); }); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Exit", null, delegate { Quit(); }); tray.ContextMenuStrip = menu; tray.MouseClick += delegate(object o, MouseEventArgs a) { if (a.Button == MouseButtons.Left) { if (Visible) Hide(); else Reveal(); } };
        eng.Message += delegate(string s) { Ui(delegate { lMsg.Text = DateTime.Now.ToString("HH:mm") + "  " + s; }); };
        eng.Tuned += delegate(int cpu, int gpu) { Ui(delegate { set.Set("tuned" + cpu, gpu); sCpu.Value = cpu; sGpu.Value = gpu; fan = 2; cGuard.Checked = true; cUnlock.Checked = false; Custom(); lMsg.Text = "Tuned: CPU " + cpu + " W + GPU " + gpu + " W, saved as Custom"; }); };
        timer = new System.Windows.Forms.Timer(); timer.Interval = 1000; timer.Tick += delegate { Tick(); }; timer.Start();
    }
    Slider Row(string t, double y, int min, int max, out Label v) { Lab(t, 16, y, 90, 9.5f, Look.Text, ContentAlignment.MiddleLeft); Slider s = Put(new Slider(min, max, max), 106, y, 320, 24); s.AccessibleName = t; v = Lab("", 430, y, 94, 9.5f, Look.Text, ContentAlignment.MiddleRight); return s; }
    void Ui(MethodInvoker a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
    public void Begin() {
        tray.Visible = true; bool c = eng.CanControl; foreach (Control k in new Control[] { sCpu, sGpu, fanB[0], fanB[1], fanB[2], cGuard, cUnlock, bTune, cChg, sChg, cAuto }) k.Enabled = c; foreach (Button b in modes) b.Enabled = c;
        if (!c) { lMsg.Text = "Sensors only: " + eng.Why; return; } if (!eng.CpuLimitReady) { sCpu.Enabled = false; }
        // Charging: keep what the laptop already uses unless a limit was set here
        if (set.Get("chargeOn", "") == "") { bool on = Firmware.ChargePolicy() == 4; long l = Firmware.ChargeLimit(); cChg.Checked = on; if (l >= 60 && l <= 100) sChg.Value = (int)l; } else if (cChg.Checked) eng.SetCharge(true, sChg.Value);
        Texts(); string last = set.Get("mode", "Normal"); if (last == "Custom") { LoadCustom(); Custom(); } else foreach (Profile p in presets) if (p.Name == last && last != "Normal") Choose(p);
    }
    void LoadCustom() { sCpu.Value = set.Int("cpu", 40, 20, CpuOff); sGpu.Value = set.Int("gpu", 36, 22, GpuMaxPos); fan = set.Int("fans", 2, 0, 2); cGuard.Checked = set.Get("guard", "True") == "True"; cUnlock.Checked = set.Get("unlock", "") == "True"; if (cUnlock.Checked) { cGuard.Checked = false; fan = 2; } }
    void Show(Profile p) { sCpu.Value = p.Cpu > 0 ? p.Cpu : CpuOff; sGpu.Value = p.Gpu > 0 ? p.Gpu : p.Gpu < 0 ? GpuMaxPos : GpuOff; fan = p.Fan; cGuard.Checked = p.Guard; cUnlock.Checked = p.Unlock; Mark(p.Name); Texts(); }
    void Mark(string n) { mode = n; foreach (Button b in modes) { bool on = b.Text == n; b.BackColor = on ? Look.Accent : Look.Card; b.ForeColor = on ? Color.Black : Look.Text; b.FlatAppearance.MouseOverBackColor = on ? Look.Accent : Color.FromArgb(50, 53, 60); } }
    void Choose(Profile p) { if (!eng.CanControl) return; Show(p); eng.Apply(p); set.Set("mode", p.Name); }
    void Custom() {
        if (!eng.CanControl) return; int g = sGpu.Value; Mark("Custom"); Texts();
        set.Set("cpu", sCpu.Value); set.Set("gpu", g); set.Set("fans", fan); set.Set("guard", cGuard.Checked); set.Set("unlock", cUnlock.Checked); set.Set("mode", "Custom");
        Profile p = new Profile("Custom", sCpu.Value >= CpuOff ? 0 : sCpu.Value, g == GpuMaxPos ? -1 : g == GpuOff ? 0 : g, fan, cGuard.Checked, true); eng.Apply(cUnlock.Checked ? p.Unlocked() : p);
    }
    void ToggleTune() {
        if (eng.Last.Tuning) { Custom(); return; }
        int cpu = sCpu.Value >= CpuOff ? 40 : sCpu.Value; if (cpu < 30) { lMsg.Text = "Auto-tune needs a CPU limit of 30 W or more. Below that a CPU cut cannot be seen"; return; }
        sCpu.Value = cpu; fan = 2; cUnlock.Checked = false; Mark("Custom"); Texts(); eng.Tune(cpu, 32, 60);
    }
    void Charge() { if (!eng.CanControl) return; bool ok = eng.SetCharge(cChg.Checked, sChg.Value); lMsg.Text = ok ? (cChg.Checked ? "Charging stops at " + sChg.Value + "%" : "Charging to 100%") : "The laptop did not accept the charge limit"; if (ok) { set.Set("chargeOn", cChg.Checked); set.Set("charge", sChg.Value); } }
    void Texts() { lCpu.Text = sCpu.Value >= CpuOff ? "No limit" : sCpu.Value + " W"; lGpu.Text = sGpu.Value == GpuOff ? "No limit" : sGpu.Value == GpuMaxPos ? "Max to 76 °C" : sGpu.Value + " W"; for (int i = 0; i < 3; i++) { fanB[i].BackColor = i == fan ? Color.FromArgb(72, 76, 86) : Look.Card; fanB[i].FlatAppearance.BorderColor = i == fan ? Look.Accent : Look.Line; } lChg.Text = sChg.Value + "%"; }
    static string N(double v, string f) { return v < 0 ? "--" : v.ToString(f); }
    void Tick() {
        Snapshot s = eng.Last; chart.Add(s.CpuW, s.GpuW, s.Mem);
        tCpu.Big = N(s.CpuT, "0") + " °C"; tCpu.Small = N(s.CpuW, "0") + " W · " + N(s.CpuGhz, "0.0") + " GHz"; tCpu.Tone = s.Cut ? Look.Red : Look.Text; tGpu.Big = s.GpuT + " °C"; tGpu.Small = s.GpuW.ToString("0") + " W · " + s.GpuMhz + " MHz";
        tMem.Big = N(s.Mem, "0") + " °C"; tMem.Tone = s.Mem >= 72 ? Look.Accent : Look.Text; tMem.Small = s.Board > 0 ? "board " + s.Board + " °C" : s.Mem < 0 ? "not available" : s.Mem >= 72 ? "CPU cut may come" : "eases from 72 °C"; tFan.Big = N(Math.Max(s.Fan1, s.Fan2), "0"); tFan.Small = s.FansFull ? "full speed" : "automatic";
        foreach (Tile t in new Tile[] { tCpu, tGpu, tMem, tFan }) t.Invalidate();
        lState.ForeColor = s.Cut ? Look.Red : Look.Dim; lState.Text = s.Cut ? "CPU is cut to 25 W" : s.Unlock == "open" ? "25 W rule off, CPU limit " + s.CpuGoal + " W" : s.Unlock == "arming" ? "switching the 25 W rule off..." : s.Unlock != "" ? "laptop's own protection is on (" + s.Unlock + ")" : s.Tuning ? "Auto-tune: GPU target " + s.Target + " W" : s.Guard != "" ? "GPU target " + s.Target + " W, eased " + s.Eases + "x, CPU cut " + s.Caps + "x" : s.Target > 0 ? "GPU target " + s.Target + " W" : mode;
        bTune.Text = s.Tuning ? "Stop auto-tune" : "Auto-tune GPU"; if (s.Tuning) lTune.Text = "Keep playing: " + s.Tune; else lTune.Text = "Finds the best GPU power for your CPU limit while you play";
        tray.Text = "A16 Control: " + mode + "\nCPU " + N(s.CpuW, "0") + " W, GPU " + s.GpuW.ToString("0") + " W, " + s.GpuT + " °C";
        if (ticks++ % 15 == 0 && !batteryBusy) { batteryBusy = true; ThreadPool.QueueUserWorkItem(delegate { BatteryInfo b = Wmi.Battery(); Ui(delegate { batteryBusy = false; ShowBattery(b); }); }); }
    }
    void ShowBattery(BatteryInfo b) { lBat.Text = b.Percent < 0 ? "not available" : b.Percent + "%, " + (b.Charging ? "charging" : b.Ac ? "plugged in" : "on battery") + (Math.Abs(b.RateW) > 0.5 ? " " + Math.Abs(b.RateW).ToString("0") + " W" : "") + "   ·   Health " + N(b.Health, "0") + "% (" + b.FullWh.ToString("0") + " of " + b.DesignWh.ToString("0") + " Wh)   ·   " + b.Cycles + " cycles"; }
    public void Reveal() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void Quit() { exiting = true; Close(); }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); if (!told) { told = true; tray.ShowBalloonTip(4000, "Still running", "A16 Control keeps your mode on. Use Exit to put everything back.", ToolTipIcon.Info); } return; }
        timer.Stop(); bool ok = eng.Close(); tray.Visible = false; if (!ok && e.CloseReason == CloseReason.UserClosing) MessageBox.Show("Some limits could not be removed. A restart clears them.", "A16 Control"); base.OnFormClosing(e);
    }
    static Icon MakeIcon() { using (Bitmap b = new Bitmap(32, 32)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (Pen p = new Pen(Look.Accent, 5)) g.DrawArc(p, 4, 5, 24, 24, 150, 240); using (Pen p = new Pen(Color.White, 4)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, 16, 18, 22, 10); } } return Icon.FromHandle(b.GetHicon()); } }
    public void Shot(string file) { using (Bitmap b = new Bitmap(ClientSize.Width, ClientSize.Height)) { Bitmap full = new Bitmap(Width, Height); DrawToBitmap(full, new Rectangle(0, 0, Width, Height)); full.Save(file); full.Dispose(); } }
    public void Demo() { Random r = new Random(4); for (int i = 0; i < 280; i++) chart.Add(39 + r.NextDouble() * 2, (i / 60 % 2 == 0 ? 38 : 31) + r.NextDouble() * 3, i < 80 ? 60 + i / 8 * 2 / 2 : 70 + (i / 50 % 2) * 2); Show(presets[2]); }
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
        if (shot) { f.Demo(); f.Show(); DateTime end = DateTime.Now.AddSeconds(6); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(30); } f.Shot(a[1]); eng.Close(); return 0; }
        f.Begin(); Microsoft.Win32.SystemEvents.PowerModeChanged += delegate(object o, Microsoft.Win32.PowerModeChangedEventArgs e) { if (e.Mode == Microsoft.Win32.PowerModes.Resume) eng.Reapply(); };
        Thread w = new Thread(delegate() { while (true) { show.WaitOne(); try { f.BeginInvoke((MethodInvoker)delegate { f.Reveal(); }); } catch { return; } } }); w.IsBackground = true; w.Start();
        if (quiet) { ApplicationContext c = new ApplicationContext(); f.FormClosed += delegate { c.ExitThread(); }; Application.Run(c); } else Application.Run(f); eng.Close(); GC.KeepAlive(one); GC.KeepAlive(old); return 0;
    }
}
}
