// Start with Windows. The app runs with admin rights, so the copy that starts by itself lives in Program Files,
// where programs without admin rights cannot replace it.
using System; using System.Diagnostics; using System.IO; using System.Reflection; using System.Security; using System.Security.Principal; using System.Text;

namespace A16 {
public static class Autostart {
    const string Task = "Uncap16";
    public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Uncap16"); } }
    static int Run(string args) {
        ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args); i.UseShellExecute = false; i.CreateNoWindow = true;
        using (Process p = Process.Start(i)) { if (!p.WaitForExit(15000)) return -1; return p.ExitCode; }
    }
    public static bool On { get { return Run("/query /tn \"" + Task + "\"") == 0; } }
    public static void Set(bool on) {
        if (!on) { if (On && Run("/delete /tn \"" + Task + "\" /f") != 0) throw new Exception("Windows did not remove the start task"); return; }
        string me = Assembly.GetExecutingAssembly().Location, exe = Path.Combine(Folder, "Uncap16.exe"); Directory.CreateDirectory(Folder);
        if (!string.Equals(Path.GetFullPath(me), exe, StringComparison.OrdinalIgnoreCase)) { File.Copy(me, exe, true); foreach (string f in new string[] { "IntelMSR.bin", "LpcACPIEC.bin" }) File.Copy(Path.Combine(Path.GetDirectoryName(me), f), Path.Combine(Folder, f), true); }
        string user = SecurityElement.Escape(WindowsIdentity.GetCurrent().Name), xml = Path.Combine(Folder, "task.xml");
        File.WriteAllText(xml, "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
            "<RegistrationInfo><Description>Starts Uncap16 in the tray</Description></RegistrationInfo>" +
            "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>" +
            "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
            "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>" +
            "<Actions Context=\"Author\"><Exec><Command>\"" + SecurityElement.Escape(exe) + "\"</Command><Arguments>--tray</Arguments></Exec></Actions></Task>", Encoding.Unicode);
        try { if (Run("/create /tn \"" + Task + "\" /xml \"" + xml + "\" /f") != 0) throw new Exception("Windows did not accept the start task"); } finally { File.Delete(xml); }
        if (Run("/query /tn \"" + OldName.Task + "\"") == 0 && Run("/delete /tn \"" + OldName.Task + "\" /f") != 0) throw new Exception("Windows did not remove the old start task");
    }
}
}
