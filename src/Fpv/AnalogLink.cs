using System; using HeliSim.Physics;
namespace HeliSim.Fpv;

/// <summary>The 5.8 GHz video link: transmitter power, both antennas, distance, what is in the way and reflections.
/// Gives the signal strength and what an analog receiver makes of it. No Godot types.</summary>
public sealed class AnalogLink
{
    /// <summary>dBm at the receiver, and 0..1 values for the picture.</summary>
    public double Dbm = -40, Noise, Ghost, Tear, Colour = 1, Lines; public bool Patch { get; private set; } public double Block { get; private set; }
    double slow, f1, f2, f3, hum, blockNow; Rng rng = new(4242); double ph1, ph2, ph3; public int Rssi => (int)Math.Round(100 * M.Clamp((Dbm + 95) / 45, 0, 1));
    // free space loss at 1 m, 5.8 GHz
    const double Loss1 = 47.7;
    /// <summary>A dipole-like doughnut: strong round the sides, weak off the ends. c = cosine of the angle to the axis.</summary>
    static double Doughnut(double c, bool circular) => circular ? 1.2 - 9 * Math.Pow(Math.Abs(c), 5) : 2.1 + 20 * Math.Log10(Math.Max(0.06, Math.Sqrt(Math.Max(0, 1 - c * c))));

    public void Reset() { slow = 0; blockNow = 0; }
    public void Step(double dt, QuadBuild b, V3 pos, Q4 att, V3 vel, V3 pilot, Course? course, Obstacle[] trees, double amps, double volts, double cells)
    {
        V3 d = pilot - pos; double r = Math.Max(1, d.Length); V3 dir = d * (1 / r), axis = att.Rotate(new V3(0, 0.94, 0.34)); bool circ = b.Antenna == 1; double c = V3.Dot(axis.Normalized(), dir);
        double tx = 10 * Math.Log10(QuadBuild.Powers[Math.Clamp(b.Vtx, 0, 3)]), gain = Doughnut(c, circ); V3 out0 = dir * -1;
        double omni = Doughnut(out0.Y, true) - (circ ? 0 : 3), off = Math.Acos(M.Clamp(-out0.Z / Math.Max(1e-6, out0.Length), -1, 1)), patch = 8 - 12 * Math.Pow(off / 0.68, 2) - (circ ? 0 : 3); patch = Math.Max(patch, -14); Patch = b.Goggles == 1 && patch > omni; double rx = Patch ? patch : omni;
        // walls, containers and tree crowns on the way; a little always comes round the edges
        var (con, st) = course?.Through(pos, pilot) ?? (0, 0); double block = Math.Min(24, con * 34 + st * 20), crowns = 0;
        foreach (var t in trees) { if (t.Top < 3.5) continue; double ex = t.X - pos.X, ez = t.Z - pos.Z, dx = d.X, dz = d.Z, l2 = dx * dx + dz * dz; if (l2 < 1) break; double k = (ex * dx + ez * dz) / l2; if (k is < 0 or > 1) continue; double qx = ex - k * dx, qz = ez - k * dz, w = 0.16 * t.Top + 0.6; if (qx * qx + qz * qz > w * w) continue; double y = pos.Y + k * d.Y; if (y < t.Top && y > 0.15 * t.Top) crowns += 6.5; }
        block += Math.Min(24, crowns); Block = block; blockNow += (block - blockNow) * Math.Min(1, dt * 22);
        // standing waves: the pattern rushes past at two peaks per wavelength of movement, 5.2 cm
        double v = vel.Length, rate = 2 * Math.PI * v / 0.052; ph1 = (ph1 + rate * 0.31 * dt) % 6283.1853; ph2 = (ph2 + rate * 0.113 * dt + 0.7 * dt) % 6283.1853; ph3 = (ph3 + rate * 0.043 * dt + 0.23 * dt) % 6283.1853; double low = M.Smooth(4, 0.4, pos.Y - 0), inside = M.Smooth(4, 22, blockNow);
        double refl = (0.10 + 0.22 * low + 0.45 * inside + 0.10 * M.Smooth(60, 250, r)) * (circ ? 0.55 : 1.25); double sum = 1 + refl * (0.5 * Math.Sin(ph1) + 0.55 * Math.Sin(ph2 + 1) + 0.6 * Math.Sin(ph3 + 2)) ; slow += (rng.Gauss() * 1.6 - slow) * dt * 2.5;
        Dbm = tx - Loss1 - 20 * Math.Log10(r) + gain + rx - blockNow - 9 /* cables, body, goggles */ + 20 * Math.Log10(Math.Max(0.05, sum)) + slow;
        // FM video: clean while strong, then sparkle, then colour goes, then sync
        double bad = M.Clamp((-68 - Dbm) / 26, 0, 1); f1 += (bad - f1) * Math.Min(1, dt * 60); Noise = 0.018 + 0.98 * Math.Pow(f1, 1.35); Colour = 1 - M.Smooth(-82, -88, Dbm) ; Tear = M.Smooth(-80, -92, Dbm); f2 += (refl * M.Smooth(-50, -76, Dbm) - f2) * Math.Min(1, dt * 12); Ghost = M.Clamp(f2 * (circ ? 0.8 : 1.4), 0, 0.6); _ = f3;
        // motor noise on the supply shows up as lines, unless a capacitor swallows it
        hum += (M.Clamp(amps / 90, 0, 1) * (b.Capacitor ? 0.05 : 0.75) + M.Smooth(3.35, 3.0, volts / Math.Max(1, cells)) * 0.5 - hum) * Math.Min(1, dt * 20); Lines = hum;
    }
}
