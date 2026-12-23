using System; using System.Collections.Generic; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Everything you see of the helicopter: animated model, rotor blur, contact shadow, debris.</summary>
public partial class HeliView : Node3D
{
    Heli sim = null!; IWorld world = null!; Node3D model = null!; Node3D? main, swash, tail, gear, gripA, gripB, tGripA, tGripB, canopy, swashSpin; float linkArm = 0.03f; Color tip = new(0.95f, 0.42f, 0.06f);
    readonly List<Node3D> blades = new(), tailBlades = new(); MeshInstance3D disc = null!, tailDisc = null!, blob = null!; ShaderMaterial discMat = null!, tailMat = null!, blobMat = null!;
    Vector3 swashRest; Vector3 sunDir = new(0.3f, -0.8f, -0.4f); bool blobOn, goneShown; float smoothDt = 1 / 60f;
    sealed class Debris { public Node3D N = null!; public Vector3 V, W; public float Rest; } readonly List<Debris> debris = new();

    public static Vector3 G(V3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
    static Node3D? F(Node n, string name) => n.FindChild(name, true, false) as Node3D;

    /// <summary>Low-polygon, few-material model for weak machines. Takes effect at the next Init or Configure.</summary>
    public bool Lite; string built = ""; int warm;
    static StandardMaterial3D? liteMat;
    string Key => $"{sim.C.Id}{(Lite ? "_lite" : "")}{(Night ? "_night" : "")}|{Build.Paint}|{Build.Lights}";
    /// <summary>Lit blades and navigation lights. Takes effect at the next Init or Configure.</summary>
    public bool Night;

    /// <summary>Paint and lights fitted in the workshop.</summary>
    public HeliBuild Build = new();
    public void Init(Heli heli, IWorld w)
    {
        sim = heli; world = w; if (built == Key) Restore(); else Load();
    }
    /// <summary>Put a crashed helicopter back together without reloading anything.</summary>
    void Restore()
    {
        foreach (var d in debris) d.N.QueueFree(); debris.Clear(); goneShown = false; foreach (var b in blades) b.Visible = true; foreach (var b in tailBlades) b.Visible = true; if (canopy != null) canopy.Visible = true;
    }
    void Load()
    {
        built = Key; warm = 3; foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); } blades.Clear(); tailBlades.Clear(); debris.Clear(); goneShown = false;
        string file = $"res://assets/heli/{sim.C.Id}{(Lite ? "_lite" : "")}.glb"; if (!ResourceLoader.Exists(file)) file = $"res://assets/heli/{sim.C.Id}.glb"; var ps = GD.Load<PackedScene>(file); model = ps.Instantiate<Node3D>(); AddChild(model);
        if (Lite) { liteMat ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.5f, MetallicSpecular = 0.4f }; foreach (var m in model.FindChildren("*", "MeshInstance3D", true, false)) if (m is MeshInstance3D mi) for (int i = 0; i < mi.GetSurfaceOverrideMaterialCount(); i++) if (mi.Mesh.SurfaceGetMaterial(i)?.ResourceName.StartsWith("Lite") == true) mi.SetSurfaceOverrideMaterial(i, liteMat); }
        else foreach (var m in model.FindChildren("*", "MeshInstance3D", true, false)) if (m is MeshInstance3D mi) for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) if (mi.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D sm) Finish(sm);
        main = F(model, "MainRotor"); swash = F(model, "Swash"); tail = F(model, "TailRotor"); gear = F(model, "MainGear"); gripA = F(model, "Grip_A"); gripB = F(model, "Grip_B"); tGripA = F(model, "TailGrip_A"); tGripB = F(model, "TailGrip_B"); canopy = F(model, "Canopy"); swashSpin = F(model, "SwashSpin");
        using (var js = FileAccess.Open($"res://assets/heli/{sim.C.Id}.json", FileAccess.ModeFlags.Read)) if (js != null && Json.ParseString(js.GetAsText()).AsGodotDictionary() is { } jd) { if (jd.TryGetValue("linkArm", out var la)) linkArm = la.AsSingle(); if (jd.TryGetValue("tipColor", out var tc) && tc.AsFloat32Array() is { Length: 3 } c3) tip = new Color(c3[0], c3[1], c3[2]).LinearToSrgb(); } if (HeliPaint.Tip(Build.Paint) is { } nt) tip = nt.LinearToSrgb(); if (Build.Paint != "factory") Recolour();
        foreach (var n in new[] { "Blade_A", "Blade_B" }) if (F(model, n) is { } b) blades.Add(b); foreach (var n in new[] { "TailBlade_A", "TailBlade_B" }) if (F(model, n) is { } b) tailBlades.Add(b);
        if (main == null || tail == null || blades.Count != 2 || (!Lite && (gripA == null || gripB == null))) GD.PushError($"{sim.C.Id}: model is missing rotor nodes");
        if (swash != null) swashRest = swash.Position;
        var sh = GD.Load<Shader>("res://assets/heli/rotor_blur.gdshader"); discMat = new ShaderMaterial { Shader = sh }; tailMat = new ShaderMaterial { Shader = sh }; discMat.SetShaderParameter("tip_color", tip); tailMat.SetShaderParameter("tip_color", tip);
        disc = Disc((float)sim.C.R, discMat, (float)sim.C.Chord, (float)sim.C.RootCut); tailDisc = Disc((float)sim.C.TailR, tailMat, (float)sim.C.TailChord, (float)sim.C.TailRoot);
        if (Night) NightLights();
        blobMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/heli/blob_shadow.gdshader") }; blob = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = blobMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true }; AddChild(blob);
    }
    /// <summary>Workshop paint: canopy artwork, trim and blade tips. Works on copies, the loaded model stays as sold.</summary>
    void Recolour()
    {
        var made = new Dictionary<Material, StandardMaterial3D>(); foreach (var o in model.FindChildren("*", "MeshInstance3D", true, false)) if (o is MeshInstance3D mi) for (int i = 0; i < mi.Mesh.GetSurfaceCount(); i++) if ((mi.GetSurfaceOverrideMaterial(i) ?? mi.Mesh.SurfaceGetMaterial(i)) is StandardMaterial3D s)
        {
            string n = s.ResourceName; bool art = n.StartsWith("CanopyPaint"), trim = n.StartsWith("AluAccent"), end = n.StartsWith("BladeTip"); if (!art && !trim && !end) continue;
            if (!made.TryGetValue(s, out var c)) { c = (StandardMaterial3D)s.Duplicate(); if (art && s.AlbedoTexture != null) c.AlbedoTexture = HeliPaint.Repaint(s.AlbedoTexture, sim.C.Id, Build.Paint); else if (trim && HeliPaint.Trim(Build.Paint) is { } t) c.AlbedoColor = t.LinearToSrgb(); else if (end) c.AlbedoColor = tip; made[s] = c; } mi.SetSurfaceOverrideMaterial(i, c);
        }
    }
    /// <summary>Lacquer over the paint and carbon, which the model file format does not carry across.</summary>
    static void Finish(StandardMaterial3D m)
    {
        string n = m.ResourceName; m.VertexColorUseAsAlbedo = true; m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        (float coat, float rough) = n.StartsWith("CanopyPaint") ? (1f, 0.03f) : n.StartsWith("Carbon") || n.StartsWith("BladeTip") ? (0.6f, 0.12f) : (0f, 0f); if (coat <= 0) return;
        m.ClearcoatEnabled = true; m.Clearcoat = coat; m.ClearcoatRoughness = rough; if (n.StartsWith("CanopyPaint")) { m.Roughness = 0.42f; m.MetallicSpecular = 0.5f; }
    }
    static (Color, Color) Leds(string id) => id switch
    {
        "trex250" => (new(1f, 0.70f, 0.05f), new(0.05f, 0.30f, 1f)), "trex450" => (new(0.05f, 0.35f, 1f), new(0.35f, 1f, 0.10f)), "trex500" => (new(0.10f, 1f, 0.15f), new(0.75f, 0.85f, 1f)),
        "trex600" => (new(1f, 0.04f, 0.04f), new(0.80f, 0.85f, 1f)), "trex800" => (new(1f, 0.55f, 0.04f), new(0.55f, 0.10f, 1f)), _ => (new(1f, 0.28f, 0.02f), new(0.05f, 0.45f, 1f)),
    };
    static MeshInstance3D Lamp(Node3D parent, Vector3 at, float r, Color c, float power)
    {
        var m = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(c.R * power, c.G * power, c.B * power) };
        var l = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 8, Rings = 4 }, MaterialOverride = m, Position = at, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; parent.AddChild(l); return l;
    }
    /// <summary>What night pilots fit: lamps along the blades, red left, green right, white at the tail and nose.</summary>
    void NightLights()
    {
        var (a, b) = HeliPaint.Leds(Build.Lights) ?? Leds(sim.C.Id); float R = (float)sim.C.R, r = 0.0035f + 0.006f * R, root = 0.24f;
        discMat.SetShaderParameter("leds", 9f); discMat.SetShaderParameter("led_a", a); discMat.SetShaderParameter("led_b", b);
        for (int k = 0; k < 2; k++) for (int i = 0; i < 12; i++) if (i % 2 == k) Lamp(blades[k], new Vector3((k == 0 ? 1 : -1) * R * (root + 0.74f * (i + 0.5f) / 12), 0.004f, 0), r * 0.5f, k == 0 ? a : b, 2.5f);
        foreach (var s in sim.C.Skids) { bool left = s.X < 0, front = s.Z < 0; Lamp(this, G(s) + Vector3.Up * r * 2, front ? r : r * 0.8f, left ? new(1f, 0.02f, 0.02f) : new(0.02f, 1f, 0.12f), 3f); }
        Lamp(this, G(sim.C.FinPos) + new Vector3(0, 0, 0.03f * R), r, new(1f, 1f, 1f), 3f);
        var hub = new Vector3(0, (float)sim.C.Hub.Y + 0.10f * R, 0); var mix = a.Lerp(b, 0.35f);
        AddChild(new OmniLight3D { Position = hub, LightColor = mix, LightEnergy = 0.9f, OmniRange = 3f + 7f * R, OmniAttenuation = 1.2f, ShadowEnabled = false, LightSpecular = 1f });
    }
    MeshInstance3D Disc(float r, ShaderMaterial m, float chord, float root)
    {
        m.SetShaderParameter("radius", r); m.SetShaderParameter("chord", chord); m.SetShaderParameter("root", root);
        var d = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(2 * r, 2 * r) }, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false }; AddChild(d); return d;
    }
    public void Configure(bool realShadows, Vector3 sun) { blobOn = !realShadows; sunDir = sun.Normalized(); if (sim != null && built != Key) Load(); }

    public void Sync(float dt)
    {
        smoothDt += (Math.Clamp(dt, 0.002f, 0.05f) - smoothDt) * 0.1f;
        GlobalTransform = new Transform3D(new Basis(new Quaternion((float)sim.Att.X, (float)sim.Att.Y, (float)sim.Att.Z, (float)sim.Att.W)), G(sim.Origin));
        V3 n = sim.Att.Unrotate(sim.Main.DiscWorld); var nb = G(n).Normalized();
        var tilt = new Basis(new Quaternion(Vector3.Up, nb)); float ang = (float)sim.MainAngle, om = (float)sim.Main.Omega, tom = (float)sim.TailOmega;
        if (main != null) main.Basis = tilt * new Basis(Vector3.Up, ang);
        gear?.SetRotation(new Vector3(0, ang, 0));
        // blade pitch: collective plus the cyclic part at this azimuth
        float sx = (float)(sim.SwashX - n.X), sz = (float)(sim.SwashZ - n.Z); var t = new Vector3(MathF.Sin(ang), 0, MathF.Cos(ang)); // direction of travel of blade A (clockwise)
        float cyc = -(sx * t.X + sz * t.Z), col = (float)sim.Collective;
        if (gripA != null) gripA.Rotation = new Vector3(-(col + cyc), 0, 0); if (gripB != null) gripB.Rotation = new Vector3(col - cyc, 0, 0);
        if (swash != null) { swash.Basis = new Basis(new Quaternion(Vector3.Up, new Vector3((float)sim.SwashX, 1, (float)sim.SwashZ).Normalized())); swash.Position = swashRest + Vector3.Up * (linkArm * MathF.Sin(col)); } if (swashSpin != null) swashSpin.Rotation = new Vector3(0, ang, 0);
        if (tail != null) tail.Rotation = new Vector3((float)sim.TailAngle, 0, 0);
        float tp = (float)sim.TailPitch; if (tGripA != null) tGripA.Rotation = new Vector3(0, -tp, 0); if (tGripB != null) tGripB.Rotation = new Vector3(0, tp, 0);
        Blur(disc, discMat, blades, om, ang, main?.Position ?? Vector3.Zero, tilt); Blur(tailDisc, tailMat, tailBlades, tom, (float)sim.TailAngle, tail?.Position ?? Vector3.Zero, new Basis(new Quaternion(Vector3.Up, Vector3.Right)));
        if (sim.BladesGone && !goneShown) Break(); if (debris.Count > 0) StepDebris(dt); Blob(); if (warm > 0) warm--;
    }
    static readonly StringName PArc = "arc", PAngle = "angle", PStrength = "strength", PSoft = "soft", PLedArc = "led_arc", PSkid = "skid";
    readonly Dictionary<ShaderMaterial, Vector3> sent = new();
    void Blur(MeshInstance3D d, ShaderMaterial m, List<Node3D> real, float omega, float angle, Vector3 pos, Basis b)
    {
        float arc = omega * smoothDt * 0.55f; bool on = arc > 0.12f && !sim.BladesGone, showReal = arc < 0.5f && !sim.BladesGone, warming = warm > 0 && !on;
        if (d.Visible != (on || warming)) d.Visible = on || warming; foreach (var r in real) if (r.Visible != showReal && !sim.BladesGone) r.Visible = showReal;
        if (warming) { m.SetShaderParameter(PStrength, 0.004f); sent.Remove(m); d.Transform = new Transform3D(b, pos); return; } // drawn all but invisibly once, so its shader is ready before spool-up
        if (!on) return; d.Transform = new Transform3D(b, pos);
        // at flying speed the smear covers the whole circle and nothing changes from frame to frame
        var v = new Vector3(MathF.Min(arc, MathF.PI), arc >= MathF.PI ? 0 : angle, Math.Clamp((arc - 0.12f) / 0.38f, 0, 1)); if (sent.TryGetValue(m, out var o) && o.IsEqualApprox(v)) return;
        if (Night && m == discMat) m.SetShaderParameter(PLedArc, MathF.Min(omega * 0.04f, MathF.Tau));
        if (o.X != v.X) m.SetShaderParameter(PArc, v.X); if (o.Y != v.Y) m.SetShaderParameter(PAngle, v.Y); if (o.Z != v.Z || !sent.ContainsKey(m)) m.SetShaderParameter(PStrength, v.Z); sent[m] = v;
    }
    void Break()
    {
        goneShown = true; var rng = new Random(7); var v = G(sim.Vel); Node3D[] parts = canopy != null ? new[] { blades[0], blades[1], canopy } : blades.ToArray();
        foreach (var p in parts)
        {
            if (p.Duplicate() is not Node3D c) continue; AddChild(c); c.TopLevel = true; c.GlobalTransform = p.GlobalTransform; c.Visible = true; p.Visible = false; bool blade = p != canopy; float k = blade ? 7 : 2;
            debris.Add(new Debris { N = c, V = v * 0.6f + new Vector3((float)rng.NextDouble() - 0.5f, 0.5f, (float)rng.NextDouble() - 0.5f) * k, W = new Vector3(rng.Next(-9, 9), rng.Next(-14, 14), rng.Next(-9, 9)) });
        }
    }
    void StepDebris(float dt)
    {
        dt = Math.Min(dt, 0.05f);
        foreach (var d in debris)
        {
            if (d.Rest > 0.4f) continue; d.V.Y -= 9.81f * dt; d.V *= 1 - 0.3f * dt; var p = d.N.GlobalPosition + d.V * dt; float g = (float)world.Height(p.X, p.Z) + 0.02f;
            if (p.Y < g) { p.Y = g; d.V = new Vector3(d.V.X * 0.6f, MathF.Abs(d.V.Y) * 0.25f, d.V.Z * 0.6f); d.W *= 0.55f; if (d.V.Length() < 0.4f) d.Rest += dt * 4; }
            var b = d.N.GlobalBasis; if (d.W.Length() > 0.01f) b = new Basis(d.W.Normalized(), d.W.Length() * dt) * b; d.N.GlobalTransform = new Transform3D(b, p);
        }
    }
    void Blob()
    {   // without real shadows the pilot still needs a height cue; with them, a soft contact shadow sets the skids on the ground
        var o = GlobalPosition; float h = o.Y - (float)world.Height(o.X, o.Z), R = (float)sim.C.R; bool show = blobOn || h < 0.5f * R; if (blob.Visible != show) blob.Visible = show; if (!show) return;
        var s = blobOn ? o + sunDir * (h / Math.Max(0.2f, -sunDir.Y)) : o; s.Y = (float)world.Height(s.X, s.Z) + (blobOn ? 0.03f : 0.006f);
        float size = R * (!blobOn ? 1.15f : sim.BladesGone ? 1.2f : 2.5f); blob.GlobalTransform = new Transform3D(new Basis(Vector3.Up, GlobalBasis.GetEuler().Y).Scaled(new Vector3(size * (blobOn ? 1 : 0.42f), 1, size)), s);
        blobMat.SetShaderParameter(PStrength, blobOn ? Math.Clamp(0.55f / (1 + h * 0.05f), 0, 1) : 0.8f * MathF.Pow(Math.Clamp(1 - h / (0.5f * R), 0, 1), 2)); blobMat.SetShaderParameter(PSkid, blobOn ? Vector2.Zero : new Vector2((float)Math.Abs(sim.C.Skids[0].X) / (size * 0.21f), (float)Math.Abs(sim.C.Skids[0].Z - sim.C.Skids[^1].Z) / size)); blobMat.SetShaderParameter(PSoft, blobOn ? Math.Clamp(0.15f + h * 0.03f, 0, 0.9f) : 0.9f);
    }
}
