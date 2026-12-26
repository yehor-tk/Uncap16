// Decisions only, no hardware: these classes can be tested on a simulated laptop.
using System;

namespace A16 {
// Takes over from the laptop's own thermal rule while that is switched off. Instead of dropping the CPU to 25 W it lowers the CPU limit
// a watt or so at a time, and it hands back to the laptop's rule when something gets too hot, unreadable or slow.
public class Unlocker {
    public enum Act { None, RuleOn, Open }      // Open = reload the firmware's table, which erases a stored cut, and switch the rule off at once (see Takeover)
    public const int Floor = 32, GpuWarm = 86, GpuStop = 88, CpuWarm = 93, CpuStop = 98, BoardWarm = 70, BoardStop = 76, Board2Stop = 72, MemWarm = 92, MemStop = 98, FanMin = 5000;
    public int Goal; public double Cpu; public string State = "arming", Say; public int Stops, Resets;
    double t, bad, blind, slow, cool, calm, wait; int cutRow, again;
    public Unlocker(int goal) { Goal = goal; Cpu = goal; }
    // The slider moved: follow it at once, unless heat is already holding the limit lower
    public void Aim(int goal) { Cpu = Cpu >= Goal ? goal : Math.Min(Cpu, goal); Goal = goal; calm = 0; }
    Act To(string state, Act a, string say) { State = state; t = bad = blind = slow = cool = calm = wait = 0; cutRow = 0; Say = say; return a; }
    Act Stop(string why) {
        if (++Stops >= 3) return To("given up", Act.RuleOn, "Laptop's own protection is back on for good: " + why + ". Choose the mode again to retry");
        return To("protected", Act.RuleOn, "Laptop's own protection is back on: " + why);
    }
    Act Clear(string why) { if (++Resets > 3) { Stops = 9; return Stop(why); } return To("open", Act.Open, null); }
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
            return cool >= 30 ? To("open", Act.Open, "Cooled down, the laptop's 25 W rule is off again") : Act.None;
        }
        if (State == "arming") {
            if (hot != null) return bad >= 3 ? Stop(hot) : Act.None;
            return t < 1 ? Act.None : To("open", Act.Open, "The laptop's 25 W rule is off, A16 Control watches the temperatures");
        }
        if (bad >= 3) return Stop(hot);
        if (rule == 1) { if (++again > 10) { Stops = 9; return Stop("something keeps switching it on"); } return Act.Open; }      // a cut may be stored again already, so the full way
        slow = t > 15 && fan < FanMin ? slow + dt : 0; if (slow >= 4) return Clear("the fans did not stay at full speed");
        cutRow = cut ? cutRow + 1 : 0; if (cutRow >= 4) return Clear("the CPU was still cut to 25 W");
        if (t >= 300) { t = 60; Resets = 0; again = 0; }
        double over = Math.Max(Math.Max(gpu - GpuWarm, cpu - CpuWarm), Math.Max(board - BoardWarm, mem - MemWarm)); wait += dt;
        if (over >= 0) { calm = 0; if (wait >= 3) { wait = 0; Cpu = Math.Max(Math.Min(Floor, Goal), Cpu - (over >= 2 ? 3 : 1)); } }
        else if (over <= -2) { calm += dt; if (calm >= 8 && Cpu < Goal) { calm = 0; Cpu++; } }
        return Act.None;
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
    public int Step(double watts, int reason, bool possible, double from) {
        Started = false; if (watts < 0 || reason < 0) return 0;
        bool sign = Cut ? watts > 29 : possible && (reason & 0x800) != 0 && watts > from && watts < 27;
        if (!sign) { n = 0; return 0; }
        if (++n == 1) { Started = true; return 0; }
        if (n < 3) return 0;
        n = 0; Cut = !Cut; return Cut ? 1 : -1;
    }
}
}
