using System.Linq; using System; using System.Collections.Generic; using System.Threading.Tasks; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Developer check: `godot --path . res://src/UI/ui_test.tscn -- out=/some/dir`. Walks the menus and the whole
/// calibration wizard with a scripted radio, saves screenshots, prints PASS or FAIL lines, then quits.</summary>
public partial class UiTest : Node, IGame
{
    sealed class FakeRadio : JoySource { public float[] A = new float[Axes]; public bool[] B = new bool[Buttons], Hidden = new bool[Axes]; public bool Dead; public override bool Alive => !Dead; public override bool Reported(int i) => !Hidden[i]; public override string Name => "RadioMaster TX16S Joystick"; public override float Axis(int i) => A[i]; public override bool Button(int i) => B[i]; }
    public GameState State { get; set; } = GameState.Menu; public Settings Settings { get; } = new(); public Heli Sim { get; private set; } = new(HeliConfig.Trex700(), new FlatWorld()); public RadioInput Radio { get; private set; } = null!; public Quality Quality => Quality.Get(Tier.High); public bool TuningQuality => false; public bool IsCompatibility => false; public string GpuName => "AMD Radeon RX 580 Series"; public float Fps => 60; public float GpuMs => 7.4f; public float PhysicsMs => 0.12f; public float RenderScale => 0.92f; public View View { get; set; } public bool ShowPerf { get; set; }
    public int Applied, Tiers; public void Fly() => State = GameState.Flying; public void OpenMenu() => State = GameState.Menu; public void ResetHeli() => Sim.Reset(V3.Zero, 0); public void SelectHeli(string id) { Settings.Heli = id; Sim = new(id == "trex450" ? HeliConfig.Trex450() : HeliConfig.Trex700(), new FlatWorld()); } public void SetTier(int t) { Settings.Tier = t; Tiers++; } public bool TierNeedsRestart(int t) => t == 0; public void ApplySettings() => Applied++; public void Quit() { }

    Ui ui = null!; string dir = ""; int fails; bool flySim; Controls ctl; readonly FakeRadio f = new();
    void Check(string what, bool ok, string info = "") { GD.Print($"  {(ok ? "ok  " : "FAIL")} {what} {info}"); if (!ok) fails++; }
    bool Shows(string s) { foreach (var n in ui.FindChildren("*", "Label", true, false)) if (n is Label l && l.IsVisibleInTree() && l.Text.Contains(s)) return true; return false; }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    async Task Shot(string n) { await Frames(3); if (DisplayServer.GetName() == "headless" && dir == "") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (dir != "") GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); }
    async Task Press(Key k) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); await Frames(2); } }

    public override void _Ready()
    {
        if (DisplayServer.GetName() == "headless") GetWindow().Size = new Vector2I(1280, 720);
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("out=")) dir = a[4..];
        var bg = new CanvasLayer { Layer = -1 }; AddChild(bg); var gr = new Gradient(); gr.SetColor(0, new Color("6fa3d8")); gr.SetColor(1, new Color("6d8a4a")); gr.AddPoint(0.55f, new Color("dfe9ee")); gr.AddPoint(0.58f, new Color("7f9a58")); var tr = new TextureRect { Texture = new GradientTexture2D { Gradient = gr, FillTo = new Vector2(0, 1), Height = 256, Width = 8 }, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize }; bg.AddChild(tr); tr.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Radio = new RadioInput(Settings); ui = new Ui(); AddChild(ui); ui.Init(this); _ = Script();
    }
    public override void _Input(InputEvent e) => RadioInput.KeepOut(e, GetViewport()); // sticks of a real radio must not steer the test
    public override void _Process(double dt) { if (flySim) for (int i = 0; i < 16; i++) Sim.Step(ctl); ui.Sync((float)dt); }

    public Fbl.FblSetup Fbl { get; } = HeliSim.Fbl.FblSetup.Load(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "helisim-ui-test"), "trex700"); public Edge.EdgeRadio Edge { get; } = new();
    LcdButton? Btn(string text) => FindAll(ui).FirstOrDefault(b => b.Text == text && b.IsVisibleInTree());
    static IEnumerable<LcdButton> FindAll(Node n) { foreach (var c in n.GetChildren()) { if (c is LcdButton b) yield return b; foreach (var d in FindAll(c)) yield return d; } }

    async Task Script()
    {
        try { await Run(); } catch (Exception e) { GD.PrintErr(e); fails++; }
        GD.Print(fails == 0 ? "UI ALL PASS" : $"UI {fails} FAILED"); GetTree().Quit(fails);
    }
    async Task Run()
    {
        await Wait(0.6); GD.Print($"  window {GetWindow().Size}"); await Shot("01_menu_none"); foreach (var (n, i) in new[] { ("02_heli", 1), ("02b_workshop", 2), ("02c_failures", 2), ("03_radio_none", 2), ("03b_transmitter", 3), ("03c_controller", 4), ("04_flying", 5), ("05_graphics", 6), ("06_controls", 7) }) { await Press(Key.Down); await Shot(n); }
        await Press(Key.Up); await Press(Key.Up); await Press(Key.Enter); float r0 = Settings.RateScale; await Press(Key.Down); await Press(Key.Left); await Wait(0.4); Check("keyboard edits a setting and applies it", Math.Abs(Settings.RateScale - r0 + 0.05f) < 0.001f && Applied > 0, $"{r0} to {Settings.RateScale}, applied {Applied}"); await Shot("07_editing");
        await Press(Key.Escape); Check("Esc leaves the page, not the menu", State == GameState.Menu); await Press(Key.Down); await Press(Key.Enter); await Press(Key.Right); await Shot("08_restart_note"); Check("quality waits for confirmation", Tiers == 0); await Press(Key.Down); await Press(Key.Enter); Check("quality confirmed", Tiers == 1 && Settings.Tier == 0, $"tier {Settings.Tier}"); await Press(Key.Escape);

        // scrambled radio: collective on axis 5 reversed, rudder 0, elevator 3 sending 0..1, aileron 2; hold axis 6, 3-position mode axis 1, level button 4, reset momentary button 9
        f.A[3] = 0.5f; f.A[6] = -1; f.A[1] = -1; Radio.Joy = f; await Wait(0.5); Check("uncalibrated radio pulls you to its page", GetViewport().GuiGetFocusOwner() is LcdButton { Text: "Radio" } || GetViewport().GuiGetFocusOwner() is LcdButton { Text: "Set up this radio" }, (GetViewport().GuiGetFocusOwner() as Button)?.Text ?? "none"); await Shot("09_radio_new");
        for (int i = 0; i < 9 && GetViewport().GuiGetFocusOwner() is not LcdButton { Text: "Set up this radio" }; i++) await Press(Key.Right); await Press(Key.Enter); Check("wizard open", ui.Calibrating); await Press(Key.Enter); Check("cannot capture unseen centres", Shows("Wake up all four"));
        foreach (float end in new[] { -1f, 1f, 0f }) { f.A[5] = f.A[0] = f.A[2] = end; f.A[3] = 0.5f + end * 0.5f; await Frames(3); }
        await Press(Key.Enter); await Shot("10_cal_center"); await Press(Key.Enter);
        async Task Stick(int ax, float to, float mid) { f.A[ax] = to; await Wait(0.65); f.A[ax] = mid; await Wait(0.4); }
        f.A[5] = -0.97f; await Wait(0.25); await Shot("11_cal_stick"); await Wait(0.45); await Shot("12_cal_release"); f.A[5] = 0.02f; await Wait(0.4);
        f.A[5] = -0.9f; await Wait(0.2); await Shot("13_cal_problem"); f.A[5] = 0.02f; await Wait(0.2);
        await Stick(0, 0.96f, 0); await Stick(3, 1f, 0.5f);
        await Press(Key.Enter); Check("stray Enter does nothing mid-step", ui.Calibrating); await Press(Key.Left); await Press(Key.Enter); /* Back */ f.A[3] = 1; await Wait(0.65); f.A[3] = 0.5f; await Wait(0.4); // redo elevator after Back
        await Stick(2, 0.94f, 0);
        await Press(Key.Enter); await Frames(2); await Shot("14_cal_range_early");
        for (int i = 0; i <= 40; i++) { float s = MathF.Sin(i / 40f * MathF.Tau); f.A[5] = 0.02f + s * 0.95f; f.A[0] = s * 0.96f; f.A[2] = s * 0.94f; f.A[3] = 0.5f + s * 0.5f; await Frames(1); }
        f.A[5] = 0.02f; f.A[0] = f.A[2] = 0; f.A[3] = 0.5f; await Press(Key.Enter);
        Check("hold off is explicit", Shows("Set throttle hold OFF")); await Press(Key.Enter);
        f.A[6] = 1; await Wait(0.6); f.A[6] = -1; await Wait(0.2);
        await Shot("15_cal_switch"); f.A[1] = 0; await Wait(0.6); await Shot("16_cal_middle"); f.A[1] = 1; await Wait(0.6); f.A[1] = -1; await Wait(0.2); f.B[4] = true; await Frames(3); f.B[4] = false; await Frames(3); f.B[10] = true; await Frames(3); f.B[10] = false; await Frames(3); f.B[9] = true; await Frames(2); f.B[9] = false; await Frames(3);
        await Shot("17_cal_done"); await Press(Key.Enter);
        Check("cannot finish with hold released", ui.Calibrating && Shows("Hold is OFF"));
        f.A[6] = 1; await Frames(3); Btn("Finish")!.GrabFocus(); await Press(Key.Enter); Check("saved", Radio.Calibrated && !ui.Calibrating && Settings.Radios.ContainsKey(f.Name)); await Shot("18_radio_ready"); if (!Radio.Calibrated) return;

        void Near(string n, double got, double want) => Check(n, Math.Abs(got - want) < 0.03, $"got {got:0.00}, want {want:0.00}");
        void Rest() { f.A[5] = 0.02f; f.A[0] = f.A[2] = 0; f.A[3] = 0.5f; } Rest(); f.A[6] = -1; var u = Radio.Poll(0.016f, false);
        Check("startup in run stays held", u.ThrottleHold && Radio.Poll(0.016f, true).ThrottleHold); Near("centred collective", u.Collective, 0); Near("centred elevator, 0..1 axis", u.Elevator, 0);
        f.A[5] = -0.93f; f.A[0] = 0.48f; f.A[3] = 1; f.A[2] = -0.94f; u = Radio.Poll(0.016f, false); Near("collective up, reversed", u.Collective, 1); Near("half right rudder", u.Rudder, 0.5); Near("elevator forward", u.Elevator, 1); Near("aileron left", u.Aileron, -1);
        f.A[3] = 0; f.A[5] = 0.97f; u = Radio.Poll(0.016f, false); Near("elevator back", u.Elevator, -1); Near("collective down", u.Collective, -1);
        foreach (var (a, m) in new[] { (-1f, 0), (0f, 1), (1f, 2) }) { f.A[1] = a; u = Radio.Poll(0.016f, false); Check($"mode switch at {a}", u.FlightMode == m, $"mode {u.FlightMode}"); }
        f.A[6] = 1; u = Radio.Poll(0.016f, false); bool h1 = u.ThrottleHold; f.A[6] = -1; u = Radio.Poll(0.016f, true); Check("hold switch", h1 && !u.ThrottleHold);
        Radio.OnReset(); Check("reset in run stays held", Radio.Poll(0.016f, true).ThrottleHold);
        f.A[6] = 1; Radio.Poll(0.016f, false); f.A[6] = -1;
        Check("menu cannot arm", Radio.Poll(0.016f, false).ThrottleHold && Radio.Poll(0.016f, true).ThrottleHold);
        foreach (int ax in new[] { 0, 2, 3, 5 })
        {
            f.Hidden[ax] = true; f.A[6] = 1; Radio.Poll(0.016f, true); f.A[6] = -1;
            var safe = Radio.Poll(0.016f, true); Check($"axis {ax} unknown", safe.ThrottleHold && (ax != 3 || safe.Elevator == 0));
            f.Hidden[ax] = false;
        }
         f.B[4] = true; bool l1 = Radio.Poll(0.016f, false).SelfLevel; f.B[4] = false; Check("self-level button", l1 && !Radio.Poll(0.016f, false).SelfLevel);
        f.B[10] = true; bool r1 = Radio.Poll(0.016f, false).Rescue; f.B[10] = false; Check("rescue button", r1 && !Radio.Poll(0.016f, false).Rescue);
        foreach (var (title, openLabel) in new[] { ("Transmitter model", "Open the transmitter"), ("Flight controller", "Open the flight controller") })
        {
            Btn(title)!.GrabFocus(); await Wait(0.2); Btn(openLabel)!.EmitSignal(BaseButton.SignalName.Pressed); await Wait(0.5); await Shot("26_" + title.Replace(' ', '_')); bool shown = Btn("Close") != null; Check(title + " opens", shown && Btn("Fly")?.IsVisibleInTree() != true);
            if (shown) { Btn("Close")!.EmitSignal(BaseButton.SignalName.Pressed); await Wait(0.3); } Check(title + " closes back to the menu", Btn("Fly")?.IsVisibleInTree() == true);
        }
        int resets = 0; Radio.ResetPressed += () => resets++; f.B[9] = true; Radio.Poll(0.016f, true); Radio.Poll(0.016f, true); f.B[9] = false; Radio.Poll(0.016f, true); Check("reset fires once per press", resets == 1, $"{resets}");

        f.Hidden[6] = true; f.A[6] = 0; u = Radio.Poll(0.016f, false); Check("unseen hold switch keeps the motor off", u.ThrottleHold && Radio.Notice != ""); await Wait(0.4); await Shot("18b_menu_notice"); State = GameState.Flying; await Wait(0.2); await Shot("18c_hud_notice"); State = GameState.Menu; f.Hidden[6] = false; f.A[6] = 1; Radio.Poll(0.016f, false); Check("notice clears", Radio.Notice == "");
        Rest(); f.A[6] = 1; Radio.Poll(0.016f, false); State = GameState.Flying; ctl = new Controls { ThrottleHold = true }; flySim = true; ShowPerf = true; await Wait(0.3); await Shot("19_hud_hold_radio");
        Radio.Joy = null; Radio.Hold = true; Radio.Poll(0.016f, false); await Wait(0.2); await Shot("20_hud_hold_keys"); Radio.Hold = false; ctl = new Controls { FlightMode = 1 }; await Wait(1.5); await Shot("21_hud_spooling");
        flySim = false; ShowPerf = false; Sim.PlaceInAir(new V3(0, 12.3, -20), 0, 1900); Sim.Vel = new V3(4, 0, -9); Radio.Now = new Controls { Collective = 0.3, Aileron = 0.4, Elevator = 0.6, Rudder = -0.2 }; await Wait(0.3); await Shot("22_hud_flight");
        Sim.Tune.InfiniteBattery = false; Sim.ChargeUsed = Sim.Capacity * 0.85; Sim.Crashed = true; Sim.CrashReason = "blades hit the ground"; await Wait(0.3); await Shot("23_hud_crash");
        State = GameState.Menu; await Wait(0.3); await Press(Key.Escape); Check("Esc from the list goes back to flying", State == GameState.Flying);
        State = GameState.Menu; Settings.Radios.Clear(); var f2 = new FakeRadio(); Radio.Joy = f2; await Wait(0.5); for (int i = 0; i < 9 && GetViewport().GuiGetFocusOwner() is not LcdButton { Text: "Set up this radio" }; i++) await Press(Key.Right); await Press(Key.Enter); bool open = ui.Calibrating; f2.Dead = true; Radio.Joy = null; await Wait(0.3); Check("unplugging closes the wizard and says why", open && !ui.Calibrating && Shows("unplugged during setup")); await Shot("24_unplugged");
        Radio.Joy = new FakeRadio(); await Wait(0.4); Check("message goes once a radio is back", !Shows("unplugged")); State = GameState.Flying; await Wait(0.2); Radio.Joy = null; State = GameState.Menu; await Wait(0.4); Check("unplugged in flight says why", Shows("The radio was unplugged")); await Shot("25_unplugged_flight");
    }
}
