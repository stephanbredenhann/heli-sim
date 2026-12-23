using System; using HeliSim.Physics;
namespace HeliSim.Fpv;

/// <summary>Flies laps through the gates with the same sticks a pilot has. For tests, demos and films.</summary>
public sealed class AutoPilot
{
    readonly Course c; /// <summary>Top speed in m/s on the straights.</summary>
    public double Pace = 11; public AutoPilot(Course course) { c = course; }
    static double Invert(BfTune t, int axis, double rate) { double lo = 0, hi = 1, a = Math.Abs(rate); for (int i = 0; i < 14; i++) { double m = (lo + hi) / 2; if (t.Rate(axis, m) < a) lo = m; else hi = m; } return Math.Sign(rate) * hi; }
    double iT;
    public Controls Fly(Quad q, int next)
    {
        var g = c.Gates[next]; var prev = c.Gates[(next + c.Gates.Count - 1) % c.Gates.Count]; var after = c.Gates[(next + 1) % c.Gates.Count]; V3 to = g.C - q.Pos; double along = V3.Dot(to, g.Dir), side = V3.Dot(to, g.Side);
        // aim at a point on the gate's own line, further out while still off to one side
        double lead = M.Clamp(Math.Abs(side) * 1.5 + 1.2, 1.2, 14); V3 aim = along > lead * 0.6 ? g.C - g.Dir * Math.Min(lead, Math.Max(0, along - 1)) : along > 0 ? g.C + g.Dir * 1.5 : g.C - g.Dir * 9 + g.Side * (side > 0 ? -5 : 5); V3 d = aim - q.Pos; double flat = Math.Sqrt(d.X * d.X + d.Z * d.Z);
        double turn = Math.Acos(M.Clamp(V3.Dot(g.Dir, after.Dir), -1, 1)), speed = Math.Min(Pace, 11) * (1 - 0.35 * turn / Math.PI * (along < 14 ? 1 : 0)); if (Math.Abs(side) > 3 && along < 8) speed *= 0.6;
        // on a straight, open up and brake in time for the gate
        double off = Math.Abs(side) / Math.Max(4, along), fast = Math.Min(Pace, Math.Sqrt(speed * speed + 2 * 6.5 * Math.Max(0, along - 5))); if (q.Speed > 3) off += 1 - V3.Dot(q.Vel, d) / (q.Speed * Math.Max(0.1, d.Length)); speed += Math.Max(0, fast - speed) * M.Clamp(1.15 - 2.2 * off, 0, 1); V3 vWant = d * (speed / Math.Max(1.5, flat)); if (vWant.Length > speed) vWant *= speed / vWant.Length;
        vWant.Y = M.Clamp((aim.Y - q.Pos.Y) * 2.2, -4, 5); V3 a = (vWant - q.Vel) * 2.6; double lim = 13; double ah = Math.Sqrt(a.X * a.X + a.Z * a.Z); if (ah > lim) { a.X *= lim / ah; a.Z *= lim / ah; } iT = M.Clamp(iT + (vWant.Y - q.Vel.Y) * 0.0006, -2, 3); V3 thrust = new(a.X + q.Vel.X * 0.25, M.Clamp((vWant.Y - q.Vel.Y) * 5 + iT, -6, 14) + M.G, a.Z + q.Vel.Z * 0.25);
        V3 zb = thrust.Normalized(), up = q.Up, err = q.Att.Unrotate(V3.Cross(up, zb)); if (V3.Dot(up, zb) < 0) err = err.Normalized(); V3 want = err * 9; double heading = Math.Atan2(q.Vel.X * 0.6 + d.X, -(q.Vel.Z * 0.6 + d.Z)), dy = Math.IEEERemainder(heading - q.Yaw, 2 * Math.PI); want += q.Att.Unrotate(V3.Up) * (-M.Clamp(dy * 3.5, -4, 4));
        double duty = q.DutyFor(thrust.Length * q.C.Mass / 4) * (1 + 0.010 * q.Speed); int acro = Math.Max(0, Array.IndexOf(q.T.Modes, FlightMode.Acro));
        return new Controls { FlightMode = acro, Elevator = Invert(q.T, 0, -want.X), Aileron = Invert(q.T, 2, -want.Z), Rudder = Invert(q.T, 1, -want.Y), Collective = M.Clamp((duty - q.T.Idle) / (1 - q.T.Idle), 0, 1) * 2 - 1 };
    }
}
