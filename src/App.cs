// The window with its settings page, and the start of the program.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Principal; using System.Threading; using System.Windows.Forms;
[assembly: AssemblyTitle("Uncap16")] [assembly: AssemblyVersion("1.6.2.0")]

namespace A16 {
class Settings {
    readonly string file; readonly Dictionary<string, string> d = new Dictionary<string, string>();
    public Settings(string f) { file = f; try { foreach (string l in File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } } catch { } }
    public string Get(string k, string v) { string r; return d.TryGetValue(k, out r) ? r : v; }
    public int Int(string k, int v, int min, int max) { int r; return int.TryParse(Get(k, ""), out r) && r >= min && r <= max ? r : v; }
    public bool Set(string k, object v) { d[k] = Convert.ToString(v); try { List<string> l = new List<string>(); foreach (KeyValuePair<string, string> p in d) l.Add(p.Key + "=" + p.Value); File.WriteAllLines(file, l.ToArray()); return true; } catch { return false; } }
}
// Up to 1.5.1 the app was called A16 Control. Its notes must not get lost: unlocked.txt and gpu-off.txt say what still has to be put back
static class OldName {
    public const string Lock = @"Global\A16Control", Folder = "A16 Control", Task = "A16 Control";
    public static void Adopt(string old, string data) {
        if (!Directory.Exists(old)) return; if (!Directory.Exists(data)) try { Directory.Move(old, data); return; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Directory.CreateDirectory(data); foreach (string f in new string[] { "unlocked.txt", "gpu-off.txt", "settings.ini" }) { string a = Path.Combine(old, f), b = Path.Combine(data, f); if (File.Exists(a) && !File.Exists(b)) File.Move(a, b); }
    }
}
// Asked once, before the app changes anything on a laptop. "No" leaves the sensors only, and the next start asks again
static class Risk {
    const string Text = "Uncap16 changes power limits, fan control and GPU settings, and switches off part of the laptop's own temperature protection while it is needed.\n\n" +
        "This can cause crashes, lost data, overheating or damaged hardware, and it may affect your warranty. Use it only if the cooling is clean and in good condition, and back up your data first.\n\n" +
        "You use it at your own risk. There is no warranty, and as far as the law allows, the author is not liable for any damage.\n\nDo you accept this? With No, the app only shows sensors.";
    public static bool Ask() { return MessageBox.Show(Text, "Uncap16", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }
    public static bool Accepted(string data, Func<bool> ask) {
        // After a crash the laptop's protection or GPU has to be put back first; the question can wait for the next start
        if (File.Exists(Path.Combine(data, "unlocked.txt")) || File.Exists(Path.Combine(data, "gpu-off.txt"))) return true;
        Settings s = new Settings(Path.Combine(data, "settings.ini")); if (s.Get("risk", "") == "accepted") return true; if (!ask()) return false; s.Set("risk", "accepted"); return true;
    }
}
class Main : Form {
    public const int W = 440, H = 604; const int GpuFull = 70, M = 16, In = W - 2 * M;
    readonly Engine eng; readonly Settings set; readonly string dir; readonly Profile[] presets = Profile.Presets(); Profile mode = Profile.Idle(); Snapshot last = new Snapshot(); BatteryInfo bat;
    bool shown; bool can, exiting, told, batteryBusy, gpuOff, onAc = true, once, onceAc, slowed; int ticks, acRow, boost, icon = -2;
    readonly Page home = new Page(), options = new Page(); readonly List<ModeButton> modes = new List<ModeButton>(); readonly Gate sCpu = new Gate(60, 25, 55, 45), sGpu = new Gate(75, 30, GpuFull, GpuFull), sChg = new Gate(100, 60, 100, 100); readonly Chart chart = new Chart();
    readonly Switch cOver = new Switch(), cAuto = new Switch(), c60 = new Switch(), cGpu = new Switch(); readonly List<ModeButton> gpus = new List<ModeButton>(); readonly PushButton bLess = new PushButton(), bMore = new PushButton(), bOnce = new PushButton(), bSet = new PushButton(), bBack = new PushButton(), bLogs = new PushButton(), bReport = new PushButton(), bExit = new PushButton();
    readonly NotifyIcon tray = new NotifyIcon(); readonly TrayMenu menu = new TrayMenu(); readonly List<ToolStripMenuItem> menuModes = new List<ToolStripMenuItem>(); Icon[] dials = new Icon[0]; readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer(); readonly ToolTip tips = new ToolTip(); Overlay over; Toast toast; readonly LaptopKey key = new LaptopKey();
    // can = the app may change things; picture mode only pretends, the engine keeps its own flag
    // note = shown for a few seconds in place of the state text, stuck = a problem, shown until a mode is chosen, why = the reason for the laptop's own protection
    string note = "", stuck = "", why = "", heard = ""; DateTime noteEnd;

    static int P(double v) { return Look.Px(v); }
    static Rectangle R(double x, double y, double w, double h) { return new Rectangle(P(x), P(y), P(w), P(h)); }
    static T Put<T>(Page p, T c, double x, double y, double w, double h) where T : Control { c.SetBounds(P(x), P(y), P(w), P(h)); p.Controls.Add(c); return c; }
    PushButton But(Page p, PushButton b, string t, double x, double y, double w, double h, string tip, Action click) { b.Text = t; b.Click += delegate { click(); }; if (tip != "") tips.SetToolTip(b, tip); return Put(p, b, x, y, w, h); }

    public Main(Engine e, string folder) {
        eng = e; dir = folder; set = new Settings(Path.Combine(dir, "settings.ini")); Look.Use(!Look.Light("AppsUseLightTheme")); Text = "Uncap16"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; KeyPreview = true;
        ClientSize = new Size(P(W), P(H)); foreach (Page p in new Page[] { home, options }) { p.SetBounds(0, 0, P(W), P(H)); p.Tips = tips; Controls.Add(p); } options.Visible = false; tips.AutoPopDelay = 15000;
        home.Draw = DrawHome; home.Tip = HomeTip; options.Draw = DrawOptions;
        for (int i = 0; i < 3; i++) { Profile q = presets[i]; ModeButton b = Put(home, new ModeButton(), M + 3 + i * 134.67, 7, 132.67, 48); b.Text = q.Name; b.Click += delegate { Choose(q.Full ? Mine() : q); }; tips.SetToolTip(b, q.Help + "\n\nFn + F7: next mode"); modes.Add(b); }
        // 25 to 55 W: more overheats the CPU within seconds while the GPU is loaded too, and then the laptop takes over again
        Put(home, sCpu, M - 4, 149, In + 8, 28).AccessibleName = "CPU limit"; Put(home, sGpu, M - 4, 237, In + 8, 28).AccessibleName = "GPU limit";
        But(home, bLess, "Lower the GPU clock", 282, 286, 32, 30, "", delegate { Clock((boost - 1) / 25 * 25); }).Glyph = "-"; But(home, bMore, "Raise the GPU clock", 392, 286, 32, 30, "", delegate { Clock(boost / 25 * 25 + 25); }).Glyph = "+";
        foreach (Control c in new Control[] { bLess, bMore }) tips.SetToolTip(c, "Raises the GPU clock at the same power, for a few more frames. If a game crashes or flickers, go back down.\nOnly in Full Power, gone after a restart");
        foreach (Gate s in new Gate[] { sCpu, sGpu }) { s.Moved += delegate { home.Invalidate(); }; s.Committed += delegate { Limits(); }; }
        Put(home, chart, M, 330, In, 122);
        Put(home, sChg, M - 4, 485, In + 8, 28).AccessibleName = "Stop charging at"; sChg.Unit = "%"; sChg.Moved += delegate { once = false; home.Invalidate(); Buttons(); }; sChg.Committed += delegate { Charge(); };
        But(home, bOnce, "100 % once", M + In - 96, 513, 96, 26, "Charges to 100 % this one time, for a trip. The limit comes back by itself when the battery is full or you unplug", delegate { Once(!once); });
        Put(home, cOver, M, 557, 170, 32).Text = "Overlay in games"; cOver.SwitchLeft = true; cOver.Checked = set.Get("overlay", "") == "True"; cOver.Click += delegate { ShowOverlay(cOver.Checked, false); };
        tips.SetToolTip(cOver, "FPS, power and temperatures in the top left corner while a full-screen or borderless game is in front.\nThe game itself is not touched; Windows reports the frames.\n\nFn + GiMATE: on or off");
        But(home, bSet, "Settings", M + In - 80, 557, 80, 32, "", delegate { Turn(true); });

        But(options, bBack, "Back", 6, 6, 36, 36, "", delegate { Turn(false); }).Glyph = "back";
        Put(options, cAuto, M, 45, In, 64).Text = "Start with Windows"; cAuto.Sub = "Opens in the tray and turns your last mode on"; cAuto.Checked = Autostart.On; tips.SetToolTip(cAuto, "Keeps a copy in " + Autostart.Folder);
        cAuto.Click += delegate { try { Autostart.Set(cAuto.Checked); Say(cAuto.Checked ? "Starts with Windows" : "Does not start with Windows"); } catch (Exception x) { Say(x.Message); } cAuto.Checked = Autostart.On; };
        Put(options, c60, M, 110, In, 64).Text = "60 Hz on battery"; c60.Sub = "Slows the laptop screen while unplugged to save power"; c60.Checked = set.Get("hz60", "") == "True"; c60.Click += delegate { set.Set("hz60", c60.Checked); Refresh60(); };
        tips.SetToolTip(c60, "Goes back to your normal refresh rate as soon as you plug in");
        string[] gn = { "Hybrid", "iGPU only", "dGPU only" }, gs = { "dGPU when needed", "dGPU off, no HDMI", "Needs a restart" }, gt = {
            "The iGPU shows the picture, the dGPU does the work in games. Fine for almost everything",
            "Turns the dGPU off completely, for the longest battery life and a cool laptop. Takes a few seconds.\nClose games first. A screen on the HDMI port does not work until you choose Hybrid again",
            "Games reach the laptop screen without the detour through the iGPU, for a few more frames. Uses more battery.\nThe laptop switches at the next restart, also on the way back" };
        for (int i = 0; i < 3; i++) { Engine.Gpus q = (Engine.Gpus)i; ModeButton b = Put(options, new ModeButton(), M + 3 + i * 134.67, 211, 132.67, 48); b.Text = gn[i]; b.Sub = gs[i]; b.Click += delegate { ChooseGpu(q); }; tips.SetToolTip(b, gt[i]); gpus.Add(b); }
        Put(options, cGpu, M, 264, In, 58).Text = "iGPU only on battery"; cGpu.Sub = "Turns the dGPU off while unplugged. HDMI does not work then"; cGpu.Checked = set.Get("gpuDc", "") == "True"; cGpu.Click += delegate { set.Set("gpuDc", cGpu.Checked); eng.SetGpu(eng.GpuMode, cGpu.Checked); };
        tips.SetToolTip(cGpu, "The dGPU comes back a few seconds after you plug in. A screen on the HDMI port does not work until then.\nThe app never turns the dGPU off under a full-screen game. Belongs to Hybrid");
        But(options, bLogs, "Open folder", M + In - 96, 461, 96, 32, "", delegate { string l = Path.Combine(dir, "logs"); Directory.CreateDirectory(l); System.Diagnostics.Process.Start("explorer.exe", "\"" + l + "\""); });
        But(options, bReport, "Report", M + In - 176, 461, 72, 32, "Writes a text file about this laptop: model, BIOS, GPU, limits and a few controller values.\nIt helps to find out whether the app could support other A16 models. It only reads, contains no serial numbers,\nand nothing is sent: you decide whether to share the file", delegate { MakeReport(); });
        But(options, bExit, "Exit", M + In - 48, 522, 48, 32, "", delegate { Quit(); });

        // A limit set here before; without one the handle stands at 100 %
        sChg.Value = set.Get("chargeOn", "") == "True" ? set.Int("charge", 80, 60, 100) : 100; boost = set.Int("fullClock", 0, 0, 200);
        foreach (Profile p in presets) { Profile q = p; menuModes.Add(menu.Item(p.Name, delegate { Choose(q.Full ? Mine() : q); })); } menu.Line(); menu.Item("Open window", delegate { Reveal(); }); menu.Item("Exit", delegate { Quit(); });
        tray.Text = "Uncap16"; tray.ContextMenuStrip = menu; tray.MouseClick += delegate(object o, MouseEventArgs a) { if (a.Button == MouseButtons.Left) { if (Visible) Hide(); else Reveal(); } };
        Theme(); Mark(mode); eng.Message += delegate(string s) { Ui(delegate { Hear(s); }); }; Microsoft.Win32.SystemEvents.UserPreferenceChanged += Changed;
        timer.Interval = 1000; timer.Tick += delegate { Tick(); }; timer.Start();
    }
    void Ui(MethodInvoker a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }

    // Dark or light like Windows; the tray icon goes by the taskbar, which has its own setting
    void Changed(object o, Microsoft.Win32.UserPreferenceChangedEventArgs e) { if (e.Category == Microsoft.Win32.UserPreferenceCategory.General) Ui(delegate { Look.Use(!Look.Light("AppsUseLightTheme")); Theme(); }); }
    void Theme() {
        BackColor = Look.Back; bool light = Look.Light("SystemUsesLightTheme"); Color hand = light ? Color.FromArgb(25, 28, 33) : Look.GlassText, ring = light ? Color.FromArgb(89, 97, 109) : Look.GlassDim, red = light ? Color.FromArgb(192, 46, 48) : Look.GlassCrit; int z = SystemInformation.SmallIconSize.Width;
        Icon[] old = dials; Icon was = Icon; dials = new Icon[] { Dial.Make(0, ring, hand, z), Dial.Make(1, ring, hand, z), Dial.Make(2, ring, hand, z), Dial.Make(0, red, red, z) }; icon = -2; TrayIcon(); foreach (Icon i in old) i.Dispose();
        Icon = Dial.Make(2, Look.Dim, Look.Text, 32); if (old.Length > 0) was.Dispose(); if (IsHandleCreated) Look.Title(Handle); Invalidate(true);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Look.Title(Handle); }
    void TrayIcon() { int i = last.Cut ? 3 : Now() < 0 ? 1 : Now(); if (i == icon) return; icon = i; tray.Icon = dials[i]; }
    int Now() { return Array.FindIndex(presets, delegate(Profile p) { return p.Name == mode.Name; }); }

    void MakeReport() {
        bReport.Enabled = false; Say("Writing the report"); noteEnd = DateTime.Now.AddMinutes(1);
        ThreadPool.QueueUserWorkItem(delegate {
            string file = Path.Combine(dir, Report.Name), bad = ""; try { Report.Save(AppDomain.CurrentDomain.BaseDirectory, file, eng.Alone); } catch (Exception x) { bad = x.Message; }
            Ui(delegate { bReport.Enabled = true; if (bad != "") { Say("No report: " + bad); return; } Say("Report saved as " + Report.Name); System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + file + "\""); });
        });
    }
    void Turn(bool toOptions) { options.Visible = toOptions; home.Visible = !toOptions; (toOptions ? bBack : bSet).Focus(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape && options.Visible) { Turn(false); e.Handled = true; } base.OnKeyDown(e); }

    // Messages take the place of the second status line for a few seconds
    void Say(string m) { note = m; noteEnd = DateTime.Now.AddSeconds(6); heard = DateTime.Now.ToString("HH:mm") + "  " + m; home.Invalidate(); options.Invalidate(); }
    void Hear(string m) {
        if (m.EndsWith(" mode on")) return; const string own = "Laptop's own protection is back on"; Say(m);
        if (m.StartsWith(own)) { note = ""; int i = m.IndexOf(": "); why = i < 0 ? "" : m.Substring(i + 2, 1).ToUpper() + m.Substring(i + 3); }
        else if (m.StartsWith("Problem") || m.StartsWith("Stopped") || m.Contains("not available") || m.Contains("Restart the laptop")) stuck = m;
    }

    // Full Power with the values set last time
    Profile Mine() { int g = set.Int("fullGpu", GpuFull, 30, GpuFull); return Profile.FullPower(set.Int("fullCpu", 45, 25, 55), g >= GpuFull ? 0 : g, set.Int("fullClock", 0, 0, 200)); }
    Profile Named(string n) { foreach (Profile p in presets) if (string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)) return p.Full ? Mine() : p; return null; }
    // The mode for this power source: the last one chosen on it. Names from older versions (Game, Creator, Normal...) become Balanced
    Profile Remembered(bool ac) {
        Profile p = Named(set.Get(ac ? "modeAc" : "modeDc", "")); if (p != null && (ac || !p.Full)) return p;
        if (!ac) { p = Remembered(true); if (!p.Full) return p; } return Named("Balanced");
    }
    public void Begin() {
        tray.Visible = true; bool c = can = eng.CanControl; onAc = Firmware.OnMains(); Enable(c); if (!c) return;
        // Charging: keep what the laptop already uses unless a limit was set here
        if (set.Get("chargeOn", "") == "") { long l = Firmware.ChargeLimit(); sChg.Value = Firmware.ChargePolicy() == 4 && l >= 60 && l <= 100 ? (int)l : 100; } else if (sChg.Value < 100) eng.SetCharge(true, sChg.Value);
        toast = new Toast(); key.Window += delegate { if (Visible && WindowState != FormWindowState.Minimized) Hide(); else Reveal(); }; key.Overlay += delegate { cOver.Checked = !cOver.Checked; ShowOverlay(cOver.Checked, true); }; key.Mode += NextMode;
        if (!key.Open(Handle)) Hear("The laptop's special keys are not available");
        // "dGPU only" is a setting of the BIOS, so the laptop itself knows best
        Engine.Gpus g = eng.GpuStoredNvidia ? Engine.Gpus.Nvidia : set.Get("gpu", "") == "Intel" ? Engine.Gpus.Intel : Engine.Gpus.Both; eng.SetGpu(g, cGpu.Checked); MarkGpu();
        Choose(Remembered(onAc)); Refresh60(); if (cOver.Checked) ShowOverlay(true, false);
    }
    void Enable(bool c) { foreach (Control k in modes) k.Enabled = c; foreach (Control k in new Control[] { cAuto, cOver, c60 }) k.Enabled = c; foreach (ToolStripMenuItem i in menuModes) i.Enabled = c; sChg.Locked = !c; MarkGpu(); Mark(mode); }
    void ChooseGpu(Engine.Gpus g) { if (!can || !eng.CanSwitchGpu) return; set.Set("gpu", g); eng.SetGpu(g, cGpu.Checked); MarkGpu(); }
    void MarkGpu() { bool c = can && eng.CanSwitchGpu; for (int i = 0; i < 3; i++) { gpus[i].Enabled = c; gpus[i].Checked = c && (int)eng.GpuMode == i; } cGpu.Enabled = c && eng.GpuMode == Engine.Gpus.Both; options.Invalidate(); }
    protected override void WndProc(ref Message m) { key.Message(ref m); base.WndProc(ref m); }
    void NextMode() { Profile n = presets[(Now() + 1) % presets.Length]; if (n.Full && !onAc) n = presets[0]; Choose(n.Full ? Mine() : n); ShowMode(); }
    void ShowMode() { toast.Modes(Array.ConvertAll(presets, delegate(Profile p) { return p.Name; }), Array.ConvertAll(presets, delegate(Profile p) { return Short(p); }), Now()); }
    string Short(Profile p) { return p.Full ? onAc ? "Your limits" : "Needs charger" : p.OnDemand ? "CPU first" : "Quiet"; }
    void Mark(Profile p) {
        mode = p; bool full = p.Full && can; for (int i = 0; i < 3; i++) { ModeButton b = modes[i]; b.Sub = Short(presets[i]); b.Checked = menuModes[i].Checked = presets[i].Name == p.Name; b.Faint = presets[i].Full && !onAc; b.Invalidate(); }
        sCpu.Locked = !full; sGpu.Locked = !full || gpuOff; if (full) { sCpu.Value = p.Cpu; sGpu.Value = p.Gpu > 0 ? p.Gpu : GpuFull; boost = p.Boost; } Buttons(); TrayIcon(); Bars();
    }
    void Buttons() { bLess.Visible = bMore.Visible = mode.Full && can && !gpuOff; bLess.Enabled = boost > 0; bMore.Enabled = boost < 200; bOnce.Visible = can && sChg.Value < 100; bOnce.Text = once ? "Stop at " + sChg.Value + " %" : "100 % once"; }
    void Choose(Profile p) {
        if (!can) return; stuck = why = "";
        if (p.Full && !onAc) { set.Set("modeAc", p.Name); Say("Full Power starts when you plug in"); return; }
        note = ""; set.Set(onAc ? "modeAc" : "modeDc", p.Name); Mark(p); eng.Apply(p);
    }
    void Limits() { set.Set("fullCpu", sCpu.Value); set.Set("fullGpu", sGpu.Value); set.Set("fullClock", boost); if (mode.Full) { mode = Mine(); eng.Adjust(mode); } }
    void Clock(int v) { boost = Math.Max(0, Math.Min(200, v)); Limits(); Buttons(); home.Invalidate(); }
    // Plugged in or unplugged for two seconds: go to the mode last used there
    void Source() {
        bool ac = Firmware.OnMains(); if (ac == onAc) { acRow = 0; return; } if (++acRow < 2) return; acRow = 0; onAc = ac;
        Choose(Remembered(ac)); ShowMode(); Refresh60(); ticks = 0;
    }
    void Refresh60() {
        bool low = c60.Checked && !onAc; if (low == slowed) return; slowed = low;
        ThreadPool.QueueUserWorkItem(delegate { bool ok; try { ok = low ? Panel.To60() : Panel.Back(); } catch { ok = false; } if (!ok) Ui(delegate { Say(low ? "The laptop screen stays at its refresh rate (off, or no 60 Hz)" : "The refresh rate was not put back. Change it in Windows display settings"); }); });
    }
    void ShowOverlay(bool on, bool key) {
        set.Set("overlay", on); if (on) { bool fps = Fps.Start(); if (over == null) over = new Overlay(); if (!fps) Say("The FPS counter did not start; the overlay shows power and temperatures"); } else { Fps.Stop(); if (over != null) over.Hide(); }
        if (key) toast.Say(on ? "Overlay on" : "Overlay off", on ? "Shows in full-screen games" : "");
    }
    void Once(bool on) {
        if (!can) return; once = on; onceAc = false; bool ok = eng.SetCharge(!on, sChg.Value); if (!ok) { once = !on; Say("The laptop did not accept the charge limit"); } ticks = 0; Buttons(); home.Invalidate();
    }
    // The handle at 100 % means no limit. If the laptop refuses, the handle goes back
    void Charge() {
        if (!can) return; once = false; bool on = sChg.Value < 100, ok = eng.SetCharge(on, sChg.Value);
        if (ok) { set.Set("chargeOn", on); if (on) set.Set("charge", sChg.Value); } else { sChg.Value = set.Get("chargeOn", "") == "True" ? set.Int("charge", 80, 60, 100) : 100; Say("The laptop did not accept the charge limit"); } Buttons(); home.Invalidate();
    }

    static string N(double v, string f) { return v < 0 ? "--" : v.ToString(f); }
    void Tick() {
        Snapshot s = eng.Last; if (can) Source(); if (eng.GaveUp && mode.Ac >= 0) Mark(Profile.Idle()); Draw(s);
        if (over != null && cOver.Checked) { if (Fps.FullScreen()) { over.Update(s, mode.Name, Fps.Now()); if (!over.Visible) over.Show(); } else if (over.Visible) over.Hide(); }
        if (ticks++ % 15 == 0 && !batteryBusy) { batteryBusy = true; ThreadPool.QueueUserWorkItem(delegate { BatteryInfo b = Wmi.Battery(); Ui(delegate { batteryBusy = false; ShowBattery(b); }); }); }
    }
    void Draw(Snapshot s) {
        if (s.GpuNote != last.GpuNote) options.Invalidate(); last = s; if (s.GpuOff != gpuOff) { gpuOff = s.GpuOff; Mark(mode); } if (can && eng.CanSwitchGpu && !gpus[(int)eng.GpuMode].Checked) MarkGpu(); chart.Add(s.CpuW, s.GpuT > 0 ? s.GpuW : -1, s.CpuT, s.GpuT > 0 ? s.GpuT : -1, s.Mem); if (note != "" && DateTime.Now > noteEnd) { note = ""; options.Invalidate(); } Bars(); TrayIcon(); home.Invalidate();
        menu.Values.Set(N(s.CpuW, "0") + " W", N(s.CpuT, "0") + " °C", s.GpuOff ? "off" : s.GpuW.ToString("0") + " W", s.GpuOff ? "" : s.GpuT + " °C"); tray.Text = "Uncap16: " + (s.Cut ? "CPU cut" : mode.Name) + "\nCPU " + N(s.CpuW, "0") + " W, GPU " + (s.GpuOff ? "off" : s.GpuW.ToString("0") + " W, " + s.GpuT + " °C");
    }
    void Bars() {
        bool known = can && mode.Ac >= 0; sCpu.Show(last.CpuW, last.Cut ? Look.CritFill : Look.Cpu, known ? mode.Cpu : -1); sGpu.Show(last.GpuW, Look.Gpu, known && last.GpuLimit > 0 ? last.GpuLimit : -1); sChg.Show(bat == null ? -1 : bat.Percent, Look.Battery, -1);
    }
    bool Held { get { return last.Unlock == "open" && last.CpuGoal < last.CpuWant; } }
    static string Hot(Snapshot s) { return s.GpuT >= Unlocker.GpuWarm ? "GPU" : s.Mem >= Unlocker.MemWarm ? "GPU memory" : s.CpuT >= Unlocker.CpuWarm ? "CPU" : s.Board >= Unlocker.BoardWarm ? "board" : null; }

    // What is going on right now: a headline and one line about it
    void State(out string head, out string text, out Color tone) {
        Snapshot s = last; string hot = Hot(s); bool own = s.Unlock == "protected" || s.Unlock == "given up"; tone = Look.Text;
        if (!can) { head = "Sensors only"; text = eng.Why == "" ? "" : eng.Why.Substring(0, 1).ToUpper() + eng.Why.Substring(1); return; }
        if (mode.Ac < 0) { head = "Laptop default"; text = "Choose a mode to take control again"; }
        else if (s.Level < 0) { head = mode.Name; text = "Reading the sensors..."; }
        else if (own) { head = "The laptop's own protection is on"; text = why; }
        else if (s.Unlock == "battery") { head = "On battery"; text = "The laptop sets the limits"; }
        else if (s.Unlock == "arming") { head = "Switching to " + mode.Name; text = "Turning the 25 W cut off..."; }
        else if (Held) { head = "Cooling down"; text = "The app holds the CPU at " + s.CpuGoal + " W until it cools down"; }
        else if (mode.Full) { head = "Your limits are on"; text = s.Unlock == "open" ? "The 25 W cut is off" : "The laptop's 25 W cut is still on"; }
        else if (!mode.OnDemand) { head = "Quiet"; text = "CPU up to " + mode.Cpu + " W, lowest GPU power"; }
        else if (s.Unlock == "quiet") { head = "Busy and warm"; text = "The 25 W cut is off while the board is warm"; }
        else if (s.Unlock == "open") { head = "Cooling down"; text = "Full fans, and the 25 W cut is off"; }
        else { head = "CPU first"; text = s.Unlock == "ready" ? "Up to " + mode.Cpu + " W, about 50 W in long jobs" : "The laptop's 25 W cut is still on"; }
        if (s.Cut) { head = "The laptop has cut the CPU to " + s.CpuW.ToString("0") + " W"; tone = Look.Crit; text = own ? "Its own protection is on" + (why == "" ? "" : ": " + why) : s.Unlock == "" ? "Its own heat protection is on" : "The app is taking over"; }
        else if (hot != null && !own) { head = "The " + hot + " is getting too warm"; tone = Look.Warn; }
        if (stuck != "") text = stuck; if (note != "") text = note;
    }
    static void Head(Graphics g, double y, string name, string small, string value, double size, Color tone) {
        using (Pen p = new Pen(Look.Line)) g.DrawLine(p, P(M), P(y), P(M + In), P(y)); int w = Look.Wide(name, 14, true); Look.Write(g, name, R(M, y + 9, 90, 24), 14, true, Look.Text, Look.Left);
        Look.Write(g, small, new Rectangle(P(M) + w + P(8), P(y + 10), P(280) - w, P(24)), 12, false, Look.Dim, Look.Left); Look.Write(g, value, R(M + In - 110, y + 8, 110, 26), size, true, tone, Look.Right);
    }
    static void Pair(Graphics g, double y, string left, Color tone, string right) { Look.Write(g, left, R(M, y - 1, 200, 20), 13, false, tone, Look.Left); Look.Write(g, right, R(M + In - 200, y - 1, 200, 20), 13, false, Look.Dim, Look.Right); }
    void DrawHome(Graphics g) {
        Snapshot s = last; string head, text; Color tone; State(out head, out text, out tone); bool full = mode.Full && can, known = can && mode.Ac >= 0; Look.Fill(g, R(M, 4, In, 54), 9, Look.Hover);
        // Status. A long text gets a second line
        string rpm = N(Math.Max(s.Fan1, s.Fan2), "0"), fans = "Fans: " + (s.FansFull ? "full speed" : s.Unlock == "quiet" ? "moderate" : s.Level == 0 ? "quiet" : "automatic"); int x = P(M), wide = P(In - 112); bool two = Look.Wide(text, 12, false) > wide; double y = two ? 61 : 69;
        if (tone != Look.Text) { Warning(g, x, P(y + 2), tone); x += P(20); } Look.Write(g, head, new Rectangle(x, P(y - 1), wide - x + P(M), P(20)), 13, true, tone, Look.Left);
        Look.Write(g, text, R(M, y + 18, In - 112, two ? 34 : 17), 12, false, Look.Dim, two ? TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis : Look.Left);
        int rw = Look.Wide(" rpm", 13, false); Look.Write(g, rpm, new Rectangle(P(M + In - 110), P(68), P(110) - rw, P(20)), 13, true, Look.Text, Look.Right); Look.Write(g, " rpm", new Rectangle(P(M + In) - rw, P(68), rw, P(20)), 13, false, Look.Text, Look.Right); Look.Write(g, fans, R(M + In - 110, 87, 110, 17), 12, false, Look.Dim, Look.Right);

        Head(g, 116, "CPU", s.CpuGhz < 0 ? "" : s.CpuGhz.ToString("0.0") + " GHz", N(s.CpuT, "0") + " °C", 20, Look.Tone(s.CpuT, Unlocker.CpuWarm, Unlocker.CpuStop, Look.Text));
        Pair(g, 177, s.Cut ? "Cut to " + s.CpuW.ToString("0") + " W" : Held ? "Held at " + s.CpuGoal + " W" : "Using " + N(s.CpuW, "0") + " W", s.Cut ? Look.Crit : Look.Text, full ? "Limit " + sCpu.Value + " W" : known ? "Up to " + mode.Cpu + " W" : "");
        bool on = !s.GpuOff; Head(g, 204, "GPU", !on ? "Only the iGPU is running" : (s.GpuMhz / 1000.0).ToString("0.0") + " GHz", on ? s.GpuT + " °C" : "Off", 20, Look.Tone(s.GpuT, Unlocker.GpuWarm, Unlocker.GpuStop, Look.Text));
        if (!on) Pair(g, 265, "The dGPU is off", Look.Text, "Change it in Settings"); else Pair(g, 265, "Using " + s.GpuW.ToString("0") + " W", Look.Text, full ? sGpu.Value >= GpuFull ? "No limit, about 70 W" : "Limit " + sGpu.Value + " W" : !known ? "" : s.GpuLimit > 0 ? "Up to " + s.GpuLimit.ToString("0") + " W" : "Set by the laptop");
        if (on) Look.Write(g, s.Mem < 0 ? "Memory temperature not available" : "Memory " + s.Mem.ToString("0") + " °C" + (s.Mem >= Unlocker.MemWarm ? ", too warm" : ""), R(M, 285, 210, 32), 13, false, Look.Tone(s.Mem, Unlocker.MemWarm, Unlocker.MemStop, Look.Text), Look.Left);
        if (full && on) { Look.Write(g, "Clock", R(230, 285, 46, 32), 13, false, Look.Dim, Look.Right); Look.Write(g, "+" + boost + " MHz", R(314, 285, 78, 32), 13, false, Look.Text, Look.Middle); }
        using (Pen p = new Pen(Look.Line)) { g.DrawLine(p, P(M), P(323), P(M + In), P(323)); g.DrawLine(p, P(M), P(546), P(M + In), P(546)); }

        BatteryInfo b = bat; bool ok = b != null && b.Percent >= 0; string rate = ok && Math.Abs(b.RateW) > 0.5 ? ", " + Math.Abs(b.RateW).ToString("0") + " W" : "";
        Head(g, 456, "Battery", b == null ? "Reading..." : !ok ? "Not available" : (b.Charging ? "Charging" : b.Ac ? "Plugged in" : "On battery") + rate + ", health " + N(b.Health, "0") + " %", ok ? b.Percent + " %" : "", 14, Look.Text);
        if (can) Look.Write(g, once ? "Charging to 100 % this time" : sChg.Value >= 100 ? "Charges to 100 %" : "Stops at " + sChg.Value + " %", R(M, 513, 280, 26), 13, false, Look.Text, Look.Left);
    }
    static void Warning(Graphics g, int x, int y, Color c) {
        g.SmoothingMode = SmoothingMode.AntiAlias; float k = Look.S; using (Pen p = new Pen(c, 1.5f * k)) { p.LineJoin = LineJoin.Round; p.StartCap = p.EndCap = LineCap.Round; g.DrawPolygon(p, new PointF[] { new PointF(x + 7 * k, y + 1.2f * k), new PointF(x + 13.2f * k, y + 12.4f * k), new PointF(x + .8f * k, y + 12.4f * k) }); g.DrawLine(p, x + 7 * k, y + 5.4f * k, x + 7 * k, y + 8 * k); g.DrawLine(p, x + 7 * k, y + 10.3f * k, x + 7 * k, y + 10.4f * k); }
    }
    string HomeTip(Point p) {
        if (R(M, 60, In - 112, 54).Contains(p)) return heard != "" ? heard : mode.Help; if (R(M + In - 110, 60, 110, 54).Contains(p)) return "Fans " + N(last.Fan1, "0") + " and " + N(last.Fan2, "0") + " rpm" + (last.Board > 0 ? "\nBoard " + last.Board + " °C, fine below " + Unlocker.BoardWarm : "");
        if (!last.GpuOff && R(M, 285, 210, 32).Contains(p)) return "Fine below " + Unlocker.MemWarm + " °C"; if (bat != null && bat.Percent >= 0 && R(M, 460, In, 25).Contains(p)) return "Holds " + bat.FullWh.ToString("0") + " of " + bat.DesignWh.ToString("0") + " Wh when full, " + bat.Cycles + " cycles"; return "";
    }
    void DrawOptions(Graphics g) {
        Look.Write(g, "Settings", R(48, 8, 200, 32), 18, true, Look.Text, Look.Left); using (Pen p = new Pen(Look.Line)) foreach (int y in new int[] { 109, 174, 323, 450, 504 }) g.DrawLine(p, P(M), P(y), P(M + In), P(y));
        string gn = !can ? "" : !eng.CanSwitchGpu && !shown ? "Not available on this laptop" : last.GpuNote; Look.Write(g, "GPU", R(M, 183, 60, 20), 14, true, Look.Text, Look.Left); Look.Write(g, gn, R(M + 60, 184, In - 60, 20), 12, false, Look.Dim, Look.Right); Look.Fill(g, R(M, 208, In, 54), 9, Look.Hover);
        Look.Write(g, "Laptop keys", R(M, 332, 200, 20), 14, true, Look.Text, Look.Left); string[] k = { "GiMATE", "Fn + F7", "Fn + GiMATE" }, t = { "Open or hide this window", "Next mode", "Overlay on or off" };
        for (int i = 0; i < 3; i++) { Rectangle r = new Rectangle(P(M), P(360 + 28 * i), Look.Wide(k[i], 12, false) + P(18), P(24)); Look.Frame(g, r, 5, Look.Line, P(1)); Look.Write(g, k[i], r, 12, false, Look.Text, Look.Middle); Look.Write(g, t[i], R(M + 132, 360 + 28 * i, 270, 24), 13, false, Look.Text, Look.Left); }
        Look.Write(g, "Logs and compatibility report", R(M, 458, 226, 20), 14, false, Look.Text, Look.Left); Look.Write(g, "What the app measured, and your laptop", R(M, 479, 226, 17), 12, false, Look.Dim, Look.Left);
        Look.Write(g, "Exit", R(M, 511, 200, 20), 14, false, Look.Text, Look.Left); Look.Write(g, "Gives everything back to the laptop and turns the dGPU on. Closing the window only hides it and keeps your mode on.", R(M, 532, 330, 36), 12, false, Look.Dim, TextFormatFlags.NoPadding | TextFormatFlags.WordBreak);
        Version v = Assembly.GetExecutingAssembly().GetName().Version; Look.Write(g, note != "" ? note : "Version " + v.Major + "." + v.Minor + "." + v.Build, R(M, 577, In, 20), 12, false, Look.Dim, Look.Left);
    }
    void ShowBattery(BatteryInfo b) {
        bat = b; Bars(); home.Invalidate(); if (once && b.Percent >= 0) { if (b.Percent >= 99 || onceAc && !b.Ac) Once(false); onceAc |= b.Ac; }
    }
    public void Reveal() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    public void Quit() { exiting = true; Close(); }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); if (!told) { told = true; tray.ShowBalloonTip(4000, "Still running", "Uncap16 keeps your mode on. Use Exit to put everything back.", ToolTipIcon.Info); } return; }
        timer.Stop(); Microsoft.Win32.SystemEvents.UserPreferenceChanged -= Changed; if (once) eng.SetCharge(true, sChg.Value); if (slowed) try { Panel.Back(); } catch { } Fps.Stop(); if (over != null) over.Hide();
        // At a shutdown the GPU stays as it is; the app goes on with it at the next start
        bool gpu = true; if (exiting) { Hide(); tray.Visible = false; gpu = eng.GpuBack(); }
        bool ok = eng.Close(); tray.Visible = false; if (!gpu && e.CloseReason == CloseReason.UserClosing) MessageBox.Show("The dGPU may be off after the next restart. Start Uncap16 again to turn it on.", "Uncap16"); if (!ok && e.CloseReason == CloseReason.UserClosing) MessageBox.Show("Some limits could not be removed. A restart clears them.", "Uncap16"); base.OnFormClosing(e);
    }
    // Pictures of the window with made-up numbers, for checking the layout: --shot file [full | balanced | saving | battery | warm | cut | sensors | settings | intel | heat] [light | dark] [scale]. Changes nothing on the laptop
    static void Picture(Control c, string file) { using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height)); b.Save(file); } }
    public void Shot(string file, string kind, bool light) {
        timer.Stop(); Look.Use(!light); Theme(); bool sensors = kind == "sensors", warm = kind == "warm", cut = kind == "cut", dc = kind == "battery" || kind == "intel", saving = kind == "saving" || dc, balanced = kind == "balanced", full = !sensors && !saving && !balanced; can = !sensors; onAc = !dc; Random r = new Random(4); chart.Clear();
        for (int i = 0; i < 280; i++) { double up = i < 55 ? 0 : Math.Min(1, (i - 55) / 120.0); chart.Add((cut && i > 240 ? 25 : saving ? 12 : i < 55 ? 16 : balanced ? 50 : sensors ? 18 : 45) + r.NextDouble() * 2, (full && i >= 55 ? 68 : 8) + r.NextDouble() * 2, (saving ? 51 : 58 + 23 * Math.Sqrt(up)) + r.NextDouble() * 2, 47 + (full ? 34 : 10) * up + r.NextDouble(), 50 + (full ? 37 : 14) * up + r.NextDouble()); }
        Snapshot s = new Snapshot(); s.CpuW = cut ? 25 : warm ? 40 : full ? 45 : balanced ? 50 : 12; s.CpuGhz = cut ? 2.8 : saving ? 2.6 : 4.4; s.CpuT = saving ? 52 : 82; s.GpuT = warm ? 87 : full ? 81 : 60; s.GpuW = full ? 69 : 9; s.GpuMhz = full ? 2410 : 900; s.GpuLimit = full ? 70 : saving ? 50 : 55; s.Mem = warm ? 93 : full ? 87 : 66; s.Board = 62; s.Fan1 = full ? 6500 : saving ? 2200 : 4000; s.Fan2 = s.Fan1 - 80;
        s.FansFull = full; s.Level = sensors ? -1 : full ? 2 : saving ? 0 : 1; s.Unlock = full ? "open" : balanced ? "quiet" : ""; s.CpuWant = 45; s.CpuGoal = warm ? 40 : 45; s.Cut = cut; if (kind == "intel") { s.GpuOff = true; s.GpuT = s.GpuMhz = 0; s.GpuW = s.GpuLimit = 0; s.Mem = -1; chart.Clear(); } s.GpuNote = kind == "settings" ? "Waiting until the dGPU is idle" : ""; bat = new BatteryInfo(); bat.Percent = dc ? 64 : 78; bat.Ac = !dc; bat.RateW = dc ? -21 : 0; bat.FullWh = 74; bat.DesignWh = 76; bat.Cycles = 41;
        Enable(!sensors); Mark(full ? Profile.FullPower(45, 0, 50) : sensors ? Profile.Idle() : presets[saving ? 0 : 1]); sChg.Value = 80; Buttons(); cOver.Checked = !sensors; if (kind == "settings") { shown = true; for (int i = 0; i < 3; i++) { gpus[i].Enabled = true; gpus[i].Checked = i == 0; } cGpu.Enabled = cGpu.Checked = true; Turn(true); } Draw(s); note = stuck = ""; if (kind == "heat") { chart.Heat = true; stuck = "Problem with the board sensors, so the 25 W rule stays on; GPU clock boost not accepted"; } Application.DoEvents(); Picture(kind == "settings" ? options : home, file);
        if (kind == "full" || warm || cut) { using (Overlay o = new Overlay()) { o.Update(s, mode.Name, 87); Picture(o, file + ".overlay.png"); } }
        if (kind == "full") {
            toast = new Toast(); ShowMode(); Picture(toast, file + ".mode.png"); toast.Say("Overlay on", "Shows in full-screen games"); Picture(toast, file + ".text.png"); toast.Hide(); menu.Show(new Point(0, 0)); Application.DoEvents(); Picture(menu, file + ".menu.png"); menu.Close();
            using (Bitmap b = new Bitmap(4 * 40, 40)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Look.Glass); for (int i = 0; i < 4; i++) using (Icon d = Dial.Make(i % 3, i == 3 ? Look.GlassCrit : Look.GlassDim, i == 3 ? Look.GlassCrit : Look.GlassText, 32)) g.DrawIcon(d, 4 + 40 * i, 4); } b.Save(file + ".icons.png"); }
        }
        can = false;
    }
}
static class Program {
    [STAThread] static int Main(string[] a) {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { Look.S = g.DpiX / 96f; Look.S = Math.Min(Look.S, Math.Max(0.8f, (Screen.PrimaryScreen.WorkingArea.Height - SystemInformation.CaptionHeight - 12) / (float)A16.Main.H)); }
        string dir = AppDomain.CurrentDomain.BaseDirectory, data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Uncap16"); bool quiet = a.Length > 0 && a[0] == "--tray";
        if (a.Length > 1 && a[0] == "--autostart") { try { Autostart.Set(a[1] == "on"); return 0; } catch { return 1; } }
        if (a.Length > 1 && a[0] == "--watch") { try { return Undo.Watch(dir, a[1]); } catch { return 1; } }
        // Also works where the window does not start, for example without an NVIDIA driver
        if (a.Length > 1 && a[0] == "--report") { try { try { if (GpuPower.Present()) Gpu.Open(); else Gpu.Off = true; } catch { Gpu.Off = true; } Report.Save(dir, a[1], delegate(Action read) { read(); }); return 0; } catch { return 1; } }
        bool shot = a.Length > 1 && a[0] == "--shot"; if (shot && a.Length > 4) Look.S = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture); Mutex one = null, old = null, before = null; EventWaitHandle show = null;
        if (!shot) {
            bool mine; one = new Mutex(true, @"Global\Uncap16", out mine); show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\Uncap16Show"); if (!mine) { show.Set(); return 0; }
            before = new Mutex(true, OldName.Lock, out mine); if (!mine) { MessageBox.Show("A16 Control, the old version of this app, is still running. Right-click it in the tray, choose Exit, wait 20 seconds, then start this again.", "Uncap16"); return 1; }
            old = new Mutex(true, @"Global\GpuTempGuard", out mine); if (!mine) { MessageBox.Show("The old guard is still running. Close its window first, then start this again.", "Uncap16"); return 1; }
            OldName.Adopt(Path.Combine(Path.GetDirectoryName(data), OldName.Folder), data);
            Directory.CreateDirectory(data); string oldSet = Path.Combine(dir, "settings.ini"), newSet = Path.Combine(data, "settings.ini"); try { if (File.Exists(oldSet) && !File.Exists(newSet)) File.Copy(oldSet, newSet); } catch { }
        }
        Engine eng = new Engine(dir, data); bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), model = Wmi.Model().Contains("GAMING A16 CVH");
        AppDomain.CurrentDomain.UnhandledException += delegate { eng.Close(); }; AppDomain.CurrentDomain.ProcessExit += delegate { eng.Close(); }; Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { eng.Close(); MessageBox.Show("Uncap16 stopped and put everything back.\n\n" + e.Exception.Message, "Uncap16"); Application.Exit(); };
        bool control = admin && model && !shot && Risk.Accepted(data, Risk.Ask); Main f = new Main(eng, data); eng.Why = !model ? "this is not a GAMING A16 CVH" : !admin ? "administrator rights are needed" : "the risk notice was not accepted";
        try {
            // Right after sign-in the NVIDIA driver may need a moment
            for (int i = 0; ; i++) try { eng.Start(control); break; } catch { if (!quiet || i >= 12) throw; Thread.Sleep(5000); }
        } catch (Exception e) { eng.Close(); MessageBox.Show(e.Message, "Uncap16"); return 1; }
        IntPtr made = f.Handle;
        if (shot) { f.Show(); DateTime end = DateTime.Now.AddSeconds(4); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(30); } f.Shot(a[1], a.Length > 2 ? a[2] : "full", a.Length > 3 && a[3] == "light"); eng.Close(); return 0; }
        f.Begin(); Microsoft.Win32.SystemEvents.PowerModeChanged += delegate(object o, Microsoft.Win32.PowerModeChangedEventArgs e) { if (e.Mode == Microsoft.Win32.PowerModes.Resume) eng.Reapply(); };
        Thread w = new Thread(delegate() { while (true) { show.WaitOne(); try { f.BeginInvoke((MethodInvoker)delegate { f.Reveal(); }); } catch { return; } } }); w.IsBackground = true; w.Start();
        // Lets the installer (admin rights) close the app the same way as Exit
        EventWaitHandle leave = new EventWaitHandle(false, EventResetMode.AutoReset, @"Global\Uncap16Exit"); Thread x = new Thread(delegate() { leave.WaitOne(); try { f.BeginInvoke((MethodInvoker)delegate { f.Quit(); }); } catch { } }); x.IsBackground = true; x.Start();
        if (quiet) { ApplicationContext c = new ApplicationContext(); f.FormClosed += delegate { c.ExitThread(); }; Application.Run(c); } else Application.Run(f); eng.Close(); GC.KeepAlive(one); GC.KeepAlive(old); GC.KeepAlive(before); return 0;
    }
}
}
