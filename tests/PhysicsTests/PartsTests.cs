using System; using System.Linq; using HeliSim.Physics;

/// <summary>Workshop parts and simulated failures, for one helicopter.</summary>
static class PartsTests
{
    static HeliConfig Stock(string id) => HeliConfig.All.First(c => c.Id == id);
    sealed class Hold { public double I; public Hold(HeliConfig c) { I = c.R < 0.5 ? 0.36 : 0.24; }
        public double Alt(Heli h, double y) { double e = M.Clamp(y - h.Origin.Y, -1.5, 1.5) * 0.8 - h.Vel.Y; I = M.Clamp(I + e * 0.0008, -0.9, 0.9); return M.Clamp(I + e * 0.25, -1, 1); } }
    static double Lean(Heli h) => Math.Acos(M.Clamp(h.Att.Rotate(V3.Up).Y, -1, 1)) / M.Deg;

    public static void Run(string id, Action<string, bool, string> check)
    {
        var s = Stock(id); var b0 = new HeliBuild(); var a = b0.Apply(Stock(id)); var (amps, min, lift) = HeliBuild.Measure(Stock(id));
        check("no parts fitted changes nothing", Math.Abs(a.Mass - s.Mass) < 1e-9 && Math.Abs(a.MotorR - s.MotorR) < 1e-9 && a.Kv == s.Kv && a.Cg.Z == s.Cg.Z && a.RotorInertia == s.RotorInertia && !b0.Changed(s), "");
        check("hover time is believable", min is > 3 and < 16 && lift is > 2.2 and < 9, $"{amps:F1} A, {min:F1} min, lift {lift:F1}x");
        var packs = HeliBuild.Packs(id); var t = packs.Select((_, i) => HeliBuild.Measure(new HeliBuild { Pack = i }.Apply(Stock(id)))).ToArray(); int last = Enumerable.Range(0, packs.Length).Where(i => packs[i].Cells == (int)s.CellCount).Last();
        check("a bigger pack flies longer and lifts less", t[last].Minutes > t[0].Minutes && t[last].Lift < t[0].Lift, string.Join("  ", packs.Select((p, i) => $"{p.Cells}S {p.Ah * 1000:0}: {t[i].Minutes:F1} min {t[i].Lift:F1}x")));
        var tired = HeliBuild.Measure(new HeliBuild { Age = 2 }.Apply(Stock(id))); check("a tired pack is weaker and shorter", tired.Minutes < min && tired.Lift <= lift + 0.01, $"{tired.Minutes:F1} min {tired.Lift:F1}x");

        // every part alone, then the oddest combinations: hover in wind, roll and yaw on command, stop again
        var builds = new System.Collections.Generic.List<(string, HeliBuild)>();
        for (int i = 0; i < packs.Length; i++) builds.Add(($"pack {i}", new HeliBuild { Pack = i })); for (int i = 1; i < 3; i++) { builds.Add(($"motor {i}", new HeliBuild { Motor = i })); builds.Add(($"dampers {i}", new HeliBuild { Dampers = i })); builds.Add(($"servos {i}", new HeliBuild { Servos = i })); }
        for (int i = 1; i < 4; i++) builds.Add(($"blades {i}", new HeliBuild { Blades = i })); foreach (int mm in new[] { -30, 30 }) builds.Add(($"pack at {mm} mm", new HeliBuild { PackForward = mm }));
        for (int i = 0; i < 16; i++) builds.Add(($"mix {i}", new HeliBuild { Pack = (i & 1) * (packs.Length - 1), Dampers = 1 + (i >> 1 & 1), Servos = 1 + (i >> 2 & 1), Blades = (i >> 3 & 1) == 0 ? 1 : 2, Motor = 1 + (i & 1), Age = 2, PackForward = (i & 2) == 0 ? 30 : -30 }));
        string bad = ""; double shake = 0;
        foreach (var (n, b) in builds)
        {
            var c = b.Apply(Stock(id)); var h = new Heli(c, new FlatWorld()); h.Wind.Speed = 3; h.Wind.Gust = 0.3; var k = new Hold(c); h.PlaceInAir(new V3(0, 40, 0), 0, c.HeadSpeeds[1]); double w = 0, roll = 0, yaw = 0;
            for (int i = 0; i < 9000; i++)
            {
                var u = new Controls { FlightMode = 1, SelfLevel = i < 4000 || i > 6500, Collective = k.Alt(h, 40) }; if (i is >= 4000 and < 4350) u.Aileron = 0.5; if (i is >= 5000 and < 6000) u.Rudder = 0.5; h.Step(u);
                if (i is > 3000 and < 4000) w = Math.Max(w, h.W.Length / M.Deg); if (i == 4340) roll = -h.W.Z / M.Deg; if (i == 5990) yaw = -h.W.Y / M.Deg;
            }
            shake = Math.Max(shake, w); double wantR = c.CyclicRate, wantY = c.YawRate;
            if (h.Crashed || Lean(h) > 25 || Math.Abs(h.Origin.Y - 40) > 6 || w > 30 || roll < 0.2 * wantR || yaw < 0.25 * wantY) bad += $" [{n}: lean {Lean(h):F0} y {h.Origin.Y:F1} shake {w:F0} roll {roll:F0} yaw {yaw:F0}]";
        }
        check($"{builds.Count} builds all fly", bad == "", bad == "" ? $"worst shake {shake:F0} deg/s" : bad);

        // failures
        Heli Air(double y = 40) { var c = Stock(id); var h = new Heli(c, new FlatWorld()); h.PlaceInAir(new V3(0, y, 0), 0, c.HeadSpeeds[1]); return h; }
        void Fly(Heli h, Hold k, double sec, Func<int, Controls, Controls>? f = null) { for (int i = 0; i < sec * 1000; i++) { var u = new Controls { FlightMode = 1, SelfLevel = true, Collective = k.Alt(h, 40) }; h.Step(f == null ? u : f(i, u)); } }
        { var h = Air(); var k = new Hold(h.C); Fly(h, k, 2); h.Fail(Fault.Motor); Fly(h, k, 0.5, (_, u) => u with { Collective = -0.15 }); double r1 = h.HeadRpm; Fly(h, k, 1.5, (_, u) => u with { Collective = -0.15 }); check("motor stop: rotor keeps turning on the way down", h.Amps == 0 && h.Vel.Y < -2 && h.HeadRpm > 0.55 * h.C.HeadSpeeds[1] && !h.Crashed, $"{r1:F0} then {h.HeadRpm:F0} rpm, {h.Vel.Y:F1} m/s"); }
        { var h = Air(); var k = new Hold(h.C); Fly(h, k, 2); h.Fail(Fault.TailDrive); Fly(h, k, 1.5); double spin = Math.Abs(h.W.Y) / M.Deg, tw = h.TailOmega / (h.Main.Omega * h.C.TailGear); Fly(h, k, 2.5, (_, u) => u with { ThrottleHold = true, Collective = -0.15 }); check("tail drive: spins under power, slows on hold", spin > 200 && tw < 0.5 && Math.Abs(h.W.Y) / M.Deg < spin * 0.8, $"{spin:F0} then {Math.Abs(h.W.Y) / M.Deg:F0} deg/s, tail at {tw:P0}"); }
        { var h = Air(); var k = new Hold(h.C); Fly(h, k, 2); h.Fail(Fault.TailServo); double tp = h.TailPitch; Fly(h, k, 1); double calm = Math.Abs(h.W.Y) / M.Deg; Fly(h, k, 0.6, (_, u) => u with { Collective = 0.8 }); check("tail servo: steady in hover, swings with power", h.TailPitch == tp && calm < 60 && Math.Abs(h.W.Y) / M.Deg > calm + 20, $"{calm:F0} then {Math.Abs(h.W.Y) / M.Deg:F0} deg/s"); }
        string sw = ""; bool ok = true; for (int j = 0; j < 3; j++) { var h = Air(); var k = new Hold(h.C); Fly(h, k, 2); h.Fail(Fault.SwashServo, j); double at = h.Time; Fly(h, k, 2.5); sw += $"{Lean(h):F0} "; ok &= h.Pos.Finite && Lean(h) < 60; } check("swash servo: shaky but not hopeless", ok, $"lean {sw}deg");
        { var h = Air(); var k = new Hold(h.C); Fly(h, k, 2); h.Fail(Fault.Signal); Fly(h, k, 1, (_, u) => u with { Rudder = 1 }); double frozen = Math.Abs(h.W.Y) / M.Deg; Fly(h, k, 1.6, (_, u) => u with { Rudder = 1 }); check("signal dropout: frozen, then back", frozen < 15 && !h.SignalLost && -h.W.Y / M.Deg > 0.5 * h.C.YawRate, $"{frozen:F0} then {-h.W.Y / M.Deg:F0} deg/s"); }
        { double Punch(Fault f) { var h = Air(); var k = new Hold(h.C); Fly(h, k, 1); h.Fail(f); Fly(h, k, 2, (_, u) => u with { Collective = 1, SelfLevel = true }); return h.Vel.Y; } double well = Punch(Fault.None), ill = Punch(Fault.Cell); check("weak cell: less climb", ill < 0.97 * well && ill > 1, $"{well:F1} then {ill:F1} m/s"); }
        { var h = Air(3); var k = new Hold(h.C); h.Fail(Fault.TailDrive); h.Reset(V3.Zero, 0); check("reset repairs it", h.Fault == Fault.None && h.TailOmega == 0, ""); }
        { // the drill: surprises come in time, a good landing counts once
            var d = new Drill(3) { When = 2, What = Fault.Cell, Within = 20 }; var h = Air(6); var k = new Hold(h.C); double when = -1; int landed = 0; double y = 6;
            for (int i = 0; i < 60000; i++) { if (h.Fault != Fault.None) { if (when < 0) when = h.Time; y = Math.Max(-0.4, y - 0.0007); } double e = M.Clamp(y - h.Origin.Y, -1, 1) * 0.8 - h.Vel.Y; k.I = M.Clamp(k.I + e * 0.0006, -0.9, 0.9); h.Step(new Controls { FlightMode = 1, SelfLevel = true, Collective = M.Clamp(k.I + e * 0.2, -1, 1) }); if (i % 16 == 0 && d.Step(h, 0.016)) landed++; }
            check("drill: surprise, landing, verdict", when is > 5 and < 21 && landed == 1 && d.Landed && d.Touch < 2.5 && !h.Crashed, $"broke at {when:F1}s, touched at {d.Touch:F1} m/s"); var off = new Drill { When = 0 }; check("drill off means off", !off.Now(Air()), ""); }
    }
}
