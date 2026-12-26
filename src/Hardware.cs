// Hardware access for the GIGABYTE GAMING A16 CVH: firmware (ACPI-WMI), CPU power limit (PawnIO), NVIDIA driver (NVML, NVAPI), battery.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Management; using System.Runtime.InteropServices; using System.Threading; using System.Xml;

namespace A16 {
public static class Firmware {
    [DllImport("advapi32.dll")] static extern uint WmiOpenBlock(ref Guid g, uint access, out IntPtr h);
    [DllImport("advapi32.dll")] static extern uint WmiCloseBlock(IntPtr h);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint WmiExecuteMethodW(IntPtr h, string inst, uint id, uint inLen, byte[] inBuf, ref uint outLen, byte[] outBuf);
    const string GET = "ABBC0F6F-8EA1-11D1-00A0-C90629100000", SET = "ABBC0F75-8EA1-11D1-00A0-C90629100000";
    static bool Call(string guid, uint id, byte value, out long result) {
        result = -1; Guid g = new Guid(guid); IntPtr h;
        if (WmiOpenBlock(ref g, 0x10, out h) != 0) return false;
        try {
            byte[] o = new byte[256]; uint n = 256;
            if (WmiExecuteMethodW(h, @"ACPI\PNP0C14\DCK_0", id, 1, new byte[] { value }, ref n, o) != 0) return false;
            ulong v = 0; for (int i = (int)Math.Min(n, 8u) - 1; i >= 0; i--) v = (v << 8) | o[i];
            result = (long)v; return true;
        } finally { WmiCloseBlock(h); }
    }
    public static long Get(uint id) { long v; return Call(GET, id, 0, out v) ? v : -1; }
    public static bool Set(uint id, byte value) { long v; return Call(SET, id, value, out v); }
    static void Must(uint id, byte value) { if (!Set(id, value)) throw new Exception("firmware command " + id + " failed"); }

    public static long CpuTemp() { return Get(225); }
    public static long Fan1() { return Get(228); }
    public static long Fan2() { return Get(229); }

    // GIGABYTE's own performance levels, with the same commands GiMATE sends: 0 = Silent, 1 = Balance, 2 = Turbo. Fans are automatic in all three.
    // 237 tells the firmware (GPU power, Dynamic Boost), 113 and 87 pick the controller's gaming or quiet table (CPU power, fans).
    public static bool Level(int n) {
        if (n < 0 || n > 2) return false;
        bool ok = Set(237, (byte)n) & Set(103, 0) & Set(106, 0) & Set(113, (byte)(n == 2 ? 1 : 0)) & Set(87, (byte)(n == 0 ? 1 : 0)); if (ok) manual = false;
        return ok && Get(113) == (n == 2 ? 1 : 0) && Get(87) == (n == 0 ? 1 : 0);
    }

    // Fans. Manual mode on this laptop only gives full speed: 40 to 100 was measured to spin exactly the same.
    // Speeds are sent before manual mode is switched on, so the fans never stop.
    static bool manual;
    public static bool FansManual { get { return manual; } }
    public static void FansFull() { manual = true; Must(107, 229); Must(71, 229); Must(113, 0); Must(103, 1); Must(106, 1); }
    public static bool FansAuto() {
        bool a = Set(106, 0), b = Set(103, 0), c = Set(113, 1);
        if (a && b && c) manual = false;
        return a && b && c;
    }

    // NVIDIA Dynamic Boost. With it on, this laptop takes the GPU down to 55 W whenever the CPU is busy; with it off the GPU keeps 70 W.
    // The firmware reports 1 = off, but is set with 0 = off.
    public static bool BoostIsOff() { return Get(231) == 1; }
    public static bool SetBoost(bool on) { return Set(231, (byte)(on ? 1 : 0)) && BoostIsOff() != on; }

    // GPU modes, found in GiMATE's service and in the BIOS. 235: 2 = the laptop can switch its GPUs. 230 = which GPU the laptop screen hangs on, read by the BIOS at
    // the next start: 1 = NVIDIA only, 0 or 2 = both. 81 = NVIDIA power: 3 = off, 4 = on. The BIOS remembers "off" over a restart
    public static int Mux() { long v = Get(230); return Get(235) == 2 && v >= 0 && v <= 2 ? (int)v : -1; }
    public static bool SetMux(bool nvidia) { return Set(230, (byte)(nvidia ? 1 : 0)) && Mux() == (nvidia ? 1 : 0); }
    public static bool GpuPower(bool on) { return Set(81, (byte)(on ? 4 : 3)); }

    struct Power { public byte Line, Flag, Percent, Status; public int Left, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power p);
    public static bool OnMains() { Power p; return GetSystemPowerStatus(out p) && p.Line == 1; }

    // Battery charge limit: 100 = policy (4 = custom), 101 = percent
    public static long ChargePolicy() { return Get(100); }
    public static long ChargeLimit() { return Get(101); }
    public static bool SetCharge(bool on, int percent) {
        if (!on) return Set(100, 0) && Get(100) == 0;
        if (percent < 60 || percent > 100) throw new ArgumentOutOfRangeException("percent");
        return Set(101, (byte)percent) && Set(100, 4) && Get(100) == 4 && Get(101) == percent;
    }
}

public static class CpuPower {
    const string D = @"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(D)] static extern int pawnio_open(out IntPtr h);
    [DllImport(D)] static extern int pawnio_load(IntPtr h, byte[] b, IntPtr n);
    [DllImport(D)] static extern int pawnio_execute(IntPtr h, [MarshalAs(UnmanagedType.LPStr)] string f, ulong[] i, IntPtr ni, ulong[] o, IntPtr no, out IntPtr r);
    public const ulong Factory = 0x0042829000DF8230;      // this laptop's own value: 70 W / 82 W
    static IntPtr h; static bool open, on; static ulong old;
    public static bool Ready { get { return open; } }
    public static void Open(string module) {
        int r = pawnio_open(out h); if (r < 0) throw new Exception("PawnIO 0x" + r.ToString("X"));
        byte[] b = File.ReadAllBytes(module); r = pawnio_load(h, b, (IntPtr)b.Length); if (r < 0) throw new Exception("PawnIO module 0x" + r.ToString("X"));
        old = Read(); if ((old >> 63) != 0) throw new Exception("the CPU limit is locked");
        open = true;
        // Left low by a guard or app that was killed: go back to the factory value
        if ((old & 0x7FFF) < 60 * 8 || ((old >> 32) & 0x7FFF) < 80 * 8) { old = Factory; Write(old); }
    }
    // For the compatibility report: the limit the laptop came with, without ever writing. Open() may write, so other laptops must not get there
    public static ulong Peek(string module) {
        if (open) return old; if (peek == IntPtr.Zero) { IntPtr p; if (pawnio_open(out p) < 0) throw new IOException(); byte[] b = File.ReadAllBytes(module); if (pawnio_load(p, b, (IntPtr)b.Length) < 0) throw new IOException(); peek = p; }
        ulong[] o = new ulong[1]; IntPtr n; if (pawnio_execute(peek, "ioctl_read_msr", new ulong[] { 0x610 }, (IntPtr)1, o, (IntPtr)1, out n) < 0) throw new IOException(); return o[0];
    }
    static IntPtr peek;
    static ulong Msr(ulong id) { ulong[] o = new ulong[1]; IntPtr n; int r = pawnio_execute(h, "ioctl_read_msr", new ulong[] { id }, (IntPtr)1, o, (IntPtr)1, out n); if (r < 0) throw new Exception("reading the CPU limit failed"); return o[0]; }
    static ulong Read() { return Msr(0x610); }
    // What the CPU itself says is holding it back right now: bit 11 = short-term power limit (PL2), bit 10 = long-term (PL1), bit 1 = heat
    public static int Reason() { return open ? (int)(Msr(0x64F) & 0xFFFF) : -1; }
    // Average package power since the previous call, from the CPU's energy counter
    static uint lastE; static long lastT; static double unit;
    public static double Watts() {
        if (!open) return -1;
        if (unit == 0) unit = 1.0 / (1 << (int)((Msr(0x606) >> 8) & 31));
        uint e = (uint)Msr(0x611); long t = Stopwatch.GetTimestamp(); double s = (t - lastT) / (double)Stopwatch.Frequency, w = lastT == 0 || s < 0.2 || s > 30 ? -1 : unchecked(e - lastE) * unit / s;
        lastE = e; lastT = t; return w;
    }
    static bool Write(ulong v) { IntPtr n; return pawnio_execute(h, "ioctl_write_msr", new ulong[] { 0x610, v }, (IntPtr)2, new ulong[0], IntPtr.Zero, out n) >= 0; }
    public static ulong With(ulong v, int watts) { ulong p = (ulong)watts * 8; return (v & ~0x7FFF00007FFFUL) | p | (p << 32); }
    public static double Limit() { return (Read() & 0x7FFF) / 8.0; }
    public static ulong Raw() { return Read(); }
    public static void Set(int watts) {
        if (watts < 20 || watts > 70) throw new ArgumentOutOfRangeException("watts");
        on = true;
        if (!Write(With(old, watts)) || (Read() & 0x7FFF) != (ulong)watts * 8) { Restore(); throw new Exception("the CPU limit was not accepted"); }
    }
    public static bool Restore() { if (!open || !on) return true; bool ok = Write(old) && Read() == old; if (ok) on = false; return ok; }
}

// The laptop's own controller (EC): board temperatures, and the switch for its thermal rule.
// Reads any byte (0x80). Writes (0x81) exactly one bit: 0xAB bit 3, see SetRule. Uses PawnIO's signed LpcACPIEC module.
public static class Board {
    const string D = @"C:\Program Files\PawnIO\PawnIOLib.dll";
    [DllImport(D)] static extern int pawnio_open(out IntPtr h);
    [DllImport(D)] static extern int pawnio_load(IntPtr h, byte[] b, IntPtr n);
    [DllImport(D)] static extern int pawnio_execute(IntPtr h, [MarshalAs(UnmanagedType.LPStr)] string f, ulong[] i, IntPtr ni, ulong[] o, IntPtr no, out IntPtr r);
    static IntPtr h; static bool open, loaded; static int fails;
    public static bool Ready { get { return open; } }
    static int In(ulong port) { ulong[] o = new ulong[1]; IntPtr n; return pawnio_execute(h, "ioctl_pio_read", new ulong[] { port }, (IntPtr)1, o, (IntPtr)1, out n) < 0 ? -1 : (int)(o[0] & 0xFF); }
    static bool Out(ulong port, byte v) { IntPtr n; return pawnio_execute(h, "ioctl_pio_write", new ulong[] { port, v }, (IntPtr)2, new ulong[0], IntPtr.Zero, out n) >= 0; }
    static bool Wait(int mask, int want) { Stopwatch s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < 25) { int v = In(0x66); if (v >= 0 && (v & mask) == want) return true; } return false; }
    static int One(byte address) { return Wait(3, 0) && Out(0x66, 0x80) && Wait(2, 0) && Out(0x62, address) && Wait(1, 1) ? In(0x62) : -1; }
    static int[] Bytes(params byte[] a) {
        int[] r = new int[a.Length]; for (int i = 0; i < r.Length; i++) r[i] = -1;
        using (Mutex m = new Mutex(false, @"Global\Access_EC")) {          // shared with HWiNFO and similar tools
            bool got; try { got = m.WaitOne(200); } catch (AbandonedMutexException) { got = true; }
            if (!got) return r;
            try { for (int i = 0; i < a.Length; i++) if ((r[i] = One(a[i])) < 0) break; } finally { m.ReleaseMutex(); }
        }
        return r;
    }
    // For the compatibility report: reads bytes, also on laptops the app does not control. "loaded" stays false there, so SetRule keeps refusing
    public static int[] Peek(string module, params byte[] a) {
        if (!loaded && !peek) { if (pawnio_open(out h) < 0) throw new IOException(); byte[] b = File.ReadAllBytes(module); if (pawnio_load(h, b, (IntPtr)b.Length) < 0) throw new IOException(); peek = true; }
        return Bytes(a);
    }
    static bool peek;
    // Only used if known values (CPU and GPU temperature, charge limit) read the same this way as through the firmware
    public static bool Open(string module) {
        int r = pawnio_open(out h); if (r < 0) return false;
        byte[] b = File.ReadAllBytes(module); if (pawnio_load(h, b, (IntPtr)b.Length) < 0) return false; loaded = true;
        for (int i = 0; i < 4 && !open; i++) {
            long c = Firmware.CpuTemp(), g = Firmware.Get(226), l = Firmware.ChargeLimit(); int[] v = Bytes(0xB0, 0xB4, 0x05);
            open = c > 0 && g > 0 && v[2] >= 0 && Math.Abs(c - v[0]) <= 8 && Math.Abs(g - v[1]) <= 3 && l == v[2]; if (!open) Thread.Sleep(300);
        }
        return open;
    }
    // The firmware's thermal rule cuts the CPU to 25 W once the GPU reaches 76 to 78 C or a board sensor 64 C, and holds it until about 10 C less.
    // It runs only while 0xAB bit 3 is set; the firmware's own manual fan code clears the same bit. While it is off the fans keep the speed they
    // had, so the app has to watch the temperatures (see Unlocker). A fan mode change or a restart switches it on again.
    const byte RuleAt = 0xAB, RuleBit = 8;
    // 1 = on (as the laptop came), 0 = off, -1 = not readable
    public static int Rule() { if (!loaded) return -1; int v = Bytes(RuleAt)[0]; return v < 0 ? -1 : (v & RuleBit) != 0 ? 1 : 0; }
    public static bool SetRule(bool on) {
        if (!loaded) return false;
        using (Mutex m = new Mutex(false, @"Global\Access_EC")) {
            bool got; try { got = m.WaitOne(1500); } catch (AbandonedMutexException) { got = true; }
            if (!got) return false;
            try {
                for (int i = 0; i < 4; i++) {
                    int v = One(RuleAt); if (v < 0) { Thread.Sleep(5); continue; }
                    if (!on && (v & ~RuleBit) != 0) return false;           // never seen on this laptop, so better not touched
                    int want = on ? v | RuleBit : v & ~RuleBit; if (v == want) return true;
                    if (Wait(3, 0) && Out(0x66, 0x81) && Wait(2, 0) && Out(0x62, RuleAt) && Wait(2, 0) && Out(0x62, (byte)want)) Wait(2, 0);
                    if (One(RuleAt) == want) return true; Thread.Sleep(5);
                }
            } finally { m.ReleaseMutex(); }
        }
        return false;
    }
    // What the controller itself runs: 1 = Silent, 0 = Balance, 2 = Turbo, 12 = full fans
    public static int FanMode() { return loaded ? Bytes(0x2C)[0] : -1; }
    static int Sane(int v) { return v >= 10 && v <= 120 ? v : -1; }
    // EST1, EST2, SKTB in degrees C, -1 where a reading failed
    public static int[] Temps() {
        if (!open) return new int[] { -1, -1, -1 };
        int[] v = Bytes(0xB6, 0xB7, 0xB3); if (v[2] < 0) { if (++fails >= 20) open = false; } else fails = 0;
        return new int[] { Sane(v[0]), Sane(v[1]), Sane(v[2]) };
    }
}

public static class Gpu {
    const string N = "nvml.dll";
    [DllImport(N)] static extern int nvmlInit_v2();
    [DllImport(N)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport(N)] static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint t);
    [DllImport(N)] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
    [DllImport(N)] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint mw);
    [DllImport(N)] static extern int nvmlDeviceGetClockInfo(IntPtr d, int type, out uint mhz);
    [DllImport(N)] static extern int nvmlDeviceGetMaxClockInfo(IntPtr d, int type, out uint mhz);
    [DllImport(N)] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr d, uint min, uint max);
    [DllImport(N)] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr d);
    [DllImport(N)] static extern int nvmlDeviceResetMemoryLockedClocks(IntPtr d);
    static IntPtr dev; static bool clockSet;
    // True while the NVIDIA GPU has no power or is being switched. Limits then count as removed, since the driver forgets them
    public static volatile bool Off;
    // An open driver library would keep Windows from removing the GPU
    [DllImport(N)] static extern int nvmlShutdown();
    public static void Close() { Off = true; nvmlShutdown(); dev = IntPtr.Zero; clockSet = false; }
    static uint U(int r, uint v) { return r == 0 ? v : 0; }
    public static void Open() {
        int r = nvmlInit_v2(); if (r == 0) r = nvmlDeviceGetHandleByIndex_v2(0, out dev);
        if (r != 0) throw new Exception("NVIDIA driver not available (code " + r + ")"); Off = false;
    }
    // Throws instead of returning 0: a missing temperature must not look like a cold GPU
    public static int Temp() { uint v; int r = nvmlDeviceGetTemperature(dev, 0, out v); if (r != 0) throw new Exception("GPU temperature not readable (code " + r + ")"); return (int)v; }
    public static double Watts() { uint v; return U(nvmlDeviceGetPowerUsage(dev, out v), v) / 1000.0; }
    public static double PowerLimit() { uint v; return U(nvmlDeviceGetEnforcedPowerLimit(dev, out v), v) / 1000.0; }
    [DllImport(N)] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr d, out uint mw);
    [DllImport(N)] static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr d, out uint min, out uint max);
    [DllImport(N, CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetVbiosVersion(IntPtr d, System.Text.StringBuilder s, uint n);
    // Default, lowest and highest power limit of this card, or null
    public static double[] Limits() { uint d, a, b; return nvmlDeviceGetPowerManagementDefaultLimit(dev, out d) != 0 || nvmlDeviceGetPowerManagementLimitConstraints(dev, out a, out b) != 0 ? null : new double[] { d / 1000.0, a / 1000.0, b / 1000.0 }; }
    public static string Bios() { System.Text.StringBuilder s = new System.Text.StringBuilder(64); return nvmlDeviceGetVbiosVersion(dev, s, 64) == 0 ? s.ToString() : "not readable"; }
    public static int Clock() { uint v; return (int)U(nvmlDeviceGetClockInfo(dev, 0, out v), v); }
    public static int MemClock() { uint v; return (int)U(nvmlDeviceGetClockInfo(dev, 2, out v), v); }
    public static int MaxClock() { uint v; return (int)U(nvmlDeviceGetMaxClockInfo(dev, 0, out v), v); }
    public static void LimitClock(int mhz) { int r = nvmlDeviceSetGpuLockedClocks(dev, 210, (uint)mhz); if (r != 0) throw new Exception("GPU clock limit failed (code " + r + ")"); clockSet = true; }
    public static bool FreeClock() { if (Off) return true; bool ok = nvmlDeviceResetGpuLockedClocks(dev) == 0; if (ok) clockSet = false; return ok; }
    // Older versions of this app also limited the memory clock
    public static bool FreeMem() { return Off || nvmlDeviceResetMemoryLockedClocks(dev) == 0; }
    public static bool Limited { get { return clockSet; } }

    // Clock boost: more MHz at the same power. The driver forgets it at a restart
    [StructLayout(LayoutKind.Sequential)] struct Shift { public uint Version, Type, State; public int MHz, Min, Max; }
    [DllImport(N)] static extern int nvmlDeviceGetClockOffsets(IntPtr d, ref Shift s);
    [DllImport(N)] static extern int nvmlDeviceSetClockOffsets(IntPtr d, ref Shift s);
    static Shift Core(int mhz) { Shift s = new Shift(); s.Version = (uint)(Marshal.SizeOf(typeof(Shift)) | (1 << 24)); s.MHz = mhz; return s; }
    public static int Boost() { try { Shift s = Core(0); return nvmlDeviceGetClockOffsets(dev, ref s) == 0 ? s.MHz : 0; } catch (EntryPointNotFoundException) { return 0; } }
    public static bool SetBoost(int mhz) {
        if (mhz < 0 || mhz > 200) return false; if (Off) return true; if (Boost() == mhz) return true;
        try { Shift s = Core(mhz); return nvmlDeviceSetClockOffsets(dev, ref s) == 0 && Math.Abs(Boost() - mhz) <= 15; } catch (EntryPointNotFoundException) { return false; }
    }
}

// GPU memory temperature straight from the NVIDIA driver, so HWiNFO is not needed. No admin rights needed either.
public static class GpuMemory {
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int InitFn();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int EnumFn([Out] IntPtr[] h, out int n);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ThermFn(IntPtr h, IntPtr p);
    const int Size = 168, MemoryIndex = 10;
    static IntPtr gpu, buf; static ThermFn therm;
    static T Fn<T>(uint id) where T : class { IntPtr p = Query(id); return p == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
    public static bool Open() {
        try {
            InitFn init = Fn<InitFn>(0x0150E828); EnumFn en = Fn<EnumFn>(0xE5AC921F); therm = Fn<ThermFn>(0x65FE3AAD);
            IntPtr[] h = new IntPtr[64]; int n;
            if (init == null || en == null || therm == null || init() != 0 || en(h, out n) != 0 || n < 1) { therm = null; return false; }
            gpu = h[0]; if (buf == IntPtr.Zero) buf = Marshal.AllocHGlobal(Size); return Temp() > 0;
        } catch { therm = null; return false; }
    }
    public static void Close() { if (therm == null) return; therm = null; try { InitFn unload = Fn<InitFn>(0xD22BDD7E); if (unload != null) unload(); } catch { } }
    // Degrees C, or -1 if the driver does not give a believable value
    public static double Temp() {
        if (therm == null) return -1;
        for (int i = 0; i < Size; i += 4) Marshal.WriteInt32(buf, i, 0);
        Marshal.WriteInt32(buf, 0, Size | (2 << 16)); Marshal.WriteInt32(buf, 4, 0xFFF);
        if (therm(gpu, buf) != 0) return -1;
        double t = Marshal.ReadInt32(buf, 8 + MemoryIndex * 4) / 256.0;
        return t > 5 && t < 125 ? t : -1;
    }
}

// Turns the NVIDIA GPU off and on, in the order of GiMATE's service: driver libraries closed, NVIDIA's own service stopped, the BIOS command, then Windows looks for devices.
// Both take some seconds. The caller makes sure that a screen on the Intel GPU is left.
public static class GpuPower {
    const string Service = "NVDisplay.ContainerLocalSystem";
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint n, string filter, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filter, char[] b, uint n, uint flags);
    // Whether Windows has the NVIDIA GPU right now, also while its driver is still starting
    public static bool Present() {
        const string display = "{4d36e968-e325-11ce-bfc1-08002be10318}"; uint n;      // 0x300 = this class, connected devices only
        if (CM_Get_Device_ID_List_SizeW(out n, display, 0x300) != 0) throw new Exception("Windows did not list the GPUs"); char[] b = new char[n + 1];
        if (CM_Get_Device_ID_ListW(display, b, n, 0x300) != 0) throw new Exception("Windows did not list the GPUs"); return new string(b).ToUpperInvariant().Contains("VEN_10DE");
    }
    // The BIOS keeps "off" over a restart and cannot be asked, so a file remembers it. "NVIDIA only" together with a stored "off" would start with a dark screen
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static string mark; public static void Remember(string data) {
        // A GPU that is there after a restart shows that no "off" is stored, whatever the file says
        mark = Path.Combine(data, "gpu-off.txt"); if (Stored && Present() && File.GetLastWriteTimeUtc(mark) < DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64())) File.Delete(mark);
    }
    public static bool Stored { get { return File.Exists(mark); } }
    static bool Wait(bool present, int seconds) { for (int i = 0; i < seconds * 4; i++) { if (Present() == present) return true; Thread.Sleep(250); } return false; }
    static void Scan() { ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), "/scan-devices"); i.CreateNoWindow = true; i.UseShellExecute = false; using (Process p = Process.Start(i)) p.WaitForExit(15000); }
    static void Container(bool run) {
        try { using (System.ServiceProcess.ServiceController s = new System.ServiceProcess.ServiceController(Service)) { if (run == (s.Status == System.ServiceProcess.ServiceControllerStatus.Running)) return; if (run) s.Start(); else s.Stop(); s.WaitForStatus(run ? System.ServiceProcess.ServiceControllerStatus.Running : System.ServiceProcess.ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8)); } } catch { }
    }
    // False = Windows or a program kept it. The BIOS still has "off" stored then, and it must stay: see TurnOn
    public static bool TurnOff() {
        File.WriteAllText(mark, "off"); Container(false); Thread.Sleep(500);
        for (int i = 0; i < 2; i++) { if (!Firmware.GpuPower(false)) break; if (Wait(false, 3)) return true; Scan(); if (Wait(false, 2)) return true; }
        Container(true); return false;
    }
    // Never sent to a GPU that is running: the BIOS would reset its PCI registers under the driver, and Windows could crash
    public static bool TurnOn() {
        if (Present()) { Container(true); return true; } bool ok = Firmware.GpuPower(true); if (ok) File.Delete(mark);
        // The driver needs about 7 seconds. The BIOS tells Windows about the GPU itself, the scan is for the case that this got lost
        if (!Wait(true, 7)) { Scan(); ok &= Wait(true, 8); } Container(true); return ok;
    }
}

public class BatteryInfo { public int Percent = -1, Cycles = -1; public double FullWh, DesignWh, RateW; public bool Ac, Charging; public double Health { get { return DesignWh > 0 ? 100 * FullWh / DesignWh : -1; } } }

public static class Wmi {
    static ManagementObject First(string scope, string query) {
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, query)) foreach (ManagementObject o in s.Get()) return o;
        return null;
    }
    static double Num(string scope, string query, string field) { using (ManagementObject o = First(scope, query)) return o == null || o[field] == null ? -1 : Convert.ToDouble(o[field]); }
    public static double CpuWatts() { double v = Num(@"root\cimv2", "SELECT Power FROM Win32_PerfFormattedData_PowerMeterCounter_EnergyMeter WHERE Name='RAPL_Package0_PKG'", "Power"); return v < 0 ? -1 : v / 1000; }
    static double baseGhz;
    public static double BaseGhz() { if (baseGhz <= 0) baseGhz = Num(@"root\cimv2", "SELECT MaxClockSpeed FROM Win32_Processor", "MaxClockSpeed") / 1000; return baseGhz; }
    public static double CpuGhz() { return BaseGhz() * Num(@"root\cimv2", "SELECT PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'", "PercentProcessorPerformance") / 100; }
    public static string Model() { using (ManagementObject o = First(@"root\cimv2", "SELECT Model FROM Win32_ComputerSystem")) return o == null ? "" : Convert.ToString(o["Model"]); }

    static double design = -1;
    static double DesignWh() {
        if (design >= 0) return design;
        design = 0; string f = Path.Combine(Path.GetTempPath(), "a16-battery-" + Guid.NewGuid().ToString("N") + ".xml");
        try {
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"), "/batteryreport /xml /output \"" + f + "\""); i.CreateNoWindow = true; i.UseShellExecute = false;
            using (Process p = Process.Start(i)) p.WaitForExit(15000);
            XmlDocument x = new XmlDocument(); x.Load(f);
            foreach (XmlNode n in x.GetElementsByTagName("DesignCapacity")) { double v; if (double.TryParse(n.InnerText, NumberStyles.Any, CultureInfo.InvariantCulture, out v) && v > 0) { design = v / 1000; break; } }
        } catch { } finally { try { File.Delete(f); } catch { } }
        return design;
    }
    public static BatteryInfo Battery() {
        BatteryInfo b = new BatteryInfo();
        try {
            b.FullWh = Num(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", "FullChargedCapacity") / 1000;
            b.Cycles = (int)Num(@"root\wmi", "SELECT CycleCount FROM BatteryCycleCount", "CycleCount");
            using (ManagementObject o = First(@"root\wmi", "SELECT * FROM BatteryStatus")) if (o != null) {
                b.Ac = (bool)o["PowerOnline"]; b.Charging = (bool)o["Charging"];
                b.RateW = (Convert.ToDouble(o["ChargeRate"]) - Convert.ToDouble(o["DischargeRate"])) / 1000;
                if (b.FullWh > 0) b.Percent = (int)Math.Min(100, Math.Round(Convert.ToDouble(o["RemainingCapacity"]) / 10 / b.FullWh));
            }
            b.DesignWh = DesignWh();
        } catch { }
        return b;
    }
}
}
