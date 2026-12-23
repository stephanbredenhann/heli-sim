using System;
using System.Linq;
using Godot;

namespace HeliSim.Field;

/// <summary>Field-only test: renders named views at one tier, saves PNGs, prints cost, quits.
/// godot --path . [--rendering-method gl_compatibility] res://src/Field/field_test.tscn -- tier=Ultra out=/dir views=pilot,left</summary>
public partial class FieldTest : Node3D
{
    static string Arg(string k, string d) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(k + "="))?[(k.Length + 1)..] ?? d;
    readonly (string Name, Vector3 Pos, Vector3 Look, float Fov)[] _all =
    {
        ("pilot", new(0, 1.7f, 9), new(0, 2.2f, -20), 60), ("pad", new(0, 1.7f, 9), new(0, 0.2f, 0), 40),
        ("left", new(0, 1.7f, 9), new(-30, 3, 0), 60), ("right", new(0, 1.7f, 9), new(30, 4, -6), 60),
        ("back", new(0, 1.7f, 2), new(5, 2, 25), 60), ("chase", new(6, 1.2f, -8), new(-20, 1.5f, -40), 65),
        ("grass", new(-4, 0.35f, 4), new(-4.6f, 0, 1.5f), 50), ("edge", new(-60, 1.7f, -34), new(-70, 0.4f, -46), 60),
        ("trees", new(-20, 2.5f, -72), new(-45, 6, -115), 60), ("high", new(0, 45, 70), new(0, 0, -60), 60),
    };

    public override async void _Ready()
    {
        var tier = Enum.Parse<Tier>(Arg("tier", "High")); var q = Quality.Get(tier); string dir = Arg("out", "/tmp");
        // Isolate grass artifacts at a fixed tier and camera without modifying the presets.
        if (Arg("ssao", "1") == "0") q = q with { Ssao = false };
        if (Arg("msaa", "1") == "0") q = q with { Msaa = 0 };
        if (Arg("grass", "1") == "0") q = q with { GrassDistance = 0 };
        var f = new FlyingField(); AddChild(f); var sw = System.Diagnostics.Stopwatch.StartNew();
        f.Build(q); f.SetWind(new(4, 0, -1.5f)); long ms = sw.ElapsedMilliseconds;
        if (Arg("rebuild", "0") == "1") { f.Build(Quality.Get(Tier.Low)); f.Build(q); }
        // Fixed-size offscreen view: a tiling window manager would otherwise decide the resolution.
        GetViewport().Disable3D = true;
        var vp = new SubViewport { Size = new(int.Parse(Arg("w", "1920")), int.Parse(Arg("h", "1080"))), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, World3D = GetViewport().World3D };
        AddChild(vp); vp.Msaa3D = q.Msaa switch { 2 => Viewport.Msaa.Msaa2X, 4 => Viewport.Msaa.Msaa4X, 8 => Viewport.Msaa.Msaa8X, _ => Viewport.Msaa.Disabled };
        vp.UseTaa = q.Taa; vp.PositionalShadowAtlasSize = 0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(vp.GetViewportRid(), true);
        GD.Print($"RENDERER {RenderingServer.GetCurrentRenderingMethod()} {RenderingServer.GetVideoAdapterName()} tier {tier} build {ms} ms, obstacles {f.Obstacles.Length}");
        var cam = new Camera3D { Far = 5000, Near = 0.1f }; vp.AddChild(cam); cam.MakeCurrent();
        if (Arg("spheres", "0") == "1")
            for (int i = 0; i < 3; i++)
                AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.5f, Height = 1 }, Position = new(-1.2f + i * 1.2f, 0.6f, 0),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = i == 2 ? new Color(0.5f, 0.5f, 0.5f) : Colors.White, Metallic = i == 0 ? 1 : 0, Roughness = i == 0 ? 0.05f : 0.9f } });
        if (Arg("tm", "") is { Length: > 0 } tm) f.Env.Environment.TonemapMode = Enum.Parse<Godot.Environment.ToneMapper>(tm);
        string views = Arg("views", "pilot,left,right,back,high"); bool first = true; int warm = int.Parse(Arg("warm", "60"));
        foreach (var v in _all.Where(v => views.Split(',').Contains(v.Name)))
        {
            cam.Fov = v.Fov; cam.LookAtFromPosition(v.Pos, v.Look);
            for (int i = 0; i < (first ? warm : warm / 2); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            first = false; sw.Restart(); double gpu = 0; int n = int.Parse(Arg("n", "40"));
            for (int i = 0; i < n; i++) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp.GetViewportRid()); }
            double frame = sw.Elapsed.TotalMilliseconds / n;
            long D(RenderingServer.RenderingInfo i) => (long)RenderingServer.GetRenderingInfo(i);
            GD.Print($"{tier,-7} {v.Name,-6} draws {D(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),5} tris {D(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),9} frame {frame:F2} ms gpu {gpu / n:F2} ms vram {D(RenderingServer.RenderingInfo.VideoMemUsed) >> 20} MB {vp.Size}");
            vp.GetTexture().GetImage().SavePng($"{dir}/{tier}_{RenderingServer.GetCurrentRenderingMethod()}_{v.Name}.png".ToLower().Replace(dir.ToLower(), dir));
        }
        CheckHeights(f); GetTree().Quit();
    }

    /// <summary>Casts rays down onto the rendered triangles and compares with Height().</summary>
    void CheckHeights(FlyingField f)
    {
        var rng = new Random(1); double worst = 0; int n = 0;
        var meshes = f.FindChild("Static", true, false).GetChildren().OfType<MeshInstance3D>().Where(m => m.Name != "Props" && m.Mesh is ArrayMesh).Take(36).ToArray();
        foreach (var m in meshes)
        {
            var a = m.Mesh.SurfaceGetArrays(0); var v = (Vector3[])a[(int)Mesh.ArrayType.Vertex]; var idx = (int[])a[(int)Mesh.ArrayType.Index];
            for (int i = 0; i < 400; i++)
            {
                int t = rng.Next(idx.Length / 3) * 3; double r = rng.NextDouble(), s = rng.NextDouble(); if (r + s > 1) { r = 1 - r; s = 1 - s; }
                Vector3 p = v[idx[t]], q = v[idx[t + 1]], w = v[idx[t + 2]];
                double x = p.X + r * (q.X - p.X) + s * (w.X - p.X), y = p.Y + r * (q.Y - p.Y) + s * (w.Y - p.Y), z = p.Z + r * (q.Z - p.Z) + s * (w.Z - p.Z);
                worst = Math.Max(worst, Math.Abs(y - f.Height(x, z))); n++;
            }
        }
        double flat = 0; for (int i = 0; i < 20000; i++) { double a = rng.NextDouble() * Math.Tau, r = 62 * rng.NextDouble(); flat = Math.Max(flat, Math.Abs(f.Height(Math.Cos(a) * r, Math.Sin(a) * r))); }
        var sw = System.Diagnostics.Stopwatch.StartNew(); long mem = GC.GetAllocatedBytesForCurrentThread(); double sum = 0;
        for (int i = 0; i < 2_000_000; i++) sum += f.Height(i % 397 - 200, i % 311 - 150);
        GD.Print($"HEIGHT mesh-vs-Height worst {worst:E2} m over {n} points; max |h| within 62 m: {flat}; {sw.Elapsed.TotalNanoseconds / 2e6:F0} ns/call, {GC.GetAllocatedBytesForCurrentThread() - mem} bytes allocated ({sum:F0})");
    }
}
