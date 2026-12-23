using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Text; using HeliSim.Edge;

/// <summary>EdgeTX engine. The EXPO, CURVE and LIMIT rows were printed by the firmware's own functions (2.11 mixer.cpp and curves.cpp, compiled on a PC); the rest is worked out by hand from the same source.</summary>
static class EdgeTests
{
    static int bad, count; static void Check(string n, bool ok, string d = "") { count++; if (ok) return; bad++; Console.WriteLine($"  FAIL {n} {d}"); }
    static void Eq(string n, double got, double want) => Check(n, got == want, $"got {got}, want {want}");
    static readonly int[] Xs = { -1024, -1000, -700, -512, -300, -1, 0, 1, 77, 300, 512, 700, 1000, 1024 };

    static EdgeRadio R(Action<EdgeModel> f) { var m = new EdgeModel(); f(m); return new EdgeRadio { Model = m, SwitchesKnown = true }; }
    static MixLine Mx(int ch, string src, int w = 100) => new() { Channel = ch, Source = src, Weight = w };
    static int Ch(EdgeRadio r, int ch) => (int)Math.Round(r.Channels[ch - 1] * 1024);
    static void Ticks(EdgeRadio r, int n) { for (int i = 0; i < n; i++) r.Step(0.01); }
    static void Row(string n, EdgeRadio r, string want, int add = 0)
    {
        var w = want.Split(' ').Select(int.Parse).ToArray(); for (int i = 0; i < Xs.Length; i++) { r.Hardware.Ail = Xs[i] / 1024.0; r.Step(0.01); Eq($"{n} x={Xs[i]}", Ch(r, 1), w[i]); }
    }

    public static int Run()
    {
        bad = count = 0; Curves(); Limits(); Mixer(); Time(); Modes(); Logic(); Functions(); TimersTest(); Defaults(); Import(); Broken(); Storage(); Speed(); Console.WriteLine($"  {count} checks"); return bad;
    }

    static void Curves()
    {
        EdgeRadio Ex(int k) => R(m => { m.Inputs.Add(new InputLine { Source = "Ail", Curve = new(CurveRefType.Expo, k) }); m.Mixes.Add(Mx(1, "I1")); });
        Row("expo 20", Ex(20), "-1024 -991 -626 -436 -245 -1 0 1 62 245 436 626 991 1024"); Row("expo 35", Ex(35), "-1024 -984 -569 -377 -204 -1 0 1 50 204 377 569 984 1024");
        Row("expo 100", Ex(100), "-1024 -954 -327 -128 -26 0 0 0 0 26 128 327 954 1024"); Row("expo -40", Ex(-40), "-1024 -1010 -816 -665 -444 -2 0 2 132 444 665 816 1010 1024");
        EdgeRadio Cv(Curve c, int n = 1) => R(m => { m.Curves[0] = c; m.Mixes.Add(Mx(1, "Ail")); m.Mixes[0].Curve = new(CurveRefType.Custom, n); });
        int[] y = { -100, 40, 60, 35, 100 }, y2 = { -80, -10, 30, 55, 90, 100 }, x2 = { -100, -60, -20, 25, 70, 100 };
        var uneven = Cv(new("uneven", -100, -40, 0, 20, 60, 75));
        for (int x = 1021; x <= 1024; x++)
        {
            uneven.Hardware.Ail = x / 1024.0; uneven.Step(0.01);
            Eq($"uneven curve endpoint at {x}", Ch(uneven, 1), 768);
        }
        Row("curve", Cv(new("a", y)), "-1024 -956 -116 409 494 614 614 613 575 464 358 602 992 1024"); Row("smooth", Cv(new("a", y) { Smooth = true }), "-1024 -955 4 410 572 614 614 614 598 453 358 505 991 1024");
        Row("custom x", Cv(new("a", y2) { X = x2 }), "-819 -777 -252 0 212 420 421 421 463 597 762 908 1015 1024"); Row("custom x smooth", Cv(new("a", y2) { X = x2, Smooth = true }), "-819 -777 -232 25 230 428 428 429 465 594 770 912 1016 1024");
        Row("3 points", Cv(new("a", -30, 20, 90)), "-307 -295 -145 -51 54 204 204 205 258 414 563 694 904 921");
        Row("mirrored", Cv(new("a", y), -1), "1024 992 602 358 464 613 614 614 583 494 409 -116 -956 -1024");
        int F(int f, double x) { var r = R(m => { m.Mixes.Add(Mx(1, "Ail")); m.Mixes[0].Curve = new(CurveRefType.Function, f); }); r.Hardware.Ail = x; r.Step(0.01); return Ch(r, 1); }
        int[,] w = { { 0, 512 }, { -512, 0 }, { 512, 512 }, { 0, 1024 }, { -1024, 0 }, { -1024, 1024 } }; for (int f = 1; f <= 6; f++) { Eq($"function {f} at -50", F(f, -0.5), w[f - 1, 0]); Eq($"function {f} at 50", F(f, 0.5), w[f - 1, 1]); }
        int D(int k, double x) { var r = R(m => { m.Mixes.Add(Mx(1, "Ail")); m.Mixes[0].Curve = new(CurveRefType.Diff, k); }); r.Hardware.Ail = x; r.Step(0.01); return Ch(r, 1); }
        Eq("diff 50 low", D(50, -0.5), -256); Eq("diff 50 high", D(50, 0.5), 512); Eq("diff -30 high", D(-30, 0.5), 358); Eq("diff -30 low", D(-30, -0.5), -512); // 512 * 0.7 = 358.4
    }

    static void Limits()
    {
        EdgeRadio L(OutputLine o) => R(m => { m.Outputs[0] = o; m.Curves[0] = new("a", -100, 40, 60, 35, 100); m.Mixes.Add(Mx(1, "Ail")); });
        Row("limits plain", L(new()), "-1024 -1000 -700 -512 -300 -1 0 1 77 300 512 700 1000 1024"); Row("limits subtrim", L(new() { Min = -800, Subtrim = 150 }), "-819 -796 -511 -333 -131 153 154 155 219 409 589 749 1004 1024");
        Row("limits symmetrical, reversed", L(new() { Min = -800, Subtrim = 150, Symmetrical = true, Reverse = true }), "665 646 406 256 86 -153 -154 -155 -231 -454 -666 -854 -1024 -1024"); Row("limits extended", L(new() { Min = -1200, Max = 1100, Subtrim = -50 }), "-1229 -1201 -856 -640 -396 -52 -51 -50 38 294 538 754 1098 1126");
    }

    static void Mixer()
    {
        int M(double ail, double ele, params MixLine[] l) { var r = R(m => m.Mixes.AddRange(l)); r.Hardware.Ail = ail; r.Hardware.Ele = ele; r.Step(0.01); return Ch(r, 1); }
        Eq("weight", M(0.5, 0, Mx(1, "Ail", 50)), 256); Eq("weight clips", M(0.5, 0, Mx(1, "Ail", 300)), 1024); Eq("add", M(0.5, 0.25, Mx(1, "Ail"), Mx(1, "Ele")), 768);
        var mul = Mx(1, "Ele", 50); mul.Multiplex = Multiplex.Multiply; Eq("multiply", M(0.5, 1, Mx(1, "Ail"), mul), 256);
        var rep = Mx(1, "Ele", 50); rep.Multiplex = Multiplex.Replace; Eq("replace", M(1, 0.5, Mx(1, "Ail"), rep), 256); var first = Mx(1, "Ail"); first.Multiplex = Multiplex.Multiply; Eq("first line ignores multiplex", M(0.5, 0, first), 512);
        var off = Mx(1, "Ail"); off.Offset = 25; Eq("offset", M(0.5, 0, off), 768); Eq("inverted source", M(0.5, 0, Mx(1, "!Ail")), -512); Eq("MIN", M(0, 0, Mx(1, "MIN")), -1024);
        var r = R(m => { m.Mixes.Add(Mx(1, "CH2")); m.Mixes.Add(Mx(2, "CH3")); m.Mixes.Add(Mx(3, "Ail", 50)); }); r.Hardware.Ail = 1; r.Step(0.01); Eq("channel chain settles in one step", Ch(r, 1), 512);
        r = R(m => { m.Mixes.Add(Mx(2, "Ail")); m.Mixes.Add(Mx(1, "Ele")); m.Mixes.Add(Mx(2, "MAX", 10)); }); r.Hardware.Ail = 0.5; r.Hardware.Ele = -0.5; r.Step(0.01); Eq("unsorted lines", Ch(r, 2), 614); Eq("unsorted lines, other channel", Ch(r, 1), -512); Check("active flags follow the list", r.ActiveMixes[0] && r.ActiveMixes[1] && r.ActiveMixes[2] && !r.ActiveMixes[3]);
        // inputs: first active line wins, half-stick lines, dual rate, GV weight
        r = R(m => { m.Inputs.Add(new InputLine { Source = "Ail", Weight = 50, Switch = "SA2" }); m.Inputs.Add(new InputLine { Source = "Ail", Offset = 10 }); m.Mixes.Add(Mx(1, "I1")); }); r.Hardware.Ail = 0.5; r.Step(0.01); Eq("rate high", Ch(r, 1), 614); r.Hardware.SA = 1; r.Step(0.01); Eq("rate low", Ch(r, 1), 256);
        r = R(m => { m.Inputs.Add(new InputLine { Source = "Ail", Weight = 50, Side = InputSide.Positive }); m.Inputs.Add(new InputLine { Source = "Ail", Side = InputSide.Negative }); m.Mixes.Add(Mx(1, "I1")); }); r.Hardware.Ail = 0.5; r.Step(0.01); Eq("side up", Ch(r, 1), 256); r.Hardware.Ail = -0.5; r.Step(0.01); Eq("side down", Ch(r, 1), -512);
        // 120 degree swash: 1024*50% pitch and collective: cyc1 = c-p, cyc2 = c+p/2
        r = R(m => { m.Swash = new HeliSwash { Type = SwashType.Deg120, Collective = "Thr", Aileron = "Ail", Elevator = "Ele", CollectiveWeight = 50, AileronWeight = 50, ElevatorWeight = 50 }; for (int i = 1; i < 4; i++) m.Mixes.Add(Mx(i, "CYC" + i)); }); r.Hardware.Thr = 0.5; r.Hardware.Ele = 1; r.Step(0.01); Eq("swash 1", Ch(r, 1), -256); Eq("swash 2", Ch(r, 2), 512); r.Hardware.Ele = 0; r.Hardware.Ail = 1; r.Step(0.01); Eq("swash roll", Ch(r, 2), 256 + 443); // 512-64-4-1
    }

    static void Time()
    {
        var r = R(m => { m.Mixes.Add(Mx(1, "SA")); m.Mixes[0].SlowUp = 10; }); r.Hardware.SA = -1; r.Step(0.01); Eq("slow starts at the target", Ch(r, 1), -1024);
        r.Hardware.SA = 1; Ticks(r, 10); Eq("slow after 0.1 s", Ch(r, 1), -820); Ticks(r, 90); Eq("slow after 1 s", Ch(r, 1), 1023); r.Hardware.SA = -1; r.Step(0.01); Eq("no slow down", Ch(r, 1), -1024); // 524288/100 = 5242 per tick, floor
        r = R(m => { m.Mixes.Add(Mx(1, "MAX")); m.Mixes[0].Switch = "SB2"; m.Mixes[0].DelayUp = 5; m.Mixes[0].DelayDown = 2; }); r.Hardware.SB = -1; Ticks(r, 5); r.Hardware.SB = 1; Ticks(r, 50); Eq("delay up holds", Ch(r, 1), 0); Ticks(r, 1); Eq("delay up over", Ch(r, 1), 1024);
        r.Hardware.SB = -1; Ticks(r, 20); Eq("delay down holds", Ch(r, 1), 1024); Ticks(r, 1); Eq("delay down over", Ch(r, 1), 0);
        r = R(m => { m.Mixes.Add(Mx(1, "Ail")); m.Mixes[0].SlowUp = m.Mixes[0].SlowDown = 5; }); r.Step(0.01); r.Hardware.Ail = 1; var q = R(m => { m.Mixes.Add(Mx(1, "Ail")); m.Mixes[0].SlowUp = m.Mixes[0].SlowDown = 5; }); q.Step(0.01); q.Hardware.Ail = 1; for (int i = 0; i < 200; i++) r.Step(0.001); for (int i = 0; i < 12; i++) q.Step(1 / 60.0); Check("same speed at 1 kHz and 60 Hz", Math.Abs(Ch(r, 1) - Ch(q, 1)) <= 21 && Ch(r, 1) > 700, $"{Ch(r, 1)} {Ch(q, 1)}");
    }

    static void Modes()
    {
        var r = R(m => { m.FlightModes[1].Switch = "SB2"; m.FlightModes[1].FadeIn = 10; m.Mixes.Add(Mx(1, "MIN")); m.Mixes[0].FlightModesOff = 0x1fe; m.Mixes.Add(Mx(1, "MAX")); m.Mixes[1].FlightModesOff = 1; }); r.Hardware.SB = -1; r.Step(0.01); Eq("mode 0", Ch(r, 1), -1024);
        r.Hardware.SB = 1; Ticks(r, 1); Eq("fade starts", Ch(r, 1), -1024); Eq("mode number", r.FlightMode, 1); Ticks(r, 50); Eq("fade half way", Ch(r, 1), -1); Ticks(r, 50); Eq("fade nearly there", Ch(r, 1), 1023); Ticks(r, 1); Eq("fade done", Ch(r, 1), 1024);
        r = R(m => { m.FlightModes[1].Switch = "SB2"; m.FlightModes[2].Switch = "SA2"; m.FlightModes[0].Trims[3].Value = 50; m.FlightModes[1].Trims[3] = new Trim { UseMode = 1, Value = -20 }; m.FlightModes[2].Trims[3] = new Trim { UseMode = 1, Add = true, Value = 5 }; m.FlightModes[0].GVars[0] = 40; m.FlightModes[1].GVars[0] = 70; m.FlightModes[2].GVars[0] = 1025 + 1;
            m.Inputs.Add(new InputLine { Source = "Ail" }); m.Mixes.Add(Mx(1, "I1")); m.Mixes.Add(new MixLine { Channel = 2, Source = "MAX", Weight = new Num("GV1") }); m.Mixes.Add(new MixLine { Channel = 3, Source = "I1", IncludeTrim = false }); });
        r.Step(0.01); Eq("trim", Ch(r, 1), 100); Eq("no trim", Ch(r, 3), 0); Eq("gv", Ch(r, 2), 410); r.Hardware.SB = 1; r.Step(0.01); Eq("own trim", Ch(r, 1), -40); Eq("own gv", Ch(r, 2), 717); r.Hardware.SA = 1; r.Step(0.01); Eq("lowest mode wins", r.FlightMode, 1);
        r.Hardware.SB = 0; r.Step(0.01); Eq("mode 2", r.FlightMode, 2); Eq("added trim", Ch(r, 1), -30); Eq("linked gv", Ch(r, 2), 717); r.SetTrim(3, 0); Eq("trim button writes the own part", r.Model.FlightModes[2].Trims[3].Value, 20);
        r = R(m => { m.ThrottleTrimIdleOnly = true; m.Mixes.Add(Mx(1, "Thr")); }); r.Hardware.Thr = 1; r.Step(0.01); Eq("idle trim, stick up", Ch(r, 1), 1024); r.Hardware.Thr = -1; r.Step(0.01); Eq("idle trim, stick down", Ch(r, 1), -1024 + 256); r.SetTrim(2, -128); r.Step(0.01); Eq("idle trim at its bottom", Ch(r, 1), -1024);
    }

    static void Logic()
    {
        EdgeRadio L(LogicalSwitch l) => R(m => m.Logical[0] = l); void Ail(EdgeRadio r, int x) { r.Hardware.Ail = x / 1024.0; r.Step(0.01); }
        var percent = R(m => {
            m.Logical[0] = new() { Func = LogicFunc.VGreater, SourceA = "Ail", Value = 0 };
            m.Logical[1] = new() { Func = LogicFunc.VGreater, SourceA = "L1", Value = 100 };
            m.Logical[2] = new() { Func = LogicFunc.VGreater, SourceA = "L1", Value = 99 };
        });
        Ail(percent, 512); Check("logical source uses percent", percent.Logical[0] && !percent.Logical[1] && percent.Logical[2]);
        var r = L(new() { Func = LogicFunc.VGreater, SourceA = "Ail", Value = 50 }); Ail(r, 512); Check("a>x at x", !r.Logical[0]); Ail(r, 513); Check("a>x above", r.Logical[0]); r = L(new() { Func = LogicFunc.VAlmostEqual, SourceA = "Ail", Value = 50 }); Ail(r, 527); Check("a~x inside", r.Logical[0]); Ail(r, 528); Check("a~x outside", !r.Logical[0]);
        r = L(new() { Func = LogicFunc.AbsGreater, SourceA = "Ail", Value = 50 }); Ail(r, -600); Check("|a|>x", r.Logical[0]); r = L(new() { Func = LogicFunc.Less, SourceA = "Ail", SourceB = "Ele" }); Ail(r, -1); Check("a<b", r.Logical[0]); r = L(new() { Func = LogicFunc.Xor, SwitchA = "SA2", SwitchB = "SB2" }); r.Hardware.SA = 1; r.Step(0.01); Check("xor", r.Logical[0]); r.Hardware.SB = 1; r.Step(0.01); Check("xor both", !r.Logical[0]);
        r = L(new() { Func = LogicFunc.AbsDiffGreater, SourceA = "Ail", Value = 10 }); Ail(r, 0); Check("|d|>=x still", !r.Logical[0]); Ail(r, 200); Check("|d|>=x moved", r.Logical[0]); Ticks(r, 10); Check("|d|>=x held 100 ms", r.Logical[0]); Ticks(r, 1); Check("|d|>=x over", !r.Logical[0]);
        r = L(new() { Func = LogicFunc.And, SwitchA = "SA2", SwitchB = "ON", Delay = 5, Duration = 10 }); r.Step(0.01); r.Hardware.SA = 1; Ticks(r, 40); Check("delay", !r.Logical[0]); Ticks(r, 20); Check("after delay", r.Logical[0]); Ticks(r, 110); Check("after duration", !r.Logical[0]);
        r = L(new() { Func = LogicFunc.Sticky, SwitchA = "SA2", SwitchB = "SB2" }); Ticks(r, 20); r.Hardware.SA = 1; Ticks(r, 12); Check("sticky set", r.Logical[0]); r.Hardware.SA = -1; Ticks(r, 20); Check("sticky stays", r.Logical[0]); r.Hardware.SB = 1; Ticks(r, 25); Check("sticky cleared", !r.Logical[0]); r.Hardware.SA = 1; Ticks(r, 25); Check("sticky set again while the clear switch is held", r.Logical[0]);
        r = L(new() { Func = LogicFunc.Edge, SwitchA = "SA2", TimeA = 5, TimeB = 15 }); bool Hold(int ticks) { r.Hardware.SA = -1; Ticks(r, 30); r.Hardware.SA = 1; Ticks(r, ticks); r.Hardware.SA = -1; bool on = false; for (int i = 0; i < 15; i++) { r.Step(0.01); on |= r.Logical[0]; } return on; }
        Check("edge short", !Hold(30)); Check("edge right", Hold(100)); Check("edge long", !Hold(200)); r.Model.Logical[0].TimeB = -1; r.Apply(); r.Hardware.SA = 1; int hits = 0; for (int i = 0; i < 200; i++) { r.Step(0.01); if (r.Logical[0]) hits++; } Eq("edge instant pulses 0.1 s", hits, 10);
        r = L(new() { Func = LogicFunc.Timer, TimeA = 3, TimeB = 2 }); hits = 0; Ticks(r, 50); for (int i = 0; i < 500; i++) { r.Step(0.01); if (r.Logical[0]) hits++; } Eq("timer duty 3:2", hits, 300);
        r = R(m => { m.Logical[0] = new() { Func = LogicFunc.And, SwitchA = "SA2", SwitchB = "ON", And = "!SB2" }; m.Mixes.Add(Mx(1, "L1")); }); r.Hardware.SA = 1; r.Step(0.01); Eq("switch as source", Ch(r, 1), 1024); r.Hardware.SB = 1; r.Step(0.01); Eq("and-switch", Ch(r, 1), -1024);
        r = L(new() { Func = LogicFunc.VGreater, SourceA = "RPM", Value = 1500 }); r.Telemetry[0] = 1800; r.Step(0.01); Check("telemetry off", !r.Logical[0]); r.TelemetryOn = true; r.Step(0.01); Check("telemetry on", r.Logical[0]);
    }

    static void Functions()
    {
        var r = R(m => { m.Mixes.Add(Mx(3, "MAX")); m.Functions.Add(new() { Switch = "SF0", Func = SpecialFunc.OverrideChannel, Index = 3, Value = -100 }); m.Functions.Add(new() { Switch = "SA2", Func = SpecialFunc.AdjustGVar, Index = 1, Adjust = GVarAdjust.Increment, Value = 5 }); m.Functions.Add(new() { Switch = "SB2", Func = SpecialFunc.AdjustGVar, Index = 2, Adjust = GVarAdjust.Source, Source = "S1" }); m.Functions.Add(new() { Switch = "SC2", Func = SpecialFunc.InstantTrim }); m.GVars[0].Max = 8; m.Inputs.Add(new InputLine { Source = "Ail" }); m.Mixes.Add(Mx(1, "I1")); });
        r.Hardware.SF = -1; r.Step(0.01); Eq("override", Ch(r, 3), -1024); r.Hardware.SF = 1; r.Step(0.01); Eq("override off", Ch(r, 3), 1024); r.Hardware.SA = 1; Ticks(r, 30); Eq("increment once", r.SourceValue("GV1"), 5); r.Hardware.SA = -1; r.Step(0.01); r.Hardware.SA = 1; r.Step(0.01); Eq("increment stops at the maximum", r.SourceValue("GV1"), 8); Eq("written to the model", r.Model.FlightModes[0].GVars[0], 8);
        r.Hardware.SB = 1; r.Hardware.S1 = 0.5; r.Step(0.01); Eq("gv from a knob", r.SourceValue("GV2"), 50); r.Hardware.Ail = 0.1; r.Hardware.SC = 1; Ticks(r, 1); r.Hardware.Ail = 0; r.Step(0.01); Eq("instant trim keeps the attitude", Ch(r, 1), 102);
    }

    static void TimersTest()
    {
        var r = R(m => { m.Mixes.Add(Mx(3, "Thr")); m.ThrottleSource = "CH3"; m.Timers[0] = new() { Mode = TimerMode.Throttle, Start = 60 }; m.Timers[1] = new() { Mode = TimerMode.ThrottlePercent }; m.Timers[2] = new() { Mode = TimerMode.ThrottleStart }; });
        r.Hardware.Thr = -1; Ticks(r, 300); Eq("throttle timer waits", r.TimerValue(0), 60); Eq("start timer waits", r.TimerValue(2), 0); r.Hardware.Thr = 0; Ticks(r, 1000); Eq("throttle timer", r.TimerValue(0), 50); Eq("percent timer runs at half speed", r.TimerValue(1), 5); r.Hardware.Thr = -1; Ticks(r, 500); Eq("throttle timer stops", r.TimerValue(0), 50); Eq("start timer goes on", r.TimerValue(2), 15);
    }

    static void Defaults()
    {
        foreach (var (name, m) in new[] { ("beginner", EdgeModels.Beginner()), ("flybarless", EdgeModels.Flybarless()) })
        {
            bool fbl = name == "flybarless"; var r = new EdgeRadio { Model = m }; Check(name + " before the first step", r.ToControls().ThrottleHold && r.ToControls().Throttle == 0); r.Hardware = new RadioHardware { Thr = 1, SF = 1, SB = -1 }; Ticks(r, 100); Check(name + " holds until switches are known", r.ToControls().ThrottleHold);
            r.SwitchesKnown = true; Check(name + " runs", !r.ToControls().ThrottleHold && Math.Abs(r.ToControls().Throttle - 0.7) < 0.002, r.ToControls().Throttle.ToString()); r.Hardware.SF = 0; Ticks(r, 1); Check(name + " unknown hold switch holds", r.ToControls().ThrottleHold); r.Hardware.SF = -1; Ticks(r, 1); Check(name + " hold", r.ToControls().ThrottleHold && r.Channels[2] == -1);
            r.Hardware = new RadioHardware { Thr = 1, SF = 1, SB = -1, SH = -1, Ail = 1, Ele = 1, Rud = -1 }; Ticks(r, 100); var u = r.ToControls(); double rate = fbl ? 1 : 0.7; Check(name + " signs", Math.Abs(u.Aileron - rate) < 0.002 && Math.Abs(u.Elevator - rate) < 0.002 && Math.Abs(u.Rudder + rate) < 0.002 && Math.Abs(u.Collective - rate) < 0.002, $"{u.Aileron} {u.Elevator} {u.Rudder} {u.Collective}"); Check(name + " normal", u.FlightMode == 0 && !u.Rescue); Check(name + " gain", Math.Abs(r.TailGain - (fbl ? 0.5 : 0.4)) < 0.002);
            r.Hardware.SH = 1; Ticks(r, 1); Check(name + " rescue", r.ToControls().Rescue); r.Hardware.SH = -1; r.Hardware.Thr = -1; Ticks(r, 1); Check(name + " stick down stops the motor", r.ToControls().ThrottleHold);
            foreach (int sb in new[] { 0, 1 }) { r.Hardware.SB = sb; Ticks(r, 100); u = r.ToControls(); Check($"{name} idle-up {sb + 1}", u.FlightMode == (fbl ? sb + 1 : 0) && (fbl ? !u.ThrottleHold && u.Collective == -1 : u.ThrottleHold), $"{u.FlightMode} {u.Throttle} {u.Collective}"); }
            var back = EdgeYaml.Read(EdgeYaml.Write(m)); Check(name + " survives saving", back.Ok && EdgeYaml.Write(back.Model!) == EdgeYaml.Write(m) && back.Changed.Count + back.Ignored.Count == 0, string.Join("; ", back.Changed.Concat(back.Ignored)));
        }
        // Controls.Throttle 0 means "no channel" to the flight controller, so the bottom end must come out as hold
        var t = R(m => m.Mixes.Add(Mx(3, "Thr"))); void At(double x, bool hold) { t.Hardware.Thr = x; t.Step(0.01); var u = t.ToControls(); Check($"throttle channel at {x * 100}%", u.ThrottleHold == hold && (hold ? u.Throttle == 0 : u.Throttle is >= 0.05 and <= 1), $"{u.ThrottleHold} {u.Throttle}"); } At(-1, true); At(-0.99, true); At(-0.92, true); At(-0.88, false); At(0, false); At(1, false);
        t.Map.Thr = 0; t.Step(0.01); Check("no throttle channel holds", t.ToControls().ThrottleHold);
    }

    // Layout as a TX16S writes it, with things the sim leaves out
    const string Real = "semver: 2.11.2\nheader: \n   name: \"T-Rex 700\"\n   bitmap: \"trex.png\"\n   labels: \"Heli\"\ntimers: \n   0: \n      start: 270\n      swtch: \"L1\"\n      value: 0\n      mode: ON\n      countdownBeep: 2\n      minuteBeep: 1\n      name: \"Fly\"\ntelemetryProtocol: 0\nthrTrim: 0\nextendedLimits: 1\nmixData: \n - \n   destCh: 0\n   srcRaw: I0\n   carryTrim: 0\n   mixWarn: 0\n   mltpx: ADD\n   delayPrec: 0\n   speedPrec: 0\n   flightModes: 000000000\n   weight: 100\n   offset: 0\n   swtch: \"NONE\"\n   curve: \n      type: 0\n      value: 0\n   delayUp: 0\n   delayDown: 0\n   speedUp: 0\n   speedDown: 0\n   name: \"Ail\"\n" +
        " - \n   destCh: 2\n   srcRaw: I2\n   mltpx: ADD\n   flightModes: 011111111\n   weight: 100\n   curve: \n      type: 3\n      value: 1\n   name: \"TH0\"\n - \n   destCh: 2\n   srcRaw: MAX\n   mltpx: REPL\n   flightModes: 000000000\n   weight: -100\n   swtch: \"!SF0\"\n   speedUp: 0\n   name: \"Hold\"\n - \n   destCh: 4\n   srcRaw: MAX\n   mltpx: ADD\n   weight: GV1\n   name: \"Gyro\"\n - \n   destCh: 5\n   srcRaw: I2\n   weight: \"gv(1)\"\n   curve: \n      type: 3\n      value: 2\n - \n   destCh: 8\n   srcRaw: tr(3)\n   weight: 100\n - \n   destCh: 9\n   srcRaw: \"!SA\"\n   weight: 50\n   swtch: \"6P13\"\n" +
        "limitData: \n   0: \n      min: 0\n      max: -100\n      ppmCenter: 0\n      offset: 25\n      symetrical: 0\n      revert: 1\n      curve: 0\n      name: \"AIL\"\n   2: \n      min: -200\n      max: 200\n      ppmCenter: 20\n      offset: 0\n      revert: 0\nexpoData: \n - \n   mode: 3\n   scale: 0\n   trimSource: 1\n   srcRaw: Ail\n   weight: 90\n   offset: 0\n   swtch: \"SC0\"\n   curve: \n      type: 1\n      value: 25\n   chn: 0\n   flightModes: 000000000\n   name: \"\"\n - \n   mode: 3\n   srcRaw: Thr\n   weight: 100\n   trimSource: 1\n   chn: 2\n" +
        "curves: \n   0: \n      type: 0\n      smooth: 0\n      points: 0\n      name: \"TH0\"\n   1: \n      type: 1\n      smooth: 1\n      points: -1\n      name: \"PIT\"\npoints: \n   0: \n      val: -100\n   1: \n      val: 30\n   2: \n      val: 40\n   3: \n      val: 45\n   4: \n      val: 50\n   5: \n      val: -40\n   6: \n      val: -5\n   7: \n      val: 45\n   8: \n      val: 95\n   9: \n      val: -30\n   10: \n      val: 30\n" +
        "logicalSw: \n   0: \n      func: FUNC_VPOS\n      def: \"ch(2),-90\"\n      andsw: \"NONE\"\n      delay: 0\n      duration: 0\n   1: \n      func: FUNC_STICKY\n      def: \"SA2,!SB0\"\n      andsw: \"L1\"\n   2: \n      func: FUNC_EDGE\n      def: \"SH2,5,<\"\n   3: \n      func: FUNC_VNEG\n      def: \"tele(1),1500\"\ncustomFn: \n   0: \n      swtch: \"SF2\"\n      func: OVERRIDE_CHANNEL\n      def: \"2,-100,1\"\n   1: \n      swtch: \"SB1\"\n      func: PLAY_TRACK\n      def: \"idle1,1,1x\"\n   2: \n      swtch: \"ON\"\n      func: ADJUST_GVAR\n      def: \"2,Src,S1,1\"\n" +
        "flightModeData: \n   0: \n      trim: \n         0: \n            value: 12\n            mode: 0\n      name: \"Normal\"\n      swtch: \"NONE\"\n      fadeIn: 0\n      gvars: \n         0: \n            val: 35\n         1: \n            val: 80\n   1: \n      name: \"Idle1\"\n      swtch: \"SB1\"\n      fadeIn: 5\n      gvars: \n         0: \n            val: 30\nthrTraceSrc: ch(2)\nswitchWarning: \n   SA: \n      pos: up\ngvars: \n   0: \n      name: \"Gyr\"\n      min: 1024\n      max: 924\n      popup: 0\n      prec: 0\n      unit: 1\nmoduleData: \n   0: \n      type: TYPE_CROSSFIRE\n      subType: 0\n      channelsStart: 0\ninputNames: \n   0: \n      val: \"Ail\"\n   2: \n      val: \"Col\"\n" +
        "telemetrySensors: \n   0: \n      id1: \n         id: 20\n      label: \"1RSS\"\n   1: \n      id1: \n         id: 12\n      label: \"Hspd\"\nscreenData: \n   0: \n      LayoutId: \"Layout2P1\"\n      layoutData: \n         zones: \n            0: \n               widgetName: \"Timer\"\n               widgetData: \n                  options: \n                     0: \n                        type: Color\n                        value: \n                           color: COLOR_THEME_SECONDARY1\nview: 0\n";

    static void Import()
    {
        var r = new EdgeRadio { SwitchesKnown = true }; var i = r.ImportYaml(Real); Check("imports", i.Ok, i.Error); if (!i.Ok) return; var m = r.Model;
        Check("name", m.Name == "T-Rex 700"); Eq("mixes", m.Mixes.Count, 6); Eq("inputs", m.Inputs.Count, 2); Check("input", m.Inputs[0] is { Input: 1, Source: "Ail", Trim: "OFF", Switch: "SC0", Side: InputSide.Both } && m.Inputs[0].Weight == 90 && m.Inputs[0].Curve.Type == CurveRefType.Expo && m.Inputs[0].Curve.Value == 25 && m.InputNames[0] == "Ail");
        Check("output", m.Outputs[0] is { Min: -1000, Max: 900, Subtrim: 25, Reverse: true, Name: "AIL" } && m.Outputs[2] is { Min: -1200, Max: 1200 }); Check("curves", m.Curves[0].Y.SequenceEqual(new[] { -100, 30, 40, 45, 50 }) && m.Curves[1].Y.SequenceEqual(new[] { -40, -5, 45, 95 }) && m.Curves[1].X!.SequenceEqual(new[] { -100, -30, 30, 100 }) && m.Curves[1].Smooth);
        var hold = m.Mixes.First(x => x.Name == "Hold"); Check("hold line", hold is { Channel: 3, Source: "MAX", Switch: "!SF0", Multiplex: Multiplex.Replace } && hold.Weight == -100); Eq("mode mask", m.Mixes.First(x => x.Name == "TH0").FlightModesOff, 0x1fe); Check("gv weights", m.Mixes.First(x => x.Channel == 5).Weight.Source == "GV1" && m.Mixes.First(x => x.Channel == 6).Weight.Source == "GV2");
        Check("logic", m.Logical[0] is { Func: LogicFunc.VGreater, SourceA: "CH3", Value: -90 } && m.Logical[1] is { Func: LogicFunc.Sticky, SwitchA: "SA2", SwitchB: "!SB0", And: "L1" } && m.Logical[2] is { Func: LogicFunc.Edge, SwitchA: "SH2", TimeA: 5, TimeB: -1 } && m.Logical[3] is { SourceA: "RPM", Value: 1500 }); Check("functions", m.Functions.Count == 3 && m.Functions[0] is { Func: SpecialFunc.OverrideChannel, Index: 3, Value: -100, Enabled: true } && m.Functions[1].Func == SpecialFunc.Unsupported && m.Functions[2] is { Func: SpecialFunc.AdjustGVar, Index: 3, Adjust: GVarAdjust.Source, Source: "S1" });
        Check("modes", m.FlightModes[0].Trims[0].Value == 12 && m.FlightModes[1] is { Name: "Idle1", Switch: "SB1", FadeIn: 5 } && m.FlightModes[1].GVars[0] == 30 && m.FlightModes[1].GVars[1] == 1025); Check("gvar", m.GVars[0] is { Name: "Gyr", Min: 0, Max: 100, Percent: true }); Check("timer", m.Timers[0] is { Mode: TimerMode.On, Start: 270, Switch: "L1", Countdown: 2 } && m.ThrottleSource == "CH3");
        string ig = string.Join("|", i.Ignored), chg = string.Join("|", i.Changed); foreach (string s in new[] { "tr(3)", "play track", "Radio link", "screens and widgets", "Start-up switch checks", "pulse centre 1520", "Telemetry sensors other" }) Check("lists as left out: " + s, ig.Contains(s), ig); Check("lists as changed: 6P13", chg.Contains("6P13"), chg); Check("lists as applied", i.Applied.Contains("6 mixer lines") && i.Applied.Contains("2 curves"), string.Join("|", i.Applied));
        r.Hardware = new RadioHardware { Thr = 1, SF = -1, SC = -1, SB = -1 }; Ticks(r, 5); Eq("imported throttle", Ch(r, 3), 615); Eq("imported pitch: top point 95 times 80%", Ch(r, 6), 778); Eq("imported gain", Ch(r, 5), 358); r.Hardware.SF = 1; Ticks(r, 1); Eq("imported hold", Ch(r, 3), -1024); // 50% of 1024 with a 120% limit = 614.5, rounded up
        Check("imported model survives saving", EdgeYaml.Read(EdgeYaml.Write(m)) is { Ok: true } b && EdgeYaml.Write(b.Model!) == EdgeYaml.Write(m));
    }

    static void Broken()
    {
        foreach (var (n, t) in new[] { ("empty", ""), ("null", null!), ("binary", "PK\u0003\u0004\0\0\u0001"), ("json", "{\"a\": 1}"), ("text", "hello there"), ("radio settings", "semver: 2.11.0\nboard: tx16s\ncalib: \n   0: \n      mid: 1\n"), ("huge", new string('a', 2_000_000)), ("deep", string.Concat(Enumerable.Range(0, 500).Select(i => new string(' ', i) + "a:\n"))), ("dashes", string.Concat(Enumerable.Repeat("- ", 280))), ("long line", "mixData: " + new string('x', 5000)), ("quote", "\"mixData\n") })
        {
            var r = new EdgeRadio(); var before = r.Model; var i = r.ImportYaml(t); Check("refuses " + n, !i.Ok && i.Error != "" && r.Model == before, i.Error);
        }
        foreach (string t in new[] { "mixData: \n - \n   destCh: 99999999999\n   srcRaw: I99\n - \n   destCh: -4\n   srcRaw: ch(999)\n   weight: abc\n - \n   destCh: 31\n   srcRaw: MAX\n   weight: GV0\n   speedUp: 99999\n", "mixData: 5\n", "curves: \n   0: \n      points: 127\n   1: \n      points: -128\n      type: 1\nmixData: \n", "expoData: \n - \n   chn: 200\n   srcRaw: \"!!Ail\"\n", "flightModeData: \n   77: \n      name: \"x\"\n   3: \n      gvars: \n         0: \n            val: 9999\n         8: \n            val: 1032\n", "points: \n   9999: \n      val: 5\nmixData: \n", "mixData: \n\n\n - destCh: 0\n   srcRaw: Ail\n\r\n" }) { var r = new EdgeRadio(); var i = r.ImportYaml(t); Check("copes with odd values", i.Ok && i.Error == "", i.Error); r.Hardware.Ail = 1; Ticks(r, 20); }
        var rnd = new Random(7); int ok = 0; string junk = "-!\":0123456789 \n()GVSL,x\\"; for (int n = 0; n < 1500; n++)
        {
            var s = new StringBuilder(Real); for (int k = rnd.Next(1, 12); k > 0; k--) { if (s.Length < 200) break; int at = rnd.Next(s.Length - 40); switch (rnd.Next(4)) { case 0: s[at] = junk[rnd.Next(junk.Length)]; break; case 1: s.Remove(at, rnd.Next(1, 30)); break; case 2: s.Insert(at, junk[rnd.Next(junk.Length)].ToString() + rnd.Next(-99999, 99999)); break; default: if (rnd.Next(5) == 0) s.Length = at + 40; break; } }
            try { var r = new EdgeRadio(); var i = r.ImportYaml(s.ToString()); if (i.Ok) { ok++; r.Hardware = new RadioHardware { Ail = 1, Thr = -1, SA = rnd.Next(-1, 2), SB = rnd.Next(-1, 2), SF = 1 }; for (int k = 0; k < 12; k++) r.Step(0.02); foreach (double c in r.Channels) if (!(Math.Abs(c) <= 1.51)) throw new Exception("channel " + c); EdgeYaml.Write(r.Model); r.ToControls(); } else if (i.Error.Contains("damaged")) throw new Exception("fell through to the catch-all"); }
            catch (Exception e) { Check("damaged file " + n, false, e.ToString()); break; }
        }
        Check("damaged files mostly still load", ok > 700, ok.ToString());
        var bad = new EdgeModel(); bad.Curves[0].Y = Array.Empty<int>(); bad.Mixes.Add(new MixLine { Channel = 77, Source = "I1" }); bad.Mixes.Add(new MixLine { Source = "Nope" }); bad.Mixes.Add(new MixLine { Source = "MAX", Switch = "nope" }); bad.Functions.Add(new SpecialFunction { Switch = "ON", Index = 500 }); var q = new EdgeRadio { Model = bad }; q.Hardware.Ail = double.NaN; q.Step(double.NaN); q.Step(1e9); Eq("unknown switch in the model stays off", Ch(q, 1), 0);
    }

    static void Storage()
    {
        string d = Path.Combine(Path.GetTempPath(), "helisim-edge-" + Guid.NewGuid().ToString("N"));
        try
        {
            var r = EdgeRadio.Load(d); Check("default when nothing is stored", r.Model.Name == "Flybarless" && !r.Enabled); r.Model = EdgeModels.Beginner(); r.Model.Name = "Mine \"é\\"; r.Enabled = true; r.Map.Gain = 9; r.Model.Timers[1] = new TimerSetup { Mode = TimerMode.On, Persistent = true }; r.Apply(); Ticks(r, 310); r.Save(); Check("saves", r.SaveError == "" && !File.Exists(Path.Combine(d, "model.yml.tmp")), r.SaveError);
            var q = EdgeRadio.Load(d); Check("loads", q.Model.Name == "Mine \"é\\" && q.Enabled && q.Map.Gain == 9 && q.TimerValue(1) == 3, $"{q.Model.Name} {q.TimerValue(1)}"); File.WriteAllText(Path.Combine(d, "model.yml"), "rubbish"); q = EdgeRadio.Load(d); Check("damaged file gives the default and is kept aside", q.Model.Name == "Flybarless" && File.Exists(Path.Combine(d, "model.bad.yml")));
        }
        finally { if (Directory.Exists(d)) Directory.Delete(d, true); }
    }

    static void Speed()
    {
        var r = new EdgeRadio { Model = EdgeModels.Flybarless(), SwitchesKnown = true }; for (int i = 0; i < 4; i++) r.Model.Logical[i] = new() { Func = LogicFunc.VGreater, SourceA = "CH" + (i + 1), Value = 10 }; r.Apply(); r.Hardware = new RadioHardware { SF = 1 }; for (int i = 0; i < 30000; i++) { r.Hardware.SB = i / 300 % 3 - 1; r.Step(0.001); r.ToControls(); }
        long a = GC.GetAllocatedBytesForCurrentThread(); var w = Stopwatch.StartNew(); for (int i = 0; i < 100000; i++) { r.Hardware.SB = i / 300 % 3 - 1; r.Hardware.Ail = Math.Sin(i * 0.01); r.Step(0.001); r.ToControls(); r.SourceValue("CH3"); } double us = w.Elapsed.TotalMilliseconds / 100; long got = GC.GetAllocatedBytesForCurrentThread() - a;
        Console.WriteLine($"  Step {us:0.00} us, {got} bytes in 100000 steps"); Check("no allocation", got == 0, got.ToString()); Check("cheap", us < 25, us.ToString());
    }
}
