using System;
using System.Collections.Generic;
using Godot;

namespace HeliSim.Field;

/// <summary>Collects simple solids into one vertex-coloured mesh, so all static props cost one draw call.</summary>
sealed class MeshKit
{
    readonly List<Vector3> _v = new(); readonly List<Vector3> _n = new();
    readonly List<Color> _c = new(); readonly List<int> _i = new();
    public Transform3D T = Transform3D.Identity;

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) // counter-clockwise seen from outside
    {
        Vector3 n = (T.Basis * (b - a).Cross(d - a)).Normalized(); int o = _v.Count;
        foreach (var p in stackalloc[] { a, b, c, d }) { _v.Add(T * p); _n.Add(n); _c.Add(col); }
        _i.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 });   // Godot front faces wind clockwise
    }

    public void Box(Vector3 centre, Vector3 size, Color col, float yaw = 0)
    {
        var save = T; T = T * new Transform3D(new Basis(Vector3.Up, yaw), centre); Vector3 h = size / 2;
        Vector3 P(int x, int y, int z) => new(x * h.X, y * h.Y, z * h.Z);
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), col);
        Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), col);
        Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), col);
        Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), col);
        Quad(P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), P(-1, 1, -1), col);
        Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), col);
        T = save;
    }

    /// <summary>Tapered cylinder between two points, optionally capped.</summary>
    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Color col, int sides = 8, bool caps = true)
    {
        Vector3 ax = (b - a).Normalized(), s = Mathf.Abs(ax.Y) > 0.9f ? Vector3.Right : Vector3.Up;
        Vector3 u = ax.Cross(s).Normalized(), w = ax.Cross(u); int o = _v.Count; Color lc = col;
        for (int i = 0; i <= sides; i++)
        {
            float t = i * Mathf.Tau / sides; Vector3 r = u * Mathf.Cos(t) + w * Mathf.Sin(t);
            _v.Add(T * (a + r * ra)); _v.Add(T * (b + r * rb));
            Vector3 n = (T.Basis * r).Normalized(); _n.Add(n); _n.Add(n); _c.Add(lc); _c.Add(lc);
        }
        for (int i = 0; i < sides; i++)
        { int k = o + i * 2; _i.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
        if (!caps) return;
        for (int e = 0; e < 2; e++)
        {
            Vector3 p = e == 0 ? a : b, n = e == 0 ? -ax : ax; float r = e == 0 ? ra : rb; int c = _v.Count;
            _v.Add(T * p); _n.Add((T.Basis * n).Normalized()); _c.Add(lc);
            for (int i = 0; i <= sides; i++)
            {
                float t = i * Mathf.Tau / sides; _v.Add(T * (p + (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r));
                _n.Add((T.Basis * n).Normalized()); _c.Add(lc);
            }
            for (int i = 1; i <= sides; i++)
                _i.AddRange(e == 0 ? new[] { c, c + i, c + i + 1 } : new[] { c, c + i + 1, c + i });
        }
    }

    public ArrayMesh Build(Material m)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = _v.ToArray(); a[(int)Mesh.ArrayType.Normal] = _n.ToArray();
        a[(int)Mesh.ArrayType.Color] = _c.ToArray(); a[(int)Mesh.ArrayType.Index] = _i.ToArray();
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        mesh.SurfaceSetMaterial(0, m); return mesh;
    }
}
