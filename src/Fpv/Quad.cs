using System; using HeliSim.Physics;
namespace HeliSim.Fpv;

/// <summary>Racing drone: four motors on one battery, props that lose bite with speed, a Betaflight-style
/// controller with airmode, bumps and breakages. 1 kHz, no Godot types.</summary>
public sealed class Quad
{
    public const double Dt = 0.001; public readonly QuadConfig C; public IWorld World; public Course? Course; public readonly Wind Wind = new();
    public V3 Pos, Vel, W, Accel, WindNow; public Q4 Att = Q4.Identity; public double Time, ChargeUsed, Volts, Amps, ImpactSpeed, HardHit;
    /// <summary>Motors: rear right, front right, rear left, front left, as Betaflight numbers them.</summary>
    public readonly double[] Omega = new double[4], Angle = new double[4], Duty = new double[4]; public readonly bool[] PropGone = new bool[4];
    public bool OnGround, Broken, Endless = true, Crashes = true; public string Why = ""; public bool Armed { get; private set; } public double Throttle { get; private set; } public FlightMode Now { get; private set; } = FlightMode.Angle;
    static readonly double[] SX = { 1, 1, -1, -1 }, SZ = { 1, -1, 1, -1 }, Spin = { -1, 1, 1, -1 }; double Dir(int i) => T.PropsOut ? -Spin[i] : Spin[i]; // about +Y
    readonly V3[] pts; readonly V3[] anchor; readonly bool[] touch; Rng rng = new(77); V3 iTerm, dFilt, lastGyro; double holdY, iY, washT; readonly double[] emfLag = new double[1]; double gust;

    public Quad(QuadConfig c, IWorld w)
    {
        C = c; World = w; Refit(); double a = c.Ax, z = c.Az, r = c.D * 0.42;
        pts = new V3[] { new(a, -0.0155, z), new(a, -0.0155, -z), new(-a, -0.0155, z), new(-a, -0.0155, -z), new(0, -0.012, 0.06), new(0, -0.012, -0.06), new(0, 0.045, -a * 0.8), new(0, 0.052, 0.02), new(a, 0.028, z), new(a, 0.028, -z), new(-a, 0.028, z), new(-a, 0.028, -z), new(a + r, 0.02, z + r * 0.4), new(a + r * 0.4, 0.02, -z - r), new(-a - r, 0.02, z + r * 0.4), new(-a - r * 0.4, 0.02, -z - r) };
        anchor = new V3[pts.Length]; touch = new bool[pts.Length]; Reset(V3.Zero, 0);
    }
    /// <summary>Take over changed controller settings, in flight too.</summary>
    public void Refit() => T = C.B.Bf.Compile();
    public void Reset(V3 at, double yaw)
    {
        sx = sy = sz = lostFor = lastThr = thrMove = 0; lastWant = wantLag = gyroF = ffLag = V3.Zero; Rescuing = SignalLost = false; frozen = new Controls { ThrottleHold = true };
        Att = Q4.AxisAngle(V3.Up, yaw); Pos = new V3(at.X, World.Height(at.X, at.Z) + at.Y + 0.0158, at.Z); Vel = W = Accel = iTerm = dFilt = lastGyro = V3.Zero; Array.Clear(Omega); Array.Clear(Duty); Array.Clear(PropGone); Array.Clear(touch);
        Time = ChargeUsed = Amps = ImpactSpeed = HardHit = iY = gust = 0; Volts = Emf; Broken = Armed = false; OnGround = true; Why = ""; holdY = Pos.Y; Home = Pos;
    }
    public void PlaceInAir(V3 at, double yaw) { Reset(V3.Zero, yaw); Pos = at; holdY = at.Y; OnGround = false; Armed = true; double w = HoverOmega; for (int i = 0; i < 4; i++) Omega[i] = w; }
    double HoverOmega => 2 * Math.PI * Math.Sqrt(C.Weight / 4 / (C.Ct * M.Rho * Math.Pow(C.D, 4)));
    public double Soc => Math.Max(0, 1 - ChargeUsed / C.Ah); double Emf => C.Cells * (Soc > 0.1 ? 3.68 + 0.47 * Soc * Soc : 3.0 + 6.8 * Soc);
    public double Altitude => Pos.Y - World.Height(Pos.X, Pos.Z); public double Speed => Vel.Length; public V3 Up => Att.Rotate(V3.Up); public V3 Forward => Att.Rotate(new V3(0, 0, -1));
    public double Yaw { get { var f = Forward; return Math.Atan2(f.X, -f.Z); } }
    /// <summary>Lying on its back and still: the props can flip it upright, as "turtle mode" does.</summary>
    public bool Turtled => !Broken && Up.Y < 0.35 && Vel.Length < 0.8 && Near(0.35); bool Near(double h) => Pos.Y - Floor(Pos) < h;
    double Floor(V3 p) { double g = World.Height(p.X, p.Z); return Course == null ? g : Math.Max(g, Course.Below(p)); }
    public bool Flip() { if (!Turtled) return false; double y = Yaw; Pos += V3.Up * 0.16; Att = Q4.AxisAngle(V3.Up, -y); W = Vel = V3.Zero; iTerm = V3.Zero; return true; }

    Controls frozen;
    public void Step(in Controls sent)
    {
        const double dt = Dt; Time += dt; var b = C.B; WindNow = Wind.Step(dt, Math.Max(0.1, Altitude)); Controls u = sent;
        // no signal: hold the last sticks for a moment, then do what failsafe says
        if (SignalLost) { lostFor += dt; u = frozen; if (lostFor > 1.5) { if (T.Failsafe == 0) u.ThrottleHold = true; else { u.Aileron = u.Elevator = u.Rudder = 0; u.Collective = -0.5; } } } else { lostFor = 0; frozen = sent; }
        bool stage2 = lostFor > 1.5; var mode = T.Modes[Math.Clamp(u.FlightMode, 0, 2)]; if (stage2 && T.Failsafe == 1) mode = FlightMode.AltHold; bool rescue = (u.Rescue && !stage2 && T.RescueOnKey || stage2 && T.Failsafe == 2) && Armed && !Turtled;
        if (rescue && !Rescuing) homeY = Altitude; Rescuing = rescue; if (rescue) mode = FlightMode.GpsRescue; if (mode != Now) { holdY = Pos.Y; iY = 0; } Now = mode; if (u.Rescue && Turtled) Flip();
        bool want = !u.ThrottleHold && !Broken && (Endless || Soc > 0); if (want && !Armed && u.Collective > (Now == FlightMode.AltHold ? 0.15 : -0.7) && OnGround) want = false; // the throttle has to be down to arm
        if (want && !Armed) { iTerm = V3.Zero; iY = 0; if (OnGround) Home = Pos; } Armed = want; Controller(u, b, dt);

        // --- motors and props
        V3 air = Att.Unrotate(Vel - WindNow), force = V3.Zero, moment = V3.Zero; double kv = M.Rad(C.M1.Kv), emf = Emf, total = 0, J = C.PropInertia, volts = Volts; double d4 = Math.Pow(C.D, 4), d5 = d4 * C.D, limit = Endless ? 1 : M.Clamp(0.1 + 0.9 * (emf / C.Cells - 3) / 0.34, 0.1, 1);
        double vh = Math.Sqrt(C.Weight / 4 / (2 * M.Rho * Math.PI * C.D * C.D / 4)); double sink = -air.Y, side = Math.Sqrt(air.X * air.X + air.Z * air.Z); // descending into its own wash
        double wash = M.Smooth(0.25, 1.0, sink / vh) * (1 - M.Smooth(1.6, 2.6, sink / vh)) * (1 - M.Smooth(0.5, 1.4, side / vh)); double ground = Pos.Y - Floor(Pos);
        for (int i = 0; i < 4; i++)
        {
            double w = Omega[i], I = 0; if (Armed) I = M.Clamp((Duty[i] * volts - w / kv) / C.M1.R, -12, C.M1.MaxAmps * limit); total += I * Duty[i];
            double n = w / (2 * Math.PI), T = 0, Q = 0; V3 r = new(SX[i] * C.Ax, 0.022, SZ[i] * C.Az), v = air + V3.Cross(W, r);
            if (!PropGone[i])
            {
                double j = n > 1 ? v.Y / (n * C.D) : 0, edge = Math.Sqrt(v.X * v.X + v.Z * v.Z), bite = M.Clamp(1 - j / C.J0, -0.4, 1.35), adv = n > 1 ? Math.Min(1, edge / (n * C.D * Math.PI)) : 0;
                double up = 1 + 1.6 * adv * adv + (ground < 2 * C.D ? 0.18 * Math.Exp(-2.2 * ground / C.D) : 0); noise[i] += (rng.Gauss() * 1.9 - noise[i]) * dt * 38;
                T = C.Ct * M.Rho * n * n * d4 * bite * up * (1 - 0.13 * wash + 1.15 * wash * noise[i]); Q = C.Cq * M.Rho * n * n * d5 * (0.32 + 0.68 * Math.Max(0.1, bite));
                double drag = 0.0000132 * w * (C.D / 0.127); force += new V3(-v.X * drag, T, -v.Z * drag); V3 f = new(-v.X * drag, T, -v.Z * drag); moment += V3.Cross(r, f);
            }
            double motor = I / kv - Math.Sign(I) * 0; double friction = 0.0009 * M.Smooth(0, 60, w); double acc = (motor - Q - friction) / J; Omega[i] = Math.Max(0, w + acc * dt); moment += V3.Up * (-Dir(i) * (motor - friction)); Angle[i] = (Angle[i] + Dir(i) * Omega[i] * dt) % (2 * Math.PI);
            moment += V3.Cross(W, V3.Up * (Dir(i) * J * w)) * -1;
        }
        Amps = Math.Max(0, total) + 0.6; Volts += (emf - Amps * C.PackR - Volts) * Math.Min(1, dt / 0.0025); if (!Endless) ChargeUsed = Math.Min(C.Ah, ChargeUsed + Amps * dt / 3600);

        double sp = air.Length; force += new V3(-C.DragArea.X * air.X, -C.DragArea.Y * air.Y, -C.DragArea.Z * air.Z) * (0.5 * M.Rho * sp * 1.1); moment -= new V3(W.X * Math.Abs(W.X), W.Y * Math.Abs(W.Y), W.Z * Math.Abs(W.Z)) * (2.2e-6 * Math.Pow(C.Frame / 0.25, 4)) + W * 2.0e-4 * (C.Frame / 0.25);
        V3 F = Att.Rotate(force) + new V3(0, -C.Weight, 0); Contacts(ref F, ref moment, dt);
        Accel = F * (1 / C.Mass); Vel += Accel * dt; Pos += Vel * dt; V3 In = C.Inertia, L = new(In.X * W.X, In.Y * W.Y, In.Z * W.Z), m = moment - V3.Cross(W, L); W += new V3(m.X / In.X, m.Y / In.Y, m.Z / In.Z) * dt; double wl = W.Length; if (wl > 70) W *= 70 / wl; Att = Att.Integrate(W, dt);
        if (!Pos.Finite || !W.Finite) { Reset(V3.Zero, 0); Broken = true; Why = "simulation fault"; }
    }
    readonly double[] noise = new double[4];

    double sx, sy, sz, thrLag; V3 lastWant, wantLag, gyroF; readonly double[] cmd = new double[4]; double lostFor, homeY; public bool Rescuing { get; private set; } public double SignalLostFor => lostFor; public bool SignalLost;
    /// <summary>Where GPS rescue flies to: the last place it was armed.</summary>
    public V3 Home; public BfTune T = null!; double lastThr, thrMove;
    /// <summary>Share of full motor needed for this thrust per motor, standing still.</summary>
    public double DutyFor(double thrust) { double n2 = Math.Max(0, thrust) / (C.Ct * M.Rho * Math.Pow(C.D, 4)), w = 2 * Math.PI * Math.Sqrt(n2), kv = M.Rad(C.M1.Kv), I = C.Cq * M.Rho * n2 * Math.Pow(C.D, 5) * kv; return (w / kv + I * C.M1.R) / Math.Max(3, Volts); }
    static double Dead(double x, double d) => d <= 0 ? x : Math.Abs(x) <= d ? 0 : Math.Sign(x) * (Math.Abs(x) - d) / (1 - d);

    void Controller(in Controls u, QuadBuild b, double dt)
    {
        double ks = Math.Min(1, dt * 2 * Math.PI * T.Smooth); sx += (Dead(u.Elevator, T.Dead) - sx) * ks; sz += (Dead(u.Aileron, T.Dead) - sz) * ks; sy += (Dead(u.Rudder, T.YawDead) - sy) * ks;
        double thr = T.Throttle(M.Clamp(0.5 + 0.5 * u.Collective, 0, 1)), lx = sx, lz = sz, climb = 0; V3 up = Att.Unrotate(V3.Up), want; bool hold = Now is FlightMode.AltHold or FlightMode.GpsRescue;
        V3 acro = new(-T.Rate(0, sx), -T.Rate(1, sy), -T.Rate(2, sz));
        if (Now == FlightMode.GpsRescue)
        {   // climb, fly home, come down, disarm on touch
            V3 to = Home - Pos; to.Y = 0; double far = to.Length; double goalY = far > 6 ? Math.Max(homeY, T.RescueHeight) + Home.Y : Home.Y - 1; double vy = M.Clamp((goalY - Pos.Y) * 0.7, far < 6 ? -(0.7 + 0.12 * Math.Max(0, Pos.Y - Home.Y)) : -3, 4); climb = Math.Abs(vy) < 0.02 ? 0.021 : vy;
            V3 v = to * Math.Min(0.6, 9 / Math.Max(far, 1e-3)); if (far > 6 && Pos.Y < goalY - 4) v = V3.Zero; V3 e = v - new V3(Vel.X, 0, Vel.Z); double yw = Yaw, f = e.X * Math.Sin(yw) - e.Z * Math.Cos(yw), r = e.X * Math.Cos(yw) + e.Z * Math.Sin(yw); lx = M.Clamp(f * 0.10, -0.6, 0.6); lz = M.Clamp(r * 0.10, -0.6, 0.6); acro.Y = far > 8 ? -M.Clamp(Math.IEEERemainder(Math.Atan2(to.X, -to.Z) - yw, 2 * Math.PI) * 2, -2, 2) : 0;
        }
        if (Now == FlightMode.Acro) want = acro;
        else
        {   // turn the drone until the sky is where the stick asks for it
            double tx = lx * T.AngleLimit, tz = lz * T.AngleLimit, tl = Math.Sqrt(tx * tx + tz * tz), lim = Math.Min(T.AngleLimit, hold ? 0.75 : 1.4); if (tl > lim) { tx *= lim / tl; tz *= lim / tl; }
            V3 goal = new V3(-Math.Tan(tz), 1, Math.Tan(tx)).Normalized(), err0 = V3.Cross(goal, up); double s = err0.Length, ang = Math.Atan2(s, V3.Dot(goal, up)); V3 level = s > 1e-6 ? err0 * (ang / s) : V3.Zero; if (s <= 1e-6 && up.Y < 0) level = V3.Back * 3;
            double k = Now == FlightMode.Horizon ? T.Horizon : T.Level; V3 lv = level * k; double cap = 9; if (lv.Length > cap) lv *= cap / lv.Length; want = lv + up * acro.Y;
            if (Now == FlightMode.Horizon) { double mix = M.Clamp(1 - Math.Max(Math.Abs(sx), Math.Abs(sz)) / T.HorizonLimit, 0, 1) * (up.Y < 0 ? 0.5 : 1); V3 l2 = V3.Cross(new V3(0, 1, 0), up) * (k * mix); want = acro + l2 * 1.0; }
        }
        if (hold && Armed)
        {   // stick centre holds height, the ends climb and sink
            if (Now == FlightMode.AltHold) climb = Math.Abs(u.Collective) < 0.08 ? 0 : (u.Collective - Math.Sign(u.Collective) * 0.08) / 0.92 * (u.Collective > 0 ? 5 : 3);
            if (OnGround && climb <= 0) { holdY = Pos.Y; iY = -0.1; } else if (climb != 0) holdY = Pos.Y + M.Clamp(Vel.Y, -4, 4) * 0.25;
            double vWant = climb != 0 ? climb : M.Clamp((holdY - Pos.Y) * 2.2, -2, 3), e = vWant - Vel.Y; iY = M.Clamp(iY + e * 0.035 * dt, -0.2, 0.2); thr = OnGround && climb <= 0 ? 0 : M.Clamp((DutyFor(C.Weight / 4 * M.Clamp(1 + e * 0.42, 0.25, 2.6) / Math.Max(0.5, Up.Y)) + iY - T.Idle) / (1 - T.Idle), 0, 0.95);
        }
        Throttle = Armed ? thr : 0; thrMove += ((thr - lastThr) / dt - thrMove) * dt * 60; lastThr = thr;
        // gyro with motor noise, then the filters and the delay they bring
        double buzz = 0.02 + (T.Notch ? 0.05 : 0.30) * thr; V3 gyro = W + new V3(rng.Gauss(), rng.Gauss(), rng.Gauss()) * buzz; gyroF += (gyro - gyroF) * Math.Min(1, dt * 2 * Math.PI * T.GyroLpf); V3 err = want - gyroF, raw = (gyroF - lastGyro) * (1 / dt); lastGyro = gyroF; dFilt += (raw - dFilt) * Math.Min(1, dt * 2 * Math.PI * T.DLpf);
        V3 ff = (want - lastWant) * (1 / dt); lastWant = want; ffLag += (ff - ffLag) * Math.Min(1, dt * 90); wantLag += (want - wantLag) * Math.Min(1, dt * 2 * Math.PI * 12);
        // shares of full motor per rad/s for this airframe
        double authority = 4 * C.Full0 * C.Ax, px = 27 * C.Inertia.X / authority, pz = 27 * C.Inertia.Z / authority, py = 0.030, kd = 0.0165; bool sitting = OnGround && thr < 0.08 && Now != FlightMode.GpsRescue, limp = !T.Air && thr < 0.04;
        double boost = 1 + 2.2 * T.AntiGravity * M.Smooth(1, 6, Math.Abs(thrMove)); double Rx(double w, double l) => T.Relax ? M.Clamp(1 - Math.Abs(w - l) / (45 * M.Deg), 0, 1) : 1;
        if (sitting || !Armed || limp) iTerm *= 1 - 6 * dt; else iTerm = new V3(M.Clamp(iTerm.X + err.X * px * T.I.X * 4.5 * boost * Rx(want.X, wantLag.X) * dt, -0.3, 0.3), M.Clamp(iTerm.Y + err.Y * py * T.I.Y * 3 * Rx(want.Y, wantLag.Y) * dt, -0.3, 0.3), M.Clamp(iTerm.Z + err.Z * pz * T.I.Z * 4.5 * boost * Rx(want.Z, wantLag.Z) * dt, -0.3, 0.3));
        double slope = 1 / M.Clamp(1 + T.Linear / 0.6 * (0.42 + 1.25 * thr - 1), 0.35, 1.8), tpa = 1 - T.Tpa * M.Clamp((thr - T.TpaFrom) / Math.Max(0.05, 1 - T.TpaFrom), 0, 1) * 0.6;
        double ex = (err.X * T.P.X - dFilt.X * kd * T.D.X * tpa + ffLag.X * 0.011 * T.F.X) * px * slope + iTerm.X, ez = (err.Z * T.P.Z - dFilt.Z * kd * T.D.Z * tpa + ffLag.Z * 0.011 * T.F.Z) * pz * slope + iTerm.Z, ey = M.Clamp((err.Y * T.P.Y + ffLag.Y * 0.004 * T.F.Y) * py * slope + iTerm.Y, -0.4, 0.4); double calm = limp ? 0 : sitting ? 0.25 : 1; ex *= calm; ey *= calm; ez *= calm;
        double lo = 1, hi = 0; for (int i = 0; i < 4; i++) { cmd[i] = -ex * SZ[i] + ez * SX[i] - ey * Dir(i); lo = Math.Min(lo, cmd[i]); hi = Math.Max(hi, cmd[i]); }
        double span = hi - lo, sc = span > 1 ? 1 / span : 1, baseT = T.Idle + thr * (1 - T.Idle); baseT = T.Air || hold ? M.Clamp(baseT, -lo * sc, Math.Max(-lo * sc, 1 - hi * sc)) : Math.Min(baseT, 1 - hi * sc); // air mode: attitude first, the throttle makes room
        for (int i = 0; i < 4; i++) Duty[i] = Armed ? M.Clamp(baseT + cmd[i] * sc, T.Idle, 1) * T.MotorLimit : 0; _ = b;
    }
    V3 ffLag;

    void Contacts(ref V3 F, ref V3 moment, double dt)
    {
        OnGround = false; double k = 1500 * C.Mass / 0.5, c = 11 * C.Mass / 0.5, worst = 0; Course?.Gather(Pos, 0.6);
        for (int i = 0; i < pts.Length; i++)
        {
            V3 rb = pts[i], p = Pos + Att.Rotate(rb); double pen = World.Height(p.X, p.Z) - p.Y; V3 n = V3.Up; if (Course != null && Course.Hit(p, out double cp, out V3 cn) && cp > pen) { pen = cp; n = cn; }
            if (pen <= 0) { foreach (var o in World.Obstacles) { double dx = p.X - o.X, dz = p.Z - o.Z, q = dx * dx + dz * dz; if (q < o.Radius * o.Radius && p.Y < o.Top) { double l = Math.Max(1e-6, Math.Sqrt(q)); pen = o.Radius - l; n = new(dx / l, 0, dz / l); break; } } }
            if (pen <= 0) { touch[i] = false; continue; }
            V3 v = Vel + Att.Rotate(V3.Cross(W, rb)); double vn = V3.Dot(v, n); if (!touch[i]) { touch[i] = true; anchor[i] = p; worst = Math.Max(worst, -vn); int tip = i - 12; if (tip >= 0 && Omega[tip] > 300 && n.Y < 0.7) { Omega[tip] *= 0.55; W += new V3(rng.Gauss(), rng.Gauss(), rng.Gauss()) * 1.6; } }
            if (n.Y > 0.6) OnGround = true; double fn = Math.Min(Math.Max(0, k * pen - c * vn * Math.Min(1, pen / 0.001)), C.Weight * 160); V3 vt = v - n * vn, slip = anchor[i] - p; slip -= n * V3.Dot(slip, n); V3 ft = slip * (k * 0.5) - vt * (c * 0.6); double mu = 0.55, l2 = ft.Length; if (l2 > mu * fn) { ft *= mu * fn / Math.Max(l2, 1e-9); anchor[i] = p; }
            V3 f = n * fn + ft; F += f; moment += V3.Cross(rb, Att.Unrotate(f));
        }
        if (worst > 0.4) { ImpactSpeed = Math.Max(ImpactSpeed, worst); HardHit = Math.Max(HardHit, worst); } if (!Crashes || Broken || worst < 7) return;
        int gone = worst > 11 ? 2 : 1; for (int j = 0, s = (int)(rng.Next() * 4); j < gone; j++) PropGone[(s + j) % 4] = true; Broken = true; Why = worst > 11 ? "Smashed at speed" : "Broken prop";
    }
}
