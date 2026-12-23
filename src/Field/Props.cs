using System;
using System.Collections.Generic;
using Godot;
using HeliSim.Field;

namespace HeliSim;

public partial class FlyingField
{
    const float FenceZ = 6.4f;
    static readonly Vector3 BarnPos = new(-62, 0, -112);
    static readonly Vector2[] Bales = { new(-31, -76), new(-24, -81), new(48, -78), new(57, -92), new(88, -74), new(-70, -83), new(12, -88) };

    static IEnumerable<float> FencePosts()
    {
        for (float x = 2.6f; x < 32; x += 2.45f) { yield return x; yield return -x; }
    }

    static readonly Color Wood = new("8a6f4e"), DarkWood = new("5d4833"), White = new("dcdcd6"), Orange = new("e2571c"),
        Steel = new("8d9398"), Roof = new("5b7a70"), Red = new("b3261e"), Hay = new("b79a54"), Concrete = new("a19d94");

    void BuildProps(Node3D parent)
    {
        var k = new MeshKit();
        // Safety fence: posts, top rail and three wires, open in front of the pilot.
        foreach (float x in FencePosts()) k.Box(new(x, 0.47f, FenceZ), new(0.07f, 0.95f, 0.07f), Wood);
        foreach (int s in stackalloc[] { -1, 1 })
        {
            k.Box(new(s * 17.3f, 0.93f, FenceZ), new(29.5f, 0.045f, 0.09f), Wood);
            for (int w = 1; w <= 3; w++) k.Box(new(s * 17.3f, 0.2f * w + 0.05f, FenceZ), new(29.4f, 0.006f, 0.006f), Steel);
            k.Box(new(s * 2.6f, 0.75f, FenceZ + 0.05f), new(0.42f, 0.3f, 0.015f), White);
            k.Box(new(s * 2.6f, 0.75f, FenceZ + 0.06f), new(0.32f, 0.06f, 0.012f), Red);
        }
        k.Box(new(0, 0.012f, 9), new(1.5f, 0.03f, 1.1f), Concrete);                       // pilot slab

        // Runway edge boards, corner cones, far marker flags.
        for (float x = -72; x <= 72.1f; x += 12) foreach (float z in stackalloc[] { -32.3f, -19.7f }) k.Box(new(x, 0.05f, z), new(1.1f, 0.09f, 0.2f), White);
        foreach (float x in stackalloc[] { -73.4f, 73.4f }) foreach (float z in stackalloc[] { -32.3f, -19.7f }) Cone(k, new(x, 0, z), 0.55f);
        foreach (float x in stackalloc[] { -2.6f, 2.6f }) foreach (float z in stackalloc[] { -2.6f, 2.6f }) Cone(k, new(x, 0, z), 0.16f);
        for (int i = -4; i <= 4; i++)
        {
            float x = i * 20, z = -52; k.Tube(new(x, 0, z), new(x, 1.9f, z), 0.018f, 0.015f, White, 6);
            k.Box(new(x + 0.24f, 1.68f, z), new(0.46f, 0.32f, 0.01f), i % 2 == 0 ? Orange : White);
        }
        // Old post-and-rail fence where the rough begins: a strong depth cue.
        for (float x = -96; x <= 96; x += 4)
        {
            k.Box(new(x, 0.55f, -60), new(0.11f, 1.2f, 0.11f), DarkWood, x);
            if (x < 96) foreach (float y in stackalloc[] { 0.5f, 0.95f }) k.Box(new(x + 2, y + Mathf.Sin(x) * 0.02f, -60.03f), new(4, 0.09f, 0.035f), DarkWood);
        }
        foreach (var b in Bales)
        {
            float y = (float)Height(b.X, b.Y), a = b.X * 1.7f; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.6f; var c = new Vector3(b.X, y + 0.62f, b.Y);
            k.Tube(c - d, c + d, 0.65f, 0.65f, Hay, 18);
        }
        Shelter(k); Barn(k);
        // Windsock mast.
        k.Tube(SockPos, SockPos + Vector3.Up * 4.25f, 0.035f, 0.022f, White, 8);
        k.Box(SockPos + Vector3.Up * 0.04f, new(0.5f, 0.08f, 0.5f), Concrete);

        var mat = Mat("props"); mat.SetShaderParameter("noise_tex", Tex("noise.png"));
        parent.AddChild(new MeshInstance3D { Name = "Props", Mesh = k.Build(mat) });
    }

    static void Cone(MeshKit k, Vector3 p, float h)
    {
        k.Box(p + new Vector3(0, h * 0.03f, 0), new(h * 0.75f, h * 0.06f, h * 0.75f), Orange);
        k.Tube(p, p + Vector3.Up * h * 0.45f, h * 0.27f, h * 0.17f, Orange, 12, false);
        k.Tube(p + Vector3.Up * h * 0.45f, p + Vector3.Up * h * 0.68f, h * 0.17f, h * 0.115f, White, 12, false);
        k.Tube(p + Vector3.Up * h * 0.68f, p + Vector3.Up * h, h * 0.115f, h * 0.04f, Orange, 12);
    }

    static void Table(MeshKit k, Vector3 p, float yaw)
    {
        var save = k.T; k.T = k.T * new Transform3D(new Basis(Vector3.Up, yaw), p);
        for (int i = -2; i <= 2; i++) k.Box(new(0, 0.74f, i * 0.15f), new(1.8f, 0.035f, 0.14f), Wood);
        foreach (int s in stackalloc[] { -1, 1 })
        {
            for (int i = 0; i < 2; i++) k.Box(new(0, 0.44f, s * (0.68f + i * 0.14f)), new(1.8f, 0.035f, 0.13f), Wood);
            k.Box(new(s * 0.65f, 0.41f, 0), new(0.07f, 0.09f, 1.6f), DarkWood);
            k.Tube(new(s * 0.65f, 0, 0.62f), new(s * 0.65f, 0.72f, 0.24f), 0.045f, 0.045f, DarkWood, 4);
            k.Tube(new(s * 0.65f, 0, -0.62f), new(s * 0.65f, 0.72f, -0.24f), 0.045f, 0.045f, DarkWood, 4);
        }
        k.T = save;
    }

    void Shelter(MeshKit k)
    {
        k.T = new Transform3D(Basis.Identity, ShelterPos);                                 // open side faces the field (-Z)
        k.Box(new(0, 0.03f, 0), new(7, 0.08f, 3.6f), Concrete);
        foreach (float x in stackalloc[] { -3.2f, 0, 3.2f })
        { k.Box(new(x, 1.3f, -1.5f), new(0.12f, 2.6f, 0.12f), DarkWood); k.Box(new(x, 1.1f, 1.5f), new(0.12f, 2.2f, 0.12f), DarkWood); }
        for (int i = 0; i < 12; i++) k.Box(new(0, 0.2f + i * 0.165f, 1.56f), new(6.5f, 0.15f, 0.03f), i % 2 == 0 ? Wood : Wood.Darkened(0.07f));
        for (int i = 0; i < 38; i++)
        {   // corrugated roof
            float x0 = -3.8f + i * 0.2f, x1 = x0 + 0.1f, x2 = x0 + 0.2f;
            Vector3 F(float x, float d) => new(x, 2.72f + d, -2.1f);
            Vector3 B(float x, float d) => new(x, 2.2f + d, 2.1f);
            k.Quad(B(x0, 0), B(x1, 0.04f), F(x1, 0.04f), F(x0, 0), Roof); k.Quad(B(x1, 0.04f), B(x2, 0), F(x2, 0), F(x1, 0.04f), Roof);
            k.Quad(F(x0, -0.01f), F(x2, -0.01f), B(x2, -0.01f), B(x0, -0.01f), Steel);
        }
        k.Box(new(0, 2.6f, -1.5f), new(6.6f, 0.14f, 0.1f), DarkWood); k.Box(new(0, 2.2f, 1.5f), new(6.6f, 0.14f, 0.1f), DarkWood);
        Table(k, new(-1.7f, 0.07f, 0), 0); Table(k, new(1.7f, 0.07f, 0.1f), 0.05f);
        k.Box(new(1.3f, 0.93f, 0.05f), new(0.42f, 0.22f, 0.24f), Red); k.Box(new(1.3f, 1.06f, 0.05f), new(0.2f, 0.03f, 0.04f), Steel);
        k.Box(new(-2.9f, 0.27f, 1.0f), new(0.62f, 0.4f, 0.38f), new Color("2f5d9b")); k.Box(new(-2.9f, 0.5f, 1.0f), new(0.64f, 0.06f, 0.4f), White);
        k.T = Transform3D.Identity;
        // Start-up benches beside the path.
        foreach (float x in stackalloc[] { -4.2f, -6.8f })
        {
            k.Box(new(x, 0.8f, 13), new(1.5f, 0.04f, 0.8f), Wood);
            foreach (int a in stackalloc[] { -1, 1 }) foreach (int b in stackalloc[] { -1, 1 }) k.Box(new(x + a * 0.68f, 0.4f, 13 + b * 0.34f), new(0.06f, 0.8f, 0.06f), DarkWood);
        }
    }

    void Barn(MeshKit k)
    {
        float y = (float)Height(BarnPos.X, BarnPos.Z) - 0.5f;
        k.T = new Transform3D(new Basis(Vector3.Up, 0.35f), new(BarnPos.X, y, BarnPos.Z));
        Color wall = new("7d2f27"), roof = new("6d7276"); const float L = 6.5f, W = 4, H = 4.2f, R = 7;
        k.Box(new(0, H / 2, 0), new(2 * L, H, 2 * W), wall);
        foreach (int s in stackalloc[] { -1, 1 })
        {
            var a = new Vector3(s * L, H, -W); var b = new Vector3(s * L, H, W); var t = new Vector3(s * L, R, 0);
            if (s > 0) k.Quad(b, a, t, t + new Vector3(0, 0, 0.001f), wall); else k.Quad(a, b, t + new Vector3(0, 0, 0.001f), t, wall);
        }
        float e = L + 0.4f; Vector3 r0 = new(-e, R + 0.1f, 0), r1 = new(e, R + 0.1f, 0);
        k.Quad(new(-e, H - 0.25f, W + 0.5f), new(e, H - 0.25f, W + 0.5f), r1, r0, roof);
        k.Quad(new(e, H - 0.25f, -W - 0.5f), new(-e, H - 0.25f, -W - 0.5f), r0, r1, roof);
        k.Box(new(0, 1.8f, W + 0.03f), new(3.4f, 3.5f, 0.06f), new Color("4b1d18"));
        foreach (float x in stackalloc[] { -1.72f, 0, 1.72f }) k.Box(new(x, 1.8f, W + 0.07f), new(0.12f, 3.5f, 0.06f), White);
        k.Box(new(0, 3.58f, W + 0.07f), new(3.56f, 0.12f, 0.06f), White);
        k.T = Transform3D.Identity;
    }

    void BuildSock(Node3D parent)
    {
        // Node chain: yaw pivot -> pitch pivot -> sock mesh pointing along -Z.
        _sock = new Node3D { Name = "Windsock", Position = SockPos + Vector3.Up * 4.1f }; parent.AddChild(_sock);
        var pitch = new Node3D(); _sock.AddChild(pitch);
        const int rings = 15, sides = 14; const float len = 1.7f;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        for (int r = 0; r < rings; r++)
            for (int e = 0; e < 2; e++)        // both ends of each band get their own colour
            {
                float t = (r + e) / (float)rings, rad = Mathf.Lerp(0.21f, 0.10f, t); Color col = r / 3 % 2 == 0 ? Orange : White; col.A = t;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.Tau / sides; Vector3 d = new(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add(d * rad + new Vector3(0, 0, -t * len - 0.05f)); n.Add(d); c.Add(col);
                }
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            { int o = r * 2 * (sides + 1) + s, p = o + sides + 1; idx.AddRange(new[] { o, p, o + 1, o + 1, p, p + 1 }); }
        var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v.ToArray(); arr[(int)Mesh.ArrayType.Normal] = n.ToArray();
        arr[(int)Mesh.ArrayType.Color] = c.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        _sockMat = Mat("windsock"); mesh.SurfaceSetMaterial(0, _sockMat);
        pitch.AddChild(new MeshInstance3D { Mesh = mesh, ExtraCullMargin = 0.5f });
    }
}
