using System; using System.Collections.Generic; using System.Linq; using Godot; using HeliSim.Fbl; using Basis = HeliSim.Fbl.Basis;
namespace HeliSim;

/// <summary>Flight controller set-up: pick a brand, then see its own pages, names and numbers. Everything takes effect at once,
/// except during the guided first set-up, which is stored at the end.</summary>
public partial class FblScreen : Control
{
    IGame g = null!; Action close = null!; FblSetup S => g.Fbl; readonly Random rnd = new();
    VBoxContainer side = null!, list = null!, info = null!; HBoxContainer banks = null!; Label title = null!, sub = null!, hint = null!, head = null!; ScrollContainer scroll = null!;
    readonly List<LcdButton> tabs = new(); readonly List<(string id, ValueRow row, ColorRect mark)> rows = new(); readonly LcdButton[] bankTab = new LcdButton[FblSetup.Banks];
    int bank, page, step = -1; string heli = "", focused = ""; float applyIn = -1; Dictionary<string, double[]>? before; Bench? bench; LcdButton? armed; string armedText = "";
    // pages before and after the brand's own
    int Own => S.Current.Pages.Length; int First => Own + 1; int Compare => Own + 2; int Copy => Own + 3;

    public void Init(IGame game, Action onClose)
    {
        g = game; close = onClose; Theme = Lcd.Theme; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; bank = Math.Clamp(g.Radio?.Now.FlightMode ?? 0, 0, FblSetup.Banks - 1);
        var frame = new PanelContainer(); frame.AddThemeStyleboxOverride("panel", Lcd.Pane()); AddChild(frame); frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 36);
        var v = Box(frame, 0); var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 0, 18, 6)); v.AddChild(bar); var bh = new HBoxContainer(); bar.AddChild(bh);
        title = Lcd.Text("Flight controller", 28, true, Lcd.GlassLit); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; bh.AddChild(title); sub = Lcd.Text("", 20, false, Lcd.GlassLit); bh.AddChild(sub);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 0); v.AddChild(body);
        side = Box(Pad(body, 14, 12, 236), 2); body.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(2, 0) });
        var mid = Box(Pad(body, 18, 12, 0), 4); ((Control)mid.GetParent()).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var top = new HBoxContainer(); mid.AddChild(top); head = Lcd.Text("", 30, true); head.SizeFlagsHorizontal = SizeFlags.ExpandFill; head.ClipText = true; top.AddChild(head); banks = new HBoxContainer(); banks.AddThemeConstantOverride("separation", 2); top.AddChild(banks);
        for (int i = 0; i < bankTab.Length; i++) { int k = i; var b = new LcdButton($"Bank {i + 1}", () => SetBank(k)) { FocusMode = FocusModeEnum.None }; bankTab[i] = b; banks.AddChild(b); }
        scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; mid.AddChild(scroll);
        var sb = scroll.GetVScrollBar(); sb.AddThemeStyleboxOverride("scroll", Lcd.Box(Lcd.Ghost, 0, 4)); foreach (var n in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) sb.AddThemeStyleboxOverride(n, Lcd.Box(Lcd.Ink, 0, 4));
        list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; list.AddThemeConstantOverride("separation", 2); scroll.AddChild(list);
        body.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(2, 0) }); info = Box(Pad(body, 18, 16, 330), 8);
        v.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(0, 2) }); hint = Lcd.Text("", 18, false, Lcd.Faded); Pad(v, 26, 5, 0).AddChild(hint);
        Tabs(); Open(0); FocusTab(0);
    }
    static VBoxContainer Box(Node parent, int gap) { var b = new VBoxContainer(); b.AddThemeConstantOverride("separation", gap); parent.AddChild(b); return b; }
    static MarginContainer Pad(Node parent, int x, int y, float width) { var m = new MarginContainer { CustomMinimumSize = new Vector2(width, 0) }; foreach (var (e, n) in new[] { ("left", x), ("right", x), ("top", y), ("bottom", y) }) m.AddThemeConstantOverride("margin_" + e, n); parent.AddChild(m); return m; }
    static void Clear(Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }

    public void Sync(float dt)
    {
        if (heli != g.Sim.C.Id) { if (heli != "") { step = -1; before = null; Tabs(); Open(0); FocusTab(0); } heli = g.Sim.C.Id; }
        if (applyIn >= 0 && (applyIn -= dt) < 0) g.FblChanged();
        bench?.Advance(dt, S.Compile(bank, g.Sim.C));
    }
    void Changed() { if (step < 0) applyIn = 0.12f; Marks(); }
    void Flush() { if (applyIn >= 0) { applyIn = -1; g.FblChanged(); } }
    void Status() { Lcd.Set(sub, $"{g.Sim.C.Name}   {S.Current.Name}"); for (int i = 0; i < bankTab.Length; i++) bankTab[i].Mark = i == bank; }
    void SetBank(int b) { bank = b; Status(); if (page == Compare || page == Copy) Open(page); else { foreach (var r in rows) r.row.Refresh(); Marks(); if (focused != "") Help(focused); } }

    // ---- the list on the left
    void Tabs()
    {
        Clear(side); tabs.Clear(); foreach (var (n, i) in new[] { "Brand" }.Concat(S.Current.Pages.Select(p => p.Title)).Concat(new[] { "First set-up", "Changes", "Copy or reset" }).Select((n, i) => (n, i)))
        {
            if (i == 1 || i == First) side.AddChild(Lcd.Gap(6)); var b = new LcdButton(n, () => Into(), false, 21); tabs.Add(b); side.AddChild(b); b.FocusEntered += () => { if (step < 0) Open(i); };
        }
        side.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); var closeButton = new LcdButton("Close", Leave, true); side.AddChild(closeButton);
        for (int i = 0; i < tabs.Count; i++)
        {
            var below = i + 1 < tabs.Count ? tabs[i + 1] : closeButton;
            tabs[i].FocusNeighborBottom = tabs[i].GetPathTo(below);
            below.FocusNeighborTop = below.GetPathTo(tabs[i]);
        }
        Status();
    }
    void FocusTab(int i) => tabs[i].GrabFocus();
    bool InList() { var f = GetViewport().GuiGetFocusOwner(); return f != null && list.IsAncestorOf(f); }
    void Into() { if (list.FindChildren("*", "Control", true, false).OfType<Control>().FirstOrDefault(c => c.FocusMode == FocusModeEnum.All && c.IsVisibleInTree()) is { } c) c.GrabFocus(); }
    void Leave() { if (step >= 0) Abandon(); Flush(); close(); }

    public override void _Input(InputEvent e)
    {
        if (g == null || !IsVisibleInTree() || !e.IsPressed()) return; var view = GetViewport(); // leaving takes this screen out of the tree
        if (e.IsActionPressed("ui_cancel")) { if (step >= 0) { Abandon(); Open(First); FocusTab(First); } else if (InList()) FocusTab(page); else Leave(); }
        else if (e is InputEventKey { Echo: false, CtrlPressed: false } k && k.Keycode is >= Key.Key1 and <= Key.Key3) SetBank((int)(k.Keycode - Key.Key1));
        else if (e.IsActionPressed("ui_right") && !InList() && step < 0) Into(); else return;
        view.SetInputAsHandled();
    }

    // ---- pages
    void Open(int p)
    {
        page = p; Clear(list); rows.Clear(); bench = null; armed = null; focused = ""; scroll.ScrollVertical = 0; for (int i = 0; i < tabs.Count; i++) tabs[i].Mark = i == p; banks.Visible = p != 0 && p != First || step >= 0; Status(); Clear(info);
        Lcd.Set(hint, "Up and down to choose, Enter to go in, Esc to go back");
        if (p == 0) BrandPage(); else if (p <= Own) { var pg = S.Current.Pages[p - 1]; Lcd.Set(head, pg.Title); foreach (var q in pg.Params) Row(q); Help(pg.Params[0].Id); Lcd.Set(hint, "Left and right to change, with Shift ten times faster, Delete for the starting value, 1 2 3 for the bank, Esc to go back"); }
        else if (p == First) SetupPage(); else if (p == Compare) ComparePage(); else CopyPage(); Marks();
    }
    void Row(FblParam p)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 4); list.AddChild(h); var mark = new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(5, 0), MouseFilter = MouseFilterEnum.Ignore }; h.AddChild(mark);
        FblRow r = new(p.Label, () => p.Show(S.Get(p.Id, bank)), n => { S.Set(p.Id, bank, Next(p, S.Get(p.Id, bank), n)); Changed(); Help(p.Id); }, () => { S.Reset(p.Id, bank); Changed(); Help(p.Id); }, p.Options == null) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        r.FocusEntered += () => Help(p.Id); r.MouseEntered += () => Help(p.Id); r.MouseExited += () => { foreach (var x in rows) if (x.row.HasFocus()) Help(x.id); }; if (p.Effect == Effect.None) r.SelfModulate = new Color(1, 1, 1, 1); h.AddChild(r); rows.Add((p.Id, r, mark));
        if (p.Effect == Effect.None) { var n = Lcd.Text("no effect", 17, false, Lcd.Faded); n.CustomMinimumSize = new Vector2(64, 0); h.AddChild(n); } else h.AddChild(new Control { CustomMinimumSize = new Vector2(64, 0), MouseFilter = MouseFilterEnum.Ignore });
    }
    static double Next(FblParam p, double v, int n) => p.Options != null ? ((int)v + Math.Sign(n) + p.Options.Length) % p.Options.Length : v + n * p.Step;
    void Marks() { foreach (var (id, _, m) in rows) m.Color = step < 0 && S.Changed(id, bank) ? Lcd.Ink : Colors.Transparent; }

    void Say(string s, int size = 21, bool bold = false, Color? c = null) => info.AddChild(Lcd.Text(s, size, bold, c, true));
    void Tagged(string s) { var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ghost, 2, 10, 4)); p.AddChild(Lcd.Text(s, 20, true, null, true)); info.AddChild(p); }
    static string Origin(Basis b) => b switch { Basis.Maker => "from the maker", Basis.Reported => "reported, not checked", _ => "the sim's own" };
    void Help(string id)
    {
        if (page == 0 || page > Own && step < 0 || S.Current.Find(id) is not { } p) return; focused = id; Clear(info); Say(p.Label, 25, true); Say(p.Help);
        if (p.Effect == Effect.None) Tagged("No effect in the sim"); else if (p.Effect == Effect.Approximate) Tagged("Approximate in the sim");
        double st = S.Start(id, bank); if (step < 0) Say(S.Changed(id, bank) ? $"Changed. Starts at {p.Show(st)}." : $"This is the starting value{(p.Start != null && st != p.Default && p.DefaultBasis != Basis.Sim ? $" in the sim; the unit's own default is {p.Show(p.Default)}" : "")}.");
        if (p.Options == null) Say($"Range {p.Show(p.Min)} to {p.Show(p.Max)}, {Origin(p.RangeBasis)}.", 19, false, Lcd.Faded); else Say($"Choices: {Origin(p.RangeBasis)}.", 19, false, Lcd.Faded);
        Say($"Default: {Origin(p.DefaultBasis)}.{(p.PerBank ? "" : " The same in all banks.")}", 19, false, Lcd.Faded);
    }

    void BrandPage()
    {
        Lcd.Set(head, "Which flight controller?"); foreach (var b in FblBrands.All)
        {
            bool on = b.Id == S.Brand; var k = new LcdButton(on ? $"{b.Name}  (in use)" : b.Name, () => { if (S.Brand == b.Id) return; S.Brand = b.Id; applyIn = 0.12f; Tabs(); Open(0); tabs[0].GrabFocus(); Into(); foreach (var c in list.GetChildren()) if (c is LcdButton l && l.Text.StartsWith(b.Name)) l.GrabFocus(); }, false, 27); list.AddChild(k); k.FocusEntered += () => About(b);
        }
        if (S.Problem != "") { var w = new PanelContainer(); w.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Tag, 2, 12, 7)); w.AddChild(Lcd.Text(S.Problem, 21, true, Lcd.White, true)); list.AddChild(w); } About(S.Current);
    }
    void About(FblBrand b)
    {
        Clear(info); Say(b.Name, 25, true); Say(b.Follows); int all = b.All.Count(), act = b.All.Count(p => p.Effect != Effect.None); Say($"{all} settings on {b.Pages.Length} pages. {act} of them change how the helicopter flies here.");
        Say("Each brand keeps its own values, for each helicopter.", 21); Say("Not made or approved by the brand. Names are used to describe the layout.", 18, false, Lcd.Faded);
    }

    void ComparePage()
    {
        var ch = S.Changes(bank); Lcd.Set(head, ch.Count == 0 ? "Nothing changed" : ch.Count == 1 ? "1 change" : $"{ch.Count} changes"); Say("Changes", 25, true); Say($"Settings in bank {bank + 1} that differ from the starting values. Enter puts one back."); Lcd.Set(hint, "Enter to put a setting back, 1 2 3 for the bank, Esc to go back");
        if (ch.Count == 0) list.AddChild(Lcd.Text($"Bank {bank + 1} is still on the starting values.", 21, false, Lcd.Faded));
        foreach (var p in ch) { string where = S.Current.Pages.First(x => x.Params.Contains(p)).Title; list.AddChild(new LcdButton($"{where}, {p.Label}:  {p.Show(S.Get(p.Id, bank))}, starts at {p.Show(S.Start(p.Id, bank))}", () => { S.Reset(p.Id, bank); applyIn = 0.12f; Open(Compare); if (S.Changes(bank).Count > 0) Into(); else FocusTab(Compare); }) { ClipText = true }); }
    }
    void CopyPage()
    {
        Lcd.Set(head, $"Copy or reset bank {bank + 1}"); Say("Copy or reset", 25, true); Say("Banks go with the flight modes of the helicopter: 1 normal, 2 idle-up 1, 3 idle-up 2. A copy takes the rotor speed with it.");
        for (int i = 0; i < FblSetup.Banks; i++) { int to = i; if (i != bank) Twice($"Copy bank {bank + 1} to bank {i + 1}", () => S.CopyBank(bank, to)); } list.AddChild(Lcd.Gap(10));
        Twice($"Reset bank {bank + 1}", () => { foreach (var p in S.Current.All) if (p.PerBank) S.Reset(p.Id, bank); }); Twice($"Reset everything for {S.Current.Name}", S.ResetToDefaults);
    }
    /// <summary>A button that overwrites something asks once more.</summary>
    void Twice(string text, Action act)
    {
        LcdButton b = null!; b = new LcdButton(text, () => { if (armed != b) { if (armed != null) armed.Text = armedText; armed = b; armedText = text; b.Text = text + "?  Press again to do it"; return; } armed = null; act(); applyIn = 0.12f; b.Text = text + ": done"; }, false, 23); list.AddChild(b);
        b.FocusExited += () => { if (armed == b) armed = null; b.Text = text; };
    }

    // ---- guided first set-up
    void SetupPage()
    {
        var steps = S.Current.Setup; Lcd.Set(head, step < 0 ? "First set-up" : steps[step].Title);
        if (step < 0)
        {
            var t = Lcd.Text($"Set the {S.Current.Name} up as if you had just fitted it.\n\nA new unit does not know which way your servos and gyros work, so some directions start out wrong. Find and correct them on the bench, as you would on a real helicopter. The sim will not tell you if you miss one: a reversed gyro crashes at lift-off.\n\nNothing is stored until the last step.", 21, false, null, true); list.AddChild(t); list.AddChild(Lcd.Gap(12));
            list.AddChild(new LcdButton("Start", () => { before = S.Snapshot(); S.ScrambleDirections(rnd); GoTo(0); }, true, 24)); Say("Steps", 25, true); foreach (var (s, i) in steps.Select((s, i) => (s, i))) Say($"{i + 1}. {s.Title}", 20); return;
        }
        var st = steps[step]; list.AddChild(Lcd.Text(st.Text, 21, false, null, true)); if (st.Check != BenchCheck.None) { bench = new Bench(st.Check); list.AddChild(bench); } list.AddChild(Lcd.Gap(6));
        foreach (var id in st.Params) Row(S.Current.Find(id)!); list.AddChild(Lcd.Gap(10)); var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 10); list.AddChild(h); bool last = step == steps.Length - 1;
        h.AddChild(new LcdButton(last ? "Store and finish" : "Next", () => { if (last) Finish(); else GoTo(step + 1); }, true)); if (step > 0) h.AddChild(new LcdButton("Back", () => GoTo(step - 1), true)); h.AddChild(new LcdButton("Stop without storing", () => { Abandon(); Open(First); FocusTab(First); }, true));
        Say($"Step {step + 1} of {steps.Length}", 25, true); Help(st.Params[0]); Lcd.Set(hint, "Left and right to change, down to Next, Esc to stop without storing");
    }
    void GoTo(int s) { step = s; Open(First); banks.Visible = false; foreach (var t in tabs) t.FocusMode = FocusModeEnum.None; Into(); }
    void Unlock() { step = -1; before = null; foreach (var t in tabs) t.FocusMode = FocusModeEnum.All; }
    void Abandon() { if (before != null) S.Restore(before); Unlock(); }
    void Finish()
    {
        Unlock(); applyIn = 0; Open(First); Clear(list); Lcd.Set(head, "Set-up stored"); list.AddChild(Lcd.Text("Lift off gently the first time. If the helicopter leans or spins harder the more it moves, a gyro direction is wrong: put it down and check again.", 21, false, null, true)); list.AddChild(Lcd.Gap(10)); list.AddChild(new LcdButton("Close", Leave, true, 24)); Into();
    }

    /// <summary>A setting row that also takes Shift for big steps, Delete for the starting value, and speeds up while a key is held.</summary>
    internal partial class FblRow : ValueRow
    {
        readonly Action<int> step; readonly Action reset; readonly bool number; int held;
        public FblRow(string label, Func<string> read, Action<int> change, Action undo, bool isNumber) : base(label, read, change) { step = change; reset = undo; number = isNumber; }
        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Delete or Key.Backspace }) { reset(); Refresh(); AcceptEvent(); return; }
            int d = e.IsActionPressed("ui_left", true) ? -1 : e.IsActionPressed("ui_right", true) ? 1 : 0;
            if (d != 0 && number) { held = e.IsEcho() ? held + 1 : 0; bool shift = e is InputEventKey { ShiftPressed: true }; step(d * (shift ? 10 : held > 60 ? 20 : held > 20 ? 5 : 1)); Refresh(); AcceptEvent(); return; }
            if (e is InputEventKey { ShiftPressed: true, Pressed: true } k && k.Keycode is Key.Left or Key.Right && number) return;
            base._GuiInput(e);
        }
    }

    /// <summary>The helicopter on the bench: what goes in on the left, what the swash or tail does on the right. It never says whether that is right.</summary>
    partial class Bench : Control
    {
        readonly BenchCheck check; double t; FblTune tune = new();
        public Bench() : this(BenchCheck.None) { }
        public Bench(BenchCheck c) { check = c; CustomMinimumSize = new Vector2(0, 218); MouseFilter = MouseFilterEnum.Ignore; }
        public void Advance(float dt, FblTune now) { t = (t + dt) % 6; tune = now; QueueRedraw(); }
        public override void _Draw()
        {
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), Lcd.Ink, false, 2); bool second = t >= 3; double u = Math.Clamp(1.5 * Math.Sin((t % 3) / 3 * Math.PI), 0, 1); float w = Size.X;
            void Cap(float x, string s) => DrawString(Lcd.Medium, new Vector2(x - 110, Size.Y - 12), s, HorizontalAlignment.Center, 220, 19, Lcd.Ink);
            if (check is BenchCheck.RudderStick or BenchCheck.RudderGyro)
            {
                bool hand = check == BenchCheck.RudderGyro; double push = FblBench.Tail(tune, hand ? 0 : u, hand ? u : 0); if (!hand) Stick(new Vector2(w * 0.24f, 96), (float)u, 0); Cap(w * 0.24f, hand ? "" : "Rudder stick right");
                var c = new Vector2(w * (hand ? 0.5f : 0.66f), 84); float a = hand ? (float)u * 0.35f : 0; Vector2 R(float x, float y) => c + new Vector2(x, y).Rotated(a);
                DrawColoredPolygon(new[] { R(0, -58), R(16, -30), R(14, 14), R(4, 26), R(-4, 26), R(-14, 14), R(-16, -30) }, Lcd.Ink); DrawLine(R(0, 20), R(0, 96), Lcd.Ink, 5); DrawLine(R(-3, 84), R(-3, 106), Lcd.Ink, 3);
                Arrow(R(0, 95), new Vector2(-(float)push * 70, 0).Rotated(a), Lcd.Tag); Cap(c.X, hand ? "From above, nose turned right by hand" : "From above, red: push on the tail"); return;
            }
            bool byHand = check == BenchCheck.CyclicGyro, coll = check == BenchCheck.Collective; double ail = !coll && !byHand && !second ? u : 0, ele = !coll && !byHand && second ? u : 0, hr = byHand && !second ? u : 0, hf = byHand && second ? u : 0;
            var s = FblBench.Swash(tune, ail, ele, coll ? u : 0, hr, hf); if (!byHand) Stick(new Vector2(w * 0.17f, 96), (float)ail, (float)(coll ? u : ele)); Cap(w * 0.17f, byHand ? "" : coll ? "Collective stick up" : second ? "Cyclic stick forward" : "Cyclic stick right");
            float x1 = w * (byHand ? 0.27f : 0.47f), x2 = w * (byHand ? 0.73f : 0.8f); Mast(new Vector2(x1, 150), (float)hr, (float)s.right, (float)s.up, false); Mast(new Vector2(x2, 150), (float)hf, (float)s.forward, (float)s.up, true);
            Cap(x1, byHand && !second ? "From behind, tilted right" : "From behind"); Cap(x2, byHand && second ? "From the right, nose down" : "From the right, nose right");
        }
        void Stick(Vector2 c, float x, float y) { DrawRect(new Rect2(c - new Vector2(62, 62), new Vector2(124, 124)), Lcd.Ink, false, 2); DrawLine(c - new Vector2(56, 0), c + new Vector2(56, 0), Lcd.Ghost, 1.5f); DrawLine(c - new Vector2(0, 56), c + new Vector2(0, 56), Lcd.Ghost, 1.5f); DrawCircle(c + new Vector2(x, -y) * 48, 10, Lcd.Ink); }
        /// <summary>Body, mast and swashplate. hand tilts the whole helicopter clockwise in the picture, sw the plate on it.</summary>
        void Mast(Vector2 foot, float hand, float sw, float up, bool fromSide)
        {
            float a = hand * 0.30f; Vector2 R(float x, float y) => foot + new Vector2(x, y).Rotated(a); if (hand > 0.02f) DrawDashedLine(foot + new Vector2(-95, 28), foot + new Vector2(95, 28), Lcd.Ghost, 2, 6);
            if (fromSide) { DrawColoredPolygon(new[] { R(-26, 0), R(30, 0), R(56, 22), R(34, 34), R(-22, 34) }, Lcd.Ink); DrawLine(R(-24, 8), R(-96, 4), Lcd.Ink, 4); } else DrawColoredPolygon(new[] { R(-20, 0), R(20, 0), R(26, 20), R(16, 36), R(-16, 36), R(-26, 20) }, Lcd.Ink);
            DrawLine(R(0, 2), R(0, -112), Lcd.Faded, 5); DrawLine(R(-60, -112), R(60, -112), Lcd.Ghost, 3); var c = R(0, -48 - up * 24); var d = new Vector2(46, 0).Rotated(a + sw * 0.30f); DrawLine(c - d, c + d, Lcd.Tag, 9); DrawCircle(c, 8, Lcd.Ink);
        }
        void Arrow(Vector2 at, Vector2 v, Color c) { if (v.Length() < 6) return; var n = v.Normalized(); var p = new Vector2(-n.Y, n.X); DrawLine(at, at + v, c, 8); DrawColoredPolygon(new[] { at + v + n * 18, at + v + p * 13, at + v - p * 13 }, c); }
    }
}
