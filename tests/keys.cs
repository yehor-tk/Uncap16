using System; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using A16;
class F : Form { public LaptopKey K = new LaptopKey(); public string Log = ""; [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr e); static int bad;
    protected override void WndProc(ref Message m) { if (K != null) K.Message(ref m); base.WndProc(ref m); }
    static void Wait(int ms) { DateTime e = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < e) { Application.DoEvents(); Thread.Sleep(5); } }
    static void Key(byte k, byte sc, int ms) { keybd_event(k, sc, 0, IntPtr.Zero); Wait(ms); keybd_event(k, sc, 2, IntPtr.Zero); Wait(80); }
    void T(string name, string want, Action a) { Log = ""; a(); Wait(100); bool ok = Log.Trim() == want; if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "BAD  ") + name + ": [" + Log.Trim() + "]"); }
    static int Main() { F f = new F(); f.K.Window += delegate { f.Log += "window "; }; f.K.Overlay += delegate { f.Log += "overlay "; }; f.K.Mode += delegate { f.Log += "mode "; }; bool r = f.K.Open(f.Handle); if (!r) bad++; Console.WriteLine("registered " + r);
        f.T("GiMATE", "window", delegate { f.K.Code(0x91); }); f.T("Fn+GiMATE", "overlay", delegate { f.K.Code(0x93); }); f.T("Fn+F7", "mode", delegate { f.K.Code(0x84); }); f.T("Fn+F7 three times", "mode mode mode", delegate { for (int i = 0; i < 3; i++) f.K.Code(0x84); });
        f.T("Fn+F9 (touchpad)", "", delegate { f.K.Code(0x81); f.K.Code(0x81); });
        f.T("every other code", "", delegate { for (int i = 0; i < 256; i++) if (i != 0x91 && i != 0x93 && i != 0x84) f.K.Code((byte)i); });
        f.T("the F20 of Fn, short and long", "", delegate { Key(0x83, 0x6B, 60); Key(0x83, 0x6B, 60); }); f.T("ordinary key 0x0C", "", delegate { Key(0x0C, 0x59, 100); });
        Console.WriteLine("failures " + bad); return bad; } }
