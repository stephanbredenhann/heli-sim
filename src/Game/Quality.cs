namespace HeliSim;

public enum Tier { Potato, Low, Medium, High, Ultra }

/// <summary>Everything a quality tier controls. Potato runs on the OpenGL (Compatibility)
/// renderer; every other tier runs on Forward+ and must also survive being run on
/// Compatibility if Vulkan is missing.</summary>
public sealed record Quality(
    Tier Tier,
    bool Compatibility,        // needs the OpenGL renderer (switching restarts the sim)
    float MinRenderScale,      // dynamic resolution never goes below this
    float MaxRenderScale,
    int Msaa,                  // 0, 2, 4, 8
    bool Taa,
    int ShadowSize,            // directional shadow atlas, 0 = no shadows (blob only)
    float ShadowDistance,
    int ShadowSplits,          // 1, 2, 4
    bool Ssao, bool Ssil, bool Sdfgi, bool Glow, bool VolumetricFog,
    float GrassDistance,       // metres, 0 = no 3D grass
    float GrassDensity,        // 0..1
    float TreeMeshDistance,    // beyond this, trees are billboards
    float TreeDensity,         // 0..1
    float LodBias)
{
    public static readonly Quality[] All =
    {
        new(Tier.Potato, true,  0.50f, 1f, 0, false, 0,    0,   1, false, false, false, false, false, 0,   0f,    0,   0.35f, 0.4f),
        new(Tier.Low,    false, 0.55f, 1f, 0, false, 1024, 50,  1, false, false, false, false, false, 14,  0.25f, 40,  0.5f,  0.6f),
        new(Tier.Medium, false, 0.65f, 1f, 2, false, 2048, 90,  2, true,  false, false, true,  false, 28,  0.5f,  90,  0.75f, 1.0f),
        new(Tier.High,   false, 0.75f, 1f, 4, false, 4096, 150, 4, true,  true,  false, true,  false, 50,  0.8f,  180, 1f,    1.5f),
        new(Tier.Ultra,  false, 0.85f, 1f, 8, false,  8192, 250, 4, true,  true,  true,  true,  true,  90,  1f,    400, 1f,    3.0f),
    };
    public static Quality Get(Tier t) => All[(int)t];
}
