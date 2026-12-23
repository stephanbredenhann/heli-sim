using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>MSH Brain 2 / iKON 2: names and ranges from the maker's integration documents. The maker's defaults are not published there, so most are the sim's own.</summary>
static class BrandBrain
{
    public static FblBrand Make() => new("brain", "Brain 2 / iKON 2", new FblPage[]
    {
        new("Orientation", new[]
        {
            Pick("orient", "Orientation", new[] { "Top up, wires to the back", "Top up, wires to the front", "Bottom up, wires to the back", "Bottom up, wires to the front" }, 0, "MS", "How the unit sits. In the sim it lies top up with the wires to the back. The wrong choice reverses gyros.", (t, v, _) => Mounting(t, (int)v), late: true),
        }),
        new("CCPM", new[]
        {
            Num("ring", "Cyclic Ring", "", 50, 100, 1, 90, "MS", "Limits combined aileron and elevator.", (t, v, _) => t.CyclicRing *= Math.Min(1, v / 90), false),
            Num("pit_max", "Pitch Out Max", "", 20, 60, 1, 50, "MS", "Most collective. 50 is this helicopter's maximum.", (t, v, _) => { double k = Math.Min(1, v / 50); t.CollectiveMax *= k; t.CollectiveMin *= k; }, false),
            Dir("rev_pitch", "Rev. Pitch", "Turns the collective round.", Collective),
            Num("ail_max", "Aileron Out Max", "", 25, 65, 1, 45, "MS", "Calibrates roll throw, and with it the roll gain.", (t, v, _) => { t.P[0] *= v / 45; t.F[0] *= v / 45; }, false),
            Num("ele_max", "Elevator Out Max", "", 25, 65, 1, 45, "MS", "Calibrates elevator throw, and with it the elevator gain.", (t, v, _) => { t.P[1] *= v / 45; t.F[1] *= v / 45; }, false),
            Pick("swash", "Swashplate Type", new[] { "H-1 90°", "CCPM 120°", "CCPM R120°", "CCPM 135°", "CCPM 140°", "H-4X" }, 1, "MS", "Servo layout. Both helicopters have a 120° swashplate."),
            Num("phase", "Swashplate phasing", "°", -180, 180, 1, 0, "MR", "Turns the cyclic round the mast. Two-blade heads need 0.", (t, v, _) => t.SwashPhaseDeg += v, false),
        }),
        new("Servos", new[]
        {
            Num("cyc_hz", "Cyclic Hz", "Hz", 50, 1150, 1, 200, "RS", "How often the swash servos are updated.", bank: false),
            Num("tail_hz", "Tail Hz", "Hz", 50, 1150, 1, 333, "RS", "How often the tail servo is updated.", bank: false),
            Pick("rev1", "Servo 1 Reverse", NorRev, 0, "MS", "Back swash servo.", (_, _, _) => { }, approx: true),
            Pick("rev2", "Servo 2 Reverse", NorRev, 0, "MS", "Left swash servo.", (_, _, _) => { }, approx: true),
            Pick("rev3", "Servo 3 Reverse", NorRev, 0, "MS", "Right swash servo.", (_, _, _) => { }, approx: true),
            Dir("rev4", "Servo 4 Reverse (tail)", "Turns the tail servo round, both stick and gyro correction.", t => Output(t, 2)),
        }),
        new("Throttle & Governor", new[]
        {
            Num("s1", "Speed 1", "rpm", 500, 6500, 10, 1700, "MS", "Rotor speed in normal mode.", (t, v, _) => t.HeadSpeeds[0] = v, false, start: (c, _) => c.HeadSpeeds[0]),
            Num("s2", "Speed 2", "rpm", 500, 6500, 10, 1900, "MS", "Rotor speed in idle-up 1.", (t, v, _) => t.HeadSpeeds[1] = v, false, start: (c, _) => c.HeadSpeeds[1]),
            Num("s3", "Speed 3", "rpm", 500, 6500, 10, 2100, "MS", "Rotor speed in idle-up 2.", (t, v, _) => t.HeadSpeeds[2] = v, false, start: (c, _) => c.HeadSpeeds[2]),
            Num("gp", "P Gain", "", 0, 100, 1, 50, "MR", "Quick answer to a change in rotor speed.", (t, v, _) => t.GovP *= v / 50, false),
            Num("gi", "I Gain", "", 0, 100, 1, 40, "MS", "Brings the rotor back to the exact speed.", (t, v, _) => t.GovI *= v / 40, false),
            Num("gd", "D Gain", "", 0, 100, 1, 0, "MS", "Damps the governor.", bank: false),
            Num("gpp", "Pitch Precomp.", "", 0, 100, 1, 25, "MS", "Throttle added with collective.", (t, v, _) => t.GovF += v / 100, false),
            Num("gcp", "Cyclic Precomp.", "", 0, 100, 1, 10, "MS", "Throttle added with cyclic.", (t, v, _) => t.GovF += v / 400, false, true),
            Num("gtp", "Tail Precomp.", "", 0, 100, 1, 0, "MS", "Throttle added with rudder.", bank: false),
            Num("up", "Ramp Up", "", 1, 20, 1, 10, "MS", "How fast it changes to a higher speed.", bank: false),
            Num("down", "Ramp Down", "", 1, 20, 1, 10, "MS", "How fast it changes to a lower speed.", bank: false),
            Num("spool", "Spoolup Ramp", "", 1, 3, 1, 2, "MR", "How fast the rotor spools up from rest.", (t, v, _) => t.SpoolSeconds = 18 / v, false),
            Num("dead", "Deadzone", "", 0, 120, 1, 0, "MR", "Speed error the governor ignores.", bank: false),
            Num("bail_to", "Bailout Timeout", "s", 0, 60, 1, 30, "MS", "How long quick recovery stays armed.", bank: false),
            Num("bail", "Bailout Ramp", "", 5, 70, 1, 35, "MS", "How quickly the rotor comes back after an aborted autorotation.", (t, v, _) => t.BailoutSeconds = 56 / v, false),
        }),
        new("Input", new[]
        {
            Num("cdb", "Cyclic Stick Deadband", "%", 0, 10, 0.1, 1, "MS", "Stick movement ignored around the centre.", (t, v, _) => t.Deadband[0] = t.Deadband[1] = v / 100),
            Num("tdb", "Tail Stick Deadband", "%", 0, 10, 0.1, 3, "MR", "Rudder movement ignored around the centre.", (t, v, _) => t.Deadband[2] = v / 100),
            Num("xa", "Aileron Exponential", "%", -50, 50, 1, 25, "MS", "Softens the stick around the centre. Below 0 sharpens it.", (t, v, _) => t.Expo[0] = v / 100),
            Num("xe", "Elevator Exponential", "%", -50, 50, 1, 25, "MS", "Softens the stick around the centre.", (t, v, _) => t.Expo[1] = v / 100),
            Num("xt", "Tail Exponential", "%", -50, 50, 1, 20, "MS", "Softens the rudder stick around the centre.", (t, v, _) => t.Expo[2] = v / 100),
            Num("xp", "Pitch Exponential", "%", -50, 50, 1, 0, "MR", "Softens the collective around mid stick.", (t, v, _) => t.CollectiveExpo = v / 100),
            Num("tdyn", "Tail Dynamic", "", 0, 100, 1, 50, "MS", "How hard turns start and stop.", (t, v, _) => { double k = 0.5 + v / 100; t.Response[2] *= k; t.StopCw *= k; t.StopCcw *= k; }),
            Num("pump", "Pitch Pump", "", 0, 100, 1, 0, "MR", "Extra collective while the stick moves quickly."),
        }),
        new("Cyclic", new[]
        {
            Num("ap", "Aileron: Proportional Gain", "", 0, 100, 1, 50, "MS", "How firmly roll is held. Too much shakes.", (t, v, _) => t.P[0] *= v / 50),
            Num("ai", "Aileron: Integral Gain", "", 0, 100, 1, 50, "MS", "Holds roll attitude against wind.", (t, v, _) => t.I[0] *= v / 50),
            Num("ad", "Aileron: Derivate Gain", "", 0, 100, 1, 0, "MS", "Damps roll stops.", (t, v, _) => t.D[0] += v / 50),
            Num("af", "Aileron: Feed Forward Gain", "", 0, 100, 1, 50, "MS", "Direct feel on aileron.", (t, v, _) => t.F[0] *= v / 50),
            Num("ar", "Aileron: Max Rotation Speed", "°/s", 80, 1000, 10, 270, "MS", "Roll speed at full stick.", (t, v, _) => Rate(t, 0, v), start: (c, _) => c.CyclicRate),
            Num("ep", "Elev.: Proportional Gain", "", 0, 100, 1, 50, "MS", "How firmly pitch is held. Too much shakes.", (t, v, _) => t.P[1] *= v / 50),
            Num("ei", "Elev.: Integral Gain", "", 0, 100, 1, 50, "MS", "Holds pitch attitude against wind.", (t, v, _) => t.I[1] *= v / 50),
            Num("ed", "Elev.: Derivate Gain", "", 0, 100, 1, 10, "MS", "Damps elevator stops.", (t, v, _) => t.D[1] += (v - 10) / 50),
            Num("ef", "Elev.: Feed Forward Gain", "", 0, 100, 1, 50, "MS", "Direct feel on elevator.", (t, v, _) => t.F[1] *= v / 50),
            Num("er", "Elev.: Max Rotation Speed", "°/s", 80, 1000, 10, 270, "MS", "Flip speed at full stick.", (t, v, _) => Rate(t, 1, v), start: (c, _) => c.CyclicRate),
            Num("agility", "Agility", "", 0, 100, 1, 30, "MS", "Low is locked in, high is lively, like a flybar.", (t, v, _) => { double k = 0.7 + v / 100; t.Response[0] *= k; t.Response[1] *= k; t.IDecay += Math.Max(0, v - 30) * 0.008; }, approx: true),
            Num("drag", "Tail Drag Compensation", "", -30, 30, 1, 0, "MR", "Adds elevator with collective, against the nose rising.", (t, v, _) => t.CollectiveToPitch += v / 20),
        }),
        new("Tail", new[]
        {
            Num("tp", "Tail: Proportional Gain", "", -100, 100, 1, 50, "MS", "Tail holding power. Below 0 the tail only damps and does not hold its heading. The real range leaves out -5 to 5.", (t, v, _) => { t.TailP *= Math.Max(5, Math.Abs(v)) / 50; if (v < 0) t.HeadingHold = false; }),
            Num("ti", "Tail: Integral Gain", "", 0, 100, 1, 30, "MR", "Holds the heading under steady load.", (t, v, _) => t.TailI *= v / 30),
            Num("td", "Tail: Derivate Gain", "", 0, 100, 1, 25, "MR", "Damps tail stops.", (t, v, _) => t.TailD += (v - 25) / 50),
            Num("tpp", "Tail: Pitch Precomp.", "", -100, 100, 1, 25, "MS", "Tail pitch added with collective. The sign must suit the rotor's direction: positive here.", (t, v, _) => t.TailCollectiveFF *= M.Clamp(v / 25, -2.5, 2.5)),
            Num("tcp", "Tail: Cyclic Precomp.", "", -100, 100, 1, 8, "MS", "Tail pitch added with cyclic.", (t, v, _) => t.TailCyclicFF += v / 40),
            Num("asym", "Tail: Asymmetry", "", -90, 90, 1, 0, "MS", "Makes stops harder one way and softer the other. Above 0 favours turns to the right.", (t, v, _) => { t.StopCw *= 1 + v / 120; t.StopCcw *= 1 - v / 120; }, approx: true),
            Num("tr", "Tail: Max Rotation Speed", "°/s", 100, 1000, 10, 420, "MS", "Pirouette speed at full stick.", (t, v, _) => Rate(t, 2, v), start: (c, _) => c.YawRate),
        }),
        new("Gov & Level", new[]
        {
            Pick("use_gov", "Use Governor", OffOn, 0, "MR", "On: the unit holds the rotor speed. The sim starts with it on.", (t, v, _) => t.Governor = v > 0.5, true, start: (_, _) => 1),
            Pick("use_resc", "Use Rescue", OffOn, 0, "MR", "Climbs after levelling. The sim starts with it on.", (t, v, _) => { if (v < 0.5) t.RescueCollectiveDeg = 0; }, true, true, (_, _) => 1, true),
            Num("angle", "Max Angle", "°", 10, 90, 1, 45, "RR", "Steepest tilt at full stick while Auto Level is on.", (t, v, _) => t.LevelAngle = v),
            Num("lgain", "Auto Level Gain", "", 1, 100, 1, 25, "RR", "How quickly the helicopter is levelled.", (t, v, _) => { t.LevelGain *= Math.Min(3, v / 25); t.RescueSeconds = M.Clamp(15 / v, 0.3, 5); }),
            Num("rpitch", "Resc. Max Pitch", "%", 0, 100, 1, 60, "SS", "Collective used to climb away.", (t, v, c) => t.RescueCollectiveDeg = Pct(c, v / 100)),
            Num("rdur", "Resc. Pitch Dur.", "s", 0, 10, 0.1, 2, "SS", "How long rescue climbs. The sim holds it for as long as you hold rescue."),
        }),
        new("Cyclic Gains", new[]
        {
            Num("blade", "Blade Length", "mm", 155, 806, 1, 700, "MS", "The unit scales itself to the blades.", bank: false, start: (c, _) => c.R < 0.5 ? 325 : 700),
            Num("gains", "Cyclic Gains A+E", "", 5, 100, 1, 50, "MS", "Scales aileron and elevator gains together.", (t, v, _) => { Cyc(t.P, v / 50); Cyc(t.I, v / 50); }),
        }),
    })
    {
        Follows = "Follows the advanced sections of the Brain 2 / iKON 2 set-up software. Setup 1 to 3 are the banks.",
        Finish = (t, v, _) => Servos(t, Sign(v("rev1")), Sign(v("rev2")), Sign(v("rev3"))),
        Unknown = new[] { "rev1", "rev2", "rev3", "rev4", "orient" },
        Setup = new FblStep[]
        {
            new("Orientation", "Choose how the unit sits. In the sim it lies top up with the wires to the back.", new[] { "orient" }),
            new("Swashplate type", "Choose the servo layout. Both helicopters use 120°.", new[] { "swash" }),
            new("Servo directions", "Move the collective stick up. All three swash servos must lift together: the swash rises and stays level.", new[] { "rev1", "rev2", "rev3" }, BenchCheck.Collective),
            new("Cyclic directions", "Push the cyclic stick. The swash must lean the way the stick goes.", new[] { "rev1", "rev2", "rev3" }, BenchCheck.CyclicStick),
            new("Tail direction", "Push the rudder right. The tail rotor must push the nose right.", new[] { "rev4" }, BenchCheck.RudderStick),
            new("Swash limits", "Set the collective and cyclic range.", new[] { "pit_max", "ring" }),
            new("Gyro check", "Tilt the helicopter by hand. The swash must lean against the tilt. If it follows, the orientation is wrong.", new[] { "orient" }, BenchCheck.CyclicGyro),
            new("Tail gyro check", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "orient", "rev4" }, BenchCheck.RudderGyro),
            new("Rescue and governor", "Choose what the unit takes care of.", new[] { "use_gov", "use_resc", "s1", "s2", "s3" }),
        },
    };
}
