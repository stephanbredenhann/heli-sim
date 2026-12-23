using System; using System.Linq; using HeliSim.Physics;
namespace HeliSim.Fpv;

public readonly record struct QuadMotor(string Name, double Kv, double R, double MaxAmps, double Mass, double Inertia);
/// <summary>Diameter and pitch in inches.</summary>
public readonly record struct Prop(string Name, double D, double Pitch, int Blades);

/// <summary>What the pilot fitted and set up on one drone. Saved with the settings.</summary>
public sealed class QuadBuild
{
    public int Motor { get; set; } public int Prop { get; set; } public int Pack { get; set; } = 1; public int Age { get; set; }
    public int CameraTilt { get; set; } = 30; public int Lens { get; set; } = 120; public bool Wide { get; set; } = true;
    public int Vtx { get; set; } = 2; public int Antenna { get; set; } = 1; public int Goggles { get; set; } = 1; public bool Capacitor { get; set; } = true;
    public BfSetup Bf { get; set; } = new();
    public string Colour { get; set; } = "orange";

    public static readonly int[] Powers = { 25, 200, 600, 1000 };
    public static readonly string[] Antennas = { "Straight whip", "Circular (pagoda)" }, GoggleSets = { "One all-round antenna", "All-round and patch" }, Ages = { "Fresh", "A season old", "Tired" };
    public static readonly string[] Colours = { "orange", "red", "blue", "green", "pink", "purple", "white" };
}

/// <summary>One racing drone. SI units, body axes +X right, +Y up, -Z forward, origin at the centre of gravity.</summary>
public sealed class QuadConfig
{
    public string Id = "", Name = "", Description = ""; public double Frame /* motor to motor, m */, FrameMass; public QuadMotor[] Motors = Array.Empty<QuadMotor>(); public Prop[] Props = Array.Empty<Prop>(); public (int Cells, double Ah)[] Packs = Array.Empty<(int, double)>();
    public QuadMotor M1; public Prop P; public int Cells; public double Ah, PackR, Mass; public V3 Inertia, DragArea; public double Ax, Az /* motor arms */, Ct, Cq, J0, D; public V3 Camera = new(0, 0.03, -0.075);
    public double Full0; public double Weight => Mass * M.G; public QuadBuild B = new();

    public static QuadConfig[] All => new[]
    {
        new QuadConfig { Id = "quad250", Name = "Racer 250", Description = "The classic size: 250 mm frame with 5 or 6 inch props. Carries speed through corners and shrugs off wind.", Frame = 0.250, FrameMass = 0.262, Camera = new(0, 0.034, -0.088),
            Motors = new QuadMotor[] { new("2205, 2300 KV", 2300, 0.085, 32, 0.029, 2.6e-6), new("2207, 2550 KV", 2550, 0.060, 40, 0.032, 3.0e-6), new("2306, 1750 KV", 1750, 0.080, 36, 0.033, 3.5e-6) },
            Props = new Prop[] { new("5 x 4.5, three blades", 5, 4.5, 3), new("5 x 4, two blades", 5, 4, 2), new("5.1 x 5, three blades", 5.1, 5, 3), new("6 x 4, two blades", 6, 4, 2) }, Packs = new[] { (3, 1.8), (4, 1.5), (4, 1.8), (6, 1.1) } },
        new QuadConfig { Id = "quad180", Name = "Racer 180", Description = "Small and light: 180 mm frame with 4 inch props. Snappier, fits through smaller gaps, busier to fly.", Frame = 0.180, FrameMass = 0.166, Camera = new(0, 0.030, -0.066),
            Motors = new QuadMotor[] { new("2204, 2600 KV", 2600, 0.115, 22, 0.021, 2.0e-6), new("1806, 2300 KV", 2300, 0.160, 14, 0.018, 1.3e-6), new("2205, 3000 KV", 3000, 0.075, 28, 0.026, 2.6e-6) },
            Props = new Prop[] { new("4 x 4.5, three blades", 4, 4.5, 3), new("4 x 3, two blades", 4, 3, 2), new("4 x 4, four blades", 4, 4, 4) }, Packs = new[] { (3, 1.3), (4, 0.85), (4, 1.3), (6, 0.65) } },
    };
    public static QuadConfig Get(string id, QuadBuild? b = null) { var c = All.FirstOrDefault(q => q.Id == id) ?? All[0]; c.Fit(b ?? new()); return c; }

    void Fit(QuadBuild b)
    {
        B = b; M1 = Motors[Math.Clamp(b.Motor, 0, Motors.Length - 1)]; P = Props[Math.Clamp(b.Prop, 0, Props.Length - 1)]; (Cells, Ah) = Packs[Math.Clamp(b.Pack, 0, Packs.Length - 1)]; double age = new[] { 1, 1.4, 2.1 }[Math.Clamp(b.Age, 0, 2)];
        double pack = HeliBuild.PackMass(Cells, Ah) * 1.02; PackR = Cells * 0.0032 * Math.Sqrt(1.5 / Ah) * age; Ah *= new[] { 1, 0.92, 0.76 }[Math.Clamp(b.Age, 0, 2)];
        D = P.D * 0.0254; double ratio = P.Pitch / P.D, solid = P.Blades switch { 2 => 0.76, 3 => 1, _ => 1.17 };
        Ct = 0.185 * Math.Pow(ratio / 0.9, 0.6) * solid; Cq = 0.0205 * Math.Pow(ratio / 0.9, 1.25) * Math.Pow(solid, 1.12); J0 = 1.05 * ratio + 0.16;
        Mass = FrameMass + 4 * M1.Mass + pack + 4 * 0.0016 * P.Blades * Math.Pow(P.D / 5, 2.5); Ax = Frame * 0.5 * 0.707; Az = Ax;
        double arm = 4 * (M1.Mass + 0.006) * Ax * Ax, core = Mass - 4 * M1.Mass; Inertia = new(arm + core * 0.0016, arm * 2 + core * 0.0019, arm + core * 0.00058);
        Full0 = Full().Thrust; double s = Frame / 0.25; DragArea = new V3(0.0115, 0.0300, 0.0095) * (s * s);
    }
    public double PropInertia => M1.Inertia + 0.0016 * P.Blades * Math.Pow(P.D / 5, 2.5) * D * D * 0.075;
    /// <summary>Static thrust of one motor at full throttle on a fresh pack, N.</summary>
    public (double Thrust, double Amps, double Rpm) Full()
    {
        double kv = M.Rad(M1.Kv), v = Cells * 4.05, w = 100; for (int i = 0; i < 60; i++) { double q = Cq * M.Rho * w * w / 39.478 * Math.Pow(D, 5), I = Math.Min(M1.MaxAmps, q * kv); double vv = v - 4 * I * PackR; w += (Math.Min((vv - I * M1.R) * kv, Math.Sqrt(M1.MaxAmps / kv / (Cq * M.Rho / 39.478 * Math.Pow(D, 5)))) - w) * 0.3; }
        double n = w / (2 * Math.PI); return (Ct * M.Rho * n * n * Math.Pow(D, 4), Math.Min(M1.MaxAmps, Cq * M.Rho * n * n * Math.Pow(D, 5) * kv), M.Rpm(w));
    }
}
