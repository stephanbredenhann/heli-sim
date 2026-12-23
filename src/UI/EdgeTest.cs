using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading.Tasks; using Godot; using HeliSim.Edge; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Developer check: `godot --path . res://src/UI/edge_test.tscn -- out=/some/dir`. Works the transmitter screen with scripted keys and mouse,
/// checks that edits change what the simulated radio sends, saves screenshots, prints PASS or FAIL lines, then quits. Models go to a throwaway folder.</summary>
public partial class EdgeTest : Node, IGame
{
    sealed class FakeRadio : JoySource { public float[] A = new float[Axes]; public override bool Alive => true; public override bool Reported(int i) => true; public override string Name => "Radiomaster TX16S Joystick"; public override float Axis(int i) => A[i]; public override bool Button(int i) => false; }
    public GameState State => GameState.Menu; public Settings Settings { get; } = new(); public Heli Sim { get; } = new(HeliConfig.Trex700(), new FlatWorld()); public RadioInput Radio { get; private set; } = null!; public Quality Quality => null!; public bool TuningQuality => false; public bool IsCompatibility => true; public string GpuName => ""; public float Fps => 60; public float GpuMs => 0; public float PhysicsMs => 0; public float RenderScale => 1; public View View { get; set; } public bool ShowPerf { get; set; }
    public void Fly() { } public void OpenMenu() { } public void ResetHeli() { } public void SelectHeli(string id) { } public void SetTier(int t) { } public bool TierNeedsRestart(int t) => false; public void ApplySettings() { } public void Quit() { }
    public EdgeRadio Edge { get; } = new() { Model = EdgeModels.Flybarless(), Enabled = true, SwitchesKnown = true }; public int Saves; public void EdgeChanged() => Saves++;

    EdgeScreen ui = null!; string dir = ""; int fails, closed; bool run = true;
    void Check(string what, bool ok, string info = "") { GD.Print($"  {(ok ? "ok  " : "FAIL")} {what} {info}"); if (!ok) fails++; }
    async Task Frames(int n) { for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    async Task Wait(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    async Task Shot(string n) { await Wait(0.1); if (DisplayServer.GetName() == "headless" && dir == "") return; await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); if (dir != "") GetViewport().GetTexture().GetImage().SavePng($"{dir}/{n}.png"); }
    async Task Press(Key k, bool alt = false, char c = '\0') { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d, AltPressed = alt, Unicode = d ? c : 0 }); await Frames(2); } }
    async Task Type(string s) { foreach (char c in s) await Press(char.IsDigit(c) ? Key.Key0 + (c - '0') : c == '-' ? Key.Minus : (Key)char.ToUpper(c), false, c); }
    async Task Mouse(Vector2 p, bool? down = null) { var w = GetWindow().GetFinalTransform() * p; if (down == null) Input.ParseInputEvent(new InputEventMouseMotion { Position = w, GlobalPosition = w, ButtonMask = held ? MouseButtonMask.Left : 0 }); else { held = down.Value; Input.ParseInputEvent(new InputEventMouseButton { Position = w, GlobalPosition = w, ButtonIndex = MouseButton.Left, Pressed = held, ButtonMask = held ? MouseButtonMask.Left : 0 }); } await Frames(2); }
    bool held; async Task Click(Control c) { var p = c.GetGlobalRect().GetCenter(); await Mouse(p); await Mouse(p, true); await Mouse(p, false); await Frames(2); }
    IEnumerable<T> All<T>() where T : Control => ui.FindChildren("*", "", true, false).OfType<T>().Where(c => c.IsVisibleInTree());
    Button B(string t) => All<Button>().FirstOrDefault(b => b.Text == t || b.Text.StartsWith(t + "  [")) ?? throw new Exception($"no button \"{t}\""); bool Shows(string t) => All<Label>().Any(l => l.Text.Contains(t));
    EdgeLine L(string t) => All<EdgeLine>().FirstOrDefault(l => l.Read?.Invoke()[0] == t) ?? throw new Exception($"no line \"{t}\"");
    async Task Focus(string line) { L(line).GrabFocus(); await Frames(3); }

    public override void _Ready()
    {
        if (DisplayServer.GetName() == "headless") GetWindow().Size = new Vector2I(1280, 720);
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("out=")) dir = a[4..]; EdgeScreen.ModelDir = Path.Combine(Path.GetTempPath(), $"helisim_edge_{System.Environment.ProcessId}");
        AddChild(new ColorRect { Color = new Color("8fa8b4"), AnchorRight = 1, AnchorBottom = 1 }); Radio = new RadioInput(Settings) { Joy = null }; var h = Edge.Hardware; h.SF = 1; h.SA = h.SB = h.SC = h.SD = h.SE = h.SG = h.SH = -1; h.Thr = -1; Edge.Hardware = h; ui = new EdgeScreen(); AddChild(ui); ui.Init(this, () => closed++); _ = Script();
    }
    public override void _Input(InputEvent e) => RadioInput.KeepOut(e, GetViewport()); // sticks of a real radio must not steer the test
    public override void _Process(double dt) { if (run) Edge.Step(dt); ui.Sync((float)dt); }
    async Task Script()
    {
        try { await Run(); } catch (Exception e) { GD.PrintErr(e); fails++; } finally { try { Directory.Delete(EdgeScreen.ModelDir, true); } catch (IOException) { } }
        GD.Print(fails == 0 ? "EDGE ALL PASS" : $"EDGE {fails} FAILED"); GetTree().Quit(fails);
    }
    void Hw(Func<RadioHardware, RadioHardware> f) => Edge.Hardware = f(Edge.Hardware);
    async Task Run()
    {
        var m = Edge.Model; await Wait(0.8); GD.Print($"  window {GetWindow().Size}, screen {ui.Size}"); await Shot("01_setup"); foreach (var c in All<Control>()) if (c.GetParent() == ui && (c.Size.X > ui.Size.X + 1 || c.Size.Y > ui.Size.Y + 1)) Check("fits the window", false, $"{c.Size}");
        string[] pages = { "Models", "Heli setup", "Flight modes", "Inputs", "Mixes", "Outputs", "Curves", "Global variables", "Logical switches", "Special functions", "Channel monitor" }; for (int i = 0; i < pages.Length; i++) { await Click(B(pages[i])); await Shot($"{i + 2:00}_{pages[i].Split(' ')[0].ToLower()}"); }

        // the case: click a switch, drag a stick
        var sb = All<EdgeSwitch>().First(s => s.GetIndex() == 3 && s.GlobalPosition.X < 300); int b0 = Edge.Hardware.SB; await Click(sb); await Wait(0.8); Check("clicking a switch moves it", Edge.Hardware.SB != b0, $"SB {b0} -> {Edge.Hardware.SB}, flight mode {Edge.FlightMode}"); Hw(h => { h.SB = -1; return h; });
        var st = All<EdgeStick>().OrderBy(s => s.GlobalPosition.X).Last(); var before = Edge.Hardware; var mid = st.GetGlobalRect().GetCenter(); await Mouse(mid); await Mouse(mid, true); await Mouse(mid + new Vector2(40, -30)); await Wait(0.15); Check("dragging a stick moves channels", Math.Abs(Edge.Channels[0]) > 0.1 || Math.Abs(Edge.Channels[1]) > 0.1, $"ch1 {Edge.Channels[0]:0.00}, ch2 {Edge.Channels[1]:0.00}"); await Mouse(mid + new Vector2(40, -30), false); await Wait(0.5);

        // weight typed on the first input
        Hw(h => { h.Ail = 0.8; return h; }); await Wait(0.2); double a0 = Edge.Channels[0]; await Click(B("Inputs")); All<EdgeLine>().First(l => l.FocusMode != Control.FocusModeEnum.None).GrabFocus(); await Press(Key.Enter); await Focus("Weight"); await Type("50"); await Press(Key.Enter); await Wait(0.4); Check("typed input weight halves channel 1", m.Inputs[0].Weight.Value == 50 && Math.Abs(Edge.Channels[0] - a0 / 2) < 0.03, $"{a0:0.00} -> {Edge.Channels[0]:0.00}"); await Shot("20_input_edit");
        await Focus("Weight"); await Press(Key.V); await Wait(0.2); Check("V gives the weight to a variable", m.Inputs[0].Weight.Source == "GV1"); await Press(Key.V); await Wait(0.1); Check("V takes it back", !m.Inputs[0].Weight.IsSource, $"{m.Inputs[0].Weight}"); await Focus("Weight"); await Type("100"); await Press(Key.Enter); Check("saved after edits", Saves > 0, $"{Saves}");
        await Focus("Source"); await Press(Key.Enter); await Shot("21_pick_source"); Hw(h => { h.S1 = 0.9; return h; }); await Wait(0.3); Check("moving a pot picks it", m.Inputs[0].Source == "S1", m.Inputs[0].Source); m.Inputs[0].Source = "Ail"; Edge.Apply(); await Press(Key.Escape);

        // mixes: add, copy, move, delete
        await Click(B("Mixes")); int n = m.Mixes.Count; All<EdgeLine>().First(l => l.FocusMode != Control.FocusModeEnum.None).GrabFocus(); await Press(Key.A); Check("A adds a mix and opens it", m.Mixes.Count == n + 1 && Shows("Mix CH1")); await Shot("22_mix_edit"); await Press(Key.Escape); await Press(Key.C); Check("C copies", m.Mixes.Count == n + 2); await Press(Key.Down, true); await Wait(0.1); await Press(Key.Delete); await Press(Key.Delete); await Wait(0.1); Check("Delete deletes", m.Mixes.Count == n, $"{m.Mixes.Count} of {n}"); Check("mixes stay sorted", m.Mixes.Zip(m.Mixes.Skip(1)).All(p => p.First.Channel <= p.Second.Channel));

        // pitch curve: drag the middle point in heli setup
        Edge.Model = EdgeModels.Flybarless(); m = Edge.Model; Hw(h => { h.Thr = 0; h.Ail = h.Ele = h.Rud = 0; return h; }); await Click(B("Heli setup")); await Wait(1.0); double p0 = Edge.ToControls().Collective; var gr = All<EdgeGraph>().Last(); var gp = gr.GetGlobalRect(); int y0 = m.Curves[3].Y[2]; bool hit = false;
        for (float y = gp.Position.Y + 20; y < gp.End.Y - 20 && !hit; y += 5) { var q = new Vector2(gp.GetCenter().X + 8, y); await Mouse(q, true); await Mouse(q + new Vector2(0, -30)); await Mouse(q + new Vector2(0, -30), false); hit = m.Curves[3].Y[2] != y0; } await Wait(0.6); Check("dragging the pitch curve changes collective", hit && Math.Abs(Edge.ToControls().Collective - p0) > 0.03, $"point {y0} -> {m.Curves[3].Y[2]}, pitch {p0:0.00} -> {Edge.ToControls().Collective:0.00}"); await Shot("23_heli_dragged");
        gr = All<EdgeGraph>().Last(); gr.GrabFocus(); await Press(Key.S); await Wait(0.4); Check("S makes it straight", m.Curves[3].Y.SequenceEqual(new[] { -100, -50, 0, 50, 100 }), string.Join(",", m.Curves[3].Y));
        Hw(h => { h.SB = 1; return h; }); await Wait(0.9); Check("SB down is idle 2", Edge.FlightMode == 2); await Click(All<Button>().First(b => b.Text.StartsWith("FM2"))); await Shot("24_heli_idle2"); var own = All<Button>().FirstOrDefault(b => b.Text.StartsWith("Same as")); Check("shared curve is named", own != null, own?.Text ?? "");
        if (own != null) { var c1 = (int[])m.Curves[4].Y.Clone(); await Click(own); await Wait(0.2); gr = All<EdgeGraph>().Last(); gr.GrabFocus(); await Press(Key.F); await Wait(0.4); Hw(h => { h.Thr = 1; return h; }); await Wait(0.3); double up = Edge.ToControls().Collective; Check("its own curve leaves idle 1 alone", m.Curves[4].Y.SequenceEqual(c1) && up < 0.9, $"pitch at full stick {up:0.00}"); Hw(h => { h.SF = -1; return h; }); await Wait(0.3); Check("throttle hold still cuts the motor", Edge.ToControls().ThrottleHold); Hw(h => { h.SF = 1; h.Thr = 0; return h; }); }

        // outputs, switches, variables, trims, monitor
        Hw(h => { h.Ail = 0.5; h.SB = -1; return h; }); await Wait(0.8); double o0 = Edge.Channels[0]; await Click(B("Outputs")); L("CH1 Ail").GrabFocus(); await Press(Key.R); await Wait(0.2); Check("reverse flips channel 1", Math.Abs(Edge.Channels[0] + o0) < 0.02 && o0 > 0.1, $"{o0:0.00} -> {Edge.Channels[0]:0.00}"); await Press(Key.R);
        await Click(B("Logical switches")); L("L1").GrabFocus(); await Press(Key.Enter); await Focus("Function"); for (int i = 0; i < 3; i++) { await Press(Key.Right); await Frames(3); } await Focus("V1"); await Press(Key.Enter); await Click(All<Button>().Last(b => b.Text == "Ail")); await Focus("V2"); await Type("20"); await Press(Key.Enter); await Wait(0.4); Check("logical switch follows the stick", Edge.Logical[0], $"{m.Logical[0].Func} {m.Logical[0].SourceA} {m.Logical[0].Value}"); await Shot("25_logic_edit");
        await Click(B("Special functions")); await Click(B("Add")); await Frames(4); await Focus("Switch"); await Press(Key.Enter); Hw(h => { h.SA = 1; return h; }); await Wait(0.3); Check("flipping a switch picks it", m.Functions[0].Switch == "SA2", m.Functions[0].Switch); m.Functions[0].Func = SpecialFunc.OverrideChannel; m.Functions[0].Index = 9; m.Functions[0].Value = 60; Edge.Apply(); await Click(B("Channel monitor")); await Wait(0.3); Check("override reaches channel 9", Math.Abs(Edge.Channels[8] - 0.6) < 0.02, $"{Edge.Channels[8]:0.00}"); await Shot("26_monitor_live");
        await Click(B("Flight modes")); L("FM1").GrabFocus(); await Press(Key.Enter); await Shot("27_mode_edit"); await Click(B("Curves")); L("CV4").GrabFocus(); await Press(Key.Enter); await Shot("28_curve_edit"); await Focus("Points"); await Press(Key.Right); await Frames(4); Check("a point can be added", m.Curves[3].Y.Length == 6, $"{m.Curves[3].Y.Length}"); await Focus("Smooth"); await Press(Key.Right); await Shot("29_curve_smooth");

        // models
        await Click(B("Models")); int files() => Directory.GetFiles(EdgeScreen.ModelDir, "*.yml").Length; Check("model list has this model", files() == 1); All<EdgeLine>().First().GrabFocus(); await Press(Key.C); Check("copy", files() == 2); await Press(Key.N); await Shot("30_templates"); await Click(B("Beginner")); Check("new from template is in use", Edge.Model.Name == "Beginner" && files() == 3, Edge.Model.Name);
        L("Beginner").GrabFocus(); await Press(Key.R); await Shot("31_rename"); await Type("trainer"); await Press(Key.Enter); Check("rename", Edge.Model.Name == "trainer", Edge.Model.Name); L("trainer").GrabFocus(); await Press(Key.Delete); await Shot("32_delete"); await Press(Key.Enter); Check("Enter on the delete question cancels", files() == 3); L("trainer").GrabFocus(); await Press(Key.Delete); await Click(B("Delete model")); Check("delete with confirm", files() == 2 && Edge.Model.Name != "trainer", Edge.Model.Name);
        string yml = Path.Combine(EdgeScreen.ModelDir, "radio.txt"); File.WriteAllText(yml, "semver: 2.10.0\nheader: \n   name: \"My Goblin\"\n   bitmap: \"\"\nmixData: \n -\n   destCh: 0\n   srcRaw: I0\n   weight: 80\n   swtch: \"NONE\"\n   curve: \n      type: 0\n      value: 0\nexpoData: \n -\n   srcRaw: Ail\n   chn: 0\n   weight: 90\n   mode: 3\nmoduleData: \n   0: \n      type: TYPE_CROSSFIRE\ncustomFn: \n   0: \n      swtch: \"SA0\"\n      func: PLAY_TRACK\n      def: \"hello,1\"\n"); ui.ImportFile(yml); await Wait(0.3); await Shot("33_import"); Check("import", Edge.Model.Name == "My Goblin" && Edge.Model.Mixes.Count == 1 && Shows("Imported"), $"{Edge.Model.Name}, {Edge.Model.Mixes.Count} mix"); File.WriteAllText(yml, "not a model"); ui.ImportFile(yml); await Wait(0.2); await Shot("34_import_bad"); Check("a bad file changes nothing and says so", Shows("Nothing was imported") && Edge.Model.Name == "My Goblin");

        // who mixes
        Radio.Joy = new FakeRadio(); await Wait(0.3); Check("warns about mixing twice", Shows("mixing twice")); await Shot("35_twice"); await Click(B("Use my radio's own mixes")); await Wait(0.3); Check("choice switches the sim's mixes off", !Edge.Enabled && !Shows("mixing twice")); await Shot("36_own"); Radio.Joy = null;
        run = false; await Wait(0.5); var r0 = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame); int redraw = 0; foreach (var c in All<Control>()) if (c is EdgeLine or EdgeGraph or EdgeStick or EdgeSwitch or EdgePot) c.Draw += () => redraw++; await Wait(0.6); Check("nothing redraws while nothing changes", redraw == 0, $"{redraw} redraws, {r0} draw calls"); run = true;
        int s0 = closed; for (int i = 0; i < 4 && closed == s0; i++) await Press(Key.Escape); Check("Esc closes", closed == s0 + 1);
    }
}
