using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using Godot; using HeliSim.Edge;
using Curve = HeliSim.Edge.Curve;
namespace HeliSim;

/// <summary>A transmitter you can set up: live sticks, switches and pots around a screen with EdgeTX's model pages.
/// This file is the case, navigation, forms and pick lists; EdgePages.cs holds the pages.</summary>
public partial class EdgeScreen : Control
{
    enum Page { Models, Setup, Heli, Modes, Inputs, Mixes, Outputs, Curves, GVars, Logical, Functions, Monitor }
    static readonly string[] Titles = { "Models", "Model setup", "Heli setup", "Flight modes", "Inputs", "Mixes", "Outputs", "Curves", "Global variables", "Logical switches", "Special functions", "Channel monitor" };

    IGame g = null!; Action close = null!; EdgeRadio R => g.Edge; EdgeModel M => g.Edge.Model;
    readonly List<Action> hw = new(), live = new(); readonly LcdButton[] tabs = new LcdButton[Titles.Length]; EdgeStick left = null!, right = null!; LcdButton own = null!, sim = null!; Label why = null!, warn = null!, title = null!, info = null!, foot = null!; Control stage = null!; VBoxContainer pane = null!; HBoxContainer keys = null!; Control? overlay; Action? overlayBack; Control? before;
    readonly List<(Key key, bool alt, Action act)> hot = new(); readonly Stack<(Action build, int line, int scroll)> stack = new(); Action build = () => { }; Page page = Page.Setup; float tick, saveIn = -1; bool fresh = true; int mode; ScrollContainer scroll = null!; Action? variable; string message = "";

    public override void _Ready() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); }

    public void Init(IGame game, Action onClose)
    {
        g = game; close = onClose; Theme = Lcd.Theme; MouseFilter = MouseFilterEnum.Stop; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var m = Margin(12, 10, 12, 10); m.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(m); var v = V(8); m.AddChild(v);

        // who does the mixing: the one choice everything below depends on
        var top = new PanelContainer(); top.AddThemeStyleboxOverride("panel", Lcd.Pane(12, 6)); v.AddChild(top); var th = H(14); top.AddChild(th); var tv = V(2); tv.Alignment = BoxContainer.AlignmentMode.Center; tv.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        own = Soft("Use my radio's own mixes", () => Choose(false)); sim = Soft("Mix inside the sim", () => Choose(true)); foreach (var b in new[] { own, sim }) { b.CustomMinimumSize = new Vector2(200, 40); b.SizeFlagsVertical = SizeFlags.ShrinkCenter; th.AddChild(b); }
        th.AddChild(tv); why = Lcd.Text("", 19, false, null, true); warn = Lcd.Text("", 19, true, Lcd.Tag, true); tv.AddChild(why); tv.AddChild(warn); var quit = Soft("Close", Close); quit.CustomMinimumSize = new Vector2(84, 40); quit.SizeFlagsVertical = SizeFlags.ShrinkCenter; th.AddChild(quit);

        var body = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; body.AddThemeStyleboxOverride("panel", Case.Body); v.AddChild(body); var bm = Margin(14, 12, 14, 12); body.AddChild(bm); var bh = H(12); bm.AddChild(bh);
        bh.AddChild(Side(true)); bh.AddChild(Screen()); bh.AddChild(Side(false)); Go(Page.Setup); Sync(1);
    }

    static MarginContainer Margin(int l, int t, int r, int b) { var m = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore }; m.AddThemeConstantOverride("margin_left", l); m.AddThemeConstantOverride("margin_top", t); m.AddThemeConstantOverride("margin_right", r); m.AddThemeConstantOverride("margin_bottom", b); return m; }
    static VBoxContainer V(int gap) { var b = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static HBoxContainer H(int gap) { var b = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; b.AddThemeConstantOverride("separation", gap); return b; }
    static LcdButton Soft(string t, Action a, int size = 20) => new(t, a, true, size) { FocusMode = FocusModeEnum.None };

    // ---- the case
    static double Stick(in RadioHardware h, Fn f) => f switch { Fn.Rudder => h.Rud, Fn.Elevator => h.Ele, Fn.Collective => h.Thr, _ => h.Ail };
    static int TrimIndex(Fn f) => f switch { Fn.Rudder => 0, Fn.Elevator => 1, Fn.Collective => 2, _ => 3 };
    void SetStick(Fn f, double v) { var h = R.Hardware; switch (f) { case Fn.Rudder: h.Rud = v; break; case Fn.Elevator: h.Ele = v; break; case Fn.Collective: h.Thr = v; break; default: h.Ail = v; break; } R.Hardware = h; }
    static int Get(in RadioHardware h, int i) => i switch { 0 => h.SA, 1 => h.SB, 2 => h.SC, 3 => h.SD, 4 => h.SE, 5 => h.SF, 6 => h.SG, _ => h.SH };
    void Flip(int i, int v) { var h = R.Hardware; switch (i) { case 0: h.SA = v; break; case 1: h.SB = v; break; case 2: h.SC = v; break; case 3: h.SD = v; break; case 4: h.SE = v; break; case 5: h.SF = v; break; case 6: h.SG = v; break; default: h.SH = v; break; } R.Hardware = h; }

    Control Side(bool l)
    {
        var v = V(6); v.CustomMinimumSize = new Vector2(180, 0); var row = H(0); row.Alignment = BoxContainer.AlignmentMode.Center; v.AddChild(row);
        foreach (int i in l ? new[] { 4, 5, 0, 1 } : new[] { 2, 3, 6, 7 }) { int k = i; var s = new EdgeSwitch(EdgeNames.SwitchIds[k], !EdgeNames.TwoPosition(k), () => Get(R.Hardware, k), x => Flip(k, x)); row.AddChild(s); hw.Add(s.Sync); }
        v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        (Fn x, Fn y) F() { var (lx, ly, rx, ry) = Gimbal.Layout(g.Settings.StickMode); return l ? (lx, ly) : (rx, ry); }
        var st = new EdgeStick(() => { var h = R.Hardware; var (x, y) = F(); return new((float)Stick(h, x), (float)Stick(h, y)); }, p => { var (x, y) = F(); SetStick(x, p.X); SetStick(y, p.Y); }, () => { var (x, y) = F(); return new(TrimAt(TrimIndex(x)), TrimAt(TrimIndex(y))); }, (horizontal, d) => { var (x, y) = F(); BumpTrim(TrimIndex(horizontal ? x : y), d); });
        st.SizeFlagsHorizontal = SizeFlags.ShrinkCenter; v.AddChild(st); hw.Add(st.Sync); if (l) left = st; else right = st;
        v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore }); var low = H(8); low.Alignment = BoxContainer.AlignmentMode.Center; v.AddChild(low);
        var pot = new EdgePot(l ? "S1" : "S2", () => l ? R.Hardware.S1 : R.Hardware.S2, x => { var h = R.Hardware; if (l) h.S1 = x; else h.S2 = x; R.Hardware = h; }); hw.Add(pot.Sync);
        var ks = V(6); ks.Alignment = BoxContainer.AlignmentMode.Center; ks.AddChild(Hard(l ? "Model" : "Page ‹", l ? () => Go(Page.Models) : () => Turn(-1))); ks.AddChild(Hard(l ? "RTN" : "Page ›", l ? Back : () => Turn(1))); if (l) { low.AddChild(pot); low.AddChild(ks); } else { low.AddChild(ks); low.AddChild(pot); } return v;
    }
    static Button Hard(string t, Action a)
    {   // rubber keys on the case
        var b = new Button { Text = t, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(88, 34), MouseDefaultCursorShape = CursorShape.PointingHand }; b.AddThemeStyleboxOverride("normal", Lcd.Box(Case.Rubber, 10, 8, 2)); b.AddThemeStyleboxOverride("hover", Lcd.Box(Case.Rubber.Lightened(0.12f), 10, 8, 2)); b.AddThemeStyleboxOverride("pressed", Lcd.Box(Case.Edge, 10, 8, 2)); foreach (var c in new[] { "font_color", "font_hover_color", "font_pressed_color" }) b.AddThemeColorOverride(c, Case.Print); b.AddThemeFontSizeOverride("font_size", 18); b.Pressed += a; return b;
    }

    int TrimMax => M.ExtendedTrims ? 512 : 128;
    float TrimAt(int t) => Math.Clamp(R.GetTrim(t) / (float)TrimMax, -1, 1);
    void BumpTrim(int t, int d) { R.SetTrim(t, R.GetTrim(t) + d * 4); saveIn = 0.2f; fresh = true; }

    // ---- the screen
    Control Screen()
    {
        var glass = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; glass.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Glass, 6, 5, 5, 5, Case.Edge)); var v = V(0); glass.AddChild(v);
        var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 0, 14, 4)); v.AddChild(bar); var bh = H(12); bar.AddChild(bh); title = Lcd.Text("", 23, true, Lcd.GlassLit); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; title.ClipText = true; info = Lcd.Text("", 18, false, Lcd.GlassLit); bh.AddChild(title); bh.AddChild(info);
        var h = H(0); h.SizeFlagsVertical = SizeFlags.ExpandFill; v.AddChild(h); var lm = Margin(6, 8, 6, 6); h.AddChild(lm); var lv = V(1); lv.CustomMinimumSize = new Vector2(148, 0); lm.AddChild(lv);
        for (int i = 0; i < Titles.Length; i++) { int k = i; var b = new LcdButton(Titles[i], () => { Go((Page)k); FocusLine(0); }, false, 19) { ClipText = true, CustomMinimumSize = new Vector2(0, 30) }; b.FocusEntered += () => { if (page != (Page)k || stack.Count > 0) Go((Page)k); }; tabs[i] = b; lv.AddChild(b); }
        h.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(2, 0) }); stage = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }; h.AddChild(stage);
        var pm = Margin(10, 8, 8, 4); pm.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); stage.AddChild(pm); var pv = V(6); pm.AddChild(pv); scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; pv.AddChild(scroll);
        var sb = scroll.GetVScrollBar(); sb.AddThemeStyleboxOverride("scroll", Lcd.Box(Lcd.Glass)); foreach (var s in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) sb.AddThemeStyleboxOverride(s, Lcd.Box(Lcd.Faded, 2, 3, 3));
        pane = V(0); pane.SizeFlagsHorizontal = SizeFlags.ExpandFill; pane.SizeFlagsVertical = SizeFlags.ExpandFill; scroll.AddChild(pane); foot = Lcd.Text("", 17, false, Lcd.Faded, true); pv.AddChild(foot); keys = H(6); pv.AddChild(keys); return glass;
    }

    void Go(Page p) { CloseOverlay(false); page = p; message = ""; stack.Clear(); build = p switch { Page.Models => ModelsPage, Page.Setup => SetupPage, Page.Heli => HeliPage, Page.Modes => ModesPage, Page.Inputs => InputsPage, Page.Mixes => MixesPage, Page.Outputs => OutputsPage, Page.Curves => CurvesPage, Page.GVars => GVarsPage, Page.Logical => LogicalPage, Page.Functions => FunctionsPage, _ => MonitorPage }; scroll.ScrollVertical = 0; Rebuild(false); }
    void Turn(int d) { Go((Page)(((int)page + d + Titles.Length) % Titles.Length)); FocusLine(0); }
    /// <summary>Opens a page above this one; RTN comes back to the same line.</summary>
    void Open(Action b) { stack.Push((build, FocusIndex(), scroll.ScrollVertical)); build = b; scroll.ScrollVertical = 0; Rebuild(false); FocusLine(0); }
    void Back()
    {
        if (overlay != null) { CloseOverlay(true); return; }
        if (stack.Count > 0) { var (b, line, y) = stack.Pop(); build = b; Rebuild(false); FocusLine(line); scroll.SetDeferred("scroll_vertical", y); return; }
        if (InPane()) tabs[(int)page].GrabFocus(); else Close();
    }
    void Close() { Flush(); close(); }
    bool InPane() { var f = GetViewport().GuiGetFocusOwner(); return f != null && pane.IsAncestorOf(f); }
    List<Control> Lines() { var l = new List<Control>(); void Walk(Node n) { foreach (var c in n.GetChildren()) { if (c is Control { FocusMode: FocusModeEnum.All } k && !c.IsQueuedForDeletion() && k.Visible) l.Add(k); Walk(c); } } Walk(pane); return l; }
    int FocusIndex() { var f = GetViewport()?.GuiGetFocusOwner(); return f == null ? -1 : Lines().IndexOf(f); }
    void FocusLine(int i) { var l = Lines(); if (l.Count > 0) l[Math.Clamp(i, 0, l.Count - 1)].GrabFocus(); }

    /// <summary>Builds the open page again, keeping the cursor where it was.</summary>
    void Rebuild(bool keep = true)
    {
        int at = keep ? FocusIndex() : -1; foreach (var c in pane.GetChildren()) { pane.RemoveChild(c); c.QueueFree(); } foreach (var c in keys.GetChildren()) { keys.RemoveChild(c); c.QueueFree(); }
        live.Clear(); hot.Clear(); variable = null; foot.Text = ""; title.Text = Titles[(int)page]; for (int i = 0; i < tabs.Length; i++) tabs[i].Mark = i == (int)page; build(); if (message != "") foot.Text = message; foot.Visible = foot.Text != ""; if (at >= 0) FocusLine(at); fresh = true;
    }
    /// <summary>After every edit: into the running radio at once, to disk a moment later.</summary>
    void Touch() { R.Apply(); saveIn = 0.2f; fresh = true; }
    void Flush() { if (saveIn < 0) return; saveIn = -1; KeepCurrent(); g.EdgeChanged(); }

    public void Sync(float dt)
    {
        if (saveIn >= 0 && saveIn - dt < 0) Flush(); else if (saveIn >= 0) saveIn -= dt;
        foreach (var a in hw) a(); if ((tick += dt) < 0.066f && !fresh) return; tick = 0; fresh = false; foreach (var a in live) a();
        bool real = g.Radio.Joy != null; left.Draggable = right.Draggable = !real; var (lx, ly, rx, ry) = Gimbal.Layout(g.Settings.StickMode); left.Ratchet = ly == Fn.Collective; right.Ratchet = ry == Fn.Collective;
        void Cap(EdgeStick s, Fn y, Fn x) { string c = $"{EdgeNames.Sticks[TrimIndex(y)]} / {EdgeNames.Sticks[TrimIndex(x)]}"; if (c != s.Caption) { s.Caption = c; s.QueueRedraw(); } } Cap(left, ly, lx); Cap(right, ry, rx);
        int fm = R.FlightMode; string fn = M.FlightModes[fm].Name; Lcd.Set(info, $"{(R.Enabled ? "" : "Not in use   ")}{M.Name}   FM{fm}{(fn == "" ? "" : " " + fn)}{(M.Timers[0].Mode == TimerMode.Off ? "" : "   " + Clock(R.TimerValue(0)))}"); Who(); Detect();
    }
    void Who()
    {
        bool radio = RealRadio; own.Mark = !R.Enabled; sim.Mark = R.Enabled;
        Lcd.Set(why, R.Enabled ? "The sim takes your bare sticks and switches and mixes them with the model below." : "The helicopter follows your radio or keyboard directly, and the model below is not used.");
        string w = R.Enabled && radio ? "Your radio mixes too, and mixing twice flies wrongly. Load a plain model on your radio." : ""; Lcd.Set(warn, w); warn.Visible = w != "";
    }
    bool RealRadio => g.Radio.Joy is { } j && (j is EvdevJoy or GodotJoy { IsRadio: true } || GodotJoy.LooksLikeRadio(j.Name));
    void Choose(bool on) { if (R.Enabled == on) return; R.Enabled = on; Touch(); }
    static string Clock(double s) => $"{(s < 0 ? "-" : "")}{(int)Math.Abs(s) / 60:00}:{(int)Math.Abs(s) % 60:00}";

    public override void _Input(InputEvent e)
    {   // ahead of the menu behind us and of the game's own keys
        if (!IsVisibleInTree() || e is not InputEventKey { Pressed: true } k) return; bool text = GetViewport().GuiGetFocusOwner() is LineEdit; if (dialog != null && IsInstanceValid(dialog) && dialog.Visible) return;
        var view = GetViewport(); void Took() => view.SetInputAsHandled(); // Back can take this screen out of the tree
        if (k.Keycode == Key.Escape) { Back(); Took(); return; } if (text || overlay != null) return;
        if (k.Keycode == Key.Pageup) { Turn(-1); Took(); return; } if (k.Keycode == Key.Pagedown) { Turn(1); Took(); return; }
        if (k.Keycode == Key.V && variable != null) { variable(); Took(); return; }
        if (InPane() || page == Page.Monitor) foreach (var (key, alt, act) in hot) if (k.Keycode == key && k.AltPressed == alt && !k.CtrlPressed) { act(); Took(); return; }
        if (GetViewport().GuiGetFocusOwner() is { } o && Array.IndexOf(tabs, o) >= 0 && k.Keycode == Key.Right) { FocusLine(0); Took(); }
        else if (GetViewport().GuiGetFocusOwner() == null && k.Keycode is Key.Up or Key.Down or Key.Left or Key.Right or Key.Tab) { if (GetViewport().GuiGetFocusOwner() == null) { FocusLine(0); Took(); } }
    }

    // ---- soft keys along the bottom of the screen
    void SoftKey(string label, Key key, Action act, bool alt = false) { string n = key switch { Key.Delete => "Del", Key.Up => "Alt ↑", Key.Down => "Alt ↓", Key.Enter => "Enter", _ => key.ToString() }; var b = Soft($"{label}  [{n}]", act, 17); keys.AddChild(b); if (key != Key.Enter) hot.Add((key, alt, act)); }

    // ---- form lines
    static readonly float[] FormTabs = { 0, 250 };
    EdgeLine Add(EdgeLine l, Container? to = null) { (to ?? pane).AddChild(l); live.Add(l.Sync); if (l.OnFocus == null) l.OnFocus = () => variable = null; return l; }
    void Heading(string s) => pane.AddChild(new MarginContainer { }.With(m => { m.AddThemeConstantOverride("margin_left", 8); m.AddThemeConstantOverride("margin_top", pane.GetChildCount() == 0 ? 0 : 8); m.AddChild(Lcd.Text(s, 20, true)); }));
    void Note(string s) { var l = Lcd.Text(s, 18, false, Lcd.Faded, true); var m = Margin(8, 2, 8, 4); m.AddChild(l); pane.AddChild(m); }
    EdgeLine Field(string label, Func<string> val, Action<int>? step, Action? enter = null, Action<string>? typed = null) => Add(new EdgeLine(FormTabs) { Bold = 1, Read = () => new[] { label, val() }, Step = step == null ? null : d => { step(d); Touch(); }, Enter = enter, Typed = typed == null ? null : t => { typed(t); Touch(); } });
    static bool Parse(string t, out double v) => double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    EdgeLine Number(string label, Func<int> get, Action<int> set, int lo, int hi, string unit = "", double scale = 1, int stepBy = 1)
        => Field(label, () => (scale == 1 ? get().ToString() : (get() * scale).ToString("0.0#", CultureInfo.InvariantCulture)) + unit, d => set(Math.Clamp(get() + d * stepBy, lo, hi)), null, t => { if (Parse(t, out double v)) set((int)Math.Clamp(Math.Round(v / scale), lo, hi)); });
    /// <summary>A number that may instead come from a global variable, as almost everywhere in EdgeTX. V swaps.</summary>
    EdgeLine Value(string label, Func<Num> get, Action<Num> set, int lo, int hi, string unit = "%")
    {
        var l = Field(label, () => get() is { IsSource: true } n ? Lab(n.Source!) : get().Value + unit, d => { var n = get(); if (n.IsSource) { int i = GvIndex(n.Source!), k = i + d; if (k == 0) k = d > 0 ? 1 : -1; k = Math.Clamp(k, -9, 9); set(new Num((k < 0 ? "!" : "") + "GV" + Math.Abs(k))); } else set(Math.Clamp(n.Value + d, lo, hi)); }, null, t => { if (Parse(t, out double v)) set((int)Math.Clamp(Math.Round(v), lo, hi)); });
        l.OnFocus = () => variable = () => { set(get().IsSource ? new Num((int)Math.Clamp(Math.Round(Val(get())), lo, hi)) : new Num("GV1")); Touch(); }; return l;
    }
    static int GvIndex(string s) { bool n = s[0] == '!'; return int.TryParse(s.TrimStart('!')[2..], out int i) ? n ? -i : i : 1; }
    EdgeLine Toggle(string label, Func<bool> get, Action<bool> set) => Field(label, () => get() ? "On" : "Off", _ => set(!get()));
    EdgeLine Choice<T>(string label, Func<T> get, Action<T> set, T[] all, Func<T, string> name, bool rebuild = false) => Field(label, () => name(get()), d => { int i = Array.IndexOf(all, get()); set(all[((i + d) % all.Length + all.Length) % all.Length]); if (rebuild) CallDeferred(MethodName.RebuildKeep); });
    void RebuildKeep() => Rebuild();
    EdgeLine Named(string label, Func<string> get, Action<string> set, int max) => Field(label, () => get() == "" ? "---" : get(), null, () => Ask(label, get(), max, t => { set(t); Touch(); Rebuild(); }));
    EdgeLine Source(string label, Func<string> get, Action<string> set, Func<string, bool>? only = null) => Field(label, () => Lab(get()), d => set(Cycle(EdgeNames.Sources(M).Where(s => only == null || only(s)).ToList(), get(), d)), () => Pick(label, EdgeNames.Sources(M).Where(s => only == null || only(s)).ToList(), get(), s => { set(s); Touch(); }, true));
    EdgeLine Switch(string label, Func<string> get, Action<string> set) => Field(label, () => Lab(get()), d => set(Cycle(EdgeNames.Switches(M), get(), d)), () => Pick(label, EdgeNames.Switches(M), get(), s => { set(s); Touch(); }, false));
    static string Cycle(List<string> l, string now, int d) { bool not = now.StartsWith('!'); int i = l.IndexOf(not ? now[1..] : now); string s = l[Math.Clamp(i + d, 0, l.Count - 1)]; return not && s != "" ? "!" + s : s; }
    EdgeLine ModesOff(Func<int> get, Action<int> set) => Field("Flight modes", () => MaskText(get()), null, () => Mask(get, set));
    static string MaskText(int off) => off == 0 ? "All" : (off & 0x1ff) == 0x1ff ? "None" : string.Join(" ", Enumerable.Range(0, 9).Where(i => (off >> i & 1) == 0));
    /// <summary>Inputs carry their number, so an input called "Ail" cannot be taken for the stick.</summary>
    string Lab(string s) { string n = s.TrimStart('!'), l = EdgeNames.Label(s, M); return n.Length > 1 && n[0] == 'I' && char.IsDigit(n[1]) && !l.EndsWith(n) ? (s[0] == '!' ? "!" : "") + n + ":" + l.TrimStart('!') : l; }
    void CurveFields(Func<CurveRef> get, Action<CurveRef> set)
    {
        Choice("Curve type", () => get().Type, t => set(new CurveRef(t, t == CurveRefType.Custom ? 1 : 0)), Enum.GetValues<CurveRefType>(), t => t switch { CurveRefType.Diff => "Diff", CurveRefType.Expo => "Expo", CurveRefType.Function => "Function", _ => "Curve" }, true);
        var type = get().Type; if (type is CurveRefType.Diff or CurveRefType.Expo) Value(type.ToString(), () => get().Value, v => set(new CurveRef(type, v)), -100, 100);
        else if (type == CurveRefType.Function) Field("Function", () => EdgeNames.CurveFunctions[Math.Clamp(get().Value.Value, 0, 6)], d => set(new CurveRef(type, (get().Value.Value + d + 7) % 7)));
        else Field("Which curve", () => CurveName(get().Value.Value), d => set(new CurveRef(type, Math.Clamp(get().Value.Value + d, -32, 32))), () => { int c = Math.Abs(get().Value.Value); if (c > 0) Open(() => CurvePage(c - 1)); });
    }
    string CurveName(int c) => c == 0 ? "---" : (c < 0 ? "!" : "") + $"CV{Math.Abs(c)}" + (M.Curves[Math.Abs(c) - 1].Name is { Length: > 0 } n ? $":{n}" : "");
    string RefText(CurveRef c) => c.None ? "" : c.Type switch { CurveRefType.Diff => "D " + Short(c.Value), CurveRefType.Expo => "E " + Short(c.Value), CurveRefType.Function => EdgeNames.CurveFunctions[Math.Clamp(c.Value.Value, 0, 6)], _ => CurveName(c.Value.Value) };
    string Short(Num n) => n.IsSource ? Lab(n.Source!) : n.Value + "%";

    /// <summary>Variables are plain numbers, every other source is a fraction.</summary>
    double Val(Num n) => !n.IsSource ? n.Value : R.SourceValue(n.Source!) * (n.Source!.TrimStart('!').StartsWith("GV") ? 1 : 100);
    /// <summary>What a curve setting does to an input, both in percent.</summary>
    double Preview(CurveRef c, double x)
    {
        double k = Val(c.Value); switch (c.Type)
        {
            case CurveRefType.Diff: return k > 0 && x < 0 ? x * (100 - k) / 100 : k < 0 && x > 0 ? x * (100 + k) / 100 : x;
            case CurveRefType.Expo: { double u = Math.Abs(x) / 100, e = Math.Abs(k) / 100, y = k >= 0 ? e * u * u * u + (1 - e) * u : 1 - (e * Math.Pow(1 - u, 3) + (1 - e) * (1 - u)); return Math.Sign(x) * y * 100; }
            case CurveRefType.Function: return (int)k switch { 1 => Math.Max(0, x), 2 => Math.Min(0, x), 3 => Math.Abs(x), 4 => x > 0 ? 100 : 0, 5 => x < 0 ? -100 : 0, 6 => x == 0 ? 0 : Math.Sign(x) * 100, _ => x };
            default: { int i = (int)k; return i == 0 ? x : CurveAt(M.Curves[Math.Abs(i) - 1], i < 0 ? -x : x); }
        }
    }

    // ---- things that cover the page
    void Cover(string head, Control content, Action? onBack = null)
    {
        CloseOverlay(false); before = GetViewport().GuiGetFocusOwner(); overlayBack = onBack; var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.GlassLit, 0, 14, 10, 3)); p.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); p.OffsetLeft = p.OffsetTop = 4; p.OffsetRight = p.OffsetBottom = -4;
        var v = V(8); p.AddChild(v); v.AddChild(Lcd.Text(head, 24, true)); content.SizeFlagsVertical = SizeFlags.ExpandFill; v.AddChild(content); overlay = p; stage.AddChild(p);
    }
    void CloseOverlay(bool refocus) { if (overlay == null) return; detect = null; stage.RemoveChild(overlay); overlay.QueueFree(); overlay = null; if (refocus && before != null && IsInstanceValid(before) && before.IsInsideTree()) before.GrabFocus(); overlayBack?.Invoke(); overlayBack = null; }
    void Ask(string head, string now, int max, Action<string> done)
    {
        var v = V(12); var e = new LineEdit { Text = now, MaxLength = max, SelectAllOnFocus = true, CustomMinimumSize = new Vector2(0, 42) }; e.AddThemeStyleboxOverride("normal", Lcd.Box(Lcd.White, 2, 10, 4, 2)); e.AddThemeStyleboxOverride("focus", Lcd.Box(Colors.Transparent, 2, 10, 4, 3)); foreach (var c in new[] { "font_color", "caret_color" }) e.AddThemeColorOverride(c, Lcd.Ink); e.AddThemeColorOverride("selection_color", Lcd.Ghost); e.AddThemeColorOverride("font_selected_color", Lcd.Ink); e.AddThemeFontSizeOverride("font_size", 24);
        void Ok() { string t = e.Text.Trim(); CloseOverlay(true); done(t); } e.TextSubmitted += _ => Ok(); v.AddChild(e); v.AddChild(Lcd.Text($"Up to {max} characters", 18, false, Lcd.Faded)); var h = H(8); h.AddChild(Soft("Save name", Ok)); h.AddChild(Soft("Cancel", () => CloseOverlay(true))); v.AddChild(h); Cover(head, v); e.GrabFocus();
    }
    void Confirm(string head, string body, string yes, Action act) { var v = V(12); v.AddChild(Lcd.Text(body, 21, false, null, true)); var h = H(10); var no = new LcdButton("Cancel", () => CloseOverlay(true), true, 21); h.AddChild(new LcdButton(yes, () => { CloseOverlay(true); act(); }, true, 21)); h.AddChild(no); v.AddChild(h); Cover(head, v); no.GrabFocus(); }
    void Mask(Func<int> get, Action<int> set)
    {
        var v = V(2); EdgeLine? first = null; for (int i = 0; i < 9; i++) { int k = i; var l = new EdgeLine(FormTabs) { Bold = 1, Read = () => new[] { $"FM{k}  {M.FlightModes[k].Name}", (get() >> k & 1) == 0 ? "On" : "Off" } }; l.Step = _ => { set(get() ^ 1 << k); Touch(); }; v.AddChild(l); first ??= l; }
        Cover("Active in these flight modes", v); first!.GrabFocus();
    }
    Action? detect; RadioHardware rest;
    void Detect() => detect?.Invoke();
    /// <summary>Pick list. As on the radio, moving a control picks it.</summary>
    void Pick(string head, List<string> all, string now, Action<string> done, bool sources)
    {
        var v = V(6); bool not = now.StartsWith('!'); string bare = not ? now[1..] : now; rest = R.Hardware; var tip = H(12); tip.AddChild(Lcd.Text(sources ? "Choose one, or move the stick, pot or switch you want." : "Choose one, or flip the switch you want.", 19, false, Lcd.Faded)); LcdButton inv = null!; inv = Soft(not ? "Inverted: yes" : "Inverted: no", () => { not = !not; inv.Text = not ? "Inverted: yes" : "Inverted: no"; }, 18); tip.AddChild(inv); v.AddChild(tip);
        void Take(string s) { string r = s == "" || !not ? s : "!" + s; CloseOverlay(true); done(r); Rebuild(); }
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; v.AddChild(sc); var col = V(4); col.SizeFlagsHorizontal = SizeFlags.ExpandFill; sc.AddChild(col); LcdButton? cur = null;
        foreach (var grp in all.GroupBy(Group))
        {
            var row = H(8); col.AddChild(row); var n = Lcd.Text(grp.Key, 18, false, Lcd.Faded); n.CustomMinimumSize = new Vector2(96, 0); n.SizeFlagsVertical = SizeFlags.ShrinkBegin; row.AddChild(n); var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; flow.AddThemeConstantOverride("h_separation", 2); flow.AddThemeConstantOverride("v_separation", 0); row.AddChild(flow);
            foreach (var s in grp) { var b = new LcdButton(Lab(s), () => Take(s), false, 19) { Mark = s == bare }; b.CustomMinimumSize = new Vector2(62, 30); if (s == bare) cur = b; cur ??= b; flow.AddChild(b); }
        }
        Cover(head, v); cur?.GrabFocus();
        detect = () =>
        {
            var h = R.Hardware; string hit = ""; if (sources) { if (Math.Abs(h.Rud - rest.Rud) > .5) hit = "Rud"; else if (Math.Abs(h.Ele - rest.Ele) > .5) hit = "Ele"; else if (Math.Abs(h.Thr - rest.Thr) > .5) hit = "Thr"; else if (Math.Abs(h.Ail - rest.Ail) > .5) hit = "Ail"; else if (Math.Abs(h.S1 - rest.S1) > .4) hit = "S1"; else if (Math.Abs(h.S2 - rest.S2) > .4) hit = "S2"; }
            for (int i = 0; i < 8 && hit == ""; i++) if (Get(h, i) != Get(rest, i)) hit = sources ? EdgeNames.SwitchIds[i] : EdgeNames.SwitchIds[i] + (Get(h, i) + 1); if (hit != "" && all.Contains(hit)) Take(hit);
        };
    }
    static string Group(string s) => s == "" ? "None" : EdgeNames.Sticks.Contains(s) || EdgeNames.Pots.Contains(s) ? "Sticks, pots" : s[0] == 'S' ? "Switches" : s.StartsWith("Trim") ? "Trims" : s.StartsWith("CH") ? "Channels" : s.StartsWith("GV") ? "Variables" : s.StartsWith("FM") ? "Flight modes" : s.StartsWith("Tmr") ? "Timers" : s[0] == 'I' ? "Inputs" : s[0] == 'L' ? "Logical" : EdgeNames.Telemetry.Contains(s) ? "Telemetry" : "Other";
}

static class Fluent { public static T With<T>(this T t, Action<T> a) { a(t); return t; } }
