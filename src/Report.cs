// The compatibility report: a text file that shows how close another laptop is to the tested one. It only reads, and nothing is sent anywhere.
// Serial numbers, the user name and the computer name are never asked for. Errors are named by type only, since their messages can contain folder names.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Management; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Security.Principal; using System.Text;

namespace A16 {
public static class Report {
    public const string Name = "compatibility-report.txt";
    [DllImport("kernel32.dll")] static extern uint GetSystemFirmwareTable(uint provider, uint table, byte[] buf, uint size);
    // The firmware commands and controller addresses are only known for this family, so on any other laptop they are left alone
    public static bool Family(string maker, string model) { return Has(maker, "GIGABYTE") && Has(model, "GAMING A16"); }
    static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

    static List<string[]> Rows(string from, params string[] fields) {
        List<string[]> l = new List<string[]>();
        using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"root\cimv2", "SELECT " + string.Join(",", fields) + " FROM " + from)) foreach (ManagementObject o in s.Get()) using (o) l.Add(Array.ConvertAll(fields, delegate(string f) { return Convert.ToString(o[f], CultureInfo.InvariantCulture).Trim(); }));
        return l;
    }
    // The last part of a device path can be unique to one card
    public static string Device(string id) { string[] p = id.Split('\\'); return p.Length > 1 ? p[0] + "\\" + p[1] : ""; }
    static string F(string f, params object[] a) { return string.Format(CultureInfo.InvariantCulture, f, a); }

    // alone = runs its argument while the control loop changes nothing
    public static string Make(string dir, Action<Action> alone) {
        StringBuilder b = new StringBuilder(); string maker = "", model = ""; int differs = 0;
        Action<string> head = delegate(string t) { b.AppendLine().AppendLine(t); };
        Action<string, string, string> line = delegate(string k, string v, string tested) { bool other = tested != null && !v.Equals(tested, StringComparison.OrdinalIgnoreCase); if (other) differs++; b.AppendLine(("  " + k).PadRight(26) + (v == "" ? "not given" : v) + (other ? "   (tested laptop: " + tested + ")" : "")); };
        Action<string, Action> part = delegate(string t, Action read) { head(t); try { read(); } catch (Exception e) { differs++; line("Not readable", e is DllNotFoundException ? "PawnIO or the NVIDIA driver is not installed" : e.GetType().Name, null); } };
        bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        b.AppendLine("Uncap16 compatibility report").AppendLine("Only reads from the laptop, changes nothing. No serial numbers or names. Nothing is sent by itself."); head("App");
        line("Version", Assembly.GetExecutingAssembly().GetName().Version.ToString(3), null); line("Administrator rights", admin ? "yes" : "no, so some readings are missing", null);

        part("Laptop", delegate {
            string[] s = Rows("Win32_ComputerSystem", "Manufacturer", "Model", "SystemSKUNumber")[0]; maker = s[0]; model = s[1]; line("Maker", maker, "GIGABYTE"); line("Model", model, "GIGABYTE GAMING A16 CVH"); line("SKU", s[2], "GA6CVH");
            line("Mainboard", Rows("Win32_BaseBoard", "Product")[0][0], "GIGABYTE GAMING A16 CVH"); line("CPU", Rows("Win32_Processor", "Name")[0][0], "13th Gen Intel(R) Core(TM) i7-13620H"); line("Windows build", Rows("Win32_OperatingSystem", "BuildNumber")[0][0], null);
        });
        part("BIOS and controller (EC)", delegate {
            string[] s = Rows("Win32_BIOS", "SMBIOSBIOSVersion", "Version", "EmbeddedControllerMajorVersion", "EmbeddedControllerMinorVersion")[0]; line("BIOS", s[0], "FB03"); line("BIOS id", s[1], null); line("EC", s[2] + "." + s[3], "3.3");
            byte[] t = new byte[GetSystemFirmwareTable(0x41435049, 0x54445344, null, 0)]; if (t.Length < 36 || GetSystemFirmwareTable(0x41435049, 0x54445344, t, (uint)t.Length) != t.Length) { line("ACPI table (DSDT)", "not readable", null); return; }
            using (SHA256 h = SHA256.Create()) line("ACPI table (DSDT)", Encoding.ASCII.GetString(t, 10, 6).Trim('\0', ' ') + " " + Encoding.ASCII.GetString(t, 16, 8).Trim('\0', ' ') + ", " + t.Length + " bytes, SHA-256 " + BitConverter.ToString(h.ComputeHash(t)).Replace("-", ""), null);
        });
        part("Graphics", delegate {
            foreach (string[] s in Rows("Win32_VideoController", "Name", "DriverVersion", "PNPDeviceID")) if (s[2].StartsWith("PCI", StringComparison.OrdinalIgnoreCase)) { line("GPU", s[0], Has(s[2], "VEN_10DE") ? "NVIDIA GeForce RTX 5060 Laptop GPU" : null); line("  device", Device(s[2]), null); line("  driver", s[1], null); }
            if (Gpu.Off || !GpuPower.Present()) { differs++; line("NVIDIA GPU", "off or not there, so its limits are missing", null); return; }
            double[] w = Gpu.Limits(); line("NVIDIA limits", w == null ? "not readable" : F("{0:0} W default, {1:0} to {2:0} W", w[0], w[1], w[2]), "50 W default, 5 to 85 W"); line("NVIDIA BIOS", Gpu.Bios(), null);
        });
        if (!Family(maker, model)) { head("Firmware, controller and CPU limit"); line("Skipped", "not a GIGABYTE GAMING A16", null); }
        else alone(delegate {
            long cpu = -1, gpu = -1, charge = -1;
            part("Firmware commands (only the ones that read)", delegate {
                Func<string, uint, long> get = delegate(string k, uint id) { long v = Firmware.Get(id); line(k + " (" + id + ")", v < 0 ? "no answer" : F("{0}", v), null); return v; };
                cpu = get("CPU temperature", 225); gpu = get("GPU temperature", 226); get("Fan 1", 228); get("Fan 2", 229); get("Charge policy", 100); charge = get("Charge limit", 101); get("Gaming table", 113); get("Quiet table", 87); get("Dynamic Boost off", 231); get("GPU switch", 235); get("Screen on", 230);
            });
            part("Controller bytes", delegate {
                byte[] at = { 0x05, 0x2C, 0xAB, 0xB0, 0xB3, 0xB4, 0xB6, 0xB7 }; int[] v = Board.Peek(Path.Combine(dir, "LpcACPIEC.bin"), at); for (int i = 0; i < at.Length; i++) line("0x" + at[i].ToString("X2"), v[i] < 0 ? "no answer" : F("0x{0:X2} = {0}", v[i]), null);
                bool known = cpu > 0 && gpu > 0 && v[0] >= 0 && Math.Abs(cpu - v[3]) <= 8 && Math.Abs(gpu - v[5]) <= 3 && charge == v[0]; line("Agree with the firmware", cpu < 0 || v[0] < 0 ? "not known" : known ? "yes" : "no", "yes");
                line("Rule byte 0xAB", v[2] < 0 ? "not known" : (v[2] & ~8) == 0 ? "only bit 3 is used" : "other bits are used too", "only bit 3 is used");
            });
            part("CPU limit", delegate { ulong v = CpuPower.Peek(Path.Combine(dir, "IntelMSR.bin")); line("Long / short", F("{0:0} / {1:0} W", (v & 0x7FFF) / 8.0, ((v >> 32) & 0x7FFF) / 8.0), "70 / 82 W"); line("Register 0x610", F("0x{0:X16}", v), null); line("Locked", v >> 63 != 0 ? "yes" : "no", "no"); });
        });
        head("Result"); b.AppendLine(differs == 0 ? "  Nothing checked here differs from the tested laptop." : "  Different from the tested laptop or not readable: " + differs); b.AppendLine("  This is not a proof that the app is safe to use here. The temperature tables in the controller cannot be read this way.");
        return b.ToString();
    }
    public static string Save(string dir, string file, Action<Action> alone) { File.WriteAllText(file, Make(dir, alone), new UTF8Encoding(true)); return file; }
}
}
