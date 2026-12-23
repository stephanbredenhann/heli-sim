using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>Microbeast Plus with ProEdition firmware 5: lettered menus from the maker's wiki. Most settings are five steps with no published numbers.</summary>
static class BrandBeastX
{
    static readonly string[] Five = { "Very low", "Low", "Medium", "High", "Very high" };
    static readonly double[] CycRate = { 200, 270, 350, 450, 400 }, YawRate = { 300, 420, 520, 620, 600 }, Expo = { 0.35, 0.28, 0.28, 0.25, 0 };
    static double CycGain(HeliConfig c) => c.R < 0.5 ? 75 : 100;
    public static FblBrand Make() => new("beastx", "BeastX Microbeast Plus", new FblPage[]
    {
        new("Setup Menu", new[]
        {
            Pick("a", "A  Device orientation", new[] { "Flat, socket to the tail", "Flat, socket forward", "Upside down, socket to the tail", "Upside down, socket forward" }, 0, "MS", "How the unit sits. In the sim it lies flat with the socket to the tail. The wrong choice reverses gyros.", (t, v, _) => Mounting(t, (int)v), late: true),
            Pick("b", "B  Swashplate servo frequency", new[] { "50 Hz", "65 Hz", "120 Hz", "165 Hz", "200 Hz" }, 4, "RS", "How often the swash servos are updated."),
            Pick("c", "C  Rudder pulse width", new[] { "760 µs", "960 µs", "1520 µs" }, 2, "MR", "Tail servo pulse width."),
            Pick("d", "D  Rudder servo frequency", new[] { "50 Hz", "165 Hz", "270 Hz", "333 Hz", "560 Hz" }, 3, "RS", "How often the tail servo is updated."),
            Num("e_l", "E  Rudder limit left", "%", 20, 100, 1, 100, "SS", "Tail travel to the left.", (t, v, _) => t.TailLimitCcw *= v / 100, false),
            Num("e_r", "E  Rudder limit right", "%", 20, 100, 1, 100, "SS", "Tail travel to the right.", (t, v, _) => t.TailLimitCw *= v / 100, false),
            Dir("f", "F  Rudder control direction", "Which way the tail gyro corrects.", t => t.GyroReversed[2] = !t.GyroReversed[2]),
            Pick("g", "G  Swashplate mixer", new[] { "Mechanical", "90°", "120°", "140°", "135°/140° (1:1)" }, 2, "MR", "Servo layout. Both helicopters have a 120° swashplate."),
            Num("g_rot", "G  Virtual swash rotation", "°", -90, 90, 1, 0, "RR", "Turns the cyclic round the mast. Two-blade heads need 0.", (t, v, _) => t.SwashPhaseDeg += v, false),
            Pick("h1", "H  Servo reverse CH1 elevator", NorRev, 0, "MS", "Back swash servo.", (_, _, _) => { }, approx: true),
            Pick("h2", "H  Servo reverse CH2 aileron", NorRev, 0, "MS", "Left swash servo.", (_, _, _) => { }, approx: true),
            Pick("h3", "H  Servo reverse CH3 aileron", NorRev, 0, "MS", "Right swash servo.", (_, _, _) => { }, approx: true),
            Dir("i_ele", "I  Elevator direction", "Which way the unit corrects on elevator.", t => t.GyroReversed[1] = !t.GyroReversed[1]),
            Dir("i_ail", "I  Aileron direction", "Which way the unit corrects on aileron.", t => t.GyroReversed[0] = !t.GyroReversed[0]),
            Num("j_ele", "J  Swash trim elevator", "", -50, 50, 1, 0, "SM", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimPitchDeg += v * 0.1, false, true),
            Num("j_ail", "J  Swash trim aileron", "", -50, 50, 1, 0, "SM", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimRollDeg += v * 0.1, false, true),
            Num("k", "K  Cyclic throw", "°", 3, 9, 0.1, 6, "SM", "The unit needs to know what 6° of cyclic pitch looks like. A wrong reference makes every cyclic gain wrong.", (t, v, _) => { Cyc(t.P, v / 6); Cyc(t.F, v / 6); }, false),
            Num("l_max", "L  Collective pitch maximum", "%", 20, 100, 1, 100, "SS", "Most positive collective; 100% is this helicopter's maximum.", (t, v, _) => t.CollectiveMax *= v / 100, false),
            Num("l_min", "L  Collective pitch minimum", "%", 20, 100, 1, 100, "SS", "Most negative collective.", (t, v, _) => t.CollectiveMin *= v / 100, false),
            Num("m", "M  Servo limit", "%", 20, 100, 1, 100, "SS", "Limits combined cyclic so nothing jams. Leave it as high as it will go.", (t, v, _) => t.CyclicRing *= v / 100, false),
            Pick("n", "N  Governor", new[] { "Off", "Electric", "Nitro" }, 0, "RR", "On: the unit holds the rotor speed. The sim starts on Electric.", (t, v, _) => t.Governor = v > 0.5, start: (_, _) => 1),
        }),
        new("Governor Menu", new[]
        {
            Num("gb", "B  Throttle low position", "µs", 900, 1500, 1, 1100, "SS", "Throttle signal at motor stop.", bank: false),
            Num("gc", "C  Throttle high position", "µs", 1500, 2100, 1, 1900, "SS", "Throttle signal at full power.", bank: false),
            Num("gd1", "D  Rotor speed, normal", "rpm", 800, 5000, 10, 1900, "MS", "On the real unit the radio's throttle channel sets this. Here it is one speed per flight mode.", (t, v, _) => t.HeadSpeeds[0] = v, false, start: (c, _) => c.HeadSpeeds[0]),
            Num("gd2", "D  Rotor speed, idle-up 1", "rpm", 800, 5000, 10, 1900, "MS", "Rotor speed in idle-up 1.", (t, v, _) => t.HeadSpeeds[1] = v, false, start: (c, _) => c.HeadSpeeds[1]),
            Num("gd3", "D  Rotor speed, idle-up 2", "rpm", 800, 5000, 10, 1900, "MS", "Rotor speed in idle-up 2.", (t, v, _) => t.HeadSpeeds[2] = v, false, start: (c, _) => c.HeadSpeeds[2]),
            Num("ge", "E  Signal divider", "", 1, 7, 1, 5, "MS", "Motor poles divided by two.", bank: false),
            Num("gf", "F-H  Main gear ratio", "", 1, 20, 0.05, 10, "SS", "Motor turns for one rotor turn.", bank: false, start: (c, _) => c.Gear),
        }),
        new("Gains", new[]
        {
            Num("dial1", "Dial 1  Cyclic gain", "%", 50, 150, 1, 100, "MM", "How firmly attitude is held. The maker suggests 75% for a 450.", (t, v, c) => { double k = v / CycGain(c); Cyc(t.P, k); Cyc(t.I, k); }, start: (c, _) => CycGain(c)),
            Num("dial2", "Dial 2  Cyclic feed forward", "%", 50, 150, 1, 100, "RR", "Sends the stick straight to the servos for a direct feel.", (t, v, _) => Cyc(t.F, v / 100)),
            Num("dial3", "Dial 3  Tail gyro response", "%", 50, 150, 1, 100, "SS", "How hard the tail stops and starts. Set the tail gain first.", (t, v, _) => { t.Response[2] *= v / 100; t.StopCw *= v / 100; t.StopCcw *= v / 100; }),
            Num("tail", "Tail gyro gain", "%", 0, 100, 1, 50, "MS", "Tail holding power. The maker says to start in the middle.", (t, v, _) => { t.TailP *= v / 50; t.TailI *= v / 50; }),
            Pick("tail_mode", "Tail gyro mode", new[] { "Normal-Rate", "HeadingLock" }, 1, "MS", "HeadingLock holds the heading; Normal-Rate only damps.", (t, v, _) => t.HeadingHold = v > 0.5, true),
        }),
        new("Parameter Menu", new[]
        {
            Num("pa_ele", "A  Quick trim elevator", "", -20, 20, 1, 0, "SR", "Takes out drift in the hover.", (t, v, _) => t.TrimPitchDeg += v * 0.1, false, true),
            Num("pa_ail", "A  Quick trim aileron", "", -20, 20, 1, 0, "SR", "Takes out drift in the hover.", (t, v, _) => t.TrimRollDeg += v * 0.1, false, true),
            Pick("pb", "B  Control style", new[] { "Normal", "Sport", "Pro", "Extreme", "Transmitter" }, 1, "MM", "Turning speed and expo together. The rates behind each name are the sim's own.", (t, v, _) => { int i = (int)v; t.MaxRate[0] = t.MaxRate[1] = CycRate[i]; t.MaxRate[2] = YawRate[i]; for (int a = 0; a < 3; a++) t.Expo[a] = Expo[i]; }, true),
            Pick("pc", "C  Speed flight stability", Five, 2, "MR", "Holds the nose level when collective is pumped in fast flight.", (t, v, _) => { t.CollectiveToPitch += (v - 2) * 0.25; t.I[1] *= 1 + (v - 2) * 0.15; }, true, true),
            Pick("pd", "D  Rudder rate consistency", Five, 2, "MR", "How hard the tail holds an even turning rate.", (t, v, _) => t.TailI *= 1 + (v - 2) * 0.3, true),
            Pick("pe", "E  Stick deadzone", new[] { "Very small", "Small", "Medium", "Large", "Very large" }, 1, "MR", "Stick movement ignored around the centre.", (t, v, _) => { for (int a = 0; a < 3; a++) t.Deadband[a] = 0.005 + 0.01 * v; }, true, true),
            Pick("pf", "F  RevoMix", new[] { "Off", "Low, normal direction", "High, normal direction", "Low, reverse direction", "High, reverse direction" }, 0, "MR", "Tail pitch added with collective. Off leaves it all to the gyro. Reverse makes it worse here.", (t, v, _) => t.TailCollectiveFF *= v switch { 0 => 0.75, 1 => 1, 2 => 1.35, 3 => -0.5, _ => -1 }, true, true),
            Pick("pg", "G  Cyclic response", new[] { "Normal", "Slightly increased", "Increased", "High", "Very high" }, 0, "MR", "Livelier reaction to the cyclic stick, like a flybar.", (t, v, _) => { t.Boost[0] += v * 0.25; t.Boost[1] += v * 0.25; double k = 1 + v * 0.12; t.Response[0] *= k; t.Response[1] *= k; }, true, true),
            Pick("ph", "H  Pitch boost", new[] { "Off", "Low", "Medium", "High", "Very high" }, 0, "MR", "Extra collective while the stick moves quickly.", bank: true),
            Pick("pi", "I  Throttle response", new[] { "Soft", "Normal", "Slightly aggressive", "Aggressive", "Very aggressive" }, 1, "RR", "How strongly the governor answers a load.", (t, v, _) => t.GovP *= 0.65 + 0.35 * v, true),
            Num("pj", "J  Slow rampup speed", "rpm/s", 50, 400, 10, 100, "RR", "How fast the rotor first spools up.", (t, v, c) => t.SpoolSeconds = M.Clamp(c.HeadSpeeds[0] / v, 3, 30), start: (c, _) => c.HeadSpeeds[0] > 3000 ? 200 : 100),
            Num("pk", "K  Fast rampup speed", "rpm/s", 300, 900, 10, 500, "RR", "How fast the rotor comes back after an aborted autorotation.", (t, v, c) => t.BailoutSeconds = M.Clamp(c.HeadSpeeds[0] / v / 2, 0.5, 6)),
        }),
        new("AttitudeControl", new[]
        {
            Pick("att", "L  Operation mode", new[] { "Bailout rescue", "Bailout rescue with pitch", "3D mode", "3D mode with pitch", "Angular mode" }, 1, "MS", "Rescue always ends skids down; 3D takes the nearer way. Only the modes with pitch climb.", (t, v, _) => { t.RescueToNearest = v is 2 or 3; if (v is 0 or 2 or 4) t.RescueCollectiveDeg = 0; }, true, late: true),
            Num("att_pitch", "M  AttitudeControl pitch", "%", 0, 100, 1, 60, "SS", "Collective used after levelling.", (t, v, c) => t.RescueCollectiveDeg = Pct(c, v / 100)),
            Num("att_gain", "AttitudeControl gain", "%", 1, 100, 1, 50, "MM", "How quickly the helicopter is levelled.", (t, v, _) => { t.LevelGain *= v / 50; t.RescueSeconds = M.Clamp(30 / v, 0.3, 5); }),
            Num("att_boost", "Pitch boost", "%", 0, 100, 1, 0, "SS", "Extra collective just after levelling."),
            Num("att_angle", "Maximum tilt angle", "°", 10, 80, 1, 45, "SR", "Steepest tilt at full stick in Angular mode.", (t, v, _) => t.LevelAngle = v),
        }),
    })
    {
        Follows = "Follows the lettered menus of Microbeast Plus with ProEdition firmware 5.",
        Finish = (t, v, _) => Servos(t, Sign(v("h1")), Sign(v("h2")), Sign(v("h3"))),
        Unknown = new[] { "h1", "h2", "h3", "i_ele", "i_ail", "f" },
        Setup = new FblStep[]
        {
            new("A  Device orientation", "Choose how the unit lies. In the sim it lies flat with the socket to the tail.", new[] { "a" }),
            new("B-D  Servo types", "Choose the servo frequencies and pulse width. They make no difference in the sim.", new[] { "b", "c", "d" }),
            new("E  Rudder limits", "Push the rudder right. The tail rotor must push the nose right. Then set how far it may go.", new[] { "e_l", "e_r" }, BenchCheck.RudderStick),
            new("F  Rudder control direction", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "f" }, BenchCheck.RudderGyro),
            new("G  Swashplate mixer", "Choose the servo layout. Both helicopters use 120°.", new[] { "g" }),
            new("H  Servo reverse", "Move the collective stick up. All three swash servos must lift together: the swash rises and stays level.", new[] { "h1", "h2", "h3" }, BenchCheck.Collective),
            new("H-I  Stick directions", "Push the cyclic stick. The swash must lean the way the stick goes. If not, all three servos run backwards.", new[] { "h1", "h2", "h3" }, BenchCheck.CyclicStick),
            new("I  Cyclic directions", "Tilt the helicopter by hand. The swash must lean against the tilt.", new[] { "i_ele", "i_ail" }, BenchCheck.CyclicGyro),
            new("J-M  Trim, throw and limits", "Level the swash, set the 6° reference, the collective range and the servo limit.", new[] { "k", "l_max", "l_min", "m" }),
            new("N  Governor", "Choose who holds the rotor speed.", new[] { "n", "gd1", "gd2", "gd3" }),
        },
    };
}
