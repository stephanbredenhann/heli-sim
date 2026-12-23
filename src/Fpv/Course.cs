using System; using System.Collections.Generic; using HeliSim.Physics;
namespace HeliSim.Fpv;

public enum Stuff { Concrete, Gate, Container, Wood, Barrel, Slab }
/// <summary>Upright box turned by Yaw. Half sizes in H.</summary>
public readonly record struct Solid(V3 C, V3 H, double Yaw, Stuff Kind, int Tint = 0)
{ public readonly double Cos = Math.Cos(Yaw), Sin = Math.Sin(Yaw); public V3 Local(V3 p) { double x = p.X - C.X, z = p.Z - C.Z; return new(Cos * x + Sin * z, p.Y - C.Y, -Sin * x + Cos * z); } public V3 World(V3 d) => new(Cos * d.X - Sin * d.Z, d.Y, Sin * d.X + Cos * d.Z); }
/// <summary>An opening to fly through. Heading 0 flies towards -Z, 90 degrees towards +X.</summary>
public readonly record struct Gate(V3 C, double Heading, double Wide, double High, int Look) { public V3 Dir => new(Math.Sin(Heading), 0, -Math.Cos(Heading)); public V3 Side => new(Math.Cos(Heading), 0, Math.Sin(Heading)); }

/// <summary>The FPV map as shapes: what you can hit, what blocks the video signal, and the gates in racing order.</summary>
public sealed class Course
{
    public readonly List<Solid> Solids = new(); public readonly List<Gate> Gates = new(); public V3 Start; public double StartYaw; const double D = Math.PI / 180, Cell = 6; readonly Dictionary<(int, int), List<int>> grid = new(); readonly List<int> near = new();

    public static Course Park()
    {
        var c = new Course { Start = new(-14, 0.12, -16), StartYaw = -90 * D };
        void G(double x, double z, double heading, double y = 0, double w = 2.6, double h = 2.2, int look = 0)
        {
            heading *= D; c.Gates.Add(new(new(x, y + h / 2, z), heading, w, h, look)); if (look == 9) return; const double t = 0.11; double yaw = heading; V3 s = new(Math.Cos(heading), 0, Math.Sin(heading));
            foreach (int k in new[] { -1, 1 }) { double leg = y + h + 2 * t; c.Add(new V3(x, leg / 2, z) + s * (k * (w / 2 + t)), new(t, leg / 2, t), yaw, Stuff.Gate, look); }
            c.Add(new(x, y + h + t, z), new(w / 2, t, t), yaw, Stuff.Gate, look); if (y > 0) c.Add(new(x, y - t, z), new(w / 2, t, t), yaw, Stuff.Gate, look);
        }
        G(0, -16, 90, 0, 5, 3, 1); G(28, -14, 98); G(52, -20, 90, 0, 3, 2.6, 9); G(76, -20, 90, 0, 3, 2.6, 9); G(87, -40, 0); G(68, -56, -90); G(40, -55.5, -90, 3.2); G(12, -55.5, -90, 0, 2.6, 2.4, 2); G(4.8, -55.5, -90, 0, 2.6, 2.4, 2); G(-22, -56, -98); G(-58, -44, 180, 0, 3, 3, 9); G(-40, -19, 80);
        for (int i = 1; i < 3; i++) c.Frame(12 - i * 2.4, -55.5, 90 * D, 2.6, 2.4, 2); // the tunnel between its two gates
        c.Ruin(52, -30, 24, 20); c.Containers(); c.Index(); return c;
    }
    void Add(V3 at, V3 half, double yaw, Stuff k, int tint = 0) => Solids.Add(new(at, half, yaw, k, tint));
    void Frame(double x, double z, double heading, double w, double h, int look) { const double t = 0.11; V3 s = new(Math.Cos(heading), 0, Math.Sin(heading)); foreach (int k in new[] { -1, 1 }) Add(new V3(x, h / 2 + t, z) + s * (k * (w / 2 + t)), new(t, h / 2 + t, t), heading, Stuff.Gate, look); Add(new(x, h + t, z), new(w / 2, t, t), heading, Stuff.Gate, look); }

    // a wall along X or Z made of boxes around its openings; openings are (from, to, sill, top)
    void Wall(bool alongX, double from, double to, double at, double y0, double y1, params (double A, double B, double Sill, double Top)[] holes)
    {
        const double t = 0.11; void P(double a, double b, double lo, double hi) { if (b - a < 0.02 || hi - lo < 0.02) return; V3 c = alongX ? new((a + b) / 2, (lo + hi) / 2, at) : new(at, (lo + hi) / 2, (a + b) / 2), h = alongX ? new((b - a) / 2, (hi - lo) / 2, t) : new(t, (hi - lo) / 2, (b - a) / 2); Add(c, h, 0, Stuff.Concrete); }
        double x = from; foreach (var o in holes) { P(x, o.A, y0, y1); P(o.A, o.B, y0, y0 + o.Sill); P(o.A, o.B, y0 + o.Top, y1); x = o.B; } P(x, to, y0, y1);
    }
    /// <summary>An unfinished concrete building: three floors on pillars, some walls, gaps in the slabs.</summary>
    void Ruin(double x0, double z0, double w, double d)
    {
        const double H = 3.5, S = 0.13; double x1 = x0 + w, z1 = z0 + d, zc = z0 + d / 2;
        Add(new((x0 + x1) / 2, -0.02, zc), new(w / 2 + 0.35, 0.06, d / 2 + 0.35), 0, Stuff.Slab, 1); // the floor
        for (int f = 1; f <= 3; f++)
        {   // slabs with an opening: a shaft through the middle of the lower two, a broken corner in the roof
            double y = f * H; void Slab(double a, double b, double c, double e) => Add(new((a + b) / 2, y, (c + e) / 2), new((b - a) / 2, S, (e - c) / 2), 0, Stuff.Slab);
            if (f < 3) { Slab(x0, x0 + 9, z0, z1); Slab(x0 + 14, x1, z0, z1); Slab(x0 + 9, x0 + 14, z0, zc - 2.5); Slab(x0 + 9, x0 + 14, zc + 2.5, z1); }
            else { Slab(x0, x0 + 16, z0, z1); Slab(x0 + 16, x1, zc - 2, z1); }
        }
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 3; j++) for (int f = 0; f < 3; f++) { double x = x0 + 0.3 + i * (w - 0.6) / 4, z = z0 + 0.3 + j * (d - 0.6) / 3; if (f == 2 && i == 4 && j == 0) continue; Add(new(x, f * H + (H - S) / 2, z), new(0.2, (H - S) / 2, 0.2), 0, Stuff.Concrete, 1); }
        double y1 = H - S, y2 = H + S, y3 = 2 * H - S, y4 = 2 * H + S, y5 = 3 * H - S;
        Wall(false, z0, z1, x0, 0, y1, (z0 + 2, z0 + 5.4, 0.9, 2.5), (zc - 1.5, zc + 1.5, 0, 2.6), (z1 - 5.4, z1 - 2, 0.9, 2.5)); Wall(false, z0, z1, x1, 0, y1, (zc - 1.5, zc + 1.5, 0, 2.6), (z1 - 5, z1 - 2, 0.9, 2.5));
        Wall(true, x0, x1, z0, 0, y1, (x0 + 2, x0 + 5, 0.9, 2.5), (x0 + 9.4, x0 + 13.6, 0, 2.8), (x0 + 18, x0 + 21, 0.9, 2.5)); Wall(true, x0, x0 + 12, z1, 0, y1, (x0 + 3, x0 + 6.5, 0.9, 2.5));
        Wall(false, z0, zc + 3, x0, y2, y3, (z0 + 2, z0 + 5.4, 0.9, 2.5), (zc - 1.5, zc + 1.5, 0.6, 2.7)); Wall(true, x0, x0 + 17, z0, y2, y3, (x0 + 2, x0 + 5, 0.9, 2.5), (x0 + 9.4, x0 + 13.6, 0.8, 2.6)); Wall(false, zc, z1, x1, y2, y3, (zc + 2, zc + 6, 0.7, 2.6));
        Wall(true, x0 + 11, x1, z1, y4, y5, (x0 + 13, x0 + 16, 0.9, 2.5), (x0 + 18, x0 + 21, 0.9, 2.5)); Wall(true, x0, x0 + 6, zc + 3.6, 0, y1, (x0 + 2, x0 + 3.6, 0, 2.2));
        // rubble and a leaning stack of blocks
        var r = new Random(12); for (int i = 0; i < 26; i++) { double a = 0.12 + 0.35 * r.NextDouble(), x = x1 - 7 * r.NextDouble() + 2, z = z0 - 2.5 + 5 * r.NextDouble(); if (Math.Abs(x - 87) < 3) continue; Add(new(x, a * 0.4, z), new(a, a * 0.5, a * (0.5 + 0.6 * r.NextDouble())), r.NextDouble() * 3, Stuff.Concrete, 2); }
    }
    void Containers()
    {   // two stacks with a slot between them, one laid across the top
        const double L = 3.05, W = 1.22, H = 1.3; void B(double x, double y, double z, double yaw, int tint) => Add(new(x, y + H, z), new(L, H, W), yaw * D, Stuff.Container, tint);
        B(-62.9, 0, -44, 90, 0); B(-62.9, 2 * H, -44, 90, 1); B(-55.1 + 2.1, 0, -44, 90, 2); B(-58, 4 * H, -45.2, 0, 3); B(-55.1 + 2.1, 2 * H, -44, 90, 4); B(-73, 0, -30, 20, 2); B(-72, 0, -34.6, 12, 0); B(-72.4, 2 * H, -32, 18, 1);
        foreach (var (x, z) in new[] { (30.0, -44.0), (24, -46), (18, -44), (-30, -40), (-34, -46), (-26, -36) }) Add(new(x, 0.44, z), new(0.29, 0.44, 0.29), 0, Stuff.Barrel, ((int)x & 2) / 2);
    }
    void Index() { for (int i = 0; i < Solids.Count; i++) { var s = Solids[i]; double r = Math.Sqrt(s.H.X * s.H.X + s.H.Z * s.H.Z), ex = Math.Abs(s.Cos) * s.H.X + Math.Abs(s.Sin) * s.H.Z, ez = Math.Abs(s.Sin) * s.H.X + Math.Abs(s.Cos) * s.H.Z; _ = r; for (int x = (int)Math.Floor((s.C.X - ex - 0.7) / Cell); x <= (int)Math.Floor((s.C.X + ex + 0.7) / Cell); x++) for (int z = (int)Math.Floor((s.C.Z - ez - 0.7) / Cell); z <= (int)Math.Floor((s.C.Z + ez + 0.7) / Cell); z++) { if (!grid.TryGetValue((x, z), out var l)) grid[(x, z)] = l = new(); l.Add(i); } } }

    /// <summary>Pick the solids close enough to touch this step. Hit() only looks at those.</summary>
    public void Gather(V3 p, double reach)
    {
        near.Clear(); if (!grid.TryGetValue(((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Z / Cell)), out var l)) return;
        foreach (int i in l) { var s = Solids[i]; V3 q = s.Local(p); if (Math.Abs(q.X) < s.H.X + reach && Math.Abs(q.Y) < s.H.Y + reach && Math.Abs(q.Z) < s.H.Z + reach) near.Add(i); }
    }
    public bool Hit(V3 p, out double depth, out V3 n)
    {
        depth = 0; n = V3.Up; foreach (int i in near)
        {
            var s = Solids[i]; V3 q = s.Local(p); double x = s.H.X - Math.Abs(q.X), y = s.H.Y - Math.Abs(q.Y), z = s.H.Z - Math.Abs(q.Z); if (x <= 0 || y <= 0 || z <= 0) continue;
            double m = Math.Min(x, Math.Min(y, z)); if (m <= depth) continue; depth = m; n = m == y ? new(0, Math.Sign(q.Y), 0) : m == x ? s.World(new(Math.Sign(q.X), 0, 0)) : s.World(new(0, 0, Math.Sign(q.Z)));
        }
        return depth > 0;
    }
    /// <summary>Top of whatever stands under this point, or a large negative number.</summary>
    public double Below(V3 p) { double best = -1e9; foreach (int i in near) { var s = Solids[i]; V3 q = s.Local(p); if (Math.Abs(q.X) < s.H.X && Math.Abs(q.Z) < s.H.Z && q.Y > 0) best = Math.Max(best, s.C.Y + s.H.Y); } return best; }
    /// <summary>Metres of solid the straight line from a to b passes through, by kind of material.</summary>
    public (double Concrete, double Steel) Through(V3 a, V3 b)
    {
        double con = 0, st = 0, len = (b - a).Length; if (len < 1e-6) return (0, 0);
        foreach (var s in Solids)
        {
            if (s.Kind is Stuff.Gate or Stuff.Barrel) continue; V3 p = s.Local(a), q = s.Local(b), d = q - p; double t0 = 0, t1 = 1;
            if (!Clip(p.X, d.X, s.H.X, ref t0, ref t1) || !Clip(p.Y, d.Y, s.H.Y, ref t0, ref t1) || !Clip(p.Z, d.Z, s.H.Z, ref t0, ref t1)) continue;
            double m = (t1 - t0) * len; if (s.Kind == Stuff.Container) st += m; else con += Math.Min(m, 1.2);
        }
        return (con, st);
    }
    static bool Clip(double p, double d, double h, ref double t0, ref double t1) { if (Math.Abs(d) < 1e-9) return Math.Abs(p) < h; double a = (-h - p) / d, b = (h - p) / d; if (a > b) (a, b) = (b, a); t0 = Math.Max(t0, a); t1 = Math.Min(t1, b); return t0 < t1; }
}

/// <summary>Gates in order, lap times, best lap.</summary>
public sealed class Race
{
    readonly Course c; public int Next { get; private set; } public int Laps { get; private set; } public double Lap { get; private set; } public double Last { get; private set; } public double Best; public bool Running { get; private set; } V3 was; bool has; public double SinceGate { get; private set; } = 99; public bool NewBest { get; private set; }
    public Race(Course course) { c = course; }
    public void Reset() { Next = 0; Lap = Last = 0; Laps = 0; Running = has = NewBest = false; SinceGate = 99; }
    /// <returns>1 when a gate was passed, 2 when a lap was completed</returns>
    public int Step(V3 p, double dt)
    {
        if (Running) Lap += dt; SinceGate += dt; V3 a = was; was = p; if (!has) { has = true; return 0; } var g = c.Gates[Next]; double d0 = V3.Dot(a - g.C, g.Dir), d1 = V3.Dot(p - g.C, g.Dir); if (d0 >= 0 || d1 < 0 || d1 - d0 > 5) return 0;
        V3 x = a + (p - a) * (-d0 / (d1 - d0)) - g.C; if (Math.Abs(V3.Dot(x, g.Side)) > g.Wide / 2 || Math.Abs(x.Y) > g.High / 2) return 0;
        SinceGate = 0; bool line = Next == 0; Next = (Next + 1) % c.Gates.Count; if (!line) return 1; if (!Running) { Running = true; Lap = 0; return 1; }
        Last = Lap; Lap = 0; Laps++; NewBest = Best <= 0 || Last < Best; if (NewBest) Best = Last; return 2;
    }
}
