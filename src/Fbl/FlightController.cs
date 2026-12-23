using System;
using HeliSim.Physics;
namespace HeliSim.Fbl;

/// <summary>Flybarless unit and governor. It sees only the sticks, its sensors and its settings; servos, motor and
/// battery are physics and live in Heli. With a default FblTune every loop is well tuned for the helicopter.</summary>
public sealed class FlightController
{
    /// <summary>Multipliers the game may lay on top (training aids). ExpoOverride under 0 leaves expo to the tune.</summary>
    public double RateScale = 1, CollectiveScale = 1, ExpoOverride = -1;
    public FblTune Tune { get => t; set => t = value ?? throw new ArgumentNullException(nameof(value)); }
    public double TargetHeadSpeed { get; private set; } // rad/s
    public bool RescueActive { get; private set; }

    readonly HeliConfig c; FblTune t;
    double rX, rZ, rY, aX, aZ, dX, dY, dZ, iP, iR, iY;          // setpoint, its acceleration, lagged setpoint, integrators
    double hpX, hpZ, wfX, wfY, wfZ, gX, gY, gZ;                 // stick high-pass, filtered gyro and its derivative
    double tail, tailServo, collServo, ramp, gov, direct; bool held, spooled, first;

    public FlightController(HeliConfig cfg) { c = cfg; t = FblTune.For(cfg); Reset(); }

    public void Reset()
    {
        rX = rZ = rY = aX = aZ = dX = dY = dZ = iP = iR = iY = hpX = hpZ = wfX = wfY = wfZ = gX = gY = gZ = 0;
        tail = tailServo = collServo = ramp = gov = direct = 0; held = spooled = RescueActive = false; first = true;
    }
    /// <summary>Tell the unit it is already flying with the head at speed.</summary>
    public void StartRunning(double headSpeed) { ramp = headSpeed; gov = 0.5; direct = 0.5; spooled = true; held = false; }

    static double Shape(double x, double dead, double e)
    {
        x = M.Clamp(x, -1, 1); if (dead > 0) x = Math.Abs(x) <= dead ? 0 : (x - Math.Sign(x) * dead) / (1 - dead);
        return x * (1 - e) + x * x * x * e;
    }

    public FcOutputs Step(in Controls u, in FcSensors s, double dt)
    {
        if (first) { first = false; TargetHeadSpeed = HeadSpeedFor(u.FlightMode); }
        FcOutputs o = default; RescueActive = u.Rescue;
        bool hold = u.ThrottleHold || (u.Throttle > 0 && u.Throttle < 0.05);
        o.Collective = CollectivePitch(u, s);
        collServo = M.Toward(collServo, collServo + (o.Collective - collServo) * Math.Min(1, dt / 0.010), c.ServoSpeed * dt); // where the blades are by now
        Cyclic(u, s, collServo, dt, ref o); TailLoop(u, s, hold, collServo, Math.Sqrt(o.SwashX * o.SwashX + o.SwashZ * o.SwashZ) / c.MaxCyclic, dt, ref o);
        Throttle(u, s, hold, dt, ref o); return o;
    }

    double CollectivePitch(in Controls u, in FcSensors s)
    {
        if (u.Rescue)
        {   // pull toward the sky whichever way up we are, fading out while the disc is on its side
            double up = M.Clamp(s.Up.Y * 1.3, -1, 1); return M.Clamp(t.RescueCollectiveDeg * M.Deg * up, -c.MaxCollective, c.MaxCollective);
        }
        double x = M.Clamp(u.Collective * CollectiveScale, -1, 1); x = x * (1 - t.CollectiveExpo) + x * x * x * t.CollectiveExpo;
        return x * c.MaxCollective * M.Clamp(x > 0 ? t.CollectiveMax : t.CollectiveMin, -1, 1);
    }

    /// <summary>Rate that turns the model's up axis to the wanted one.</summary>
    static V3 Level(V3 want, V3 up, double gain, double cap)
    {
        V3 axis = V3.Cross(want, up); double sn = axis.Length, err = Math.Atan2(sn, V3.Dot(want, up));
        axis = sn > 1e-3 ? axis * (1 / sn) : V3.Back; // exactly inverted: roll out
        return axis * Math.Min(err * gain, cap);
    }

    void Cyclic(in Controls u, in FcSensors s, double coll, double dt, ref FcOutputs o)
    {
        double maxR = t.MaxRate[0] * M.Deg * RateScale, maxP = t.MaxRate[1] * M.Deg * RateScale, wx, wz;
        if (u.Rescue)
        {
            V3 want = t.RescueToNearest && s.Up.Y < 0 ? new V3(0, -1, 0) : V3.Up;
            V3 w = Level(want, s.Up, 9, Math.PI / Math.Max(0.2, t.RescueSeconds)); wx = w.X; wz = w.Z;
        }
        else if (u.SelfLevel)
        {
            double ang = M.Clamp(t.LevelAngle, 0, 80) * M.Deg;
            V3 want = new V3(-Math.Tan(ang * Shape(u.Aileron, t.Deadband[0], 0.1)), 1, Math.Tan(ang * Shape(u.Elevator, t.Deadband[1], 0.1))).Normalized();
            V3 w = Level(want, s.Up, 5 * t.LevelGain, 1e9); wx = M.Clamp(w.X, -maxP, maxP); wz = M.Clamp(w.Z, -maxR, maxR);
        }
        else
        {
            wx = -Shape(u.Elevator, t.Deadband[1], ExpoOverride >= 0 ? ExpoOverride : t.Expo[1]) * maxP;
            wz = -Shape(u.Aileron, t.Deadband[0], ExpoOverride >= 0 ? ExpoOverride : t.Expo[0]) * maxR;
        }

        // reference model: what the airframe can follow, so the integrators never see the unavoidable lag
        double K = Math.Max(0.5 * c.HubStiffness, c.HubStiffness + s.Thrust * (c.Hub.Y - c.Cg.Y));
        double aMaxX = 0.075 * K / c.Inertia.X, aMaxZ = 0.075 * K / c.Inertia.Z;
        if (t.AccelLimit[1] > 0) aMaxX = Math.Min(aMaxX, t.AccelLimit[1] * M.Deg); if (t.AccelLimit[0] > 0) aMaxZ = Math.Min(aMaxZ, t.AccelLimit[0] * M.Deg);
        double jx = Math.Min(1, dt * 90 * t.Response[1]), jz = Math.Min(1, dt * 90 * t.Response[0]);
        aX += (M.Clamp((wx - rX) * c.Response * t.Response[1], -aMaxX, aMaxX) - aX) * jx; aZ += (M.Clamp((wz - rZ) * c.Response * t.Response[0], -aMaxZ, aMaxZ) - aZ) * jz;
        rX += aX * dt; rZ += aZ * dt;
        if (t.PiroComp) { double turn = s.Gyro.Y * dt, p0 = iP; iP -= iR * turn; iR += p0 * turn; } // trim is held in the world: turn it against the yaw

        double follow = Math.Max(8, s.FollowRate), lag = dt / (0.012 + 0.001 * c.CyclicDelay + 1 / follow), sx = t.GyroReversed[1] ? -1 : 1, sz = t.GyroReversed[0] ? -1 : 1;
        dX += (rX - dX) * lag; dZ += (rZ - dZ) * lag;   // compare with what the head can have done by now
        double eX = dX - sx * s.Gyro.X, eZ = dZ - sz * s.Gyro.Z, kf = Math.Min(1, dt / 0.0016);
        double n = wfX; wfX += (s.Gyro.X * sx - wfX) * kf; gX = (wfX - n) / dt; n = wfZ; wfZ += (s.Gyro.Z * sz - wfZ) * kf; gZ = (wfZ - n) / dt;

        bool spun = s.HeadSpeed > 0.5 * M.Rad(c.HeadSpeeds[0]);
        double lim = c.MaxCyclic * M.Clamp(t.CyclicRing, 0.05, 1), limI = s.OnGround ? 0.012 : t.ILimit * lim;
        if (spun) { iP = Integrate(iP, eX * c.CyclicI * t.I[1], limI, dt); iR = Integrate(iR, eZ * c.CyclicI * t.I[0], limI, dt); } else { iP *= 1 - dt * 4; iR *= 1 - dt * 4; }
        double bleed = s.OnGround ? 2 : t.IDecay; iP *= 1 - dt * bleed; iR *= 1 - dt * bleed;

        // disc tilt needed for the angular acceleration, plus the swash lead against the precession that tilt causes
        double nz0 = aX * c.Inertia.X / K * t.F[1], nx0 = -aZ * c.Inertia.Z / K * t.F[0], kap = Math.Tan(s.SwashPhase) * t.CrossCoupling;
        hpX += (wx - hpX) * dt / 0.08; hpZ += (wz - hpZ) * dt / 0.08;
        double kp = c.CyclicP * c.PitchGain;
        double ux = (rX * t.F[1] + (wx - hpX) * 0.35 * t.Boost[1]) / follow + kp * (eX * t.P[1] - gX * 0.012 * (0.5 * t.P[1] + t.D[1])) + iP;
        double uz = (rZ * t.F[0] + (wz - hpZ) * 0.35 * t.Boost[0]) / follow + eZ * c.CyclicP * t.P[0] - gZ * c.CyclicP * 0.012 * (0.5 * t.P[0] + t.D[0]) + iR;
        ux -= t.CollectiveToPitch * 0.10 * coll + t.TrimPitchDeg * M.Deg; uz -= t.TrimRollDeg * M.Deg;
        double tx = -uz + nx0 + Rotor.Spin * kap * nz0, tz = ux + nz0 - Rotor.Spin * kap * nx0;
        if (t.SwashPhaseDeg != 0) { double a = t.SwashPhaseDeg * M.Deg, cs = Math.Cos(a), sn = Math.Sin(a), q = tx * cs + tz * sn; tz = tz * cs - tx * sn; tx = q; }
        double l = Math.Sqrt(tx * tx + tz * tz); if (l > lim) { tx *= lim / l; tz *= lim / l; }
        o.SwashX = tx; o.SwashZ = tz;
    }

    /// <summary>Clamped integrator; when the limit shrinks under it, it slides back instead of jumping.</summary>
    static double Integrate(double i, double rate, double lim, double dt)
    {
        double next = i + rate * dt;
        if (next > lim) return Math.Max(lim, Math.Min(i, next) - (i - lim) * dt * 12);
        if (next < -lim) return Math.Min(-lim, Math.Max(i, next) - (i + lim) * dt * 12);
        return next;
    }

    void TailLoop(in Controls u, in FcSensors s, bool hold, double coll, double cyc, double dt, ref FcOutputs o)
    {
        // positive pitch pushes the nose right, which is a negative yaw rate
        double wy = -Shape(u.Rudder, t.Deadband[2], t.Expo[2]) * t.MaxRate[2] * M.Deg * RateScale;
        bool stopping = Math.Abs(wy) < Math.Abs(rY) * 0.8 || wy * rY < 0; double stop = stopping ? (rY < 0 ? t.StopCw : t.StopCcw) : 1;
        double accel = c.YawAccel * stop; if (t.AccelLimit[2] > 0) accel = Math.Min(accel, t.AccelLimit[2] * M.Deg);
        double aY = M.Clamp((wy - rY) * c.YawResponse * t.Response[2] * stop, -accel, accel); rY += aY * dt; dY += (rY - dY) * dt / (0.014 + 0.001 * c.TailDelay);
        double sg = t.GyroReversed[2] ? -1 : 1, w = sg * s.Gyro.Y, eY = dY - w, n = wfY; wfY += (w - wfY) * Math.Min(1, dt / 0.0016); gY = (wfY - n) / dt;

        bool spun = s.HeadSpeed > 0.5 * M.Rad(c.HeadSpeeds[0]);
        double top = c.TailPitchMax * M.Clamp(t.TailLimitCw, 0, 1), bottom = -c.TailPitchMin * M.Clamp(t.TailLimitCcw, 0, 1);
        if (spun && !s.OnGround && t.HeadingHold) { if (Math.Abs(tail - tailServo) < 0.02 && tail < Math.Min(0.40, top - 0.01) && tail > Math.Max(-0.35, bottom + 0.01)) iY = M.Clamp(iY + eY * c.YawI * t.TailI * dt, -0.45, 0.45); }
        else iY *= 1 - dt * 3;

        double rel = Math.Max(0.4, s.HeadSpeed / M.Rad(c.HeadSpeeds[2])), ac = Math.Abs(coll);
        double ff = 0.055 + t.TailCollectiveFF * (0.55 * coll * coll + 0.35 * ac * M.Smooth(0.02, 0.15, ac)) + t.TailCyclicFF * 0.06 * Math.Min(1, cyc) * Math.Min(1, cyc);
        double p = c.YawP * t.TailP * (stopping ? Math.Max(0.5, stop) : 1);
        double want = ff * (hold ? 0.1 : 1) - ((rY * c.YawFF + aY * c.YawAccFF) * t.TailF + eY * p - gY * c.YawP * 0.008 * t.TailD + iY) / rel;
        want = M.Clamp(want, bottom, top);
        // never ask for more than the tail blades can give: past the stall, thrust falls and the tail lets go
        double wash = Math.Atan((s.TailInflow - s.Gyro.Y * (c.TailHub.Z - c.Cg.Z)) / (0.72 * c.TailR * Math.Max(100, s.HeadSpeed * c.TailGear))), aoa = c.TailClMax / 5.7 * 1.02;
        want = M.Clamp(want, Math.Min(top, Math.Max(bottom, wash - aoa)), Math.Max(bottom, Math.Min(top, Math.Max(0.1, wash + aoa))));
        tail += (want - tail) * Math.Min(1, dt / 0.006); tailServo = M.Toward(tailServo, tail, c.TailServoSpeed * dt); // where the servo should be by now
        o.TailPitch = want;
    }

    double HeadSpeedFor(int mode) { mode = Math.Clamp(mode, 0, 2); return M.Rad(t.HeadSpeeds[mode] > 0 ? t.HeadSpeeds[mode] : c.HeadSpeeds[mode]); }

    void Throttle(in Controls u, in FcSensors s, bool hold, double dt, ref FcOutputs o)
    {
        double target = TargetHeadSpeed = HeadSpeedFor(u.FlightMode), omega = s.HeadSpeed;
        if (hold) { ramp = omega; gov = direct = 0; held = true; if (omega < 0.45 * target) spooled = false; o.Duty = 0; return; }
        // slow soft start from rest, quick recovery after an aborted autorotation
        if (held) { held = false; ramp = omega; if (spooled) gov = direct = M.Clamp(s.BladeRatio, 0, 1); }
        double seconds = Math.Max(0.2, spooled ? t.BailoutSeconds : t.SpoolSeconds);
        double load = t.GovF * (0.45 * Math.Abs(o.Collective) / c.MaxCollective + 0.15 * Math.Sqrt(o.SwashX * o.SwashX + o.SwashZ * o.SwashZ) / c.MaxCyclic);
        if (t.Governor)
        {
            ramp = M.Toward(ramp, target, target / seconds * dt); ramp = Math.Min(ramp, Math.Max(omega * 1.25 + 4, 6)); if (ramp >= target * 0.98) spooled = true;
            double err = (ramp - omega) / target;
            gov = M.Clamp(gov + err * 6 * t.GovI * dt, 0, 1); direct = o.Duty = M.Clamp(gov + err * 9 * t.GovP + load, 0, 1); return;
        }
        // no governor: the throttle curve is the motor; without a throttle channel, a fixed setting per flight mode
        double want = u.Throttle > 0 ? u.Throttle : target * c.Gear / (M.Rad(c.Kv) * c.CellCount * 3.95) * 1.06; want = M.Clamp(want + load, 0, 1);
        direct = M.Toward(direct, want, dt / (spooled ? Math.Min(0.25, t.BailoutSeconds) : seconds)); if (direct >= want * 0.98) spooled = true;
        gov = direct; ramp = omega; o.Duty = direct;
    }
}
