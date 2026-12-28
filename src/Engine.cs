// The control loop. One background thread owns all hardware changes; Close() puts everything back.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Globalization; using System.IO; using System.Threading;

namespace A16 {
// Three modes. Each one is a firmware level (fans, GPU power) plus a CPU limit; Balanced and Full Power also deal with the laptop's 25 W rule.
// Measured with all cores busy: 30 W = 3.5 GHz with quiet fans, 55 W = 4.6 GHz, no limit = 58 W and 4.7 GHz. So Balanced loses next to nothing at 55 W.
// After about 1.5 minutes at 55 W the laptop's own long-term limit for the Balance level, 50 W, takes over: 4.5 GHz.
public class Profile {
    public static readonly string[] Levels = { "Silent", "Balance", "Turbo" };
    public string Name, Help; public int Ac = -1, Dc = -1; public bool Full, OnDemand; public int Cpu, Gpu, Boost;      // CPU W; only in Full Power: GPU W (0 = all it can take), GPU clock boost MHz
    public int Level(bool mains) { return Full ? 2 : mains ? Ac : Dc; }
    static Profile New(string name, int level, int cpu, string help) { Profile p = new Profile(); p.Name = name; p.Ac = p.Dc = level; p.Cpu = cpu; p.Help = help; return p; }
    public static Profile FullPower(int cpu, int gpu, int boost) {
        Profile p = New("Full Power", 2, cpu, "For games. CPU and GPU at full power together, with your own limits. Full fans, charger only.\nThe laptop's rule that cuts the CPU to 25 W is off; the app watches the temperatures instead"); p.Full = true; p.Gpu = gpu; p.Boost = boost; return p;
    }
    public static Profile[] Presets() { return new Profile[] {
        New("Power Saving", 0, 30, "For reading, video and battery. CPU up to 30 W, lowest GPU power, quiet fans.\nIf the laptop is warm it lowers the CPU to about 20 W by itself, to stay quiet"),
        First(), FullPower(45, 0, 0) }; }
    static Profile First() { Profile p = New("Balanced", 1, 55, "For coding and everyday work: the CPU comes first with up to 55 W, about 50 W in long jobs, and the GPU gets up to 55 W.\nQuiet as long as nothing big runs. The app keeps the laptop from cutting the CPU to 25 W during long jobs"); p.OnDemand = true; return p; }
    public static Profile Idle() { return New("Laptop default", -1, 0, ""); }
}
public class Snapshot {
    public double CpuW = -1, CpuGhz = -1, GpuW, GpuLimit, Mem = -1; public long CpuT = -1, Fan1 = -1, Fan2 = -1; public int GpuT, GpuMhz, LimitMhz, Board = -1, Board2 = -1, BoardB = -1, Reason = -1, Rule = -1, CpuGoal, CpuWant, Level = -1; public bool Cut, FansFull, GpuOff, Mains = true; public string GpuNote = ""; public string Unlock = "";
}
// Remembers that the laptop's rule is off, so it is always switched on again: by the app, by the next start, or by the second process.
public static class Undo {
    public const string Beat = @"Global\Uncap16Beat";
    static string Mark(string data) { return Path.Combine(data, "unlocked.txt"); }
    public static bool Needed(string data) { return File.Exists(Mark(data)); }
    public static void Note(string data) { if (!Needed(data)) File.WriteAllText(Mark(data), Firmware.BoostIsOff() ? "boost was off" : "boost was on"); }
    // The GPU driver must be open, otherwise a clock boost stays until the next restart
    public static bool Run(string data) {
        if (!Needed(data)) return true; bool ok = false; for (int i = 0; i < 5 && !ok; i++) { ok = Board.SetRule(true); if (!ok) Thread.Sleep(200); }
        try { if (File.ReadAllText(Mark(data)).Trim() == "boost was on" && Firmware.BoostIsOff()) ok &= Firmware.SetBoost(true); } catch { ok = false; }
        try { ok &= Gpu.SetBoost(0); } catch { ok = false; }
        if (ok) try { File.Delete(Mark(data)); } catch { ok = false; }
        return ok;
    }
    // The second process. The app signals every second; 20 s of silence while the rule is off means it crashed or hangs.
    public static int Watch(string dir, string data) {
        using (EventWaitHandle e = new EventWaitHandle(false, EventResetMode.AutoReset, Beat)) while (true) {
            if (e.WaitOne(15000) || e.WaitOne(5000)) continue;
            if (!Needed(data)) return 0;
            bool ok = true; try { if (GpuPower.Present()) Gpu.Open(); else Gpu.Off = true; } catch { ok = false; } Board.Open(Path.Combine(dir, "LpcACPIEC.bin")); ok &= Run(data); ok &= Firmware.FansAuto();
            try { CpuPower.Open(Path.Combine(dir, "IntelMSR.bin")); Gpu.FreeClock(); } catch { ok = false; }      // opening puts a lowered CPU limit back
            try { File.AppendAllText(Path.Combine(data, "watch.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (ok ? " app stopped, everything put back" : " app stopped, NOT everything put back") + Environment.NewLine); } catch { }
            return ok ? 0 : 1;
        }
    }
}
// Switches the laptop's rule off, also when the laptop is hot and the CPU is already cut. The controller stores the cut and only erases it when it
// loads a fan table. After that its table climbs one step per pass, and on a hot board the 11th step cuts again: so the rule has to go off right after
// the load. The load shows itself: the controller sets the rule bit again. Measured on a hot laptop: 0 to 60 ms later works, 120 ms is too late.
public static class Takeover {
    public static int Settle = 25;           // ms between the load and switching off, so the controller has set the fan target
    static bool Loaded() { Stopwatch s = Stopwatch.StartNew(); while (s.ElapsedMilliseconds < 1500) { if (Board.Rule() == 1) return true; Thread.Sleep(3); } return false; }
    static bool IsOff() { for (int i = 0; i < 6; i++) { int r = Board.Rule(); if (r >= 0) return r == 0; Thread.Sleep(10); } return false; }
    public static bool Run() {
        // Keeps HWiNFO and similar tools off the controller for this moment, they could delay the switching by 100 ms
        using (Mutex m = new Mutex(false, @"Global\Access_EC")) { bool got; try { got = m.WaitOne(1500); } catch (AbandonedMutexException) { got = true; } if (!got) return false; try { return Switch(); } finally { m.ReleaseMutex(); } }
    }
    static bool Switch() {
        if (!Board.SetRule(false)) return false; bool ok = true;
        if (Board.FanMode() == 12) { ok = Firmware.FansAuto() && Loaded(); if (!Board.SetRule(false)) ok = false; }
        Firmware.FansFull(); ok &= Loaded(); if (!ok) { Board.SetRule(true); return false; }
        Thread.Sleep(Settle); Stopwatch t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 400) { if (Board.Rule() == 1) Board.SetRule(false); Thread.Sleep(5); }
        return IsOff();
    }
}
public class Engine {
    readonly object hw = new object(); readonly string dir, data; Thread thread; volatile bool stop; bool closed; int home = 2;
    Profile want, tweak, now = Profile.Idle(); Unlocker unlock; int cpuSet; System.Diagnostics.Process watcher; EventWaitHandle beat; ClockController clock; int maxClock; StreamWriter log;
    public bool CanControl; public string Why = ""; public bool Logging = true;
    public volatile Snapshot Last = new Snapshot();
    public event Action<string> Message;
    public Engine(string folder, string dataFolder) { dir = folder; data = dataFolder; }
    void Say(string m) { Action<string> h = Message; if (h != null) h(m); }

    public void Start(bool control) {
        if (GpuPower.Present()) OpenGpu(); else Gpu.Off = true;
        CanControl = control; GpuPower.Remember(data);
        if (control) {
            try { CpuPower.Open(Path.Combine(dir, "IntelMSR.bin")); } catch (Exception e) { Say("CPU limit not available: " + e.Message); }
            try { if (!Board.Open(Path.Combine(dir, "LpcACPIEC.bin"))) Say("Board sensor not available"); } catch (Exception e) { Say("Board sensor not available: " + e.Message); }
            // An app that was killed may have left these behind
            if (!Undo.Run(data)) Say("The laptop's own protection could not be switched on again. Restart the laptop");
            // Exit goes back to the level the laptop runs now
            lock (hw) { Gpu.FreeClock(); Gpu.FreeMem(); if (Firmware.Get(106) == 1 || Firmware.Get(103) == 1) Firmware.FansAuto(); int m = Board.FanMode(); home = m == 1 ? 0 : m == 0 ? 1 : 2; }
        }
        if (control) try { mux = Firmware.Mux(); int w = mux < 0 ? 0 : Panel.Wired(); wired = w < 0 ? mux == 1 : w == 1; } catch { mux = -1; }
        thread = new Thread(Loop); thread.IsBackground = true; thread.Start();
    }
    void OpenGpu() { Gpu.Open(); maxClock = Gpu.MaxClock(); if (!GpuMemory.Open()) Say("GPU memory temperature not available"); }

    // GPU modes. Both = Intel, with NVIDIA for games. Intel = NVIDIA without power. Nvidia = the laptop screen hangs on NVIDIA as well, from the next restart on
    public enum Gpus { Both, Intel, Nvidia }
    int mux = -1; bool wired, gpuBusy, gpuHold, gpuTold; Gpus gpus; bool gpuBattery; readonly GpuPlan plan = new GpuPlan(); string gpuNote = "";
    public bool CanSwitchGpu { get { return mux >= 0; } }
    public Gpus GpuMode { get { return gpus; } }
    public bool GpuStoredNvidia { get { return mux == 1; } }
    public void SetGpu(Gpus g, bool battery) { lock (hw) { gpus = g; gpuBattery = battery; gpuTold = true; plan.Reset(); } }
    // Once per second, under the lock. The switching itself runs beside the loop, which goes on watching the CPU and the board meanwhile
    string GpuStep(double dt, bool mains, double watts) {
        // Nothing before the window has passed on the saved choice, otherwise a stored "dGPU only" would be undone at every start
        if (!gpuTold || !CanControl || mux < 0 || gpuBusy || gpuHold || closed) return null; bool present = GpuPower.Present(), nvidia = gpus == Gpus.Nvidia;
        // First the power, then the setting for the next start: never "dGPU only" with a GPU that stays off
        bool stored = nvidia && mux != 1 && present && GpuPower.Stored;
        if (nvidia != (mux == 1) && !stored && (!nvidia || present && !Gpu.Off)) {
            if (Firmware.SetMux(nvidia)) mux = nvidia ? 1 : 0; else { mux = Firmware.Mux(); gpus = mux == 1 ? Gpus.Nvidia : Gpus.Both; return "Problem with the GPU mode: the laptop did not take it"; }
        }
        int a = plan.Step(dt, gpus == Gpus.Intel, gpuBattery, mains, !nvidia && mux != 1 && !wired, present, !Panel.OnIntel(), Fps.FullScreen(), watts);
        if (a == 0 && present && Gpu.Off && plan.Wait == "" && plan.Rested) a = 1;      // it came back by itself, take the driver back
        gpuNote = stored ? "Restart once, then dGPU only can be set" : nvidia && mux == 1 && !wired ? "dGPU only after a restart" : !nvidia && wired ? "Changes after a restart" : plan.Wait != "" ? plan.Wait : !present ? "The dGPU is off, HDMI does not work" : ""; if (a != 0) Run(a); return null;
    }
    void Run(int a) { gpuBusy = true; gpuNote = a > 0 ? "Turning the dGPU on..." : "Turning the dGPU off..."; Thread w = new Thread(delegate() { SwitchGpu(a > 0); }); w.IsBackground = true; w.Start(); }
    void SwitchGpu(bool on) {
        bool ok = false; string why = "";
        try {
            if (!on) lock (hw) { if (closed || gpuHold) return; Gpu.FreeClock(); Gpu.SetBoost(0); clock = null; applied = 0; GpuMemory.Close(); Gpu.Close(); }
            ok = on ? GpuPower.TurnOn() : GpuPower.TurnOff();
        } catch (Exception e) { why = ": " + e.Message; }
        finally {
            // On again, or it never went off: take the driver back, and in Full Power the GPU limits too
            for (int i = 0; i < 15 && Gpu.Off; i++) { try { if (!GpuPower.Present()) break; lock (hw) { if (closed) break; OpenGpu(); if (now.Full && want == null && tweak == null) tweak = now; } } catch { Thread.Sleep(1000); } }
            lock (hw) { plan.Done(ok); gpuBusy = false; }
            if (!ok && !closed && !gpuHold) Say((on ? "The dGPU did not come back" : "The dGPU stays on, a program may still use it") + why);
        }
    }
    // Before exit: without the app nothing would switch the GPU on again. Not when Windows shuts down, the choice stays for the next start then
    public bool GpuBack() {
        lock (hw) gpuHold = true; for (int i = 0; i < 240 && gpuBusy; i++) Thread.Sleep(250); if (!CanControl || mux < 0) return true;
        try { return !gpuBusy && GpuPower.TurnOn() && !GpuPower.Stored; } catch { return false; }
    }
    public volatile bool GaveUp;       // set when the app stopped controlling because of repeated errors
    public void Apply(Profile p) { lock (hw) { want = p; tweak = null; GaveUp = false; } }
    // A slider moved in Full Power: change the numbers without switching the mode off and on
    public void Adjust(Profile p) { lock (hw) { if (want != null) want = p; else tweak = p; } }
    public void Reapply() { lock (hw) { if (want == null && now.Ac >= 0) want = now; } }

    void Switch() {
        Profile p = want; want = tweak = null; now = p; unlock = null; clock = null; applied = 0; cpuSet = 0; CloseLog(); if (!CanControl) return; if (p.Ac < 0) { RestoreAll(); return; }
        List<string> bad = new List<string>(); int level = p.Level(Firmware.OnMains());
        if (!Undo.Run(data)) bad.Add("the laptop's own protection is still off, restart the laptop");
        try { if (!CpuPower.Restore()) bad.Add("CPU limit not removed"); } catch (Exception e) { bad.Add("CPU limit: " + e.Message); }
        if (!Gpu.FreeClock()) bad.Add("GPU clock not freed");
        if (!Firmware.Level(level)) bad.Add("the laptop did not take the " + Profile.Levels[level] + " level");
        if (p.Full) try { Firmware.FansFull(); } catch (Exception e) { Firmware.FansAuto(); bad.Add("fans: " + e.Message); }
        if (!CpuPower.Ready) bad.Add("the CPU limit"); else { cpuSet = p.Cpu; CpuPower.Set(cpuSet); }
        if ((p.Full || p.OnDemand) && !Board.Ready) bad.Add("the board sensors, so the 25 W rule stays on");
        if (bad.Count == 0 && p.OnDemand) unlock = new Unlocker(p.Cpu, true);
        if (bad.Count == 0 && p.Full) { Guard(); if (!Firmware.BoostIsOff() && !Firmware.SetBoost(false)) bad.Add("Dynamic Boost still on"); unlock = new Unlocker(p.Cpu); Aim(p, bad); }
        Say(bad.Count > 0 ? "Problem with " + string.Join("; ", bad.ToArray()) : p.Name + " mode on");
    }
    // Before the rule goes off: leave a note for the next start, and have the second process watch this one
    void Guard() {
        Undo.Note(data); if (beat == null) beat = new EventWaitHandle(false, EventResetMode.AutoReset, Undo.Beat); beat.Set();
        if (watcher == null || watcher.HasExited) watcher = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(typeof(Engine).Assembly.Location, "--watch \"" + data.TrimEnd('\\') + "\"") { UseShellExecute = false });
    }
    void Aim(Profile p, List<string> bad) {
        if (Gpu.Off) { clock = null; applied = 0; return; }
        if (p.Gpu > 0) { if (clock == null) clock = new ClockController(maxClock); } else if (clock != null || Gpu.Limited) { clock = null; applied = 0; if (!Gpu.FreeClock()) bad.Add("GPU clock not freed"); }
        if (!Gpu.SetBoost(p.Boost)) bad.Add("GPU clock boost not accepted");
    }

    void Loop() {
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew(); double last = 0; int tick = 0, fails = 0; double cpuW = -1, ghz = -1; long cpuT = -1, f1 = -1, f2 = -1;
        while (!stop) {
            try {
                // Slow reads stay outside the lock so closing never waits for them
                bool slow = tick % 3 == 0; if (slow) { cpuW = Wmi.CpuWatts(); ghz = Wmi.CpuGhz(); }
                if (beat != null) beat.Set(); bool easy = unlock != null && unlock.State == "ready" && Last.CpuW < 20 && Last.GpuW < 20;      // Balanced with nothing to do: look less often
                bool busy = Last.GpuW >= 20 || watch.Cut || unlock != null && !easy; if (CanControl && (busy || tick % 5 == 0)) board = Board.Temps();
                lock (hw) {
                    if (closed) return; string say = null;
                    if (tweak != null) {
                        if (now.Full && unlock != null && unlock.State != "given up") { List<string> bad = new List<string>(); now = tweak; unlock.Aim(now.Cpu); Aim(now, bad); if (bad.Count > 0) say = "Problem with " + string.Join("; ", bad.ToArray()); } else want = tweak;
                        tweak = null;
                    }
                    if (want != null) Switch();
                    double t = sw.Elapsed.TotalSeconds, dt = Math.Min(10, t - last); last = t; bool mains = Firmware.OnMains();
                    bool off = Gpu.Off; int temp = off ? 0 : Gpu.Temp(), mhz = off ? 0 : Gpu.Clock(); double power = off ? 0 : Gpu.Watts(), mem = off ? -1 : GpuMemory.Temp();
                    string gpuSay = GpuStep(dt, mains, power); if (gpuSay != null) say = gpuSay;
                    if (tick % 2 == 0 || unlock != null) { cpuT = Firmware.CpuTemp(); f1 = Firmware.Fan1(); f2 = Firmware.Fan2(); }
                    int reason = CpuPower.Reason(); double exactW = CpuPower.Watts(); int rule = -1;
                    if (CanControl) {
                        if (clock != null) { int lim = clock.Step(now.Gpu, temp, mhz, power); if (Math.Abs(lim - applied) >= 15 || !Gpu.Limited) { Gpu.LimitClock(lim); applied = lim; } }
                        if (unlock != null) {
                            rule = easy && tick % 5 != 0 ? 1 : Board.Rule(); Unlocker.Act a = unlock.Step(Math.Min(dt, 5), exactW, off ? 30 : temp, cpuT, mem, board[0], board[1], Math.Min(f1, f2), rule, mains, (reason & 0x800) != 0 && exactW > 23 && exactW < 27 && ghz < 3.7);
                            if (unlock.Say != null) say = unlock.Say; bool ok = true;
                            if (a == Unlocker.Act.RuleOn) ok = Board.SetRule(true); else if (a == Unlocker.Act.Open) { Guard(); ok = Takeover.Run(); } else if (a == Unlocker.Act.Quiet) { Guard(); ok = Board.SetRule(false); }
                            else if (a == Unlocker.Act.Calm) { ok = Firmware.Level(now.Level(mains)); Thread.Sleep(1500); ok &= Board.SetRule(false); }
                            else if (a == Unlocker.Act.Auto) ok = Undo.Run(data) & Firmware.Level(now.Level(mains));
                            if (!ok) say = "The controller did not take the change, trying again";
                            if ((int)unlock.Cpu != cpuSet) { cpuSet = (int)unlock.Cpu; CpuPower.Set(cpuSet); }
                        }
                        // Something else (sleep, Intel XTU) may rewrite the CPU limit
                        if (cpuSet > 0 && tick % 9 == 0 && Math.Abs(CpuPower.Limit() - cpuSet) > 0.2) { CpuPower.Set(cpuSet); say = "CPU limit had changed, set again"; }
                    }
                    int level = now.Ac < 0 ? -1 : now.Level(mains);
                    Snapshot s = new Snapshot(); s.CpuW = cpuW; s.CpuGhz = ghz; s.CpuT = cpuT; s.GpuT = temp; s.GpuMhz = mhz; s.GpuW = power; s.GpuLimit = off ? 0 : Gpu.PowerLimit(); s.GpuOff = off; s.GpuNote = gpuNote; s.Mem = mem; s.Fan1 = f1; s.Fan2 = f2; s.LimitMhz = applied; s.FansFull = Firmware.FansManual; s.Board = board[0]; s.Board2 = board[1]; s.BoardB = board[2]; s.Reason = reason;
                    s.Mains = mains; s.Level = level; if (unlock != null) { s.Unlock = unlock.State; s.CpuGoal = cpuSet; s.CpuWant = now.Cpu; s.Rule = rule; }
                    // A real cut: 25 W, the CPU's own "power limit" flag, and a clock of 2.6 to 3.1 GHz. Ordinary light use can also be 25 W, but above 4 GHz.
                    // On battery the CPU is held low all the time, that is not a cut. Neither is Power Saving, where the laptop may go down to 20 W to stay quiet
                    int change = watch.Step(exactW, reason, mains && ghz < 3.7 && (cpuSet == 0 || cpuSet > 30), 23, 27); if (watch.Started) first = CutLine(s, exactW); if (change != 0) WriteCut(change > 0 ? "cut" : "released"); s.Cut = watch.Cut;
                    Last = s; if (slow) WriteLog(s, t); if (say != null) Say(say); fails = 0;
                }
            } catch (Exception e) {
                if (++fails == 3) { lock (hw) { want = tweak = null; unlock = null; clock = null; cpuSet = 0; now = Profile.Idle(); RestoreAll(); Last = new Snapshot(); GaveUp = true; } Say("Stopped controlling, everything back to normal: " + e.Message); }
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
        // The everyday modes are on all day, so they are only logged while something loads the GPU
        if (s.GpuW >= 25 || s.Cut || unlock != null && unlock.Active) lastBusy = t; if (!now.Full && t - lastBusy > 60) { CloseLog(); return; }
        CultureInfo c = CultureInfo.InvariantCulture;
        try {
            if (log == null) { string d = Path.Combine(data, "logs"); Directory.CreateDirectory(d); log = new StreamWriter(Path.Combine(d, DateTime.Now.ToString("yyyyMMdd-HHmmss", c) + "-" + now.Name.Replace(' ', '-').ToLowerInvariant() + ".csv")); log.AutoFlush = true; log.WriteLine("time,cpuW,cpuGHz,cpuT,gpuW,gpuMHz,gpuT,memT,fan1,fan2,gpuTargetW,gpuLimitW,gpuLimitMHz,cut,cpuLimit,EST1,EST2,SKTB,reason,rule,unlock,fps"); }
            log.WriteLine(string.Format(c, "{0:HH:mm:ss},{1:F1},{2:F2},{3},{4:F1},{5},{6},{7:F0},{8},{9},{10},{11:F0},{12},{13},{14},{15},{16},{17},{18:X4},{19},{20},{21:F0}", DateTime.Now, s.CpuW, s.CpuGhz, s.CpuT, s.GpuW, s.GpuMhz, s.GpuT, s.Mem, s.Fan1, s.Fan2, now.Full ? now.Gpu : 0, s.GpuLimit, s.LimitMhz, s.Cut ? 1 : 0, cpuSet, s.Board, s.Board2, s.BoardB, s.Reason, s.Rule, s.Unlock, Fps.Now()));
        } catch { CloseLog(); Logging = false; }
    }
    void CloseLog() { if (log != null) { try { log.Close(); } catch { } log = null; } }
    bool RestoreAll() {
        if (!CanControl) return true; bool ok = Undo.Run(data);
        try { ok &= CpuPower.Restore(); } catch { ok = false; }
        try { ok &= Firmware.Level(home) || Firmware.FansAuto(); } catch { ok = false; }
        try { ok &= Gpu.FreeClock(); } catch { ok = false; }
        return ok;
    }
    // Safe to call more than once and from any thread
    public bool Close() { stop = true; lock (hw) { if (closed) return true; closed = true; CloseLog(); return RestoreAll(); } }
    // Runs something while the loop changes nothing, so a report cannot get between the steps of a switch
    public void Alone(Action a) { lock (hw) a(); }
    public bool SetCharge(bool on, int percent) { lock (hw) return CanControl && Firmware.SetCharge(on, percent); }
}
}
