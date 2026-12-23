using System.Linq; using System; using System.Diagnostics; using HeliSim.Physics;
int fails = 0;
void Check(string name, bool ok, string info) { Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {name,-42} {info}"); if (!ok) fails++; }
void Run(Heli h, Controls u, double t) { for (int i = 0; i < t / Heli.Dt; i++) h.Step(u); }

// simple autopilot: hold height with collective and level with self-level
double AltHold(Heli h, double y, ref double I) { double e = Math.Clamp(y - h.Origin.Y, -1.5, 1.5), v = h.Vel.Y; I = Math.Clamp(I + (e * 0.8 - v) * 0.0008, -0.9, 0.9); return Math.Clamp(I + (e * 0.8 - v) * 0.25, -1, 1); }

// position hold: tilt against velocity and position error
void Hold(Heli h, ref Controls u) { V3 e = h.Att.Unrotate(new V3(-h.Pos.X * 0.5 - h.Vel.X, 0, -h.Pos.Z * 0.5 - h.Vel.Z)); u.Aileron = Math.Clamp(e.X * 0.18, -0.6, 0.6) + 0.05; u.Elevator = Math.Clamp(-e.Z * 0.18, -0.6, 0.6); }

foreach (var cfg in HeliConfig.All)
{
    if (args.Length > 0 && cfg.Id != args[0]) continue;
    Console.WriteLine($"\n== {cfg.Name}");
    foreach (var a in args.Skip(1).Where(a => a.Contains('='))) { var kv = a.Split('='); var f = typeof(HeliConfig).GetField(kv[0])!; f.SetValue(cfg, Convert.ChangeType(kv[1], f.FieldType, System.Globalization.CultureInfo.InvariantCulture)); } // try a value: trex250 YawP=0.12
    var h = new Heli(cfg, new FlatWorld()); var u = new Controls { FlightMode = 1, SelfLevel = false, ThrottleHold = true, Collective = -0.2 };
    Run(h, u, 3); Check("sits still on the skids", !h.Crashed && h.Vel.Length < 0.002 && h.W.Length < 0.002, $"v={h.Vel.Length:E1} y={h.Origin.Y * 1000:F1}mm");
    u.ThrottleHold = false; double t = 0; while (h.HeadRpm < 0.97 * cfg.HeadSpeeds[1] && t < 30) { h.Step(u); t += Heli.Dt; }
    Check("spool-up", t > 4 && t < 16, $"{t:F1}s"); Run(h, u, 3);
    Check("does not wander while spooled", !h.Crashed && Math.Sqrt(h.Pos.X * h.Pos.X + h.Pos.Z * h.Pos.Z) < 0.15, $"pos={h.Origin} rpm={h.HeadRpm:F0}");

    double I = 0; u.SelfLevel = true; for (int i = 0; i < 15000; i++) { u.Collective = AltHold(h, 6, ref I); Hold(h, ref u); h.Step(u); }
    Check("position hold", h.Vel.Length < 0.15, $"pos={h.Pos} v={h.Vel} lean={Math.Acos(h.Att.Rotate(V3.Up).Y) / M.Deg:F1}deg"); u.Aileron = u.Elevator = 0;
    double pw = h.Volts * h.Amps, hov = h.Collective / M.Deg;
    Check("hover", !h.Crashed && Math.Abs(h.Origin.Y - 6) < 0.3 && hov is > 2.5 and < 8, $"coll={hov:F1}deg T/W={h.Main.Thrust / cfg.Mass / 9.81:F2} vi={h.Main.Vi:F1} P={pw:F0}W I={h.Amps:F0}A tail={h.TailPitch / M.Deg:F1}deg rpm={h.HeadRpm:F0}");
    Check("disc loading matches momentum", Math.Abs(h.Main.Vi / Math.Sqrt(cfg.Mass * 9.81 / (2 * M.Rho * Math.PI * cfg.R * cfg.R)) - 1.12) < 0.1, $"vh={Math.Sqrt(cfg.Mass * 9.81 / (2 * M.Rho * Math.PI * cfg.R * cfg.R)):F2}");
    double hovColl = u.Collective; u.SelfLevel = false;

    foreach (var (axis, name) in new[] { (0, "roll right"), (1, "pitch forward"), (2, "yaw right") })
    {
        h.PlaceInAir(new V3(0, 40, 0), 0, cfg.HeadSpeeds[1]); u.Aileron = u.Elevator = u.Rudder = 0; u.Collective = hovColl; Run(h, u, 1.0);
        double cmd = (axis == 2 ? cfg.YawRate : cfg.CyclicRate); double rise = -1, peak = 0, cross = 0, end = 0;
        if (axis == 0) u.Aileron = 1; if (axis == 1) u.Elevator = 1; if (axis == 2) u.Rudder = 1;
        for (int i = 0; i < 500; i++) { h.Step(u); double r = axis == 0 ? -h.W.Z : axis == 1 ? -h.W.X : -h.W.Y; r /= M.Deg; if (rise < 0 && r > 0.9 * cmd) rise = i; peak = Math.Max(peak, r); cross = Math.Max(cross, (axis == 0 ? Math.Abs(h.W.X) : axis == 1 ? Math.Abs(h.W.Z) : 0) / M.Deg); end = r; }
        Check(name, rise > 0 && rise < (axis == 2 ? 300 : 200) /* a 700 tail works against main torque here */ && peak < cmd * 1.25 && Math.Abs(end - cmd) < cmd * 0.1 && cross < cmd * 0.15, $"rise={rise}ms peak={peak:F0} end={end:F0} cmd={cmd} cross={cross:F0} deg/s");
        u.Aileron = u.Elevator = u.Rudder = 0; peak = 0; Run(h, u, 0.35); for (int i = 0; i < 300; i++) { h.Step(u); peak = Math.Max(peak, h.W.Length / M.Deg); }
        Check(name + " stops", peak < 25, $"residual={peak:F0} deg/s");
    }

    h.PlaceInAir(new V3(0, 60, 0), 0, cfg.HeadSpeeds[2]); u.FlightMode = 2; u.Collective = 1; double g = 0, minRpm = 1e9; u.SelfLevel = true;
    for (int i = 0; i < 2000; i++) { h.Step(u); g = Math.Max(g, h.Accel.Y / 9.81 + 1); minRpm = Math.Min(minRpm, h.HeadRpm); }
    Check("full collective punch", g > 2.2 && g < 8 && h.Vel.Y > 8, $"{g:F1}g climb={h.Vel.Y:F1}m/s rpm min={minRpm:F0} P={h.Volts * h.Amps:F0}W");

    // inverted hover needs negative collective
    h.PlaceInAir(new V3(0, 60, 0), 0, cfg.HeadSpeeds[2]); h.Att = Q4.AxisAngle(V3.Back, Math.PI); h.Main.DiscWorld = new V3(0, -1, 0); u.SelfLevel = false; u.Collective = -hovColl; I = -hovColl;
    for (int i = 0; i < 3000; i++) { double e = -h.Vel.Y; I = Math.Clamp(I - e * 0.002, -1, 1); u.Collective = Math.Clamp(I - e * 0.15, -1, 1); h.Step(u); }
    Check("inverted hover", Math.Abs(h.Vel.Y) < 0.5 && h.Att.Rotate(V3.Up).Y < -0.95, $"coll={h.Collective / M.Deg:F1} vy={h.Vel.Y:F2} up={h.Att.Rotate(V3.Up).Y:F2}");

    // forward flight
    h.PlaceInAir(new V3(0, 40, 0), 0, cfg.HeadSpeeds[2]); u.SelfLevel = true; u.Elevator = 0.75; I = hovColl; double pMin = 1e9; 
    for (int i = 0; i < 20000; i++) { u.Collective = AltHold(h, 40, ref I); h.Step(u); if (i > 500) pMin = Math.Min(pMin, h.Volts * h.Amps); }
    double ias = Math.Sqrt(h.Vel.X * h.Vel.X + h.Vel.Z * h.Vel.Z);
    Check("forward flight at 30 deg", ias > 12 && ias < 45, $"{ias * 3.6:F0} km/h coll={h.Collective / M.Deg:F1} drift x={h.Vel.X:F1} alt={h.Origin.Y:F1}"); u.Elevator = 0;

    // vertical descent: settle into vortex ring, compare with same collective and 8 m/s of forward speed
    h.PlaceInAir(new V3(0, 200, 0), 0, cfg.HeadSpeeds[1]); u.FlightMode = 1; u.Collective = hovColl * 0.55; double vrs = 0; for (int i = 0; i < 6000; i++) { h.Step(u); vrs = Math.Max(vrs, h.Main.Vrs); }
    Check("vortex ring appears", vrs > 0.5, $"peak={vrs:F2} sink={h.Vel.Y:F1} m/s");

    // autorotation: hold, glide, flare
    h.PlaceInAir(new V3(0, 35, 0), 0, cfg.HeadSpeeds[2]); u.FlightMode = 2; u.ThrottleHold = true; u.Collective = -0.12; u.Elevator = 0.43; double low = 1e9; double prev = 0;
    while (h.Origin.Y > 11 * Math.Min(1, cfg.R / 0.355) && !h.Crashed) { h.Step(u); low = Math.Min(low, h.HeadRpm); prev = h.Vel.Y; }
    double entry = h.HeadRpm; u.Elevator = -0.55;
    while (h.Origin.Y > 2.2 && h.Vel.Z < -1.5 && !h.Crashed && h.Time < 60) { u.Collective = Math.Clamp(-0.1 + (-0.5 - 0.7 * h.Origin.Y - h.Vel.Y) * 0.15, -0.2, 0.35); h.Step(u); }
    if (args.Length > 1) Console.WriteLine($"    flare done y={h.Origin.Y:F1} v={h.Vel} rpm={h.HeadRpm:F0} coll={h.Collective / M.Deg:F1}");
    u.Elevator = 0; while (!h.OnGround && !h.Crashed && h.Time < 60) { u.Collective = Math.Clamp(0.1 + (-0.3 - 1.3 * h.Origin.Y - h.Vel.Y) * 0.5, -0.2, 1); h.Step(u); }
    double vTouch = h.Vel.Y, fTouch = Math.Sqrt(h.Vel.X * h.Vel.X + h.Vel.Z * h.Vel.Z), rTouch = h.HeadRpm; Run(h, u with { Collective = -0.2 }, 1);
    Check("autorotation", !h.Crashed && entry > 0.55 * cfg.HeadSpeeds[2], $"glide sink={prev:F1} m/s rpm low={low:F0} at flare={entry:F0} at touch rpm={rTouch:F0} vy={vTouch:F1} fwd={fTouch:F1} worst impact={h.ImpactSpeed:F1} m/s {h.CrashReason}");

    u = new Controls { FlightMode = 1, SelfLevel = true, Collective = hovColl }; h.PlaceInAir(new V3(0, 10, 0), 0, cfg.HeadSpeeds[1]); h.Wind.Speed = 6; h.Wind.Gust = 0.6; h.Wind.FromDeg = 60; I = hovColl; double maxYaw = 0;
    for (int i = 0; i < 10000; i++) { u.Collective = AltHold(h, 10, ref I); h.Step(u); if (i > 1000) maxYaw = Math.Max(maxYaw, Math.Abs(h.W.Y) / M.Deg); }
    Check("gusty wind stays controllable", !h.Crashed && Math.Abs(h.Origin.Y - 10) < 2 && maxYaw < 40, $"alt={h.Origin.Y:F1} drift={h.Vel} yaw={maxYaw:F0}deg/s"); h.Wind.Speed = 0;

    h.PlaceInAir(new V3(0, 6, 0), 0, cfg.HeadSpeeds[1]); u.Aileron = 1; u.SelfLevel = false; Run(h, u, 6);
    Check("rolling into the ground crashes", h.Crashed && h.Origin.Y < 1 && h.Vel.Length < 1, $"{h.CrashReason} v={h.Vel.Length:F2} y={h.Origin.Y:F2}");

    {
        double GroundThrust(int sign, double height)
        {
            var r = new Rotor(cfg); var att = sign > 0 ? Q4.Identity : Q4.AxisAngle(V3.Back, Math.PI);
            r.Reset(att.Rotate(V3.Up)); r.Omega = M.Rad(cfg.HeadSpeeds[1]);
            for (int k = 0; k < 1500; k++) r.Step(Heli.Dt, att, V3.Zero, sign * 0.1, 0, 0, height, sign);
            return sign * r.Thrust;
        }
        double upright = GroundThrust(1, cfg.R / 2), inverted = GroundThrust(-1, cfg.R / 2);
        Check("ground effect mirrors inverted", Math.Abs(upright - inverted) < 1e-6 && upright > GroundThrust(1, 99), $"{upright:F3}/{inverted:F3}");
        var test = new Heli(cfg, new FlatWorld());
        test.PlaceInAir(V3.Zero, 0, cfg.HeadSpeeds[1]);
        test.Att = Q4.AxisAngle(V3.Right, 8 * M.Deg);
        double height = cfg.TailR - test.Att.Rotate(cfg.TailHub).Y - 0.004;
        test.Pos = V3.Up * height + test.Att.Rotate(cfg.Cg);
        bool bodyClear = Array.TrueForAll(cfg.Body, b => height + test.Att.Rotate(b).Y > 0);
        test.Step(default);
        Check("isolated tail disc strike", bodyClear && test.Crashed && test.CrashReason == "tail blades hit the ground", test.CrashReason);
        test.World = new TailPost(cfg); test.PlaceInAir(V3.Up * 2, 0, cfg.HeadSpeeds[1]); test.Step(default);
        Check("tail rotor clips a post", test.CrashReason == "tail blades hit an obstacle", test.CrashReason);
    }
    {
        var test = new Heli(cfg, new FlatWorld());
        test.Fc.Tune.CollectiveMax = test.Fc.Tune.CollectiveMin = -1;
        Run(test, new Controls { Collective = 1, ThrottleHold = true }, 0.2);
        Check("reversed collective pitches down", test.Collective < -0.95 * cfg.MaxCollective, $"{test.Collective / M.Deg:F1} deg");
        test.Tune.InfiniteBattery = false; test.Reset(V3.Zero, 0);
        Run(test, default, 1);
        Check("battery sags under load", test.Amps > 0 && test.Volts < 4.15 * cfg.CellCount && test.ChargeUsed > 0, $"{test.Volts:F2} V");
        test.ChargeUsed = test.Capacity - 1e-7; Run(test, default, 2);
        Check("battery reaches cutoff", test.ChargeUsed == test.Capacity && test.Amps == 0, $"{test.ChargeUsed:F5} Ah");
        test.Reset(V3.Zero, 0); test.ChargeUsed = test.Capacity; Run(test, default, 3);
        Check("no empty pack spool-up", test.HeadRpm == 0 && test.Amps == 0, $"{test.HeadRpm:F1} rpm");
        test.PlaceInAir(V3.Up * 50, 0, cfg.HeadSpeeds[1]); test.ChargeUsed = test.Capacity;
        Run(test, new Controls { Collective = -0.12 }, 2);
        Check("freewheels after cutoff", test.HeadRpm > 0.5 * cfg.HeadSpeeds[1] && test.Vel.Y < 0 && test.Amps == 0, $"{test.HeadRpm:F1} rpm");
    }
    // --- regression tests from the physics review
    { double best = 0; for (double a = 0; a < 25; a += 0.1) { Airfoil.Eval(Math.Sin(a * M.Deg), Math.Cos(a * M.Deg), cfg.BladeCd0, cfg.BladeClMax, out double cl, out _); best = Math.Max(best, cl); }
      Check("blades reach their rated lift", Math.Abs(best / cfg.BladeClMax - 1) < 0.1, $"peak cl={best:F2} rated={cfg.BladeClMax}"); }
    { Rotor R(V3 v, double col, double sx, double sz) { var r = new Rotor(cfg); r.Reset(V3.Up); r.Omega = M.Rad(cfg.HeadSpeeds[1]); for (int i = 0; i < 1500; i++) r.Step(0.001, Q4.Identity, v, col, sx, sz, 99, 1); return r; }
      Rotor a = R(new V3(3, 1, -8), 0.1, 0.03, -0.05), b = R(new V3(3, -1, -8), -0.1, -0.03, 0.05), f = R(new V3(0, 0, -20), 0.05, 0, 0), s = R(new V3(0, 0, -5), 0.05, 0, 0);
      Check("inverted flight mirrors upright", Math.Abs(a.Thrust + b.Thrust) < 1e-6 * Math.Abs(a.Thrust) + 1e-9 && Math.Abs(a.Torque - b.Torque) < 1e-6, $"T {a.Thrust:F2}/{b.Thrust:F2}");
      Check("disc flaps back, and left when slow", f.DiscWorld.Z > 0.01 && s.DiscWorld.X < -0.005, $"back={f.DiscWorld.Z:F3} left={-s.DiscWorld.X:F3}"); }
    foreach (double c1 in new[] { 1.0, -1.0 })
    { h.Wind.Speed = 0; h.PlaceInAir(new V3(0, 200, 0), 0, cfg.HeadSpeeds[2]); u = new Controls { FlightMode = 2, Collective = hovColl }; Run(h, u, 1); u.Collective = c1; double y = 0; for (int i = 0; i < 2000; i++) { h.Step(u); y = Math.Max(y, Math.Abs(h.W.Y) / M.Deg); }
      Check($"tail holds a {(c1 > 0 ? "positive" : "negative")} punch", y < 60, $"yaw kick={y:F0}deg/s tail={h.TailPitch / M.Deg:F0}deg"); }
    { h.PlaceInAir(new V3(0, 200, 0), 0, cfg.HeadSpeeds[2]); u = new Controls { FlightMode = 2, Collective = 1, Rudder = 1 }; Run(h, u, 1.2); Check("rudder still works in a punch", -h.W.Y > 0.5 * cfg.YawRate * M.Deg, $"yaw={-h.W.Y / M.Deg:F0} of {cfg.YawRate}"); }
    { h.PlaceInAir(new V3(0, 100, 0), 0, cfg.HeadSpeeds[1]); h.Wind.Speed = 5; h.Wind.Gust = 0; I = hovColl; u = new Controls { FlightMode = 1 }; for (int i = 0; i < 8000; i++) { u.Collective = AltHold(h, 100, ref I); Hold(h, ref u); u.SelfLevel = true; h.Step(u); }
      u.SelfLevel = false; u.Aileron = u.Elevator = 0; V3 up0 = h.Att.Rotate(V3.Up); u.Rudder = 1; Run(h, u, 4); double off = Math.Acos(Math.Min(1, V3.Dot(up0, h.Att.Rotate(V3.Up)))) / M.Deg; Check("pirouette in wind stays level", off < 6, $"attitude moved {off:F1}deg"); h.Wind.Speed = 0; }
    { double worst = 0; var rng = new Random(5); h.PlaceInAir(new V3(0, 500, 0), 0, cfg.HeadSpeeds[2]); u = new Controls { FlightMode = 2 }; double S() => rng.NextDouble() < 0.5 ? -1 : 1; for (int i = 0; i < 20000; i++) { if (i % 80 == 0) { u.Aileron = S(); u.Elevator = S(); u.Rudder = S(); u.Collective = S(); } h.Step(u); if (h.Origin.Y < 50) h.Pos.Y += 400; worst = Math.Max(worst, h.W.Length); }
      Check("stick banging never faults", !h.Crashed && h.Pos.Finite && worst < 35, $"peak rate={worst / M.Deg:F0}deg/s rpm={h.HeadRpm:F0}"); }

    FblTests.Run(cfg, hovColl, Check); if (args.Length < 2) PartsTests.Run(cfg.Id, Check);
    h.PlaceInAir(new V3(0, 40, 0), 0, cfg.HeadSpeeds[2]); u = new Controls { FlightMode = 2, Collective = hovColl, Aileron = 0.5, Rudder = 0.4, Elevator = 0.6 }; Run(h, u, .5);
    var sw = Stopwatch.StartNew(); long mem = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 20000; i++) { if (h.Origin.Y < 20) h.PlaceInAir(new V3(0, 40, 0), 0, 2000); h.Step(u); } long used = GC.GetAllocatedBytesForCurrentThread() - mem; double us = sw.Elapsed.TotalMilliseconds * 1000 / 20000;
    Check("cheap and allocation-free", us < 60 && used == 0, $"{us:F1}us per step = {us / 10:F1}% of one core, {used} bytes");
}
Console.WriteLine(fails == 0 ? "\nALL PASS" : $"\n{fails} FAILED"); return fails;


sealed class TailPost(HeliConfig c) : IWorld
{
    public double Height(double x, double z) => 0;
    public Obstacle[] Obstacles { get; } = { new(c.TailHub.X, c.TailHub.Z + c.TailR * 0.6, 0.015, 2 + c.TailHub.Y - c.TailR * 0.5) };
}
