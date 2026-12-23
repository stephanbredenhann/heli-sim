using System;
namespace HeliSim.Physics;

/// <summary>What the owner has fitted to one helicopter. Zero everywhere is the kit as sold. Saved with the settings.</summary>
public sealed class HeliBuild
{
    public int Pack { get; set; } = -1;     // index into Packs, -1 = the usual one
    public int Age { get; set; }            // 0 fresh, 1 used, 2 tired
    public int PackForward { get; set; }    // mm from the balance point
    public int Motor { get; set; } public int Blades { get; set; } public int Dampers { get; set; } public int Servos { get; set; }
    public string Paint { get; set; } = "factory"; public string Lights { get; set; } = "factory";

    public static readonly string[] Ages = { "Fresh", "A season old", "Tired" };
    public static readonly string[] Motors = { "Standard", "Mild", "Strong" };
    public static readonly string[] BladeSets = { "Carbon", "Light, for 3D", "Heavy, for autorotation", "Fibreglass" };
    public static readonly string[] DamperSets = { "Standard", "Soft", "Hard" };
    public static readonly string[] ServoSets = { "Standard", "Budget", "High speed" };

    public static (int Cells, double Ah)[] Packs(string id) => id switch
    {
        "trex250" => new[] { (3, 0.65), (3, 0.85), (3, 1.1), (4, 0.65) },
        "trex450" => new[] { (3, 1.8), (3, 2.2), (3, 2.6), (6, 1.1), (6, 1.3) },
        "trex500" => new[] { (6, 2.2), (6, 2.6), (6, 3.3), (6, 4.0) },
        "trex600" => new[] { (12, 2.6), (12, 3.3), (12, 4.0), (6, 5.0) },
        "trex700" => new[] { (12, 3.7), (12, 4.4), (12, 5.0), (12, 5.8) },
        "trex800" => new[] { (12, 4.4), (12, 5.0), (12, 5.8), (14, 5.0) },
        _ => new[] { (12, 5.0) }
    };
    public static int StockPack(HeliConfig c) { var p = Packs(c.Id); for (int i = 0; i < p.Length; i++) if (p[i].Cells == (int)c.CellCount && Math.Abs(p[i].Ah - c.CapacityAh) < 1e-6) return i; return 0; }
    public int PackIndex(HeliConfig stock) => Pack >= 0 && Pack < Packs(stock.Id).Length ? Pack : StockPack(stock);
    /// <summary>Typical flight pack with wrap and leads, kg. Small cells carry relatively more packaging.</summary>
    public static double PackMass(int cells, double ah) => cells * ah * (0.0215 + 0.006 / Math.Sqrt(ah));
    public bool Changed(HeliConfig stock) => PackIndex(stock) != StockPack(stock) || Age != 0 || PackForward != 0 || Motor != 0 || Blades != 0 || Dampers != 0 || Servos != 0 || Paint != "factory" || Lights != "factory";
    static double Pick(int i, params double[] v) => v[Math.Clamp(i, 0, v.Length - 1)];

    /// <summary>A new configuration with these parts fitted; stock is changed in place and returned.</summary>
    public HeliConfig Apply(HeliConfig c)
    {
        var (cells, ah) = Packs(c.Id)[PackIndex(c)]; double k = cells / c.CellCount, was = PackMass((int)c.CellCount, c.CapacityAh), now = PackMass(cells, ah), dm = now - was;
        // more cells go with a motor wound for them: same power, less current
        double rMotor = c.MotorR * 0.55 * k * k * Pick(Motor, 1, 1.25, 0.8), rPack = c.MotorR * 0.45 * k * k * (c.CapacityAh / ah) * (c.CellCount / cells) * Pick(Age, 1, 1.4, 2.2);
        c.MotorR = rMotor + rPack; c.BatteryR = rPack; c.Kv /= k; c.IdleCurrent /= k; c.MaxCurrent = c.MaxCurrent / k * Pick(Motor, 1, 0.75, 1.25); c.CellCount = cells; c.CapacityAh = ah * Pick(Age, 1, 0.92, 0.76);
        dm += c.Mass * Pick(Motor, 0, -0.012, 0.02);
        double zb = c.Body.Length > 0 ? c.Body[0].Z * 0.55 : -0.2 * c.R, yb = c.Cg.Y * 0.8, m = c.Mass + dm;
        c.Cg = new V3(c.Cg.X, (c.Cg.Y * c.Mass + yb * dm) / m, c.Cg.Z - now * PackForward * 0.001 / m);
        c.Inertia = new V3(c.Inertia.X + dm * zb * zb, c.Inertia.Y + dm * zb * zb, c.Inertia.Z * (1 + 0.5 * dm / c.Mass)); c.Mass = m;
        c.RotorInertia *= Pick(Blades, 1, 0.84, 1.3, 1.1); c.BladeCd0 *= Pick(Blades, 1, 0.97, 1.03, 1.3); c.BladeClMax *= Pick(Blades, 1, 1.03, 1, 0.93);
        c.HubStiffness *= Pick(Dampers, 1, 0.72, 1.3); c.ServoSpeed *= Pick(Servos, 1, 0.65, 1.4); c.TailServoSpeed *= Pick(Servos, 1, 0.65, 1.3);
        return c;
    }

    /// <summary>Fly a real hover for a moment and read the ammeter.</summary>
    /// <returns>hover current in A, minutes until 20 % is left, thrust to weight at full collective</returns>
    public static (double Amps, double Minutes, double Lift) Measure(HeliConfig c)
    {
        var h = new Heli(c, new FlatWorld()); h.PlaceInAir(new V3(0, 60, 0), 0, c.HeadSpeeds[1]); double I = c.R < 0.5 ? 0.36 : 0.24, sum = 0; int n = 0;
        for (int i = 0; i < 2600; i++)
        {
            double e = M.Clamp(60 - h.Origin.Y, -1.5, 1.5) * 0.8 - h.Vel.Y; I = M.Clamp(I + e * 0.0008, -0.9, 0.9);
            h.Step(new Controls { FlightMode = 1, SelfLevel = true, Collective = M.Clamp(I + e * 0.25, -1, 1) }); if (i >= 1600) { sum += h.Amps; n++; }
        }
        double amps = Math.Max(0.1, sum / n), lift = 0; for (int i = 0; i < 350; i++) { h.Step(new Controls { FlightMode = 1, SelfLevel = true, Collective = 1 }); lift = Math.Max(lift, h.Main.Thrust / (c.Mass * M.G)); }
        return (amps, 0.8 * c.CapacityAh / amps * 60, lift);
    }
}
