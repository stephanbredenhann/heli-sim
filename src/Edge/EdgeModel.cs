using System; using System.Collections.Generic;
namespace HeliSim.Edge;

// Model data in EdgeTX's own terms and ranges. Edit freely, then call IGame.EdgeChanged() (or EdgeRadio.Apply()).
// Names used everywhere (1-based, as the radio shows them):
//   sources  "Rud" "Ele" "Thr" "Ail" "S1" "S2" "SA".."SH" "I1".."I32" "CH1".."CH32" "L1".."L64" "GV1".."GV9"
//            "TrimRud" "TrimEle" "TrimThr" "TrimAil" "CYC1".."CYC3" "Tmr1".."Tmr3" "MAX" "MIN" "RPM" "VBat" "Curr" "Capa"; "!" in front inverts; "" = none
//   switches "SA0" up, "SA1" middle, "SA2" down ... "SH2", "L1".."L64", "FM0".."FM8", "ON", "ONE"; "!" in front negates; "" = none
// Lists of valid names and labels: EdgeNames.

/// <summary>A number, or a source such as a global variable that supplies it ("GV1", "!GV1", "S1").</summary>
public struct Num : IEquatable<Num>
{
    public int Value; public string? Source;
    public Num(int v) { Value = v; Source = null; }
    public Num(string source) { Value = 0; Source = string.IsNullOrEmpty(source) ? null : source; }
    public readonly bool IsSource => Source != null;
    public readonly bool IsZero => Source == null && Value == 0;
    public static implicit operator Num(int v) => new(v);
    public readonly bool Equals(Num o) => Value == o.Value && Source == o.Source;
    public override readonly bool Equals(object? o) => o is Num n && Equals(n);
    public override readonly int GetHashCode() => HashCode.Combine(Value, Source);
    public static bool operator ==(Num a, Num b) => a.Equals(b);
    public static bool operator !=(Num a, Num b) => !a.Equals(b);
    public override readonly string ToString() => Source ?? Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public enum CurveRefType { Diff, Expo, Function, Custom }
/// <summary>Shape on an input or mix line. Function values: 1 x>0, 2 x&lt;0, 3 |x|, 4 f>0, 5 f&lt;0, 6 |f|. Custom: curve number 1..32, negative = mirrored input.</summary>
public struct CurveRef { public CurveRefType Type; public Num Value; public CurveRef(CurveRefType t, Num v) { Type = t; Value = v; } public readonly bool None => Value.IsZero; }

public enum InputSide { Off, Negative, Positive, Both } // which half of the stick this line covers (YAML "mode")
/// <summary>One line of an input. Several lines may share an input: the first active one wins.</summary>
public sealed class InputLine
{
    public int Input = 1;                       // 1..32
    public string Name = "";                    // line name, up to 6 characters
    public string Source = "";
    public Num Weight = 100, Offset = 0;        // -100..100
    public CurveRef Curve;
    public string Switch = "";
    public int FlightModesOff;                  // bit n set = line is off in flight mode n
    public int Scale;                           // telemetry sources only: the value that counts as 100 %
    public InputSide Side = InputSide.Both;
    public string Trim = "ON";                  // "ON" the stick's own trim, "OFF", or "TrimRud"...
}

public enum Multiplex { Add, Multiply, Replace }
/// <summary>One mixer line. Lines of a channel are applied top to bottom.</summary>
public sealed class MixLine
{
    public int Channel = 1;                     // 1..32
    public string Name = "";
    public string Source = "";
    public Num Weight = 100, Offset = 0;        // -500..500
    public CurveRef Curve;
    public string Switch = "";
    public int FlightModesOff;
    public Multiplex Multiplex;
    public bool IncludeTrim = true;
    public int DelayUp, DelayDown, SlowUp, SlowDown; // tenths of a second (hundredths when the matching Fine flag is set), 0..250
    public bool DelayFine, SlowFine;
    public int Warning;                         // 0..3 beeps
}

/// <summary>Output (servo) settings. Tenths of a percent, like the radio stores them: 1000 = 100 %.</summary>
public sealed class OutputLine
{
    public string Name = "";
    public int Min = -1000, Max = 1000;         // -1000..0 and 0..1000, or to 1500 with ExtendedLimits
    public int Subtrim;                         // -1000..1000
    public bool Reverse, Symmetrical;
    public int Curve;                           // 0 none, 1..32, negative = mirrored
    public int PpmCenter;                       // microseconds from 1500, kept but without effect in the sim
}

/// <summary>2 to 17 points, percent. X is null for evenly spaced ("standard") curves, otherwise all X including -100 and 100.</summary>
public sealed class Curve
{
    public string Name = ""; public bool Smooth;
    public int[] Y = { 0, 0, 0, 0, 0 }; public int[]? X;
    public Curve() { }
    public Curve(string name, params int[] y) { Name = name; Y = y; }
    public bool IsEmpty { get { if (Name != "" || Smooth || X != null || Y.Length != 5) return false; foreach (int v in Y) if (v != 0) return false; return true; } }
}

/// <summary>Trim of one stick in one flight mode. Value is used when Mode is Own or AddToMode.</summary>
public struct Trim
{
    public int Value;                           // -128..128, or -512..512 with ExtendedTrims
    public int UseMode;                         // whose trim: this flight mode's own number = own trim, another number = share that one
    public bool Add;                            // own value on top of UseMode's
    public bool Off;
}
public sealed class FlightMode
{
    public string Name = ""; public string Switch = "";  // mode 0 is the default and has no switch; the lowest numbered active mode wins
    public int FadeIn, FadeOut;                 // tenths of a second
    public Trim[] Trims = new Trim[4];          // Rud, Ele, Thr, Ail
    /// <summary>Value of each global variable, -1024..1024; 1025 + n means "use flight mode n's" (counting without this mode).</summary>
    public int[] GVars = new int[9];
}

public enum LogicFunc
{
    None, VEqual, VAlmostEqual, VGreater, VLess, AbsGreater, AbsLess, And, Or, Xor, Edge, Equal, Greater, Less, DiffGreater, AbsDiffGreater, Timer, Sticky
}
/// <summary>Logical switch. The V fields depend on Func:
/// VEqual..AbsLess, DiffGreater, AbsDiffGreater: SourceA against Value; Equal, Greater, Less: SourceA against SourceB;
/// And, Or, Xor: SwitchA, SwitchB; Sticky: SwitchA sets, SwitchB clears; Edge: SwitchA held between TimeA and TimeB; Timer: on for TimeA, off for TimeB.</summary>
public sealed class LogicalSwitch
{
    public LogicFunc Func;
    public string SourceA = "", SourceB = "", SwitchA = "", SwitchB = "";
    public int Value;                           // percent for sticks/channels, the raw number for GVs, timers and telemetry
    public int TimeA, TimeB;                    // tenths of a second. Edge: TimeB 0 = no upper limit, -1 = as soon as TimeA has passed
    public string And = "";
    public int Delay, Duration;                 // tenths of a second
    public bool Persistent, State;              // sticky switches can survive a restart
}

public sealed class GVar { public string Name = ""; public int Min = -1024, Max = 1024; public bool Popup, OneDecimal, Percent; }

public enum TimerMode { Off, On, Start, Throttle, ThrottlePercent, ThrottleStart }
public sealed class TimerSetup
{
    public string Name = ""; public TimerMode Mode; public string Switch = ""; public int Start; // seconds, 0 = counts up
    public bool MinuteBeep, ShowElapsed; public int Countdown;  // 0 silent, 1 beeps, 2 voice, 3 haptic
    public bool Persistent; public int Value;
}

public enum SpecialFunc { OverrideChannel, AdjustGVar, ResetTimer, SetTimer, ResetTrims, InstantTrim, PlaySound, Unsupported }
public enum GVarAdjust { Constant, Source, GVar, Increment, SourceRaw } // Source: in percent; SourceRaw: -1024..1024
public sealed class SpecialFunction
{
    public string Switch = ""; public SpecialFunc Func; public bool Enabled = true;
    public int Index = 1;                       // channel, global variable, sound or timer number (ResetTimer 0 = all timers)
    public int Value;                           // override percent, constant, increment, seconds
    public GVarAdjust Adjust; public string Source = "";
    public string Original = "";                // text of an imported function the sim does not run
}

public enum SwashType { None, Deg120, Deg120X, Deg140, Deg90 }
/// <summary>EdgeTX's own swash mixer (CYC1..3). Leave it off with a flybarless helicopter.</summary>
public sealed class HeliSwash { public SwashType Type; public int Ring; public string Collective = "", Aileron = "", Elevator = ""; public int CollectiveWeight, AileronWeight, ElevatorWeight; }

public sealed class EdgeModel
{
    public const int MaxInputs = 32, MaxInputLines = 64, MaxChannels = 32, MaxMixes = 64, MaxCurves = 32, MaxPoints = 17, MaxCurvePoints = 512, MaxModes = 9, MaxLogical = 64, MaxGVars = 9, MaxTimers = 3, MaxFunctions = 64;

    public string Name = "Heli";
    public string[] InputNames = Fill(MaxInputs);
    public List<InputLine> Inputs = new();                       // kept sorted by Input
    public List<MixLine> Mixes = new();                          // kept sorted by Channel
    public OutputLine[] Outputs = New<OutputLine>(MaxChannels);
    public Curve[] Curves = New<Curve>(MaxCurves);
    public FlightMode[] FlightModes = NewModes();
    public LogicalSwitch[] Logical = New<LogicalSwitch>(MaxLogical);
    public GVar[] GVars = New<GVar>(MaxGVars);
    public TimerSetup[] Timers = New<TimerSetup>(MaxTimers);
    public List<SpecialFunction> Functions = new();
    public HeliSwash Swash = new();
    public bool ExtendedLimits, ExtendedTrims, ThrottleReversed, ThrottleTrimIdleOnly; // the last one is EdgeTX's "throttle trim: idle only"
    public string ThrottleSource = "Thr";                        // drives throttle timers: "Thr", "S1", "S2" or "CH1".."CH32"

    static string[] Fill(int n) { var a = new string[n]; Array.Fill(a, ""); return a; }
    static T[] New<T>(int n) where T : new() { var a = new T[n]; for (int i = 0; i < n; i++) a[i] = new T(); return a; }
    static FlightMode[] NewModes()
    {
        var a = New<FlightMode>(MaxModes);
        for (int m = 0; m < MaxModes; m++) { for (int t = 0; t < 4; t++) a[m].Trims[t].UseMode = 0; for (int g = 0; g < MaxGVars; g++) a[m].GVars[g] = m == 0 ? 0 : 1025; }
        return a;
    }
}
