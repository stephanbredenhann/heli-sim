using System; using Godot;
namespace HeliSim;

/// <summary>Walks through Calibrator's steps: what to do on the left, what the radio is sending on the right.</summary>
public partial class CalibrationScreen : PanelContainer
{
    Calibrator c = null!; Func<int> getMode = null!; Action<int> setMode = null!; Label count = null!, title = null!, hint = null!, problem = null!, under = null!; ProgressLine hold = null!, steps = null!; LcdButton next = null!, skip = null!, back = null!; readonly Gimbal left = new(168, false), right = new(168, false); readonly AxisBars bars = new(); int shown = -1; bool release;
    public JoySource Joy => c.Joy; public Calibrator Calibrator => c;

    public void Init(Calibrator cal, Func<int> stickMode, Action<int> setStickMode, Action<RadioProfile> done, Action cancel)
    {
        c = cal; getMode = stickMode; setMode = setStickMode; AddThemeStyleboxOverride("panel", Lcd.Pane()); SetAnchorsAndOffsetsPreset(LayoutPreset.Center); GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both; CustomMinimumSize = new Vector2(1060, 560);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 0); AddChild(v); var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 0, 18, 6)); v.AddChild(bar); var bh = new HBoxContainer(); bar.AddChild(bh);
        var n = Lcd.Text(c.Joy.Name, 26, true, Lcd.GlassLit); n.SizeFlagsHorizontal = SizeFlags.ExpandFill; n.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; bh.AddChild(n); count = Lcd.Text("", 20, false, Lcd.GlassLit); bh.AddChild(count);
        steps = new ProgressLine { Thick = 6 }; v.AddChild(steps);
        var m = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; foreach (var e in new[] { "left", "right", "top", "bottom" }) m.AddThemeConstantOverride("margin_" + e, 24); v.AddChild(m); var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 40); m.AddChild(h);
        var a = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; a.AddThemeConstantOverride("separation", 10); h.AddChild(a); title = Lcd.Text("", 34, true, null, true); hint = Lcd.Text("", 23, false, null, true); a.AddChild(title); a.AddChild(hint); a.AddChild(Lcd.Gap(4)); hold = new ProgressLine { Thick = 16, CustomMinimumSize = new Vector2(0, 18) }; a.AddChild(hold); problem = Lcd.Text("", 22, true, Lcd.Tag, true); a.AddChild(problem);
        a.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); var buttons = new HBoxContainer(); buttons.AddThemeConstantOverride("separation", 10); a.AddChild(buttons);
        next = new LcdButton("Next", () => { if (c.Step.Kind == Calibrator.Kind.Done) { if (c.CanFinish) done(c.Result); } else c.Next(); }, true, 24); skip = new LcdButton("Skip", c.Skip, true, 24); back = new LcdButton("Back", c.Back, true, 24); var quit = new LcdButton("Cancel", cancel, true, 24); foreach (var b in new[] { next, skip, back, quit }) { b.CustomMinimumSize = new Vector2(96, 42); buttons.AddChild(b); }
        var r = new VBoxContainer { CustomMinimumSize = new Vector2(440, 0) }; r.AddThemeConstantOverride("separation", 12); h.AddChild(r); var gh = new HBoxContainer(); gh.AddThemeConstantOverride("separation", 16); r.AddChild(gh); gh.AddChild(left); gh.AddChild(right); under = Lcd.Text("", 18, false, Lcd.Faded); r.AddChild(under);
        var mode = new ValueRow("Stick mode", () => getMode().ToString(), d => { setMode((getMode() - 1 + d + 4) % 4 + 1); shown = -1; }); r.AddChild(mode); r.AddChild(bars); Sync(0);
    }

    public void Sync(float dt)
    {
        c.Update(dt); next.Disabled = c.Step.Kind == Calibrator.Kind.Done && !c.CanFinish; if (shown != c.Index || release != c.WaitingForRelease) Restep(); Lcd.Set(problem, c.Problem); hold.Show(c.WaitingForRelease ? 1 : c.Progress);
        var (lx, ly, rx, ry) = Gimbal.Layout(getMode()); left.Show(Val(lx), Val(ly)); right.Show(Val(rx), Val(ry)); bars.Show(c.Joy, c.Result);
    }
    float Val(Fn f) => c.Result.Map.TryGetValue(f, out var b) ? RadioInput.Read(c.Joy, b) : 0;

    public override void _Input(InputEvent e)
    {   // arrows or Tab bring the cursor back when it is parked
        if (!e.IsPressed() || GetViewport().GuiGetFocusOwner() != null) return;
        if (e.IsActionPressed("ui_left") || e.IsActionPressed("ui_right") || e.IsActionPressed("ui_up") || e.IsActionPressed("ui_down") || e.IsActionPressed("ui_focus_next")) { (c.NeedsNext ? next : c.CanSkip ? skip : back).GrabFocus(); GetViewport().SetInputAsHandled(); }
    }

    void Restep()
    {
        bool moved = shown != c.Index; shown = c.Index; release = c.WaitingForRelease; var s = c.Step; bool done = s.Kind == Calibrator.Kind.Done, stick = s.Kind == Calibrator.Kind.Stick;
        count.Text = done ? "Done" : $"Step {c.Index + 1} of {Calibrator.Steps.Length - 1}"; steps.Show(c.Index / (Calibrator.Steps.Length - 1f)); title.Text = release ? "Got it. Now centre that stick" : s.Title; hint.Text = release ? "" : s.Hint;
        hold.Visible = stick; next.Visible = c.NeedsNext; next.Text = done ? "Finish" : "Next"; skip.Visible = c.CanSkip; back.Visible = c.CanBack;
        if (moved || GetViewport()?.GuiGetFocusOwner() is not { } o || !o.IsVisibleInTree()) { if (c.NeedsNext) next.GrabFocus(); else GetViewport()?.GuiReleaseFocus(); } // nothing to press while a stick or switch is being moved, so a stray Enter does no harm
        var (lx, ly, rx, ry) = Gimbal.Layout(getMode()); Vector2? L = null, R = null; if (stick && !release) { if (s.Fn == lx) L = Vector2.Right; if (s.Fn == ly) L = Vector2.Down; if (s.Fn == rx) R = Vector2.Right; if (s.Fn == ry) R = Vector2.Down; } left.Want(L); right.Want(R);
        under.Text = $"Left: {Names.Of(lx).ToLowerInvariant()}, {Names.Of(ly).ToLowerInvariant()}.  Right: {Names.Of(rx).ToLowerInvariant()}, {Names.Of(ry).ToLowerInvariant()}.";
    }
}
