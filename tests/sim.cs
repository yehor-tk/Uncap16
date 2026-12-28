// Simulated laptop with the firmware's real tables (GPU, EST1, second board sensor; full-fan and automatic), driving the real Unlocker class.
using System; using A16;
class Sen { readonly int[,] t; public int L, St; double hold; public Sen(int[,] x) { t = x; }
    public static double Pass = 0.1; public void Step(double T, double dt) { hold += dt; while (hold >= Pass) { hold -= Pass; if (L < 14 && T >= t[L, 1]) L++; else if (L > 0 && T < t[L, 0]) L--; else continue; int f = t[L, 2], h = f >> 4; if (h > 0) St &= h - 1; St |= f & 15; } } public void Off() { L = 0; } public void Zero() { L = 0; St = 0; } }
class Sim {
    static int[,] Tab(string s) { string[] a = s.Split(' '); int[,] r = new int[15, 3]; for (int i = 0; i < 15; i++) { string[] p = a[i].Split('/', ':'); r[i, 0] = int.Parse(p[0]); r[i, 1] = int.Parse(p[1]); r[i, 2] = Convert.ToInt32(p[2], 16); } return r; }
    public static readonly int[,] G = Tab("0/51:0 46/54:0 49/57:0 52/60:0 55/63:0 58/66:0 61/68:0 63/74:10 67/76:21 69/78:2 73/80:2 75/82:2 77/84:2 79/88:2 83/100:2"), B2 = Tab("0/47:0 43/49:0 45/51:0 47/53:0 49/55:0 51/56:0 52/57:0 53/59:0 55/61:0 57/62:10 58/64:21 60/72:2 69/74:2 71/76:2 73/100:2");
    public double gpu = 55, cpu = 60, est = 50, est2 = 45, fan = 5400, W, gW = 70, cool = 1, watts = 10, warm = 0, want = 1000; public double loudSec; public bool rule = true, mains = true, load = true, full; Sen g = new Sen(G), b = new Sen(B2); double hotG, aim = 5400; public bool auto; public double max, cutSec, low; public int events;
    public bool Cut { get { return ((g.St | b.St) & 2) != 0; } }
    public void Mode(bool f) { if (f == full) return; full = f; g.Zero(); b.Zero(); rule = true; }
    public void Open() { Mode(false); Step(0.25, 45); Mode(true); Step(0.06, 45); rule = false; }      // the load erases the cut, the rule goes off 60 ms later
    public void Step(double dt, double limit) {
        W = !load ? 12 : Cut ? 25 : ((g.St | b.St) & 1) != 0 ? Math.Min(auto ? 55 : 45, limit) : limit; W = Math.Min(W, want); double P = load ? gW : 8; if (full) aim = 6550; else if (rule) aim = !auto ? 5400 : est < 57 && gpu < 66 ? 3300 : est < 59 && gpu < 72 ? 4000 : 5000; fan += (aim - fan) * Math.Min(1, dt / 4); if (full) loudSec += dt; double cool = this.cool * (auto ? 1 + 0.35 * (6550 - fan) / 6550 : 1);
        double tg = 27 + cool * (0.60 * P + 0.32 * W), tc = tg + 0.2 * W - 2, te = 34 + warm + cool * (0.28 * P + 0.32 * W); gpu += (tg - gpu) * dt / 22; cpu += (tc - cpu) * dt / 8; est += (te - est) * dt / 60; est2 += (te - 11 - est2) * dt / 90;
        hotG += (gpu - hotG) * dt / 3; if (rule) { g.Step(hotG, dt); b.Step(est + (auto && !full ? 4 : 2), dt); } else { g.Off(); b.Off(); } max = Math.Max(max, gpu); if (Cut && load) cutSec += dt;
    }
}
class T {
    static int bad; static string why = ""; static void Check(string n, bool ok) { Console.WriteLine((ok ? "ok   " : "BAD  ") + n); if (!ok) bad++; }
    delegate void Ev(int t, Sim s);
    static Sim Run(string name, int secs, int goal, bool unlock, Ev ev, out Unlocker u, bool print) {
        Sim s = new Sim(); u = new Unlocker(goal); s.Mode(true); double hist = 0; int n = 0; string last = "";
        for (int t = 0; t < secs; t++) {
            if (ev != null) ev(t, s); for (int k = 0; k < 4; k++) s.Step(0.25, unlock ? u.Cpu : goal);
            if (unlock) { Unlocker.Act a = u.Step(1, s.W, (int)s.gpu, (long)s.cpu, s.gpu - 4, s.est > 0 ? (int)s.est : -1, (int)s.est2, (long)s.fan, s.rule ? 1 : 0, s.mains, s.load && s.Cut);
                if (a == Unlocker.Act.RuleOn) s.rule = true; else if (a == Unlocker.Act.Open) s.Open();
                if (a != Unlocker.Act.None) s.events++; if (u.State == "protected" && u.Say != null) why = t + "s " + u.Say; if (print && (u.Say != null || u.State != last)) Console.WriteLine("     " + t + "s " + u.State + " " + a + " " + u.Say); last = u.State; }
            if (t >= secs - 120) { hist += s.W; n++; }
        }
        s.low = hist / n; Console.WriteLine(string.Format("{0}: last 2 min CPU {1:F1} W + GPU {2} W, GPU max {3:F1} C, cut {4:F0} s, state {5}, stops {6}, resets {7}", name, s.low, s.gW, s.max, s.cutSec, u.State, u.Stops, u.Resets)); return s;
    }
    static Sim Job(string name, int secs, Ev ev, bool app, Ev none, out Unlocker u) {
        Sim s = new Sim(); s.auto = true; s.fan = 3300; s.est = 52; s.warm = 5; s.gW = 10; u = new Unlocker(55, true); string log = "";
        for (int t = 0; t < secs; t++) {
            if (ev != null) ev(t, s); for (int k = 0; k < 4; k++) s.Step(0.25, app ? u.Cpu : 58); if (!app) continue;
            Unlocker.Act a = u.Step(1, s.W, (int)s.gpu, (long)s.cpu, s.gpu - 4, s.est > 0 ? (int)s.est : -1, (int)s.est2, (long)s.fan, s.rule ? 1 : 0, s.mains, s.load && s.Cut);
            if (a == Unlocker.Act.RuleOn) s.rule = true; else if (a == Unlocker.Act.Open) s.Open(); else if (a == Unlocker.Act.Quiet) s.rule = false; else if (a == Unlocker.Act.Calm) { s.Mode(false); for (int k = 0; k < 6; k++) s.Step(0.25, u.Cpu); s.rule = false; } else if (a == Unlocker.Act.Auto) { s.rule = true; s.Mode(false); }
            if (a != Unlocker.Act.None) { s.events++; if (s.events < 6) log += "\n     " + t + "s EST1 " + s.est.ToString("F0") + " GPU " + s.gpu.ToString("F0") + " -> " + u.State + ": " + u.Say; }
        }
        Console.WriteLine(name + ": CPU " + s.W.ToString("F0") + " W, EST1 " + s.est.ToString("F0") + ", GPU max " + s.max.ToString("F0") + ", cut " + s.cutSec.ToString("F0") + " s, state " + u.State + log); return s;
    }
    static int Main() {
        Unlocker u; Sim s;
        s = Run("factory rule     ", 600, 45, false, null, out u, false); Check("simulator reproduces the cut", s.cutSec > 200);
        s = Run("unlocked         ", 900, 45, true, null, out u, true); Check("no cut, about 45 W, open", s.cutSec == 0 && s.low > 40 && u.State == "open" && s.max < 87);
        s = Run("unlocked 55      ", 900, 55, true, null, out u, true); Check("settles below the stop instead of tripping", s.cutSec == 0 && u.Stops == 0 && s.max < 88 && s.low > 40);
        s = Run("bad cooling      ", 900, 45, true, delegate(int t, Sim x) { x.cool = 1.35; }, out u, true); Unlocker v; Sim f = Run("bad cooling, factory", 900, 45, false, delegate(int t, Sim x) { x.cool = 1.35; }, out v, false); Check("very bad cooling: hands back, no hotter than the factory rule", u.Stops >= 1 && s.rule && s.max <= f.max + 1);
        foreach (int w in new int[] { 45, 50, 55 }) foreach (double q in new double[] { 1.0, 1.04, 1.08 }) { double qq = q; s = Run("hot load " + w + " W x" + q, 1800, w, true, delegate(int t, Sim x) { x.cool = qq; }, out u, false); if (u.Stops > 0) Console.WriteLine("     why: " + why); Check("  no hand-back, no cut, GPU below 88", u.Stops == 0 && s.cutSec == 0 && s.max < 88); }
        s = Run("weak cooling     ", 900, 45, true, delegate(int t, Sim x) { x.cool = 1.06; }, out u, true); Check("weak cooling: lowers the CPU limit, no cut", s.cutSec == 0 && u.Stops == 0 && s.low < 45 && s.low >= 32 && s.max < 87);
        s = Run("unplugged        ", 300, 45, true, delegate(int t, Sim x) { x.mains = t < 60 || t > 200; if (t == 150) Check("rule is on while on battery", x.rule); }, out u, true); Check("off again once plugged in", !s.rule && u.State == "open");
        s = Run("sensor lost      ", 200, 45, true, delegate(int t, Sim x) { if (t > 60) x.est = -50; if (t == 80) Check("rule is on without sensors", x.rule); }, out u, true);
        s = Run("bit set by others", 300, 45, true, delegate(int t, Sim x) { if (t == 100 || t == 200) x.rule = true; }, out u, false); Check("switched off again, cut for at most 2 s (" + s.cutSec + ")", s.cutSec <= 2 && u.State == "open");
        s = Run("bit fought over  ", 120, 45, true, delegate(int t, Sim x) { if (t > 20) x.rule = true; }, out u, true); Check("gives up instead of fighting", u.State == "given up" && s.rule);
        // The slider moves while the mode runs
        Unlocker w1 = null; s = Run("slider moves     ", 600, 45, true, null, out w1, false); int at = (int)w1.Cpu; w1.Aim(30); Check("slider down is followed at once", (int)w1.Cpu == 30 && at == 45); w1.Aim(50); Check("slider up is followed at once when cool", (int)w1.Cpu == 50); w1.Cpu = 40; w1.Aim(55); Check("slider up does not undo a limit lowered for heat", (int)w1.Cpu == 40); w1.Aim(25); Check("a goal below the floor is kept", (int)w1.Cpu == 25);
        for (int i = 0; i < 10; i++) w1.Step(3, 50, 87, 80, 80, 60, 55, 6000, 0, true, false); Check("heat never raises a low goal", w1.Cpu <= 25);
        // Switched on while already cut and hot
        s = new Sim(); s.Mode(false); for (int k = 0; k < 1200; k++) s.Step(0.25, 45); s.Mode(true); bool wasCut = false; for (int k = 0; k < 400; k++) { s.Step(0.25, 45); wasCut |= s.Cut; } u = new Unlocker(45); double secs = 0, cutLeft = 0;
        for (int t = 0; t < 120; t++) { for (int k = 0; k < 4; k++) s.Step(0.25, u.Cpu); Unlocker.Act a = u.Step(1, s.W, (int)s.gpu, (long)s.cpu, 70, (int)s.est, (int)s.est2, (long)s.fan, s.rule ? 1 : 0, true, s.Cut); if (a == Unlocker.Act.RuleOn) s.rule = true; if (a == Unlocker.Act.Open) s.Open(); if (s.Cut) cutLeft++; secs++; }
        Console.WriteLine("turned on during a cut: was cut " + wasCut + ", cut seconds left " + cutLeft + ", CPU now " + s.W.ToString("F0") + " W, resets " + u.Resets); Check("an active cut is cleared", wasCut && !s.Cut && s.W >= 40 && cutLeft < 20);
        // The case that failed on the laptop: board soaked (second sensor above its own 64 C), GPU hot, CPU cut, then Full power
        s = new Sim(); s.Mode(false); for (int k = 0; k < 900; k++) s.Step(0.25, 70); s.est = 63.5; s.est2 = 54; for (int k = 0; k < 40; k++) s.Step(0.25, 70); wasCut = s.Cut; s.Mode(true); double e0 = s.est; for (int k = 0; k < 16; k++) s.Step(0.25, 45); bool again = s.Cut; s.rule = false; for (int k = 0; k < 8; k++) s.Step(0.25, 45); Check("simulator reproduces the failure of a slow switch-off on a hot board (EST1 " + e0.ToString("F0") + ")", wasCut && again && s.Cut);
        u = new Unlocker(45); int left = 0; for (int t = 0; t < 90; t++) { for (int k = 0; k < 4; k++) s.Step(0.25, u.Cpu); Unlocker.Act a = u.Step(1, s.W, (int)s.gpu, (long)s.cpu, 76, (int)s.est, (int)s.est2, (long)s.fan, s.rule ? 1 : 0, true, s.Cut); if (a == Unlocker.Act.RuleOn) s.rule = true; if (a == Unlocker.Act.Open) s.Open(); if (s.Cut) left++; } Check("Full power on a hot, cut laptop: no cut after " + left + " s, state " + u.State, !s.Cut && left < 5 && u.State == "open");
        // Balanced: the laptop runs itself, the app only steps in for long CPU jobs. warm = +5 puts the board where it was measured (59 to 60 C at 55 W)
        s = Job("long build, laptop alone", 900, delegate(int t, Sim x) { x.warm = 9; }, false, null, out u); Check("simulator reproduces the cut in a long CPU job", s.cutSec > 100);
        s = Job("long build, Balanced", 1200, delegate(int t, Sim x) { x.warm = 9; }, true, null, out u); Check("no cut, full 55 W to the end, rule off", s.cutSec == 0 && s.W >= 54 && u.Active && s.max < 80); Console.WriteLine("     full fans for " + s.loudSec.ToString("F0") + " of 1200 s");
        s = Job("long build, warm room", 1200, delegate(int t, Sim x) { x.warm = 14; }, true, null, out u); Check("warm room: no cut, 55 W", s.cutSec == 0 && s.W >= 54 && u.Stops == 0);
        s = Job("build on a hot, cut laptop", 300, delegate(int t, Sim x) { x.warm = 3.7; if (t == 0) { x.est = 64; x.gpu = 70; } }, true, null, out u); Check("cut for a few seconds only, then 55 W", s.cutSec <= 5 && s.W >= 54); Check("and back to moderate fans while the job goes on", u.State == "quiet" && s.fan < 5200);
        s = Job("job ends after 5 min", 700, delegate(int t, Sim x) { x.load = t < 300; if (t == 420) Check("2 min after the job the laptop runs itself again", x.rule && !x.full); }, true, null, out u); Check("handed back without a cut", s.cutSec == 0 && u.State == "ready" && s.rule && s.fan < 4100);
        s = Job("short bursts", 1200, delegate(int t, Sim x) { x.load = t % 40 < 6; }, true, null, out u); Check("short bursts: no full fans, few switches (" + s.events + ")", s.loudSec == 0 && s.events <= 6 && s.cutSec == 0);
        Random rnd = new Random(3); double noise = 0; Ev daily = delegate(int t, Sim x) { x.warm = 5; x.gW = 17; noise += (rnd.NextDouble() - 0.5) * 8 - noise * 0.2; x.want = 30 + noise; };
        s = Job("everyday use, 1 hour", 3600, daily, true, null, out u); Check("everyday use: no full fans, no cut, few switches (" + s.events + ")", s.loudSec == 0 && s.cutSec == 0 && s.events <= 8);
        s = Job("everyday use, laptop alone", 3600, daily, false, null, out u); Console.WriteLine("     without the app: cut for " + s.cutSec.ToString("F0") + " of 3600 s");
        double loudAt = 0; s = Job("hot game, then everyday use", 1500, delegate(int t, Sim x) { daily(t, x); if (t == 0) { x.est = 65; x.gpu = 82; } if (t == 300) loudAt = x.loudSec; }, true, null, out u); Check("after a hot game: full fans for " + s.loudSec.ToString("F0") + " s, then moderate", s.loudSec < 240 && s.cutSec <= 5 && s.fan < 5200);
        s = Job("builds on top of everyday use", 3600, delegate(int t, Sim x) { daily(t, x); if (t % 600 < 240) { x.want = 1000; x.gW = 12; } }, true, null, out u); Check("builds of 4 min every 10 min: no cut, full fans for " + s.loudSec.ToString("F0") + " of 3600 s, " + s.events + " switches", s.cutSec <= 5 && s.events < 40);
        s = Job("small game", 1200, delegate(int t, Sim x) { x.gW = 45; x.want = 40; }, true, null, out u); Check("small game: no cut, GPU below 86", s.cutSec == 0 && u.Stops == 0 && s.max < 86); Console.WriteLine("     GPU max " + s.max.ToString("F0") + ", full fans for " + s.loudSec.ToString("F0") + " s, CPU " + s.W.ToString("F0") + " W");
        s = Job("heavy game", 1200, delegate(int t, Sim x) { x.gW = 55; }, true, null, out u); Check("game with the CPU at its limit too: no hand-back, GPU below 88", u.Stops == 0 && s.cutSec == 0 && s.max < 88); Console.WriteLine("     GPU max " + s.max.ToString("F0") + ", CPU " + s.W.ToString("F0") + " W");
        s = Job("unplugged in a job", 400, delegate(int t, Sim x) { x.mains = t < 150 || t > 250; if (t == 200) Check("rule is on and fans automatic on battery", x.rule && !x.full); }, true, null, out u); Check("steps in again once plugged in, back at 55 W", !s.rule && u.Active && s.W >= 54);
        s = Job("sensor lost in a job", 200, delegate(int t, Sim x) { if (t > 100) x.est = -50; if (t == 120) Check("rule is on without sensors", x.rule); }, true, null, out u);
        s = Job("very bad cooling, Balanced", 900, delegate(int t, Sim x) { x.cool = 1.9; x.gW = 45; }, true, null, out u); Check("cooling fails completely: the laptop's own rule is in charge", s.rule);
        // GPU modes: when the NVIDIA GPU goes off and on
        bool there = true, dark = false, game = false, mains = true, intel = false, dc = true, free = true, works = true; double gw = 8; int ons = 0, offs = 0, first = -1; GpuPlan p = new GpuPlan();
        Action<int> go = delegate(int span) { first = -1; for (int i = 1; i <= span; i++) { int a = p.Step(1, intel, dc, mains, free, there, dark, game, gw); if (a == 0) continue; if (a > 0) ons++; else offs++; if (first < 0) first = i; if (works) there = a > 0; p.Done(works); } };
        go(60); Check("GPU: hybrid on the charger stays on", there && offs == 0);
        mains = false; go(5); Check("GPU: unplugged for 5 s changes nothing", there); go(60); Check("GPU: goes off on battery", !there && offs == 1); mains = true; go(5); Check("GPU: back as soon as plugged in", there && ons == 1);
        mains = false; go(8); mains = true; go(30); Check("GPU: a loose plug does not switch it", there && offs == 1);
        mains = false; game = true; go(300); Check("GPU: stays on during a game on battery", there); game = false; gw = 45; go(300); Check("GPU: stays on while something loads it", there && p.Wait == "Waiting until the dGPU is idle"); gw = 8; go(20); Check("GPU: off after the game", !there); mains = true; go(30);
        dark = true; mains = false; go(100); Check("GPU: battery never turns off the only screen", there && offs == 2 && p.Wait == "Turn the laptop screen on first"); dark = false; go(20); Check("GPU: battery takes an external screen along while the laptop screen is on", !there && offs == 3); mains = true; go(30); Check("GPU: back with the charger", there);
        intel = dark = true; go(100); Check("GPU: iGPU only waits while no other screen is on", there && offs == 3); dark = false; go(1); Check("GPU: iGPU only takes the external screen along", !there && offs == 4);
        there = true; go(11); Check("GPU: 12 s between two switches", there); go(2); Check("GPU: off again when it came back after sleep", !there);
        free = false; go(30); Check("GPU: dGPU only needs it on", there); go(300); Check("GPU: dGPU only never turns it off", there); free = true; works = false; offs = 0; go(300); Check("GPU: two failed tries, then it stops", there && offs == 2 && p.Wait == "The dGPU could not be turned off");
        works = true; p.Reset(); go(20); Check("GPU: a new choice tries again", !there); intel = false; dc = false; mains = false; go(30); Check("GPU: hybrid without the battery switch is on", there);
        Console.WriteLine("failures " + bad); return bad;
    }
}
