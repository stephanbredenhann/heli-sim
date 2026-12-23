using System; using System.Linq; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Plan of the FPV park: buildings, containers, and the gates in order with the line that joins them. Pilot at the bottom, looking up the page.</summary>
public partial class TrackMap : Control
{
    readonly Course c; public TrackMap(Course course) { c = course; CustomMinimumSize = new Vector2(0, 236); MouseFilter = MouseFilterEnum.Ignore; } public TrackMap() : this(Course.Park()) { }
    public override void _Draw()
    {
        const float x0 = -84, x1 = 98, z0 = -72, z1 = 14; float k = Math.Min(Size.X / (x1 - x0), Size.Y / (z1 - z0)); var o = new Vector2((Size.X - k * (x1 - x0)) / 2, 0); Vector2 P(double x, double z) => o + new Vector2((float)x - x0, (float)z - z0) * k;
        DrawRect(new Rect2(P(-75, -32), new Vector2(150, 12) * k), Lcd.Ghost * new Color(1, 1, 1, 0.45f)); foreach (var s in c.Solids) { if (s.Kind is Stuff.Gate || s.H.Y < 0.3 && s.Kind != Stuff.Slab) continue; var q = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(e => { V3 w = s.C + s.World(new(e.Item1 * s.H.X, 0, e.Item2 * s.H.Z)); return P(w.X, w.Z); }).ToArray(); if (s.Kind == Stuff.Slab || s.Kind == Stuff.Container || s.H.X * k > 0.4 && s.H.Z * k > 0.4) DrawColoredPolygon(q, s.Kind == Stuff.Slab ? new Color(Lcd.Ghost, 0.55f) : s.Kind == Stuff.Container ? Lcd.Faded : Lcd.Ink); }
        var line = new Vector2[c.Gates.Count * 10 + 1]; for (int i = 0; i < c.Gates.Count; i++) { var a = c.Gates[i]; var b = c.Gates[(i + 1) % c.Gates.Count]; double d = (b.C - a.C).Length * 0.38; V3 p1 = a.C + a.Dir * d, p2 = b.C - b.Dir * d; for (int j = 0; j < 10; j++) { double t = j / 10.0, u = 1 - t; V3 p = a.C * (u * u * u) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + b.C * (t * t * t); line[i * 10 + j] = P(p.X, p.Z); } } line[^1] = line[0]; DrawPolyline(line, Lcd.Faded, 2, true);
        for (int i = 0; i < c.Gates.Count; i++)
        {
            var g = c.Gates[i]; Vector2 m = P(g.C.X, g.C.Z), s = new Vector2((float)g.Side.X, (float)g.Side.Z), f = new((float)g.Dir.X, (float)g.Dir.Z); DrawLine(m - s * 6, m + s * 6, i == 0 ? Lcd.Tag : Lcd.Ink, 4, true); DrawColoredPolygon(new[] { m + f * 9, m + f * 3 + s * 4, m + f * 3 - s * 4 }, i == 0 ? Lcd.Tag : Lcd.Ink);
            string n = $"{i + 1}"; bool up = g.C.Z < -40; if (i is 7) continue; var at = m + new Vector2(Lcd.Semi.GetStringSize(n, HorizontalAlignment.Left, -1, 17).X * -0.5f, up ? -9 : 24); DrawString(Lcd.Semi, at, n, HorizontalAlignment.Left, -1, 17, i == 0 ? Lcd.Tag : Lcd.Ink);
        }
        var me = P(0, 9); DrawCircle(me, 4, Lcd.Ink); DrawString(Lcd.Medium, me + new Vector2(8, 6), "You", HorizontalAlignment.Left, -1, 17, Lcd.Ink);
    }
}
