using System; using System.Collections.Generic; using System.Linq; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>The racing drone: model from Blender, spinning props, lights, a soft shadow.</summary>
public partial class DroneView : Node3D
{
    Quad sim = null!; IWorld world = null!; Node3D? cam; readonly Node3D?[] bell = new Node3D?[4], prop = new Node3D?[4]; readonly MeshInstance3D?[] disc = new MeshInstance3D?[4]; readonly ShaderMaterial?[] blur = new ShaderMaterial?[4]; MeshInstance3D blob = null!; ShaderMaterial blobMat = null!; bool shadows; float sm = 1 / 60f;
    static readonly float[] X = { 1, 1, -1, -1 }, Z = { 1, -1, 1, -1 };
    /// <summary>Where the FPV camera looks from, already tilted.</summary>
    public Node3D Eye { get; private set; } = null!;
    public static Color Paint(string id) => id switch { "red" => new("e01b16"), "blue" => new("1177ee"), "green" => new("33c62c"), "pink" => new("ff2f8e"), "purple" => new("7d36e0"), "white" => new("e9ecee"), _ => new("ff6a08") };

    public void Init(Quad q, IWorld w, bool night, bool realShadows)
    {
        sim = q; world = w; shadows = realShadows; foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); } Array.Clear(disc); Array.Clear(prop); var paint = Paint(q.C.B.Colour); var lin = paint.SrgbToLinear();
        var src = GD.Load<PackedScene>($"res://assets/drone/{q.C.Id}.glb").Instantiate<Node3D>(); Mesh? Take(string n) => (src.FindChild(n, true, false) as MeshInstance3D)?.Mesh; var made = new Dictionary<Material, Material>();
        MeshInstance3D Put(string n, Node3D parent)
        {
            var m = new MeshInstance3D { Mesh = Take(n) }; parent.AddChild(m); if (m.Mesh == null) { GD.PushError($"drone model has no {n}"); return m; }
            for (int i = 0; i < m.Mesh.GetSurfaceCount(); i++) if (m.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D o)
            {
                if (!made.TryGetValue(o, out var r))
                {
                    var s = (StandardMaterial3D)o.Duplicate(); s.VertexColorUseAsAlbedo = true; string k = o.ResourceName; if (k is "Accent" or "PropPlastic") s.AlbedoColor = paint; if (k == "Accent") s.Metallic = 0.6f;
                    if (k == "Carbon") { s.ClearcoatEnabled = true; s.Clearcoat = 0.6f; s.ClearcoatRoughness = 0.12f; } if (k == "LED") { s.EmissionEnabled = true; s.Emission = paint; s.EmissionEnergyMultiplier = night ? 5 : 0.8f; } made[o] = r = s;
                }
                m.SetSurfaceOverrideMaterial(i, r);
            }
            return m;
        }
        Put("Body", this); Eye = new Node3D { Position = HeliView.G(q.C.Camera), RotationDegrees = new Vector3(q.C.B.CameraTilt, 0, 0) }; AddChild(Eye); cam = Put("Cam", this); cam.Transform = Eye.Transform; cam.Position += cam.Basis * new Vector3(0, 0, 0.018f);
        var sh = GD.Load<Shader>("res://assets/drone/prop_blur.gdshader"); float D = (float)q.C.D; int bl = Math.Clamp(q.C.P.Blades, 2, 4);
        for (int i = 0; i < 4; i++)
        {
            var at = new Vector3(X[i] * (float)q.C.Ax, 0.014f, Z[i] * (float)q.C.Az); bell[i] = Put("Bell", this); bell[i]!.Position = at; bool cw = (i is 0 or 3) != q.T.PropsOut; prop[i] = Put($"P{bl}{(cw ? "R" : "L")}", this); prop[i]!.Position = at + Vector3.Up * 0.001f; prop[i]!.Scale = new Vector3(D * 10, D * 10, D * 10);
            blur[i] = new ShaderMaterial { Shader = sh }; blur[i]!.SetShaderParameter("tint", new Vector3(lin.R, lin.G, lin.B)); blur[i]!.SetShaderParameter("blades", (float)bl); blur[i]!.SetShaderParameter("light", night ? 0.05f : 0.75f);
            disc[i] = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = blur[i], Position = at + Vector3.Up * 0.002f, Scale = Vector3.One * D, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(disc[i]);
        }
        src.Free(); if (night) AddChild(new OmniLight3D { Position = new Vector3(0, -0.05f, 0), LightColor = paint, LightEnergy = 0.7f, OmniRange = 3.5f, ShadowEnabled = false });
        blobMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/heli/blob_shadow.gdshader") }; blob = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One }, MaterialOverride = blobMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true }; AddChild(blob);
    }
    /// <summary>In the goggles you do not see the camera itself.</summary>
    public void Inside(bool on) { if (cam != null && cam.Visible == on) cam.Visible = !on; }
    public void Sync(float dt)
    {
        sm += (Math.Clamp(dt, 0.002f, 0.05f) - sm) * 0.1f; GlobalTransform = new Transform3D(new Basis(new Quaternion((float)sim.Att.X, (float)sim.Att.Y, (float)sim.Att.Z, (float)sim.Att.W)), HeliView.G(sim.Pos));
        for (int i = 0; i < 4; i++)
        {
            float a = (float)sim.Angle[i], arc = (float)sim.Omega[i] * sm; if (bell[i] is { } b) b.Rotation = new Vector3(0, a, 0); if (prop[i] is not { } p) continue; bool gone = sim.PropGone[i], fast = arc > 0.9f; p.Rotation = new Vector3(0, a, 0); if (p.Visible != (!gone && !fast)) p.Visible = !gone && !fast; bool d = !gone && arc > 0.25f; if (disc[i]!.Visible != d) disc[i]!.Visible = d;
            if (d) { blur[i]!.SetShaderParameter("strength", Math.Clamp((arc - 0.25f) / 0.8f, 0, 1)); blur[i]!.SetShaderParameter("phase", a * 0.12f); }
        }
        var o = GlobalPosition; float g = (float)world.Height(o.X, o.Z); if (sim.Course != null) { double t = sim.Course.Below(sim.Pos); if (t > g) g = (float)t; } float h = o.Y - g; bool show = h < (shadows ? 0.35f : 40); if (blob.Visible != show) blob.Visible = show; if (!show) return; float size = (float)sim.C.Frame * (1.6f + h * 0.4f);
        blob.GlobalTransform = new Transform3D(new Basis(Vector3.Up, GlobalBasis.GetEuler().Y).Scaled(new Vector3(size, 1, size)), new Vector3(o.X, g + 0.012f, o.Z)); blobMat.SetShaderParameter("strength", shadows ? 0.6f * (1 - h / 0.35f) : 0.55f / (1 + h * 0.25f)); blobMat.SetShaderParameter("soft", Math.Clamp(0.3f + h * 0.1f, 0, 1));
    }
}
