using System; using System.Globalization; using Godot;
namespace HeliSim;

/// <summary>Colours of the transmitter's case. The screen itself uses Lcd.</summary>
static class Case
{
    public static readonly Color Shell = new("2b3134"), Edge = new("171b1d"), Well = new("1d2224"), Print = new("c9d0cc"), Dim = new("8b9692"), Metal = new("aeb7b4"), Rubber = new("3b4346");
    public static readonly StyleBoxFlat Body = Lcd.Box(Shell, 34, 0, 0, 3, Edge), Cup = Lcd.Box(Well, 14, 0, 0, 2, Edge), CupHot = Lcd.Box(Well, 14, 0, 0, 2, Print);
    public static void Mid(CanvasItem c, Font f, Vector2 at, string s, int size, Color k) => c.DrawString(f, at - new Vector2(f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X / 2, 0), s, HorizontalAlignment.Left, -1, size, k);
}

/// <summary>A toggle switch. Up is away from the pilot. Click above or below the lever, use the wheel, or click it and press up or down.</summary>
public partial class EdgeSwitch : Control
{
    readonly string name; readonly bool three; readonly Func<int> get; readonly Action<int> set; int shown = 9; bool hot;
    public EdgeSwitch() : this("", true, () => 0, _ => { }) { }
    public EdgeSwitch(string n, bool threeWay, Func<int> read, Action<int> write)
    {
        name = n; three = threeWay; get = read; set = write; CustomMinimumSize = new Vector2(44, 84); FocusMode = FocusModeEnum.Click; MouseDefaultCursorShape = CursorShape.PointingHand; TooltipText = threeWay ? $"{n}: click above or below the lever" : $"{n}: click to flip";
        MouseEntered += () => { hot = true; QueueRedraw(); }; MouseExited += () => { hot = false; QueueRedraw(); }; FocusEntered += QueueRedraw; FocusExited += QueueRedraw;
    }
    public void Sync() { int v = get(); if (v != shown) { shown = v; QueueRedraw(); } }
    void Move(int d) { set(three ? Math.Clamp(get() + d, -1, 1) : d); Sync(); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } m)
        {
            if (m.ButtonIndex == MouseButton.Left) Move(three ? m.Position.Y < 38 ? -1 : 1 : get() > 0 ? -1 : 1); else if (m.ButtonIndex == MouseButton.WheelUp) Move(-1); else if (m.ButtonIndex == MouseButton.WheelDown) Move(1); else return; AcceptEvent();
        }
        else if (e.IsActionPressed("ui_up")) { Move(-1); AcceptEvent(); } else if (e.IsActionPressed("ui_down")) { Move(1); AcceptEvent(); }
    }
    public override void _Draw()
    {
        float x = Size.X / 2; bool lit = HasFocus() || hot; DrawStyleBox(lit ? Case.CupHot : Case.Cup, new Rect2(x - 12, 6, 24, 58)); var nut = new Vector2(x, 35); DrawCircle(nut, 7, Case.Metal); DrawCircle(nut, 5, Case.Edge);
        var tip = new Vector2(x, 35 + shown * 19); DrawLine(nut, tip, Case.Metal, 6, true); DrawCircle(tip, 8, Case.Metal); DrawCircle(tip, 5, Case.Print);
        Case.Mid(this, Lcd.Semi, new Vector2(x, 81), name + (shown < 0 ? "↑" : shown > 0 ? "↓" : "-"), 17, lit ? Lcd.White : Case.Print);
    }
}

/// <summary>A rotary pot. Drag up and down or use the wheel; double-click centres it.</summary>
public partial class EdgePot : Control
{
    readonly string name; readonly Func<double> get; readonly Action<double> set; double shown = 9; bool drag;
    public EdgePot() : this("", () => 0, _ => { }) { }
    public EdgePot(string n, Func<double> read, Action<double> write) { name = n; get = read; set = write; CustomMinimumSize = new Vector2(52, 84); MouseDefaultCursorShape = CursorShape.Vsize; TooltipText = $"{n}: drag up or down, double-click to centre"; }
    public void Sync() { double v = get(); if (Math.Abs(v - shown) > 0.004) { shown = v; QueueRedraw(); } }
    void To(double v) { set(Math.Clamp(v, -1, 1)); Sync(); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton m) { if (m.ButtonIndex == MouseButton.Left) { drag = m.Pressed; if (m.DoubleClick) To(0); } else if (m.Pressed && m.ButtonIndex == MouseButton.WheelUp) To(get() + 0.05); else if (m.Pressed && m.ButtonIndex == MouseButton.WheelDown) To(get() - 0.05); else return; AcceptEvent(); }
        else if (e is InputEventMouseMotion k && drag) { To(get() - k.Relative.Y * 0.012); AcceptEvent(); }
    }
    public override void _Draw()
    {
        var c = new Vector2(Size.X / 2, 36); DrawCircle(c, 23, Case.Edge); DrawCircle(c, 20, Case.Rubber); float a = (float)(shown * 2.3 - Math.PI / 2); var d = new Vector2(MathF.Cos(a), MathF.Sin(a)); DrawLine(c + d * 8, c + d * 19, Lcd.White, 3, true);
        for (int i = -1; i <= 1; i++) { float t = i * 2.3f - MathF.PI / 2; var q = new Vector2(MathF.Cos(t), MathF.Sin(t)); DrawLine(c + q * 25, c + q * 29, Case.Dim, 2, true); }
        Case.Mid(this, Lcd.Semi, new Vector2(c.X, 81), name, 17, Case.Print);
    }
}

/// <summary>A stick in its gimbal, with trim sliders beside it. Can be dragged when nothing real is plugged in.</summary>
public partial class EdgeStick : Control
{
    readonly Func<Vector2> get, trim; readonly Action<Vector2> drag; readonly Action<bool, int> bump; Vector2 shown = new(9, 9), shownTrim; bool held; public bool Draggable, Ratchet; public string Caption = "";
    const float S = 150;
    public EdgeStick() : this(() => default, _ => { }, () => default, (_, _) => { }) { }
    /// <param name="onTrim">horizontal?, direction</param>
    public EdgeStick(Func<Vector2> read, Action<Vector2> onDrag, Func<Vector2> readTrim, Action<bool, int> onTrim) { get = read; drag = onDrag; trim = readTrim; bump = onTrim; CustomMinimumSize = new Vector2(S + 24, S + 46); }
    public void Sync() { var v = get(); var t = trim(); if ((v - shown).LengthSquared() > 2e-5f || (t - shownTrim).LengthSquared() > 1e-6f) { shown = v; shownTrim = t; QueueRedraw(); } }
    static Vector2 At(Vector2 p) => new(Math.Clamp((p.X - S / 2) / 56, -1, 1), Math.Clamp(-(p.Y - S / 2) / 56, -1, 1));
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } m)
        {
            if (held && !m.Pressed) { held = false; drag(new Vector2(0, Ratchet ? get().Y : 0)); }
            else if (m.Pressed && m.Position.Y > S + 2) { if (m.Position.Y < S + 22) bump(true, m.Position.X > S / 2 ? 1 : -1); }
            else if (m.Pressed && m.Position.X > S + 2) bump(false, m.Position.Y < S / 2 ? 1 : -1);
            else if (m.Pressed && Draggable) { held = true; drag(At(m.Position)); }
            Sync(); AcceptEvent();
        }
        else if (e is InputEventMouseMotion k && held) { drag(At(k.Position)); Sync(); AcceptEvent(); }
    }
    public override void _Draw()
    {
        var c = new Vector2(S / 2, S / 2); DrawStyleBox(Case.Cup, new Rect2(0, 0, S, S)); DrawCircle(c, 64, Case.Edge); DrawCircle(c, 61, Case.Well.Lightened(0.06f)); DrawLine(c - new Vector2(58, 0), c + new Vector2(58, 0), Case.Rubber, 1.5f); DrawLine(c - new Vector2(0, 58), c + new Vector2(0, 58), Case.Rubber, 1.5f);
        var p = c + new Vector2(shown.X, -shown.Y) * 46; DrawLine(c, p, Case.Rubber, 13, true); DrawCircle(p, 15, Case.Metal); DrawCircle(p, 11, Case.Print); DrawCircle(p, 4, Case.Metal);
        DrawRect(new Rect2(12, S + 8, S - 24, 7), Case.Edge); DrawRect(new Rect2(c.X - 1, S + 6, 2, 11), Case.Dim); DrawRect(new Rect2(c.X + shownTrim.X * 58 - 5, S + 5, 10, 13), Case.Print);
        DrawRect(new Rect2(S + 8, 12, 7, S - 24), Case.Edge); DrawRect(new Rect2(S + 6, c.Y - 1, 11, 2), Case.Dim); DrawRect(new Rect2(S + 5, c.Y - shownTrim.Y * 58 - 5, 13, 10), Case.Print);
        Case.Mid(this, Lcd.Medium, new Vector2(c.X, S + 40), Caption, 17, Case.Dim);
    }
}

/// <summary>A line in a list or a form: text columns on glass, inverse when it has the cursor. Nearly everything on the
/// radio's screen is one of these, so it all works with arrows and Enter.</summary>
public partial class EdgeLine : Control
{
    public readonly float[] Tabs; public Func<string[]>? Read; public Action<int>? Step; public Action? Enter, OnFocus; public Action<string>? Typed; public Func<double>? Bar; public int Bold = -1; public Func<bool>? Active; public Color? Tint;
    string[] text = Array.Empty<string>(); string typing = ""; double bar = 9; bool hot, active = true; readonly int size;
    public EdgeLine() : this(new[] { 0f }) { }
    public EdgeLine(float[] tabs, int fontSize = 19, float height = 28)
    {
        Tabs = tabs; size = fontSize; CustomMinimumSize = new Vector2(0, height); FocusMode = FocusModeEnum.All; SizeFlagsHorizontal = SizeFlags.ExpandFill; ClipContents = true; MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseEntered += () => { hot = true; QueueRedraw(); }; MouseExited += () => { hot = false; QueueRedraw(); }; FocusEntered += () => { QueueRedraw(); OnFocus?.Invoke(); }; FocusExited += () => { Commit(); QueueRedraw(); };
    }
    public override void _Ready() => Sync();
    /// <summary>Looks again at what it shows; repaints only if that changed.</summary>
    public void Sync()
    {
        bool a = Active?.Invoke() ?? true, dirty = a != active; active = a; if (Read != null) { var t = Read(); if (!t.AsSpan().SequenceEqual(text)) { text = t; dirty = true; } }
        if (Bar != null) { double b = Bar(); if (Math.Abs(b - bar) > 0.004) { bar = b; dirty = true; } } if (dirty) QueueRedraw();
    }
    void Commit() { if (typing == "") return; string t = typing; typing = ""; Typed?.Invoke(t); Sync(); QueueRedraw(); }
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true } k && Typed != null)
        {   // type a number straight in
            char c = (char)k.Unicode; if (char.IsAsciiDigit(c) || c == '-' || c == '.') { typing += c; QueueRedraw(); AcceptEvent(); return; }
            if (k.Keycode == Key.Backspace && typing != "") { typing = typing[..^1]; QueueRedraw(); AcceptEvent(); return; }
        }
        int big = e is InputEventWithModifiers { ShiftPressed: true } ? 10 : 1;
        if (e.IsActionPressed("ui_accept")) { if (typing != "") Commit(); else if (Enter != null) Enter(); else Step?.Invoke(1); Sync(); AcceptEvent(); }
        else if (Step != null && e is InputEventKey { Pressed: true, Keycode: Key.Left or Key.Right } b) { typing = ""; Step((b.Keycode == Key.Left ? -1 : 1) * big); Sync(); QueueRedraw(); AcceptEvent(); }
        else if (e is InputEventMouseButton { Pressed: true } m)
        {
            float v = Tabs[^1]; if (m.ButtonIndex == MouseButton.Left)
            {
                bool had = HasFocus(); GrabFocus(); AcceptEvent(); if (Step != null && Enter == null) { if (m.Position.X > v - 30) Step((m.Position.X < v + (Size.X - v) * 0.4f ? -1 : 1) * big); } else if (Enter != null && (had || m.DoubleClick || Step != null)) { Enter(); return; } Sync();
            }
            else if (Step != null && HasFocus() && m.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) { if (Step == null || !HasFocus()) return; Step((m.ButtonIndex == MouseButton.WheelUp ? 1 : -1) * big); Sync(); AcceptEvent(); }
        }
    }
    public override void _Draw()
    {
        bool f = HasFocus(); var ink = f ? Lcd.GlassLit : Tint ?? (active ? Lcd.Ink : Lcd.Faded); if (f) DrawRect(new Rect2(Vector2.Zero, Size), Lcd.Ink); else if (hot) DrawRect(new Rect2(Vector2.Zero, Size), Lcd.Ghost);
        float y = Size.Y / 2 + size * 0.36f, last = Tabs[^1];
        if (Bar != null) { float x0 = last + 64, w = Size.X - x0 - 10, c = x0 + w / 2, q = c + (float)Math.Clamp(bar / 1.5, -1, 1) * w / 2; DrawRect(new Rect2(x0, 7, w, Size.Y - 14), f ? Lcd.Faded : Lcd.Ghost); DrawRect(new Rect2(Math.Min(c, q), 7, Math.Max(2, Math.Abs(q - c)), Size.Y - 14), ink); foreach (int s in new[] { -1, 0, 1 }) DrawRect(new Rect2(c + s * w / 3 - 0.5f, 4, 1.5f, Size.Y - 8), ink); }
        for (int i = 0; i < text.Length && i < Tabs.Length; i++)
        {
            string s = i == text.Length - 1 && typing != "" ? typing + "_" : text[i]; if (s == "") continue; float x = 8 + Tabs[i], w = (i + 1 < Tabs.Length ? Tabs[i + 1] : Size.X) - Tabs[i] - 12; if (Bar != null && i == Tabs.Length - 1) w = 54; else if (Step != null && i == Tabs.Length - 1) w -= 16;
            DrawTextFit(i == Bold ? Lcd.Semi : Lcd.Medium, new Vector2(x, y), s, w, ink);
        }
        if (Step != null && Enter == null && (f || hot)) { DrawString(Lcd.Medium, new Vector2(last - 10, y), "‹", HorizontalAlignment.Left, -1, size + 5, ink); DrawString(Lcd.Medium, new Vector2(Size.X - 16, y), "›", HorizontalAlignment.Left, -1, size + 5, ink); }
        if (Enter != null && Step != null) DrawColoredPolygon(new[] { new Vector2(Size.X - 22, Size.Y / 2 - 3), new Vector2(Size.X - 10, Size.Y / 2 - 3), new Vector2(Size.X - 16, Size.Y / 2 + 5) }, ink);
    }
    void DrawTextFit(Font f, Vector2 at, string s, float w, Color c)
    {
        if (f.GetStringSize(s, HorizontalAlignment.Left, -1, size).X > w) { while (s.Length > 1 && f.GetStringSize(s + "…", HorizontalAlignment.Left, -1, size).X > w) s = s[..^1]; s += "…"; }
        DrawString(f, at, s, HorizontalAlignment.Left, -1, size, c);
    }
}

/// <summary>A curve with points to drag, and a cross that follows the live input.</summary>
public partial class EdgeGraph : Control
{
    /// <summary>Points as (x, y) in percent; the ends stay at -100 and 100.</summary>
    public Func<Vector2[]> Points = () => Array.Empty<Vector2>(); public Action<int, Vector2>? Move; public Func<double, double> Eval = x => x; public Func<double>? Live; public bool FreeX, From0; public string Title = "";
    public int Sel; Vector2 hold; int grab = -1, hash; double live = 99; string title = "";
    public EdgeGraph() { FocusMode = FocusModeEnum.All; MouseDefaultCursorShape = CursorShape.Cross; FocusEntered += QueueRedraw; FocusExited += QueueRedraw; }
    Rect2 Area { get { float t = Title == "" ? 8 : 30; return new(34, t, Size.X - 44, Size.Y - 26 - t); } }
    Vector2 At(double x, double y) { var a = Area; return new(a.Position.X + (float)((x + 100) / 200) * a.Size.X, a.End.Y - (float)((y + 100) / 200) * a.Size.Y); }
    public void Sync()
    {
        var h = new HashCode(); foreach (var p in Points()) { h.Add(p.X); h.Add(p.Y); } h.Add(Eval(33)); h.Add(Eval(-61)); h.Add(Eval(-12)); int n = h.ToHashCode(); double l = Live?.Invoke() ?? 99;
        if (n != hash || Math.Abs(l - live) > 0.4 || title != Title) { hash = n; live = l; title = Title; QueueRedraw(); }
    }
    void Set(int i, Vector2 v)
    {
        var p = Points(); if (i < 0 || i >= p.Length || Move == null) return; bool end = i == 0 || i == p.Length - 1; float x = !FreeX || end ? p[i].X : Math.Clamp(MathF.Round(v.X), p[i - 1].X + 1, p[i + 1].X - 1);
        Move(i, new Vector2(x, Math.Clamp(MathF.Round(v.Y), -100, 100))); Sync(); QueueRedraw();
    }
    public override void _GuiInput(InputEvent e)
    {
        var p = Points(); var a = Area; Vector2 V(Vector2 q) => new((q.X - a.Position.X) / a.Size.X * 200 - 100, (a.End.Y - q.Y) / a.Size.Y * 200 - 100);
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } m) { grab = -1; if (m.Pressed) { GrabFocus(); float best = 1e9f; for (int i = 0; i < p.Length; i++) { float d = Math.Abs(At(p[i].X, p[i].Y).X - m.Position.X); if (d < best) { best = d; grab = i; } } Sel = Math.Max(0, grab); if (grab >= 0) hold = p[grab] - V(m.Position); QueueRedraw(); } AcceptEvent(); }
        else if (e is InputEventMouseMotion k && grab >= 0) { Set(grab, V(k.Position) + hold); AcceptEvent(); }
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } w && HasFocus() && Sel < p.Length) { Set(Sel, p[Sel] + new Vector2(0, w.ButtonIndex == MouseButton.WheelUp ? 1 : -1)); AcceptEvent(); }
        else if (e is InputEventKey { Pressed: true } key && Sel < p.Length)
        {   // left and right pick a point, up and down move it; past the last point the cursor leaves the graph
            int s = key.ShiftPressed ? 5 : 1; switch (key.Keycode)
            {
                case Key.Left when Sel > 0: Sel--; break; case Key.Right when Sel < p.Length - 1: Sel++; break; case Key.Up: Set(Sel, p[Sel] + new Vector2(0, s)); break; case Key.Down: Set(Sel, p[Sel] - new Vector2(0, s)); break;
                case Key.Comma when FreeX: Set(Sel, p[Sel] - new Vector2(s, 0)); break; case Key.Period when FreeX: Set(Sel, p[Sel] + new Vector2(s, 0)); break; default: return;
            }
            QueueRedraw(); AcceptEvent();
        }
    }
    public override void _Draw()
    {
        var a = Area; bool f = HasFocus(); if (Title != "") DrawString(Lcd.Semi, new Vector2(a.Position.X, 21), Title, HorizontalAlignment.Left, -1, 19, Lcd.Ink); DrawRect(a, Lcd.GlassLit);
        for (int i = 1; i < 4; i++) { DrawRect(new Rect2(a.Position.X + a.Size.X * i / 4, a.Position.Y, 1, a.Size.Y), i == 2 ? Lcd.Faded : Lcd.Ghost); DrawRect(new Rect2(a.Position.X, a.Position.Y + a.Size.Y * i / 4, a.Size.X, 1), i == 2 ? Lcd.Faded : Lcd.Ghost); }
        DrawRect(a, Lcd.Ink, false, f ? 3 : 1.5f); string Y(double v) => $"{(From0 ? (v + 100) / 2 : v):0}"; foreach (int v in new[] { 100, 0, -100 }) DrawString(Lcd.Medium, new Vector2(0, At(0, v).Y + 5), Y(v), HorizontalAlignment.Right, 30, 15, Lcd.Faded);
        var line = new Vector2[81]; for (int i = 0; i <= 80; i++) { double x = -100 + i * 2.5; line[i] = At(x, Math.Clamp(Eval(x), -100, 100)); } DrawPolyline(line, Lcd.Ink, 2.5f, true);
        Vector2? cross = null; if (live < 98.9 || live is >= 98.9 and <= 100.5 && Live != null) { double x = Math.Clamp(live, -100, 100); var q = At(x, Math.Clamp(Eval(x), -100, 100)); DrawDashedLine(new Vector2(q.X, a.End.Y), q, Lcd.Ink, 1.5f, 4); DrawDashedLine(new Vector2(a.Position.X, q.Y), q, Lcd.Ink, 1.5f, 4); cross = q; }
        var p = Points(); for (int i = 0; i < p.Length; i++) { var q = At(p[i].X, p[i].Y); bool s = f && i == Sel; DrawRect(new Rect2(q - Vector2.One * (s ? 7 : 5), Vector2.One * (s ? 14 : 10)), Lcd.Ink); if (!s) DrawRect(new Rect2(q - Vector2.One * 3, Vector2.One * 6), Lcd.GlassLit); }
        if (cross is { } at) { DrawCircle(at, 7, Lcd.Ink); DrawCircle(at, 4, Lcd.White); } // where the stick is now
        if (Sel < p.Length) DrawString(Lcd.Medium, new Vector2(a.Position.X, Size.Y - 6), $"Point {Sel + 1}:  in {Y(p[Sel].X)}   out {Y(p[Sel].Y)}", HorizontalAlignment.Left, -1, 17, Lcd.Ink);
    }
}
