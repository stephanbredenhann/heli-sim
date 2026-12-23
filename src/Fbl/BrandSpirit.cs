using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>Spirit: tabs and names from the maker's online manual. The manual gives recommended values more often than ranges.</summary>
static class BrandSpirit
{
    static double MaxHead(HeliConfig c) => Math.Round(c.HeadSpeeds[2] / 0.9 / 10) * 10;
    public static FblBrand Make() => new("spirit", "Spirit", new FblPage[]
    {
        new("General", new[]
        {
            Pick("position", "Position", new[] { "As fitted", "Turned round", "Upside down", "Upside down, turned round" }, 0, "SS", "How the unit sits in the helicopter. The wrong choice reverses gyros.", (t, v, _) => Mounting(t, (int)v), late: true),
            Pick("swash", "Swashplate", new[] { "CCPM 120°", "CCPM 135°", "CCPM 140°", "CCPM 90°", "Mechanical (H1)" }, 0, "RS", "Servo layout. Both helicopters have a 120° swashplate."),
            Pick("receiver", "Receiver", new[] { "S-BUS", "PPM", "SRXL / SUMD", "Spektrum", "PWM" }, 0, "RS", "How the receiver is connected. The sim's radio needs none."),
            Num("style", "Flight style", "", 0, 10, 1, 4, "RM", "Low is exact and mechanical, high is softer and closer to a flybar.", (t, v, _) => { t.IDecay += Math.Max(0, v - 4) * 0.15; double k = 1 + (4 - v) * 0.05; t.Response[0] *= k; t.Response[1] *= k; }, approx: true),
        }),
        new("Servos", new[]
        {
            Pick("servo_pulse", "Type: Neutral pulse", new[] { "1520 µs", "960 µs", "760 µs" }, 0, "RS", "Servo pulse width."),
            Pick("servo_freq", "Type: Frequency", new[] { "50 Hz", "200 Hz", "333 Hz", "560 Hz" }, 2, "RS", "How often the servos are updated."),
            Num("sub_ail", "Subtrim: Aileron", "", -127, 127, 1, 0, "RR", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimRollDeg += v * 0.05, false, true),
            Num("sub_ele", "Subtrim: Elevator", "", -127, 127, 1, 0, "RR", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimPitchDeg += v * 0.05, false, true),
            Pick("rev_ele", "Reverse: CH2 elevator", NorRev, 0, "MS", "Back swash servo. All swash servos must move the same way with collective.", (_, _, _) => { }, approx: true),
            Pick("rev_ail", "Reverse: CH1 aileron", NorRev, 0, "MS", "Left swash servo.", (_, _, _) => { }, approx: true),
            Pick("rev_pit", "Reverse: CH3 pitch", NorRev, 0, "MS", "Right swash servo.", (_, _, _) => { }, approx: true),
            Dir("rev_rud", "Reverse: CH4 rudder", "Turns the tail servo round, both stick and gyro correction.", t => Output(t, 2)),
        }),
        new("Limits", new[]
        {
            Num("pitch_range", "Collective pitch range", "", 32, 255, 1, 200, "RS", "Most collective, up and down. 200 is this helicopter's maximum.", (t, v, _) => { double k = Math.Min(1, v / 200); t.CollectiveMax *= k; t.CollectiveMin *= k; }, false),
            Num("ring", "Cyclic Ring", "", 32, 255, 1, 200, "RS", "Most cyclic tilt. 200 is this helicopter's maximum.", (t, v, _) => t.CyclicRing *= Math.Min(1, v / 200), false),
            Num("rud_l", "Rudder: Left limit", "", 32, 255, 1, 200, "RS", "Tail travel to the left.", (t, v, _) => t.TailLimitCcw *= Math.Min(1, v / 200), false),
            Num("rud_r", "Rudder: Right limit", "", 32, 255, 1, 200, "RS", "Tail travel to the right.", (t, v, _) => t.TailLimitCw *= Math.Min(1, v / 200), false),
        }),
        new("Sensor", new[]
        {
            Num("cyc_gain", "Cyclic gain", "%", 0, 100, 1, 55, "SM", "How firmly attitude is held. Raise until it shakes, then go back a little.", (t, v, _) => { Cyc(t.P, G(v, 55)); Cyc(t.I, G(v, 55)); }),
            Num("rud_common", "Rudder Common Gain", "x", 0.5, 2, 0.05, 1, "SM", "Scales the tail gain when the gain itself runs out of range.", (t, v, _) => { t.TailP *= v; t.TailI *= v; }),
            Num("rud_gain", "Rudder Gain", "%", -100, 100, 1, 50, "MM", "Tail holding power. Below 0 the tail only damps and no longer holds its heading.", (t, v, _) => { double k = G(Math.Abs(v), 50); t.TailP *= k; t.TailI *= k; if (v < 0) t.HeadingHold = false; }),
            Num("speed_cyc", "Rotation speed: Cyclic", "°/s", 50, 1000, 10, 250, "MM", "Roll and flip speed at full stick.", (t, v, _) => { Rate(t, 0, v); Rate(t, 1, v); }),
            Num("speed_rud", "Rotation speed: Rudder", "°/s", 50, 2000, 10, 400, "MS", "Pirouette speed at full stick. The maker suggests 300 to 500.", (t, v, _) => Rate(t, 2, v)),
        }),
        new("Stabi", new[]
        {
            Pick("stabi", "Function", new[] { "Disabled", "Rescue (Normal)", "Rescue (Acro)", "Stabilisation (Normal)" }, 0, "MS", "What the stabi switch does. Normal rescue ends skids down, Acro takes the nearer way. The sim starts with Normal rescue.", (t, v, _) => { t.RescueToNearest = v == 2; if (v is 0 or 3) t.RescueCollectiveDeg = 0; }, true, true, (_, _) => 1, true),
            Num("resc_pitch", "Rescue collective pitch", "%", 0, 100, 1, 60, "MS", "Collective used to climb away; 100% is full collective.", (t, v, c) => t.RescueCollectiveDeg = Pct(c, v / 100)),
            Num("stick_prio", "Sticks priority", "", 0, 16, 1, 5, "RS", "How much your sticks still do during rescue."),
            Num("dir_rate", "Direction control rate", "", 0, 5, 1, 3, "RS", "How far and fast the sticks tilt the helicopter in stabilisation.", (t, v, _) => t.LevelAngle = 16 + 8 * v, approx: true),
            Num("acro_delay", "Acro Delay", "s", 0, 5, 0.1, 0, "SS", "Climb inverted this long before rolling upright."),
            Num("resc_time", "Rescue Duration", "s", 0.1, 5, 0.1, 2, "RS", "How long rescue climbs before it hovers."),
            Num("hover_pitch", "Hovering Collective Pitch", "%", 0, 100, 1, 40, "SM", "Collective after the climb."),
        }),
        new("Advanced", new[]
        {
            Num("geometry", "Geometry 6°", "", 64, 250, 1, 125, "RS", "Tells the unit how much servo travel gives 6° of cyclic pitch. The sim's units are measured already."),
            Dir("coll_dir", "Collective Direction", "Turns the collective round, for heads with trailing edge control.", Collective),
            Num("ele_filter", "Elevator filter", "", 0, 10, 1, 1, "RM", "Takes the bounce out of hard elevator stops. Too much feels soft.", (t, v, _) => t.D[1] += (v - 1) * 0.25),
            Num("cyc_ff", "Cyclic feed forward", "", 0, 10, 1, 4, "SR", "Sends the stick straight to the servos for a direct feel.", (t, v, _) => Cyc(t.F, 0.5 + 0.125 * v)),
            Num("rud_delay", "Rudder delay", "", 0, 30, 1, 5, "RM", "Damps the tail to suit the servo. Fast servos want about 5.", (t, v, _) => t.TailD += (v - 5) / 20),
            Num("rud_ff", "Rudder Feed Forward", "", 0, 20, 1, 5, "SM", "How sharply the tail follows the stick.", (t, v, _) => t.Response[2] *= 0.5 + 0.1 * v),
            Num("revomix", "Rudder Revomix", "", 0, 10, 1, 1, "MM", "Tail pitch added with collective. 3D pilots use 3 or 4.", (t, v, _) => t.TailCollectiveFF *= v <= 1 ? v : 1 + (v - 1) * 0.12),
            Num("revomix_cyc", "Cyclic Mix", "", 0, 10, 1, 0, "SM", "Tail pitch added with cyclic.", (t, v, _) => t.TailCyclicFF += v * 0.3),
            Num("piro", "Pirouette consistency", "", 130, 250, 1, 160, "RM", "Keeps pirouettes even. Too high and the tail wags slowly.", (t, v, _) => t.TailI *= Math.Pow(v / 160, 2)),
        }),
        new("Expert Settings", new[]
        {
            Pick("rotor_dir", "Rotor Rotation Direction", new[] { "Clockwise", "Counter clockwise" }, 0, "MS", "Seen from above. These helicopters turn clockwise.", (t, v, _) => { if (v > 0.5) RotorTurnsOtherWay(t); }, late: true),
            Num("phase", "Cyclic phase", "°", -90, 90, 1, 0, "SM", "Turns the cyclic round the mast. Two-blade heads need 0.", (t, v, _) => t.SwashPhaseDeg += v, false),
            Num("antigrav", "Anti-Gravity", "", 0, 5, 1, 1, "SM", "Makes up and down collective feel alike."),
            Num("pitchup", "Pitchup Compensation", "", 0, 4, 1, 1, "RM", "Holds the nose down when collective is pumped.", (t, v, _) => t.CollectiveToPitch += (v - 1) * 0.3),
            Num("pump", "Pitch Pump Booster", "", 0, 4, 1, 0, "RR", "Extra collective while the stick moves quickly."),
            Num("swash_i", "Swashplate Integral", "", 0, 20, 1, 9, "RM", "Attitude hold. Low feels like a flybar, high feels locked in.", (t, v, _) => Cyc(t.I, G(v, 9))),
            Num("swash_damp", "Swashplate Dampening", "", 0, 20, 1, 0, "SM", "Extra damping if cyclic stops bounce.", (t, v, _) => { t.D[0] += v * 0.1; t.D[1] += v * 0.1; }),
            Num("stop_cw", "Rudder Stop Gain CW", "%", 0, 250, 1, 120, "RM", "How hard a turn to the right is stopped.", (t, v, _) => t.StopCw *= Math.Max(0.15, v / 120)),
            Num("stop_ccw", "Rudder Stop Gain CCW", "%", 0, 250, 1, 80, "RM", "How hard a turn to the left is stopped.", (t, v, _) => t.StopCcw *= Math.Max(0.15, v / 80)),
            Num("tta_p", "Torque Tail Assist P", "", 0, 50, 1, 0, "MS", "For motor-driven tails only."),
            Pick("filter", "Motion Sensor Filter", new[] { "Low Latency", "Standard", "Strong" }, 1, "MR", "Vibration filtering. The sim's helicopters do not vibrate."),
            Num("deadband", "Stick deadband", "", 0, 30, 1, 8, "RM", "Stick movement ignored around the centre.", (t, v, _) => { for (int i = 0; i < 3; i++) t.Deadband[i] = v / 1000; }, approx: true),
        }),
        new("Governor", new[]
        {
            Pick("gov", "Governor", OffOn, 0, "MR", "On: the unit holds the rotor speed. Off: the throttle curve drives the motor. The sim starts with it on.", (t, v, _) => t.Governor = v > 0.5, true, false, (_, _) => 1),
            Num("max_head", "Max. Head Speed", "rpm", 500, 6000, 10, 2500, "SS", "Rotor speed at a 100% throttle curve. The sim's flight modes use fixed curves below it, so this scales all three.", (t, v, c) => { for (int i = 0; i < 3; i++) t.HeadSpeeds[i] = c.HeadSpeeds[i] * M.Clamp(v / MaxHead(c), 0.4, 1.25); }, false, start: (c, _) => MaxHead(c)),
            Num("thr_min", "Throttle Range - Min.", "µs", 800, 1500, 1, 1100, "SM", "Throttle signal at motor stop.", bank: false),
            Num("thr_max", "Throttle Range - Max.", "µs", 1500, 2200, 1, 1900, "SM", "Throttle signal at full power.", bank: false),
            Num("divider", "Sensing Divider", "", 1, 10, 1, 5, "SS", "Motor poles divided by two.", bank: false),
            Pick("spool", "Spoolup rate", new[] { "Slow", "Medium", "Fast" }, 0, "SM", "How fast the rotor comes up to speed.", (t, v, _) => t.SpoolSeconds = v == 0 ? 12 : v == 1 ? 9 : 6),
            Num("gov_resp", "Governor Response", "", 1, 10, 1, 5, "SS", "How quickly the governor answers a change in load.", (t, v, _) => t.GovP *= v / 5),
            Num("gov_hold", "Holding Performance", "", 1, 10, 1, 5, "SS", "How well speed is kept through long loads.", (t, v, _) => t.GovI *= v / 5),
            Num("gov_limit", "Holding Limit", "%", 0, 100, 1, 80, "SM", "Shortens overspeed after hard manoeuvres."),
            Num("bailout", "Autorotation Bailout rate", "", 1, 10, 1, 6, "SS", "How quickly the rotor comes back after an aborted autorotation.", (t, v, _) => t.BailoutSeconds = 9.6 / v),
        }),
    })
    {
        Follows = "Follows the tabs of Spirit Settings, the maker's set-up software.",
        Finish = (t, v, _) => Servos(t, Sign(v("rev_ele")), Sign(v("rev_ail")), Sign(v("rev_pit"))),
        Unknown = new[] { "rev_ele", "rev_ail", "rev_pit", "rev_rud", "position" },
        Setup = new FblStep[]
        {
            new("Position and swashplate", "Tell the unit how it sits and how the swash servos are arranged. The position is checked again in the gyro steps.", new[] { "position", "swash" }),
            new("Servo directions", "Move the collective stick up. All three swash servos must lift together: the swash rises and stays level. If it only tilts, one servo runs backwards.", new[] { "rev_ele", "rev_ail", "rev_pit" }, BenchCheck.Collective),
            new("Cyclic directions", "Push the cyclic stick. The swash must lean the way the stick goes.", new[] { "rev_ele", "rev_ail", "rev_pit" }, BenchCheck.CyclicStick),
            new("Tail direction", "Push the rudder right. The tail rotor must push the nose right.", new[] { "rev_rud" }, BenchCheck.RudderStick),
            new("Gyro check", "Tilt the helicopter by hand. The swash must lean against the tilt. If it follows the tilt, the position is wrong.", new[] { "position" }, BenchCheck.CyclicGyro),
            new("Tail gyro check", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "position", "rev_rud" }, BenchCheck.RudderGyro),
            new("Limits", "Set the travel. The starting values are the most these helicopters can take.", new[] { "pitch_range", "ring", "rud_l", "rud_r" }),
            new("First gains", "Start with the suggested gains and tune them in the air.", new[] { "cyc_gain", "rud_gain", "speed_cyc", "speed_rud" }),
        },
    };
}
