namespace HeliSim.Edge;

/// <summary>Ready-made helicopter models. Channels: 1 aileron, 2 elevator, 3 throttle, 4 rudder, 5 tail gain, 6 collective, 7 bank, 8 rescue (RxMap's defaults).
/// Switches: SF up = throttle hold, down = motor allowed. SB = normal, idle-up 1, idle-up 2. SH down = rescue.</summary>
public static class EdgeModels
{
    /// <summary>The hold condition: anything but SF fully down, so an unknown switch also means hold.</summary>
    public const string Hold = "!SF2";

    /// <summary>One flight mode, soft sticks, gentle collective, motor on or off with SF.</summary>
    public static EdgeModel Beginner()
    {
        var m = Base("Beginner", 70, 35); m.FlightModes[0].Name = "Normal";
        m.Curves[0] = new("TH", -100, 40, 40, 40, 40); m.Curves[1] = new("PIT", -20, 5, 30, 50, 70); m.Curves[2] = new("HLD", -40, -20, 5, 50, 100);
        m.GVars[0].Name = "Gyr"; m.FlightModes[0].GVars[0] = 40;
        Line(m, 3, "Thr", "I3", 100, curve: 1); HoldThrottle(m); Line(m, 5, "Gain", "MAX", new Num("GV1")); Line(m, 6, "Pitch", "I3", 100, curve: 2); HoldPitch(m, 3); Line(m, 7, "Bank", "MIN", 100); Line(m, 8, "Rescue", "SH", 100);
        return m;
    }

    /// <summary>Normal, idle-up 1 and idle-up 2 with 5-point throttle and pitch curves, tail gain and bank per flight mode.</summary>
    public static EdgeModel Flybarless()
    {
        var m = Base("Flybarless", 100, 20); var f = m.FlightModes;
        f[0].Name = "Normal"; f[1].Name = "Idle 1"; f[1].Switch = "SB1"; f[2].Name = "Idle 2"; f[2].Switch = "SB2"; f[1].FadeIn = f[2].FadeIn = f[0].FadeIn = 5;
        m.Curves[0] = new("TH0", -100, 40, 40, 40, 40); m.Curves[1] = new("TH1", 60, 60, 60, 60, 60); m.Curves[2] = new("TH2", 80, 80, 80, 80, 80);
        m.Curves[3] = new("PT0", -30, 0, 30, 65, 100); m.Curves[4] = new("PT1", -100, -50, 0, 50, 100); m.Curves[5] = new("HLD", -100, -50, 0, 50, 100);
        m.GVars[0].Name = "Gyr"; f[0].GVars[0] = 50; f[1].GVars[0] = 45; f[2].GVars[0] = 40;
        const int no0 = 1, no1 = 2, no2 = 4, rest = 0x1f8;
        Line(m, 3, "Nor", "I3", 100, no1 | no2 | rest, 1); Line(m, 3, "Idl1", "I3", 100, no0 | no2 | rest, 2); Line(m, 3, "Idl2", "I3", 100, no0 | no1 | rest, 3); HoldThrottle(m);
        Line(m, 5, "Gain", "MAX", new Num("GV1"));
        Line(m, 6, "Nor", "I3", 100, no1 | no2 | rest, 4); Line(m, 6, "Idle", "I3", 100, no0 | rest, 5); HoldPitch(m, 6);
        Line(m, 7, "Nor", "MIN", 100, no1 | no2 | rest); Line(m, 7, "Idl2", "MAX", 100, no0 | no1 | rest); Line(m, 8, "Rescue", "SH", 100);
        return m;
    }

    static EdgeModel Base(string name, int rate, int expo)
    {
        var m = new EdgeModel { Name = name, ThrottleSource = "CH3" };
        In(m, 1, "Ail", "Ail", rate, expo); In(m, 2, "Ele", "Ele", rate, expo); In(m, 3, "Col", "Thr", 100, 0); In(m, 4, "Rud", "Rud", rate, expo);
        string[] o = { "Ail", "Ele", "Thr", "Rud", "Gain", "Pitch", "Bank", "Rescue" }; for (int i = 0; i < o.Length; i++) m.Outputs[i].Name = o[i];
        Line(m, 1, "Ail", "I1", 100); Line(m, 2, "Ele", "I2", 100); Line(m, 4, "Rud", "I4", 100);
        m.Timers[0] = new TimerSetup { Name = "Flight", Mode = TimerMode.Throttle, Start = 300, Countdown = 1 }; return m;
    }
    // Trims are off: a flybarless controller wants true centre from the sticks.
    static void In(EdgeModel m, int n, string name, string src, int rate, int expo) { m.InputNames[n - 1] = name; m.Inputs.Add(new InputLine { Input = n, Source = src, Weight = rate, Trim = "OFF", Curve = new CurveRef(CurveRefType.Expo, expo) }); }
    static void Line(EdgeModel m, int ch, string name, string src, Num weight, int off = 0, int curve = 0, string sw = "", Multiplex mx = Multiplex.Add)
    {
        int at = m.Mixes.FindLastIndex(x => x.Channel <= ch) + 1; m.Mixes.Insert(at, new MixLine { Channel = ch, Name = name, Source = src, Weight = weight, FlightModesOff = off, Curve = curve != 0 ? new CurveRef(CurveRefType.Custom, curve) : default, Switch = sw, Multiplex = mx });
    }
    static void HoldThrottle(EdgeModel m) => Line(m, 3, "Hold", "MIN", 100, sw: Hold, mx: Multiplex.Replace);
    static void HoldPitch(EdgeModel m, int curve) => Line(m, 6, "Hold", "I3", 100, curve: curve, sw: Hold, mx: Multiplex.Replace);
}
