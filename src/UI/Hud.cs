using System; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>In flight: a transmitter along the bottom edge (stick, screen, stick) and a red tag when something stops you flying.</summary>
public partial class Hud : Control
{
    IGame g = null!; readonly Gimbal left = new(104, true), right = new(104, true); Label rpm = null!, target = null!, height = null!, speed = null!, batt = null!, battUnit = null!, mode = null!, level = null!, hold = null!, tagHead = null!, tagBody = null!, tip = null!, perf = null!;
    PanelContainer tag = null!, tipBox = null!, perfBox = null!, levelBox = null!, holdBox = null!; ProgressLine rpmLine = null!; Label rpmUnit = null!; bool drone;
    HBoxContainer bar = null!; bool night; float slow, perfT; int kRpm = -1, kTarget = -1, kH = int.MinValue, kS = -1, kB = -1, kMode = -1, kLevel = -1, kHold = -1, kTag = -1; bool flownOnce; float upTime; string crashText = ""; bool kSticks = true;

    public void Init(IGame game)
    {
        g = game; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Theme = Lcd.Theme;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center }; row.AddThemeConstantOverride("separation", 10); AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); row.OffsetTop = -118; row.OffsetBottom = -14; row.Scale = Vector2.One * 0.78f; bar = row; row.PivotOffsetRatio = new Vector2(0.5f, 1);
        row.AddChild(left); var screen = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }; screen.AddThemeStyleboxOverride("panel", Lcd.Pane(14, 5)); row.AddChild(screen); row.AddChild(right);
        var cols = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; cols.AddThemeConstantOverride("separation", 22); screen.AddChild(cols);

        var a = Col(cols, 158); var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; a.AddChild(top); rpm = Lcd.Text("0", 48, true); rpm.CustomMinimumSize = new Vector2(100, 0); rpm.HorizontalAlignment = HorizontalAlignment.Right; top.AddChild(rpm);
        var u = rpmUnit = Lcd.Text("rpm", 20); u.VerticalAlignment = VerticalAlignment.Bottom; u.SizeFlagsVertical = SizeFlags.Fill; u.CustomMinimumSize = new Vector2(0, 48); top.AddChild(u); rpmLine = new ProgressLine(); a.AddChild(rpmLine); target = Lcd.Text("", 17, false, Lcd.Faded); a.AddChild(target);
        (height, _) = Cell(cols, "Height, m", 74); (speed, _) = Cell(cols, "Speed, km/h", 78); (batt, battUnit) = Cell(cols, "Battery, %", 74);
        var c = Col(cols, 108); c.AddThemeConstantOverride("separation", 3); mode = Flag(c, out _); (level, levelBox) = (Flag(c, out var lb), lb); (hold, holdBox) = (Flag(c, out var hb), hb); Lcd.Set(level, "Self-level"); Lcd.Set(hold, "Throttle hold");

        // the tag hangs from the top edge on its cord
        var hang = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center }; AddChild(hang); hang.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide); hang.OffsetTop = 0; hang.OffsetBottom = 118;
        tag = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false, SizeFlagsVertical = SizeFlags.ShrinkBegin }; foreach (var ts in new[] { tagBad, tagGood }) ts.CornerRadiusBottomLeft = ts.CornerRadiusBottomRight = 8; tag.AddThemeStyleboxOverride("panel", tagBad); hang.AddChild(tag);
        var tv = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; tv.AddThemeConstantOverride("separation", 0); tag.AddChild(tv); tagHead = Lcd.Text("", 34, true, Lcd.White); tagBody = Lcd.Text("", 22, false, Lcd.White); foreach (var l in new[] { tagHead, tagBody }) { l.HorizontalAlignment = HorizontalAlignment.Center; tv.AddChild(l); }

        var tc = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }; AddChild(tc); tc.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide); tc.OffsetTop = -176; tc.OffsetBottom = -130;
        tipBox = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false }; tipBox.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 3, 14, 4)); tc.AddChild(tipBox); tip = Lcd.Text("", 20, false, Lcd.GlassLit); tipBox.AddChild(tip);

        perfBox = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false }; perfBox.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 3, 12, 6)); AddChild(perfBox); perfBox.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight); perfBox.GrowHorizontal = GrowDirection.Begin; perfBox.OffsetRight = -16; perfBox.OffsetTop = 16; perf = Lcd.Text("", 18, false, Lcd.GlassLit); perfBox.AddChild(perf);
    }
    readonly StyleBoxFlat tagBad = Lcd.Box(Lcd.Tag, 0, 26, 9), tagGood = Lcd.Box(new Color("1f6b3a"), 0, 26, 9);
    static VBoxContainer Col(Node p, float w) { var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(w, 0), Alignment = BoxContainer.AlignmentMode.Center }; v.AddThemeConstantOverride("separation", 0); p.AddChild(v); return v; }
    static (Label, Label) Cell(Node p, string unit, float w) { var v = Col(p, w); var n = Lcd.Text("0", 36, true); var t = Lcd.Text(unit, 17, false, Lcd.Faded); n.HorizontalAlignment = t.HorizontalAlignment = HorizontalAlignment.Center; v.AddChild(n); v.AddChild(t); return (n, t); }
    static readonly StyleBoxFlat flagOn = Lcd.Box(Lcd.Ink, 2, 8, 0), flagOff = Lcd.Box(Colors.Transparent, 2, 8, 0), flagRed = Lcd.Box(Lcd.Tag, 2, 8, 0);
    static Label Flag(Node p, out PanelContainer box) { box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore }; box.AddThemeStyleboxOverride("panel", flagOn); var l = Lcd.Text("", 19, true, Lcd.GlassLit); l.HorizontalAlignment = HorizontalAlignment.Center; box.AddChild(l); p.AddChild(box); return l; }
    static void SetFlag(Label l, PanelContainer b, bool on, StyleBoxFlat s) { b.AddThemeStyleboxOverride("panel", on ? s : flagOff); l.AddThemeColorOverride("font_color", on ? Lcd.GlassLit : Lcd.Faded); }

    public void Sync(float dt)
    {
        var h = g.Sim; var r = g.Radio; var u = r.Now; bool sticks = g.Settings.ShowSticks;
        bool dark = Field.SkyInfo.Get(g.Settings.Sky).Night; if (dark != night) { night = dark; bar.Modulate = dark ? new Color(0.50f, 0.54f, 0.58f) : Colors.White; } // easy on the eyes after dark
        if (sticks != kSticks) { kSticks = sticks; left.Visible = right.Visible = sticks; }
        if (sticks) { var (lx, ly, rx, ry) = Gimbal.Layout(g.Settings.StickMode); left.Show(Val(u, lx), Val(u, ly)); right.Show(Val(u, rx), Val(u, ry)); }
        if (drone != (g.Drone != null)) { drone = !drone; rpmUnit.Text = drone ? "%" : "rpm"; holdBox.Visible = true; Refresh(); flownOnce = false; }
        if (bar.Visible == g.Goggles) bar.Visible = !g.Goggles;
        if (g.Drone is { } dq) { SyncDrone(dq, r, dt); Perf(dt); return; }
        int m = Math.Clamp(u.FlightMode, 0, 2); if (m != kMode) { kMode = m; mode.Text = Names.Modes[m]; }
        int lv = r.Level ? 1 : 0; if (lv != kLevel) { kLevel = lv; SetFlag(level, levelBox, r.Level, flagOn); }
        int ho = u.ThrottleHold ? 1 : 0; if (ho != kHold) { kHold = ho; SetFlag(hold, holdBox, u.ThrottleHold, flagRed); }
        Tag(h, r, dt);
        if ((slow += dt) >= 0.1f) { slow = 0; Numbers(h); }
        Perf(dt);
    }
    void Perf(float dt)
    {
        if (perfBox.Visible != g.ShowPerf) { perfBox.Visible = g.ShowPerf; perfT = 1; }
        if (g.ShowPerf && (perfT += dt) >= 0.5f)
        {
            perfT = 0; perf.Text = $"{g.Fps:0} fps\nGPU {(g.GpuMs > 0 ? $"{g.GpuMs:0.0} ms" : "not reported")}\nPhysics {g.PhysicsMs:0.00} ms\nResolution {g.RenderScale * 100:0}%\n{g.Quality.Tier}{(g.TuningQuality ? ", still tuning" : "")}\n{(g.IsCompatibility ? "OpenGL" : "Vulkan / D3D12")}";
        }
    }
    static float Val(in Controls u, Fn f) => (float)(f switch { Fn.Aileron => u.Aileron, Fn.Elevator => u.Elevator, Fn.Rudder => u.Rudder, _ => u.Collective });

    void Numbers(Heli h)
    {
        int v = (int)Math.Round(h.HeadRpm / 10) * 10; if (v != kRpm) { kRpm = v; rpm.Text = v.ToString(); }
        int t = (int)Math.Round(h.TargetRpm); if (t != kTarget) { kTarget = t; target.Text = $"Target {t}"; } rpmLine.Show(t > 0 ? (float)(h.HeadRpm / t) : 0);
        int y = (int)Math.Round(Math.Max(0, h.Altitude) * (h.Altitude < 100 ? 10 : 1)); if (y != kH) { kH = y; height.Text = h.Altitude < 100 ? (y / 10f).ToString("0.0") : y.ToString(); }
        int s = (int)Math.Round(h.Vel.Length * 3.6); if (s != kS) { kS = s; speed.Text = s.ToString(); }
        bool inf = h.Tune.InfiniteBattery; int b = inf ? -2 : (int)Math.Ceiling(Math.Max(0, 1 - h.ChargeUsed / h.Capacity) * 100);
        if (b != kB) { kB = b; batt.Text = inf ? "Full" : b.ToString(); bool low = b is >= 0 and <= 20; batt.AddThemeColorOverride("font_color", low ? Lcd.Tag : Lcd.Ink); battUnit.Text = inf ? "Battery, endless" : low ? "Battery, land now" : "Battery, %"; }
    }

    void Tag(Heli h, RadioInput r, float dt)
    {
        double ratio = h.TargetRpm > 0 ? h.HeadRpm / h.TargetRpm : 0; if (ratio > 0.93 && !h.OnGround) flownOnce = true;
        // on the ground the tag says why nothing happens; in the air a deliberate autorotation gets only the small flag
        string note = r.Notice;
        bool empty = !h.Tune.InfiniteBattery && h.ChargeUsed >= h.Capacity;
        bool modelCut = !r.Hold && r.Now.ThrottleHold;
        bool broke = h.Fault != Fault.None; int k = h.Crashed ? 1 : g.Verdict != "" ? 10 : broke && g.Settings.FailTell ? 9 : empty ? 7 : note != "" && r.Joy != null ? 6 : modelCut ? 8 : r.Hold && h.OnGround && ratio < 0.5 ? (r.Bound(Fn.Hold) ? 2 : 3) : 0; bool spooling = !r.Hold && !h.Crashed && h.OnGround && ratio < 0.93; upTime = !h.OnGround ? upTime + dt : 0;
        if (k == 0 && spooling) k = 4; if (k == 0 && !flownOnce && h.OnGround && !r.Hold) k = 5; string say = k == 1 ? h.CrashReason : k == 9 ? h.Fault.ToString() : k == 10 ? g.Verdict : note;
        if (k == kTag && crashText == say) return; kTag = k; crashText = say; tag.Visible = k is 1 or 2 or 3 or 6 or 7 or 8 or 9 or 10; tag.AddThemeStyleboxOverride("panel", k == 10 ? tagGood : tagBad); tipBox.Visible = k is 3 or 4 or 5 && !(k == 3 && flownOnce);
        bool pad = r.Joy is { IsGamepad: true } && !r.Calibrated, keys = r.Joy == null || (!r.Calibrated && !pad);
        switch (k)
        {
            case 1: string why = crashText.Length > 0 ? char.ToUpper(crashText[0]) + crashText[1..] : "Crashed"; tagHead.Text = why; tagBody.Text = r.Bound(Fn.Reset) ? "Use your reset switch or press R to reset" : pad ? "Press B or R to reset" : "Press R to reset"; break;
            case 9: tagHead.Text = Faults.Name(h.Fault); tagBody.Text = Faults.Advice(h.Fault); break;
            case 10: tagHead.Text = "Landed safely"; tagBody.Text = g.Verdict + ". Press R for another go."; break;
            case 7: tagHead.Text = "Battery empty"; tagBody.Text = "Motor off. Press R for a fresh pack."; break;
            case 8: tagHead.Text = "Motor cut"; tagBody.Text = "Check the transmitter model’s throttle output."; break;
            case 6: tagHead.Text = r.Hold ? "Throttle hold is on" : "Check the radio"; tagBody.Text = note; break;
            case 2: tagHead.Text = "Throttle hold is on"; tagBody.Text = "Flick your hold switch off to start the motor"; break;
            case 3: tagHead.Text = "Throttle hold is on"; tagBody.Text = pad ? "Press A or H to start the motor" : "Press H to start the motor"; tip.Text = keys ? "W and S collective, A and D rudder, arrow keys cyclic" : pad ? "Left stick collective and rudder, right stick cyclic" : "Keep the collective stick low while the motor starts"; break;
            case 4: tip.Text = "Motor starting. Wait for full headspeed before you lift off."; break;
            case 5: tip.Text = keys ? "Ready. Hold W until it lifts, then steer with small taps." : "Ready. Raise the collective gently past the middle to lift off."; break;
        }
        if (note != "" && k != 6 && k != 1) { tip.Text = note; tipBox.Visible = h.OnGround; } // plugged in but unreadable: the keyboard still flies
    }
    // ---- racing drones: the same instrument, other readings. In the goggles only the red tag remains, the rest is on the display.
    static readonly string[] FlightNames = { "Acro", "Angle", "Horizon", "Altitude hold", "GPS rescue" };
    void SyncDrone(Fpv.Quad q, RadioInput r, float dt)
    {
        int m = (int)q.Now; if (m != kMode) { kMode = m; mode.Text = FlightNames[m]; } int lv = q.Armed ? 1 : 0; if (lv != kLevel) { kLevel = lv; level.Text = q.Armed ? "Armed" : "Disarmed"; SetFlag(level, levelBox, q.Armed, flagOn); }
        int ho = g.Race!.Next; if (ho != kHold) { kHold = ho; hold.Text = $"Gate {ho + 1}"; SetFlag(hold, holdBox, false, flagOn); }
        if ((slow += dt) >= 0.1f)
        {
            slow = 0; int t = q.Armed ? (int)Math.Round(q.Throttle * 100) : 0; if (t != kRpm) { kRpm = t; rpm.Text = t.ToString(); } rpmLine.Show(t / 100f); string lap = g.Race.Running ? $"Lap {g.Race.Laps + 1}  {(int)(g.Race.Lap / 60)}:{g.Race.Lap % 60:00}" : "Throttle"; if (target.Text != lap) target.Text = lap;
            int y = (int)Math.Round(Math.Max(0, q.Altitude) * 10); if (y != kH) { kH = y; height.Text = (y / 10f).ToString("0.0"); } int s = (int)Math.Round(q.Speed * 3.6); if (s != kS) { kS = s; speed.Text = s.ToString(); }
            int b = q.Endless ? -2 : (int)Math.Ceiling(q.Soc * 100); if (b != kB) { kB = b; batt.Text = q.Endless ? "Full" : b.ToString(); bool low = b is >= 0 and <= 20; batt.AddThemeColorOverride("font_color", low ? Lcd.Tag : Lcd.Ink); battUnit.Text = q.Endless ? "Battery, endless" : low ? "Battery, land now" : "Battery, %"; }
        }
        if (!q.OnGround && q.Armed) flownOnce = true; string note = r.Notice; bool heldUp = !q.Armed && !r.Hold && !q.Broken, empty = !q.Endless && q.Soc <= 0, pad = r.Joy is { IsGamepad: true } && !r.Calibrated, keys = r.Joy == null || (!r.Calibrated && !pad);
        int k = g.AutoLap && !q.Broken ? 108 : q.Broken ? 101 : q.Turtled ? 102 : empty ? 7 : note != "" && r.Joy != null ? 6 : q.SignalLost && g.Settings.FailTell ? 103 : Array.IndexOf(q.PropGone, true) >= 0 && g.Settings.FailTell ? 104 : r.Hold && q.OnGround ? 105 : heldUp && q.OnGround ? 106 : !flownOnce && q.OnGround ? 107 : 0; string say = q.Broken ? q.Why : note + q.Now + g.Goggles;
        if (k == kTag && say == crashText) return; kTag = k; crashText = say; tag.AddThemeStyleboxOverride("panel", tagBad); tag.Visible = k is 101 or 102 or 7 or 6 or 103 or 104 or 105; tipBox.Visible = k is 105 && !flownOnce || k is 106 or 107 or 108; bool holds = q.Now == Fpv.FlightMode.AltHold;
        switch (k)
        {
            case 101: tagHead.Text = q.Why.Length > 0 ? char.ToUpper(q.Why[0]) + q.Why[1..] : "Crashed"; tagBody.Text = r.Bound(Fn.Reset) ? "Use your reset switch or press R to reset" : pad ? "Press B or R to reset" : "Press R to reset"; break;
            case 102: tagHead.Text = "Upside down"; tagBody.Text = r.Bound(Fn.Rescue) ? "Your rescue switch turns it over" : "Press Space to turn it over"; break;
            case 103: tagHead.Text = "No signal"; tagBody.Text = "The drone does what you set under failsafe."; break;
            case 104: tagHead.Text = "Lost a propeller"; tagBody.Text = "It cannot hold itself up. Disarm before it hits something."; break;
            case 105: tagHead.Text = "Disarmed"; tagBody.Text = r.Bound(Fn.Hold) ? "Flick your throttle hold switch off to arm" : pad ? "Press A or H to arm" : "Press H to arm"; tip.Text = keys ? (holds ? "W climbs, S sinks, A and D turn, arrow keys fly. It holds its height by itself." : "W and S throttle, A and D turn, arrow keys fly") : pad ? "Left stick throttle and yaw, right stick pitch and roll" : "Throttle down before you arm"; break;
            case 108: tip.Text = "The autopilot is flying. Press R to take over, C for another camera."; break; case 106: tip.Text = "Lower the throttle all the way to arm."; break; case 107: tip.Text = keys ? "Armed. Hold W to take off. C changes the camera, V turns the video noise off." : holds ? "Armed. Raise the throttle past the middle to climb." : "Armed. Raise the throttle to take off."; break;
            case 7: tagHead.Text = "Battery empty"; tagBody.Text = "Press R for a fresh pack."; break; case 6: tagHead.Text = r.Hold ? "Disarmed" : "Check the radio"; tagBody.Text = note; break;
        }
    }
    /// <summary>Forget what was shown, after a helicopter change or reset.</summary>
    public void Refresh() { kRpm = kTarget = kB = kTag = kMode = kLevel = kHold = -1; if (level != null) { Lcd.Set(level, "Self-level"); Lcd.Set(hold, "Throttle hold"); } kH = int.MinValue; }
}

/// <summary>Headspeed against target: full means at target.</summary>
public partial class ProgressLine : Control
{
    float v = -1; public float Thick = 7; public ProgressLine() { CustomMinimumSize = new Vector2(0, 9); MouseFilter = MouseFilterEnum.Ignore; }
    public void Show(float x) { x = Math.Clamp(x, 0, 1); if (Math.Abs(x - v) < 0.004f) return; v = x; QueueRedraw(); }
    public override void _Draw() { DrawRect(new Rect2(0, 1, Size.X, Thick), Lcd.Ghost); if (v > 0) DrawRect(new Rect2(0, 1, Size.X * v, Thick), Lcd.Ink); }
}
