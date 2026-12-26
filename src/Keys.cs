// The laptop's own special keys. No GIGABYTE software needed: the keyboard sends a message of its own for each of them (report 4 on page FF02).
// Measured on the A16 CVH: GiMATE key 0x91, Fn+GiMATE 0x93, Fn+F7 0x84. Fn+F9 is 0x81 and also presses the touchpad shortcut of Windows, so it stays what it
// is. The Fn key by itself is an ordinary F20 and is never looked at.
using System; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

namespace A16 {
class LaptopKey {
    [StructLayout(LayoutKind.Sequential)] struct Reg { public ushort Page, Usage; public uint Flags; public IntPtr W; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Reg[] r, uint n, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, byte[] b, ref uint n, uint head);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfoW(IntPtr h, uint cmd, StringBuilder s, ref uint n);
    const byte Report = 4, GiMate = 0x91, FnGiMate = 0x93, FnF7 = 0x84;
    public event Action Window, Overlay, Mode;
    // Only asks for the special-key channel of the laptop's keyboard: ordinary typing never reaches the app
    public bool Open(IntPtr w) { Reg r = new Reg(); r.Page = 0xFF02; r.Usage = 1; r.Flags = 0x100; r.W = w; return RegisterRawInputDevices(new Reg[] { r }, 1, (uint)Marshal.SizeOf(typeof(Reg))); }
    public void Code(byte code) { Action a = code == GiMate ? Window : code == FnGiMate ? Overlay : code == FnF7 ? Mode : null; if (a != null) a(); }
    static bool Laptop(IntPtr dev) { uint n = 300; StringBuilder s = new StringBuilder(300); GetRawInputDeviceInfoW(dev, 0x20000007, s, ref n); return s.ToString().ToUpperInvariant().Contains("VID_0414&PID_8104"); }
    public void Message(ref Message m) {
        if (m.Msg != 0xFF) return; uint n = 0, head = (uint)(8 + 2 * IntPtr.Size); GetRawInputData(m.LParam, 0x10000003, null, ref n, head); if (n < head + 12 || n > 4096) return;
        byte[] d = new byte[n]; if (GetRawInputData(m.LParam, 0x10000003, d, ref n, head) != d.Length || BitConverter.ToInt32(d, 0) != 2 || !Laptop((IntPtr)BitConverter.ToInt64(d, 8))) return;
        int size = BitConverter.ToInt32(d, (int)head), count = BitConverter.ToInt32(d, (int)head + 4), at = (int)head + 8; for (int i = 0; i < count && at + 4 <= d.Length; i++, at += size) if (d[at] == Report) Code(d[at + 3]);
    }
}
}
