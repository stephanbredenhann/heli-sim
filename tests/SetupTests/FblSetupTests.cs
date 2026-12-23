using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using HeliSim.Fbl; using HeliSim.Physics;

/// <summary>Brand definitions, stored settings, and whether each brand's starting values really fly.</summary>
static class FblSetupTests
{
    static int fails;
    static void Check(string name, bool ok, string info = "", bool quiet = false) { if (!ok) fails++; if (!ok || !quiet) Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {name,-52} {info}"); }

    /// <summary>Everything finite and inside what the engine copes with.</summary>
    static string Insane(FblTune t)
    {
        foreach (var f in typeof(FblTune).GetFields())
        {
            object v = f.GetValue(t)!; foreach (double x in v is double d ? new[] { d } : v as double[] ?? Array.Empty<double>()) if (!double.IsFinite(x)) return f.Name + " not finite";
        }
        string? Out(string n, double lo, double hi, params double[] v) => v.Any(x => x < lo || x > hi) ? $"{n} {string.Join("/", v)}" : null;
        return Out("P", 0, 9, t.P) ?? Out("I", 0, 9, t.I) ?? Out("D", -0.51, 9, t.D) ?? Out("F", 0, 5, t.F) ?? Out("Boost", 0, 4, t.Boost) ?? Out("rate", -2000, 2000, t.MaxRate) ?? Out("expo", -0.5, 1, t.Expo) ?? Out("deadband", 0, 0.2, t.Deadband)
            ?? Out("response", 0.1, 4, t.Response) ?? Out("tail", 0, 9, t.TailP, t.TailI) ?? Out("TailD", -0.5, 5, t.TailD) ?? Out("TailF", 0, 4, t.TailF) ?? Out("stop", 0, 4, t.StopCw, t.StopCcw) ?? Out("TailFF", -5, 5, t.TailCollectiveFF, t.TailCyclicFF)
            ?? Out("collective", -1, 1, t.CollectiveMax, t.CollectiveMin) ?? Out("ring", 0, 1, t.CyclicRing) ?? Out("limits", 0, 1, t.TailLimitCw, t.TailLimitCcw) ?? Out("decay", 0, 20, t.IDecay) ?? Out("head", 0, 6500, t.HeadSpeeds) ?? Out("gov", 0, 9, t.GovP, t.GovI, t.GovF)
            ?? Out("spool", 0.2, 61, t.SpoolSeconds) ?? Out("bailout", 0.2, 61, t.BailoutSeconds) ?? Out("level", 0, 90, t.LevelAngle) ?? Out("LevelGain", 0, 6, t.LevelGain) ?? Out("rescue", 0, 13, t.RescueCollectiveDeg) ?? Out("RescueSeconds", 0.1, 16, t.RescueSeconds) ?? "";
    }
    static bool Same(FblTune a, FblTune b) => typeof(FblTune).GetFields().All(f => f.GetValue(a) is Array x ? x.Cast<object>().SequenceEqual(((Array)f.GetValue(b)!).Cast<object>()) : Equals(f.GetValue(a), f.GetValue(b)));

    public static int Run()
    {
        fails = 0; string dir = Path.Combine(Path.GetTempPath(), "fblsetup-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try { Data(); Storage(dir); foreach (var c in HeliConfig.All) foreach (var b in FblBrands.All) Fly(c, b, dir); }
        finally { Directory.Delete(dir, true); }
        return fails;
    }

    static void Data()
    {
        foreach (var b in FblBrands.All)
        {
            var all = b.All.ToList(); Check($"{b.Name}: ids unique", all.Select(p => p.Id).Distinct().Count() == all.Count, $"{all.Count} settings, {all.Count(p => p.Effect != Effect.None)} act; ranges maker/reported/sim {string.Join("/", Enum.GetValues<Basis>().Select(k => all.Count(p => p.RangeBasis == k)))}, defaults {string.Join("/", Enum.GetValues<Basis>().Select(k => all.Count(p => p.DefaultBasis == k)))}");
            foreach (var p in all)
            {
                Check($"{b.Id}.{p.Id} definition", p.Min < p.Max && p.Step > 0 && p.Default >= p.Min && p.Default <= p.Max && p.Clean(p.Default) == p.Default && p.Help.Length > 5 && p.Label != "" && (p.Options == null || p.Options.Length == (int)p.Max + 1), $"{p.Min}..{p.Max} default {p.Default} cleans to {p.Clean(p.Default)}", true);
                foreach (var c in HeliConfig.All) for (int k = 0; k < 3; k++) { double raw = p.Start?.Invoke(c, k) ?? p.Default; Check($"{b.Id}.{p.Id} start in range", Math.Abs(p.StartFor(c, k) - raw) <= p.Step / 2 + 1e-9, $"{raw}", true); }
            }
            foreach (var s in b.Setup) foreach (var id in s.Params) Check($"{b.Id} step '{s.Title}' uses {id}", b.Find(id) != null, "", true);
            Check($"{b.Name}: first set-up", b.Setup.Length >= 5 && b.Unknown.All(u => b.Find(u) is { Options: not null } && b.Setup.Any(s => s.Params.Contains(u))) && new[] { BenchCheck.Collective, BenchCheck.CyclicStick, BenchCheck.CyclicGyro, BenchCheck.RudderStick, BenchCheck.RudderGyro }.All(k => b.Setup.Any(s => s.Check == k)), $"{b.Setup.Length} steps");
        }
        // every setting that claims an effect changes the tune, and both ends stay sane
        foreach (var c in HeliConfig.All) foreach (var b in FblBrands.All)
        {
            var s = FblSetup.Load("", c.Id); s.Brand = b.Id; var basis = new FblTune[3]; for (int k = 0; k < 3; k++) { basis[k] = s.Compile(k, c); Check($"{c.Id} {b.Id} defaults, bank {k + 1}", Insane(basis[k]) == "", Insane(basis[k]), true); }
            foreach (var p in b.All)
            {
                bool acts = false; foreach (double v in new[] { p.Min, p.Max }) { s.Set(p.Id, 0, v); var t = s.Compile(0, c); string bad = Insane(t); Check($"{c.Id} {b.Id}.{p.Id} = {p.Show(v)}", bad == "", bad, true); acts |= !Same(t, basis[0]); }
                s.Reset(p.Id, 0); Check($"{b.Id}.{p.Id} effect as labelled", acts == (p.Effect != Effect.None), $"acts={acts}, says {p.Effect}", true);
            }
            foreach (bool top in new[] { false, true }) { foreach (var p in b.All) if (p.Options == null) s.Set(p.Id, 0, top ? p.Max : p.Min); var t = s.Compile(0, c); bool finite = typeof(FblTune).GetFields().All(f => f.GetValue(t) is double[] a ? a.All(double.IsFinite) : f.GetValue(t) is not double d || double.IsFinite(d)); Check($"{c.Id} {b.Id} everything at {(top ? "max" : "min")}", finite, "", true); }
        }
        Console.WriteLine($"  ...  {FblBrands.All.Sum(b => b.All.Count())} settings checked at min, max and start on both helicopters");
    }

    static void Storage(string dir)
    {
        var s = FblSetup.Load(dir, "trex450"); s.Brand = "rotorflight"; s.Set("p_roll", 1, 63); s.Set("gov_spoolup", 2, 7.5); s.Brand = "spirit"; s.Set("cyc_gain", 0, 40); s.Save();
        var r = FblSetup.Load(dir, "trex450"); Check("save and load", r.Brand == "spirit" && r.Get("cyc_gain", 0) == 40 && r.Get("cyc_gain", 1) == 55 && r.Problem == "");
        r.Brand = "rotorflight"; Check("brand switch keeps values", r.Get("p_roll", 1) == 63 && r.Get("p_roll", 0) == 50); Check("unbanked setting is shared", r.Get("gov_spoolup", 0) == 7.5);
        r.CopyBank(1, 2); Check("copy bank", r.Get("p_roll", 2) == 63 && r.Get("gov_rpm", 2) == 2800, $"{r.Get("gov_rpm", 2)} rpm"); Check("compare", r.Changes(1).Select(p => p.Id).SequenceEqual(new[] { "p_roll", "gov_spoolup" }), string.Join(",", r.Changes(1).Select(p => p.Id)));
        r.ResetToDefaults(); Check("reset", r.Changes(0).Count + r.Changes(1).Count + r.Changes(2).Count == 0); r.Brand = "spirit"; Check("reset leaves other brands alone", r.Get("cyc_gain", 0) == 40);
        Check("helicopters are separate", FblSetup.Load(dir, "trex700").Changes(0).Count == 0 && FblSetup.Load(dir, "trex700").Brand == "rotorflight"); r.Set("cyc_gain", 0, 1e9); Check("out of range is limited", r.Get("cyc_gain", 0) == 100); r.Set("cyc_gain", 0, double.NaN); Check("not a number is refused", r.Get("cyc_gain", 0) == 55);
        string f = Path.Combine(dir, "fbl_trex450.json"); File.WriteAllText(f, "{\"Brand\":\"spirit\",\"Values\":{\"spirit\":{\"cyc_gain\":[900,1,2],\"gone\":[1,2,3],\"speed_cyc\":[1]},\"nobody\":{}}}"); r = FblSetup.Load(dir, "trex450"); Check("old or edited file", r.Get("cyc_gain", 0) == 100 && r.Get("speed_cyc", 0) == 250);
        File.WriteAllText(f, "{ nonsense"); r = FblSetup.Load(dir, "trex450"); Check("broken file falls back and is kept", r.Problem != "" && r.Changes(0).Count == 0 && File.Exists(f + ".bad"));
    }

    static void Fly(HeliConfig c, FblBrand b, string dir)
    {
        var s = FblSetup.Load(Path.Combine(dir, "none"), c.Id); s.Brand = b.Id; string n = $"{c.Name}, {b.Name}"; var h = new Heli(c, new FlatWorld()); h.Fc.Tune = s.Compile(1, c); double hov = c.R < 0.5 ? 0.45 : 0.4;
        void Go(Controls u, double sec, Action? each = null) { for (int i = 0; i < sec * 1000; i++) { h.Step(u); each?.Invoke(); } }
        Controls Hover() { double e = Math.Clamp(-h.Vel.Y, -3, 3); hov = Math.Clamp(hov + e * 0.0006, -1, 1); return new Controls { FlightMode = 1, Collective = Math.Clamp(hov + e * 0.15, -1, 1) }; }
        // spool up and lift off on the starting values
        double t = 0; while (h.HeadRpm < 0.97 * c.HeadSpeeds[1] && t < 40) { h.Step(new Controls { FlightMode = 1, Collective = -0.2 }); t += 0.001; }
        double yaw = 0; for (int i = 0; i < 4000; i++) { var u = new Controls { FlightMode = 1, SelfLevel = true, Collective = Math.Min(0.6, -0.2 + i * 0.0006) }; h.Step(u); if (h.Origin.Y > 0.3) yaw = Math.Max(yaw, Math.Abs(h.W.Y / M.Deg)); }
        bool up = !h.Crashed && h.Origin.Y > 1;
        // hands-off steadiness, rotation at full stick, and stops
        h.PlaceInAir(new V3(0, 80, 0), 0, c.HeadSpeeds[1]); for (int i = 0; i < 2500; i++) h.Step(Hover()); double shake = 0; for (int i = 0; i < 500; i++) { h.Step(Hover()); shake = Math.Max(shake, h.W.Length / M.Deg); } double lean = Math.Acos(h.Att.Rotate(V3.Up).Y) / M.Deg;
        var tune = h.Fc.Tune; var got = new double[3]; var rest = new double[3];
        for (int a = 0; a < 3; a++)
        {
            h.PlaceInAir(new V3(0, 80, 0), 0, c.HeadSpeeds[1]); for (int i = 0; i < 1000; i++) h.Step(Hover());
            var u = Hover(); if (a == 0) u.Aileron = 1; else if (a == 1) u.Elevator = 1; else u.Rudder = 1; double sum = 0; for (int i = 0; i < 700; i++) { h.Step(u); if (i >= 550) sum -= (a == 0 ? h.W.Z : a == 1 ? h.W.X : h.W.Y) / M.Deg; }
            got[a] = sum / 150; u.Aileron = u.Elevator = u.Rudder = 0; Go(u, 0.45); double w = 0; Go(u, 0.3, () => w = Math.Max(w, Math.Abs(a == 0 ? h.W.Z : a == 1 ? h.W.X : h.W.Y) / M.Deg)); rest[a] = w;
        }
        // a collective punch must not let the tail go or the rotor sag, and rescue must save an inverted helicopter
        h.PlaceInAir(new V3(0, 80, 0), 0, c.HeadSpeeds[1]); for (int i = 0; i < 1500; i++) h.Step(Hover()); double kick = 0, low = 1e9; Go(new Controls { FlightMode = 1, Collective = 0.9 }, 1.0, () => { kick = Math.Max(kick, Math.Abs(h.W.Y) / M.Deg); low = Math.Min(low, h.HeadRpm); });
        h.PlaceInAir(new V3(0, 80, 0), 0, c.HeadSpeeds[1]); h.Att = Q4.AxisAngle(V3.Back, Math.PI * 0.95); h.Main.DiscWorld = h.Att.Rotate(V3.Up); Go(new Controls { FlightMode = 1, Rescue = true }, 4); double upright = h.Att.Rotate(V3.Up).Y, sink = h.Vel.Y;
        bool ok = up && t < 25 && yaw < 60 && shake < 12 && lean < 15 && kick < 90 && low > 0.85 * c.HeadSpeeds[1] && upright > 0.95 && sink > 0; for (int a = 0; a < 3; a++) ok &= Math.Abs(got[a] / tune.MaxRate[a] - 1) < 0.15 && rest[a] < 25;
        Check(n + " flies", ok, $"spool {t:F0}s lift-off yaw {yaw:F0} | still {shake:F1}°/s lean {lean:F0}° | rates {got[0]:F0}/{got[1]:F0}/{got[2]:F0} of {tune.MaxRate[0]:F0}/{tune.MaxRate[1]:F0}/{tune.MaxRate[2]:F0}, after stop {rest[0]:F0}/{rest[1]:F0}/{rest[2]:F0} | punch tail {kick:F0}°/s rpm {low / c.HeadSpeeds[1]:P0} | rescue up {upright:F2} climb {sink:F1}");
        // each wrong direction has to be noticed at lift-off, alone
        var missed = new List<string>(); foreach (var id in b.Unknown)
        {
            s.Set(id, 1, 1); var g = new Heli(c, new FlatWorld()); g.Fc.Tune = s.Compile(1, c); g.PlaceInAir(new V3(0, 0.02, 0), 0, c.HeadSpeeds[1]); double spin = 0, tilt = 1; for (int i = 0; i < 5000 && !g.Crashed; i++) { g.Step(new Controls { FlightMode = 1, Collective = Math.Min(0.65, i * 0.0006), Aileron = i % 1000 < 60 ? 0.2 : 0, Elevator = i % 1000 < 60 ? 0.2 : 0 }); spin = Math.Max(spin, Math.Abs(g.W.Y) / M.Deg); tilt = Math.Min(tilt, g.Att.Rotate(V3.Up).Y); }
            if (!g.Crashed && spin < 300 && tilt > 0.5 && g.Origin.Y > 0.5) missed.Add(id); s.Reset(id, 1);
        }
        Check(n + ": wrong directions bite", missed.Count == 0, missed.Count == 0 ? $"{b.Unknown.Length} tried" : "unnoticed: " + string.Join(", ", missed));
    }
}
