using System; using HeliSim;
int fails = 0; void Check(string name, bool ok, string info) { Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {name,-46} {info}"); if (!ok) fails++; }

// a pretend machine: GPU ms per tier at full resolution, CPU ms per tier, screen refresh, does the driver report GPU time
(QualityLogic l, int tierChanges, int scaleChanges, int finished, float fps) Run(float[] gpu, float cpu, float hz, bool timing, int start, float seconds, bool compat = false, bool canSwitch = true, bool search = true, bool vsyncOffInSearch = true, Func<float, float>? extra = null, bool flying = false, float hzTarget = 60, float startScale = 1)
{
    var l = new QualityLogic { Compat = compat, CanChangeRenderer = canSwitch, AutoTier = search, Tier = start, Scale = startScale }; var rng = new Random(3); int tc = 0, sc = 0, fin = 0; float late = 0, count = 0;
    l.SetTarget(hzTarget, search && vsyncOffInSearch ? 0 : hz); if (search) l.BeginSearch(start); else l.NewTier(start);
    for (float t = 0; t < seconds;)
    {
        float g = gpu[l.Tier] * (0.25f + 0.75f * l.Scale * l.Scale) * (extra?.Invoke(t) ?? 1) * (1 + 0.06f * (float)(rng.NextDouble() - 0.5)), c = cpu * (1 + l.Tier * 0.25f), work = Math.Max(g, c) + 0.2f;
        bool capped = hz > 0 && !(l.Searching && vsyncOffInSearch); float ms = capped ? MathF.Ceiling(work / (1000 / hz) - 0.02f) * 1000 / hz : work; if (rng.NextDouble() < 0.01) ms += 25; // stray hitch
        t += ms / 1000; var a = l.Update(ms / 1000, timing ? g : 0, flying); if (t > seconds * 0.6f) { count++; if (ms > 1000 / hzTarget * 1.12f) late++; }
        if (a == QualityLogic.Act.UseTier) { tc++; l.NewTier(l.Tier); } else if (a == QualityLogic.Act.Finished) { fin++; l.SetTarget(hzTarget, hz); l.NewTier(l.Tier); } else if (a == QualityLogic.Act.DropTier) { tc++; l.NewTier(l.Tier); } else if (a == QualityLogic.Act.UseScale) sc++;
    }
    return (l, tc, sc, fin, 100 * (1 - late / Math.Max(1, count)));
}
float[] Gpu(float medium) => new[] { medium * .15f, medium * .45f, medium, medium * 2.1f, medium * 4.2f };
foreach (bool timing in new[] { true, false })
{
    string w = timing ? "gpu timing" : "no gpu timing";
    foreach (var (name, med, cpu, start, lo, hi) in new[] { ("fast desktop", 1.2f, 1.5f, 2, 4, 4), ("RX 580 class", 2.5f, 3f, 2, 3, 4), ("laptop iGPU", 14f, 4f, 1, 1, 2), ("old iGPU", 40f, 6f, 1, 1, 1), ("hopeless on Vulkan", 160f, 6f, 1, 0, 0), ("weak CPU, good GPU", 2f, 11f, 2, 0, 1) })
    {
        var r = Run(Gpu(med), cpu, 60, timing, start, 60); Check($"{name}, {w}", r.finished == 1 && r.l.Tier >= lo && r.l.Tier <= hi && r.tierChanges <= 4, $"tier={(Tier)r.l.Tier} scale={r.l.Scale:F2} tier changes={r.tierChanges} scale changes={r.scaleChanges} on time={r.fps:F0}%");
    }
    { var r = Run(Gpu(6), 3, 60, timing, 2, 120, search: false); Check($"no pointless scaling, {w}", r.l.Scale == 1 && r.scaleChanges == 0, $"scale={r.l.Scale} changes={r.scaleChanges}"); }
    { var r = Run(Gpu(24), 3, 60, timing, 2, 120, search: false); Check($"overload: resolution holds 60, {w}", r.fps > 90 && r.l.Scale < 0.9f && r.scaleChanges < 25 && r.tierChanges == 0, $"scale={r.l.Scale:F2} changes={r.scaleChanges} on time={r.fps:F0}%"); }
    { var r = Run(Gpu(10), 3, 60, timing, 2, 200, search: false, extra: t => t is > 20 and < 50 ? 2.2f : 1); Check($"scale recovers after a busy scene, {w}", r.l.Scale > 0.94f && r.fps > 95, $"scale={r.l.Scale:F2} changes={r.scaleChanges} on time={r.fps:F0}%"); }
    { var r = Run(Gpu(2), 24, 60, timing, 2, 120, search: false); Check($"CPU limit: resolution left alone, {w}", r.l.Scale > 0.9f && r.scaleChanges < 20, $"scale={r.l.Scale:F2} changes={r.scaleChanges}"); }
    { var r = Run(Gpu(90), 4, 60, timing, 2, 60, search: false); Check($"manual choice is never overridden, {w}", r.l.Tier == 2 && r.tierChanges == 0, $"tier={(Tier)r.l.Tier} scale={r.l.Scale:F2}"); }
    { var r = Run(Gpu(4), 3, 60, timing, 2, 60, vsyncOffInSearch: false); Check($"screen cap cannot be lifted, {w}", r.finished == 1 && r.l.Tier is >= 2 and <= 3, $"tier={(Tier)r.l.Tier} on time={r.fps:F0}%"); }
    { var r = Run(Gpu(2.5f), 3, 60, timing, 2, 30, flying: true); Check($"no scene rebuild while flying, {w}", r.tierChanges == 0 && r.finished == 1, $"tier={(Tier)r.l.Tier}"); }
    { var r = Run(Gpu(9), 3, 60, timing, 2, 60, search: false, hzTarget: 144); Check($"144 fps wish on a 60 Hz screen, {w}", r.l.Scale == 1, $"scale={r.l.Scale:F2}"); }
}
{ var r = Run(Gpu(30), 5, 60, false, 0, 60, compat: true, canSwitch: false); Check("OpenGL-only machine can climb", r.l.Tier >= 0 && r.finished == 1, $"tier={(Tier)r.l.Tier} on time={r.fps:F0}%"); }
{ var r = Run(Gpu(400), 30, 60, false, 0, 60, compat: true, canSwitch: false); Check("too slow even on Potato still ends", r.l.Tier == 0 && r.finished == 1, $"scale={r.l.Scale:F2}"); }
{   // every combination, following each relaunch to its end: at most one automatic relaunch, and never for a missing Vulkan twice
    int worst = 0; bool bad = false;
    foreach (bool vulkan in new[] { true, false }) foreach (bool wantGl in new[] { true, false }) foreach (bool startGl in new[] { true, false }) foreach (bool failedBefore in new[] { true, false })
    {
        string asked = startGl ? "gl_compatibility" : "forward_plus"; bool failed = failedBefore && !vulkan, restarted = false; int hops = 0;
        while (hops < 10) { bool gl = asked == "gl_compatibility" || !vulkan; if (asked != "gl_compatibility" && gl) failed = true; if (!RendererPlan.NeedsRestart(wantGl, gl, asked, failed, false, restarted)) { if (vulkan && gl != wantGl) bad = true; break; } asked = wantGl ? "gl_compatibility" : "forward_plus"; restarted = true; hops++; }
        worst = Math.Max(worst, hops);
    }
    Check("renderer change cannot loop", worst == 1 && !bad, $"most relaunches={worst}");
    Check("manual change allowed after a relaunch", RendererPlan.NeedsRestart(false, true, "gl_compatibility", false, true, true), "");
}
{
    var logic = new QualityLogic { AutoTier = true, CanChangeRenderer = true };
    logic.SetTarget(60, 0); logic.BeginSearch(2);
    for (int i = 0; i < 1000 && logic.Tier == 2; i++)
        if (logic.Update(.005f, 5, false) == QualityLogic.Act.UseTier) logic.NewTier(logic.Tier);
    for (int i = 0; i < 200 && logic.Searching; i++) logic.Update(.025f, 25, true);
    Check("keep active tier until menu", logic.Tier == 3 && logic.PendingTier == 2, "");
    Check("apply previous best in menu", logic.Update(.016f, 10, false) == QualityLogic.Act.Finished && logic.Tier == 2 && logic.PendingTier == null, "");
    logic.BeginSearch(0);
    for (int i = 0; i < 200 && logic.Searching; i++) logic.Update(.025f, 25, true);
    Check("defer even a same-tier renderer restart", logic.PendingTier == 0, "");
    logic.Stop(); Check("manual choice cancels pending change", logic.PendingTier == null, "");
}
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails;
