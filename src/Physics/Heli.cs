using System;
using HeliSim.Fbl;
namespace HeliSim.Physics;

public struct Controls
{
    public double Aileron, Elevator, Rudder, Collective; // -1..1: right, forward, nose right, up
    public int FlightMode;   // 0 normal, 1 idle-up 1, 2 idle-up 2
    public bool ThrottleHold, SelfLevel;
    /// <summary>0..1 from a throttle channel. 0 = not driven by a channel: ThrottleHold and FlightMode decide alone.</summary>
    public double Throttle;
    public bool Rescue;
}

/// <summary>Aids and rules the game lays over the flight controller's own settings (Fc.Tune).</summary>
public sealed class Tuning
{
    /// <summary>Multiplies the controller's rates and collective: 1 = exactly as set up in the controller.</summary>
    public double RateScale = 1, CollectiveScale = 1;
    /// <summary>Replaces the controller's cyclic expo when 0 or more. Leave at -1 once expo is set in the controller or the radio.</summary>
    public double Expo = -1;
    public bool InfiniteBattery = true, Crashes = true;
}

public sealed class Heli
{
    public const double Dt = 0.001;
    public readonly HeliConfig C; public readonly Rotor Main; public readonly TailRotor Tail; public readonly FlightController Fc;
    public readonly Wind Wind = new(); public readonly Tuning Tune = new(); public IWorld World;

    // state: Pos is the centre of gravity in the world, W is in the body frame
    public V3 Pos, Vel, W; public Q4 Att = Q4.Identity;
    public double MainAngle, TailAngle, Collective, SwashX, SwashZ, TailPitch;
    public double ChargeUsed, Volts, Amps, TargetRpm, TailOmega;
    /// <summary>What has gone wrong, if anything. Set through Fail, cleared by Reset.</summary>
    public Fault Fault; public double FaultAt; Controls lastGood; int jammed; double jamAt;
    public bool Crashed, BladesGone, OnGround; public string CrashReason = ""; public double ImpactSpeed;
    public V3 WindNow, Accel; public double Time;

    double sX, sZ, tail; FcOutputs cmd; readonly FcOutputs[] line = new FcOutputs[16]; int tick; // servo signal delay line
    readonly V3[] anchor; readonly bool[] touching; readonly double[] lastPen;
    readonly V3[] points;

    public Heli(HeliConfig c, IWorld world)
    {
        C = c; World = world; Main = new Rotor(c); Tail = new TailRotor(c); Fc = new FlightController(c);
        points = new V3[c.Skids.Length + c.Body.Length];
        c.Skids.CopyTo(points, 0); c.Body.CopyTo(points, c.Skids.Length);
        anchor = new V3[points.Length]; touching = new bool[points.Length]; lastPen = new double[points.Length];
        Reset(V3.Zero, 0);
    }

    /// <summary>Model origin (skid-bottom plane on the mast axis) in the world.</summary>
    public V3 Origin => Pos - Att.Rotate(C.Cg);
    public double HeadRpm => M.Rpm(Main.Omega);
    public double Altitude => Origin.Y - World.Height(Pos.X, Pos.Z);
    public double Capacity => C.CapacityAh; 

    /// <param name="ground">where to put the skids; Y is ignored</param>
    /// <param name="heading">radians about +Y</param>
    public void Reset(V3 ground, double heading)
    {
        Att = Q4.AxisAngle(V3.Up, heading); double sag = C.Mass * M.G / (4 * C.ContactK);
        Pos = new V3(ground.X, World.Height(ground.X, ground.Z) - sag, ground.Z) + Att.Rotate(C.Cg);
        Vel = W = Accel = V3.Zero; Main.Reset(Att.Rotate(V3.Up)); Tail.Vi = Tail.Thrust = Tail.Torque = 0;
        Fault = Fault.None; FaultAt = 0; TailOmega = 0; Fc.Reset(); sX = sZ = tail = 0; cmd = default; Array.Clear(line); tick = 0; Collective = SwashX = SwashZ = TailPitch = 0;
        ChargeUsed = Amps = 0; Volts = C.CellCount * 4.15; Crashed = BladesGone = false; CrashReason = ""; ImpactSpeed = 0;
        Array.Clear(touching); OnGround = true; Time = 0;
    }

    /// <summary>Start in the air at speed, for tests and practice drills.</summary>
    public void PlaceInAir(V3 origin, double heading, double rpm)
    {
        Reset(origin, heading); Pos = origin + Att.Rotate(C.Cg); Main.Omega = M.Rad(rpm); TailOmega = Main.Omega * C.TailGear; Fc.StartRunning(Main.Omega); OnGround = false; Main.Vi = 1.12 * Math.Sqrt(C.Mass * M.G / (2 * M.Rho * Math.PI * C.R * C.R));
    }

    /// <summary>Break something, now. It stays broken until Reset.</summary>
    public void Fail(Fault f, int servo = 0)
    {
        if (Crashed || f == Fault.None) return; Fault = f; FaultAt = Time; jammed = Math.Abs(servo) % 3; jamAt = Arm(jammed); ImpactSpeed = 0;
    }
    /// <summary>Seconds a signal dropout lasts.</summary>
    public const double Dropout = 1.6;
    /// <summary>The receiver hears nothing right now.</summary>
    public bool SignalLost => Fault == Fault.Signal && Time - FaultAt < Dropout;
    // three swash servos, 120 degrees apart; each arm carries collective plus its share of the tilt
    static readonly double[] ArmX = { 0, -0.8660254, 0.8660254 }, ArmZ = { -1, 0.5, 0.5 };
    double Arm(int i) => Collective + ArmX[i] * SwashX + ArmZ[i] * SwashZ;

    public void Step(in Controls sent)
    {
        const double dt = Dt; Time += dt; Controls u = sent; if (SignalLost) u = lastGood; else lastGood = u;
        V3 upB = Att.Unrotate(V3.Up);
        double ground = World.Height(Pos.X, Pos.Z), agl = Pos.Y - ground;
        WindNow = Wind.Step(dt, agl);
        V3 air = Att.Unrotate(Vel - WindNow);

        Control(u, upB, dt);
        double motorTorque = Drive(dt, out double tailLoad);

        // --- main rotor
        V3 hub = C.Hub - C.Cg; V3 force = V3.Zero, moment = V3.Zero;
        if (!BladesGone)
        {
            V3 discUp = Main.DiscWorld;
            Main.Step(dt, Att, air + V3.Cross(W, hub), Collective, SwashX, SwashZ, agl + Att.Rotate(hub).Y, discUp.Y);
            force += Main.Force; moment += V3.Cross(hub, Main.Force) + Main.HubMoment;
            double shaft = motorTorque - tailLoad;
            Main.Omega = Math.Max(0, Main.Omega + (shaft - Main.Torque * (Main.Omega > 1 ? 1 : 0) - 0.004 * C.Mass * M.Smooth(0, 5, Main.Omega)) / C.RotorInertia * dt);
            moment += V3.Up * (-Rotor.Spin * shaft);
        }
        else { Main.Omega *= 1 - 3 * dt; Main.Vi = Main.Thrust = Main.Torque = Main.Vrs = Tail.Thrust = Tail.Torque = 0; }

        // --- tail rotor, driven from the main shaft for as long as the belt or tube holds
        if (Fault == Fault.TailDrive && !BladesGone) TailOmega = Math.Max(0, TailOmega - (Math.Max(0, Tail.Torque) / (1.2 * C.RotorInertia * Math.Pow(C.TailR / C.R, 4)) + 6) * dt); else TailOmega = Main.Omega * C.TailGear;
        V3 th = C.TailHub - C.Cg, vt = air + V3.Cross(W, th);
        if (!BladesGone)
        {
            Tail.Step(dt, TailOmega, TailPitch, -vt.X, Math.Sqrt(vt.Y * vt.Y + vt.Z * vt.Z));
            V3 f = new(-Tail.Thrust, 0, 0); force += f; moment += V3.Cross(th, f) - V3.Right * Tail.Torque; // the tail rotor's own drag twists the boom, felt as pitch
        }

        // --- airframe drag and fin; the front half of the body sits in the downwash
        V3 cp = C.Cp - C.Cg, vb = air + V3.Cross(W, cp); vb.Y += 0.8 * Main.Vi;
        double sp = vb.Length; V3 d = new V3(-C.DragArea.X * vb.X, -C.DragArea.Y * vb.Y, -C.DragArea.Z * vb.Z) * (0.5 * M.Rho * sp);
        force += d; moment += V3.Cross(cp, d);
        V3 fp = C.FinPos - C.Cg, vf = air + V3.Cross(W, fp); double fs = Math.Sqrt(vf.X * vf.X + vf.Z * vf.Z);
        if (fs > 0.1) { V3 f = new(-0.5 * M.Rho * C.FinArea * fs * vf.X * 2.2, 0, 0); force += f; moment += V3.Cross(fp, f); }
        moment -= new V3(W.X * Math.Abs(W.X) * C.Inertia.X, W.Y * Math.Abs(W.Y) * C.Inertia.Y, W.Z * Math.Abs(W.Z) * C.Inertia.Z) * 0.02;

        // --- ground and obstacles
        V3 worldForce = Att.Rotate(force) + new V3(0, -C.Mass * M.G, 0);
        Contacts(ref worldForce, ref moment, dt);
        if (!BladesGone) BladeStrike(agl);

        // --- integrate
        Accel = worldForce * (1 / C.Mass); Vel += Accel * dt; Pos += Vel * dt;
        V3 I = C.Inertia, Iw = new(I.X * W.X, I.Y * W.Y, I.Z * W.Z), a = moment - V3.Cross(W, Iw);
        W += new V3(a.X / I.X, a.Y / I.Y, a.Z / I.Z) * dt;
        double wl = W.Length; if (wl > 60) W *= 60 / wl;
        Att = Att.Integrate(W, dt);
        MainAngle = (MainAngle + Rotor.Spin * Main.Omega * dt) % (2 * Math.PI);
        TailAngle = (TailAngle + TailOmega * dt) % (2 * Math.PI);
        if (!Pos.Finite || !W.Finite || !Main.DiscWorld.Finite || Pos.Y < ground - 5) { Crash("simulation fault"); Vel = W = V3.Zero; Pos = new V3(0, 1, 0); Att = Q4.Identity; Main.Reset(V3.Up); }
    }

    /// <summary>Run the flight controller, then let the servos and linkages do what they can with it.</summary>
    void Control(in Controls u, V3 upB, double dt)
    {
        Fc.RateScale = Tune.RateScale; Fc.CollectiveScale = Tune.CollectiveScale; Fc.ExpoOverride = Tune.Expo;
        var s = new FcSensors { Gyro = W, Up = upB, HeadSpeed = Main.Omega, OnGround = OnGround, Thrust = Main.Thrust, FollowRate = Main.FollowRate, SwashPhase = Main.Phase, TailInflow = Tail.Vi, BladeRatio = Main.Omega * C.Gear / (M.Rad(C.Kv) * Emf) };
        cmd = line[++tick & 15] = Fc.Step(u, s, dt); FcOutputs cyc = line[(tick - C.CyclicDelay) & 15], yaw = line[(tick - C.TailDelay) & 15]; TargetRpm = M.Rpm(Fc.TargetHeadSpeed);
        double tx = cyc.SwashX, tz = cyc.SwashZ, l = Math.Sqrt(tx * tx + tz * tz); if (l > C.MaxCyclic) { tx *= C.MaxCyclic / l; tz *= C.MaxCyclic / l; }
        double ds = C.ServoSpeed * dt, k = Math.Min(1, dt / 0.010);
        sX += (tx - sX) * k; sZ += (tz - sZ) * k; SwashX = M.Toward(SwashX, sX, ds); SwashZ = M.Toward(SwashZ, sZ, ds);
        Collective = M.Toward(Collective, Collective + (M.Clamp(cyc.Collective, -C.MaxCollective, C.MaxCollective) - Collective) * k, ds);
        if (Fault == Fault.SwashServo)
        {   // one arm stays where it stopped, the other two still go where they are told
            double a = 0, x = 0, z = 0; for (int i = 0; i < 3; i++) { double h = i == jammed ? jamAt : Arm(i); a += h / 3; x += h * ArmX[i] * 2 / 3; z += h * ArmZ[i] * 2 / 3; }
            Collective = a; SwashX = x; SwashZ = z;
        }
        tail += (M.Clamp(yaw.TailPitch, -C.TailPitchMin, C.TailPitchMax) - tail) * Math.Min(1, dt / 0.006);
        if (Fault != Fault.TailServo) TailPitch = M.Toward(TailPitch, tail, C.TailServoSpeed * dt);
    }

    /// <summary>Battery voltage at rest.</summary>
    double Emf { get { double soc = 1 - ChargeUsed / C.CapacityAh; return (C.CellCount - (Fault == Fault.Cell ? Math.Max(1, Math.Round(C.CellCount * 0.36)) : 0)) * (soc > 0.1 ? 3.68 + 0.47 * soc * soc : 3.0 + 6.8 * Math.Max(0, soc)); } }

    /// <summary>Battery and brushless motor behind a one-way bearing. Returns torque at the main shaft.</summary>
    double Drive(double dt, out double tailLoad)
    {
        tailLoad = Fault == Fault.TailDrive ? 0 : Math.Max(0, Tail.Torque) * C.TailGear * 1.05;
        double emf = Emf, kv = M.Rad(C.Kv), wm = Main.Omega * C.Gear, duty = Crashed || BladesGone || Fault == Fault.Motor ? 0 : M.Clamp(cmd.Duty, 0, 1);
        // Limit current as the pack falls below 3.34 V/cell. At zero charge
        // disconnect the motor, leaving the drivetrain free to autorotate.
        if (!Tune.InfiniteBattery && ChargeUsed >= Capacity) duty = 0;
        if (duty <= 0) { Amps = 0; Volts = emf; return 0; }
        double limit = Tune.InfiniteBattery ? 1 : M.Clamp(0.1 + 0.9 * (emf / C.CellCount - 3) / 0.34, 0.1, 1);
        double res = C.MotorR, batt = C.BatteryR > 0 ? C.BatteryR : C.MotorR * 0.45; if (Fault == Fault.Cell) { res += 1.5 * batt; batt *= 2.5; } // a dying cell is mostly resistance
        double I = M.Clamp((duty * emf - wm / kv) / res, 0, C.MaxCurrent * limit);
        if (duty * emf < wm / kv) I = 0;
        Amps = I * duty; Volts = emf - Amps * batt;
        if (!Tune.InfiniteBattery) ChargeUsed = Math.Min(C.CapacityAh, ChargeUsed + Amps * dt / 3600);
        return Math.Max(0, I - C.IdleCurrent) / kv * C.Gear * 0.93;
    }

    void Contacts(ref V3 F, ref V3 moment, double dt)
    {
        OnGround = false; double worst = 0; bool bodyHit = false; string what = "";
        for (int i = 0; i < points.Length; i++)
        {
            bool skid = i < C.Skids.Length;
            V3 rb = points[i] - C.Cg, p = Pos + Att.Rotate(rb), v = Vel + Att.Rotate(V3.Cross(W, rb));
            double gy = World.Height(p.X, p.Z), pen = gy - p.Y;
            if (pen <= 0) { touching[i] = false; lastPen[i] = 0; continue; }
            const double h = 0.15;
            V3 n = new V3(World.Height(p.X - h, p.Z) - World.Height(p.X + h, p.Z), 2 * h, World.Height(p.X, p.Z - h) - World.Height(p.X, p.Z + h)).Normalized();
            if (!touching[i]) { touching[i] = true; anchor[i] = p; double sink = -V3.Dot(v, n); if (sink > worst) worst = sink; if (!skid && sink > 0.8) { bodyHit = true; what = i == C.Skids.Length ? "nose hit the ground" : i < C.Skids.Length + 3 ? "tail hit the ground" : "body hit the ground"; } }
            if (skid) OnGround = true;
            double vn = V3.Dot(v, n), fn = Math.Max(0, C.ContactK * pen * n.Y - C.ContactC * vn * Math.Min(1, pen / 0.002));
            fn = Math.Min(fn, C.Mass * M.G * 40);
            // stick-slip friction on grass
            V3 vtan = v - n * vn, slip = anchor[i] - p; slip -= n * V3.Dot(slip, n);
            V3 ft = slip * (C.ContactK * 0.7) - vtan * (C.ContactC * 0.8); double mu = skid ? 0.55 : 0.75, l = ft.Length;
            if (l > mu * fn) { ft *= mu * fn / Math.Max(l, 1e-9); anchor[i] = p; }
            V3 f = n * fn + ft; F += f; moment += V3.Cross(rb, Att.Unrotate(f));
        }
        var obs = World.Obstacles;
        double extent = Math.Max(C.R + 1, (C.TailHub - C.Cg).Length + C.TailR);
        for (int o = 0; o < obs.Length; o++)
        {
            double dx = Pos.X - obs[o].X, dz = Pos.Z - obs[o].Z, reach = extent + obs[o].Radius;
            if (dx * dx + dz * dz > reach * reach || Pos.Y > obs[o].Top + reach) continue;
            double dist = Math.Sqrt(dx * dx + dz * dz), bodyR = obs[o].Radius + 0.12;
            V3 hub = Origin + Att.Rotate(C.Hub);
            double hx = hub.X - obs[o].X, hz = hub.Z - obs[o].Z;
            if (!BladesGone && Main.Omega > 25 && hub.Y < obs[o].Top && Math.Sqrt(hx * hx + hz * hz) < C.R * Math.Max(0.3, Math.Abs(Main.DiscWorld.Y)) + obs[o].Radius) Crash("blades hit an obstacle", true);
            if (!BladesGone && Main.Omega > 20 && TailIntersects(obs[o])) Crash("tail blades hit an obstacle", true);
            if (dist < bodyR && Pos.Y < obs[o].Top)
            {
                V3 n = new(dx / Math.Max(dist, 1e-6), 0, dz / Math.Max(dist, 1e-6)); double vn = V3.Dot(Vel, n);
                F += n * (C.ContactK * (bodyR - dist) - 2 * C.ContactC * vn);
                if (vn < -1.5) Crash("hit an obstacle", true);
            }
        }
        if (worst > ImpactSpeed) ImpactSpeed = worst;
        if (worst > C.CrashSpeed) Crash("landed too hard", worst > C.CrashSpeed * 1.5);
        else if (bodyHit && worst > 1.2) Crash(what);
    }

    // Clip the spinning tail disc to the top of an upright cylinder, then
    // find its closest horizontal approach. A horizontal slice is a chord.
    bool TailIntersects(Obstacle o)
    {
        V3 hub = Origin + Att.Rotate(C.TailHub);
        double dx = o.X - hub.X, dz = o.Z - hub.Z, r = C.TailR;
        if (hub.Y - r > o.Top || dx * dx + dz * dz > (r + o.Radius) * (r + o.Radius)) return false;
        V3 shaft = Att.Rotate(V3.Right), horizontal = V3.Cross(shaft, V3.Up);
        double slope = horizontal.Length;
        if (slope < 1e-9) return hub.Y <= o.Top;
        horizontal *= 1 / slope;
        double lo = -r, hi = Math.Min(r, (o.Top - hub.Y) / slope);
        if (hi < lo) return false;
        double along = Math.Abs(dx * horizontal.X + dz * horizontal.Z);
        double across = (dx * shaft.X + dz * shaft.Z) / slope;
        double DistanceSquared(double y)
        {
            double a = Math.Max(0, along - Math.Sqrt(Math.Max(0, r * r - y * y)));
            double b = across + shaft.Y * y;
            return a * a + b * b;
        }
        // Convex on the clipped interval. Only needed within a tail radius of a post.
        for (int i = 0; i < 24; i++)
        {
            double a = (2 * lo + hi) / 3, b = (lo + 2 * hi) / 3;
            if (DistanceSquared(a) < DistanceSquared(b)) hi = b; else lo = a;
        }
        return DistanceSquared((lo + hi) / 2) <= o.Radius * o.Radius;
    }

    void BladeStrike(double agl)
    {
        if (Main.Omega < 20) return;
        V3 tailHub = Origin + Att.Rotate(C.TailHub), shaft = Att.Rotate(V3.Right);
        V3 lowest = shaft * shaft.Y - V3.Up;
        V3 tailTip = lowest.Length > 1e-9 ? tailHub + lowest.Normalized() * C.TailR : tailHub;
        if (tailTip.Y < World.Height(tailTip.X, tailTip.Z)) { Crash("tail blades hit the ground", true); return; }
        if (agl > C.R + 0.6) return;
        V3 hub = Origin + Att.Rotate(C.Hub), n = Main.DiscWorld;
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4; V3 dir = new(Math.Cos(a), 0, Math.Sin(a)); dir = (dir - n * V3.Dot(dir, n)).Normalized();
            V3 tip = hub + dir * C.R; if (tip.Y < World.Height(tip.X, tip.Z)) { Crash("blades hit the ground", true); return; }
        }
        // the fuselage can also fall sideways onto the disc edge: check the lowest point exactly
        V3 down = new V3(n.X * n.Y, n.Y * n.Y - 1, n.Z * n.Y); if (down.Length > 0.05) { V3 tip = hub + down.Normalized() * C.R; if (tip.Y < World.Height(tip.X, tip.Z)) Crash("blades hit the ground", true); }
    }

    void Crash(string why, bool blades = false)
    {
        if (!Tune.Crashes) return;
        if (!Crashed) { Crashed = true; CrashReason = why; }
        if (blades && !BladesGone)
        {   // the energy in the head goes into throwing the airframe around
            BladesGone = true; double kick = Math.Min(14, Main.Omega * C.RotorInertia / Math.Max(C.Inertia.Y, 1e-6) * 0.10);
            W += new V3(kick * 0.35, -Rotor.Spin * -kick, kick * 0.45);
        }
    }
}
