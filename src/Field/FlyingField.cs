using System;
using System.Collections.Generic;
using Godot;
using HeliSim.Field;
using HeliSim.Physics;

namespace HeliSim;

/// <summary>The club field: terrain, sky, light, vegetation and props. Height() and Obstacles work as
/// soon as the object exists; Build() makes the visuals and may be called again when quality changes.
/// Obstacles and terrain are the same at every quality.</summary>
public partial class FlyingField : Node3D, IWorld
{
    public Vector3 PilotPosition => new(0, 1.7f, 9);
    public Vector3 HeliStart => Vector3.Zero;
    public double Height(double x, double z) => Terrain.Shared.Height(x, z);
    public Obstacle[] Obstacles => _obstacles;
    /// <summary>Unit vector from the ground towards the sun.</summary>
    public Vector3 SunDirection { get; private set; } = new Vector3(0.55f, 0.95f, 0.83f).Normalized();
    public DirectionalLight3D Sun { get; private set; } = null!;
    public WorldEnvironment Env { get; private set; } = null!;

    const string A = "res://assets/field/";
    const float ShadeHalf = 260, NearTrees = 250;
    static readonly Vector3 SockPos = new(18, 0, -13);
    static readonly Vector3 ShelterPos = new(9, 0, 25);

    readonly Obstacle[] _obstacles;
    readonly List<Tree> _trees = new();       // near ones first, then far woods
    readonly List<ShaderMaterial> _windy = new();
    int _nearCount;
    Vector3 _wind = new(2, 0, 0.6f);
    Node3D? _static, _dynamic, _sock;
    readonly List<MeshInstance3D> _groundChunks = new();
    ShaderMaterial? _sockMat;
    ImageTexture? _shade;
    public bool Night => _sky.Night;
    readonly List<ShaderMaterial> _grass = new(); Vector4 _wash = new(0, 0, 1, 0); static readonly StringName PWash = "wash";
    /// <summary>Rotor wash on the grass: where the helicopter is, how fast the rotor pushes air down and how high it hangs.</summary>
    public void SetWash(Vector3 at, float radius, float downSpeed)
    {
        if (_grass.Count == 0) return; float h = at.Y - (float)Terrain.Shared.Height(at.X, at.Z), s = Mathf.Clamp(downSpeed / 6f, 0, 1.2f) * Mathf.Exp(-Mathf.Max(0, h - radius) / (3f * radius));
        var w = s < 0.02f ? new Vector4(0, 0, 1, 0) : new Vector4(at.X, at.Z, radius * 1.1f, s); if (w == _wash) return; _wash = w; foreach (var m in _grass) m.SetShaderParameter(PWash, w);
    }
    SkyInfo _sky = SkyInfo.Get("afternoon");

    readonly record struct Tree(int Type, Vector3 Pos, float Scale, float Yaw, float Hue);
    // name, model height, crown radius, trunk radius (metres at scale 1); order = impostor atlas row
    static readonly (string Name, float Height, float Crown, float Trunk, float Card)[] Kinds = TreeKinds.All;

    public FlyingField()
    {
        PlaceNearTrees();
        _nearCount = _trees.Count;
        var o = new List<Obstacle>();
        foreach (var t in _trees)
            o.Add(new(t.Pos.X, t.Pos.Z, Kinds[t.Type].Trunk * t.Scale, t.Pos.Y + Kinds[t.Type].Height * t.Scale * 0.9));
        o.Add(new(SockPos.X, SockPos.Z, 0.05, 4.3));
        for (int i = -1; i <= 1; i++) o.Add(new(ShelterPos.X + i * 2.2, ShelterPos.Z, 1.7, 3.0));
        foreach (float x in FencePosts()) o.Add(new(x, FenceZ, 0.05, 0.95));
        o.Add(new(BarnPos.X, BarnPos.Z, 7, Height(BarnPos.X, BarnPos.Z) + 7));
        foreach (var b in Bales) o.Add(new(b.X, b.Y, 0.75, Height(b.X, b.Y) + 1.3));
        _obstacles = o.ToArray();
    }

    // ---- public API ----------------------------------------------------------------------------

    public void Build(Quality q)
    {
        bool lite = q.Tier == Tier.Potato;
        if (_static == null)
        {
            PlaceFarTrees();
            _shade = BakeShade();
            _static = new Node3D { Name = "Static" }; AddChild(_static);
            BuildGround(_static); BuildProps(_static); BuildSock(_static);
            Sun = new DirectionalLight3D { Name = "Sun" }; AddChild(Sun);
            Env = new WorldEnvironment { Name = "Env" }; AddChild(Env);
        }
        _dynamic?.QueueFree(); _windy.Clear(); _grass.Clear(); _wash = new(0, 0, 1, 0);
        _dynamic = new Node3D { Name = "Vegetation" }; AddChild(_dynamic);
        var ground = GroundMaterial(q, lite);
        foreach (var c in _groundChunks) c.MaterialOverride = ground;
        BuildLight(q, lite);
        BuildTrees(_dynamic, q, lite);
        if (q.GrassDistance > 0) BuildGrass(_dynamic, q);
        SetWind(_wind);
    }

    /// <summary>Time of day. Takes effect at the next Build; returns false when it is already the current one.</summary>
    public bool SetSky(string id)
    {
        var s = SkyInfo.Get(id); if (s == _sky) return false;
        _sky = s; SunDirection = s.Direction; if (_static != null) _shade = BakeShade(); return true;
    }

    public void SetWind(Vector3 metresPerSecond)
    {
        _wind = metresPerSecond;
        foreach (var m in _windy) m.SetShaderParameter("wind", metresPerSecond);
        if (_sock == null) return;
        float s = new Vector2(_wind.X, _wind.Z).Length();
        if (s > 0.05f) _sock.Rotation = new Vector3(0, Mathf.Atan2(-_wind.X, -_wind.Z), 0);
        // Hangs in still air, straight out at about 7 m/s (15 kt), like the real thing.
        float droop = Mathf.DegToRad(Mathf.Lerp(80, 4, Mathf.Clamp(s / 7f, 0, 1)));
        _sock.GetChild<Node3D>(0).Rotation = new Vector3(-droop, 0, 0);
        _sockMat!.SetShaderParameter("speed", s);
    }

    // ---- light and sky -------------------------------------------------------------------------

    static Texture2D Tex(string n) => GD.Load<Texture2D>(A + "tex/" + n);
    static ShaderMaterial Mat(string shader) => new() { Shader = GD.Load<Shader>(A + "shaders/" + shader + ".gdshader") };

    void BuildLight(Quality q, bool lite)
    {
        SunDirection = _sky.Direction;
        Sun.LookAtFromPosition(SunDirection * 50, Vector3.Zero, Vector3.Up);
        Sun.LightColor = _sky.SunColor;
        // With shadows, OpenGL adds the sun after gamma, which reads far brighter: compensate.
        bool gl = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility";
        Sun.LightEnergy = _sky.Sun * (gl && q.ShadowSize > 0 ? 0.29f : 1f);
        Sun.LightAngularDistance = q.Taa ? 0.53f : 0;   // soft penumbra is noisy without TAA
        Sun.ShadowEnabled = q.ShadowSize > 0;
        if (q.ShadowSize > 0)
        {
            RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowSize, true);
            Sun.DirectionalShadowMode = q.ShadowSplits switch
            {
                1 => DirectionalLight3D.ShadowMode.Orthogonal,
                2 => DirectionalLight3D.ShadowMode.Parallel2Splits,
                _ => DirectionalLight3D.ShadowMode.Parallel4Splits
            };
            Sun.DirectionalShadowMaxDistance = q.ShadowDistance;
            Sun.DirectionalShadowBlendSplits = q.ShadowSplits > 1;
            Sun.DirectionalShadowSplit1 = q.ShadowSplits == 2 ? 0.12f : 4.5f / q.ShadowDistance;
            Sun.DirectionalShadowSplit2 = 20f / q.ShadowDistance; Sun.DirectionalShadowSplit3 = 60f / q.ShadowDistance;
            Sun.DirectionalShadowFadeStart = 0.8f;
            Sun.ShadowNormalBias = 1.2f; Sun.ShadowBias = 0.04f; Sun.ShadowBlur = 1.1f;
        }

        var sky = Mat("sky");
        sky.SetShaderParameter("ldr", Tex($"sky_{_sky.Id}_{(q.Tier >= Tier.High ? "8k" : "4k")}.jpg"));
        sky.SetShaderParameter("hdr", Tex($"sky_{_sky.Id}_ibl.hdr"));
        sky.SetShaderParameter("ldr_peak", SkyInfo.Peak);
        sky.SetShaderParameter("energy", _sky.Level); sky.SetShaderParameter("yaw", _sky.Yaw); sky.SetShaderParameter("sun_dir", SunDirection); sky.SetShaderParameter("sun_disc", _sky.SunColor * _sky.Disc);
        var e = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality,
                RadianceSize = lite ? Sky.RadianceSizeEnum.Size128 : Sky.RadianceSizeEnum.Size256 },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = 1.0f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapExposure = _sky.Exposure, TonemapAgxContrast = _sky.Contrast, TonemapAgxWhite = 14f,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Exponential, FogDensity = _sky.HazeDensity * (gl ? 0.7f : 1f),
            FogLightColor = _sky.Haze, FogLightEnergy = 0.9f,
            FogSunScatter = _sky.SunScatter, FogSkyAffect = 0f, FogAerialPerspective = gl ? 0f : 0.35f,
            SsaoEnabled = q.Ssao, SsaoRadius = 1.1f, SsaoIntensity = 2.0f, SsaoPower = 1.5f, SsaoLightAffect = 0.12f,
            SsilEnabled = q.Ssil, SsilRadius = 4f, SsilIntensity = 0.7f,
            SdfgiEnabled = q.Sdfgi, SdfgiUseOcclusion = true, SdfgiCascades = 4, SdfgiMinCellSize = 0.25f,
            SdfgiEnergy = 1.0f, SdfgiYScale = Godot.Environment.SdfgiyScale.Scale75Percent,
            GlowEnabled = q.Glow, GlowIntensity = 0.5f, GlowBloom = 0.01f, GlowHdrThreshold = 1.6f, GlowHdrScale = 1.2f,
            AdjustmentEnabled = !gl, AdjustmentSaturation = 1.10f, AdjustmentContrast = 1.02f,
            VolumetricFogEnabled = q.VolumetricFog, VolumetricFogDensity = 0.00012f, VolumetricFogLength = 220,
            VolumetricFogAlbedo = new Color(0.92f, 0.95f, 1f), VolumetricFogAnisotropy = 0.45f,
            VolumetricFogSkyAffect = 0f, VolumetricFogAmbientInject = 0.4f,
        };
        Env.Environment = e;
    }

    // ---- ground --------------------------------------------------------------------------------

    ShaderMaterial GroundMaterial(Quality q, bool lite)
    {
        var m = Mat(lite ? "ground_lite" : "ground"); string r = lite ? "_1k.jpg" : "_2k.jpg";
        m.SetShaderParameter("mown_tex", Tex("mown" + r)); m.SetShaderParameter("rough_tex", Tex("rough" + r));
        m.SetShaderParameter("dirt_tex", Tex("dirt_1k.jpg")); m.SetShaderParameter("asphalt_tex", Tex("asphalt_1k.jpg"));
        if (!lite)
        {
            m.SetShaderParameter("mown_nor", Tex("mown_nor_2k.jpg")); m.SetShaderParameter("rough_nor", Tex("rough_nor_2k.jpg"));
            m.SetShaderParameter("asphalt_nor", Tex("asphalt_nor_1k.jpg"));
        }
        Shade(m, q);
        return m;
    }

    void Shade(ShaderMaterial m, Quality q)
    {
        m.SetShaderParameter("noise_tex", Tex("noise.png")); m.SetShaderParameter("shade_tex", _shade!);
        m.SetShaderParameter("shade_half", ShadeHalf); m.SetShaderParameter("cloud_cover", _sky.Disc > 0 ? 1f : 0f);
        m.SetShaderParameter("shadow_distance", q.ShadowSize > 0 ? q.ShadowDistance : 0f);
    }

    void BuildGround(Node3D parent)
    {
        var t = Terrain.Shared; int n = t.N - 1; const int parts = 6;
        for (int cz = 0; cz < parts; cz++)
            for (int cx = 0; cx < parts; cx++)
            {
                int x0 = n * cx / parts, x1 = n * (cx + 1) / parts, z0 = n * cz / parts, z1 = n * (cz + 1) / parts;
                int w = x1 - x0 + 1, d = z1 - z0 + 1;
                var v = new Vector3[w * d]; var nr = new Vector3[w * d]; var idx = new int[(w - 1) * (d - 1) * 6];
                for (int iz = 0; iz < d; iz++)
                    for (int ix = 0; ix < w; ix++)
                    {
                        double x = t.Axis[x0 + ix], z = t.Axis[z0 + iz], e = Math.Max(1.5, Math.Max(Math.Abs(x), Math.Abs(z)) * 0.02);
                        v[iz * w + ix] = new((float)x, t.GridHeight(x0 + ix, z0 + iz), (float)z);
                        nr[iz * w + ix] = new Vector3((float)(Terrain.Analytic(x - e, z) - Terrain.Analytic(x + e, z)), (float)(2 * e),
                            (float)(Terrain.Analytic(x, z - e) - Terrain.Analytic(x, z + e))).Normalized();
                    }
                int k = 0;
                for (int iz = 0; iz < d - 1; iz++)
                    for (int ix = 0; ix < w - 1; ix++)
                    {   // diagonal (x1,z0)-(x0,z1), the split Terrain.Height assumes
                        int o = iz * w + ix;
                        idx[k++] = o; idx[k++] = o + 1; idx[k++] = o + w;
                        idx[k++] = o + 1; idx[k++] = o + w + 1; idx[k++] = o + w;
                    }
                var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
                a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Normal] = nr; a[(int)Mesh.ArrayType.Index] = idx;
                var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
                bool centre = cx is 2 or 3 && cz is 2 or 3;
                var mi = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    GIMode = centre ? GeometryInstance3D.GIModeEnum.Static : GeometryInstance3D.GIModeEnum.Disabled };
                parent.AddChild(mi); _groundChunks.Add(mi);
            }
    }

    ImageTexture BakeShade()
    {
        const int S = 512; var sun = new float[S * S]; var ao = new float[S * S];
        Vector3 sd = _sky.Direction; float direct = Mathf.Clamp(_sky.Sun / 1.5f, 0, 1); Vector2 away = new Vector2(-sd.X, -sd.Z) / Mathf.Max(sd.Y, 0.2f);
        void Splat(float[] buf, Vector2 c, float r, float strength)
        {
            float k = S / (2 * ShadeHalf); int x0 = Math.Max(0, (int)((c.X - r + ShadeHalf) * k)), x1 = Math.Min(S - 1, (int)((c.X + r + ShadeHalf) * k) + 1);
            int z0 = Math.Max(0, (int)((c.Y - r + ShadeHalf) * k)), z1 = Math.Min(S - 1, (int)((c.Y + r + ShadeHalf) * k) + 1);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = new Vector2((x + 0.5f) / k - ShadeHalf, (z + 0.5f) / k - ShadeHalf).DistanceTo(c) / r;
                    if (d < 1) { float a = 1 - Mathf.SmoothStep(0.45f, 1f, d); buf[z * S + x] = Math.Max(buf[z * S + x], a * strength); }
                }
        }
        for (int i = 0; i < _trees.Count && i < _nearCount; i++)
        {
            var t = _trees[i]; var k = Kinds[t.Type]; var p = new Vector2(t.Pos.X, t.Pos.Z);
            float h = k.Height * t.Scale, r = k.Crown * t.Scale;
            for (float f = 0.35f; f < 0.95f; f += 0.15f) Splat(sun, p + away * h * f, r * (1.25f - 0.75f * f), 0.92f);
            Splat(ao, p, r * 1.15f, 0.8f);
        }
        Splat(ao, new(ShelterPos.X, ShelterPos.Z), 3.6f, 0.7f);
        Splat(sun, new Vector2(ShelterPos.X, ShelterPos.Z) + away * 2.6f, 3.4f, 0.9f);
        var bytes = new byte[S * S * 2];
        for (int i = 0; i < S * S; i++) { bytes[i * 2] = (byte)(255 * (1 - sun[i] * direct)); bytes[i * 2 + 1] = (byte)(255 * (1 - ao[i])); }
        return ImageTexture.CreateFromImage(Image.CreateFromData(S, S, false, Image.Format.Rg8, bytes));
    }

    // ---- trees ---------------------------------------------------------------------------------

    void PlaceNearTrees()
    {
        var rng = new Random(4711); var t = Terrain.Shared;
        bool Free(double x, double z, double gap)
        { foreach (var o in _trees) { double dx = o.Pos.X - x, dz = o.Pos.Z - z; if (dx * dx + dz * dz < gap * gap) return false; } return true; }
        void Fill(int tries, double x0, double x1, double z0, double z1, double gap, Func<double, double, double> chance, double firs, double small)
        {
            for (int i = 0; i < tries; i++)
            {
                double x = x0 + rng.NextDouble() * (x1 - x0), z = z0 + rng.NextDouble() * (z1 - z0);
                double pick = rng.NextDouble(), kind = rng.NextDouble(), sc = rng.NextDouble(), yaw = rng.NextDouble(), hue = rng.NextDouble();
                if (pick > chance(x, z) || !Free(x, z, gap)) continue;
                if (new Vector2((float)x - BarnPos.X, (float)z - BarnPos.Z).Length() < 16) continue;
                int type = kind < firs ? 1 : kind < firs + small ? 2 : 0;
                float scale = (float)(type switch { 0 => 0.55 + 0.4 * sc, 1 => 0.6 + 0.5 * sc, _ => 0.8 + 0.9 * sc });
                _trees.Add(new(type, new((float)x, (float)t.Height(x, z) - 0.05f, (float)z), scale, (float)(yaw * Math.Tau), (float)hue));
            }
        }
        double Wave(double x) => Math.Sin(x * 0.031 + 1.0) * 11 + Math.Sin(x * 0.083) * 5;
        // Main treeline across the flying view, with a gap to the hills.
        Fill(900, -240, 240, -185, -98, 6.5, (x, z) =>
            z < -112 + Wave(x) && z > -165 + Wave(x) && !(x > 34 && x < 82) ? 0.8 : 0, 0.5, 0.16);
        Fill(60, -230, 230, -104, -84, 13, (x, z) => 0.3, 0.1, 0.75);                       // loners in front
        Fill(260, -240, -122, -90, 130, 8, (x, z) => 0.55, 0.25, 0.3);                      // left
        Fill(260, 122, 240, -90, 130, 8, (x, z) => x > 150 + Wave(z) ? 0.6 : 0.1, 0.55, 0.2); // right
        Fill(170, -120, 120, 46, 130, 8.5, (x, z) => z > 58 || Math.Abs(x - 9) > 14 ? 0.45 : 0, 0.15, 0.4); // behind the pilot
    }

    void PlaceFarTrees()
    {
        // Same formula as the painted woods in ground.gdshaderinc, so billboards stand on dark ground.
        var img = Tex("noise.png").GetImage(); if (img.IsCompressed()) img.Decompress();
        int s = img.GetWidth();
        Color N(double u, double v) => img.GetPixel((int)((u - Math.Floor(u)) * s) % s, (int)((v - Math.Floor(v)) * s) % s);
        var rng = new Random(99); var t = Terrain.Shared;
        for (int i = 0; i < 26000 && _trees.Count < _nearCount + 5200; i++)
        {
            double r = NearTrees + 8 + 1500 * Math.Pow(rng.NextDouble(), 0.8), a = rng.NextDouble() * Math.Tau;
            double x = Math.Cos(a) * r, z = Math.Sin(a) * r; if (Math.Max(Math.Abs(x), Math.Abs(z)) < NearTrees) continue;
            double w = N(x * 0.00171, z * 0.00171).G * 0.75 + N(x * 0.0113, z * 0.0113).R * 0.25;
            bool lone = rng.NextDouble() < 0.035; if (w < 0.53 && !lone) continue;
            int type = rng.NextDouble() < (lone ? 0.1 : 0.62) ? 1 : 0;
            float scale = (float)(0.6 + 0.45 * rng.NextDouble());
            _trees.Add(new(type, new((float)x, (float)t.Height(x, z) - 0.3f, (float)z), scale, (float)(rng.NextDouble() * Math.Tau), (float)rng.NextDouble()));
        }
    }

    static Transform3D At(in Tree t, Vector3 origin) =>
        new(new Basis(Vector3.Up, t.Yaw).Scaled(Vector3.One * t.Scale), t.Pos - origin);

    void BuildTrees(Node3D parent, Quality q, bool lite)
    {
        // Billboards: every kind shares one atlas and one material.
        var bill = Mat(lite ? "impostor_lite" : q.Tier >= Tier.Medium ? "impostor_soft" : "impostor");
        bill.SetShaderParameter("albedo_tex", Tex(q.Tier >= Tier.Medium ? "trees_albedo.png" : "trees_albedo_half.png"));
        if (!lite) bill.SetShaderParameter("normal_tex", Tex(q.Tier >= Tier.Medium ? "trees_normal.png" : "trees_normal_half.png"));
        // The billboards are renders of the full-detail trees and beat the light meshes once a tree is smaller
        // than its 512 px picture, so meshes stop there whatever the tier allows.
        float meshEnd = Mathf.Min(q.TreeMeshDistance, q.Tier == Tier.Ultra ? 80 : 60);
        bill.SetShaderParameter("near_end", meshEnd); bill.SetShaderParameter("rows", (float)Kinds.Length);
        var card = CardMesh(bill);

        var bins = new Dictionary<(int, int, bool), List<Tree>>();
        for (int i = 0; i < _trees.Count; i++)
        {
            bool near = i < _nearCount; var t = _trees[i];
            if (!near && (i - _nearCount) >= (_trees.Count - _nearCount) * q.TreeDensity) break;
            float size = near ? 125 : 550;
            var key = (Mathf.FloorToInt(t.Pos.X / size), Mathf.FloorToInt(t.Pos.Z / size), near);
            if (!bins.TryGetValue(key, out var l)) bins[key] = l = new();
            l.Add(t);
        }
        foreach (var (key, list) in bins)
        {
            list.Sort((a, b) => b.Pos.LengthSquared().CompareTo(a.Pos.LengthSquared())); // blended edges need the far trees first; the pilot stands near the origin
            var c = Centre(list);
            var mi = Multi(parent, card, list, c, t => new Color(t.Hue, Kinds[t.Type].Card, t.Type / 4f, 0));
            mi.CustomAabb = new Aabb(-5, -5, -5, 10, 10, 10).Merge(Bounds(list, c));
            mi.CastShadow = key.Item3 && q.ShadowDistance > meshEnd
                ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            mi.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
        }
        if (q.TreeMeshDistance <= 0) return;

        // Real meshes near the camera. The shaders collapse whichever version is out of range, per tree,
        // against the main camera, so every tree is drawn exactly once.
        float split = meshEnd * 0.6f;
        for (int type = 0; type < Kinds.Length; type++)
        {
            for (int lod = 0; lod < 2; lod++)
            {
                float a = lod == 0 ? 0 : split, b = lod == 0 ? split : meshEnd; if (b <= a) continue;
                var mesh = LoadTree(type, lod, a, b);
                foreach (var (key, list) in bins)
                {
                    if (!key.Item3) continue;
                    var sub = list.FindAll(t => t.Type == type); if (sub.Count == 0) continue;
                    var c = Centre(sub); var mi = Multi(parent, mesh, sub, c, t => new Color(t.Hue, 0, 0, 0));
                    mi.CustomAabb = Bounds(sub, c);
                    float radius = mi.CustomAabb.Size.Length() / 2;
                    mi.VisibilityRangeEnd = b + radius; if (a > 0) mi.VisibilityRangeBegin = Mathf.Max(0, a - radius);
                    mi.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
                }
            }
        }
    }

    static Vector3 Centre(List<Tree> l) { Vector3 s = Vector3.Zero; foreach (var t in l) s += t.Pos; return s / l.Count; }
    static Aabb Bounds(List<Tree> l, Vector3 c)
    {
        Aabb b = new(l[0].Pos - c, Vector3.Zero);
        foreach (var t in l) { float r = 13 * t.Scale; b = b.Merge(new Aabb(t.Pos - c - new Vector3(r, 1, r), new Vector3(2 * r, 24 * t.Scale, 2 * r))); }
        return b;
    }

    static MultiMeshInstance3D Multi(Node3D parent, Mesh mesh, List<Tree> list, Vector3 c, Func<Tree, Color> custom)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = list.Count };
        for (int i = 0; i < list.Count; i++) { mm.SetInstanceTransform(i, At(list[i], c)); mm.SetInstanceCustomData(i, custom(list[i])); }
        var mi = new MultiMeshInstance3D { Multimesh = mm, Position = c }; parent.AddChild(mi); return mi;
    }

    static ArrayMesh CardMesh(Material m)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new Vector3[] { new(-0.5f, 0, 0), new(0.5f, 0, 0), new(0.5f, 1, 0), new(-0.5f, 1, 0) };
        a[(int)Mesh.ArrayType.Normal] = new Vector3[] { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back };
        a[(int)Mesh.ArrayType.TexUV] = new Vector2[] { new(0, 1), new(1, 1), new(1, 0), new(0, 0) };
        a[(int)Mesh.ArrayType.Index] = new[] { 0, 2, 1, 0, 3, 2 };
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); mesh.SurfaceSetMaterial(0, m); return mesh;
    }

    Mesh LoadTree(int type, int lod, float from, float to)
    {
        string n = Kinds[type].Name; var root = GD.Load<PackedScene>($"{A}models/{n}_l{lod}.glb").Instantiate();
        var src = (ArrayMesh)((MeshInstance3D)root.FindChildren("*", "MeshInstance3D", true, false)[0]).Mesh;
        var mesh = (ArrayMesh)src.Duplicate(); root.Free();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            bool leaf = src.SurfaceGetMaterial(s)?.ResourceName.StartsWith("leaf") ?? s > 0;
            var m = Mat("leaves"); _windy.Add(m);
            m.SetShaderParameter("albedo_tex", Tex(leaf ? n + "_leaf.png" : n + "_bark.jpg"));
            m.SetShaderParameter("is_leaf", leaf ? 1f : 0f);
            m.SetShaderParameter("near_end", from); m.SetShaderParameter("range_end", to);
            mesh.SurfaceSetMaterial(s, m);
        }
        return mesh;
    }

    // ---- grass ---------------------------------------------------------------------------------

    /// <summary>The closely mown part of the field; the ground shader paints the same rectangle.</summary>
    public static bool IsMown(float x, float z) => Mathf.Abs(x) < 88 && z > -40 && z < 24;

    void BuildGrass(Node3D parent, Quality q)
    {
        const float C = 8; var rng = new Random(5);
        float nearEnd = Mathf.Min(q.Tier switch { Tier.Ultra => 26, Tier.High => 18, Tier.Medium => 12, _ => 8 }, q.GrassDistance);
        int dense = (int)(C * C * Mathf.Lerp(5, 26, q.GrassDensity)), thin = (int)(C * C * Mathf.Lerp(2, 9, q.GrassDensity));
        Mesh nearMesh = TuftMesh(q.Tier == Tier.Ultra ? 16 : 13, 2, 0.0052f, GrassMat(q, 0, nearEnd * 1.38f)), farMesh = TuftMesh(7, 1, 0.011f, GrassMat(q, nearEnd, q.GrassDistance));
        // A few shared patches, turned in quarter steps, cover everything flat.
        const int V = 3; var pool = new MultiMesh[2, 2, V];
        for (int mown = 0; mown < 2; mown++)
            for (int far = 0; far < 2; far++)
                for (int v = 0; v < V; v++)
                    pool[mown, far, v] = Patch(rng, far == 1 ? farMesh : nearMesh, far == 1 ? thin : dense, C, mown == 1, far == 1 ? 1.3f : 1f, null);
        int nx = q.GrassDistance > 45 ? 17 : 12, z0 = q.GrassDistance > 45 ? -13 : -7, z1 = q.GrassDistance > 45 ? 9 : 7;
        for (int iz = z0; iz <= z1; iz++)
            for (int ix = -nx; ix < nx; ix++)
            {
                var c = new Vector3((ix + 0.5f) * C, 0, (iz + 0.5f) * C);
                bool mown = IsMown(c.X, c.Z), flat = Mathf.Abs(c.X) + C / 2 <= Terrain.FlatX && Mathf.Abs(c.Z) + C / 2 <= Terrain.FlatZ;
                for (int far = 0; far < 2; far++)
                {
                    if (far == 0 && !flat) continue;
                    float end = far == 1 ? (mown ? Mathf.Min(q.GrassDistance, 45) : q.GrassDistance) : nearEnd * 1.38f;
                    var mi = new MultiMeshInstance3D
                    {
                        Multimesh = flat ? pool[mown ? 1 : 0, far, rng.Next(V)] : Patch(rng, farMesh, thin, C, mown, 1.3f, c),
                        Position = c, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                        VisibilityRangeEnd = end + 6
                    };
                    if (flat) mi.Rotation = new(0, rng.Next(4) * Mathf.Pi / 2, 0);
                    if (far == 1 && nearEnd > 8) mi.VisibilityRangeBegin = nearEnd - 6.5f;
                    parent.AddChild(mi);
                }
            }
    }

    ShaderMaterial GrassMat(Quality q, float from, float to)
    {
        var m = Mat("grass"); Shade(m, q); m.SetShaderParameter("near_end", from); m.SetShaderParameter("range_end", to);
        _windy.Add(m); _grass.Add(m); return m;
    }

    static MultiMesh Patch(Random rng, Mesh mesh, int count, float size, bool mown, float wide, Vector3? slope)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count };
        int side = (int)Math.Ceiling(Math.Sqrt(count));
        for (int i = 0; i < count; i++)
        {   // jittered grid: even cover without visible rows
            float x = ((i % side + (float)rng.NextDouble()) / side - 0.5f) * size, z = ((i / side + (float)rng.NextDouble()) / side - 0.5f) * size;
            float y = slope is { } c ? (float)Terrain.Shared.Height(c.X + x, c.Z + z) : 0;
            float r = (float)rng.NextDouble(), h = mown ? 0.035f + 0.03f * r : 0.16f + 0.26f * r * r;
            float w = (mown ? 0.85f : 1.5f) * wide;
            var b = new Basis(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau) * Basis.FromScale(new(w, h, w));
            mm.SetInstanceTransform(i, new(b, new(x, y, z)));
            mm.SetInstanceCustomData(i, new(h, (float)rng.NextDouble(), (float)rng.NextDouble(), mown ? 1 : 0));
        }
        mm.CustomAabb = slope is null ? new Aabb(-size / 2 - .3f, -0.1f, -size / 2 - .3f, size + .6f, 0.7f, size + .6f) : new Aabb(-size / 2 - .3f, -8, -size / 2 - .3f, size + .6f, 16, size + .6f);
        return mm;
    }

    /// <summary>Blades 1 m tall (scaled per tuft) around a 14 cm radius.</summary>
    static ArrayMesh TuftMesh(int blades, int segments, float width, Material m)
    {
        var rng = new Random(blades); var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        for (int b = 0; b < blades; b++)
        {
            float a = (float)rng.NextDouble() * Mathf.Tau, r = 0.14f * Mathf.Sqrt((float)rng.NextDouble()), f = (float)rng.NextDouble() * Mathf.Tau;
            Vector3 o = new(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), side = new(Mathf.Cos(f), 0, Mathf.Sin(f)), lean = new(-side.Z, 0, side.X);
            float h = 0.6f + 0.4f * (float)rng.NextDouble(), curl = 0.02f + 0.07f * (float)rng.NextDouble(); int k = v.Count;
            for (int s = 0; s < segments; s++)
            {
                float t = (float)s / segments, w = width * (1 - 0.45f * t);
                Vector3 p = o + lean * curl * t * t + Vector3.Up * h * t;
                v.Add(p - side * w); v.Add(p + side * w); n.Add(lean); n.Add(lean); c.Add(new(t, 0, 0)); c.Add(new(t, 0, 0));
            }
            v.Add(o + lean * curl + Vector3.Up * h); n.Add(lean); c.Add(new(1, 0, 0));
            for (int s = 0; s < segments - 1; s++) { int q = k + s * 2; idx.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 }); }
            int e = k + (segments - 1) * 2; idx.AddRange(new[] { e, e + 1, e + 2 });
        }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arr[(int)Mesh.ArrayType.Color] = c.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, m); return mesh;
    }
}
