using System; using System.Linq; using Godot;
namespace HeliSim.Field;

/// <summary>One time of day. Sun position, strength and colour are measured from the HDR photo by blender/build_sky.py
/// (its SKY lines); the turn of the sky, exposure and haze are chosen by eye.</summary>
/// <param name="U">where the sun is in the panorama, 0..1</param>
/// <param name="Azimuth">where the sim puts the sun, degrees clockwise from the way the pilot faces</param>
/// <param name="Level">dims the whole panorama: night is stored at day brightness to keep its detail</param>
/// <param name="Disc">brightness of the sun's disc in the sky; 0 when clouds hide it</param>
public sealed record SkyInfo(string Id, string Name, float U, float Elevation, float Azimuth, float Sun, Color SunColor, float Disc, float Exposure, Color Haze, float HazeDensity, float SunScatter, float Contrast, float Level = 1)
{
    public const float Peak = 4f;
    public static readonly SkyInfo[] All =
    {
        new("midday",    "Midday",      0.5952f, 47.9f, 142, 2.5f, new(1f, 0.965f, 0.88f),   60, 1.05f, new(0.56f, 0.66f, 0.82f), 0.00040f, 0.05f, 1.32f),
        new("afternoon", "Afternoon",   0.6375f, 12.8f, -126, 4.6f, new(1f, 0.87f, 0.60f),    60, 0.92f, new(0.70f, 0.74f, 0.80f), 0.00050f, 0.18f, 1.30f),
        new("golden",    "Golden hour", 0.6383f, 7.3f,  72,  3.9f, new(1f, 0.76f, 0.42f),    50, 1.12f, new(0.80f, 0.72f, 0.62f), 0.00065f, 0.30f, 1.28f),
        new("sunset",    "Sunset",      0.6063f, 7.0f,  40,  0.9f, new(1f, 0.55f, 0.28f),    0,  1.35f, new(0.66f, 0.56f, 0.52f), 0.00060f, 0.25f, 1.25f),
        new("overcast",  "Overcast",    0.5857f, 48f,   142, 0.35f, new(0.95f, 0.97f, 1f),   0,  1.35f, new(0.50f, 0.54f, 0.60f), 0.00090f, 0.00f, 1.30f),
        new("night",     "Night",       0.7670f, 38f,   150, 0.40f, new(0.60f, 0.76f, 1f),    0,  1.15f, new(0.030f, 0.036f, 0.050f), 0.00045f, 0.00f, 1.25f, 0.085f), // moonlight; the panorama is turned to put the Milky Way ahead
    };
    public bool Night => Level < 0.5f;
    public static SkyInfo Get(string id) => All.FirstOrDefault(s => s.Id == id) ?? All[1];
    /// <summary>Radians to turn the panorama so that its sun lands at Azimuth.</summary>
    public float Yaw => (U - 0.5f) * Mathf.Tau - Mathf.DegToRad(Azimuth);
    /// <summary>Unit vector from the ground towards the sun.</summary>
    public Vector3 Direction { get { float az = Mathf.DegToRad(Azimuth), el = Mathf.DegToRad(Elevation); return new(MathF.Sin(az) * MathF.Cos(el), MathF.Sin(el), -MathF.Cos(az) * MathF.Cos(el)); } }
}
