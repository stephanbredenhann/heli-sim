using System; using System.Collections.Generic; using System.Linq; using HeliSim.Physics;
namespace HeliSim.Fpv;

public enum FlightMode { Acro, Angle, Horizon, AltHold, GpsRescue }
/// <summary>One setting, in Betaflight's own terms. Profile: 0 = one value, 1 = per PID profile, 2 = per rate profile.</summary>
public sealed record BfParam(string Id, string Label, string Unit, double Min, double Max, double Step, double Default, string Help, int Profile = 0, string[]? Options = null)
{ public double Clean(double v) => double.IsFinite(v) ? Math.Round(M.Clamp(Math.Round(v / Step) * Step, Min, Max), 4) : Default; public string Show(double v) => Options != null ? Options[(int)M.Clamp(v, 0, Options.Length - 1)] : v.ToString(Step >= 1 ? "0" : Step >= 0.1 ? "0.0" : "0.00", System.Globalization.CultureInfo.InvariantCulture) + (Unit == "" ? "" : Unit == "%" ? " %" : " " + Unit); }
public sealed record BfPage(string Title, string About, BfParam[] Params);

/// <summary>The controller's settings as the Betaflight configurator lays them out. Only the values that differ from the start are stored.</summary>
public sealed class BfSetup
{
    public Dictionary<string, double> Values { get; set; } = new();
    static BfParam N(string id, string l, string u, double lo, double hi, double st, double d, string h, int p = 0) => new(id, l, u, lo, hi, st, d, h, p);
    static BfParam O(string id, string l, double d, string h, params string[] o) => new(id, l, "", 0, o.Length - 1, 1, d, h, 0, o); static readonly string[] OffOn = { "Off", "On" }, ModeNames = { "ACRO", "ANGLE", "HORIZON", "ANGLE + ALTHOLD" };
    public static readonly BfPage[] Pages =
    {
        new("PID", "How hard the controller corrects. P answers an error, I holds against wind, D calms the bounce, FF follows the stick.", new[]
        {
            new BfParam("pid_profile", "PID profile", "", 0, 2, 1, 0, "Three complete sets of PID settings to compare.", 0, new[] { "1", "2", "3" }), N("master", "Master multiplier", "", 0.5, 1.6, 0.05, 1, "Scales every gain below. Lower it if the drone buzzes, raise it if it feels loose.", 1),
            N("p_roll", "Roll P", "", 10, 120, 1, 45, "Stiffness in roll.", 1), N("i_roll", "Roll I", "", 0, 200, 5, 80, "Holds the angle against wind and an off-centre battery.", 1), N("d_roll", "Roll D", "", 0, 90, 1, 40, "Damps the stop after a flip. Too much heats the motors.", 1), N("f_roll", "Roll feedforward", "", 0, 250, 5, 120, "Moves with the stick instead of waiting for an error.", 1),
            N("p_pitch", "Pitch P", "", 10, 120, 1, 47, "Stiffness in pitch.", 1), N("i_pitch", "Pitch I", "", 0, 200, 1, 84, "As for roll.", 1), N("d_pitch", "Pitch D", "", 0, 90, 1, 46, "As for roll.", 1), N("f_pitch", "Pitch feedforward", "", 0, 250, 5, 125, "As for roll.", 1),
            N("p_yaw", "Yaw P", "", 10, 120, 1, 45, "Stiffness in yaw.", 1), N("i_yaw", "Yaw I", "", 0, 200, 5, 80, "Holds the nose.", 1), N("f_yaw", "Yaw feedforward", "", 0, 250, 5, 120, "Snappier yaw stops.", 1),
        }),
        new("PID extras", "The parts of the PID page that shape when the gains act.", new[]
        {
            N("tpa_rate", "TPA rate", "%", 0, 100, 5, 65, "Lowers D as the throttle rises, against high-throttle shake.", 1), N("tpa_break", "TPA breakpoint", "", 1000, 2000, 10, 1350, "Throttle where TPA begins.", 1), N("anti_gravity", "Anti gravity", "", 0, 10, 0.5, 8, "Strengthens I while the throttle moves quickly, so the nose does not dip.", 1), O("iterm_relax", "I-term relax", 1, "Stops I winding up in flips. Off gives a bounce back at the end.", "Off", "Roll and pitch"),
            N("level_strength", "Angle strength", "", 10, 100, 5, 50, "How fast ANGLE mode returns to level.", 1), N("angle_limit", "Angle limit", "deg", 20, 80, 5, 60, "Most lean in ANGLE mode.", 1), N("horizon_strength", "Horizon strength", "", 0, 100, 5, 75, "Self-levelling in HORIZON with the stick near centre.", 1), N("horizon_limit", "Horizon limit", "%", 30, 100, 5, 85, "Stick position where HORIZON lets go and flips.", 1), N("thrust_linear", "Thrust linear", "%", 0, 100, 5, 60, "Evens out motor response between low and high throttle.", 1),
        }),
        new("Rates", "How fast the drone turns for a given stick position.", new[]
        {
            new BfParam("rate_profile", "Rate profile", "", 0, 2, 1, 0, "Three complete sets of rates.", 0, new[] { "1", "2", "3" }), O("rates_type", "Rates type", 1, "Three ways to describe the same kind of curve. Numbers do not carry over between them.", "Betaflight", "Actual", "Quick"),
            N("r_center", "Roll centre", "", 10, 400, 10, 70, "ACTUAL: deg/s per full stick near the middle. Lower is finer.", 2), N("r_max", "Roll max rate", "deg/s", 200, 1800, 10, 670, "Turn rate at the end of the stick.", 2), N("r_expo", "Roll expo", "", 0, 1, 0.05, 0.5, "Softens the middle.", 2),
            N("p_center", "Pitch centre", "", 10, 400, 10, 70, "As for roll.", 2), N("p_max", "Pitch max rate", "deg/s", 200, 1800, 10, 670, "As for roll.", 2), N("p_expo", "Pitch expo", "", 0, 1, 0.05, 0.5, "As for roll.", 2),
            N("y_center", "Yaw centre", "", 10, 400, 10, 70, "As for roll.", 2), N("y_max", "Yaw max rate", "deg/s", 150, 1200, 10, 500, "As for roll.", 2), N("y_expo", "Yaw expo", "", 0, 1, 0.05, 0.4, "As for roll.", 2),
            N("thr_mid", "Throttle mid", "", 0.1, 0.9, 0.05, 0.5, "Stick position the throttle curve flattens around.", 2), N("thr_expo", "Throttle expo", "", 0, 1, 0.05, 0, "Finer throttle around the mid point.", 2), N("thr_limit", "Throttle limit", "%", 25, 100, 5, 100, "Scales the throttle down for learning or small tracks.", 2),
        }),
        new("Filters", "Filters remove motor noise from the gyro but add delay. More delay means more prop wash.", new[]
        { N("gyro_lpf", "Gyro lowpass", "Hz", 60, 500, 10, 250, "Lower is smoother and slower."), N("dterm_lpf", "D-term lowpass", "Hz", 40, 250, 5, 75, "D amplifies noise, so it is filtered harder."), O("dyn_notch", "Dynamic notch", 1, "Cuts the motor frequency out of the gyro.", OffOn) }),
        new("Modes", "What each position of the flight mode switch does. On the keyboard the positions are 1, 2 and 3. ACRO is what flies when no mode is on.", new[]
        { O("mode_1", "Position 1", 3, "ANGLE levels itself. ALTHOLD also holds height: stick centre stays, up climbs, down sinks.", ModeNames), O("mode_2", "Position 2", 1, "HORIZON levels itself near stick centre and flips at the ends.", ModeNames), O("mode_3", "Position 3", 0, "ACRO holds whatever angle you leave it at. Racing and freestyle are flown like this.", ModeNames), O("airmode", "Air mode", 1, "Full control at zero throttle. Without it the drone goes limp upside down.", OffOn), O("rescue_key", "Rescue switch", 0, "What the rescue switch or Space does. Lying on its back, it always turns the drone over.", "GPS RESCUE", "Nothing") }),
        new("Motors", "Outputs.", new[]
        { N("idle", "Motor idle", "%", 2, 10, 0.5, 5.5, "Slowest the motors turn while armed. Too low and a motor can stall in a flip."), N("motor_limit", "Motor output limit", "%", 30, 100, 5, 100, "Caps every motor, to fly a 6S motor or a beginner more gently."), O("props_out", "Motor direction", 0, "PROPS OUT turns the front props outwards, which throws less grass at the lens.", "Props in", "Props out") }),
        new("Receiver", "Stick handling. Set up the radio itself under Radio in the main menu.", new[]
        { N("deadband", "RC deadband", "", 0, 32, 1, 0, "Ignores jitter around centre, out of 500."), N("yaw_deadband", "Yaw deadband", "", 0, 100, 1, 0, "The same for yaw."), N("rc_smooth", "RC smoothing", "Hz", 10, 100, 5, 50, "Rounds the steps of the radio link. Lower is smoother and later.") }),
        new("Failsafe and power", "What happens when the radio link or the battery gives out.", new[]
        { O("fs_action", "Failsafe stage 2", 0, "Taken after 1.5 s without signal. DROP disarms.", "Drop", "Land", "GPS rescue"), N("vbat_warn", "Warning cell voltage", "V", 3.2, 3.8, 0.05, 3.5, "The display shows LOW BATTERY below this."), N("vbat_min", "Minimum cell voltage", "V", 3.0, 3.6, 0.05, 3.3, "The display shows LAND NOW below this."), N("rescue_height", "GPS rescue height", "m", 5, 60, 5, 20, "Climbs to this height on the way home.") }),
        new("OSD", "What is drawn over the picture.", new[]
        { O("osd_rssi", "Video signal", 1, "", OffOn), O("osd_volt", "Battery voltage", 1, "", OffOn), O("osd_mah", "mAh drawn and current", 1, "", OffOn), O("osd_timer", "Flight timer", 1, "", OffOn), O("osd_lap", "Lap times", 1, "", OffOn), O("osd_mode", "Flight mode", 1, "", OffOn), O("osd_horizon", "Artificial horizon", 1, "", OffOn), O("osd_cross", "Crosshair", 1, "", OffOn), O("osd_speed", "Speed and height", 1, "", OffOn), O("osd_thr", "Throttle", 1, "", OffOn), O("osd_home", "Home arrow", 0, "", OffOn), O("osd_warn", "Warnings", 1, "", OffOn) }),
    };
    public static readonly Dictionary<string, BfParam> All = Pages.SelectMany(p => p.Params).ToDictionary(p => p.Id);
    int Prof(BfParam p) => p.Profile == 0 ? 0 : (int)Get(p.Profile == 1 ? "pid_profile" : "rate_profile"); string Key(BfParam p) => p.Profile == 0 ? p.Id : $"{p.Id}.{Prof(p) + 1}";
    public double Get(string id) { var p = All[id]; return Values.TryGetValue(Key(p), out var v) ? p.Clean(v) : p.Default; }
    public void Set(string id, double v) { var p = All[id]; v = p.Clean(v); if (Math.Abs(v - p.Default) < 1e-9) Values.Remove(Key(p)); else Values[Key(p)] = v; }
    public bool On(string id) => Get(id) > 0.5;

    /// <summary>deg/s for a stick position in the chosen rates type. All three meet the same maximum.</summary>
    public static double Curve(int type, double x, double center, double max, double expo)
    {
        double a = Math.Min(1, Math.Abs(x)), r; if (max < center * 1.01) center = max / 1.01;
        if (type == 0) { double e = a * a * a * expo + a * (1 - expo), rc = Math.Max(0.05, center / 200), sup = M.Clamp(1 - 200 * rc / max, 0, 0.98); r = 200 * rc * e / Math.Max(0.02, 1 - a * sup); } // RC rate, super rate, RC expo
        else if (type == 1) r = a * center + Math.Max(0, max - center) * a * (Math.Pow(a, 5) * expo + a * (1 - expo));
        else { double e = a * a * a * expo + a * (1 - expo), sup = 1 - center / max; r = center * e / Math.Max(0.02, 1 - e * sup); }
        return Math.Sign(x) * r;
    }
    public BfTune Compile()
    {
        double m = Get("master"); V3 G(char k) => new(Get(k + "_pitch"), k == 'd' ? 0 : Get(k + "_yaw"), Get(k + "_roll")); V3 S(V3 a, double x, double y, double z) => new(a.X * m / x, a.Y * m / y, a.Z * m / z);
        return new BfTune { P = S(G('p'), 47, 45, 45), I = S(G('i'), 84, 80, 80), D = S(G('d'), 46, 1, 40), F = S(G('f'), 125, 120, 120), Tpa = Get("tpa_rate") / 100, TpaFrom = (Get("tpa_break") - 1000) / 1000, AntiGravity = Get("anti_gravity") / 8, Relax = On("iterm_relax"), Level = Get("level_strength") / 10, AngleLimit = Get("angle_limit") * M.Deg, Horizon = Get("horizon_strength") / 10, HorizonLimit = Get("horizon_limit") / 100, Linear = Get("thrust_linear") / 100,
            RateType = (int)Get("rates_type"), Center = new(Get("p_center"), Get("y_center"), Get("r_center")), Max = new(Get("p_max"), Get("y_max"), Get("r_max")), Expo = new(Get("p_expo"), Get("y_expo"), Get("r_expo")), ThrMid = Get("thr_mid"), ThrExpo = Get("thr_expo"), ThrLimit = Get("thr_limit") / 100,
            GyroLpf = Get("gyro_lpf"), DLpf = Get("dterm_lpf"), Notch = On("dyn_notch"), Modes = new[] { Mode("mode_1"), Mode("mode_2"), Mode("mode_3") }, Air = On("airmode"), RescueOnKey = Get("rescue_key") < 0.5, Idle = Get("idle") / 100, MotorLimit = Get("motor_limit") / 100, PropsOut = On("props_out"),
            Dead = Get("deadband") / 500, YawDead = Get("yaw_deadband") / 500, Smooth = Get("rc_smooth"), Failsafe = (int)Get("fs_action"), RescueHeight = Get("rescue_height") };
    }
    FlightMode Mode(string id) => (FlightMode)(int)Get(id);
}

/// <summary>The same settings as numbers the 1 kHz loop can use. Gains are relative to the stock tune.</summary>
public sealed class BfTune
{
    public V3 P, I, D, F, Center, Max, Expo; public double Tpa, TpaFrom, AntiGravity, Level, AngleLimit, Horizon, HorizonLimit, Linear, ThrMid, ThrExpo, ThrLimit, GyroLpf, DLpf, Idle, MotorLimit, Dead, YawDead, Smooth, RescueHeight; public bool Relax, Notch, Air, RescueOnKey, PropsOut; public int RateType, Failsafe; public FlightMode[] Modes = Array.Empty<FlightMode>();
    public double Rate(int axis, double x) => M.Deg * (axis switch { 0 => BfSetup.Curve(RateType, x, Center.X, Max.X, Expo.X), 1 => BfSetup.Curve(RateType, x, Center.Y, Max.Y, Expo.Y), _ => BfSetup.Curve(RateType, x, Center.Z, Max.Z, Expo.Z) });
    public double Throttle(double t) { double d = t - ThrMid, y = d > 0 ? 1 - ThrMid : ThrMid; if (y > 1e-6 && ThrExpo > 0) t = ThrMid + d * (1 - ThrExpo + ThrExpo * (d * d) / (y * y)); return t * ThrLimit; }
}
