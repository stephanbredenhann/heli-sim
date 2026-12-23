using System; using Godot;
namespace HeliSim;

/// <summary>Connects QualityLogic to the running game: measures, then applies what it decides.</summary>
public sealed class AutoQuality
{
    readonly Game g; readonly QualityLogic logic = new(); Rid vp; float fakeMs;
    public bool Searching => logic.Searching; public float Scale => logic.Scale; public float GpuMs { get; private set; }
    public AutoQuality(Game game) { g = game; vp = game.GetViewport().GetViewportRid(); }

    /// <summary>Starting point for the search, from what the driver says about the hardware.</summary>
    public static int Guess(bool compat)
    {
        if (compat) return 0;
        return RenderingServer.GetVideoAdapterType() switch { RenderingDevice.DeviceType.DiscreteGpu => 2, RenderingDevice.DeviceType.IntegratedGpu => 1, RenderingDevice.DeviceType.VirtualGpu => 1, _ => 0 };
    }
    public void Configure(bool compat, bool canChangeRenderer, bool autoTier, float fps, bool vsync)
    { logic.Compat = compat; logic.CanChangeRenderer = canChangeRenderer; logic.AutoTier = autoTier; logic.SetTarget(fps, vsync ? Math.Max(0, DisplayServer.ScreenGetRefreshRate()) : 0); }
    public void Begin() => logic.BeginSearch((int)g.Quality.Tier);
    public void Stop() => logic.Stop();
    public void NewTier(int tier) { logic.NewTier(tier); GpuMs = 0; }
    /// <summary>Test hook: pretend the GPU needs this many ms at full resolution.</summary>
    public void Fake(float ms) => fakeMs = ms;

    public void Update(float dt, bool flying)
    {
        float m = fakeMs > 0 ? fakeMs * logic.Scale * logic.Scale : (float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp);
        if (m is > 0 and < 1000) GpuMs = GpuMs <= 0 ? m : GpuMs + (m - GpuMs) * 0.1f;
        switch (logic.Update(dt, m, flying))
        {
            case QualityLogic.Act.UseTier: g.UseTier(logic.Tier); break;
            case QualityLogic.Act.UseScale: g.GetViewport().Scaling3DScale = logic.Scale; break;
            case QualityLogic.Act.Finished: GD.Print($"auto quality: {(Tier)logic.Tier} frame={logic.FrameMs:F1}ms gpu={logic.GpuMs:F1}ms"); if (!flying) g.AutoChose(logic.Tier); else g.EndSearchInFlight(); break;
            case QualityLogic.Act.DropTier: GD.Print($"auto quality: too slow, dropping to {(Tier)logic.Tier}"); g.AutoChose(logic.Tier); break;
        }
    }
}
