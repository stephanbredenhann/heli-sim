using System;
namespace HeliSim.Physics;

/// <summary>Main rotor: blade elements around the azimuth, a tip-path plane that precesses like the
/// gyroscope it is, coupled to the airframe through the head dampers, and lagged induced flow.</summary>
public sealed class Rotor
{
    const int NPsi = 12, NR = 5;
    static readonly double[] Cos = new double[NPsi], Sin = new double[NPsi];
    static Rotor() { for (int i = 0; i < NPsi; i++) { double a = (i + 0.5) * 2 * Math.PI / NPsi; Cos[i] = Math.Cos(a); Sin[i] = Math.Sin(a); } }

    public const double Spin = -1; // clockwise from above
    readonly HeliConfig c; readonly double area, dr; Rng rng = new(0x9E3779B97F4A7C15);
    public double Omega, Vi, Thrust, Torque, Vrs, StallFrac; public V3 DiscWorld = V3.Up;
    double noise, noiseX, noiseZ;
    public V3 Force, HubMoment;   // body frame results

    public Rotor(HeliConfig cfg) { c = cfg; area = Math.PI * c.R * c.R; dr = (c.R * 0.975 - c.RootCut) / NR; }
    public void Reset(V3 up) { Omega = 0; Vi = 0; DiscWorld = up; Thrust = Torque = Vrs = noise = noiseX = noiseZ = 0; }

    /// <summary>Flap response rate, rad/s of disc tilt per rad of cyclic.</summary>
    public double FollowRate => M.Rho * 5.7 * c.Chord * 2 * Math.Pow(c.R, 4) * Omega / 16 / c.RotorInertia;
    /// <summary>Swash phase angle that cancels the cross-coupling of a stiff head.</summary>
    public double Phase => Omega < 20 ? 0 : Math.Atan(c.HubStiffness / Math.Max(1e-6, FollowRate * c.RotorInertia * Omega));

    /// <param name="vHub">hub velocity through the air, body frame</param>
    /// <param name="sx">swash plane tilt as the X and Z parts of its normal, body frame</param>
    /// <param name="height">hub height above the ground</param>
    public void Step(double dt, in Q4 att, V3 vHub, double coll, double sx, double sz, double height, double cosTilt)
    {
        V3 n = att.Unrotate(DiscWorld);
        V3 e1 = new V3(1 - n.X * n.X, -n.X * n.Y, -n.X * n.Z).Normalized(), e2 = V3.Cross(n, e1);
        double vn = V3.Dot(vHub, n), v1 = V3.Dot(vHub, e1), v2 = V3.Dot(vHub, e2), vt = Math.Sqrt(v1 * v1 + v2 * v2);

        // inflow is stronger at the trailing side of the disc in forward flight
        double skew = vt / Math.Max(0.5, Math.Abs(vn + Vi) + 0.5 * vt), kx = Math.Min(1.1, 0.9 * skew);
        double g1 = vt > 0.1 ? -kx * v1 / vt : 0, g2 = vt > 0.1 ? -kx * v2 / vt : 0;
        g1 += noiseX; g2 += noiseZ;

        double T = 0, Q = 0, F1 = 0, F2 = 0, M1 = 0, M2 = 0, stalled = 0;
        double dx = sx - n.X / Math.Max(0.2, n.Y), dz = sz - n.Z / Math.Max(0.2, n.Y);
        double w = 0.5 * M.Rho * c.Chord * dr * 2 / NPsi;
        for (int i = 0; i < NPsi; i++)
        {
            double cs = Cos[i], sn = Sin[i];
            double tx = Spin * (-e1.X * sn + e2.X * cs), tz = Spin * (-e1.Z * sn + e2.Z * cs);
            double th = coll - (dx * tx + dz * tz), st = Math.Sin(th), ct = Math.Cos(th);
            double vtan = Spin * (-v1 * sn + v2 * cs), g = g1 * cs + g2 * sn, sum = 0, sumM = 0;
            for (int k = 0; k < NR; k++)
            {
                double r = c.RootCut + (k + 0.5) * dr;
                double ut = Omega * r + vtan, up = vn + (Vi + noise) * (1 + g * r / c.R) * (0.55 + 0.68 * r / c.R);
                double u2 = ut * ut + up * up; if (u2 < 1e-6) continue;
                double inv = 1 / Math.Sqrt(u2), sp = up * inv, cp = ut * inv;
                Airfoil.Eval(st * cp - ct * sp, ct * cp + st * sp, c.BladeCd0, c.BladeClMax, out double cl, out double cd);
                double q = w * u2, fn = q * (cl * cp - cd * sp), ft = q * (cl * sp + cd * cp);
                sum += ft; T += fn; Q += r * ft; sumM += r * fn;
                if (Math.Abs(cl) < Math.Abs(5.7 * (st * cp - ct * sp)) * 0.8) stalled += 1;
            }
            M1 += sn * sumM; M2 -= cs * sumM;
            F1 -= Spin * -sn * sum; F2 -= Spin * cs * sum;
        }
        Thrust = T; Torque = Q; StallFrac = stalled / (NPsi * NR);
        Inflow(dt, T, vn, vt, height, cosTilt);

        // disc precession: S*H*ndot + D*(n x ndot) = moment on the disc (aero + dampers)
        V3 yb = V3.Up, spring = V3.Cross(n, yb) * Stiffness(n);
        V3 mom = e1 * M1 + e2 * M2 + spring;
        double H = c.RotorInertia * Math.Max(Omega, 25), D = FollowRate * c.RotorInertia + 0.02 * c.HubStiffness / 25;
        V3 nd = (mom * (Spin * H) - V3.Cross(n, mom) * D) * (1 / (H * H + D * D));
        nd = nd - n * V3.Dot(n, nd);
        DiscWorld = (DiscWorld + att.Rotate(nd) * dt).Normalized();
        // dampers bottom out; a stopped rotor just sits on the mast
        n = att.Unrotate(DiscWorld);
        double tilt = Math.Sqrt(n.X * n.X + n.Z * n.Z), max = 0.02 + 0.13 * M.Smooth(10, 60, Omega);
        if (tilt > max || n.Y < 0) { double s = max / Math.Max(tilt, 1e-9); n = new V3(n.X * s, Math.Sqrt(1 - max * max), n.Z * s); DiscWorld = att.Rotate(n); }

        Force = n * T + e1 * F1 + e2 * F2;
        HubMoment = V3.Cross(yb, n) * Stiffness(n);
    }

    /// <summary>Dampers stiffen as they bottom out, so the stop loads the airframe too.</summary>
    double Stiffness(V3 n) { double e = Math.Max(0, Math.Sqrt(n.X * n.X + n.Z * n.Z) - 0.09) / 0.06; return c.HubStiffness * (1 + 6 * e * e); }

    void Inflow(double dt, double T, double vn, double vt, double height, double cosTilt)
    {
        double sgn = T < 0 ? -1 : 1, vh = Math.Sqrt(Math.Abs(T) / (2 * M.Rho * area));
        double target = 0; Vrs = 0;
        if (vh > 0.02)
        {
            double x = M.Clamp(sgn * vn / vh, -20, 20), mu = M.Clamp(vt / vh, 0, 40), vi;
            const double kappa = 1.12;
            double hi = x <= -2 ? -x / 2 : 2.5, lo = 0;
            for (int i = 0; i < 12; i++) { double m = 0.5 * (lo + hi), f = m * Math.Sqrt(mu * mu + (x + m) * (x + m)); if (f < 1) lo = m; else hi = m; }
            vi = kappa * 0.5 * (lo + hi);
            if (x < 0 && x > -2)
            {   // vortex ring and turbulent wake states: momentum theory fails, use the measured curve
                double e = 1.12 + x * (-1.125 + x * (-1.372 + x * (-1.718 + x * -0.655)));
                double wAx = 1 - M.Smooth(0.5, 1.1, mu); vi += (e - vi) * wAx;
                Vrs = wAx * M.Smooth(-0.35, -0.75, x) * (1 - M.Smooth(-1.35, -1.9, x));
                vi *= 1 + 0.22 * Vrs;
            }
            // ground effect
            double z = Math.Max(height, 0.3 * c.R) / c.R;
            if (z < 3 && cosTilt * sgn > 0) vi *= 1 - Math.Min(0.45, cosTilt * sgn / (16 * z * z) * 1.6 / (1 + 0.6 * mu * mu));
            target = sgn * vi * vh;
        }
        double tau = 0.21 * c.R / Math.Max(0.5, vh) * 1.2 / (1 + 0.5 * vt / Math.Max(0.5, vh));
        Vi += (target - Vi) * Math.Min(1, dt / Math.Max(0.004, tau));
        // vortex ring is rough: slow random flow through and across the disc
        double k = Math.Min(1, dt * 14), a = Vrs * vh, s2 = Math.Sqrt(2 / Math.Max(k, 1e-6));
        noise += (rng.Gauss() * s2 * 0.18 * a - noise) * k; noiseX += (rng.Gauss() * s2 * 0.16 * Vrs - noiseX) * k; noiseZ += (rng.Gauss() * s2 * 0.16 * Vrs - noiseZ) * k;
    }
}

/// <summary>Tail rotor: one radial pass, axial inflow with momentum balance. Positive thrust pushes the tail to -X.</summary>
public sealed class TailRotor
{
    readonly HeliConfig c; public double Vi, Thrust, Torque;
    public TailRotor(HeliConfig cfg) { c = cfg; }
    /// <param name="vAxial">speed of the hub toward the thrust direction; positive unloads the blades</param>
    public void Step(double dt, double omega, double pitch, double vAxial, double vEdge)
    {
        const int N = 4; double dr = (c.TailR * 0.97 - c.TailRoot) / N, T = 0, Q = 0, st = Math.Sin(pitch), ct = Math.Cos(pitch);
        double w = 0.5 * M.Rho * c.TailChord * dr * 2;
        for (int k = 0; k < N; k++)
        {
            double r = c.TailRoot + (k + 0.5) * dr, ut = Math.Sqrt(omega * r * omega * r + 0.5 * vEdge * vEdge), up = vAxial + Vi;
            double u2 = ut * ut + up * up; if (u2 < 1e-6) continue;
            double inv = 1 / Math.Sqrt(u2), sp = up * inv, cp = ut * inv;
            Airfoil.Eval(st * cp - ct * sp, ct * cp + st * sp, 0.018, c.TailClMax, out double cl, out double cd);
            T += w * u2 * (cl * cp - cd * sp); Q += r * w * u2 * (cl * sp + cd * cp);
        }
        T *= omega / (omega + 5); Thrust = T; Torque = Q;
        double A = Math.PI * c.TailR * c.TailR, mass = 2 * M.Rho * A * Math.Sqrt(vEdge * vEdge + (vAxial + Vi) * (vAxial + Vi) + 1);
        Vi += (1.15 * T / mass - Vi) * Math.Min(1, dt / 0.012);
    }
}
