// Decisions only, no hardware: these classes can be tested on a simulated laptop.
using System;

namespace A16 {
// Takes over from the laptop's own thermal rule while that is switched off. Instead of dropping the CPU to 25 W it lowers the CPU limit
// a watt or so at a time, and it hands back to the laptop's rule when something gets too hot, unreadable or slow.
// Full Power does that all the time. Balanced does it on demand: the laptop runs itself ("ready") until a busy CPU brings the board close to the cut. Then
// only the rule goes off and the fans keep the moderate speed they have ("quiet"); if that is not enough, or a cut came first, the fans go to full ("open")
// until the board has cooled down again.
public class Unlocker {
    // Open = full fans, a stored cut erased, rule off (see Takeover). Quiet = only the rule off, before it has cut anything.
    // Calm = from full fans to the speed the laptop picks for this temperature, then the rule off again. Auto = rule and fans back to the laptop
    public enum Act { None, RuleOn, Open, Quiet, Calm, Auto }
    // On demand, CPU power averaged over about 10 s: browser, chat and video alone were measured at 25 to 34 W, a build at 55 W. The rule cuts at EST1 60
    // or at 76 C on the GPU, so the app steps in a little before that
    public const int JobW = 26, IdleW = 20, EarlyBoard = 58, EarlyGpu = 71, LoudBoard = 67, LoudGpu = 80, LoudCpu = 91, QuietFan = 2500;
    public const int Floor = 32, GpuWarm = 86, GpuStop = 88, CpuWarm = 93, CpuStop = 98, BoardWarm = 70, BoardStop = 76, Board2Stop = 72, MemWarm = 92, MemStop = 98, FanMin = 5000;
    public int Goal; public double Cpu; public string State = "arming", Say; public int Stops, Resets; public readonly bool OnDemand;
    double t, bad, blind, slow, cool, calm, wait, job, idle, loud, soft, full, avg = -1; int cutRow, again, louds; bool back;
    public Unlocker(int goal, bool onDemand = false) { Goal = goal; Cpu = goal; OnDemand = onDemand; if (onDemand) State = "ready"; }
    public bool Active { get { return State == "open" || State == "quiet"; } }
    // The slider moved: follow it at once, unless heat is already holding the limit lower
    public void Aim(int goal) { Cpu = Cpu >= Goal ? goal : Math.Min(Cpu, goal); Goal = goal; calm = 0; }
    Act To(string state, Act a, string say) { State = state; t = bad = blind = slow = cool = calm = wait = job = idle = loud = soft = full = 0; cutRow = 0; Say = say; return a; }
    Act Stop(string why) {
        if (++Stops >= 3) return To("given up", Act.RuleOn, "Laptop's own protection is back on for good: " + why + ". Choose the mode again to retry");
        return To("protected", Act.RuleOn, "Laptop's own protection is back on: " + why);
    }
    Act Clear(string why) { if (++Resets > 3) { Stops = 9; return Stop(why); } return To("open", Act.Open, null); }
    // watts: CPU power now. rule: 1 on, 0 off, -1 unreadable. cut: the CPU sits at 25 W right now.
    public Act Step(double dt, double watts, int gpu, long cpu, double mem, int board, int board2, long fan, int rule, bool mains, bool cut) {
        Say = null; t += dt; if (watts >= 0) avg = avg < 0 ? watts : avg + (watts - avg) * Math.Min(1, dt / 10); bool rest = gpu > 0 && gpu < 68 && board > 0 && board < 60 && cpu < 80;
        if (State == "given up") { if (rule == 0) return Act.RuleOn; cool = rest ? cool + dt : 0; if (OnDemand && !back && cool >= 30) { back = true; return Act.Auto; } return Act.None; }
        if (!mains) { if (State != "battery") { bool was = Active || !OnDemand; return To("battery", OnDemand ? Act.Auto : Act.RuleOn, was ? "On battery: the laptop's own limits are back on" : null); } return rule == 0 ? Act.RuleOn : Act.None; }
        if (State == "battery") return To(OnDemand ? "ready" : "arming", Act.None, null);
        if (cpu <= 0 || board <= 0 || board2 <= 0 || fan < 0 || rule < 0) { blind += dt; return Active && blind >= 5 ? Stop("a sensor stopped answering") : Act.None; }
        blind = 0;
        string hot = gpu >= GpuStop ? "GPU at " + gpu + " °C" : cpu >= CpuStop ? "CPU at " + cpu + " °C" : board >= BoardStop ? "board at " + board + " °C" : board2 >= Board2Stop ? "second board sensor at " + board2 + " °C" : mem >= MemStop ? "GPU memory at " + mem + " °C" : null;
        bad = hot != null ? bad + dt : 0;
        if (State == "protected") {
            if (rule == 0) return Act.RuleOn; cool = rest ? cool + dt : 0; if (cool < 30) return Act.None;
            if (OnDemand) { Cpu = Goal; return To("ready", Act.Auto, "Cooled down, back to normal"); }
            return To("open", Act.Open, "Cooled down, the laptop's 25 W rule is off again");
        }
        if (State == "ready") {
            if (rule == 0) return Act.RuleOn; if (hot != null) { job = cutRow = 0; return Act.None; }
            cutRow = cut ? cutRow + 1 : 0; if (cutRow >= 3) return To("open", Act.Open, "CPU was cut: took over with full fans");
            job = avg >= JobW ? job + dt : 0;
            return job >= 3 && !cut && (board >= EarlyBoard || gpu >= EarlyGpu) ? To("quiet", Act.Quiet, "Busy and warm: 25 W rule off, moderate fans") : Act.None;
        }
        if (State == "arming") {
            if (hot != null) return bad >= 3 ? Stop(hot) : Act.None;
            return t < 1 ? Act.None : To("open", Act.Open, "The laptop's 25 W rule is off, A16 Control watches the temperatures");
        }
        if (bad >= 3) return Stop(hot);
        if (rule == 1) { if (++again > 10) { Stops = 9; return Stop("something keeps switching it on"); } return State == "quiet" ? Act.Quiet : Act.Open; }      // a cut may be stored again already, so the full way
        if (OnDemand) {
            full = State == "open" ? full + dt : 0;
            // Below 58 C on the board the rule lets go by itself, so it can come back without cutting
            idle = avg < IdleW && board < EarlyBoard && gpu < 68 ? idle + dt : 0; if (idle >= 30) { Cpu = Goal; Resets = louds = 0; return To("ready", Act.Auto, "Quiet again, the laptop is in charge"); }
            if (State == "quiet") {
                cutRow = cut ? cutRow + 1 : 0; loud = board >= LoudBoard || gpu >= LoudGpu || cpu >= LoudCpu || t > 10 && fan < QuietFan ? loud + dt : 0; if (t >= 300) { t = 60; again = louds = 0; }
                if (cutRow < 3 && loud < 3) return Act.None; louds++;
                return To("open", Act.Open, loud >= 3 ? "Getting warm: fans at full speed" : "CPU was still cut: fans at full speed");
            }
            // Full fans have cooled it down: moderate speed again, whether the job goes on or not. After every failed try it waits longer, at most 6 minutes.
            // Up to EST1 58 the laptop's own table does not cut in the moment it needs to pick the fan speed
            soft = full >= 45 * Math.Min(8, 1 << Math.Min(louds, 3)) && !cut && board <= EarlyBoard && gpu < 68 && cpu < 88 ? soft + dt : 0; if (soft >= 5) return To("quiet", Act.Calm, "Cooler again: fans at moderate speed");
        }
        slow = t > 15 && fan < FanMin ? slow + dt : 0; if (slow >= 4) return Clear("the fans did not stay at full speed");
        cutRow = cut ? cutRow + 1 : 0; if (cutRow >= 4) return Clear("the CPU was still cut to 25 W");
        if (t >= 300) { t = 60; Resets = 0; again = 0; }
        double over = Math.Max(Math.Max(gpu - GpuWarm, cpu - CpuWarm), Math.Max(board - BoardWarm, mem - MemWarm)); wait += dt;
        if (over >= 0) { calm = 0; if (wait >= 3) { wait = 0; Cpu = Math.Max(Math.Min(Floor, Goal), Cpu - (over >= 2 ? 3 : 1)); } }
        else if (over <= -2) { calm += dt; if (calm >= 8 && Cpu < Goal) { calm = 0; Cpu++; } }
        return Act.None;
    }
}

// When the NVIDIA GPU goes off and on again. "iGPU only" takes an external screen on the HDMI port along, as long as the laptop's own screen is on. The switch for
// battery works by itself, so it is more careful: it waits for the external screen to be unplugged and until nothing uses the GPU, because a running game would crash.
public class GpuPlan {
    public const double Gap = 12, IdleW = 20, IdleFor = 10;      // Gap = seconds between two switches, the same as GiMATE keeps
    public string Wait = ""; double idle, since = Gap; int fails; bool was = true;
    public bool Rested { get { return since >= Gap; } }
    // The user chose something, so failed tries no longer count
    public void Reset() { fails = 0; idle = 0; }
    public void Done(bool ok) { since = 0; idle = 0; fails = ok ? 0 : fails + 1; }
    // screen: one runs on NVIDIA. dark: no other screen is on. intel: "iGPU only" chosen. onBattery: the switch for battery. free: neither chosen nor stored as "dGPU only". Returns 1 = switch on, -1 = switch off, 0 = leave it
    public int Step(double dt, bool intel, bool onBattery, bool mains, bool free, bool present, bool screen, bool dark, bool game, double watts) {
        Wait = ""; since += dt; if (mains != was) { was = mains; Reset(); } bool off = free && (intel || onBattery && !mains);
        if (off != present) { idle = 0; return 0; }
        if (fails >= 2) { Wait = off ? "The dGPU could not be turned off" : "The dGPU could not be turned on"; return 0; }
        if (off && dark) { idle = 0; Wait = "Turn the laptop screen on first"; return 0; }
        if (off && !intel && screen) { idle = 0; Wait = "The dGPU is on until the external screen is unplugged"; return 0; }
        if (off && !intel) { idle = !game && watts < IdleW ? idle + dt : 0; if (idle < IdleFor) { Wait = "Waiting until the dGPU is idle"; return 0; } }
        if (since < Gap) { Wait = off ? "Turning the dGPU off..." : "Turning the dGPU on..."; return 0; }
        return off ? -1 : 1;
    }
}

// Turns a GPU power target into a clock limit, one step per second.
public class ClockController {
    public const int MinClock = 900, Hot = 87; readonly int max; public int Limit; double avg = -1;
    public ClockController(int maxClock) { max = maxClock; Limit = maxClock; }
    public int Step(double watts, int temp, int clock, double power) {
        avg = avg < 0 ? power : 0.7 * avg + 0.3 * power; double s = temp >= Hot ? -60 : 9 * (watts - avg), up = avg < 0.7 * watts ? 150 : 60;
        Limit = (int)(Limit + Math.Max(-150, Math.Min(up, s)));
        Limit = Math.Max(MinClock, Math.Min(Math.Min(max, clock + 200), Limit)); return Limit;
    }
}

// Spots the moment the CPU is cut to 25 W and the moment it is let go, from the CPU's own "power limit" flag plus its real power.
// Only for the record: it does not steer anything.
public class CutWatch {
    public bool Cut; int n;
    // Returns 1 when a cut is confirmed, -1 when it is released, otherwise 0. Started is true on the first second of a possible change.
    public bool Started;
    public int Step(double watts, int reason, bool possible, double from, double to) {
        Started = false; if (watts < 0 || reason < 0) return 0;
        bool sign = Cut ? watts > 29 : possible && (reason & 0x800) != 0 && watts > from && watts < to;
        if (!sign) { n = 0; return 0; }
        if (++n == 1) { Started = true; return 0; }
        if (n < 3) return 0;
        n = 0; Cut = !Cut; return Cut ? 1 : -1;
    }
}
}
