using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>Align 3GX with its PC software, version 2.1. Names and defaults come from an owner's copy of the software's help, not from Align itself.</summary>
static class BrandAlign
{
    static double Flip(double pct) => (0.2 + 0.7 * pct / 100) * 250;
    public static FblBrand Make() => new("align", "Align 3GX", new FblPage[]
    {
        new("Flight Mode 1", new[]
        {
            Num("cond", "Flight Condition Control", "%", 0, 100, 1, 40, "RR", "Low is direct and abrupt, high is smooth.", (t, v, _) => { double k = 1 + (40 - v) / 110; t.Response[0] *= k; t.Response[1] *= k; }),
            Num("elev_pre", "Collective Pitch Elev. Precompensation", "%", 0, 100, 1, 50, "RR", "Holds the nose level when collective is moved.", (t, v, _) => t.CollectiveToPitch += (v - 50) / 60),
            Num("ring", "Cyclic Ring", "%", 0, 100, 1, 85, "RR", "Limits combined aileron and elevator.", (t, v, _) => t.CyclicRing *= Math.Min(1, v / 85)),
            Num("expo", "Cyclic Pitch Exponential", "", 0, 5, 1, 0, "RR", "Softens the stick around the centre. 2 is suggested if the radio has no expo.", (t, v, _) => t.Expo[0] = t.Expo[1] = v * 0.14, start: (_, _) => 2),
            Num("flybar", "Simulated Flybar", "", 0, 100, 1, 0, "RR", "Feel of a flybar; higher is a heavier paddle. 0 is off.", (t, v, _) => { t.IDecay += v * 0.012; t.Boost[0] += v / 150; t.Boost[1] += v / 150; }, approx: true),
        }),
        new("Flight Mode 2", new[]
        {
            Num("roll", "Aileron Roll Rate", "%", 0, 100, 1, 50, "RR", "Roll speed at full stick: 50 is 138°/s, 100 is 225°/s. The sim starts at 100.", (t, v, _) => Rate(t, 0, Flip(v)), start: (_, _) => 100),
            Num("flip", "Elevator Flip Rate", "%", 0, 100, 1, 50, "RR", "Flip speed at full stick: 50 is 138°/s, 100 is 225°/s. The sim starts at 100.", (t, v, _) => Rate(t, 1, Flip(v)), start: (_, _) => 100),
            Num("ail_lim", "Aileron Travel Limit", "%", 0, 100, 1, 70, "RR", "Most aileron: 8° plus 0.08° for each percent.", (t, v, c) => t.CyclicRing *= Math.Min(1, (8 + 0.08 * v) / 13.6), approx: true),
            Num("ele_lim", "Elevator Travel Limit", "%", 0, 100, 1, 70, "RR", "Most elevator: 8° plus 0.08° for each percent.", (t, v, c) => t.CyclicRing *= Math.Min(1, (8 + 0.08 * v) / 13.6), approx: true),
            Num("damp", "Cyclic Pitch Dampening", "", 0, 100, 1, 50, "RR", "Softens cyclic stops. Low is more direct.", (t, v, _) => { t.D[0] += (v - 50) / 100; t.D[1] += (v - 50) / 100; }),
            Num("cdamp", "Collective Pitch Dampening", "", 0, 100, 1, 50, "RR", "Softens climbs and descents."),
            Num("accel", "Cyclic Pitch Acceleration", "", 0, 100, 1, 0, "SR", "Quicker reaction to the cyclic stick.", (t, v, _) => { t.Boost[0] += v / 60; t.Boost[1] += v / 60; }),
            Num("caccel", "Collective Pitch Acceleration", "", 0, 100, 1, 0, "SR", "Extra collective while the stick moves quickly."),
            Num("level", "Swashplate Level Speed", "", 0, 100, 1, 50, "RR", "How fast the swash levels itself on the ground."),
        }),
        new("Gyro dials", new[]
        {
            Num("d_ail", "AIL", "%", 0, 100, 1, 50, "RR", "Roll gyro gain, a dial on the unit.", (t, v, _) => { t.P[0] *= v / 50; t.I[0] *= v / 50; }),
            Num("d_ele", "ELE", "%", 0, 100, 1, 50, "RR", "Elevator gyro gain, a dial on the unit.", (t, v, _) => { t.P[1] *= v / 50; t.I[1] *= v / 50; }),
        }),
        new("Rudder", new[]
        {
            Num("r_gain", "Rudder gyro gain", "%", 0, 100, 1, 70, "SS", "Set from the radio's gain channel. Raise it until the tail hunts, then back off.", (t, v, _) => { t.TailP *= v / 70; }),
            Num("r_rate", "Rudder rate", "°/s", 100, 800, 10, 400, "SS", "Set from the radio's rudder travel on the real unit.", (t, v, _) => Rate(t, 2, v)),
            Num("r_lock", "Rudder Locking Gain", "", 0, 100, 1, 70, "SR", "Heading hold. Too high wags slowly in the hover.", (t, v, _) => t.TailI *= v / 70),
            Num("r_acc", "Rudder Acceleration", "", 0, 100, 1, 0, "RR", "Makes the tail start harder, for larger helicopters.", (t, v, _) => t.Response[2] *= 1 + v / 120),
            Num("r_anti", "Anti Torque Compensation", "", 0, 100, 1, 20, "RR", "Tail pitch added against the main rotor. Raise it if right rudder feels weak.", (t, v, _) => t.TailCollectiveFF *= Math.Min(2.5, v / 20)),
            Num("r_delay", "DELAY", "%", 0, 100, 1, 0, "RS", "Slows the tail to suit a slow servo.", (t, v, _) => t.Response[2] *= 1 - v / 150),
            Num("r_lim", "LIMIT", "%", 20, 100, 1, 100, "SS", "Tail travel both ways.", (t, v, _) => { t.TailLimitCw *= v / 100; t.TailLimitCcw *= v / 100; }, false),
            Pick("r_servo", "1520 / 760", new[] { "1520 µs", "760 µs" }, 0, "MS", "Tail servo pulse width."),
            Pick("r_type", "DS / AS", new[] { "Digital", "Analog" }, 0, "RS", "Tail servo type."),
        }),
        new("Governor", new[]
        {
            Pick("gov", "Governor", OffOn, 0, "RR", "On: the unit holds the rotor speed. The sim starts with it on.", (t, v, _) => t.Governor = v > 0.5, start: (_, _) => 1),
            Num("g_resp", "Governor Response", "%", 0, 100, 1, 50, "RR", "How strongly rotor speed is corrected.", (t, v, _) => { t.GovP *= v / 50; t.GovI *= 0.4 + v / 83; }, false),
            Num("g_start", "Slow Start", "s", 1, 30, 1, 9, "RS", "Time to bring the rotor up to speed.", (t, v, _) => t.SpoolSeconds = v, false),
            Num("g_poles", "Pole count", "", 1, 12, 1, 5, "RS", "Motor poles divided by two.", bank: false),
        }),
        new("Set-up", new[]
        {
            Pick("mount", "Installation direction", new[] { "Normal, label up", "Inverted, label down" }, 0, "RR", "How the unit sits. The wrong choice reverses gyros.", (t, v, _) => { if (v > 0.5) Mounting(t, 2); }, late: true),
            Pick("s1", "Servo direction, back", NorRev, 0, "SS", "Reversed on the radio during DIR set-up.", (_, _, _) => { }, approx: true),
            Pick("s2", "Servo direction, left", NorRev, 0, "SS", "Reversed on the radio during DIR set-up.", (_, _, _) => { }, approx: true),
            Pick("s3", "Servo direction, right", NorRev, 0, "SS", "Reversed on the radio during DIR set-up.", (_, _, _) => { }, approx: true),
            Dir("e_rev", "E.REV", "Which way the unit corrects on elevator.", t => t.GyroReversed[1] = !t.GyroReversed[1]),
            Dir("a_rev", "A.REV", "Which way the unit corrects on aileron.", t => t.GyroReversed[0] = !t.GyroReversed[0]),
            Dir("r_rev", "NOR / REV", "Which way the tail gyro corrects.", t => t.GyroReversed[2] = !t.GyroReversed[2]),
        }),
    })
    {
        Follows = "Follows the Align 3GX and its PC software, version 2.1. The real unit has no banks and no rescue.",
        Finish = (t, v, _) => Servos(t, Sign(v("s1")), Sign(v("s2")), Sign(v("s3"))),
        Unknown = new[] { "s1", "s2", "s3", "e_rev", "a_rev", "r_rev" },
        Setup = new FblStep[]
        {
            new("DIR", "The gyro is off in this step. Move the collective stick up. All three servos must lift together: the swash rises and stays level.", new[] { "s1", "s2", "s3" }, BenchCheck.Collective),
            new("E.LIM and A.LIM", "Push the cyclic stick. The swash must lean the way the stick goes.", new[] { "s1", "s2", "s3" }, BenchCheck.CyclicStick),
            new("E.REV and A.REV", "Tilt the helicopter by hand. The swash must lean against the tilt.", new[] { "e_rev", "a_rev" }, BenchCheck.CyclicGyro),
            new("Rudder servo and limits", "Push the rudder right. The tail rotor must push the nose right. Then set the travel.", new[] { "r_servo", "r_type", "r_lim" }, BenchCheck.RudderStick),
            new("Rudder NOR / REV", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "r_rev" }, BenchCheck.RudderGyro),
            new("Gain dials", "Start with the dials in the middle.", new[] { "d_ail", "d_ele", "r_gain" }),
        },
    };
}
