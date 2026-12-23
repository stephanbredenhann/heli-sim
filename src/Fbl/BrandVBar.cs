using System; using HeliSim.Physics; using static HeliSim.Fbl.Kit;
namespace HeliSim.Fbl;

/// <summary>VBar NEO on VBar Control with the Pro Parameter app. The maker publishes sensible values and some defaults, rarely hard limits.</summary>
static class BrandVBar
{
    static double MainGain(HeliConfig c) => c.R < 0.5 ? 65 : 90; static double TailGain(HeliConfig c) => c.R < 0.5 ? 60 : 90; static double Size(HeliConfig c) => c.R < 0.5 ? 40 : 50;
    public static FblBrand Make() => new("vbar", "VBar NEO", new FblPage[]
    {
        new("Main Rotor", new[]
        {
            Num("m_expo", "Exponential", "", 0, 100, 1, 20, "SM", "Softens the cyclic stick around the centre.", (t, v, _) => t.Expo[0] = t.Expo[1] = v / 100),
            Num("m_style", "Style", "", 0, 150, 1, 85, "SM", "High is precise, like a simulator. Low is livelier, like a flybar.", (t, v, _) => { t.IDecay += Math.Max(0, 85 - v) * 0.015; Cyc(t.I, M.Clamp(v / 85, 0.3, 1.5)); }, approx: true),
            Num("m_agility", "Agility", "", 20, 200, 1, 90, "SM", "Roll and flip speed at full stick. 60 suits scale flying, 110 hard 3D.", (t, v, _) => { Rate(t, 0, 3 * v); Rate(t, 1, 3 * v); }),
            Num("m_gain", "Gain", "", 20, 200, 1, 90, "SM", "Cyclic gyro gain. Too high shakes after stick inputs. The starting value depends on the helicopter's size.", (t, v, c) => { double k = G(v, MainGain(c)); Cyc(t.P, k); Cyc(t.I, k); }, start: (c, _) => MainGain(c)),
            Pick("autotrim", "Autotrim", OffOn, 0, "MR", "Learns the trim in a steady hover. The sim's helicopters need no trim."),
        }),
        new("Tail Rotor", new[]
        {
            Num("t_expo", "Exponential", "", 0, 100, 1, 50, "SM", "Softens the rudder stick. 50 feels like an ordinary tail gyro.", (t, v, _) => t.Expo[2] = v / 100 * 0.6),
            Num("t_rate", "Rate", "", 20, 200, 1, 110, "SM", "Pirouette speed. 100 is about one turn a second.", (t, v, _) => Rate(t, 2, 3.6 * v)),
            Num("t_gain", "Gain", "", 20, 200, 1, 90, "SM", "Tail gyro gain. Too high wags in fast flight. The starting value depends on the helicopter's size.", (t, v, c) => { double k = G(v, TailGain(c)); t.TailP *= k; t.TailI *= k; }, start: (c, _) => TailGain(c)),
        }),
        new("Governor", new[]
        {
            Num("g_rpm", "Headspeed", "rpm", 500, 5000, 10, 1900, "SS", "Rotor speed for this bank.", (t, v, c) => Array.Fill(t.HeadSpeeds, M.Clamp(v, 0.4 * c.HeadSpeeds[0], 1.25 * c.HeadSpeeds[2])), start: (c, b) => c.HeadSpeeds[b]),
            Num("g_gain", "Governor Gain", "", 0, 150, 1, 30, "SM", "How strongly rotor speed is corrected. Too high makes it pump.", (t, v, _) => t.GovP *= G(v, 30)),
        }),
        new("Rescue", new[]
        {
            Pick("r_mode", "Mode", new[] { "Off", "Rescue", "Rescue and hover" }, 1, "SS", "What the rescue switch does.", (t, v, _) => { if (v < 0.5) t.RescueCollectiveDeg = 0; }, true, true, late: true),
            Num("r_coll", "Collective after Rescue", "", 0, 100, 1, 60, "SS", "How hard it climbs once upright.", (t, v, c) => t.RescueCollectiveDeg = Pct(c, v / 100)),
        }),
        new("Pro: Mainrotor", new[]
        {
            Num("e_elev", "Elev. Prec.", "", 0, 100, 1, 0, "SM", "Holds the nose level in climbs. Raise it if the nose goes up in a vertical climb.", (t, v, _) => t.CollectiveToPitch += v / 50),
            Num("e_paddle", "Paddlesim.", "", 0, 100, 1, 0, "SM", "Feel of a flybar. 20 to 40 is usual, 0 is off.", (t, v, _) => { t.Boost[0] += v / 80; t.Boost[1] += v / 80; t.IDecay += v * 0.01; }, approx: true),
            Num("e_size", "Heli size", "", 20, 100, 1, 50, "SM", "Matches the loop to the helicopter: 40 for a 450, 50 for a 700.", (t, v, c) => { double k = Math.Sqrt(v / Size(c)); Cyc(t.P, k); }, false, true, (c, _) => Size(c)),
            Num("e_int", "Integral", "", 0, 150, 1, 70, "SM", "Attitude hold of the cyclic.", (t, v, _) => Cyc(t.I, G(v, 70))),
            Num("e_pump", "Pitch Pump", "", 0, 100, 1, 0, "SM", "Extra collective while the stick moves quickly."),
            Num("e_ring", "Cyclic Ring", "", 30, 120, 1, 85, "SM", "Limits combined aileron and elevator.", (t, v, _) => t.CyclicRing *= Math.Min(1, v / 85), false),
            Pick("e_opt", "Optimizer", OffOn, 0, "MS", "Learns the turning rates in flight."),
            Num("e_bal", "Collective Balance", "", 0, 50, 1, 35, "RM", "Works against ballooning in fast flight."),
        }),
        new("Pro: Tailrotor", new[]
        {
            Num("x_acc", "Acceleration", "", 10, 100, 1, 55, "SM", "How hard turns start and stop. Large or scale helicopters use 25 to 40.", (t, v, _) => t.Response[2] *= v / 55),
            Num("x_p", "P Gain", "", 0, 200, 1, 80, "SM", "Direct part of the tail loop.", (t, v, _) => t.TailP *= G(v, 80)),
            Num("x_i", "I Gain", "", 0, 200, 1, 90, "SM", "Heading hold.", (t, v, _) => t.TailI *= G(v, 90)),
            Num("x_ilim", "I Limit", "", 0, 120, 1, 0, "SM", "Limits heading hold; 0 is no limit."),
            Num("x_idis", "I Discharge", "", 0, 100, 1, 0, "SM", "Lets the heading fade, for scale helicopters. Above 5 the tail acts like a plain gyro.", (t, v, _) => { if (v > 5) t.HeadingHold = false; }, approx: true),
            Num("x_sa", "Stop Gain A", "", 0, 100, 1, 20, "SM", "Stops from turns to the right.", (t, v, _) => t.StopCw *= 0.6 + 0.02 * v),
            Num("x_sb", "Stop Gain B", "", 0, 100, 1, 20, "SM", "Stops from turns to the left.", (t, v, _) => t.StopCcw *= 0.6 + 0.02 * v),
            Num("x_d", "D Gain", "", 0, 100, 1, 0, "SM", "Extra bite and damping.", (t, v, _) => t.TailD += v / 40),
            Num("x_tc", "Torque Compensation Collective", "", 0, 150, 1, 25, "SM", "Tail pitch added with collective. Raise it if the tail gives way in climbs.", (t, v, _) => t.TailCollectiveFF *= G(v, 25, 2.5)),
            Num("x_ty", "Torque Compensation Cyclic", "", 0, 100, 1, 8, "SM", "Tail pitch added with cyclic.", (t, v, _) => t.TailCyclicFF += v / 40),
            Num("x_oa", "Optimizer Side A", "", 0, 100, 1, 30, "SM", "Learned tail throw for one direction."),
            Num("x_ob", "Optimizer Side B", "", 0, 100, 1, 30, "SM", "Learned tail throw for the other direction."),
        }),
        new("Pro: Governor", new[]
        {
            Pick("v_mode", "Governor Mode", new[] { "External Governor", "VStabi e-Governor" }, 1, "MS", "Who holds the rotor speed: the speed controller, or the unit. With External the sim's speed controller only passes the throttle through.", (t, v, _) => t.Governor = v > 0.5),
            Num("v_col", "Collective Add", "", 0, 100, 1, 30, "SS", "Throttle added with collective.", (t, v, _) => t.GovF += v / 100),
            Num("v_cyc", "Cyclic Add", "", 0, 100, 1, 10, "SM", "Throttle added with cyclic. About a third of Collective Add.", (t, v, _) => t.GovF += v / 400, approx: true),
            Num("v_dyn", "Collective Dynamic", "", 0, 80, 1, 0, "MS", "Throttle added while the collective moves quickly."),
            Num("v_base", "Basic Throttle", "", 0, 100, 1, 50, "SS", "Height of the inner throttle curve."),
            Num("v_int", "Integral", "", 0, 100, 1, 30, "SS", "Corrects for the battery running down.", (t, v, _) => t.GovI *= G(v, 30)),
            Num("v_run", "Runup Limit", "", 1, 10, 1, 3, "SM", "Higher spools up faster.", (t, v, _) => { t.SpoolSeconds = 27 / v; t.BailoutSeconds = 4.8 / v; }, false),
        }),
        new("Setup", new[]
        {
            Pick("s_orient", "Sensor orientation", new[] { "As fitted", "Turned round", "Upside down", "Upside down, turned round" }, 0, "SS", "How the unit sits in the helicopter. The wrong choice reverses gyros.", (t, v, _) => Mounting(t, (int)v), late: true),
            Pick("s_swash", "Swashplate type", new[] { "120°", "135°", "140°", "H4 90°", "H1" }, 0, "RS", "Servo layout. Both helicopters have a 120° swashplate."),
            Pick("s_rotor", "Rotor direction", new[] { "Clockwise", "Counter clockwise" }, 0, "MS", "Seen from above. These helicopters turn clockwise.", (t, v, _) => { if (v > 0.5) RotorTurnsOtherWay(t); }, late: true),
            Dir("s_coll", "Collective Direction", "Leading or trailing edge control of the blades.", Collective),
            Pick("s_s1", "Servo Directions: back", NorRev, 0, "MS", "Back swash servo.", (_, _, _) => { }, approx: true),
            Pick("s_s2", "Servo Directions: left", NorRev, 0, "MS", "Left swash servo.", (_, _, _) => { }, approx: true),
            Pick("s_s3", "Servo Directions: right", NorRev, 0, "MS", "Right swash servo.", (_, _, _) => { }, approx: true),
            Num("s_cmax", "Collective Endpoint +", "", 20, 120, 1, 100, "SS", "Most positive collective. 100 is this helicopter's maximum.", (t, v, _) => t.CollectiveMax *= Math.Min(1, v / 100), false),
            Num("s_cmin", "Collective Endpoint -", "", 20, 120, 1, 100, "SS", "Most negative collective. 100 is this helicopter's maximum.", (t, v, _) => t.CollectiveMin *= Math.Min(1, v / 100), false),
            Num("s_cyc", "Cyclic Setup", "", 40, 150, 1, 95, "SS", "Set for 8° of cyclic pitch. It tells the loop how much the swash does.", (t, v, _) => { Cyc(t.P, v / 95); Cyc(t.F, v / 95); }, false),
            Dir("s_tail", "Tail servo direction", "Turns the tail servo round, both stick and gyro correction.", t => Output(t, 2)),
            Num("s_tl", "Tail limit left", "", 40, 120, 1, 100, "SM", "Tail travel to the left.", (t, v, _) => t.TailLimitCcw *= Math.Min(1, v / 100), false),
            Num("s_tr", "Tail limit right", "", 40, 120, 1, 100, "SM", "Tail travel to the right.", (t, v, _) => t.TailLimitCw *= Math.Min(1, v / 100), false),
        }),
    })
    {
        Follows = "Follows VBar NEO as set up on VBar Control, with the Pro Parameter app.",
        Finish = (t, v, _) => Servos(t, Sign(v("s_s1")), Sign(v("s_s2")), Sign(v("s_s3"))),
        Unknown = new[] { "s_s1", "s_s2", "s_s3", "s_tail", "s_orient" },
        Setup = new FblStep[]
        {
            new("Sensor and rotor", "Tell the unit how it sits, which swashplate it drives and which way the rotor turns. Seen from above, this rotor turns clockwise.", new[] { "s_orient", "s_swash", "s_rotor" }),
            new("Swash servo directions", "Move the collective stick up. All three servos must lift together: the swash rises and stays level.", new[] { "s_s1", "s_s2", "s_s3" }, BenchCheck.Collective),
            new("Collective", "Set the collective end points.", new[] { "s_coll", "s_cmax", "s_cmin" }, BenchCheck.Collective),
            new("Cyclic", "Push the cyclic stick. The swash must lean the way the stick goes. Then calibrate for 8°.", new[] { "s_s1", "s_s2", "s_s3", "s_cyc" }, BenchCheck.CyclicStick),
            new("Tail", "Push the rudder right. The tail rotor must push the nose right.", new[] { "s_tail", "s_tl", "s_tr" }, BenchCheck.RudderStick),
            new("Governor", "Choose who holds the rotor speed.", new[] { "v_mode", "g_rpm", "v_run" }),
            new("Before the first flight", "Tilt the helicopter by hand. The swash must lean against the tilt. If it follows, the sensor orientation is wrong.", new[] { "s_orient" }, BenchCheck.CyclicGyro),
            new("Before the first flight: tail", "Turn the nose right by hand. The tail must push it back to the left.", new[] { "s_orient", "s_tail" }, BenchCheck.RudderGyro),
        },
    };
}
