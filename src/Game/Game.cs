using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using Godot; using HeliSim.Physics; using HeliSim.Fpv;
namespace HeliSim;

public partial class Game : Node3D, IGame
{
    public GameState State { get; private set; } = GameState.Menu; public Settings Settings { get; private set; } = null!; public Heli Sim { get; private set; } = null!; public RadioInput Radio { get; private set; } = null!;
    public Quality Quality { get; private set; } = Quality.Get(Tier.Medium); public bool TuningQuality => auto.Searching; public bool IsCompatibility { get; private set; } public string GpuName { get; private set; } = "";
    public float Fps { get; private set; } = 60; public float GpuMs => auto.GpuMs; public float PhysicsMs { get; private set; } public float RenderScale => auto.Scale; public bool ShowPerf { get; set; }
    public View View { get => cam.Mode; set { cam.Mode = value; cam.Snap(); } }

    FlyingField field = null!; HeliView view = null!; PilotCamera cam = null!; HeliAudio? audio; Ui? ui; AutoQuality auto = null!; double acc; Demo? demo;
    readonly Dictionary<string, string> args = new(); double shotAt = -1; string shotPath = ""; readonly List<float> frames = new(); double runFor = -1, ran; ulong lastFrame;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { var kv = a.TrimStart('-').Split('=', 2); args[kv[0]] = kv.Length > 1 ? kv[1] : "1"; }
        bool test = args.ContainsKey("demo") || args.ContainsKey("shot"); testRun = test;
        Settings = test ? new Settings() : Settings.Load(); auto = new AutoQuality(this);
        IsCompatibility = RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility"; GpuName = RenderingServer.GetVideoAdapterName();
        if (args.TryGetValue("tier", out var ts)) Settings.Tier = int.Parse(ts); if (args.TryGetValue("heli", out var hs)) Settings.Heli = hs; if (args.TryGetValue("sky", out var ss)) Settings.Sky = ss;
        GD.Print($"gpu={GpuName} renderer={RenderingServer.GetCurrentRenderingMethod()} tier={Settings.Tier}");
        GetTree().AutoAcceptQuit = false;
        Input.UseAccumulatedInput = false; RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);

        field = new FlyingField { Name = "Field" }; AddChild(field);
        Edge = HeliSim.Edge.EdgeRadio.Load(System.IO.Path.Combine(DataDir, "edge")); if (args.ContainsKey("edge")) Edge.Enabled = true;
        Radio = new RadioInput(Settings); Radio.ResetPressed += ResetHeli; Radio.RadioLost += () => { if (demo == null) OpenMenu(); };
        Input.JoyConnectionChanged += Radio.ConnectionChanged;
        Radio.PreferenceChanged += SaveSettings;
        view = new HeliView { Name = "Heli" }; AddChild(view); cam = new PilotCamera { Name = "Camera", Stand = field.PilotPosition }; AddChild(cam); cam.MakeCurrent();
        audio = new HeliAudio { Name = "Audio" }; AddChild(audio); droneAudio = new DroneAudio { Name = "DroneAudio" }; AddChild(droneAudio);
        NoteVulkan();
        if (!testRun && !forcedRenderer && Settings.Tier >= 0 && NeedsRestart(Settings.Tier, false))
            Settings.Tier = -1; // stale or missing renderer override, measure on the running renderer
        bool search = Settings.Tier < 0; UseTier(search ? AutoQuality.Guess(IsCompatibility) : Settings.Tier); LoadHeli(Settings.Heli);
        ui = new Ui { Name = "Ui" }; AddChild(ui); ui.Init(this);
        fixedScale = args.ContainsKey("fixedscale"); ConfigureAuto(); if (search) auto.Begin(); ApplyAll(); if (args.TryGetValue("fakegpu", out var fg)) auto.Fake(float.Parse(fg, System.Globalization.CultureInfo.InvariantCulture));
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; // no blocking full collections in flight
        if (args.TryGetValue("demo", out var d)) { demo = new Demo(d); if (Drone != null) { if (d == "race") { pilot = new AutoPilot(Course!); if (args.TryGetValue("pace", out var pc)) pilot.Pace = double.Parse(pc, System.Globalization.CultureInfo.InvariantCulture); Drone.PlaceInAir(new V3(-8, 1.5, -16), Course!.StartYaw); } if (args.TryGetValue("at", out var ap)) { var v = ap.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); Drone.PlaceInAir(new V3(v[0], v[1], v[2]), -v[3] * M.Deg); } } Fly(); }
        if (args.TryGetValue("view", out var vw)) View = Enum.Parse<View>(vw, true);
        if (args.TryGetValue("film", out var fm)) { cam.Film = fm == "none" ? " " : fm; ui.Visible = fm == "none"; ApplyAll(); }
        if (args.TryGetValue("shot", out var sp)) shotPath = sp; runFor = args.TryGetValue("time", out var tm) ? double.Parse(tm, System.Globalization.CultureInfo.InvariantCulture) : test ? 8 : -1; if (args.ContainsKey("perf")) ShowPerf = true;
        if (demo != null && Drone == null && !args.ContainsKey("spool")) Sim.PlaceInAir(new V3(0, demo is null ? 0 : 2, 0), 0, Sim.C.HeadSpeeds[1]);
    }
    bool testRun;

    void LoadHeli(string id)
    {
        if (IsDrone(id)) { LoadDrone(id); return; } if (Drone != null) UnloadDrone(); Fresh();
        var cfg = HeliConfig.All.FirstOrDefault(c => c.Id == id) ?? HeliConfig.Trex700(); var parts = Of(Settings.Builds, cfg.Id); parts.Apply(cfg); view.Build = parts; Sim = new Heli(cfg, field); Fbl = HeliSim.Fbl.FblSetup.Load(DataDir, cfg.Id); SetBank(1); var s = field.HeliStart; Sim.Reset(new V3(s.X, 0, s.Z), 0); view.Init(Sim, field); audio?.Init(Sim); cam.Snap(); ApplySim();
        view.Night = field.Night; view.Configure(Quality.ShadowSize > 0, -field.SunDirection);
    }

    public void UseTier(int t)
    {
        t = Math.Clamp(t, 0, Quality.All.Length - 1); var q = Quality.Get((Tier)t);
        if (IsCompatibility) q = q with { Taa = false, Ssao = false, Ssil = false, Sdfgi = false, VolumetricFog = false };
        Quality = q; var vp = GetViewport(); vp.Msaa3D = q.Msaa switch { 8 => Viewport.Msaa.Msaa8X, 4 => Viewport.Msaa.Msaa4X, 2 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Disabled };
        vp.UseTaa = q.Taa; vp.ScreenSpaceAA = q.Msaa == 0 && !IsCompatibility ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled; vp.MeshLodThreshold = 1f / q.LodBias; vp.Scaling3DMode = IsCompatibility ? Viewport.Scaling3DModeEnum.Bilinear : Viewport.Scaling3DModeEnum.Fsr; vp.Scaling3DScale = 1;
        vp.AnisotropicFilteringLevel = t switch { 0 => Viewport.AnisotropicFiltering.Anisotropy2X, 1 => Viewport.AnisotropicFiltering.Anisotropy4X, _ => Viewport.AnisotropicFiltering.Anisotropy16X };
        var sw = Stopwatch.StartNew(); field.SetSky(Settings.Sky); field.Build(q); view.Lite = q.Tier <= Tier.Low; view.Night = field.Night; if (Sim != null) view.Configure(q.ShadowSize > 0, -field.SunDirection); if (Drone != null) { ShowPark(); droneView!.Init(Drone, field, field.Night, q.ShadowSize > 0); } StartWarmUp(); auto.NewTier(t); GD.Print($"tier {q.Tier} built in {sw.ElapsedMilliseconds} ms");
    }
    // --- warm-up: look once in every direction behind a cover, so nothing is compiled or uploaded for the first time in flight
    int warmStep = -1; CanvasLayer? cover;
    void StartWarmUp()
    {
        warmStep = 0; if (cover != null) { cover.Visible = true; return; }
        cover = new CanvasLayer { Layer = 100 }; var c = new ColorRect { Color = new Color(0.07f, 0.09f, 0.11f) }; c.SetAnchorsPreset(Control.LayoutPreset.FullRect); cover.AddChild(c);
        var l = new Label { Text = "Preparing the field", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; l.SetAnchorsPreset(Control.LayoutPreset.FullRect); l.AddThemeFontSizeOverride("font_size", 26); c.AddChild(l); AddChild(cover);
    }
    bool WarmUp()
    {
        if (warmStep < 0) return false; int n = 8 + (Quality.Tier >= Tier.High ? 6 : 0); // the extra passes walk out towards the trees
        if (warmStep >= n) { warmStep = -1; cover!.Visible = false; cam.Snap(); return false; }
        cam.Fov = 75; float a = warmStep * Mathf.Pi / 4; var o = warmStep < 8 ? field.PilotPosition : new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * 45; o.Y = (float)field.Height(o.X, o.Z) + 1.7f; cam.GlobalPosition = o; cam.LookAt(o + new Vector3(MathF.Sin(a), -0.05f, MathF.Cos(a)), Vector3.Up); warmStep++; return true;
    }

    // --- renderer choice. It can only change at start-up, so it is kept in user://renderer.cfg (read by the engine) and the sim relaunches.
    const string RendererFile = "user://renderer.cfg", VulkanFile = "user://vulkan_failed.txt";
    static string AskedRenderer => ProjectSettings.GetSettingWithOverride("rendering/renderer/rendering_method").AsString();
    bool vulkanFailed, restarted, forcedRenderer;
    // Godot removes engine options from OS.GetCmdlineArgs(), and an embedded
    // CLR can receive a different argv from the original desktop process.
    static bool HasRendererOverride()
    {
        string[] argv = System.Environment.GetCommandLineArgs();
        if (OperatingSystem.IsLinux())
        {
            try { argv = System.IO.File.ReadAllText("/proc/self/cmdline").Split('\0'); }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        else if (OperatingSystem.IsWindows()) argv = System.Environment.CommandLine.Split(' ');
        return argv.Select(a => a.Trim('"')).TakeWhile(a => a is not ("--" or "++"))
            .Any(a => a == "--rendering-method" || a.StartsWith("--rendering-method="));
    }
    /// <summary>Remember a start that wanted Vulkan and did not get it, per GPU, so we never keep asking for it.</summary>
    void NoteVulkan()
    {
        restarted = args.ContainsKey("restarted");
        forcedRenderer = HasRendererOverride();
        if (forcedRenderer) return;
        bool fellBack = IsCompatibility && AskedRenderer != "gl_compatibility";
        if (fellBack) { using var f = FileAccess.Open(VulkanFile, FileAccess.ModeFlags.Write); f?.StoreString(GpuName); GD.Print("renderer: Vulkan is not available, using OpenGL"); }
        else if (!IsCompatibility && FileAccess.FileExists(VulkanFile)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(VulkanFile));
        vulkanFailed = fellBack || (FileAccess.FileExists(VulkanFile) && FileAccess.GetFileAsString(VulkanFile) == GpuName);
    }
    bool NeedsRestart(int tier, bool byUser) => (!forcedRenderer || byUser) && RendererPlan.NeedsRestart(tier >= 0 && Quality.Get((Tier)tier).Compatibility, IsCompatibility, forcedRenderer && IsCompatibility ? "gl_compatibility" : AskedRenderer, vulkanFailed, byUser, restarted);
    public bool TierNeedsRestart(int tier) => NeedsRestart(tier, true);
    public void SetTier(int tier)
    {
        if (NeedsRestart(tier, true)) { Restart(tier, tier < 0); return; }
        Settings.Tier = tier; Settings.TierWasAuto = tier < 0; SaveSettings();
        auto.Stop(); UseTier(tier < 0 ? AutoQuality.Guess(IsCompatibility) : tier); ConfigureAuto(); if (tier < 0) { auto.Begin(); ApplyVsync(); }
    }
    public void EndSearchInFlight() { ApplyVsync(); ConfigureAuto(); }
    public void AutoChose(int tier)
    {
        ApplyVsync();
        if (NeedsRestart(tier, false)) { Restart(tier, true); return; }
        Settings.Tier = tier; Settings.TierWasAuto = true; SaveSettings();
        if (tier != (int)Quality.Tier) UseTier(tier);
        ConfigureAuto();
    }
    void ConfigureAuto() => auto.Configure(IsCompatibility, NeedsRestart(IsCompatibility ? 1 : 0, false), Settings.Tier < 0 || Settings.TierWasAuto, Settings.TargetFps, Settings.Vsync && !auto.Searching && !args.ContainsKey("novsync"));
    void ApplyVsync()
    {   // the tier search needs honest frame times, so the screen may not hold frames back while it runs
        bool sync = Settings.Vsync && !auto.Searching && !args.ContainsKey("novsync"); var want = sync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        if (DisplayServer.WindowGetVsyncMode() != want) DisplayServer.WindowSetVsyncMode(want); Engine.MaxFps = sync || testRun || auto.Searching ? 0 : Math.Max(30, Settings.TargetFps);
    }
    void Restart(int tier, bool automatic)
    {
        if (State != GameState.Menu || (testRun && !args.ContainsKey("allow-restart"))) return;
        bool compat = tier >= 0 && Quality.Get((Tier)tier).Compatibility;
        string method = compat ? "gl_compatibility" : "forward_plus";
        const string key = "renderer/rendering_method", temp = RendererFile + ".tmp";
        using var cfg = new ConfigFile(); using var verify = new ConfigFile();
        if (FileAccess.FileExists(RendererFile) && cfg.Load(RendererFile) != Error.Ok)
        {
            GD.PushWarning("Cannot read renderer settings. Keeping the current renderer."); return;
        }
        cfg.SetValue("rendering", key, method);
        if (cfg.Save(temp) != Error.Ok || verify.Load(temp) != Error.Ok ||
            verify.GetValue("rendering", key, "").AsString() != method)
        {
            GD.PushWarning("Cannot save renderer settings. Keeping the current renderer."); return;
        }
        var previous = (Settings.Tier, Settings.TierWasAuto);
        Settings.Tier = tier; Settings.TierWasAuto = automatic;
        if ((!testRun && !Settings.Save()) ||
            DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temp), ProjectSettings.GlobalizePath(RendererFile)) != Error.Ok)
        {
            (Settings.Tier, Settings.TierWasAuto) = previous; SaveSettings();
            GD.PushWarning("Cannot apply graphics settings. Keeping the current renderer."); return;
        }
        var a = new List<string>(); var old = OS.GetCmdlineArgs(); for (int i = 0; i < old.Length; i++) { if (old[i] == "--rendering-method") { i++; continue; } if (old[i].StartsWith("--rendering-method=")) continue; if (old[i] is "--" or "++") break; a.Add(old[i]); }
        a.Add("--"); a.AddRange(OS.GetCmdlineUserArgs().Where(x => !x.StartsWith("--restarted"))); a.Add("--restarted"); GD.Print($"renderer: restarting on {(compat ? "OpenGL" : "Vulkan")}"); OS.SetRestartOnExit(true, a.ToArray()); Quit();
    }

    // ---- flight controller and simulated transmitter
    public Fbl.FblSetup Fbl { get; private set; } = null!; public Edge.EdgeRadio Edge { get; private set; } = null!; int bank = -1; bool wasHold = true, wasRescue, edgeFresh = true; int wasMode = -1;
    string DataDir => testRun ? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "helisim-test-data") : ProjectSettings.GlobalizePath("user://");
    void SetBank(int b) { bank = Math.Clamp(b, 0, 2); Sim.Fc.Tune = Fbl.Compile(bank, Sim.C); }
    public void FblChanged() { SetBank(Math.Max(bank, 0)); if (!testRun) Fbl.Save(); }
    public void EdgeChanged() { if (!testRun) Edge.Save(); }
    /// <summary>Bare sticks and switches in, channels out. Real or keyboard switches only move the drawn ones when they change, so the drawn ones stay clickable.</summary>
    Controls ThroughEdge(Controls u, float dt)
    {
        var h = Edge.Hardware;
        if (ui?.TransmitterOpen != true || Radio.Joy != null)
        {
            h.Ail = u.Aileron; h.Ele = u.Elevator; h.Rud = u.Rudder; h.Thr = u.Collective;
        }
        if (edgeFresh || u.ThrottleHold != wasHold) h.SF = u.ThrottleHold ? -1 : 1; if (edgeFresh || u.FlightMode != wasMode) h.SB = u.FlightMode - 1; if (u.Rescue != wasRescue) h.SH = u.Rescue ? 1 : -1;
        if (edgeFresh) h.SH = u.Rescue ? 1 : -1; wasHold = u.ThrottleHold; wasMode = u.FlightMode; wasRescue = u.Rescue; edgeFresh = false; Edge.Hardware = h; Edge.SwitchesKnown = Radio.Notice == "";
        Edge.TelemetryOn = true; var t = Edge.Telemetry; t[0] = Sim.HeadRpm; t[1] = Sim.Volts * 10; t[2] = Sim.Amps * 10; t[3] = Sim.ChargeUsed * 1000; Edge.Step(dt);
        var o = Edge.ToControls(); o.SelfLevel = u.SelfLevel; if (u.ThrottleHold || Radio.Notice != "") { o.ThrottleHold = true; o.Throttle = 0; } return o;
    }

    void ApplySim()
    {
        if (Drone is { } q) { q.Endless = Settings.InfiniteBattery; q.Crashes = Settings.Crashes; q.Wind.Speed = Settings.WindSpeed; q.Wind.Gust = Settings.WindGust; q.Wind.FromDeg = Settings.WindFrom; }
        var t = Sim.Tune; t.RateScale = Settings.RateScale; t.CollectiveScale = Settings.CollectiveScale; t.InfiniteBattery = Settings.InfiniteBattery; t.Crashes = Settings.Crashes; Sim.Wind.Speed = Settings.WindSpeed; Sim.Wind.Gust = Settings.WindGust; Sim.Wind.FromDeg = Settings.WindFrom;
    }
    void ApplyAll()
    {
        ApplySim(); cam.AutoZoom = Settings.AutoZoom; AudioServer.SetBusVolumeDb(0, testRun && cam.Film == "" ? -80 : Mathf.LinearToDb(Math.Max(0.0001f, Settings.Volume)));
        ApplyVsync(); ConfigureAuto();
        if (!testRun) DisplayServer.WindowSetMode(Settings.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        if (field.SetSky(Settings.Sky)) { int keep = (int)Quality.Tier; UseTier(keep); }
        double a = Settings.WindFrom * M.Deg; field.SetWind(new Vector3(-(float)Math.Sin(a), 0, (float)Math.Cos(a)) * Settings.WindSpeed);
    }
    public void ApplySettings() { ApplyAll(); if (!testRun) Settings.Save(); }
    public void Fly() { lastFrame = Time.GetTicksMsec(); edgeFresh = true; State = GameState.Flying; cam.Snap(); acc = 0; }
    public void OpenMenu() { State = GameState.Menu; acc = 0; Radio.ClearKeys(); }
    void SaveSettings() { if (!testRun) Settings.Save(); }
    public override void _Notification(int what)
    {
        if (Radio == null) return;
        if (what == NotificationApplicationFocusOut && State == GameState.Flying && demo == null) OpenMenu();
        if (what == NotificationWMCloseRequest) Quit();
    }
    public override void _ExitTree()
    {
        if (Radio == null) return;
        Input.JoyConnectionChanged -= Radio.ConnectionChanged;
        Radio.Joy?.Close();
    }
    public override void _Input(InputEvent e)
    {
        if (Radio == null) return;
        if (Radio.Joy is GodotJoy j) j.InputEvent(e);
        // A radio button can also be SDL's menu accept/cancel. Never let
        // moving a switch advance the wizard or resume a paused flight.
        if (e is InputEventJoypadButton or InputEventJoypadMotion &&
            (ui?.Calibrating == true || Radio.Calibrated || Radio.Joy is { IsGamepad: false }))
            GetViewport().SetInputAsHandled();
        if (State == GameState.Flying && e is InputEventKey { Echo: false } k) Radio.QueueKey(k.PhysicalKeycode, k.Pressed);
    }
    public void ResetHeli() { if (Drone != null) { if (demo == null) pilot = null; PlaceDrone(); Radio.OnReset(); cam.Snap(); return; } Fresh(); var s = field.HeliStart; Sim.Reset(new V3(s.X, 0, s.Z), 0); view.Init(Sim, field); Radio.OnReset(); cam.Snap(); }
    public void SelectHeli(string id) { Settings.Heli = id; if (!testRun) Settings.Save(); Radio.OnReset(); LoadHeli(id); }
    bool quitting; ulong quitAfter;
    public void Quit()
    {
        if (quitting) return;
        quitting = true; SaveSettings();
        // Retire the playback objects before the audio server shuts down.
        audio?.StopAll(); droneAudio?.StopAll();
        quitAfter = Time.GetTicksMsec() + 100;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is not InputEventKey { Pressed: true, Echo: false } k) return; var key = k.PhysicalKeycode;
        if (key == Key.F3) ShowPerf = !ShowPerf; if (key == Key.F11) { Settings.Fullscreen = !Settings.Fullscreen; ApplySettings(); }
        if (State != GameState.Flying) return;
        if (key == Key.Escape) { OpenMenu(); GetViewport().SetInputAsHandled(); return; }
        if (key == Key.C) View = Drone != null ? View switch { View.Fpv => View.Chase, View.Chase => View.Pilot, _ => View.Fpv } : (View)(((int)View + 1) % 3); if (key == Key.F) FailNow(); if (key == Key.V && Drone != null) { Settings.Analog = !Settings.Analog; SaveSettings(); }
    }

    Controls ReadControls(float dt, bool active, long untilUs)
    {
        var u = Radio.Sample(dt, active, untilUs);
        if (Edge.Enabled || ui?.TransmitterOpen == true)
        {
            var mixed = ThroughEdge(u, dt);
            if (Edge.Enabled && Drone == null) u = Radio.Now = mixed; // a drone wants plain sticks; its rates live in its own controller
        }
        else edgeFresh = true;
        if (demo == null && Drone == null && u.FlightMode != bank) SetBank(u.FlightMode);
        return u;
    }

    public override void _Process(double delta)
    {
        if (quitting) { if (Time.GetTicksMsec() >= quitAfter) GetTree().Quit(); return; }
        if (WarmUp()) { view.Sync(0.016f); droneView?.Sync(0.016f); if (Drone != null && fpv != null) fpv.Visible = warmStep >= 0 && warmStep % 2 == 1; return; }
        float dt = (float)delta; Fps += (1 / Math.Max(dt, 1e-4f) - Fps) * 0.05f;
        // The engine can cap delta after a stall. Check elapsed wall time too.
        ulong now = Time.GetTicksMsec();
        if (demo == null && State == GameState.Flying && (delta > 0.25 || now - lastFrame > 250)) OpenMenu();
        lastFrame = now;
        Radio.BeginFrame(State == GameState.Flying);
        bool flying = State == GameState.Flying; // pumping the radio may have paused us
        long t0 = Stopwatch.GetTimestamp();
        if (flying)
        {
            acc += Math.Min(delta, 0.10); int n = (int)(acc / Heli.Dt); acc -= n * Heli.Dt;
            long endUs = TimedJoy.NowUs - (long)(acc * 1e6);
            for (int i = 0; i < n; i++)
            {
                var u = ReadControls((float)Heli.Dt, true, endUs - (n - i - 1) * 1000L);
                if (Drone is { } dr) { StepDrone(dr, u); continue; }
                if (demo != null) { demo.Fly(Sim, ref u); Radio.Now = u; }
                Sim.Step(u);
            }
        }
        else ReadControls(dt, false, long.MaxValue);
        if (flying) Watch(Math.Min(delta, 0.10));
        PhysicsMs += ((float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds - PhysicsMs) * 0.05f;
        if (Drone is { } q) { SyncDrone(q, dt, flying); audio?.Sync(dt, flying); } else {
        view.Sync(dt); field.SetWash(view.GlobalPosition, (float)Sim.C.R, Sim.BladesGone ? 0 : (float)Math.Max(0, Sim.Main.Vi * Sim.Att.Rotate(V3.Up).Y)); cam.Follow(view, (float)Sim.C.R * 1.7f, dt, groundAt ??= (x, z) => (float)field.Height(x, z), !flying); audio?.Sync(dt, flying); }
        ui?.Sync(dt); if (!fixedScale) auto.Update(dt, State == GameState.Flying);
        if (runFor > 0) TestTick(dt);
    }

    ulong firstFrameMs; int gc0, hitches; string hitchLog = "";
    static string PeakRam() { try { foreach (var l in System.IO.File.ReadLines("/proc/self/status")) if (l.StartsWith("VmHWM")) return $"{int.Parse(new string(l.Where(char.IsDigit).ToArray())) / 1024}MB"; } catch { } return "?"; }
    Func<float, float, float>? groundAt; bool fixedScale;
    async void TestTick(float dt)
    {
        if (ran > 1.5 && args.Remove("picktier", out var pick)) { SetTier(int.Parse(pick)); return; } // as if chosen in the menu
        if (args.Remove("hide", out var hide)) foreach (var h in hide.Split(',')) if (h == "Field") foreach (var c in field.GetChildren()) { if (c is Node3D n3 and not Light3D) n3.Visible = false; } else if (GetNodeOrNull(h) is { } hn) hn.Set("visible", false); // cost breakdown
        ran += dt; if (firstFrameMs == 0) { firstFrameMs = Time.GetTicksMsec(); gc0 = GC.CollectionCount(0); } else if (dt > 0.034f) { hitches++; hitchLog += $" {ran:F1}s:{dt * 1000:F0}"; }
        if (ran > runFor * 0.4) frames.Add(dt * 1000); if (ran < runFor || shotAt > 0) return; shotAt = ran;
        if (shotPath != "" && DisplayServer.GetName() != "headless") { await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(shotPath); }
        frames.Sort(); var vp = GetViewport().GetViewportRid(); float P(double q) => frames.Count == 0 ? 0 : frames[(int)((frames.Count - 1) * q)];
        GD.Print($"RESULT tier={Quality.Tier} compat={IsCompatibility} size={GetViewport().GetVisibleRect().Size} median={P(.5):F1}ms p99={P(.99):F1}ms gpu={(GpuMs > 0 ? GpuMs : (float)RenderingServer.ViewportGetMeasuredRenderTimeGpu(vp)):F2}ms physics={PhysicsMs:F2}ms scale={RenderScale:F2} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} prims={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} vram={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed) / 1048576}MB crashed={Drone?.Broken ?? Sim.Crashed}:{Sim.CrashReason} pos={Sim.Origin} rpm={Sim.HeadRpm:F0}");
        GD.Print($"PACE firstframe={firstFrameMs}ms ram={PeakRam()} gc0={GC.CollectionCount(0) - gc0} hitches={hitches}{(hitchLog.Length > 160 ? hitchLog[..160] : hitchLog)}");
        Quit();
    }
}
