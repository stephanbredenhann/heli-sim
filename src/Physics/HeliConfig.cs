namespace HeliSim.Physics;

/// <summary>Physical description of one helicopter. SI units, body axes +X right, +Y up, -Z forward.
/// Positions are relative to the mast axis at skid-bottom height (same origin as the 3D model).
/// Dimensions are from published specs; inertias, damper stiffness and blade masses are estimates.</summary>
public sealed class HeliConfig
{
    public string Id = "", Name = "", Description = "";
    public double Mass; public V3 Inertia; public V3 Cg;
    // main rotor
    public V3 Hub; public double R, RootCut, Chord, RotorInertia, HubStiffness, BladeCd0, BladeClMax;
    public double MaxCollective = 12.5 * M.Deg, MaxCyclic = 11 * M.Deg;
    // tail rotor
    public V3 TailHub; public double TailR, TailRoot, TailChord, TailGear; public double TailClMax = 1.3;
    // drive
    public double Gear, Kv, MotorR, MaxCurrent, IdleCurrent, CellCount, CapacityAh;
    public double BatteryR; // part of MotorR that is the pack and its leads; 0 = 45 %
    public double[] HeadSpeeds = { 0, 0, 0 };
    // airframe drag: flat plate areas (m2) seen along X, Y, Z, acting at Cp; vertical fin
    public V3 DragArea; public V3 Cp; public double FinArea; public V3 FinPos;
    // controller
    public double CyclicRate, YawRate, CyclicP, CyclicI, PitchGain = 1 /* pitch P relative to roll: the boom makes pitch slower to answer */, YawP, YawI;
    public double Response = 40, YawResponse = 22, YawAccel = 130, YawFF = 0.02, YawAccFF = 0.0012;
    public double ServoSpeed = 6 /*rad/s of blade pitch*/, TailServoSpeed = 16;
    public int CyclicDelay = 5, TailDelay = 4; // ms from gyro sample to servo movement: filtering, frame period, electronics
    public double TailPitchMax = 0.62, TailPitchMin = 0.42; // mechanical travel, rad, nose right / nose left
    // contacts
    public V3[] Skids = System.Array.Empty<V3>(); public V3[] Body = System.Array.Empty<V3>();
    public double ContactK, ContactC; public double CrashSpeed;

    public static HeliConfig Trex700() => new()
    {
        Id = "trex700", Name = "T-Rex 700", Description = "Large, smooth and stable. 12S, 1.58 m rotor. Best in wind and for autorotations.",
        Mass = 4.9, Inertia = new(0.25, 0.26, 0.046), Cg = new(0, 0.165, -0.005),
        MaxCollective = 12 * M.Deg, Hub = new(0, 0.335, 0), R = 0.791, RootCut = 0.12, Chord = 0.060, RotorInertia = 0.092, HubStiffness = 140, BladeCd0 = 0.0095, BladeClMax = 1.15,
        TailHub = new(0.042, 0.160, 0.941), TailR = 0.1405, TailRoot = 0.036, TailChord = 0.029, TailGear = 4.33,
        Gear = 9.6, Kv = 530, MotorR = 0.028, MaxCurrent = 125, IdleCurrent = 2.5, CellCount = 12, CapacityAh = 5,
        HeadSpeeds = new[] { 1650.0, 1900, 2100 },
        DragArea = new(0.075, 0.060, 0.030), Cp = new(0, 0.17, 0.06), FinArea = 0.010, FinPos = new(0, 0.18, 0.93),
        CyclicRate = 270, YawRate = 420, CyclicP = 0.036, CyclicI = 0.45, PitchGain = 4.5, YawP = 0.22, YawI = 1.2, TailDelay = 6, Response = 24, YawResponse = 14, YawAccel = 42, YawFF = 0.0105, YawAccFF = 0.004,
        Skids = new V3[] { new(-0.104, 0, -0.138), new(0.104, 0, -0.138), new(-0.104, 0, 0.150), new(0.104, 0, 0.150) },
        Body = new V3[] { new(0, 0.128, -0.33), new(-0.015, 0.05, 0.97), new(-0.015, 0.296, 0.99), new(-0.07, 0.17, -0.05), new(0.07, 0.17, -0.05), new(0, 0.36, 0) },
        ContactK = 4200, ContactC = 75, CrashSpeed = 3.2,
    };

    public static HeliConfig Trex450() => new()
    {
        Id = "trex450", Name = "T-Rex 450", Description = "Small and twitchy. 3S, 0.71 m rotor. Cheap to crash in real life, harder to hover.",
        Mass = 0.82, Inertia = new(0.0076, 0.0078, 0.00150), Cg = new(0, 0.092, -0.002),
        Hub = new(0, 0.190, 0), R = 0.355, RootCut = 0.045, Chord = 0.032, RotorInertia = 0.00285, HubStiffness = 5.0, BladeCd0 = 0.0135, BladeClMax = 1.0,
        TailHub = new(0.019, 0.096, 0.440), TailR = 0.079, TailRoot = 0.018, TailChord = 0.017, TailGear = 4.24,
        Gear = 11.54, Kv = 3500, MotorR = 0.026, MaxCurrent = 48, IdleCurrent = 1.4, CellCount = 3, CapacityAh = 2.2,
        HeadSpeeds = new[] { 2450.0, 2800, 3100 },
        DragArea = new(0.018, 0.014, 0.0110), Cp = new(0, 0.095, 0.03), FinArea = 0.0024, FinPos = new(0, 0.10, 0.43),
        CyclicRate = 300, YawRate = 480, CyclicP = 0.036, CyclicI = 0.35, PitchGain = 4.5, YawP = 0.13, YawI = 1.3, Response = 28, YawResponse = 18, YawAccel = 110, YawFF = 0.006, YawAccFF = 0.0014,
        Skids = new V3[] { new(-0.054, 0, -0.075), new(0.054, 0, -0.075), new(-0.054, 0, 0.082), new(0.054, 0, 0.082) },
        Body = new V3[] { new(0, 0.078, -0.175), new(-0.007, 0.033, 0.451), new(-0.007, 0.16, 0.455), new(-0.035, 0.09, -0.02), new(0.035, 0.09, -0.02), new(0, 0.205, 0) },
        ContactK = 800, ContactC = 24, CrashSpeed = 2.8, // near critical damping for four skid contacts (sqrt(K * mass))
    };

    public static HeliConfig Trex250() => new()
    {
        Id = "trex250", Name = "T-Rex 250", Description = "Tiny and nervous. 3S, 0.46 m rotor at over 4000 rpm. Blows about in wind and needs quick thumbs.",
        Mass = 0.34, Inertia = new(0.00136, 0.00139, 0.000272), Cg = new(0, 0.067, -0.0015),
        MaxCollective = 12.5 * M.Deg, Hub = new(0, 0.138, 0), R = 0.23, RootCut = 0.03, Chord = 0.0215, RotorInertia = 0.00036, HubStiffness = 0.821, BladeCd0 = 0.0155, BladeClMax = 0.92,
        TailHub = new(0.0135, 0.066, 0.2985), TailR = 0.054, TailRoot = 0.012, TailChord = 0.0125, TailGear = 4.28,
        Gear = 8, Kv = 3600, MotorR = 0.105, MaxCurrent = 20, IdleCurrent = 0.8, CellCount = 3, CapacityAh = 0.85,
        HeadSpeeds = new[] { 3600.0, 4100, 4600 },
        DragArea = new(0.00821, 0.00639, 0.00502), Cp = new(0, 0.0686, 0.02), FinArea = 0.0011, FinPos = new(0, 0.0741, 0.2949),
        CyclicRate = 320, YawRate = 520, CyclicP = 0.033, CyclicI = 0.42, PitchGain = 4.5, YawP = 0.085, YawI = 1.3, TailDelay = 4, Response = 30, YawResponse = 20, YawAccel = 150, YawFF = 0.0045, YawAccFF = 0.0009,
        Skids = new V3[] { new(-0.036, 0, -0.0505), new(0.036, 0, -0.0505), new(-0.036, 0, 0.055), new(0.036, 0, 0.055) },
        Body = new V3[] { new(0, 0.0527, -0.108), new(-0.0049, 0.021, 0.3167), new(-0.0049, 0.122, 0.3232), new(-0.023, 0.07, -0.016), new(0.023, 0.07, -0.016), new(0, 0.146, 0) },
        ContactK = 340, ContactC = 10.5, CrashSpeed = 2.6,
    };

    public static HeliConfig Trex500() => new()
    {
        Id = "trex500", Name = "T-Rex 500", Description = "The all-rounder. 6S, 1.05 m rotor. Quick like the small ones, steadier in wind.",
        Mass = 1.98, Inertia = new(0.0454, 0.0471, 0.00848), Cg = new(0, 0.131, -0.0032),
        MaxCollective = 12 * M.Deg, Hub = new(0, 0.251, 0), R = 0.527, RootCut = 0.08, Chord = 0.0462, RotorInertia = 0.0158, HubStiffness = 25.8, BladeCd0 = 0.0115, BladeClMax = 1.08,
        TailHub = new(0.0297, 0.1271, 0.6655), TailR = 0.1095, TailRoot = 0.028, TailChord = 0.023, TailGear = 3.81,
        Gear = 11.17, Kv = 1600, MotorR = 0.018, MaxCurrent = 90, IdleCurrent = 1.8, CellCount = 6, CapacityAh = 3.3,
        HeadSpeeds = new[] { 2250.0, 2600, 2850 },
        DragArea = new(0.0376, 0.0301, 0.0151), Cp = new(0, 0.135, 0.043), FinArea = 0.005, FinPos = new(0, 0.141, 0.6577),
        CyclicRate = 290, YawRate = 460, CyclicP = 0.036, CyclicI = 0.42, PitchGain = 4.5, YawP = 0.17, YawI = 1.25, TailDelay = 5, Response = 26, YawResponse = 16, YawAccel = 72, YawFF = 0.008, YawAccFF = 0.0024,
        Skids = new V3[] { new(-0.0755, 0, -0.0976), new(0.0755, 0, -0.0976), new(-0.0755, 0, 0.106), new(0.0755, 0, 0.106) },
        Body = new V3[] { new(0, 0.1046, -0.234), new(-0.011, 0.049, 0.6871), new(-0.011, 0.223, 0.7013), new(-0.05, 0.134, -0.035), new(0.05, 0.134, -0.035), new(0, 0.269, 0) },
        ContactK = 1850, ContactC = 43, CrashSpeed = 3.0,
    };

    public static HeliConfig Trex600() => new()
    {
        Id = "trex600", Name = "T-Rex 600", Description = "A big helicopter that still likes to play. 12S, 1.35 m rotor. Strong climb and crisp tail.",
        Mass = 3.9, Inertia = new(0.151, 0.156, 0.028), Cg = new(0, 0.1545, -0.004),
        MaxCollective = 12 * M.Deg, Hub = new(0, 0.3055, 0), R = 0.6735, RootCut = 0.102, Chord = 0.055, RotorInertia = 0.0439, HubStiffness = 71.7, BladeCd0 = 0.0102, BladeClMax = 1.12,
        TailHub = new(0.0373, 0.1501, 0.836), TailR = 0.13, TailRoot = 0.035, TailChord = 0.028, TailGear = 3.85,
        Gear = 8.615, Kv = 510, MotorR = 0.032, MaxCurrent = 100, IdleCurrent = 2.2, CellCount = 12, CapacityAh = 3.3,
        HeadSpeeds = new[] { 1850.0, 2150, 2350 },
        DragArea = new(0.0593, 0.0475, 0.0237), Cp = new(0, 0.159, 0.053), FinArea = 0.0079, FinPos = new(0, 0.168, 0.8262),
        CyclicRate = 280, YawRate = 440, CyclicP = 0.036, CyclicI = 0.42, PitchGain = 4.5, YawP = 0.2, YawI = 1.2, TailDelay = 6, Response = 25, YawResponse = 15, YawAccel = 54, YawFF = 0.0093, YawAccFF = 0.0032,
        Skids = new V3[] { new(-0.105, 0, -0.1225), new(0.105, 0, -0.1225), new(-0.105, 0, 0.133), new(0.105, 0, 0.133) },
        Body = new V3[] { new(0, 0.122, -0.293), new(-0.013, 0.052, 0.8627), new(-0.013, 0.271, 0.8805), new(-0.062, 0.159, -0.044), new(0.062, 0.159, -0.044), new(0, 0.328, 0) },
        ContactK = 3450, ContactC = 62, CrashSpeed = 3.1,
    };

    public static HeliConfig Trex800() => new()
    {
        Id = "trex800", Name = "T-Rex 800", Description = "The big one. 12S, 1.74 m rotor. Slow, powerful and glassy smooth, with hardly any wind drift.",
        Mass = 5.3, Inertia = new(0.351, 0.365, 0.0635), Cg = new(0, 0.186, -0.0051),
        MaxCollective = 11.5 * M.Deg, Hub = new(0, 0.3775, 0), R = 0.87, RootCut = 0.131, Chord = 0.064, RotorInertia = 0.132, HubStiffness = 185, BladeCd0 = 0.0092, BladeClMax = 1.17,
        TailHub = new(0.0473, 0.1803, 1.0605), TailR = 0.1505, TailRoot = 0.0355, TailChord = 0.031, TailGear = 4.73,
        Gear = 9.333, Kv = 490, MotorR = 0.02, MaxCurrent = 160, IdleCurrent = 2.8, CellCount = 12, CapacityAh = 5,
        HeadSpeeds = new[] { 1450.0, 1700, 1900 },
        DragArea = new(0.0956, 0.0764, 0.0382), Cp = new(0, 0.192, 0.068), FinArea = 0.013, FinPos = new(0, 0.203, 1.048),
        CyclicRate = 250, YawRate = 390, CyclicP = 0.036, CyclicI = 0.42, PitchGain = 4.5, YawP = 0.21, YawI = 1.15, TailDelay = 6, Response = 22, YawResponse = 13, YawAccel = 34, YawFF = 0.012, YawAccFF = 0.004,
        Skids = new V3[] { new(-0.102, 0, -0.1555), new(0.102, 0, -0.1555), new(-0.102, 0, 0.169), new(0.102, 0, 0.169) },
        Body = new V3[] { new(0, 0.144, -0.372), new(-0.017, 0.056, 1.095), new(-0.017, 0.334, 1.117), new(-0.079, 0.192, -0.056), new(0.079, 0.192, -0.056), new(0, 0.406, 0) },
        ContactK = 4600, ContactC = 82, CrashSpeed = 3.3,
    };

    public static HeliConfig[] All => new[] { Trex250(), Trex450(), Trex500(), Trex600(), Trex700(), Trex800() };
}
