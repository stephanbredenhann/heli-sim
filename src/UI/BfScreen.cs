using System; using System.Collections.Generic; using System.Linq; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>The drone's flight controller, page by page as its configurator lays it out. Every value works in the air at once.
/// Beside the settings: the rate curves, and what the PIDs make of a full-stick roll.</summary>
public partial class BfScreen : Control
{
    IGame g = null!; Action close = null!; BfSetup S => g.DroneParts!.Bf; VBoxContainer side = null!, list = null!, info = null!; Label head = null!, hint = null!, sub = null!; ScrollContainer scroll = null!; Graph graph = null!; Label graphHead = null!, graphNote = null!; VBoxContainer help = null!;
    readonly List<LcdButton> tabs = new(); readonly List<(string id, ValueRow row, ColorRect mark)> rows = new(); int page; float applyIn = -1; string focused = "", drone = ""; static BfPage[] Pages => BfSetup.Pages; int Reset => Pages.Length;

    public void Init(IGame game, Action onClose)
    {
        g = game; close = onClose; drone = g.Drone!.C.Id; Theme = Lcd.Theme; SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop;
        var frame = new PanelContainer(); frame.AddThemeStyleboxOverride("panel", Lcd.Pane()); AddChild(frame); frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 36); var v = Box(frame, 0);
        var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Lcd.Box(Lcd.Ink, 0, 18, 6)); v.AddChild(bar); var bh = new HBoxContainer(); bar.AddChild(bh); var title = Lcd.Text("Drone flight controller", 28, true, Lcd.GlassLit); title.SizeFlagsHorizontal = SizeFlags.ExpandFill; bh.AddChild(title); sub = Lcd.Text($"{g.Drone.C.Name}   Betaflight layout", 20, false, Lcd.GlassLit); bh.AddChild(sub);
        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; body.AddThemeConstantOverride("separation", 0); v.AddChild(body); side = Box(Pad(body, 14, 12, 236), 2); Rule(body); var mid = Box(Pad(body, 18, 12, 0), 4); ((Control)mid.GetParent()).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head = Lcd.Text("", 30, true); mid.AddChild(head); scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; mid.AddChild(scroll); Bar(scroll); list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; list.AddThemeConstantOverride("separation", 2); scroll.AddChild(list);
        Rule(body); info = Box(Pad(body, 18, 16, 372), 8); help = Box(info, 6); help.SizeFlagsVertical = SizeFlags.ExpandFill; graphHead = Lcd.Text("", 21, true); info.AddChild(graphHead); graph = new Graph(); info.AddChild(graph); graphNote = Lcd.Text("", 18, false, Lcd.Faded, true); info.AddChild(graphNote);
        v.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(0, 2) }); hint = Lcd.Text("Left and right to change, with Shift ten times faster, Delete for the starting value, Esc to go back", 18, false, Lcd.Faded); Pad(v, 26, 5, 0).AddChild(hint);
        for (int i = 0; i <= Pages.Length; i++) { int k = i; var b = new LcdButton(i < Pages.Length ? Pages[i].Title : "Copy or reset", Into, false, 21); tabs.Add(b); side.AddChild(b); b.FocusEntered += () => Open(k); } side.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill }); side.AddChild(new LcdButton("Close", Leave, true)); tabs[0].GrabFocus(); Open(0);
    }
    static VBoxContainer Box(Node parent, int gap) { var b = new VBoxContainer(); b.AddThemeConstantOverride("separation", gap); parent.AddChild(b); return b; }
    static MarginContainer Pad(Node parent, int x, int y, float width) { var m = new MarginContainer { CustomMinimumSize = new Vector2(width, 0) }; foreach (var (e, n) in new[] { ("left", x), ("right", x), ("top", y), ("bottom", y) }) m.AddThemeConstantOverride("margin_" + e, n); parent.AddChild(m); return m; }
    static void Rule(Node p) => p.AddChild(new ColorRect { Color = Lcd.Ink, CustomMinimumSize = new Vector2(2, 0) });
    public static void Bar(ScrollContainer s) { var sb = s.GetVScrollBar(); sb.AddThemeStyleboxOverride("scroll", Lcd.Box(Lcd.Ghost, 0, 4)); foreach (var n in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) sb.AddThemeStyleboxOverride(n, Lcd.Box(Lcd.Ink, 0, 4)); }
    static void Clear(Node n) { foreach (var c in n.GetChildren()) { n.RemoveChild(c); c.QueueFree(); } }

    public void Sync(float dt) { if (g.Drone == null || g.Drone.C.Id != drone) { close(); return; } if (applyIn >= 0 && (applyIn -= dt) < 0) { g.DroneTuned(); Plot(); } }
    bool InList() { var f = GetViewport().GuiGetFocusOwner(); return f != null && list.IsAncestorOf(f); }
    void Into() { if (list.FindChildren("*", "Control", true, false).OfType<Control>().FirstOrDefault(c => c.FocusMode == FocusModeEnum.All && c.IsVisibleInTree()) is { } c) c.GrabFocus(); }
    void Leave() { if (applyIn >= 0) g.DroneTuned(); applyIn = -1; close(); }
    public override void _Input(InputEvent e)
    {
        if (g == null || !IsVisibleInTree() || !e.IsPressed()) return; var view = GetViewport(); /* leaving takes this screen out of the tree */ if (e.IsActionPressed("ui_cancel")) { if (InList()) tabs[page].GrabFocus(); else Leave(); } else if (e.IsActionPressed("ui_right") && !InList()) Into(); else return; view.SetInputAsHandled();
    }
    void Open(int p)
    {
        page = p; Clear(list); rows.Clear(); focused = ""; scroll.ScrollVertical = 0; for (int i = 0; i < tabs.Count; i++) tabs[i].Mark = i == p; if (p == Reset) { ResetPage(); Plot(); return; }
        var pg = Pages[p]; head.Text = pg.Title; foreach (var q in pg.Params) Row(q); About(pg); Marks(); Plot();
    }
    void Row(BfParam p)
    {
        var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", 4); list.AddChild(h); var mark = new ColorRect { CustomMinimumSize = new Vector2(5, 0), MouseFilter = MouseFilterEnum.Ignore }; h.AddChild(mark);
        void Put(double v) { S.Set(p.Id, v); applyIn = 0.12f; if (p.Id is "pid_profile" or "rate_profile") foreach (var x in rows) x.row.Refresh(); Marks(); Help(p); }
        var r = new FblScreen.FblRow(p.Label, () => p.Show(S.Get(p.Id)), n => { double v = S.Get(p.Id); Put(p.Options != null ? ((int)v + Math.Sign(n) + p.Options.Length) % p.Options.Length : v + n * p.Step); }, () => Put(p.Default), p.Options == null) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        r.FocusEntered += () => Help(p); r.MouseEntered += () => Help(p); h.AddChild(r); rows.Add((p.Id, r, mark));
    }
    void Marks() { foreach (var (id, _, m) in rows) m.Color = Math.Abs(S.Get(id) - BfSetup.All[id].Default) > 1e-9 ? Lcd.Ink : Colors.Transparent; }
    void Say(string s, int size = 21, bool bold = false, Color? c = null) => help.AddChild(Lcd.Text(s, size, bold, c, true));
    void About(BfPage p) { Clear(help); Say(p.Title, 25, true); Say(p.About); }
    void Help(BfParam p)
    {
        focused = p.Id; Clear(help); Say(p.Label, 25, true); if (p.Help != "") Say(p.Help); double v = S.Get(p.Id); Say(Math.Abs(v - p.Default) > 1e-9 ? $"Changed. Starts at {p.Show(p.Default)}." : "This is the starting value.", 19, false, Lcd.Faded); if (p.Options == null) Say($"Range {p.Show(p.Min)} to {p.Show(p.Max)}.{(p.Profile == 0 ? "" : $" Part of {(p.Profile == 1 ? "PID" : "rate")} profile {(int)S.Get(p.Profile == 1 ? "pid_profile" : "rate_profile") + 1}.")}", 19, false, Lcd.Faded);
    }
    void ResetPage()
    {
        head.Text = "Copy or reset"; Clear(help); Say("Copy or reset", 25, true); Say("Three PID profiles and three rate profiles let you compare set-ups in the air."); int a = (int)S.Get("pid_profile"), r = (int)S.Get("rate_profile");
        void Copy(int kind, string sel, int from, int to) { var keep = BfSetup.All.Values.Where(p => p.Profile == kind).ToDictionary(p => p.Id, p => S.Get(p.Id)); S.Set(sel, to); foreach (var (id, v) in keep) S.Set(id, v); S.Set(sel, from); }
        for (int i = 0; i < 3; i++) if (i != a) { int k = i; list.AddChild(new LcdButton($"Copy PID profile {a + 1} to {k + 1}", () => { Copy(1, "pid_profile", a, k); Done($"Copied to PID profile {k + 1}."); })); }
        for (int i = 0; i < 3; i++) if (i != r) { int k = i; list.AddChild(new LcdButton($"Copy rate profile {r + 1} to {k + 1}", () => { Copy(2, "rate_profile", r, k); Done($"Copied to rate profile {k + 1}."); })); }
        list.AddChild(Lcd.Gap(10)); bool sure = false; LcdButton b = null!; b = new LcdButton("Put everything back to the starting values", () => { if (!sure) { sure = true; b.Text = "Press again to reset this drone's settings"; return; } S.Values.Clear(); Done("Back to the starting values."); }, true); list.AddChild(b);
    }
    void Done(string s) { g.DroneTuned(); Clear(help); Say("Done", 25, true); Say(s); Plot(); }

    // ---- pictures of the settings
    void Plot()
    {
        bool rates = page < Pages.Length && Pages[page].Title == "Rates", loop = page < Pages.Length && Pages[page].Title is "PID" or "PID extras" or "Filters" or "Motors"; if (page >= Pages.Length) loop = rates = false; graph.Visible = graphHead.Visible = graphNote.Visible = rates || loop; if (!graph.Visible) return; var t = S.Compile();
        if (rates) { graphHead.Text = "Turn rate against stick"; var c = new float[3][]; for (int a = 0; a < 3; a++) { c[a] = new float[61]; int ax = a == 0 ? 2 : a == 1 ? 0 : 1; for (int i = 0; i <= 60; i++) c[a][i] = (float)(t.Rate(ax, i / 60.0) / M.Deg); } float top = Math.Max(400, MathF.Ceiling(c.Max(x => x.Max()) / 200) * 200); graph.Show(c, 0, top, new[] { "Roll", "Pitch", "Yaw" }, $"{top:0} deg/s", "centre", "full stick"); graphNote.Text = $"Full stick: roll {c[0][60]:0}, pitch {c[1][60]:0}, yaw {c[2][60]:0} deg/s."; return; }
        var q = new Quad(QuadConfig.Get(drone, g.DroneParts), new FlatWorld()); q.PlaceInAir(new V3(0, 40, 0), 0); int acro = 0; q.T.Modes[0] = FlightMode.Acro; q.Step(default); double hov = ((q.DutyFor(q.C.Weight / 4) - q.T.Idle) / (1 - q.T.Idle)) * 2 - 1; for (int i = 0; i < 150; i++) q.Step(new Controls { FlightMode = acro, Collective = hov });
        const int N = 100; var want = new float[N]; var got = new float[N]; float full = (float)(q.T.Rate(2, 1) / M.Deg), peak = 0, rise = -1, left = 0; for (int i = 0; i < N * 6; i++) { double s = i is > 60 and < 330 ? 1 : 0; q.Step(new Controls { FlightMode = acro, Collective = hov, Aileron = s }); float w = (float)(-q.W.Z / M.Deg); if (rise < 0 && w > full * 0.8f) rise = i - 60; peak = Math.Max(peak, w); if (i > 420) left = Math.Max(left, Math.Abs(w)); if (i % 6 == 0) { want[i / 6] = (float)s * full; got[i / 6] = w; } }
        graphHead.Text = "A full-stick roll, simulated"; float hi = MathF.Ceiling(Math.Max(full, peak) / 200) * 200; graph.Show(new[] { want, got }, -hi * 0.25f, hi, new[] { "Stick", "Drone" }, $"{hi:0} deg/s", "0", "0.6 s"); graphNote.Text = $"{(rise < 0 ? "Never reaches the rate you ask for" : $"80 % of the rate after {rise:0} ms")}, overshoot {Math.Max(0, (peak / full - 1) * 100):0} %, {left:0} deg/s left a tenth of a second after the stop.";
    }
    sealed partial class Graph : Control
    {
        float[][] c = Array.Empty<float[]>(); float lo, hi; string[] names = Array.Empty<string>(); string top = "", a = "", b = ""; static readonly Color[] Inks = { Lcd.Ink, new("c3211a"), new("2f6f9c") };
        public Graph() { CustomMinimumSize = new Vector2(330, 210); MouseFilter = MouseFilterEnum.Ignore; } public void Show(float[][] curves, float from, float to, string[] labels, string upper, string left, string right) { c = curves; lo = from; hi = to; names = labels; top = upper; a = left; b = right; QueueRedraw(); }
        public override void _Draw()
        {
            var r = new Rect2(0, 22, Size.X, Size.Y - 44); DrawRect(r, Lcd.GlassLit); for (int i = 1; i < 4; i++) { float x = r.Size.X * i / 4, y = r.Position.Y + r.Size.Y * i / 4; DrawLine(new(x, r.Position.Y), new(x, r.End.Y), Lcd.Ghost, 1); DrawLine(new(0, y), new(r.Size.X, y), Lcd.Ghost, 1); } if (lo < 0) { float z = r.End.Y + lo / (hi - lo) * r.Size.Y; DrawLine(new(0, z), new(r.Size.X, z), Lcd.Faded, 1); }
            for (int k = 0; k < c.Length; k++) { var p = new Vector2[c[k].Length]; for (int i = 0; i < p.Length; i++) p[i] = new(r.Size.X * i / (p.Length - 1), r.End.Y - Math.Clamp((c[k][i] - lo) / (hi - lo), 0, 1) * r.Size.Y); bool same = false; for (int j = 0; j < k; j++) same |= c[j].SequenceEqual(c[k]); if (!same) DrawPolyline(p, Inks[k % 3], 3, true); }
            DrawRect(r, Lcd.Ink, false, 2); DrawString(Lcd.Medium, new(0, 16), top, HorizontalAlignment.Left, -1, 17, Lcd.Faded); float xx = Size.X; for (int k = names.Length - 1; k >= 0; k--) { float w = Lcd.Semi.GetStringSize(names[k], HorizontalAlignment.Left, -1, 17).X; xx -= w + 12; DrawString(Lcd.Semi, new(xx + 12, 16), names[k], HorizontalAlignment.Left, -1, 17, Inks[k % 3]); }
            DrawString(Lcd.Medium, new(0, Size.Y - 5), a, HorizontalAlignment.Left, -1, 17, Lcd.Faded); DrawString(Lcd.Medium, new(0, Size.Y - 5), b, HorizontalAlignment.Right, Size.X, 17, Lcd.Faded);
        }
    }
}
