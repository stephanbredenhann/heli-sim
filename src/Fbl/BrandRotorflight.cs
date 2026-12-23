using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>Rotorflight 2: names, ranges and defaults from the firmware source and the radio's Lua pages.</summary>
static class BrandRotorflight
{
    static FblParam[] Axis(string id, string label, int a, string unit, double max, double step, double[] def, string help, Action<FblTune, int, double>? f, bool approx = false)
    {
        string[] n = { "Roll", "Pitch", "Yaw" }; var r = new FblParam[def.Length];
        for (int i = 0; i < r.Length; i++) { int k = i; r[i] = Num($"{id}_{n[i].ToLowerInvariant()}", $"{n[i]} {label}", unit, a, max, step, def[i], "MM", help, f == null ? null : (t, v, _) => f(t, k, v), true, approx); }
        return r;
    }
    static FblParam[] Join(params FblParam[][] a) { var l = new System.Collections.Generic.List<FblParam>(); foreach (var x in a) l.AddRange(x); return l.ToArray(); }

    public static FblBrand Make() => new("rotorflight", "Rotorflight 2", new FblPage[]
    {
        new("Rates", Join(
            Axis("rate", "Max Rate", 0, "°/s", 1000, 5, new[] { 250.0, 250, 400 }, "Rotation speed at full stick.", (t, i, v) => t.MaxRate[i] = v),
            new[] { Num("rate_coll", "Coll Max", "°", 0, 25, 0.5, 12.5, "MM", "Blade pitch at full collective stick. The helicopter's own limit still applies.", (t, v, c) => { double k = Math.Min(1, v * M.Deg / c.MaxCollective); t.CollectiveMax *= k; t.CollectiveMin *= k; }) },
            Axis("expo", "Expo", 0, "%", 100, 1, new[] { 40.0, 40, 50 }, "Softens the stick around the centre. Full stick stays the same.", (t, i, v) => t.Expo[i] = v / 100),
            new[] { Num("expo_coll", "Coll Expo", "%", 0, 100, 1, 0, "MM", "Softens the collective around mid stick.", (t, v, _) => t.CollectiveExpo = v / 100) },
            Axis("shape", "Shape", 0, "", 100, 1, new[] { 12.0, 12, 12 }, "Where along the stick the expo curve bends.", null),
            Axis("resp", "Response Time", 0, "ms", 250, 5, new[] { 0.0, 0, 0 }, "Smooths stick movement. Higher is lazier.", (t, i, v) => t.Response[i] *= 60 / (60 + v)),
            Axis("accel", "Max Accel", 0, "°/s²", 50000, 250, new[] { 0.0, 0, 0 }, "Limits how hard a rotation starts and stops. 0 is no limit.", (t, i, v) => t.AccelLimit[i] = v))),
        new("PID Gains", Join(
            Axis("p", "P", 0, "", 1000, 1, new[] { 50.0, 50, 80 }, "How firmly the helicopter is held to the commanded rotation. Too much makes it shake.", (t, i, v) => { if (i < 2) t.P[i] *= G(v, 50); else t.TailP *= G(v, 80); }),
            Axis("i", "I", 0, "", 1000, 1, new[] { 100.0, 100, 120 }, "Holds attitude against wind and trim changes. Too much rebounds after a stop.", (t, i, v) => { if (i < 2) t.I[i] *= G(v, 100); else t.TailI *= G(v, 120); }),
            Axis("d", "D", 0, "", 1000, 1, new[] { 0.0, 40, 10 }, "Damps quick movement, for less bounce. Too much makes it buzz.", (t, i, v) => { if (i == 0) t.D[0] += Math.Min(4, v / 80); else if (i == 1) t.D[1] += M.Clamp((v - 40) / 80, -0.5, 4); else t.TailD += M.Clamp((v - 10) / 40, -0.25, 4); }),
            Axis("f", "FF", 0, "", 1000, 1, new[] { 100.0, 100, 0 }, "Sends the stick straight to the servos for a direct feel.", (t, i, v) => { if (i < 2) t.F[i] *= G(v, 100, 2.5); else t.TailF *= 1 + Math.Min(1.5, v / 200); }),
            Axis("b", "B", 0, "", 1000, 1, new[] { 0.0, 0, 0 }, "Extra kick while the stick is moving.", (t, i, v) => { if (i < 2) t.Boost[i] += Math.Min(3, v / 100); else t.Response[2] *= 1 + Math.Min(1, v / 200); }),
            Axis("o", "HSI Offset Gain", 0, "", 1000, 1, new[] { 50.0, 50 }, "Adds holding power at high rotor load, as in fast forward flight.", (t, i, v) => t.I[i] *= 1 + M.Clamp((v - 50) / 500, -0.1, 1), true))),
        new("Profile - Various", Join(new[]
        {
            Num("coll_pitch_ff", "Coll to pitch gain", "", 0, 250, 1, 0, "MM", "Adds elevator with collective, against the nose rising in climbs.", (t, v, _) => t.CollectiveToPitch += v / 125),
            Num("cross_gain", "Cross-Coupling Gain", "", 0, 250, 1, 50, "MM", "Takes out the roll that comes with a pure elevator command.", (t, v, _) => t.CrossCoupling *= G(v, 50)),
            Num("cross_ratio", "Cross-Coupling Ratio", "%", 0, 200, 1, 0, "MM", "How much of the same correction goes from roll to pitch."),
            Num("cross_cutoff", "Cross-Coupling Cutoff", "Hz", 1, 250, 1, 25, "MM", "How quickly the coupling correction may act."),
            Num("stop_cw", "CW stop gain", "", 25, 250, 1, 120, "MM", "How hard a turn to the right is stopped.", (t, v, _) => t.StopCw *= v / 120),
            Num("stop_ccw", "CCW stop gain", "", 25, 250, 1, 80, "MM", "How hard a turn to the left is stopped.", (t, v, _) => t.StopCcw *= v / 80),
            Num("yaw_cyclic_ff", "Cyclic FF gain", "", 0, 250, 1, 10, "MM", "Tail pitch added with cyclic, before the tail moves.", (t, v, _) => t.TailCyclicFF += Math.Min(4, v / 40)),
            Num("yaw_coll_ff", "Coll FF gain", "", 0, 250, 1, 60, "MM", "Tail pitch added with collective, against rotor torque. Watch the nose in a sudden climb.", (t, v, _) => t.TailCollectiveFF *= G(v, 60)),
            Num("yaw_precomp_cut", "Precomp cutoff", "Hz", 0, 250, 1, 5, "MM", "How quickly the tail precompensation may act."),
            Num("yaw_inertia", "Inertia gain", "", 0, 250, 1, 0, "MM", "Tail pitch added while the rotor speeds up or slows down."),
            Num("decay_cyclic", "Error decay time", "s", 0, 25, 0.1, 25, "MM", "How long the cyclic remembers an attitude error. Shorter feels more like a flybar.", (t, v, _) => t.IDecay += v > 0 ? 1 / v : 0),
            Pick("piro_comp", "Piro compensation", OffOn, 1, "SS", "Keeps the trim pointing the same way while the helicopter turns.", (t, v, _) => t.PiroComp = v > 0.5, true),
            Num("angle_strength", "Angle: Leveling gain", "", 0, 200, 1, 40, "MM", "How firmly Angle mode levels the helicopter.", (t, v, _) => t.LevelGain *= G(v, 40)),
            Num("angle_limit", "Angle: Maximum angle", "°", 10, 90, 1, 55, "MM", "Steepest tilt at full stick in Angle mode.", (t, v, _) => t.LevelAngle = v),
            Num("horizon_strength", "Horizon: Leveling gain", "", 0, 200, 1, 40, "MM", "Levelling around mid stick in Horizon mode, which the sim does not have."),
            Num("trainer_gain", "Acro Trainer: Leveling gain", "", 25, 255, 1, 75, "MM", "How firmly Acro Trainer stops at its limit. The sim does not have this mode."),
            Num("trainer_limit", "Acro Trainer: Maximum angle", "°", 10, 80, 1, 20, "MM", "Tilt limit in Acro Trainer mode."),
        }, Axis("bw", "Bandwidth", 0, "Hz", 250, 1, new[] { 50.0, 50, 100 }, "How fast the control loop works, traded against vibration. The sim has no vibration.", null))),
        new("Profile - Rescue", new[]
        {
            Pick("resc_on", "Enable rescue", OffOn, 0, "MM", "Rescue levels the helicopter and climbs. The firmware ships with it off; the sim starts with it on.", (t, v, _) => { if (v < 0.5) t.RescueCollectiveDeg = 0; }, true, true, (_, _) => 1, true),
            Num("resc_pull", "Pull-up collective", "%", 0, 100, 1, 65, "MM", "Collective used to climb away.", (t, v, c) => t.RescueCollectiveDeg = Pct(c, v / 100)),
            Num("resc_pull_t", "Pull-up time", "s", 0, 25, 0.1, 0.3, "MM", "How long the pull-up lasts. The sim holds it for as long as you hold rescue."),
            Pick("resc_flip", "Flip to upright", OffOn, 1, "MM", "On: always end skids down. Off: stay inverted if already inverted.", (t, v, _) => t.RescueToNearest = v < 0.5, true),
            Num("resc_flip_t", "Flip fail time", "s", 0, 25, 0.1, 2, "MM", "Gives up flipping after this long."),
            Num("resc_flip_gain", "Flip gain", "", 5, 250, 1, 200, "MM", "How keenly the flip is steered."),
            Num("resc_climb", "Climb collective", "%", 0, 100, 1, 45, "MM", "Collective in the climb after the pull-up."),
            Num("resc_climb_t", "Climb time", "s", 0, 25, 0.1, 1, "MM", "How long the climb lasts."),
            Num("resc_hover", "Hover collective", "%", 0, 100, 1, 35, "MM", "Collective once the climb is over."),
            Num("resc_exit_t", "Exit time", "s", 0, 25, 0.1, 0.5, "MM", "How gently control comes back to you."),
            Num("resc_level", "Leveling gain", "", 5, 250, 1, 100, "MM", "How keenly rescue levels."),
            Num("resc_rate", "Max leveling rate", "°/s", 1, 1000, 5, 300, "MM", "Fastest rotation used to get level.", (t, v, _) => t.RescueSeconds = M.Clamp(180 / v, 0.2, 5)),
            Num("resc_accel", "Max leveling accel", "°/s²", 1, 10000, 50, 3000, "MM", "How hard that rotation may start."),
        }),
        new("Profile - Governor", new[]
        {
            Num("gov_rpm", "Full headspeed", "rpm", 0, 50000, 10, 1000, "MM", "Rotor speed for this profile. The firmware ships with 1000; the sim starts at the helicopter's own speeds.", (t, v, c) => Array.Fill(t.HeadSpeeds, v <= 0 ? 0 : M.Clamp(v, 0.4 * c.HeadSpeeds[0], 1.25 * c.HeadSpeeds[2])), start: (c, b) => c.HeadSpeeds[b]),
            Num("gov_max", "Max throttle", "%", 10, 100, 1, 100, "MM", "Most throttle the governor may use."),
            Num("gov_min", "Min throttle", "%", 0, 100, 1, 10, "MM", "Least throttle the governor may use."),
            Num("gov_gain", "PID master gain", "", 0, 250, 1, 40, "MM", "Scales the governor as a whole."),
            Num("gov_p", "P-gain", "", 0, 250, 1, 40, "MM", "Quick answer to a change in rotor speed."),
            Num("gov_i", "I-gain", "", 0, 250, 1, 50, "MM", "Brings the rotor back to the exact speed."),
            Num("gov_d", "D-gain", "", 0, 250, 1, 0, "MM", "Damps the governor."),
            Num("gov_f", "FF-gain", "", 0, 250, 1, 10, "MM", "Scales the throttle added in advance by the weights below."),
            Num("gov_yaw", "Yaw precomp", "", 0, 250, 1, 10, "MM", "Throttle added with rudder."),
            Num("gov_cyc", "Cyclic precomp", "", 0, 250, 1, 10, "MM", "Throttle added with cyclic."),
            Num("gov_col", "Collective precomp", "", 0, 250, 1, 50, "MM", "Throttle added with collective, so the rotor does not sag in climbs."),
            Num("gov_tta", "TTA gain", "", 0, 250, 1, 0, "MM", "Uses the main motor to help a motor-driven tail. These helicopters have a tail belt or shaft."),
        }.With("gov_gain", "gov_p", "gov_i", "gov_f", "gov_cyc", "gov_col")),
        new("Servos", new[]
        {
            Num("servo_center", "Center", "µs", 375, 2250, 1, 1500, "SS", "Servo mid position.", bank: false),
            Num("servo_rate", "Rate", "Hz", 25, 1000, 1, 333, "SS", "How often the servos are updated.", bank: false),
        }),
        new("Mixer", new[]
        {
            Pick("swash_type", "Swashplate Type", new[] { "120°", "135°", "140°", "90° L", "90° V" }, 0, "MM", "Servo layout. Both helicopters have a 120° swashplate."),
            Pick("rotor_dir", "Main Rotor Direction", new[] { "Clockwise", "Counter-Clockwise" }, 0, "MM", "Seen from above. These helicopters turn clockwise; the wrong choice makes the tail kick with collective.", (t, v, _) => { if (v > 0.5) RotorTurnsOtherWay(t); }, late: true),
            Dir("ele_dir", "Elevator Control Direction", "Turns the elevator output round, both stick and gyro correction.", t => Output(t, 1)),
            Dir("ail_dir", "Aileron Control Direction", "Turns the aileron output round, both stick and gyro correction.", t => Output(t, 0)),
            Dir("col_dir", "Collective Control Direction", "Turns the collective round.", Collective),
            Dir("yaw_dir", "Yaw Control Direction", "Turns the tail output round, both stick and gyro correction.", t => Output(t, 2)),
            Num("geo", "Geo correction", "%", -25, 25, 0.2, 0, "MM", "Evens out up and down collective on bent linkages.", bank: false),
            Num("cyc_limit", "Cyclic blade pitch limit", "°", 0, 20, 0.1, 12.5, "SM", "Most cyclic pitch. The helicopter's own limit still applies.", (t, v, c) => t.CyclicRing *= Math.Min(1, v * M.Deg / c.MaxCyclic), false),
            Num("swash_ring", "Swashring", "%", 0, 100, 1, 100, "MM", "Limits combined cyclic so the swash cannot bind.", (t, v, _) => t.CyclicRing *= v / 100, false),
            Num("phase", "Phase angle", "°", -180, 180, 0.5, 0, "MM", "Turns the cyclic round the mast. Two-blade heads like these need 0.", (t, v, _) => t.SwashPhaseDeg += v, false),
            Num("tilt_pos", "Pos coll tilt corr", "%", -100, 100, 1, 0, "MM", "Evens out cyclic at full positive collective.", bank: false),
            Num("tilt_neg", "Neg coll tilt corr", "%", -100, 100, 1, 10, "MM", "Evens out cyclic at full negative collective.", bank: false),
            Num("trim_roll", "Roll trim", "%", -100, 100, 0.1, 0, "MM", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimRollDeg += v * 0.12, false),
            Num("trim_pitch", "Pitch trim", "%", -100, 100, 0.1, 0, "MM", "Levels the swash. Not needed on the sim's helicopters.", (t, v, _) => t.TrimPitchDeg += v * 0.12, false),
            Num("tail_idle", "Motor idle thrott", "%", 0, 25, 0.1, 0, "MS", "For motor-driven tails only.", bank: false),
        }),
        new("Governor", new[]
        {
            Pick("gov_mode", "Mode", new[] { "None", "Limit", "Direct", "Electric", "Nitro" }, 0, "MM", "Electric and Nitro hold the rotor speed; the others pass the throttle through. The firmware ships with None; the sim starts on Electric.", (t, v, _) => t.Governor = v >= 3, start: (_, _) => 3),
            Num("gov_startup", "Startup time", "s", 0, 60, 0.1, 20, "MM", "Time to reach the handover throttle.", bank: false),
            Num("gov_spoolup", "Spoolup time", "s", 0, 60, 0.1, 10, "MM", "Time to bring the rotor up to speed.", (t, v, _) => t.SpoolSeconds = Math.Max(1, v), false),
            Num("gov_tracking", "Tracking time", "s", 0, 60, 0.1, 5, "MM", "Time to change from one rotor speed to another.", bank: false),
            Num("gov_recovery", "Recovery time", "s", 0, 60, 0.1, 3, "MM", "Time to bring the rotor back after an aborted autorotation.", (t, v, _) => t.BailoutSeconds = Math.Max(0.3, v), false),
            Num("gov_ar_to", "Autorotation TO", "s", 0, 25, 0.1, 1.5, "MM", "How long quick recovery stays armed.", bank: false),
            Num("gov_handover", "Handover throttle", "%", 10, 100, 1, 25, "MM", "Throttle above which the governor takes over.", bank: false),
        }),
    })
    {
        Follows = "Follows the Rotorflight 2 radio pages, with directions from the Configurator's Mixer tab.",
        Finish = (t, v, _) =>
        {
            double k = v("gov_gain") / 40; t.GovP *= Math.Min(4, k * v("gov_p") / 40); t.GovI *= Math.Min(4, k * v("gov_i") / 50);
            t.GovF += Math.Min(1.5, k * v("gov_f") / 10 * 0.3 * (0.8 * v("gov_col") / 50 + 0.2 * v("gov_cyc") / 10));
        },
        Unknown = new[] { "ele_dir", "ail_dir", "col_dir", "yaw_dir" },
        Setup = new FblStep[]
        {
            new("Mixer: rotor and swashplate", "Tell the unit which way the rotor turns and how the swash servos sit. Seen from above, this rotor turns clockwise.", new[] { "swash_type", "rotor_dir" }),
            new("Collective direction", "Move the collective stick up. The whole swash must rise and stay level.", new[] { "col_dir" }, BenchCheck.Collective),
            new("Cyclic directions", "Push the cyclic stick. The swash must lean the way the stick goes.", new[] { "ele_dir", "ail_dir" }, BenchCheck.CyclicStick),
            new("Gyro check", "Tilt the helicopter by hand. The swash must lean against the tilt, trying to stay level with the ground.", new[] { "ele_dir", "ail_dir" }, BenchCheck.CyclicGyro),
            new("Tail direction", "Push the rudder right. The tail rotor must push the nose right.", new[] { "yaw_dir" }, BenchCheck.RudderStick),
            new("Tail gyro check", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "yaw_dir" }, BenchCheck.RudderGyro),
            new("Governor", "Choose who holds the rotor speed, and how fast it spools up.", new[] { "gov_mode", "gov_rpm", "gov_spoolup" }),
            new("Rates", "Set how fast the helicopter turns at full stick.", new[] { "rate_roll", "rate_pitch", "rate_yaw" }),
        },
    };
    /// <summary>Settings handled together in Finish: mark them as acting.</summary>
    static FblParam[] With(this FblParam[] p, params string[] ids) { for (int i = 0; i < p.Length; i++) if (Array.IndexOf(ids, p[i].Id) >= 0) p[i] = p[i] with { Effect = Effect.Full }; return p; }
}
