using System;
namespace HeliSim;

/// <summary>Decides quality tier and render scale from measured frame times. No Godot types: tests/QualityTests runs it
/// against simulated machines. Two jobs: a one-off tier search (each tier is measured at most once, so it always ends),
/// then dynamic resolution. A tier found by the search may later drop, never climb, so tiers cannot flap.</summary>
public sealed class QualityLogic
{
    public enum Act { None, UseTier, UseScale, Finished, DropTier }

    public int Tier; public float Scale = 1; public bool Searching { get; private set; }
    public float FrameMs { get; private set; } = 16.7f; public float GpuMs { get; private set; }
    public bool Compat;                 // running on OpenGL
    public bool CanChangeRenderer;      // a restart onto the other renderer is possible
    public bool AutoTier;               // the user left the choice to us
    float target = 16.7f, refresh = 16.7f; // ms per frame wanted; ms per frame the screen allows (0 = uncapped)

    const int N = 512; readonly float[] f = new float[N], gp = new float[N]; int n; float wait, span;
    // A finished search may imply a renderer restart even when the tier is unchanged.
    public int? PendingTier { get; private set; }
    int best = -1, ceiling = 4; readonly bool[] tried = new bool[5];
    float raiseAfter = 6, calm, beforeCut, scaleBeforeCut, quiet, overload; int uselessCuts; bool probing;

    /// <param name="refreshHz">0 when frames are not held back by the screen</param>
    public void SetTarget(float fps, float refreshHz) { target = 1000f / Math.Clamp(fps, 20, 360); refresh = refreshHz > 1 ? 1000f / refreshHz : 0; target = Math.Max(target, refresh); }
    public void BeginSearch(int startTier) { PendingTier = null; Searching = true; Tier = startTier; best = -1; ceiling = Compat ? 3 : 4; Array.Clear(tried); Settle(2f); }
    public void Stop() { PendingTier = null; Searching = false; Settle(1); }
    public void Settle(float seconds) { wait = seconds; n = 0; span = 0; calm = overload = 0; probing = false; }
    public void NewTier(int tier) { Tier = tier; Scale = 1; uselessCuts = 0; quiet = 0; raiseAfter = 6; Settle(2f); }

    static float Median(float[] a, int n) { Span<float> s = stackalloc float[N]; a.AsSpan(0, n).CopyTo(s); s = s[..n]; s.Sort(); return s[n / 2]; }

    /// <summary>Call every frame. <paramref name="gpuMs"/> is 0 when the driver cannot say.</summary>
    public Act Update(float dt, float gpuMs, bool flying)
    {
        if (!flying && PendingTier is int next)
        {
            PendingTier = null;
            return Finish(next);
        }
        if (wait > 0) { wait -= dt; return Act.None; }
        if (n < N) { f[n] = dt * 1000; gp[n] = gpuMs is > 0 and < 1000 ? gpuMs : 0; n++; } span += dt;
        if (span < (Searching ? 1.0f : 0.5f) || n < 5) return Act.None;
        FrameMs = Median(f, n); GpuMs = Math.Min(Median(gp, n), FrameMs); float took = span; n = 0; span = 0;
        return Searching ? Search(flying) : Resolution(took, flying);
    }

    // a frame time that merely matches the screen says nothing about how busy the machine is
    bool Capped => refresh > 0 && FrameMs < refresh * 1.1f && FrameMs > refresh * 0.9f;
    /// <summary>Best estimate of the milliseconds of work per frame, whichever of CPU and GPU is slower; 0 = unknown but keeping up.</summary>
    float Load => Capped ? GpuMs : Math.Max(GpuMs, FrameMs);

    Act Search(bool flying)
    {
        tried[Tier] = true; float load = Load; bool good = load < target * 0.8f; if (good) best = Math.Max(best, Tier); else ceiling = Math.Min(ceiling, Tier - 1);
        if (flying)
        {
            PendingTier = good || best < 0 ? Tier : best;
            return Finish(Tier); // resolution still follows the tier actually in use
        }
        // each tier costs roughly twice the one below, and one that turns out too slow is dropped again. Unknown load: go one up and see, but not to the very top
        bool room = load > 0 ? load < target * 0.50f : Tier < 3;
        if (good && room && Tier < ceiling && !tried[Tier + 1]) { Tier++; return Act.UseTier; }
        if (good) return Finish(Tier);
        int floor = Compat || !CanChangeRenderer ? 0 : 1;
        if (Tier > floor) { if (best >= 0) return Finish(best); Tier--; return tried[Tier] ? Finish(Tier) : Act.UseTier; }
        // Low is still too slow. Lower resolution can roughly halve the load; if that is not enough, use the OpenGL tier
        return Finish(Tier == 1 && load * 0.5f > target ? 0 : Tier);
    }
    Act Finish(int t) { Searching = false; Tier = t; Settle(1); return Act.Finished; }

    Act Resolution(float took, bool flying)
    {
        var q = Quality.Get((Tier)Tier); quiet = Math.Max(0, quiet - took); float load = GpuMs > 0 ? GpuMs : 0; bool late = FrameMs > target * 1.12f;
        if (GpuMs > 0)
        {
            if (late && GpuMs > target * 0.7f) load = Math.Max(load, FrameMs);
            if (load > target * 0.92f && Scale > q.MinRenderScale) return Cut(q, Math.Clamp(MathF.Sqrt(target * 0.80f / load), 0.75f, 0.95f));
            overload = (load > target * 1.1f || late) && Scale <= q.MinRenderScale + 0.01f ? overload + took : 0;
            float up = Math.Min(q.MaxRenderScale, Scale + 0.05f), predicted = GpuMs * (up * up) / (Scale * Scale); // only go up if it will still fit
            if (Scale < q.MaxRenderScale && !late && predicted < target * 0.80f) { if ((calm += took) > 1.5f) { calm = 0; return Set(up); } } else calm = 0;
        }
        else
        {   // no GPU timing: judge by missed frames, and learn whether lowering the resolution helps at all
            if (probing) { probing = false; if (late) { raiseAfter = Math.Min(180, raiseAfter * 2); calm = 0; return Set(Scale - 0.05f); } raiseAfter = Math.Max(6, raiseAfter * 0.75f); }
            if (late)
            {
                calm = 0;
                if (beforeCut > 0) { if (FrameMs > beforeCut * 0.96f) uselessCuts++; else uselessCuts = 0; beforeCut = 0; if (uselessCuts >= 2) { uselessCuts = 0; quiet = 30; return Set(scaleBeforeCut); } } // the processor is the limit
                if (Scale > q.MinRenderScale && quiet <= 0) { if (uselessCuts == 0) scaleBeforeCut = Scale; beforeCut = FrameMs; return Cut(q, Math.Clamp(MathF.Sqrt(target / FrameMs), 0.75f, 0.92f)); }
                overload += took;
            }
            else { beforeCut = 0; uselessCuts = 0; overload = 0; if (Scale < q.MaxRenderScale && (calm += took) > raiseAfter) { calm = 0; probing = true; return Set(Scale + 0.05f); } }
        }
        // still too slow at the lowest resolution: give up detail, but only between flights
        if (AutoTier && overload > 5 && !flying && Tier > (Compat || !CanChangeRenderer ? 0 : 1)) { overload = 0; Tier--; return Act.DropTier; }
        return Act.None;
    }
    Act Cut(Quality q, float by) => Set(Math.Max(q.MinRenderScale, MathF.Floor(Scale * by * 20 + 0.001f) / 20));
    Act Set(float s) { var q = Quality.Get((Tier)Tier); s = Math.Clamp(MathF.Round(s * 20) / 20, q.MinRenderScale, q.MaxRenderScale); if (Math.Abs(s - Scale) < 0.01f) return Act.None; Scale = s; wait = 0.25f; n = 0; span = 0; return Act.UseScale; }
}

/// <summary>When to relaunch on the other renderer. Kept apart from Godot so the no-loop rule can be tested.</summary>
public static class RendererPlan
{
    /// <param name="asked">renderer the configuration asked for at start-up</param>
    /// <param name="vulkanFailed">an earlier start asked for Vulkan and did not get it, on this same GPU</param>
    /// <param name="byUser">the user picked this tier just now</param>
    /// <param name="restarted">this process was itself started by a renderer change</param>
    public static bool NeedsRestart(bool tierWantsGl, bool runningGl, string asked, bool vulkanFailed, bool byUser, bool restarted)
    {
        if (tierWantsGl == runningGl) return false;
        if (restarted && !byUser) return false;                             // one automatic relaunch at most: cannot loop
        bool fellBack = runningGl && asked != "gl_compatibility";
        return tierWantsGl || !(fellBack || vulkanFailed);                  // do not ask again for a Vulkan that is not there
    }
}
