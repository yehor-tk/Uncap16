// Decisions only, no hardware: these classes can be tested on a simulated laptop.
using System;

namespace A16 {
// The laptop cuts the CPU to 25 W after the GPU memory area has been hot for a while. This eases the GPU before that happens.
// It also learns: easing often lowers the level it returns to, and a long quiet stretch raises it, so the swings get small.
public class Safeguard {
    public const double Hot = 71.5, Cool = 70.6; const int Floor = 32, EaseFloor = 26, RecoverWatts = 22;
    public readonly int Goal; public double Watts, Level; public string State = "full"; public int Eases, Caps;
    double x = -1, hot, held, calm, clear, budget = 20; double lastFull;
    public Safeguard(int goal) { Goal = goal; Level = Watts = goal; }
    // Returns a message when something changes, otherwise null
    public string Step(double dt, double mem, bool capped, bool loaded) {
        if (capped) {
            clear = 0; if (State == "recover") return null;
            State = "recover"; Caps++; budget = Math.Max(8, budget - 6); Level = Math.Max(Math.Min(Goal, 28), Level - 2); Watts = Math.Min(Goal, RecoverWatts);
            return "CPU was cut to 25 W. Cooling down, then " + Level + " W";
        }
        if (State == "recover") { clear += dt; if (clear < 12) return null; State = "full"; hot = 0; calm = 0; lastFull = 0; Watts = Level; return "Recovered, GPU at " + Level + " W"; }
        if (mem <= 0) return null;
        // The driver reports whole steps of 2 C, so smooth it
        x = x < 0 ? mem : x + (mem - x) * Math.Min(1, dt / 12);
        if (x >= Hot) hot += dt; else if (x < Cool) hot = Math.Max(0, hot - dt);
        if (State == "full") {
            lastFull += dt; if (loaded) calm += dt;
            if (hot >= budget) {
                if (lastFull < 240) Level = Math.Max(Math.Min(Goal, Floor), Level - (Level > 36 ? 2 : 1));
                State = "ease"; Eases++; held = 0; calm = 0; Watts = Math.Max(Math.Min(Goal, EaseFloor), Math.Min(30, Level - 5));   // firm at first: the hidden spot is still catching up
                return "Memory area hot, easing GPU to " + Watts + " W";
            }
            if (calm >= 300 && Level < Goal) { calm = 0; Level++; Watts = Level; return "Staying cool, GPU up to " + Level + " W"; }
            return null;
        }
        held += dt;
        if (held >= 20 && hot <= 0) { State = "full"; lastFull = 0; calm = 0; Watts = Level; return "Cooled, GPU at " + Level + " W"; }
        if (held >= 45 && x >= Cool && Watts > Math.Min(Goal, EaseFloor)) { held = 20; Watts = Math.Max(Math.Min(Goal, EaseFloor), Watts - 2); return "Still warm, easing GPU to " + Watts + " W"; }
        return null;
    }
}

// Raises GPU power step by step under real load until the CPU gets cut, then settles just below.
public class Tuner {
    public double Watts; public string State = "climb"; public bool Done; public double CapAt;
    readonly double step; double good, clear, drop;
    public Tuner(int start, double stepSeconds) { Watts = start; step = stepSeconds; }
    public string Step(double dt, bool loaded, bool capped) {
        if (Done) return null;
        if (capped) {
            clear = 0; if (State == "recover") return null;
            CapAt = Watts; drop = State == "climb" ? 4 : 2; State = "recover"; Watts = 22; good = 0; return "Limit found at " + CapAt + " W, cooling down";
        }
        if (State == "recover") { clear += dt; if (clear < 12) return null; State = "hold"; Watts = Math.Max(22, CapAt - drop); good = 0; return "Recovered, holding " + Watts + " W"; }
        if (loaded) good += dt;
        if (State == "climb" && good >= step) {
            good = 0; if (Watts >= 80) { Done = true; return "Tuned: " + Watts + " W"; }
            double ok = Watts; Watts = Math.Min(80, Watts + 3); return ok + " W is fine, trying " + Watts + " W";
        }
        if (State == "hold" && good >= 4 * step) { Done = true; return "Tuned: " + Watts + " W"; }
        return null;
    }
    public string Progress { get { return Done ? "done" : State == "recover" ? "cooling down" : (State == "climb" ? "testing " : "confirming ") + Watts + " W, " + (int)good + " of " + (int)(State == "climb" ? step : 4 * step) + " s"; } }
}

// Takes over from the laptop's own thermal rule while that is switched off. Instead of dropping the CPU to 25 W it lowers the CPU limit
// a watt or so at a time, and it hands back to the laptop's rule when something gets too hot, unreadable or slow.
public class Unlocker {
    public enum Act { None, RuleOff, RuleOn, Reset }     // Reset = reload the firmware's table, which clears a cut that is already active
    public const int Floor = 32, GpuWarm = 86, GpuStop = 88, CpuWarm = 93, CpuStop = 98, BoardWarm = 70, BoardStop = 76, Board2Stop = 72, MemWarm = 92, MemStop = 98, FanMin = 5000;
    public readonly int Goal; public double Cpu; public string State = "arming", Say; public int Stops, Resets;
    double t, bad, blind, slow, cool, calm, wait; int cutRow, again;
    public Unlocker(int goal) { Goal = Math.Max(Floor, goal); Cpu = Goal; }
    Act To(string state, Act a, string say) { State = state; t = bad = blind = slow = cool = calm = wait = 0; cutRow = 0; Say = say; return a; }
    Act Stop(string why) {
        if (++Stops >= 3) return To("given up", Act.RuleOn, "Laptop's own protection is back on for good: " + why + ". Choose the mode again to retry");
        return To("protected", Act.RuleOn, "Laptop's own protection is back on: " + why);
    }
    Act Clear(string why) { if (++Resets > 3) { Stops = 9; return Stop(why); } return To("arming", Act.Reset, null); }
    // rule: 1 on, 0 off, -1 unreadable. cut: the CPU sits at 25 W right now
    public Act Step(double dt, int gpu, long cpu, double mem, int board, int board2, long fan, int rule, bool mains, bool cut) {
        Say = null; t += dt;
        if (State == "given up") return rule == 0 ? Act.RuleOn : Act.None;
        if (!mains) { if (State != "battery") return To("battery", Act.RuleOn, "On battery: the laptop's own limits are back on"); return rule == 0 ? Act.RuleOn : Act.None; }
        if (State == "battery") return To("arming", Act.None, null);
        if (cpu <= 0 || board <= 0 || board2 <= 0 || fan < 0 || rule < 0) { blind += dt; return State == "open" && blind >= 5 ? Stop("a sensor stopped answering") : Act.None; }
        blind = 0;
        string hot = gpu >= GpuStop ? "GPU at " + gpu + " °C" : cpu >= CpuStop ? "CPU at " + cpu + " °C" : board >= BoardStop ? "board at " + board + " °C" : board2 >= Board2Stop ? "second board sensor at " + board2 + " °C" : mem >= MemStop ? "GPU memory at " + mem + " °C" : null;
        bad = hot != null ? bad + dt : 0;
        if (State == "protected") {
            if (rule == 0) return Act.RuleOn; cool = gpu < 68 && board < 60 && cpu < 80 ? cool + dt : 0;
            return cool >= 30 ? To("arming", Act.Reset, "Cooled down, trying again") : Act.None;
        }
        if (State == "arming") {
            // The firmware needs a moment to load its full-fan table; after that the fan target is right and no cut is stored
            if (hot != null) return bad >= 3 ? Stop(hot) : Act.None;
            return t < 2.5 ? Act.None : To("open", Act.RuleOff, "The laptop's 25 W rule is off, A16 Control watches the temperatures");
        }
        if (bad >= 3) return Stop(hot);
        if (rule == 1) { if (++again > 10) { Stops = 9; return Stop("something keeps switching it on"); } return Act.RuleOff; }
        slow = t > 15 && fan < FanMin ? slow + dt : 0; if (slow >= 4) return Clear("the fans did not stay at full speed");
        cutRow = cut ? cutRow + 1 : 0; if (cutRow >= 4) return Clear("the CPU was still cut to 25 W");
        if (t >= 300) { t = 60; Resets = 0; again = 0; }
        double over = Math.Max(Math.Max(gpu - GpuWarm, cpu - CpuWarm), Math.Max(board - BoardWarm, mem - MemWarm)); wait += dt;
        if (over >= 0) { calm = 0; if (wait >= 3) { wait = 0; Cpu = Math.Max(Floor, Cpu - (over >= 2 ? 3 : 1)); } }
        else if (over <= -2) { calm += dt; if (calm >= 8 && Cpu < Goal) { calm = 0; Cpu++; } }
        return Act.None;
    }
}

// Turns a power or temperature target into a GPU clock limit, one step per second.
public class ClockController {
    public const int MinClock = 900; readonly int max; public int Limit, Hot = 78; double avg = -1; int prev = -1;
    public ClockController(int maxClock) { max = maxClock; Limit = maxClock; }
    public double Average { get { return Math.Max(0, avg); } }
    // watts > 0: hold that power. watts = 0: as fast as the core and memory temperature limits allow.
    public int Step(double watts, int coreMax, int memMax, int temp, double mem, int clock, double power) {
        avg = avg < 0 ? power : 0.7 * avg + 0.3 * power; if (prev < 0) prev = temp;
        double s = 22 * (coreMax - temp) - 45 * (temp - prev); if (mem > 0) s = Math.Min(s, 8 * (memMax - mem));
        if (watts > 0) { double p = 9 * (watts - avg); s = temp >= Hot ? -60 : p; }
        prev = temp;
        double up = watts > 0 && avg < 0.7 * watts ? 150 : 60;
        Limit = (int)(Limit + Math.Max(-150, Math.Min(up, s)));
        Limit = Math.Max(MinClock, Math.Min(Math.Min(max, clock + 200), Limit)); return Limit;
    }
}

// "Full when hot": full speed under load, automatic when things have been cool for a minute.
public class FanSwitch {
    public bool Full; double cool;
    public bool Step(double dt, int gpu, double mem, long cpu) {
        if (gpu >= 62 || mem >= 66 || cpu >= 88) { Full = true; cool = 0; }
        else if (Full && gpu < 56 && mem <= 62 && cpu < 75) { cool += dt; if (cool >= 60) { Full = false; cool = 0; } } else cool = 0;
        return Full;
    }
}

// Spots the moment the CPU is cut to 25 W and the moment it is let go, from the CPU's own "power limit" flag plus its real power.
// Only for the record: it does not steer anything.
public class CutWatch {
    public bool Cut; int n;
    // Returns 1 when a cut is confirmed, -1 when it is released, otherwise 0. Started is true on the first second of a possible change.
    public bool Started;
    public int Step(double watts, int reason, int cpuLimit) {
        Started = false; if (watts < 0 || reason < 0) return 0;
        bool sign = Cut ? watts > 29 : (cpuLimit == 0 || cpuLimit >= 30) && (reason & 0x800) != 0 && watts > 23 && watts < 27;
        if (!sign) { n = 0; return 0; }
        if (++n == 1) { Started = true; return 0; }
        if (n < 3) return 0;
        n = 0; Cut = !Cut; return Cut ? 1 : -1;
    }
}
public static class CapDetector {
    // The cut holds the CPU at 25 W with low clocks. With our own limit near 25 W the two look the same.
    public static bool Looks(double cpuW, double ghz, double baseGhz, int cpuLimit) { return (cpuLimit == 0 || cpuLimit >= 30) && cpuW > 23.5 && cpuW < 26.5 && ghz > 0 && ghz < baseGhz * 1.3; }
}
}
