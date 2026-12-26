// The laptop's own GiMATE key. No GIGABYTE software needed: alone the key is an ordinary F20, together with Fn the keyboard sends a message of its own.
using System; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

namespace A16 {
class LaptopKey {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w, int id, uint mod, uint key);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Sequential)] struct Reg { public ushort Page, Usage; public uint Flags; public IntPtr W; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Reg[] r, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] b, ref uint n, uint head);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr h, uint cmd, StringBuilder s, ref uint n);
    const int Key = 0x83, Id = 1, HoldMs = 600; const byte Report = 4, WithFn = 0x91;
    public event Action Pressed, Held, Fn; readonly Timer t = new Timer(); DateTime down;
    public LaptopKey() { t.Interval = 30; t.Tick += delegate {
        bool still = (GetAsyncKeyState(Key) & 0x8000) != 0; double ms = (DateTime.UtcNow - down).TotalMilliseconds;
        if (still && ms < HoldMs) return; t.Stop(); Action a = still ? Held : Pressed; if (a != null) a(); }; }
    // Only asks for this one key and for the special-key channel of the laptop's keyboard (page FF02): ordinary typing never reaches the app
    public bool Open(IntPtr w) {
        Reg r = new Reg(); r.Page = 0xFF02; r.Usage = 1; r.Flags = 0x100; r.W = w;
        return RegisterHotKey(w, Id, 0x4000, Key) & RegisterRawInputDevices(new Reg[] { r }, 1, (uint)Marshal.SizeOf(typeof(Reg)));
    }
    static bool Laptop(IntPtr dev) { uint n = 300; StringBuilder s = new StringBuilder(300); GetRawInputDeviceInfoW(dev, 0x20000007, s, ref n); return s.ToString().ToUpperInvariant().Contains("VID_0414&PID_8104"); }
    public void Message(ref Message m) {
        if (m.Msg == 0x312 && m.WParam.ToInt32() == Id) { if (!t.Enabled) { down = DateTime.UtcNow; t.Start(); } return; }
        if (m.Msg != 0xFF) return; uint n = 0, head = (uint)(8 + 2 * IntPtr.Size); GetRawInputData(m.LParam, 0x10000003, null, ref n, head); if (n < head + 12 || n > 4096) return;
        byte[] d = new byte[n]; if (GetRawInputData(m.LParam, 0x10000003, d, ref n, head) != d.Length || BitConverter.ToInt32(d, 0) != 2 || !Laptop((IntPtr)BitConverter.ToInt64(d, 8))) return;
        int size = BitConverter.ToInt32(d, (int)head), count = BitConverter.ToInt32(d, (int)head + 4), at = (int)head + 8; for (int i = 0; i < count && at + 4 <= d.Length; i++, at += size) if (d[at] == Report && d[at + 3] == WithFn && Fn != null) Fn();
    }
}
}
