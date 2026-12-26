// The control loop. One background thread owns all hardware changes; Restore() puts everything back.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Threading;

namespace A16 {
public class Profile {
    public string Name; public int Cpu; public int Gpu; public int Fan; public bool Guard, Gaming, Unlock;   // Cpu 0 = normal, Gpu 0 = normal, Gpu -1 = as much as temperature allows, Fan 0 = automatic, 1 = full when hot, 2 = full. Unlock = the laptop's 25 W rule is switched off (needs full fans)
    public Profile(string name, int cpu, int gpu, int fan, bool guard, bool gaming) { Name = name; Cpu = cpu; Gpu = gpu; Fan = fan; Guard = guard; Gaming = gaming; }
    public Profile Unlocked() { Unlock = true; Guard = false; Fan = 2; return this; }
    public static Profile[] Presets() { return new Profile[] {
        new Profile("Normal", 0, 0, 0, false, false), new Profile("Quiet", 25, 25, 0, false, false), new Profile("Balanced", 40, 40, 2, true, true),
        new Profile("GPU max", 25, -1, 2, false, true), new Profile("Full power", 45, 0, 2, false, true).Unlocked() }; }
}
public class Snapshot {
    public double CpuW = -1, CpuGhz = -1, GpuW, Mem = -1, Target; public long CpuT = -1, Fan1 = -1, Fan2 = -1; public int GpuT, GpuMhz, LimitMhz, Eases, Caps; public int Board = -1, Board2 = -1, BoardB = -1, Reason = -1; public bool Cut, FansFull, Tuning; public string Tune = "", Guard = "", Unlock = ""; public int Rule = -1, CpuGoal;
}
// Remembers that the laptop's rule is off, so it is always switched on again: by the app, by the next start, or by the second process.
public static class Undo {
    public const string Beat = @"Global\A16ControlBeat";
    static string Mark(string data) { return Path.Combine(data, "unlocked.txt"); }
    public static bool Needed(string data) { return File.Exists(Mark(data)); }
    public static void Note(string data) { if (!Needed(data)) File.WriteAllText(Mark(data), Firmware.BoostIsOff() ? "boost was off" : "boost was on"); }
    public static bool Run(string data) {
        if (!Needed(data)) return true; bool ok = false; for (int i = 0; i < 5 && !ok; i++) { ok = Board.SetRule(true); if (!ok) Thread.Sleep(200); }
        try { if (File.ReadAllText(Mark(data)).Trim() == "boost was on" && Firmware.BoostIsOff()) ok &= Firmware.SetBoost(true); } catch { ok = false; }
        if (ok) try { File.Delete(Mark(data)); } catch { ok = false; }
        return ok;
    }
    // The second process. The app signals every second; 20 s of silence while the rule is off means it crashed or hangs.
    public static int Watch(string dir, string data) {
        using (EventWaitHandle e = new EventWaitHandle(false, EventResetMode.AutoReset, Beat)) while (true) {
            if (e.WaitOne(15000) || e.WaitOne(5000)) continue;
            if (!Needed(data)) return 0;
            Board.Open(Path.Combine(dir, "LpcACPIEC.bin")); bool ok = Run(data); ok &= Firmware.FansAuto();
            try { CpuPower.Open(Path.Combine(dir, "IntelMSR.bin")); Gpu.Open(); Gpu.FreeClock(); } catch { ok = false; }      // opening puts a lowered CPU limit back
            try { File.AppendAllText(Path.Combine(data, "watch.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (ok ? " app stopped, everything put back" : " app stopped, NOT everything put back") + Environment.NewLine); } catch { }
            return ok ? 0 : 1;
        }
    }
}
public class Engine {
    readonly object hw = new object(); readonly string dir, data; Thread thread; volatile bool stop; bool closed, wantTune; int tuneStart; double tuneStep = 60;
    Profile want, now; Unlocker unlock; int cpuSet; System.Diagnostics.Process watcher; EventWaitHandle beat; Safeguard guard; Tuner tuner; ClockController clock; int maxClock, cutRows; FanSwitch fans; StreamWriter log;
    public bool CanControl; public string Why = ""; public bool CpuLimitReady { get { return CpuPower.Ready; } } public bool Logging = true;
    public volatile Snapshot Last = new Snapshot();
    public event Action<string> Message; public event Action<int, int> Tuned;   // CPU W, GPU W
    public Engine(string folder, string dataFolder) { dir = folder; data = dataFolder; }
    void Say(string m) { Action<string> h = Message; if (h != null) h(m); }

    public void Start(bool control) {
        Gpu.Open(); maxClock = Gpu.MaxClock(); if (!GpuMemory.Open()) Say("GPU memory temperature not available; the safeguard only reacts to CPU cuts");
        CanControl = control;
        if (control) {
            try { CpuPower.Open(Path.Combine(dir, "IntelMSR.bin")); } catch (Exception e) { Say("CPU limit not available: " + e.Message); }
            try { if (!Board.Open(Path.Combine(dir, "LpcACPIEC.bin"))) Say("Board sensor not available, not logged"); } catch (Exception e) { Say("Board sensor not available: " + e.Message); }
            // A guard or app that was killed may have left these behind
            if (!Undo.Run(data)) Say("The laptop's own protection could not be switched on again. Restart the laptop");
            lock (hw) { Gpu.FreeClock(); if (Firmware.Get(106) == 1 || Firmware.Get(103) == 1) Firmware.FansAuto(); }
        }
        now = Profile.Presets()[0]; thread = new Thread(Loop); thread.IsBackground = true; thread.Start();
    }
    public void Apply(Profile p) { lock (hw) { want = p; wantTune = false; } }
    public void Tune(int cpu, int startGpu, double stepSeconds) { lock (hw) { want = new Profile("Auto-tune", cpu, startGpu, 2, false, true); wantTune = true; tuneStart = startGpu; tuneStep = stepSeconds; } }
    public void Reapply() { lock (hw) { if (want == null && now != null && tuner == null) want = now; } }

    void Switch() {
        Profile p = want; bool tune = wantTune; want = null; wantTune = false; now = p; guard = null; tuner = null; unlock = null; cutRows = 0; fans = p.Fan == 1 ? new FanSwitch() : null; CloseLog();
        if (!CanControl) return;
        List<string> bad = new List<string>(); cpuSet = p.Cpu;
        if (!p.Unlock && !Undo.Run(data)) bad.Add("the laptop's own protection is still off, restart the laptop");
        try { if (p.Cpu > 0) CpuPower.Set(p.Cpu); else if (!CpuPower.Restore()) bad.Add("CPU limit not removed"); } catch (Exception e) { bad.Add("CPU limit: " + e.Message); }
        clock = null; if (!Gpu.FreeClock()) bad.Add("GPU clock not freed");
        if (p.Gpu != 0) { clock = new ClockController(maxClock); if (p.Unlock) clock.Hot = 87; if (!Gpu.LimitMem(9001)) bad.Add("GPU memory clock not limited"); } else if (!Gpu.FreeMem()) bad.Add("GPU memory clock not freed");
        if (p.Gaming && !Firmware.Set(237, 2)) bad.Add("gaming mode");
        try { if (p.Fan == 2) Firmware.FansFull(); else if (Firmware.FansManual && !Firmware.FansAuto()) bad.Add("fans not back on automatic"); } catch (Exception e) { Firmware.FansAuto(); bad.Add("fans: " + e.Message); }
        if (p.Unlock) {
            if (!Board.Ready || !CpuPower.Ready) bad.Add("board sensors or CPU limit, so the 25 W rule stays on"); else if (bad.Count == 0) {
                Undo.Note(data); if (beat == null) beat = new EventWaitHandle(false, EventResetMode.AutoReset, Undo.Beat); beat.Set();
                if (watcher == null || watcher.HasExited) watcher = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(typeof(Engine).Assembly.Location, "--watch \"" + data.TrimEnd('\\') + "\"") { UseShellExecute = false });
                if (!Firmware.BoostIsOff() && !Firmware.SetBoost(false)) bad.Add("Dynamic Boost still on");
                unlock = new Unlocker(p.Cpu > 0 ? p.Cpu : 70); cpuSet = (int)unlock.Cpu; CpuPower.Set(cpuSet);
            }
        }
        if (tune) tuner = new Tuner(tuneStart, tuneStep); else if (p.Guard && p.Gpu > 0) guard = new Safeguard(p.Gpu);
        Say(bad.Count > 0 ? "Problem with " + string.Join("; ", bad.ToArray()) : p.Name + " mode on");
    }

    void Loop() {
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); double last = 0, lastSlow = 0; int tick = 0, fails = 0; double cpuW = -1, ghz = -1; long cpuT = -1, f1 = -1, f2 = -1; bool cut = false;
        while (!stop) {
            try {
                // Slow reads stay outside the lock so closing never waits for them
                bool slow = tick % 3 == 0; if (slow) { cpuW = Wmi.CpuWatts(); ghz = Wmi.CpuGhz(); }
                if (beat != null) beat.Set(); bool busy = Last.GpuW >= 20 || watch.Cut || unlock != null; if (CanControl && (busy || tick % 5 == 0)) board = Board.Temps();
                lock (hw) {
                    if (closed) return;
                    if (want != null) Switch();
                    double t = sw.Elapsed.TotalSeconds, dt = Math.Min(10, t - last); last = t;
                    int temp = Gpu.Temp(), mhz = Gpu.Clock(); double power = Gpu.Watts(), mem = GpuMemory.Temp();
                    if (tick % 2 == 0 || unlock != null) { cpuT = Firmware.CpuTemp(); f1 = Firmware.Fan1(); f2 = Firmware.Fan2(); }
                    string say = null; int reason = CpuPower.Reason(); double exactW = CpuPower.Watts(); int rule = -1;
                    if (CanControl) {
                        double target = now.Gpu > 0 ? (tuner != null ? tuner.Watts : guard != null ? guard.Watts : now.Gpu) : 0;
                        if (clock != null) { int lim = clock.Step(target, now.Gpu < 0 ? 76 : 87, now.Gpu < 0 ? 76 : 87, temp, mem, mhz, power); if (Math.Abs(lim - applied) >= 15 || !Gpu.Limited) { Gpu.LimitClock(lim); applied = lim; } } else applied = 0;
                        if (unlock != null) {
                            rule = Board.Rule(); Unlocker.Act a = unlock.Step(Math.Min(dt, 5), temp, cpuT, mem, board[0], board[1], Math.Min(f1, f2), rule, Firmware.OnMains(), (reason & 0x800) != 0 && exactW > 23 && exactW < 27);
                            say = unlock.Say; bool ok = true;
                            if (a == Unlocker.Act.RuleOff) ok = Board.SetRule(false); else if (a == Unlocker.Act.RuleOn) ok = Board.SetRule(true); else if (a == Unlocker.Act.Reset) { ok = Firmware.FansAuto(); Thread.Sleep(1500); Firmware.FansFull(); }
                            if (!ok) say = "The controller did not take the change, trying again";
                            if ((int)unlock.Cpu != cpuSet) { cpuSet = (int)unlock.Cpu; CpuPower.Set(cpuSet); }
                        }
                        if (slow) {
                            double sdt = Math.Min(15, t - lastSlow); lastSlow = t;
                            cut = CapDetector.Looks(cpuW, ghz, Wmi.BaseGhz(), now.Cpu); cutRows = cut ? cutRows + 1 : 0; bool sure = cutRows >= 2, loaded = clock != null && clock.Average >= target - 5;
                            if (guard != null) say = guard.Step(sdt, mem, sure, loaded);
                            if (tuner != null && !tuner.Done) { say = tuner.Step(sdt, loaded, sure); if (tuner.Done) { Action<int, int> h = Tuned; if (h != null) h(now.Cpu, (int)tuner.Watts); } }
                            // Something else (sleep, Intel XTU) may rewrite the CPU limit
                            if (tick % 9 == 0 && cpuSet > 0 && CpuPower.Ready && Math.Abs(CpuPower.Limit() - cpuSet) > 0.2) { CpuPower.Set(cpuSet); say = "CPU limit had changed, set again"; }
                        }
                        if (fans != null && fans.Step(dt, temp, mem, cpuT) != Firmware.FansManual) { if (fans.Full) Firmware.FansFull(); else Firmware.FansAuto(); }
                    }
                    Snapshot s = new Snapshot(); s.CpuW = cpuW; s.CpuGhz = ghz; s.CpuT = cpuT; s.GpuT = temp; s.GpuMhz = mhz; s.GpuW = power; s.Mem = mem; s.Fan1 = f1; s.Fan2 = f2; s.Cut = cutRows >= 2; s.LimitMhz = applied; s.FansFull = Firmware.FansManual; s.Board = board[0]; s.Board2 = board[1]; s.BoardB = board[2]; s.Reason = reason;
                    s.Target = tuner != null ? tuner.Watts : guard != null ? guard.Watts : now.Gpu > 0 ? now.Gpu : 0; if (guard != null) { s.Guard = guard.State; s.Eases = guard.Eases; s.Caps = guard.Caps; } if (unlock != null) { s.Unlock = unlock.State; s.CpuGoal = cpuSet; s.Rule = rule; } s.Tuning = tuner != null; if (tuner != null) s.Tune = tuner.Progress;
                    int change = watch.Step(exactW, reason, now.Cpu); if (watch.Started) first = CutLine(s, exactW); if (change != 0) WriteCut(change > 0 ? "cut" : "released");
                    Last = s; if (slow) WriteLog(s, t); if (say != null) Say(say); fails = 0;
                }
            } catch (Exception e) {
                if (++fails == 3) { lock (hw) { want = null; tuner = null; guard = null; unlock = null; clock = null; fans = null; now = Profile.Presets()[0]; RestoreAll(); } Say("Stopped controlling, everything back to normal: " + e.Message); }
            }
            tick++; Thread.Sleep(1000);
        }
    }
    int applied; int[] board = new int[] { -1, -1, -1 }; readonly CutWatch watch = new CutWatch(); string first = ""; double lastBusy = -1000;
    // One line per cut and per release, with every temperature at the second it began: this shows which sensor the laptop reacts to
    string CutLine(Snapshot s, double watts) { return string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss},{{0}},{1},{2},{3},{4},{5:F0},{6},{7:F1},{8},{9:F1},{10}", DateTime.Now, now.Name, s.Board, s.Board2, s.BoardB, s.Mem, s.GpuT, s.GpuW, s.CpuT, watts, s.Fan1); }
    void WriteCut(string what) {
        if (!Logging || !CanControl) return;
        try {
            string d = Path.Combine(data, "logs"), f = Path.Combine(d, "cuts.csv"); Directory.CreateDirectory(d);
            File.AppendAllText(f, (File.Exists(f) ? "" : "time,event,mode,EST1,EST2,SKTB,gpuMemory,gpu,gpuW,cpu,cpuW,fan" + Environment.NewLine) + first.Replace("{0}", what) + Environment.NewLine);
        } catch { }
    }
    void WriteLog(Snapshot s, double t) {
        if (!Logging || !CanControl) return;
        // Normal mode is on all day, so it is only logged while something loads the GPU
        if (s.GpuW >= 25 || s.Cut) lastBusy = t; if (now.Name == "Normal" && t - lastBusy > 60) { CloseLog(); return; }
        CultureInfo c = CultureInfo.InvariantCulture;
        try {
            if (log == null) { string d = Path.Combine(data, "logs"); Directory.CreateDirectory(d); log = new StreamWriter(Path.Combine(d, DateTime.Now.ToString("yyyyMMdd-HHmmss", c) + "-" + now.Name.Replace(' ', '-').ToLowerInvariant() + ".csv")); log.AutoFlush = true; log.WriteLine("time,cpuW,cpuGHz,cpuT,gpuW,gpuMHz,gpuT,memT,fan1,fan2,targetW,limitMHz,cut,state,eases,cuts,cpuLimit,EST1,EST2,SKTB,reason,rule,unlock"); }
            log.WriteLine(string.Format(c, "{0:HH:mm:ss},{1:F1},{2:F2},{3},{4:F1},{5},{6},{7:F0},{8},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18},{19},{20:X4},{21},{22}", DateTime.Now, s.CpuW, s.CpuGhz, s.CpuT, s.GpuW, s.GpuMhz, s.GpuT, s.Mem, s.Fan1, s.Fan2, s.Target, s.LimitMhz, s.Cut ? 1 : 0, s.Tuning ? s.Tune.Replace(',', ' ') : s.Guard, s.Eases, s.Caps, cpuSet, s.Board, s.Board2, s.BoardB, s.Reason, s.Rule, s.Unlock));
        } catch { CloseLog(); Logging = false; }
    }
    void CloseLog() { if (log != null) { try { log.Close(); } catch { } log = null; } }
    bool RestoreAll() {
        if (!CanControl) return true; bool ok = Undo.Run(data);
        try { ok &= CpuPower.Restore(); } catch { ok = false; }
        try { ok &= !Firmware.FansManual || Firmware.FansAuto(); } catch { ok = false; }
        try { ok &= Gpu.FreeClock() & Gpu.FreeMem(); } catch { ok = false; }
        return ok;
    }
    // Safe to call more than once and from any thread
    public bool Close() { stop = true; lock (hw) { if (closed) return true; closed = true; CloseLog(); return RestoreAll(); } }
    public bool SetCharge(bool on, int percent) { lock (hw) return CanControl && Firmware.SetCharge(on, percent); }
}
}
