using System; using Godot;
namespace HeliSim;

/// <summary>The look: a transmitter's backlit screen. Dark ink on pale glass, inverse video for whatever
/// is selected, and one red "remove before flight" tag for the things that stop you flying.</summary>
public static class Lcd
{
    public static readonly Color Glass = new("cdd6cf"), GlassLit = new("dde4de"), Ink = new("17211d"), Faded = new("4d5b54"), Ghost = new("a9b5ad"), Tag = new("c3211a"), White = new("ffffff");
    static Font? med, semi; static Theme? theme;
    public static Font Medium => med ??= GD.Load<Font>("res://assets/fonts/BarlowCondensed-Medium.ttf");
    public static Font Semi => semi ??= GD.Load<Font>("res://assets/fonts/BarlowCondensed-SemiBold.ttf");

    public static StyleBoxFlat Box(Color c, int radius = 0, float mx = 0, float my = 0, int border = 0, Color? edge = null)
    {
        var b = new StyleBoxFlat { BgColor = c, ContentMarginLeft = mx, ContentMarginRight = mx, ContentMarginTop = my, ContentMarginBottom = my, BorderColor = edge ?? Ink, AntiAliasing = radius > 0 };
        b.SetCornerRadiusAll(radius); b.SetBorderWidthAll(border); return b;
    }
    /// <summary>A pane of glass in a dark bezel.</summary>
    public static StyleBoxFlat Pane(float mx = 0, float my = 0) => Box(Glass, 6, mx, my, 3);

    public static Theme Theme
    {
        get
        {
            if (theme != null) return theme; var t = new Theme { DefaultFont = Medium, DefaultFontSize = 21 };
            t.SetColor("font_color", "Label", Ink); t.SetConstant("line_spacing", "Label", 1);
            var on = Box(Ink, 2, 12, 4); var off = Box(Colors.Transparent, 2, 12, 4); var hover = Box(Ghost, 2, 12, 4);
            t.SetStylebox("normal", "Button", off); t.SetStylebox("hover", "Button", hover); t.SetStylebox("pressed", "Button", on); t.SetStylebox("hover_pressed", "Button", on); t.SetStylebox("focus", "Button", new StyleBoxEmpty()); t.SetStylebox("disabled", "Button", off);
            foreach (var c in new[] { "font_color", "font_hover_color", "font_focus_color" }) t.SetColor(c, "Button", Ink);
            foreach (var c in new[] { "font_pressed_color", "font_hover_pressed_color" }) t.SetColor(c, "Button", GlassLit);
            t.SetColor("font_disabled_color", "Button", Faded); return theme = t;
        }
    }
    public static Label Text(string s, int size = 21, bool bold = false, Color? c = null, bool wrap = false)
    {
        var l = new Label { Text = s, MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center }; l.AddThemeFontSizeOverride("font_size", size);
        if (bold) l.AddThemeFontOverride("font", Semi); if (c is { } k) l.AddThemeColorOverride("font_color", k);
        if (wrap) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.VerticalAlignment = VerticalAlignment.Top; } return l;
    }
    public static Control Gap(float h) => new() { CustomMinimumSize = new Vector2(0, h), MouseFilter = Control.MouseFilterEnum.Ignore };
    public static void Set(Label l, string s) { if (l.Text != s) l.Text = s; }
}

/// <summary>A button that turns to inverse video when focused, like a selected line on the radio.</summary>
public partial class LcdButton : Button
{
    static readonly StyleBoxFlat on = Lcd.Box(Lcd.Ink, 2, 12, 4), framed = Lcd.Box(Colors.Transparent, 2, 12, 4, 2), marked = Lcd.Box(Lcd.Ghost, 2, 12, 4);
    readonly bool frame; bool mark;
    /// <summary>Stay marked while the cursor is elsewhere: the open page in the menu list.</summary>
    public bool Mark { get => mark; set { if (mark == value) return; mark = value; Restyle(); } }
    public LcdButton() { }
    public LcdButton(string text, Action act, bool framed = false, int size = 21)
    {
        Text = text; frame = framed; Alignment = framed ? HorizontalAlignment.Center : HorizontalAlignment.Left; AddThemeFontSizeOverride("font_size", size); if (framed) AddThemeFontOverride("font", Lcd.Semi);
        Pressed += act; FocusEntered += Restyle; FocusExited += Restyle; MouseDefaultCursorShape = CursorShape.PointingHand; Restyle();
    }
    void Restyle()
    {
        bool f = HasFocus(); AddThemeStyleboxOverride("normal", f ? on : mark ? marked : frame ? framed : Lcd.Theme.GetStylebox("normal", "Button"));
        if (f) AddThemeStyleboxOverride("hover", on); else RemoveThemeStyleboxOverride("hover");
        foreach (var c in new[] { "font_color", "font_focus_color", "font_hover_color" }) AddThemeColorOverride(c, f ? Lcd.GlassLit : Lcd.Ink);
    }
}

/// <summary>One setting: name on the left, value on the right, changed with left/right, the wheel or a click.</summary>
public partial class ValueRow : PanelContainer
{
    static readonly StyleBoxFlat on = Lcd.Box(Lcd.Ink, 2, 12, 2), off = Lcd.Box(Colors.Transparent, 2, 12, 2), hot = Lcd.Box(Lcd.Ghost, 2, 12, 2);
    readonly Label name, value, less, more; readonly Func<string> get; readonly Action<int> step; bool hover;
    public ValueRow(string label, Func<string> read, Action<int> change)
    {
        get = read; step = change; FocusMode = FocusModeEnum.All; MouseFilter = MouseFilterEnum.Stop; MouseDefaultCursorShape = CursorShape.PointingHand; CustomMinimumSize = new Vector2(0, 34);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; AddChild(h); name = Lcd.Text(label); name.SizeFlagsHorizontal = SizeFlags.ExpandFill; h.AddChild(name);
        less = Lcd.Text("‹", 26); value = Lcd.Text("", 21, true); more = Lcd.Text("›", 26); foreach (var a in new[] { less, more }) { a.CustomMinimumSize = new Vector2(26, 0); a.HorizontalAlignment = HorizontalAlignment.Center; }
        value.CustomMinimumSize = new Vector2(140, 0); value.HorizontalAlignment = HorizontalAlignment.Center; h.AddChild(less); h.AddChild(value); h.AddChild(more);
        FocusEntered += Restyle; FocusExited += Restyle; MouseEntered += () => { hover = true; Restyle(); }; MouseExited += () => { hover = false; Restyle(); }; Restyle(); Refresh();
    }
    public void Refresh() => Lcd.Set(value, get());
    void Restyle() { bool f = HasFocus(); AddThemeStyleboxOverride("panel", f ? on : hover ? hot : off); foreach (var l in new[] { name, value, less, more }) l.AddThemeColorOverride("font_color", f ? Lcd.GlassLit : Lcd.Ink); less.SelfModulate = more.SelfModulate = new Color(1, 1, 1, f || hover ? 1 : 0.35f); }
    void Change(int d) { step(d); Refresh(); }
    public override void _GuiInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_left", true)) { Change(-1); AcceptEvent(); }
        else if (e.IsActionPressed("ui_right", true) || e.IsActionPressed("ui_accept")) { Change(1); AcceptEvent(); }
        else if (e is InputEventMouseButton { Pressed: true } m)
        {
            GrabFocus(); if (m.ButtonIndex == MouseButton.Left) { Change(m.Position.X < value.GlobalPosition.X - GlobalPosition.X + value.Size.X * 0.4f && m.Position.X > less.GlobalPosition.X - GlobalPosition.X - 6 ? -1 : 1); AcceptEvent(); }
            else if (m.ButtonIndex == MouseButton.Right) { Change(-1); AcceptEvent(); }
        }
    }
}

/// <summary>The two transmitter sticks, drawn as seen from above. Redraws only when they move.</summary>
public partial class Gimbal : Control
{
    float x = float.NaN, y; Vector2 want; bool hasWant; readonly bool panel; public string Caption = "";
    public Gimbal() : this(100, true) { }
    public Gimbal(float size, bool ownPanel) { CustomMinimumSize = new Vector2(size, size); panel = ownPanel; MouseFilter = MouseFilterEnum.Ignore; }
    public void Show(float nx, float ny) { if (Math.Abs(nx - x) < 0.006f && Math.Abs(ny - y) < 0.006f) return; x = nx; y = ny; QueueRedraw(); }
    public void Want(Vector2? dir) { bool h = dir != null; if (h == hasWant && (!h || dir == want)) return; hasWant = h; want = dir ?? default; QueueRedraw(); }
    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size); var c = Size / 2; float half = Size.X / 2 - Size.X * 0.12f;
        if (panel) DrawStyleBox(Style, r); else DrawRect(r.Grow(-1), Lcd.Ink, false, 2);
        DrawLine(new Vector2(c.X, 6), new Vector2(c.X, Size.Y - 6), Lcd.Ghost, 1.5f); DrawLine(new Vector2(6, c.Y), new Vector2(Size.X - 6, c.Y), Lcd.Ghost, 1.5f);
        if (hasWant)
        {   // where to push: a solid arrow against that side
            var d = new Vector2(want.X, -want.Y); var n = new Vector2(-d.Y, d.X); float s = Size.X * 0.13f; var tip = c + d * (Size.X / 2 - 6);
            DrawColoredPolygon(new[] { tip, tip - d * s * 1.3f + n * s, tip - d * s * 1.3f - n * s }, Lcd.Ink); DrawLine(c, tip - d * s * 1.3f, Lcd.Ink, Size.X * 0.045f);
        }
        if (!float.IsNaN(x)) { var p = c + new Vector2(Math.Clamp(x, -1, 1), -Math.Clamp(y, -1, 1)) * half; DrawCircle(p, Size.X * 0.075f + 2, Lcd.GlassLit); DrawCircle(p, Size.X * 0.075f, Lcd.Ink); }
    }
    static readonly StyleBoxFlat Style = Lcd.Pane();

    /// <summary>Lays four functions onto two gimbals for stick modes 1-4.</summary>
    public static (Fn lx, Fn ly, Fn rx, Fn ry) Layout(int mode) => mode switch
    {
        1 => (Fn.Rudder, Fn.Elevator, Fn.Aileron, Fn.Collective), 3 => (Fn.Aileron, Fn.Elevator, Fn.Rudder, Fn.Collective),
        4 => (Fn.Aileron, Fn.Collective, Fn.Rudder, Fn.Elevator), _ => (Fn.Rudder, Fn.Collective, Fn.Aileron, Fn.Elevator),
    };
}

/// <summary>Raw channel monitor, like the radio's own output page.</summary>
public partial class AxisBars : Control
{
    const int N = JoySource.Axes; readonly float[] v = new float[N]; readonly string[] label = new string[N]; uint buttons; int shown = 8;
    public AxisBars() { CustomMinimumSize = new Vector2(400, 8 * 24 + 26); MouseFilter = MouseFilterEnum.Ignore; for (int i = 0; i < N; i++) label[i] = $"Axis {i + 1}"; }
    public void Show(JoySource j, RadioProfile? p)
    {
        bool dirty = false; for (int i = 0; i < N; i++)
        {
            float a = j.Axis(i); if (Math.Abs(a - v[i]) > 0.008f) { v[i] = a; dirty = true; if (i >= shown && Math.Abs(a) > 0.1f) { shown = i + 1; CustomMinimumSize = new Vector2(400, shown * 24 + 26); } }
            string l = $"Axis {i + 1}"; if (p != null) foreach (var (f, b) in p.Map) if (b.Axis == i) l = Names.Of(f); if (l != label[i]) { label[i] = l; dirty = true; }
        }
        uint m = 0; for (int i = 0; i < 24; i++) if (j.Button(i)) m |= 1u << i; if (m != buttons) { buttons = m; dirty = true; } if (dirty) QueueRedraw();
    }
    public override void _Draw()
    {
        const float x0 = 112; float w = Size.X - x0;
        for (int i = 0; i < shown; i++)
        {
            float y = i * 24; DrawString(Lcd.Medium, new Vector2(0, y + 17), label[i], HorizontalAlignment.Left, x0 - 8, 18, Lcd.Ink); DrawRect(new Rect2(x0, y + 4, w, 15), Lcd.Ghost);
            float c = x0 + w / 2, e = c + Math.Clamp(v[i], -1, 1) * w / 2; DrawRect(new Rect2(Math.Min(c, e), y + 4, Math.Max(2, Math.Abs(e - c)), 15), Lcd.Ink);
        }
        float by = shown * 24 + 6; DrawString(Lcd.Medium, new Vector2(0, by + 15), "Buttons", HorizontalAlignment.Left, x0 - 8, 18, Lcd.Ink); float bw = w / 24;
        for (int i = 0; i < 24; i++) DrawRect(new Rect2(x0 + i * bw + 1, by + 3, bw - 3, 13), (buttons >> i & 1) != 0 ? Lcd.Ink : Lcd.Ghost);
    }
}

public static class Names
{
    public static string Of(Fn f) => f switch { Fn.Hold => "Throttle hold", Fn.Mode => "Flight mode", Fn.Level => "Self-level", _ => f.ToString() };
    public static readonly string[] Modes = { "Normal", "Idle-up 1", "Idle-up 2" };
    public static string Wind(float speed, float from)
    {
        if (speed < 0.05f) return "Calm"; return $"{speed:0.0} m/s, {WindFrom(from).ToLowerInvariant()}";
    }
    // measured from where the pilot looks
    static readonly string[] dirs = { "From ahead", "From ahead right", "From the right", "From behind right", "From behind", "From behind left", "From the left", "From ahead left" };
    public static string WindFrom(float deg) => dirs[(int)Math.Round((deg % 360 + 360) % 360 / 45) % 8];
}
