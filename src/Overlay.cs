// What G-Helper has and this laptop can use: an overlay for games with an FPS counter, a short message on screen, and 60 Hz on battery.
using System; using System.Collections.Generic; using System.Drawing; using System.Management; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms;

namespace A16 {
// Frames per second of the window in front. Windows itself reports every finished frame (event tracing); the game is not touched.
public static class Fps {
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTraceW(out ulong h, string name, IntPtr p);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTraceW(ulong h, string name, IntPtr p, uint what);
    [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong h, ref Guid provider, uint what, byte level, ulong any, ulong all, uint timeout, IntPtr p);
    [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr log);
    [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] h, uint n, IntPtr a, IntPtr b);
    [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    delegate void Record(IntPtr e);
    const string Name = "A16ControlFps"; static readonly Record cb = Seen; static ulong session, reader = ulong.MaxValue; static bool on; static readonly Dictionary<uint, Queue<long>> frames = new Dictionary<uint, Queue<long>>();

    static IntPtr Props() {
        const int size = 120; IntPtr p = Marshal.AllocHGlobal(size + 256); for (int i = 0; i < size + 256; i++) Marshal.WriteByte(p, i, 0);
        Marshal.WriteInt32(p, 0, size + 256); Marshal.WriteInt32(p, 40, 1); Marshal.WriteInt32(p, 44, 0x20000); Marshal.WriteInt32(p, 48, 64); Marshal.WriteInt32(p, 52, 4); Marshal.WriteInt32(p, 56, 16);
        Marshal.WriteInt32(p, 64, 0x100); Marshal.WriteInt32(p, 68, 1); Marshal.WriteInt32(p, 116, size); return p;
    }
    // Also ends a session that a stopped app left behind
    static void End(ulong h) { IntPtr p = Props(); ControlTraceW(h, Name, p, 1); Marshal.FreeHGlobal(p); }
    // DXGI event 42 = a frame of a DirectX 10 to 12 game, Direct3D 9 event 1 = the same for old games. The filter keeps everything else out
    static bool Enable(string provider, ushort id) {
        Guid g = new Guid(provider); IntPtr ids = Marshal.AllocHGlobal(6), desc = Marshal.AllocHGlobal(16), par = Marshal.AllocHGlobal(48);
        try {
            Marshal.WriteByte(ids, 0, 1); Marshal.WriteByte(ids, 1, 0); Marshal.WriteInt16(ids, 2, 1); Marshal.WriteInt16(ids, 4, (short)id);
            Marshal.WriteInt64(desc, 0, ids.ToInt64()); Marshal.WriteInt32(desc, 8, 6); Marshal.WriteInt32(desc, 12, unchecked((int)0x80000200));
            for (int i = 0; i < 48; i++) Marshal.WriteByte(par, i, 0); Marshal.WriteInt32(par, 0, 2); Marshal.WriteIntPtr(par, 32, desc); Marshal.WriteInt32(par, 40, 1);
            return EnableTraceEx2(session, ref g, 1, 4, 0, 0, 0, par) == 0;
        } finally { Marshal.FreeHGlobal(ids); Marshal.FreeHGlobal(desc); Marshal.FreeHGlobal(par); }
    }
    public static bool Start() {
        if (on) return true; End(0); IntPtr p = Props(); uint r = StartTraceW(out session, Name, p); Marshal.FreeHGlobal(p); if (r != 0) return false; on = true;
        if (!(Enable("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9", 42) | Enable("783ACA0A-790E-4D7F-8451-AA850511C6B9", 1))) { Stop(); return false; }
        IntPtr log = Marshal.AllocHGlobal(448), name = Marshal.StringToHGlobalUni(Name); for (int i = 0; i < 448; i++) Marshal.WriteByte(log, i, 0);
        Marshal.WriteIntPtr(log, 8, name); Marshal.WriteInt32(log, 28, 0x10000100); Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(cb));
        reader = OpenTraceW(log); if (reader == ulong.MaxValue) { Stop(); return false; }
        ulong h = reader; Thread t = new Thread(delegate() { ProcessTrace(new ulong[] { h }, 1, IntPtr.Zero, IntPtr.Zero); Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(name); }); t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); return true;
    }
    public static void Stop() { if (!on) return; on = false; End(session); if (reader != ulong.MaxValue) CloseTrace(reader); reader = ulong.MaxValue; lock (frames) frames.Clear(); }
    static void Seen(IntPtr e) {
        uint pid = (uint)Marshal.ReadInt32(e, 12); long t = Marshal.ReadInt64(e, 16);
        lock (frames) { Queue<long> q; if (!frames.TryGetValue(pid, out q)) { if (frames.Count > 60) frames.Clear(); frames[pid] = q = new Queue<long>(); } q.Enqueue(t); while (q.Count > 1 && t - q.Peek() > 15000000) q.Dequeue(); }
    }
    public static double Of(uint pid) {
        lock (frames) { Queue<long> q; if (!frames.TryGetValue(pid, out q) || q.Count < 5) return -1; long[] a = q.ToArray(); long last = a[a.Length - 1]; return DateTime.UtcNow.ToFileTimeUtc() - last > 30000000 || last <= a[0] ? -1 : (a.Length - 1) * 1e7 / (last - a[0]); }
    }
    public static double Now() { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return Of(pid); }
    public static Screen Front() { return Screen.FromHandle(GetForegroundWindow()); }
    struct Box { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Box r);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr w, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr w, System.Text.StringBuilder s, int n);
    // A window without a title bar over the whole screen, but not the desktop itself
    public static bool FullScreen() {
        IntPtr w = GetForegroundWindow(); Box b; if (w == IntPtr.Zero || !GetWindowRect(w, out b) || (GetWindowLongW(w, -16) & 0xC00000) == 0xC00000) return false;
        System.Text.StringBuilder c = new System.Text.StringBuilder(64); GetClassNameW(w, c, 64); string n = c.ToString(); if (n == "Progman" || n == "WorkerW" || n.StartsWith("Windows.UI") || n == "XamlExplorerHostIslandWindow") return false;
        Rectangle s = Screen.FromHandle(w).Bounds; return b.L <= s.Left && b.T <= s.Top && b.R >= s.Right && b.B >= s.Bottom;
    }
}

// A window that is always on top, never takes focus and lets every click through.
class Glass : Form {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint f);
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8000000 | 8; return c; } }
    protected override bool ShowWithoutActivation { get { return true; } }
    public Glass(double opacity) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Look.Glass; Opacity = opacity; DoubleBuffered = true; AutoScaleMode = AutoScaleMode.None; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Look.Corners(Handle); }
    protected void Place(int x, int y, int w, int h) { SetWindowPos(Handle, new IntPtr(-1), x, y, w, h, 0x10); }
}
// Every value has its own fixed place, so nothing jumps when a number gets shorter or longer
class Overlay : Glass {
    class Part { public string Name, A, B; public Color Ca, Cb; public int W; }
    readonly List<Part> parts = new List<Part>(); string right = "";
    public Overlay() : base(0.88) { }
    void Add(string name, string a, Color ca, string b, Color cb, int w) { Part p = new Part(); p.Name = name; p.A = a; p.Ca = ca; p.B = b; p.Cb = cb; p.W = w; parts.Add(p); }
    public void Update(Snapshot s, string mode, double fps) {
        parts.Clear(); if (fps > 0) Add("FPS", fps.ToString("0"), Look.GlassText, "", Look.GlassText, 64);
        Add("CPU", s.CpuW < 0 ? "--" : (s.Cut ? "CUT " : "") + s.CpuW.ToString("0") + " W", s.Cut ? Look.GlassCrit : Look.GlassText, s.CpuT < 0 ? "" : s.CpuT + "°", Look.GlassTone(s.CpuT, Unlocker.CpuWarm, Unlocker.CpuStop), 138);
        if (s.GpuOff) Add("GPU", "off", Look.GlassText, "", Look.GlassText, 112); else Add("GPU", s.GpuW.ToString("0") + " W", Look.GlassText, s.GpuT + "°", Look.GlassTone(s.GpuT, Unlocker.GpuWarm, Unlocker.GpuStop), 112); if (s.Mem > 0) Add("Memory", s.Mem.ToString("0") + "°", Look.GlassTone(s.Mem, Unlocker.MemWarm, Unlocker.MemStop), "", Look.GlassText, 92);
        right = s.Unlock == "open" && s.CpuGoal < s.CpuWant ? "CPU held at " + s.CpuGoal + " W" : mode;
        int w = Look.Px(28 + 122); foreach (Part p in parts) w += Look.Px(p.W + 16); Rectangle r = Fps.Front().Bounds; Place(r.X + Look.Px(12), r.Y + Look.Px(12), w, Look.Px(36)); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; int x = Look.Px(14), h = Height;
        foreach (Part p in parts) {
            int at = x; if (p.Name == "FPS") { Look.Write(g, p.A, new Rectangle(at, 0, Look.Px(40), h), 18, true, p.Ca, Look.Left); at += Look.Wide(p.A, 18, true) + Look.Px(5); Look.Write(g, p.Name, new Rectangle(at, Look.Px(2), Look.Px(30), h), 12, false, Look.GlassDim, Look.Left); }
            else {
                Look.Write(g, p.Name, new Rectangle(at, 0, Look.Px(60), h), 14, false, Look.GlassDim, Look.Left); at += Look.Wide(p.Name, 14, false) + Look.Px(8); Look.Write(g, p.A, new Rectangle(at, 0, Look.Px(90), h), 14, true, p.Ca, Look.Left);
                at += Look.Wide(p.A, 14, true) + Look.Px(8); if (p.B != "") Look.Write(g, p.B, new Rectangle(at, 0, Look.Px(40), h), 14, true, p.Cb, Look.Left);
            }
            x += Look.Px(p.W + 16);
        }
        Look.Write(g, right, new Rectangle(x, 0, Width - Look.Px(14) - x, h), 14, false, Look.GlassDim, Look.Right);
    }
}
// For switches made without the window, two seconds in the lower middle of the screen: all three modes with the new one marked, or a short text
class Toast : Glass {
    string[] big = { "" }, small = { "" }; int pick = -1; readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
    public Toast() : base(0.94) { t.Interval = 2000; t.Tick += delegate { t.Stop(); Hide(); }; }
    public void Say(string a, string b) { Put(new string[] { a }, new string[] { b }, -1, 300); }
    public void Modes(string[] names, string[] subs, int now) { Put(names, subs, now, 420); }
    void Put(string[] a, string[] b, int now, int wide) {
        big = a; small = b; pick = now; Rectangle r = Fps.Front().Bounds; int w = Look.Px(wide), h = Look.Px(72); if (!Visible) Show(); Place(r.X + (r.Width - w) / 2, r.Bottom - h - Look.Px(120), w, h); Invalidate(); t.Stop(); t.Start();
    }
    protected override void OnPaint(PaintEventArgs e) {
        int m = Look.Px(6), gap = Look.Px(2), w = (Width - 2 * m - gap * (big.Length - 1)) / big.Length;
        for (int i = 0; i < big.Length; i++) {
            Rectangle r = new Rectangle(m + i * (w + gap), m, w, Height - 2 * m); bool on = i == pick, one = big.Length == 1; if (on) Look.Fill(e.Graphics, r, 8, Look.GlassText); int top = small[i] == "" ? (r.Height - Look.Px(21)) / 2 : (r.Height - Look.Px(38)) / 2;
            Look.Write(e.Graphics, big[i], new Rectangle(r.X, r.Y + top, r.Width, Look.Px(21)), 15, true, on ? Look.Glass : one ? Look.GlassText : Look.GlassDim, Look.Middle); Look.Write(e.Graphics, small[i], new Rectangle(r.X, r.Y + top + Look.Px(21), r.Width, Look.Px(17)), 12, false, on ? Look.Glass : Look.GlassDim, Look.Middle);
        }
    }
}

// Refresh rate of the built-in screen. The change is a temporary one: Windows keeps its own setting and returns to it by itself after a restart.
public static class Panel {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort Spec, Driver, Size, Extra; public uint Fields; public int X, Y; public uint Orient, Fixed; public short Color, Duplex, YRes, TT, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public ushort Log; public uint Bpp, W, H, Flags, Hz, A, B, C, D, E, F, G, I;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Dev {
        public uint Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint State;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint i, ref Dev d, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int i, ref Mode m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, ref Mode m, IntPtr w, uint f, IntPtr p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string dev, IntPtr m, IntPtr w, uint f, IntPtr p);
    static Mode New() { Mode m = new Mode(); m.Size = (ushort)Marshal.SizeOf(typeof(Mode)); return m; }
    // The screen that Windows calls "internal", or null while it is off (lid closed, external monitor only)
    static string Find() {
        List<string> inside = new List<string>();
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\wmi", "SELECT InstanceName, VideoOutputTechnology FROM WmiMonitorConnectionParams WHERE Active = TRUE")) foreach (ManagementObject o in s.Get()) { uint t = Convert.ToUInt32(o["VideoOutputTechnology"]); if (t == 0x80000000 || t == 11 || t == 6) inside.Add(Convert.ToString(o["InstanceName"]).Split(new char[] { '_' })[0].ToUpperInvariant()); }
        for (uint i = 0; i < 16; i++) {
            Dev a = new Dev(); a.Size = (uint)Marshal.SizeOf(typeof(Dev)); if (!EnumDisplayDevicesW(null, i, ref a, 0)) break; if ((a.State & 1) == 0) continue;
            Dev m = new Dev(); m.Size = a.Size; if (!EnumDisplayDevicesW(a.Name, 0, ref m, 1)) continue; string id = m.Id.Replace('#', '\\').ToUpperInvariant(); foreach (string s in inside) if (id.Contains(s)) return a.Name;
        }
        return null;
    }
    static bool Nvidia(Dev a) { return a.Id.ToUpperInvariant().Contains("VEN_10DE"); }
    // Whether any screen in use runs on the NVIDIA GPU, or only the given one
    public static bool OnNvidia(string only = null) {
        for (uint i = 0; i < 16; i++) { Dev a = new Dev(); a.Size = (uint)Marshal.SizeOf(typeof(Dev)); if (!EnumDisplayDevicesW(null, i, ref a, 0)) break; if ((a.State & 1) != 0 && (only == null || a.Name == only) && Nvidia(a)) return true; } return false;
    }
    // Whether a screen would be left without NVIDIA
    public static bool OnIntel() {
        for (uint i = 0; i < 16; i++) { Dev a = new Dev(); a.Size = (uint)Marshal.SizeOf(typeof(Dev)); if (!EnumDisplayDevicesW(null, i, ref a, 0)) break; if ((a.State & 1) != 0 && a.Id.ToUpperInvariant().Contains("VEN_8086")) return true; } return false;
    }
    // The GPU the laptop's own screen hangs on: 1 = NVIDIA, 0 = Intel, -1 = the screen is off
    public static int Wired() { string d = Find(); return d == null ? -1 : OnNvidia(d) ? 1 : 0; }
    public static int Rate() { string d = Find(); Mode m = New(); return d != null && EnumDisplaySettingsW(d, -1, ref m) ? (int)m.Hz : -1; }
    public static bool To60() {
        string d = Find(); Mode now = New(); if (d == null || !EnumDisplaySettingsW(d, -1, ref now)) return false; if (now.Hz <= 60) return true;
        bool has = false; Mode m = New(); for (int i = 0; EnumDisplaySettingsW(d, i, ref m); i++) has |= m.W == now.W && m.H == now.H && m.Hz == 60; if (!has) return false;
        now.Hz = 60; now.Fields = 0x400000 | 0x80000 | 0x100000; return ChangeDisplaySettingsExW(d, ref now, IntPtr.Zero, 0, IntPtr.Zero) == 0;
    }
    public static bool Back() { string d = Find(); return d != null && ChangeDisplaySettingsExW(d, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero) == 0; }
}
}
