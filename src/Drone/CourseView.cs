using System; using System.Collections.Generic; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>The FPV park as you see it: every solid of the Course in one mesh, gate banners with numbers, lamps after dark.</summary>
public partial class CourseView : Node3D
{
    readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> uv = new(), uv2 = new(); readonly List<Color> col = new(); readonly List<int> ix = new(); ShaderMaterial mat = null!; int shown = -2;
    static readonly Color[] Tints = { new("b8482c"), new("2f5f8c"), new("c9a227"), new("4c6b4f"), new("8a8d8f") }, Gates = { new("ff5a0a"), new("0a9bff"), new("ff1f6b"), new("36d13a") };

    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color t, Vector2 k, float u0 = 0, float v0 = 0)
    {
        var nn = (b - a).Cross(d - a).Normalized(); int o = v.Count; float w = a.DistanceTo(b), h = a.DistanceTo(d); v.AddRange(new[] { a, b, c, d }); for (int i = 0; i < 4; i++) { n.Add(nn); col.Add(t); uv2.Add(k); }
        uv.AddRange(new[] { new Vector2(u0, v0 + h), new(u0 + w, v0 + h), new(u0 + w, v0), new(u0, v0) }); ix.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
    }
    void Box(Solid s, Color t, Vector2 k)
    {
        Vector3 P(int x, int y, int z) => HeliView.G(s.C + s.World(new(x * s.H.X, y * s.H.Y, z * s.H.Z))); float u = (float)(s.C.X + s.C.Z) * 0.37f, w = (float)s.C.Y * 0.21f;
        Face(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), t, k, u, w); Face(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), t, k, u, w); Face(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), t, k, u, w); Face(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), t, k, u, w);
        Face(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1), t, k, u, w); Face(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), t, k, u, w);
    }
    void Drum(Solid s, Color t, Vector2 k)
    {
        const int N = 18; float r = (float)s.H.X, h = (float)s.H.Y; var c = HeliView.G(s.C);
        for (int i = 0; i < N; i++)
        {
            Vector3 D(int j) => new(MathF.Cos(j * MathF.Tau / N), 0, MathF.Sin(j * MathF.Tau / N)); Vector3 a = D(i), b = D(i + 1);
            foreach (var (y0, y1, q0, q1) in new[] { (-1f, -.36f, 1f, 1f), (-.36f, -.30f, 1.05f, 1.05f), (-.30f, .30f, 1f, 1f), (.30f, .36f, 1.05f, 1.05f), (.36f, 1f, 1f, 1f) }) { int o = v.Count; Face(c + b * r * q0 + Vector3.Up * h * y0, c + a * r * q0 + Vector3.Up * h * y0, c + a * r * q1 + Vector3.Up * h * y1, c + b * r * q1 + Vector3.Up * h * y1, t, k, i * 0.1f, y0); n[o] = n[o + 3] = b; n[o + 1] = n[o + 2] = a; }
            Face(c + Vector3.Up * h, c + b * r + Vector3.Up * h, c + a * r + Vector3.Up * h, c + Vector3.Up * h * 0.999f, t * 0.8f, k);
        }
    }
    public void Build(Course c, bool night, Quality q)
    {
        foreach (var ch in GetChildren()) { RemoveChild(ch); ch.QueueFree(); } v.Clear(); n.Clear(); uv.Clear(); uv2.Clear(); col.Clear(); ix.Clear(); shown = -2;
        int GateOf(V3 p) { int best = -1; double d = 9; for (int i = 0; i < c.Gates.Count; i++) { double e = (c.Gates[i].C - p).Length; if (e < d) { d = e; best = i; } } return best; }
        foreach (var s in c.Solids)
        {
            int g = s.Kind == Stuff.Gate ? GateOf(s.C) : 0; var k = new Vector2((int)s.Kind, g);
            switch (s.Kind)
            {
                case Stuff.Gate: k.X = 1; Box(s, Gates[g % Gates.Length], k); break; case Stuff.Container: k.X = 2; k.Y = s.Tint; Box(s, Tints[s.Tint % Tints.Length], k); Rails(s); break; case Stuff.Wood: k.X = 3; Box(s, new Color("7a5a38"), k); break;
                case Stuff.Barrel: k.X = 4; Drum(s, s.Tint == 0 ? new Color("b02a1c") : new Color("1f4f86"), k); break; case Stuff.Slab: k.X = 5; Box(s, new Color("a9a69e"), k); break; default: k.X = 0; Box(s, s.Tint == 1 ? new Color("a19e97") : new Color("b3b0a8"), k); break;
            }
        }
        var font = Lcd.Semi; for (int i = 0; i < c.Gates.Count; i++)
        {   // a banner over each free-standing gate, painted openings in the building
            var g = c.Gates[i]; var dir = HeliView.G(g.Dir); var side = HeliView.G(g.Side); var top = HeliView.G(g.C) + Vector3.Up * ((float)g.High / 2 + 0.24f); float w = (float)g.Wide / 2 + 0.2f, h = g.Look == 1 ? 0.8f : 0.55f; var t = Gates[i % Gates.Length]; if (g.Look == 1) t.A = 0; var up = Vector3.Up * h; var k = new Vector2(6, i);
            if (g.Look != 9) { Face(top + side * w + dir * -.02f, top - side * w + dir * -.02f, top - side * w + up + dir * -.02f, top + side * w + up + dir * -.02f, t, k); Face(top - side * w + dir * .02f, top + side * w + dir * .02f, top + side * w + up + dir * .02f, top - side * w + up + dir * .02f, t, k); }
            else { var cc = HeliView.G(g.C); float ww = (float)g.Wide / 2, hh = (float)g.High / 2; foreach (int e in new[] { -1, 1 }) Face(cc + side * (e * ww - .12f) - dir * .28f - Vector3.Up * hh, cc + side * (e * ww + .12f) - dir * .28f - Vector3.Up * hh, cc + side * (e * ww + .12f) - dir * .28f + Vector3.Up * hh, cc + side * (e * ww - .12f) - dir * .28f + Vector3.Up * hh, t, new Vector2(1, i)); }
            foreach (int e in new[] { -1, 1 })
            {
                var l = new Label3D { Text = g.Look == 1 ? "START" : $"{i + 1}", Font = font, FontSize = 96, PixelSize = (g.Look == 1 ? 0.62f : 0.50f) / 96, OutlineSize = g.Look == 1 ? 34 : 16, Modulate = Colors.White, OutlineModulate = new Color(0.02f, 0.02f, 0.03f), Shaded = false, DoubleSided = false, TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps };
                var at = g.Look == 9 ? HeliView.G(g.C) + Vector3.Up * ((float)g.High / 2 + 0.45f) + dir * (e * 0.30f) : top + up / 2 + dir * (e * 0.05f); l.Transform = new Transform3D(new Basis(Vector3.Up, MathF.Atan2(dir.X * e, dir.Z * e)), at); AddChild(l);
            }
            if (night && q.Tier >= Tier.Medium) { var tt = Gates[i % Gates.Length]; AddChild(new OmniLight3D { Position = HeliView.G(g.C), LightColor = tt, LightEnergy = 1.6f, OmniRange = 7, ShadowEnabled = false }); }
        }
        if (night) foreach (var (x, y, z) in new[] { (58f, 3f, -20f), (70f, 3f, -20f), (64f, 6.4f, -24f), (64f, 9.8f, -16f) }) AddChild(new OmniLight3D { Position = new(x, y, z), LightColor = new(1f, 0.72f, 0.42f), LightEnergy = 1.8f, OmniRange = 13, ShadowEnabled = false });
        mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/drone/course.gdshader") }; mat.SetShaderParameter("noise_tex", GD.Load<Texture2D>("res://assets/field/tex/noise.png")); mat.SetShaderParameter("night", night ? 1f : 0f); mat.SetShaderParameter("detail", q.Tier >= Tier.Medium ? 1f : 0.4f);
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max); a[(int)Mesh.ArrayType.Vertex] = v.ToArray(); a[(int)Mesh.ArrayType.Normal] = n.ToArray(); a[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); a[(int)Mesh.ArrayType.Color] = col.ToArray(); a[(int)Mesh.ArrayType.Index] = ix.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, mat); AddChild(new MeshInstance3D { Name = "Park", Mesh = m });
    }
    /// <summary>Corner posts and rails stand proud of the corrugated sides.</summary>
    void Rails(Solid s)
    {
        var t = Tints[s.Tint % Tints.Length] * 0.8f; t.A = 1; var k = new Vector2(4, s.Tint); const double e = 0.03, r = 0.07;
        void P(double x, double y, double z, double hx, double hy, double hz) => Box(new Solid(s.C + s.World(new(x, y, z)), new(hx, hy, hz), s.Yaw, Stuff.Container), t, k);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) P(x * (s.H.X - r + e), 0, z * (s.H.Z - r + e), r, s.H.Y + 0.01, r);
        foreach (int y in new[] { -1, 1 }) { foreach (int z in new[] { -1, 1 }) P(0, y * (s.H.Y - r + e * 0.4), z * (s.H.Z - r + e), s.H.X, r, r); foreach (int x in new[] { -1, 1 }) P(x * (s.H.X - r + e), y * (s.H.Y - r + e * 0.4), 0, r, r, s.H.Z); }
        foreach (double z in new[] { -0.75, -0.28, 0.28, 0.75 }) P(s.H.X + 0.03, 0, z * s.H.Z, 0.02, s.H.Y * 0.93, 0.02); // door rods
    }
    public void Next(int gate) { if (gate == shown || mat == null) return; shown = gate; mat.SetShaderParameter("next_gate", (float)gate); }
}
