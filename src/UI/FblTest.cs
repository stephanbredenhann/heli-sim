using System; using System.Linq; using System.Threading.Tasks; using Godot; using HeliSim.Fbl; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Developer check: `godot --path . res://src/UI/fbl_test.tscn -- out=/some/dir`. Walks the flight controller screen with
/// the keyboard, saves screenshots, prints PASS or FAIL lines, then quits. Stores nothing.</summary>
public partial class FblTest : Node, IGame
{
    public GameState State => GameState.Menu; public Settings Settings { get; } = new(); public Heli Sim { get; } = new(HeliConfig.Trex450(), new FlatWorld()); public RadioInput Radio { get; private set; } = null!; public Quality Quality => Quality.Get(Tier.High); public bool TuningQuality => false; public bool IsCompatibility => false; public string GpuName => ""; public float Fps => 60; public float GpuMs => 0; public float PhysicsMs => 0; public float RenderScale => 1; public View View { get; set; } public bool ShowPerf { get; set; }
    public void Fly() { } public void OpenMenu() { } public void ResetHeli() { } public void SelectHeli(string id) { } public void SetTier(int t) { } public bool TierNeedsRestart(int t) => false; public void ApplySettings() { } public void Quit() { }
    public FblSetup Fbl { get; } = FblSetup.Load("", "trex450"); public void FblChanged() => applied++;
    FblScreen s = null!; string dir = ""; int fails, applied; bool closed;

    void Check(string what, bool ok, string info = "") { GD.Print($"  {(ok ? "ok  " : "FAIL")} {what} {info}"); if (!ok) fails++; }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double t) => await ToSignal(GetTree().CreateTimer(t), SceneTreeTimer.SignalName.Timeout);
    async Task Press(Key k, int n = 1) { for (int i = 0; i < n; i++) foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); await Frames(1); } }
    async Task Shot(string n) { await Frames(3); if (DisplayServer.GetName() == "headless" && dir == "") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (dir != "") GetViewport().GetTexture().GetImage().SavePng($"{dir}/fbl_{n}.png"); }
    string FocusText => GetViewport().GuiGetFocusOwner() is Button b ? b.Text : GetViewport().GuiGetFocusOwner()?.FindChildren("*", "Label", true, false).OfType<Label>().FirstOrDefault()?.Text ?? "none";
    async Task Tab(string name) { for (int i = 0; i < 4 && s.FindChildren("*", "LcdButton", true, false).Count == 0; i++) await Frames(1); foreach (var n in s.FindChildren("*", "Button", true, false)) if (n is LcdButton { FocusMode: Control.FocusModeEnum.All } b && b.Text == name) { b.GrabFocus(); break; } await Frames(2); }

    public override void _Ready() { if (DisplayServer.GetName() == "headless") GetWindow().Size = new Vector2I(1280, 720);
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("out=")) dir = a[4..]; Radio = new RadioInput(Settings); s = new FblScreen(); AddChild(s); s.Init(this, () => { closed = true; s.Visible = false; }); _ = Script(); }
    public override void _Input(InputEvent e) => RadioInput.KeepOut(e, GetViewport()); // sticks of a real radio must not steer the test
    public override void _Process(double dt) { if (!closed) s.Sync((float)dt); }
    async Task Script() { try { await Run(); } catch (Exception e) { GD.PrintErr(e); fails++; } GD.Print(fails == 0 ? "FBL ALL PASS" : $"FBL {fails} FAILED"); GetTree().Quit(fails); }
    async Task Run()
    {
        await Wait(0.4); GD.Print($"  window {GetWindow().Size}"); await Shot("01_brand"); await Press(Key.Down, 2); await Shot("02_rf_gains"); await Press(Key.Right); double p0 = Fbl.Get("p_roll", 0); await Press(Key.Right, 3); Check("keyboard changes a value", Fbl.Get("p_roll", 0) == p0 + 3, $"{p0} to {Fbl.Get("p_roll", 0)}, focus {FocusText}"); await Wait(0.3); Check("applied live", applied > 0); await Shot("03_rf_edit");
        await Press(Key.Key2); Check("bank 2 has its own value", Fbl.Get("p_roll", 1) == p0); await Press(Key.Right); Check("editing bank 2 leaves bank 1", Fbl.Get("p_roll", 0) == p0 + 3 && Fbl.Get("p_roll", 1) == p0 + 1); await Press(Key.Delete); Check("Delete puts it back", Fbl.Get("p_roll", 1) == p0); await Press(Key.Key1); await Press(Key.Escape); Check("Esc goes to the list", !closed && FocusText == "PID Gains", FocusText);
        await Tab("Changes"); await Shot("04_changes"); await Tab("Copy or reset"); await Press(Key.Right); await Press(Key.Enter); Check("copy asks first", Fbl.Get("p_roll", 1) == p0); await Press(Key.Enter); Check("copy bank", Fbl.Get("p_roll", 1) == p0 + 3, $"focus {FocusText}"); await Shot("05_copy"); await Press(Key.Escape);
        foreach (var b in FblBrands.All.Skip(1)) { await Tab("Brand"); await Tab(b.Name); await Press(Key.Enter); Check($"picked {b.Name}", Fbl.Brand == b.Id); await Tab(b.Pages[Math.Min(b.Id == "beastx" ? 3 : 0, b.Pages.Length - 1)].Title); await Press(Key.Right); await Press(Key.Down); await Shot("10_" + b.Id); await Press(Key.Escape); }
        await Tab("Brand"); await Tab("BeastX Microbeast Plus"); await Press(Key.Enter); await Tab("First set-up"); await Shot("20_setup"); await Press(Key.Right); await Press(Key.Enter); Check("set-up starts with something wrong", Fbl.Current.Unknown.Any(u => Fbl.Get(u, 0) == 1)); int was = applied;
        async Task Next() { await Tab("Next"); await Press(Key.Enter); }
        await Next(); await Next(); await Wait(1.2); await Shot("21_setup_rudder"); await Next(); await Wait(1.2); await Shot("22_setup_rudder_gyro"); await Next(); await Next(); await Wait(1.2); await Shot("23_setup_servos"); await Next(); await Next(); await Wait(1.2); await Shot("24_setup_gyro"); await Wait(0.3); Check("nothing stored on the way", applied == was);
        await Press(Key.Escape); Check("stopping restores the directions", Fbl.Current.Unknown.All(u => Fbl.Get(u, 0) == 0) && !closed); await Press(Key.Escape); Check("Esc closes", closed, FocusText); Fbl.Brand = "rotorflight"; Check("first brand kept its values", Fbl.Get("p_roll", 0) == p0 + 3);
    }
}
