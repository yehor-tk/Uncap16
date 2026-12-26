// Clicks through the real window with made-up readings. The engine is never started, settings go to a temporary folder: nothing on the laptop changes.
using System; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Windows.Forms;

namespace A16 {
static class WindowTest {
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr w, int m, IntPtr a, IntPtr b);
    static int bad; static Main f; const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok   " : "BAD  ") + what); if (!ok) bad++; }
    static T Get<T>(string n) { return (T)typeof(Main).GetField(n, Any).GetValue(f); }
    static void Set(string n, object v) { typeof(Main).GetField(n, Any).SetValue(f, v); }
    static object Call(string n, params object[] a) { return typeof(Main).GetMethod(n, Any).Invoke(f, a); }
    static void Mouse(Control c, int m, double x) { SendMessageW(c.Handle, m, (IntPtr)(m == 0x202 ? 0 : 1), (IntPtr)(c.Height / 2 << 16 | (int)Math.Round(x))); }
    static void Drag(Control c, double from, double to) { Mouse(c, 0x201, from); Mouse(c, 0x200, to); Mouse(c, 0x202, to); Application.DoEvents(); }
    static double At(Gate g, double part) { return Look.Px(4) + part * (g.Width - 2 * Look.Px(4)); }
    static string Mode { get { return Get<Profile>("mode").Name; } }
    static string Status { get { object[] a = { null, null, null }; typeof(Main).GetMethod("State", Any).Invoke(f, a); return a[0] + " / " + a[1]; } }
    [STAThread] static int Main() {
        string dir = Path.Combine(Path.GetTempPath(), "a16-window-test"), ini = Path.Combine(dir, "settings.ini"); Directory.CreateDirectory(dir); File.WriteAllText(ini, "fullCpu=45\r\nfullGpu=70\r\nchargeOn=True\r\ncharge=80\r\nmodeAc=Balanced\r\n");
        try {
            Engine eng = new Engine(dir, dir); eng.Why = "administrator rights are needed"; f = new Main(eng, dir); f.StartPosition = FormStartPosition.Manual; f.Location = new System.Drawing.Point(40, 40); Get<Timer>("timer").Stop(); Profile[] p = Profile.Presets();
            Gate cpu = Get<Gate>("sCpu"), gpu = Get<Gate>("sGpu"), chg = Get<Gate>("sChg"); System.Collections.Generic.List<ModeButton> modes = Get<System.Collections.Generic.List<ModeButton>>("modes"); Settings set = Get<Settings>("set");
            f.Show(); Application.DoEvents(); Check("without control the sensors-only text shows", Status == "Sensors only / Administrator rights are needed"); modes[2].PerformClick(); Check("without control a mode cannot be chosen", Mode == "Laptop default");
            Set("can", true); Set("onAc", true); Call("Enable", true); Call("Choose", p[1]); f.Hide(); f.Show(); f.Activate(); Application.DoEvents(); foreach (ModeButton b in modes) { b.Focus(); Application.DoEvents(); }
            Check("opening the window and moving the focus keep the mode", Mode == "Balanced" && set.Get("modeAc", "") == "Balanced");
            Drag(cpu, At(cpu, 40 / 60.0), At(cpu, 30 / 60.0)); Check("limits are locked in Balanced", set.Get("fullCpu", "") == "45");
            modes[2].PerformClick(); Check("click on Full Power", Mode == "Full Power" && modes[2].Checked && !modes[1].Checked && cpu.Value == 45);
            Drag(cpu, At(cpu, 45 / 60.0), At(cpu, 38 / 60.0)); Check("CPU handle to 38 W is saved", cpu.Value == 38 && set.Get("fullCpu", "") == "38" && Get<Profile>("mode").Cpu == 38);
            Drag(cpu, At(cpu, 38 / 60.0), At(cpu, 0.05)); Check("CPU limit stops at 25 W", cpu.Value == 25); Drag(cpu, At(cpu, 0.4), At(cpu, 1)); Check("CPU limit stops at 55 W", cpu.Value == 55);
            Drag(gpu, At(gpu, 70 / 75.0), At(gpu, 50 / 75.0)); Check("GPU handle to 50 W is saved", set.Get("fullGpu", "") == "50" && Get<Profile>("mode").Gpu == 50); Drag(gpu, At(gpu, 50 / 75.0), At(gpu, 1)); Check("GPU handle all the way up means no limit", Get<Profile>("mode").Gpu == 0);
            Button more = Get<PushButton>("bMore"), less = Get<PushButton>("bLess"); for (int i = 0; i < 10; i++) more.PerformClick(); Check("GPU clock goes up to 200 MHz", set.Get("fullClock", "") == "200" && !more.Enabled); less.PerformClick(); Check("GPU clock one step down", Get<Profile>("mode").Boost == 175);
            Check("charge handle starts at the saved limit", chg.Value == 80); Drag(chg, At(chg, 0.8), At(chg, 0.7)); Check("refused charge limit goes back", chg.Value == 80 && set.Get("charge", "") == "80" && Status.EndsWith("did not accept the charge limit"));
            Set("onAc", false); Call("Choose", p[0]); modes[2].PerformClick(); Check("Full Power waits for the charger", Mode == "Power Saving" && Status.EndsWith("Full Power starts when you plug in")); Set("onAc", true); Call("Choose", p[1]);
            Call("Hear", "Balanced mode on"); Check("the usual message is left out", Get<string>("note") == ""); Call("Hear", "Problem with the CPU limit"); Set("note", ""); Check("a problem stays until a mode is chosen", Status.EndsWith("Problem with the CPU limit")); modes[1].PerformClick(); Check("and goes away then", !Status.Contains("Problem"));
            Call("Hear", "Laptop's own protection is back on: GPU at 88 °C"); Snapshot s = new Snapshot(); s.Level = 1; s.Unlock = "protected"; s.GpuT = 88; Call("Draw", s); Check("protection says why", Status == "The laptop's own protection is on / GPU at 88 °C");
            Get<PushButton>("bSet").PerformClick(); Check("settings open", Get<Page>("options").Visible); SendMessageW(Get<PushButton>("bBack").Handle, 0x100, (IntPtr)27, IntPtr.Zero); Call("OnKeyDown", new KeyEventArgs(Keys.Escape)); Check("Esc goes back", Get<Page>("home").Visible && !Get<Page>("options").Visible);
            System.Collections.Generic.List<ModeButton> gpus = Get<System.Collections.Generic.List<ModeButton>>("gpus"); Switch dc = Get<Switch>("cGpu"); Get<PushButton>("bSet").PerformClick(); Check("GPU modes are off where the laptop has none", !gpus[1].Enabled && !dc.Enabled);
            typeof(Engine).GetField("mux", Any).SetValue(eng, 0); Call("MarkGpu"); foreach (ModeButton b in gpus) { b.Focus(); Application.DoEvents(); } Check("hybrid is marked, focus changes nothing", gpus[0].Checked && dc.Enabled && set.Get("gpu", "") == "");
            dc.Checked = true; Call("ChooseGpu", Engine.Gpus.Intel); gpus[1].PerformClick(); Check("click on iGPU only", gpus[1].Checked && !gpus[0].Checked && eng.GpuMode == Engine.Gpus.Intel && set.Get("gpu", "") == "Intel" && !dc.Enabled);
            gpus[0].PerformClick(); Check("back to hybrid keeps the battery switch", dc.Enabled && dc.Checked);
            Call("Turn", false); modes[2].PerformClick(); Snapshot o = new Snapshot(); o.Level = 2; o.Unlock = "open"; o.GpuOff = true; Call("Draw", o); Check("dGPU off locks its limit, not the CPU's", gpu.Locked && !cpu.Locked); o = new Snapshot(); o.Level = 2; o.Unlock = "open"; o.GpuT = 50; Call("Draw", o); Check("and frees it again", !gpu.Locked);
            Get<Chart>("chart").Heat = true; Application.DoEvents(); Look.Use(false); Call("Theme"); Application.DoEvents(); Check("light theme", f.BackColor == Look.Back && !Look.Dark); f.Hide();
            Check("report asks only the A16 family for more", Report.Family("GIGABYTE", "GIGABYTE GAMING A16 CWH") && !Report.Family("GIGABYTE", "AORUS 16X") && !Report.Family("ASUS", "GAMING A16")); Check("device path loses its unique end", Report.Device(@"PCI\VEN_10DE&DEV_2D19\0D3BF69B") == @"PCI\VEN_10DE&DEV_2D19");
            string was = Path.Combine(dir, "was"), now = Path.Combine(dir, "now"); Directory.CreateDirectory(was); File.WriteAllText(Path.Combine(was, "unlocked.txt"), "boost was on"); OldName.Adopt(was, now); Check("the old folder moves over", !Directory.Exists(was) && File.ReadAllText(Path.Combine(now, "unlocked.txt")) == "boost was on");
            Directory.CreateDirectory(was); File.WriteAllText(Path.Combine(was, "gpu-off.txt"), "off"); File.WriteAllText(Path.Combine(was, "unlocked.txt"), "older"); OldName.Adopt(was, now); Check("missing notes are added, newer ones stay", File.Exists(Path.Combine(now, "gpu-off.txt")) && !File.Exists(Path.Combine(was, "gpu-off.txt")) && File.ReadAllText(Path.Combine(now, "unlocked.txt")) == "boost was on");
            string fresh = Path.Combine(dir, "fresh"), kept = Path.Combine(fresh, "settings.ini"); Directory.CreateDirectory(fresh); File.WriteAllText(kept, "fullCpu=40\r\n"); int asked = 0;
            Check("no to the risk notice keeps control off", !Risk.Accepted(fresh, delegate { asked++; return false; }) && !Risk.Accepted(fresh, delegate { asked++; return false; }) && asked == 2);
            Check("yes is asked once and keeps the settings", Risk.Accepted(fresh, delegate { asked++; return true; }) && Risk.Accepted(fresh, delegate { asked++; return false; }) && asked == 3 && new Settings(kept).Get("fullCpu", "") == "40");
            Directory.CreateDirectory(Path.Combine(fresh, "crash")); File.WriteAllText(Path.Combine(fresh, "crash", "unlocked.txt"), "x"); Check("putting back after a crash does not wait for it", Risk.Accepted(Path.Combine(fresh, "crash"), delegate { asked++; return false; }) && asked == 3);
            bool alone = false; string r = File.ReadAllText(Report.Save(dir, Path.Combine(dir, Report.Name), delegate(Action x) { alone = true; x(); })); Console.WriteLine(r); Check("report reads while the loop waits", alone == r.Contains("Controller bytes")); Check("report is written to the end", r.Contains("Model ") && r.Contains("BIOS ") && r.Contains("Result"));
            foreach (string q in new string[] { "Win32_BIOS", "Win32_BaseBoard", "Win32_SystemEnclosure", "Win32_DiskDrive" }) foreach (System.Management.ManagementObject w in new System.Management.ManagementObjectSearcher("SELECT SerialNumber FROM " + q).Get()) { string n = Convert.ToString(w["SerialNumber"]).Trim(); if (n.Length > 5 && n != "Default string") Check("no serial number from " + q, r.IndexOf(n, StringComparison.OrdinalIgnoreCase) < 0); }
            Check("no user or computer name", r.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0 && r.IndexOf(Environment.MachineName, StringComparison.OrdinalIgnoreCase) < 0 && r.IndexOf(@":\", StringComparison.Ordinal) < 0);
            Check("reading for the report does not unlock writing", !(bool)typeof(Board).GetField("loaded", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null) && !CpuPower.Ready);
        } finally { Directory.Delete(dir, true); }
        Console.WriteLine(bad == 0 ? "window: all fine" : "window: " + bad + " failures"); return bad == 0 ? 0 : 1;
    }
}
}
