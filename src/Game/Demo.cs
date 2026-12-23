using System; using System.Collections.Generic; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Scripted pilot for tests and screenshots: hover, circuit, flips, auto(rotation), crash.</summary>
public sealed class Demo
{
    bool flipping, inverted, rolling;
    readonly string what; double I = 0.2; public Demo(string w) { what = w; }
    public void Fly(Heli h, ref Controls u)
    {
        double t = h.Time; u.FlightMode = 1; u.SelfLevel = true; u.ThrottleHold = false; u.Aileron = u.Elevator = u.Rudder = 0;
        if (h.HeadRpm < 0.9 * h.C.HeadSpeeds[1] && h.OnGround && !h.Crashed) { u.Collective = -0.2; return; }
        V3 want = what == "circuit" ? new V3(22 * Math.Sin(t * 0.42), 7, -20 + 9 * Math.Sin(t * 0.84)) : new V3(0, 2.2, 0);
        if (what == "flips") want.Y = 18;
        double e = Math.Clamp(want.Y - h.Origin.Y, -2, 2), v = h.Vel.Y; I = Math.Clamp(I + (e - v) * 0.0008, -0.8, 0.8); u.Collective = Math.Clamp(I + (e - v) * 0.25, -1, 1);
        V3 ev = h.Att.Unrotate(new V3((want.X - h.Pos.X) * 0.8 - h.Vel.X, 0, (want.Z - h.Pos.Z) * 0.8 - h.Vel.Z)); u.Aileron = Math.Clamp(ev.X * 0.16, -0.7, 0.7) + 0.05; u.Elevator = Math.Clamp(-ev.Z * 0.16, -0.7, 0.7);
        if (what == "circuit" && h.Vel.Length > 3) { V3 d = h.Att.Unrotate(h.Vel); u.Rudder = Math.Clamp(Math.Atan2(d.X, -d.Z) * 0.8, -0.5, 0.5); }
        if (what == "flips")
        {
            // Commit through inverted, then recover upright before climbing for the next flip.
            double up = h.Att.Rotate(V3.Up).Y;
            if (!flipping && h.Origin.Y > 16 && up > 0.95 && Math.Abs(h.W.X) < 0.4) flipping = true;
            if (flipping && up < -0.9) inverted = true;
            if (inverted && up > 0.75) { flipping = inverted = false; I = 0.25; }
            if (flipping) { u.SelfLevel = false; u.Elevator = -0.8; u.Aileron = 0; u.Collective = 0.45 * up; }
        }
        if (what == "crash" && (rolling || h.Origin.Y > 1.8))
        {
            rolling = true; u.SelfLevel = false; u.Aileron = 0.8; u.Collective = 0.25;
        }
    }
}
