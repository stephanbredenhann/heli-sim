using System; using System.Collections.Generic; using System.Linq; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>All 2D interface. Talks only to IGame. Built in code so there is no scene file to keep in step.</summary>
public partial class Ui : CanvasLayer
{
    enum Page { Fly, Helicopter, Workshop, Failures, Radio, Transmitter, Controller, Flying, Graphics, Controls, Quit }
    static readonly string[] Titles = { "Fly", "Aircraft", "Workshop", "Failures", "Radio", "Transmitter model", "Flight controller", "Flying settings", "Graphics and sound", "Controls", "Quit" };

    IGame g = null!; Hud hud = null!; Control menu = null!; HBoxContainer body = null!; VBoxContainer pane = null!; ScrollContainer paneScroll = null!; float partsIn = -1; Label status = null!, hint = null!; readonly LcdButton[] list = new LcdButton[Titles.Length];
    CalibrationScreen? cal; Page page = Page.Fly; GameState? shown; string signature = ""; float applyIn = -1, poll; int pendingTier; string notice = "", lastJoy = "";
    readonly List<Action> live = new(); Gimbal? padL, padR;

    /// <summary>The calibration wizard is open.</summary>
    public bool TransmitterOpen => overlay is EdgeScreen;
    public bool Calibrating => cal != null;

    // ---- full-screen setup screens over the menu
    Control? overlay; Action<float>? overlaySync; Page overlayFrom;
    void Overlay(Page from, Control c, Action<float> sync) { overlay = c; overlaySync = sync; overlayFrom = from; menu.Visible = false; AddChild(c); }
    void CloseOverlay() { if (overlay == null) return; var o = overlay; overlay = null; overlaySync = null; RemoveChild(o); o.QueueFree(); menu.Visible = g.State == GameState.Menu; signature = ""; if (menu.Visible) Focus(overlayFrom); }
    void OpenTransmitter() { var s = new EdgeScreen(); Overlay(Page.Transmitter, s, s.Sync); s.Init(g, CloseOverlay); }
    void OpenController() { if (g.Drone != null) { var b = new BfScreen(); Overlay(Page.Controller, b, b.Sync); b.Init(g, CloseOverlay); return; } var s = new FblScreen(); Overlay(Page.Controller, s, s.Sync); s.Init(g, CloseOverlay); }
    void ControllerPage()
    {
        Head("Flight controller"); if (g.Drone != null) { Body($"{g.Drone.C.Name} flies on a controller laid out like Betaflight."); Body("PIDs, rates, filters, flight modes, failsafe, and what the goggles show. Changes work straight away, in the air too.", Lcd.Faded); pane.AddChild(Lcd.Gap(10)); pane.AddChild(new LcdButton("Open the flight controller", OpenController, true, 24)); return; } Body($"{g.Sim.C.Name} is flying with a {g.Fbl.Current.Name} layout."); Body("Rates, gains, tail, governor and rescue, in the terms your own unit uses. Changes work straight away.", Lcd.Faded);
        pane.AddChild(Lcd.Gap(10)); pane.AddChild(new LcdButton("Open the flight controller", OpenController, true, 24));
    }
    void TransmitterPage()
    {
        Head("Transmitter model"); if (g.Drone != null) { Body("The drone takes your sticks as they are, as Betaflight expects. Rates and flight modes are set in its flight controller."); Body("The model below is for the helicopters.", Lcd.Faded); pane.AddChild(Lcd.Gap(6)); } Body(g.Edge.Enabled ? $"The sim mixes your sticks with the model \"{g.Edge.Model.Name}\"." : "Your radio's own mixes are used, or the keyboard directly.");
        Body("Set up inputs, mixes, curves, flight modes and switches the way EdgeTX does, or load a model file from your radio's SD card.", Lcd.Faded); pane.AddChild(Lcd.Gap(10)); pane.AddChild(new LcdButton("Open the transmitter", OpenTransmitter, true, 24));
    }

    public void Init(IGame game)
    {
        g = game; pendingTier = g.Settings.Tier; hud = new Hud(); AddChild(hud); hud.Init(g);
        menu = new Control { Theme = Lcd.Theme, MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(menu); menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var frame = new PanelContainer(); frame.AddThemeStyleboxOverride("panel", Lcd.Pane()); menu.AddChild(frame); frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide); frame.OffsetLeft = 36; frame.OffsetTop = 36; frame.OffsetBottom = -36; frame.OffsetRight = 36 + 740;
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 0); frame.AddChild(v);
        var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 0, 18, 6)); v.AddChild(bar); var bh = new HBoxContainer(); bar.AddChild(bh);
        var name = Lcd.Text("Heli Sim", 28, true, Lcd.GlassLit); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; bh.AddChild(name); status = Lcd.Text("", 20, false, Lcd.GlassLit); bh.AddChild(status);
        body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 0); v.AddChild(body);
        var lm = new MarginContainer { CustomMinimumSize = new Vector2(222, 0) }; foreach (var e in new[] { "left", "right", "top" }) lm.AddThemeConstantOverride("margin_" + e, 14); body.AddChild(lm);
        var lv = new VBoxContainer(); lv.AddThemeConstantOverride("separation", 4); lm.AddChild(lv);
        for (int i = 0; i < Titles.Length; i++)
        {
            int k = i; var b = new LcdButton(Titles[i], () => Choose((Page)k), false, i == 0 ? 34 : 23); if (i == 0) b.AddThemeFontOverride("font", Lcd.Semi); list[i] = b; lv.AddChild(b); b.FocusEntered += () => Open((Page)k);
            if (i == 0) lv.AddChild(Lcd.Gap(8)); if (i == Titles.Length - 2) lv.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
        }
        lv.AddChild(Lcd.Gap(10)); body.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(2, 0) });
        var pm = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; pm.AddThemeConstantOverride("margin_left", 18); pm.AddThemeConstantOverride("margin_right", 8); pm.AddThemeConstantOverride("margin_top", 16); pm.AddThemeConstantOverride("margin_bottom", 10); body.AddChild(pm);
        paneScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; BfScreen.Bar(paneScroll); pm.AddChild(paneScroll); pane = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; pane.AddThemeConstantOverride("separation", 3); var inner = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; inner.AddThemeConstantOverride("margin_right", 10); paneScroll.AddChild(inner); inner.AddChild(pane);
        var fm = new MarginContainer(); fm.AddThemeConstantOverride("margin_left", 26); fm.AddThemeConstantOverride("margin_bottom", 8); fm.AddThemeConstantOverride("margin_top", 6); v.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(0, 2) }); v.AddChild(fm); hint = Lcd.Text("", 18, false, Lcd.Faded); fm.AddChild(hint);
        Sync(0);
    }

    public void Sync(float dt)
    {
        if (applyIn >= 0 && (applyIn -= dt) < 0) g.ApplySettings(); if (partsIn >= 0 && (partsIn -= dt) < 0) { g.PartsChanged(); facts?.Invoke(); }
        if (shown != g.State)
        {
            shown = g.State; bool m = shown == GameState.Menu; menu.Visible = m; hud.Visible = !m;
            if (m)
            {
                pendingTier = g.Settings.Tier; notice = ""; signature = ""; bool lost = lastJoy != "" && g.Radio.Joy == null; // Game opens the menu when the radio goes away in flight
                if (lost) { lastJoy = ""; notice = "The radio was unplugged. Plug it back in to carry on."; } Focus(lost || NeedsSetup ? Page.Radio : Page.Fly);
            }
            else { FlushSettings(); CloseCalibration(); hud.Refresh(); GetViewport().GuiReleaseFocus(); }
        }
        if (shown == GameState.Flying) { CloseOverlay(); hud.Sync(dt); return; }
        if (overlaySync != null) { overlaySync(dt); return; }
        if (cal != null)
        {
            if (g.Radio.Joy != cal.Joy || !cal.Joy.Alive) { CloseCalibration(); notice = "The radio was unplugged during setup. Plug it in and start again."; signature = ""; Focus(Page.Radio); }
            else { cal.Sync(dt); return; }
        }
        if ((poll += dt) > 0.25f || signature == "") { poll = 0; string s = $"{g.Radio.Joy?.Name}|{g.Radio.Calibrated}|{g.Drone?.C.Id ?? g.Sim.C.Id}|{g.TuningQuality}|{g.Quality.Tier}|{g.Radio.Notice}"; if (s != signature) { bool first = signature == ""; signature = s; Status(); string joy = g.Radio.Joy?.Name ?? ""; bool plugged = joy != lastJoy; lastJoy = joy; if (plugged && joy != "") notice = ""; if (!first && plugged && NeedsSetup && !InPane()) Focus(Page.Radio); else Rebuild(); } foreach (var a in live) a(); }
        if (padL != null && padR != null && g.Radio.Joy != null)
        {
            var (lx, ly, rx, ry) = Gimbal.Layout(g.Settings.StickMode); var u = g.Radio.Now; float V(Fn f) => (float)(f switch { Fn.Aileron => u.Aileron, Fn.Elevator => u.Elevator, Fn.Rudder => u.Rudder, _ => u.Collective }); padL.Show(V(lx), V(ly)); padR.Show(V(rx), V(ry));
        }
    }

    bool NeedsSetup => g.Radio.Joy is { IsGamepad: false } && !g.Radio.Calibrated;
    void Status() => status.Text = g.Radio.Joy == null ? "No radio, using keyboard" : NeedsSetup ? "Radio needs setting up" : g.Radio.Calibrated ? "Radio ready" : "Gamepad ready";

    // ---- navigation
    void Focus(Page p) { page = p; list[(int)p].GrabFocus(); Open(p); }
    void Open(Page p) { if (cal != null) return; if (p != Page.Radio) notice = ""; if (p != page) paneScroll.ScrollVertical = 0; page = p; for (int i = 0; i < list.Length; i++) list[i].Mark = i == (int)p; hint.Text = p == Page.Fly && g.Drone != null ? "Enter to fly, right for the autopilot" : p is Page.Fly or Page.Quit or Page.Controls ? "Up and down to choose, Enter to select" : "Enter to go in, left and right to change, Esc to go back"; Rebuild(); }
    void Choose(Page p)
    {
        if (p == Page.Quit) { FlushSettings(); g.Quit(); return; }
        if (p == Page.Fly) { if (NeedsSetup) { notice = "Set up the radio first, or fly with the keyboard."; Focus(Page.Radio); Into(); } else { FlushSettings(); g.Fly(); } return; }
        Into();
    }
    void Into() { foreach (var c in pane.GetChildren()) if (!c.IsQueuedForDeletion() && c is Control { FocusMode: Control.FocusModeEnum.All } k) { k.GrabFocus(); return; } }
    bool InPane() { var f = GetViewport().GuiGetFocusOwner(); return f != null && pane.IsAncestorOf(f); }

    public override void _Input(InputEvent e)
    {   // handled here, ahead of Game's own keys, so Esc never reaches both
        if (g == null || g.State != GameState.Menu || !e.IsPressed()) return;
        if (e is InputEventJoypadButton or InputEventJoypadMotion && (cal != null || g.Radio.Calibrated || g.Radio.Joy is { IsGamepad: false })) return;
        if (overlay != null) return; // the open screen handles its own keys
        if (e.IsActionPressed("ui_cancel"))
        {
            if (cal != null) { CloseCalibration(); Focus(Page.Radio); } else if (InPane()) list[(int)page].GrabFocus(); else if (!NeedsSetup) { FlushSettings(); g.Fly(); }
            GetViewport().SetInputAsHandled();
        }
        else if (cal == null && e.IsActionPressed("ui_right") && !InPane() && (page is not (Page.Fly or Page.Quit) || page == Page.Fly && g.Drone != null)) { Into(); GetViewport().SetInputAsHandled(); }
    }

    // ---- pages
    void Rebuild()
    {
        int focus = -1; var owner = GetViewport().GuiGetFocusOwner(); if (owner != null && owner.GetParent() == pane) focus = owner.GetIndex();
        foreach (var c in pane.GetChildren()) { pane.RemoveChild(c); c.QueueFree(); } live.Clear(); facts = null; padL = padR = null;
        switch (page) { case Page.Fly: FlyPage(); break; case Page.Helicopter: HeliPage(); break; case Page.Workshop: WorkshopPage(); break; case Page.Failures: FailuresPage(); break; case Page.Radio: RadioPage(); break; case Page.Transmitter: TransmitterPage(); break; case Page.Controller: ControllerPage(); break; case Page.Flying: FlyingPage(); break; case Page.Graphics: GraphicsPage(); break; case Page.Controls: ControlsPage(); break; case Page.Quit: Head("Quit"); Body("Your settings are saved."); break; }
        if (focus >= 0) { if (focus < pane.GetChildCount() && pane.GetChild(focus) is Control { FocusMode: Control.FocusModeEnum.All } k) k.GrabFocus(); else { Into(); if (!InPane()) list[(int)page].GrabFocus(); } }
    }
    void Head(string s) { pane.AddChild(Lcd.Text(s, 32, true)); pane.AddChild(Lcd.Gap(6)); }
    Label Body(string s, Color? c = null) { var l = Lcd.Text(s, 21, false, c, true); pane.AddChild(l); return l; }
    void Warn(string s) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Tag, 2, 12, 7)); p.AddChild(Lcd.Text(s, 21, true, Lcd.White, true)); pane.AddChild(p); }
    void Fact(string k, string v) { var h = new HBoxContainer { CustomMinimumSize = new Vector2(0, 30) }; var a = Lcd.Text(k, 21, false, Lcd.Faded); a.CustomMinimumSize = new Vector2(160, 0); h.AddChild(a); var b = Lcd.Text(v, 21, true); b.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; b.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; h.AddChild(b); pane.AddChild(h); }
    void Row(string label, Func<string> get, Action<int> step) { ValueRow r = null!; r = new ValueRow(label, get, d => { step(d); applyIn = 0.25f; }); pane.AddChild(r); }
    void Toggle(string label, Func<bool> get, Action<bool> set) => Row(label, () => get() ? "On" : "Off", _ => set(!get()));
    void FlushSettings() { if (applyIn >= 0) { applyIn = -1; g.ApplySettings(); } if (partsIn >= 0) { partsIn = -1; g.PartsChanged(); } }
    static float Step(float v, int d, float by, float lo, float hi) => Math.Clamp(MathF.Round(v / by + d) * by, lo, hi);

    void FlyPage()
    {
        var s = g.Settings; bool air = (g.Drone?.Time ?? g.Sim.Time) > 1; Head(air ? "Back to the field" : "Ready at the field"); Fact(g.Drone != null ? "Drone" : "Helicopter", g.Drone?.C.Name ?? g.Sim.C.Name);
        Fact("Flying with", g.Radio.Joy == null ? "Keyboard" : NeedsSetup ? "Keyboard, radio not set up" : g.Radio.Joy.Name); Fact("Wind", Names.Wind(s.WindSpeed, s.WindFrom)); if (g.Drone is { } dn) Fact("Best lap", s.BestLaps.TryGetValue(dn.C.Id, out var bl) ? $"{(int)(bl / 60)}:{bl % 60:00.00}" : "None yet"); else Fact("Self-level", g.Radio.Level ? "On" : "Off"); Fact("Graphics", g.Quality.Tier + (g.TuningQuality ? ", tuning" : ""));
        if (g.Course is { } track) { pane.AddChild(new TrackMap(track)); pane.AddChild(new LcdButton("Watch the autopilot fly a lap", () => { FlushSettings(); g.ShowLap(); }, true)); } else pane.AddChild(Lcd.Gap(12)); if (g.Radio.Notice != "") { Warn(g.Radio.Notice); return; }
        Body(NeedsSetup ? "A radio is plugged in but the sim does not know its sticks yet. Open Radio to set it up." : g.Radio.Joy == null ? "To use a RadioMaster or other EdgeTX radio, plug it in by USB and choose \"USB Joystick (HID)\" on the radio. The keyboard works meanwhile." : g.Drone != null ? "Throttle hold is the arm switch. Fly through the gates in order, starting at the checkered one." : "The motor stays off until you release throttle hold."); var lg = s.Log; if (lg.Flights > 0) { pane.AddChild(Lcd.Gap(10)); Body($"Logbook: {lg.Flights} {(lg.Flights == 1 ? "flight" : "flights")}, {(lg.Seconds < 5400 ? $"{lg.Seconds / 60:0} min" : $"{lg.Seconds / 3600:0.0} h")} in the air, {lg.Crashes} {(lg.Crashes == 1 ? "crash" : "crashes")}{(lg.Saves > 0 ? $", {lg.Saves} {(lg.Saves == 1 ? "failure" : "failures")} landed" : "")}.", Lcd.Faded); }
    }

    void HeliPage()
    {
        Head("Aircraft"); foreach (var c in HeliConfig.All)
        {
            bool on = g.Drone == null && c.Id == g.Sim.C.Id; string id = c.Id; var b = new LcdButton(on ? $"{c.Name}  (flying this one)" : $"{c.Name}   {c.R * 2:0.00} m rotor", () => { if (g.Drone != null || g.Sim.C.Id != id) { g.SelectHeli(id); signature = ""; hud.Refresh(); } }, false, 27); pane.AddChild(b);
            var m = new MarginContainer(); m.AddThemeConstantOverride("margin_left", 12); m.AddThemeConstantOverride("margin_bottom", on ? 12 : 4); pane.AddChild(m); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 2); m.AddChild(v);
            if (on) v.AddChild(Lcd.Text(c.Description, 21, false, null, true)); if (on) v.AddChild(Lcd.Text($"{c.Mass:0.0#} kg, {c.CellCount:0}S battery, up to {c.HeadSpeeds[2]:0} rpm", 20, false, Lcd.Faded));
        }
        pane.AddChild(Lcd.Gap(4)); foreach (var c in Fpv.QuadConfig.All)
        {
            bool on = g.Drone?.C.Id == c.Id; string id = c.Id; pane.AddChild(new LcdButton(on ? $"{c.Name}  (flying this one)" : $"{c.Name}   FPV racing drone", () => { if (g.Drone?.C.Id != id) { g.SelectHeli(id); signature = ""; hud.Refresh(); } }, false, 27));
            if (!on) continue; var m = new MarginContainer(); m.AddThemeConstantOverride("margin_left", 12); m.AddThemeConstantOverride("margin_bottom", 8); pane.AddChild(m); var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 2); m.AddChild(v); v.AddChild(Lcd.Text(c.Description, 21, false, null, true)); v.AddChild(Lcd.Text($"{g.Drone!.C.Mass * 1000:0} g ready to fly, {g.Drone.C.M1.Name}, {g.Drone.C.P.Name}", 20, false, Lcd.Faded, true));
        }
        Body("Changing aircraft puts you back at the start.", Lcd.Faded);
    }

    // ---- parts
    Action? facts;
    void Part(string label, Func<string> get, Action<int> step) => pane.AddChild(new ValueRow(label, get, d => { step(d); partsIn = 0.3f; }));
    static int Turn(int i, int d, int n) => ((i + d) % n + n) % n;
    void WorkshopPage()
    {
        if (g.Drone != null) { DroneShop(); return; } var b = g.HeliParts; var stock = HeliConfig.All.First(c => c.Id == g.Sim.C.Id); var packs = HeliBuild.Packs(stock.Id); Head($"Workshop, {stock.Name}");
        string Pk(int i) => $"{packs[i].Cells}S {packs[i].Ah * 1000:0} mAh"; Part("Battery", () => Pk(b.PackIndex(stock)), d => b.Pack = Turn(b.PackIndex(stock), d, packs.Length)); Part("Battery condition", () => HeliBuild.Ages[b.Age], d => b.Age = Turn(b.Age, d, 3));
        Part("Battery position", () => b.PackForward == 0 ? "Balanced" : $"{Math.Abs(b.PackForward)} mm {(b.PackForward > 0 ? "forward" : "back")}", d => b.PackForward = Math.Clamp(b.PackForward + d * 5, -40, 40)); Part("Motor", () => HeliBuild.Motors[b.Motor], d => b.Motor = Turn(b.Motor, d, HeliBuild.Motors.Length));
        Part("Main blades", () => HeliBuild.BladeSets[b.Blades], d => b.Blades = Turn(b.Blades, d, HeliBuild.BladeSets.Length)); Part("Head dampers", () => HeliBuild.DamperSets[b.Dampers], d => b.Dampers = Turn(b.Dampers, d, HeliBuild.DamperSets.Length)); Part("Servos", () => HeliBuild.ServoSets[b.Servos], d => b.Servos = Turn(b.Servos, d, HeliBuild.ServoSets.Length));
        Part("Paint", () => HeliPaint.Name(b.Paint), d => b.Paint = HeliPaint.Step(HeliPaint.Schemes, b.Paint, d)); Part("Night lights", () => HeliPaint.Name(b.Lights), d => b.Lights = HeliPaint.Step(HeliPaint.LightSets, b.Lights, d));
        pane.AddChild(Lcd.Gap(6)); var t = Body(""); facts = () => { var c = HeliConfig.All.First(x => x.Id == stock.Id); b.Apply(c); var (a, min, lift) = HeliBuild.Measure(c); var s = HeliBuild.Measure(stock); Lcd.Set(t, $"{c.Mass:0.00} kg. Hovers on {a:0} A for {min:0.0} minutes, stock {s.Minutes:0.0}. Climbs with {lift:0.0} times its weight, stock {s.Lift:0.0}."); }; facts();
        Body("Hover time is measured in the sim, down to 20 % left. Turn off Endless battery under Flying settings to feel it.", Lcd.Faded); pane.AddChild(new LcdButton("Back to stock", () => { g.Settings.Builds[stock.Id] = new HeliBuild(); g.PartsChanged(); Rebuild(); }, true));
    }
    void DroneShop()
    {
        var b = g.DroneParts!; var c = g.Drone!.C; b.Motor = Math.Min(b.Motor, c.Motors.Length - 1); b.Prop = Math.Min(b.Prop, c.Props.Length - 1); b.Pack = Math.Min(b.Pack, c.Packs.Length - 1); Head($"Workshop, {c.Name}"); Part("Motors", () => c.Motors[b.Motor].Name, d => b.Motor = Turn(b.Motor, d, c.Motors.Length)); Part("Propellers", () => c.Props[b.Prop].Name, d => b.Prop = Turn(b.Prop, d, c.Props.Length));
        Part("Battery", () => $"{c.Packs[b.Pack].Cells}S {c.Packs[b.Pack].Ah * 1000:0} mAh", d => b.Pack = Turn(b.Pack, d, c.Packs.Length)); Part("Battery condition", () => Fpv.QuadBuild.Ages[b.Age], d => b.Age = Turn(b.Age, d, 3)); Part("Camera tilt", () => $"{b.CameraTilt} degrees", d => b.CameraTilt = Math.Clamp(b.CameraTilt + d * 5, 0, 60)); Part("Camera lens", () => $"{b.Lens} degrees", d => b.Lens = Math.Clamp(b.Lens + d * 10, 90, 150)); Part("Picture shape", () => b.Wide ? "16:9" : "4:3", _ => b.Wide = !b.Wide);
        Part("Video transmitter", () => $"{Fpv.QuadBuild.Powers[b.Vtx]} mW", d => b.Vtx = Turn(b.Vtx, d, 4)); Part("Antenna", () => Fpv.QuadBuild.Antennas[b.Antenna], d => b.Antenna = Turn(b.Antenna, d, 2)); Part("Goggles", () => Fpv.QuadBuild.GoggleSets[b.Goggles], d => b.Goggles = Turn(b.Goggles, d, 2)); Part("Filter capacitor", () => b.Capacitor ? "Fitted" : "Left out", _ => b.Capacitor = !b.Capacitor);
        Part("Colour", () => char.ToUpper(b.Colour[0]) + b.Colour[1..], d => b.Colour = HeliPaint.Step(Fpv.QuadBuild.Colours, b.Colour, d)); Toggle("Video interference", () => g.Settings.Analog, v => g.Settings.Analog = v);
        pane.AddChild(Lcd.Gap(4)); var t = Body(""); facts = () => { var x = Fpv.QuadConfig.Get(c.Id, b); var (th, amps, r) = x.Full(); Lcd.Set(t, $"{x.Mass * 1000:0} g, full throttle lifts {th * 4 / x.Weight:0.0} times that, drawing {amps * 4:0} A at {r / 1000:0} thousand rpm."); }; facts();
        pane.AddChild(new LcdButton("Back to stock", () => { var bf = b.Bf; g.Settings.Drones[c.Id] = new Fpv.QuadBuild { Bf = bf }; g.PartsChanged(); Rebuild(); }, true));
    }
    static readonly string[] Whens = { "Never", "When I press F", "By surprise" };
    void FailuresPage()
    {
        var s = g.Settings; bool dr = g.Drone != null; Head("Failures"); Body("Practise for the day something breaks."); pane.AddChild(Lcd.Gap(6)); Row("Something fails", () => Whens[s.FailWhen], d => s.FailWhen = Turn(s.FailWhen, d, 3)); var all = dr ? new[] { Fault.None, Fault.Signal, Fault.Motor } : new[] { Fault.None }.Concat(Faults.All).ToArray();
        string Nm(Fault f) => f == Fault.None ? "Anything" : dr ? f == Fault.Signal ? "Signal dropout" : "Lost propeller" : Faults.Name(f); Label? note = null; string Tell() => s.FailWhat == Fault.None ? "You find out when it happens." : dr ? s.FailWhat == Fault.Signal ? "The radio link goes for six seconds. The drone does what its failsafe page says." : "A propeller flies off. A quad cannot stay up on three." : Faults.Advice(s.FailWhat);
        Row("What", () => Nm(all.Contains(s.FailWhat) ? s.FailWhat : dr ? Fault.Motor : Fault.None), d => { s.FailWhat = all[Turn(Math.Max(0, Array.IndexOf(all, s.FailWhat)), d, all.Length)]; if (note != null) Lcd.Set(note, Tell()); }); Row("Surprise comes within", () => $"{s.FailWithin:0} s", d => s.FailWithin = Step(s.FailWithin, d, 15, 15, 300)); Toggle("Say what broke and what to do", () => s.FailTell, v => s.FailTell = v);
        pane.AddChild(Lcd.Gap(8)); note = Body(Tell()); if (!dr) Body("Get it down upright and the sim tells you how hard you landed. Reset puts everything right.", Lcd.Faded);
    }

    void RadioPage()
    {
        Head("Radio"); if (notice != "") { Warn(notice); pane.AddChild(Lcd.Gap(6)); } if (g.Radio.Notice != "") { Warn(g.Radio.Notice); pane.AddChild(Lcd.Gap(6)); } var j = g.Radio.Joy;
        if (j == null)
        {
            Body("No radio found."); pane.AddChild(Lcd.Gap(6)); Body("1. Turn the radio on and plug it in by USB.\n2. On the radio, choose \"USB Joystick (HID)\".\n3. It shows up here by itself."); pane.AddChild(Lcd.Gap(6));
            Body("Use a radio model with plain stick channels. A real helicopter model with swash mixing or throttle curves will feel wrong.", Lcd.Faded); pane.AddChild(Lcd.Gap(6)); Body("You can fly with the keyboard meanwhile. See Controls."); return;
        }
        Fact("Connected", j.Name);
        if (!g.Radio.Calibrated)
        {
            pane.AddChild(Lcd.Gap(6)); Body(j.IsGamepad ? "This looks like a gamepad, so it works as it is. If it is really a radio, set it up." : "The sim needs to learn which stick is which. It takes about a minute."); pane.AddChild(Lcd.Gap(10));
            pane.AddChild(new LcdButton("Set up this radio", StartCalibration, true, 24)); pane.AddChild(Lcd.Gap(4)); if (!j.IsGamepad) pane.AddChild(new LcdButton("Fly with the keyboard", () => { FlushSettings(); g.Fly(); }, true)); return;
        }
        var p = g.Radio.Profile!; string At(Fn f) => p.Map.TryGetValue(f, out var b) ? b.Button >= 0 ? $"Button {b.Button + 1}" : $"Axis {b.Axis + 1}{(b.Invert ? ", reversed" : "")}" : f switch { Fn.Hold => "H key", Fn.Mode => "Keys 1, 2, 3", Fn.Level => "L key", Fn.Reset => "R key", _ => "Not set" };
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 10); pane.AddChild(h); h.AddChild(padL = new Gimbal(118, false)); h.AddChild(padR = new Gimbal(118, false)); pane.AddChild(Lcd.Gap(4));
        var grid = new GridContainer { Columns = 4 }; grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 0); pane.AddChild(grid); foreach (Fn f in Enum.GetValues<Fn>()) { var a = Lcd.Text(Names.Of(f), 19, false, Lcd.Faded); a.CustomMinimumSize = new Vector2(98, 0); grid.AddChild(a); var b = Lcd.Text(At(f), 19, true); b.CustomMinimumSize = new Vector2(122, 0); grid.AddChild(b); }
        pane.AddChild(Lcd.Gap(6)); StickModeRow(); pane.AddChild(Lcd.Gap(4)); pane.AddChild(new LcdButton("Set up again", StartCalibration, true)); pane.AddChild(Lcd.Gap(4)); pane.AddChild(new LcdButton("Forget this radio", () => { g.Settings.Radios.Remove(j.ProfileKey); g.Radio.Level = g.Settings.SelfLevel; g.Radio.OnReset(); g.ApplySettings(); signature = ""; }, true));
    }
    void StickModeRow() => Row("Stick mode", () => g.Settings.StickMode.ToString(), d => g.Settings.StickMode = (g.Settings.StickMode - 1 + d + 4) % 4 + 1);

    void FlyingPage()
    {
        var s = g.Settings; Head("Flying settings"); Toggle("Self-level", () => g.Radio.Bound(Fn.Level) ? g.Radio.Level : s.SelfLevel, v => { s.SelfLevel = v; if (!g.Radio.Bound(Fn.Level)) g.Radio.Level = v; });
        Row("Slow down rotation (training)", () => $"{s.RateScale * 100:0}%", d => s.RateScale = Step(s.RateScale, d, 0.05f, 0.3f, 1f)); Row("Collective travel", () => $"{s.CollectiveScale * 100:0}%", d => s.CollectiveScale = Step(s.CollectiveScale, d, 0.05f, 0.5f, 1));
        Toggle("Crashes", () => s.Crashes, v => s.Crashes = v); Toggle("Endless battery", () => s.InfiniteBattery, v => s.InfiniteBattery = v);
        Row("Time of day", () => Field.SkyInfo.Get(s.Sky).Name, d => { var all = Field.SkyInfo.All; int i = Array.FindIndex(all, k => k.Id == Field.SkyInfo.Get(s.Sky).Id); s.Sky = all[(i + d + all.Length) % all.Length].Id; });
        Row("Wind", () => s.WindSpeed < 0.05f ? "Calm" : $"{s.WindSpeed:0.0} m/s", d => s.WindSpeed = Step(s.WindSpeed, d, 0.5f, 0, 14)); Row("Gusts", () => $"{s.WindGust * 100:0}%", d => s.WindGust = Step(s.WindGust, d, 0.1f, 0, 1)); Row("Wind direction", () => Names.WindFrom(s.WindFrom), d => s.WindFrom = (MathF.Round(s.WindFrom / 45) * 45 + d * 45 + 360) % 360);
        Toggle("Camera zooms to follow", () => s.AutoZoom, v => s.AutoZoom = v); Toggle("Show sticks", () => s.ShowSticks, v => s.ShowSticks = v); StickModeRow();
    }

    static readonly int[] Rates = { 30, 60, 75, 90, 120, 144, 165, 240 };
    void GraphicsPage()
    {
        var s = g.Settings; Head("Graphics and sound"); LcdButton use = null!; Label note = null!;
        string TierName(int t) => t < 0 ? "Automatic" : ((Tier)t).ToString();
        void Upd() { bool ch = pendingTier != g.Settings.Tier, re = ch && g.TierNeedsRestart(pendingTier); use.Visible = ch; use.Text = re ? $"Restart in {TierName(pendingTier)}" : $"Use {TierName(pendingTier)}"; Lcd.Set(note, re ? "This quality uses a different renderer, so the sim restarts." : pendingTier < 0 ? $"The sim measures your graphics card and picks for you. In use: {g.Quality.Tier}{(g.TuningQuality ? ", still measuring" : "")}." : ((Tier)pendingTier) switch { Tier.Potato => "For old or very weak graphics.", Tier.Low => "For most laptops without a graphics card.", Tier.Medium => "For modest graphics cards.", Tier.High => "For good graphics cards.", _ => "Everything on. Needs a fast graphics card." }); }
        pane.AddChild(new ValueRow("Quality", () => TierName(pendingTier), d => { pendingTier = (pendingTier + 1 + d + 6) % 6 - 1; Upd(); }));
        use = new LcdButton("", () => { FlushSettings(); g.SetTier(pendingTier); signature = ""; }, true); pane.AddChild(use); note = Body("", Lcd.Faded); note.CustomMinimumSize = new Vector2(0, 52); Upd();
        Row("Aim for", () => $"{s.TargetFps} fps", d => { int i = Array.FindIndex(Rates, r => r >= s.TargetFps); s.TargetFps = Rates[Math.Clamp((i < 0 ? Rates.Length - 1 : i) + d, 0, Rates.Length - 1)]; }); Toggle("Vertical sync", () => s.Vsync, v => s.Vsync = v); Toggle("Full screen", () => s.Fullscreen, v => s.Fullscreen = v); Row("Volume", () => $"{s.Volume * 100:0}%", d => s.Volume = Step(s.Volume, d, 0.1f, 0, 1));
        pane.AddChild(new ValueRow("Performance numbers", () => g.ShowPerf ? "On" : "Off", _ => g.ShowPerf = !g.ShowPerf)); pane.AddChild(Lcd.Gap(10));
        Fact("Graphics card", g.GpuName); Fact("Renderer", g.IsCompatibility ? "OpenGL" : "Vulkan / D3D12"); var now = Lcd.Text("", 21, false, Lcd.Faded); pane.AddChild(now); live.Add(() => Lcd.Set(now, $"{g.Fps:0} fps now, drawing at {g.RenderScale * 100:0}% resolution"));
    }

    void ControlsPage()
    {
        Head("Controls"); (string, string)[] keys = { ("W, S", "Collective up, down"), ("A, D", "Rudder left, right"), ("Arrow keys", "Cyclic"), ("H", "Throttle hold, arms a drone"), ("1, 2, 3", "Normal, idle-up 1, idle-up 2"), ("L", "Self-level"), ("Space", "Rescue, or turn a drone over"), ("R", "Reset"), ("C", "Camera"), ("F", "Fail something, if set"), ("V", "Drone video interference"), ("F3", "Performance numbers"), ("Esc", "Menu") };
        foreach (var (k, v) in keys) Fact(k, v); pane.AddChild(Lcd.Gap(10)); Body("Gamepad: left stick collective and rudder, right stick cyclic. A throttle hold, B reset, X self-level, Y flight mode."); pane.AddChild(Lcd.Gap(4)); Body("Collective stays where you leave it on the keyboard.", Lcd.Faded);
    }

    // ---- calibration
    void StartCalibration()
    {
        if (g.Radio.Joy == null) return; notice = ""; FlushSettings(); g.Radio.OnReset(); cal = new CalibrationScreen(); menu.GetChild<Control>(0).Visible = false; menu.AddChild(cal);
        cal.Init(new Calibrator(g.Radio.Joy), () => g.Settings.StickMode, m => { g.Settings.StickMode = m; applyIn = 0.25f; }, done: r => { g.Settings.Radios[g.Radio.Joy!.ProfileKey] = r; g.Radio.Level = g.Settings.SelfLevel; g.Radio.OnReset(); g.ApplySettings(); CloseCalibration(); signature = ""; Focus(Page.Radio); }, cancel: () => { CloseCalibration(); Focus(Page.Radio); });
    }
    void CloseCalibration() { if (cal == null) return; menu.RemoveChild(cal); cal.QueueFree(); cal = null; menu.GetChild<Control>(0).Visible = true; }
}
