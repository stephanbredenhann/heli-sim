using System; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>What the goggles show: lens, analog picture, and an on-screen display of 30 by 16 characters like the real chip draws.</summary>
public partial class FpvScreen : CanvasLayer
{
    public const int Cols = 30, Rows = 16; readonly byte[] text = new byte[Cols * Rows], sent = new byte[Cols * Rows]; Image img = null!; ImageTexture idx = null!; ShaderMaterial mat = null!; ColorRect rect = null!; float tick, roll; double seedT; int field;
    static ImageTexture? font;
    // 5x7 characters from space to Z, one byte per column, lowest bit on top
    const string Font5x7 = "0000000000" + "00005F0000" + "0007000700" + "147F147F14" + "242A7F2A12" + "2313086462" + "3649562050" + "0005030000" + "001C224100" + "0041221C00" + "2A1C7F1C2A" + "08083E0808" + "0050300000" + "0808080808" + "0060600000" + "2010080402"
        + "3E5149453E" + "00427F4000" + "7249494946" + "2141494D33" + "1814127F10" + "2745454539" + "3C4A494931" + "4121110907" + "3649494936" + "464949291E" + "0000140000" + "0040340000" + "0008142241" + "1414141414" + "0041221408" + "0201590906" + "3E415D594E"
        + "7C1211127C" + "7F49494936" + "3E41414122" + "7F4141413E" + "7F49494941" + "7F09090901" + "3E41415173" + "7F0808087F" + "00417F4100" + "2040413F01" + "7F08142241" + "7F40404040" + "7F021C027F" + "7F0408107F" + "3E4141413E" + "7F09090906" + "3E4151215E" + "7F09192946" + "2649494932" + "03017F0103" + "3F4040403F" + "1F2040201F" + "3F4038403F" + "6314081463" + "0304780403" + "6159494D43";
    const int W = 12, H = 18, CrossL = 1, CrossM = 2, CrossR = 3, Batt = 4 /* to 9 */, Bar = 10 /* to 18 */, SideL = 19, SideR = 20, Arrow = 96 /* 16 of them */, Volt = 112, Amp = 113, Mah = 114, Clock = 115, Ant = 116, Deg = 117, MetreS = 118, Kmh = 119, Metre = 120, Thr = 121, Home = 122;

    static ImageTexture MakeFont()
    {
        var g = Image.CreateEmpty(W * 16, H * 8, false, Image.Format.Rg8); var on = new bool[W, H]; int code = 0;
        void Dot(int x, int y) { if (x >= 0 && y >= 0 && x < W && y < H) on[x, y] = true; }
        void Line(float x0, float y0, float x1, float y1, float t = 0.8f) { for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) { var p = new Vector2(x, y); var a = new Vector2(x0, y0); var b = new Vector2(x1, y1); var d = b - a; float k = d.LengthSquared() < 1e-4f ? 0 : Math.Clamp((p - a).Dot(d) / d.LengthSquared(), 0, 1); if (p.DistanceTo(a + d * k) <= t) on[x, y] = true; } }
        void Small(string s, int x0, int y0) { foreach (char c in s) { for (int x = 0; x < 5; x++) { int b = Convert.ToInt32(Font5x7.Substring((c - 32) * 10 + x * 2, 2), 16); for (int y = 0; y < 7; y++) if ((b >> y & 1) != 0) Dot(x0 + x, y0 + y); } x0 += 6; } }
        void Put()
        {
            int ox = code % 16 * W, oy = code / 16 * H; for (int x = 0; x < W; x++) for (int y = 0; y < H; y++)
            { bool edge = false; if (!on[x, y]) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (x + i >= 0 && x + i < W && y + j >= 0 && y + j < H && on[x + i, y + j]) edge = true; g.SetPixel(ox + x, oy + y, new Color(on[x, y] ? 1 : 0, edge ? 1 : 0, 0)); }
            Array.Clear(on);
        }
        for (code = 32; code <= 90; code++) { for (int x = 0; x < 5; x++) { int b = Convert.ToInt32(Font5x7.Substring((code - 32) * 10 + x * 2, 2), 16); for (int y = 0; y < 7; y++) if ((b >> y & 1) != 0) for (int i = 0; i < 4; i++) Dot(1 + x * 2 + i % 2, 2 + y * 2 + i / 2); } Put(); }
        code = CrossL; Line(3, 9, 11, 9, .6f); Put(); code = CrossM; Line(0, 9, 3, 9, .6f); Line(8, 9, 11, 9, .6f); Line(5.5f, 3, 5.5f, 6, .6f); Line(5.5f, 12, 5.5f, 15, .6f); Dot(5, 9); Dot(6, 9); Put(); code = CrossR; Line(0, 9, 8, 9, .6f); Put();
        for (int i = 0; i < 6; i++) { code = Batt + i; for (int x = 2; x < 10; x++) for (int y = 3; y < 17; y++) if (x is 2 or 9 || y is 3 or 16 || y >= 15 - i * 2 && i > 0) on[x, y] = true; Dot(5, 2); Dot(6, 2); Dot(5, 1); Dot(6, 1); Put(); }
        for (int i = 0; i < 9; i++) { code = Bar + i; for (int x = 0; x < W; x++) { Dot(x, i * 2); Dot(x, i * 2 + 1); } Put(); }
        code = SideL; Line(2, 9, 10, 9, .6f); Line(10, 5, 10, 13, .6f); Put(); code = SideR; Line(1, 9, 9, 9, .6f); Line(1, 5, 1, 13, .6f); Put();
        for (int i = 0; i < 16; i++) { code = Arrow + i; float a = i * MathF.Tau / 16; var d = new Vector2(MathF.Sin(a), -MathF.Cos(a)); var c = new Vector2(5.5f, 8.5f); var s = new Vector2(-d.Y, d.X); var tip = c + d * 5; var tail = c - d * 5; Line(tail.X, tail.Y, tip.X, tip.Y); foreach (int k in new[] { -1, 1 }) { var w = tip - d * 4 + s * k * 3.2f; Line(tip.X, tip.Y, w.X, w.Y); } Put(); }
        void Unit(int c, string a, string b = "") { code = c; if (b == "") Small(a, a.Length > 1 ? 0 : 3, 7); else { Small(a, 0, 2); Small(b, 0, 10); } Put(); }
        Unit(Volt, "V"); Unit(Amp, "A"); Unit(Mah, "MA", "H"); Unit(MetreS, "M/", " S"); Unit(Kmh, "KM", "/H"); Unit(Metre, "M"); code = Deg; Line(5, 5, 7, 5); Put(); code = Clock; for (int i = 0; i < 24; i++) { float a = i * MathF.Tau / 24; Dot((int)MathF.Round(5.5f + 4.6f * MathF.Sin(a)), (int)MathF.Round(9 + 4.6f * MathF.Cos(a))); } Line(5.5f, 9, 5.5f, 6, .6f); Line(5.5f, 9, 8, 9, .6f); Put();
        code = Ant; Line(5.5f, 5, 5.5f, 15, .6f); Line(1, 3, 5.5f, 8, .6f); Line(10, 3, 5.5f, 8, .6f); Line(1, 3, 10, 3, .6f); Put(); code = Thr; Line(2, 14, 5.5f, 5, .7f); Line(9, 14, 5.5f, 5, .7f); Line(2, 14, 9, 14, .6f); Put(); code = Home; Line(1, 9, 5.5f, 4, .7f); Line(10, 9, 5.5f, 4, .7f); Line(3, 9, 3, 15, .6f); Line(8, 9, 8, 15, .6f); Line(3, 15, 8, 15, .6f); Put();
        return ImageTexture.CreateFromImage(g);
    }
    public override void _Ready()
    {
        Layer = -1; img = Image.CreateEmpty(Cols, Rows, false, Image.Format.R8); idx = ImageTexture.CreateFromImage(img); mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/drone/analog.gdshader") }; mat.SetShaderParameter("osd_idx", idx); mat.SetShaderParameter("osd_font", font ??= MakeFont());
        rect = new ColorRect { Material = mat, MouseFilter = Control.MouseFilterEnum.Ignore }; AddChild(rect); rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); Visible = false;
    }
    void At(int col, int row, string s) { for (int i = 0; i < s.Length; i++) if (col + i is >= 0 and < Cols && row is >= 0 and < Rows) text[row * Cols + col + i] = (byte)s[i]; }
    void Mid(int row, string s) => At((Cols - s.Length) / 2, row, s);
    static string Time(double t) => $"{(int)(t / 60)}:{t % 60:00.00}"; static char C(int code) => (char)code;
    /// <summary>One line of the display as plain text, for tests.</summary>
    public string Line(int row) { var c = new char[Cols]; for (int i = 0; i < Cols; i++) { byte b = text[row * Cols + i]; c[i] = b is >= 32 and < 91 ? (char)b : b == 0 ? ' ' : '~'; } return new string(c); }

    /// <summary>Set the camera so that it covers what the lens shows, and draw the picture.</summary>
    public void Sync(Quad q, AnalogLink link, Race race, Course course, Camera3D cam, float dt, bool analog, double flown, string warn)
    {
        var size = GetViewport().GetVisibleRect().Size; float win = size.X / Math.Max(1, size.Y), pic = q.C.B.Wide ? 16f / 9 : 4f / 3, half = Mathf.DegToRad(Math.Clamp(q.C.B.Lens, 80, 150)) / 2, tan = MathF.Tan(half) / MathF.Sqrt(1 + pic * pic); if (win < pic) tan *= pic / win; cam.Fov = Mathf.RadToDeg(2 * MathF.Atan(tan));
        mat.SetShaderParameter("window", win); mat.SetShaderParameter("picture", pic); mat.SetShaderParameter("lens", MathF.Tan(half / 2)); mat.SetShaderParameter("view_tan", new Vector2(tan * win, tan)); mat.SetShaderParameter("digital", analog ? 0f : 1f);
        seedT += dt; int f = (int)(seedT * 50); if (f != field) { field = f; mat.SetShaderParameter("seed", (float)(f % 997)); } mat.SetShaderParameter("clock", (float)(seedT % 1000)); float t = analog ? (float)link.Tear : 0; roll = t > 0.72f ? (roll + dt * (t - 0.6f) * 3.2f) % 1 : Math.Max(0, roll - dt * 3); mat.SetShaderParameter("roll", roll);
        mat.SetShaderParameter("noise", analog ? (float)link.Noise : 0f); mat.SetShaderParameter("ghost", analog ? (float)link.Ghost : 0f); mat.SetShaderParameter("tear", t); mat.SetShaderParameter("colour", analog ? (float)link.Colour : 1f); mat.SetShaderParameter("lines", analog ? (float)link.Lines : 0f);
        if ((tick += dt) < 0.066f) return; tick = 0; Draw(q, link, race, course, flown, warn); if (text.AsSpan().SequenceEqual(sent)) return; text.CopyTo(sent, 0); img.SetData(Cols, Rows, false, Image.Format.R8, text); idx.Update(img);
    }
    /// <summary>Fill the character grid. Separate from drawing so that it can be tested without a display.</summary>
    public void Draw(Quad q, AnalogLink link, Race race, Course course, double flown, string warn)
    {
        Array.Clear(text); var b = q.C.B.Bf; double cell = q.Volts / q.C.Cells; bool blink = (int)(seedT * 4) % 2 == 0; var inv = System.Globalization.CultureInfo.InvariantCulture; string N(double v, string f) => v.ToString(f, inv);
        if (b.On("osd_volt")) { int lvl = (int)Math.Clamp(Math.Ceiling((cell - 3.3) / 0.9 * 5), 0, 5); At(1, 1, $"{C(Batt + lvl)}{N(q.Volts, "0.0")}{C(Volt)}"); At(1, 2, $" {N(cell, "0.00")}{C(Volt)}"); }
        if (b.On("osd_rssi")) At(24, 1, $"{C(Ant)}{Math.Min(99, link.Rssi),3}%");
        if (b.On("osd_mah")) { At(1, 14, $"{N(q.Endless ? 0 : q.ChargeUsed * 1000, "0"),4}{C(Mah)}"); At(1, 13, $"{N(q.Amps, "0.0"),4}{C(Amp)}"); }
        if (b.On("osd_timer")) At(23, 14, $"{C(Clock)}{(int)flown / 60:00}:{(int)flown % 60:00}");
        if (b.On("osd_thr")) At(24, 13, $"{C(Thr)}{N(q.Armed ? q.Throttle * 100 : 0, "0"),3}");
        if (b.On("osd_mode")) At(13, 14, q.Now switch { FlightMode.Acro => q.T.Air ? "AIR" : "ACRO", FlightMode.Angle => "ANGL", FlightMode.Horizon => "HOR", FlightMode.AltHold => "ALTH", _ => "RESC" });
        if (b.On("osd_speed")) { At(1, 8, $"{N(q.Speed * 3.6, "0"),3}{C(Kmh)}"); At(23, 8, $"{N(Math.Max(0, q.Altitude), "0.0"),5}{C(Metre)}"); }
        if (b.On("osd_lap"))
        {
            var g = course.Gates[race.Next]; V3 d = g.C - q.Pos; double to = Math.Atan2(d.X, -d.Z) - q.Yaw; int a = (int)Math.Round(to / (2 * Math.PI) * 16); a = (a % 16 + 16) % 16; string s = $"GATE {race.Next + 1} {C(Arrow + a)}{N(d.Length, "0")}{C(Metre)}"; At(15 - s.Length / 2, 1, s);
            if (race.Running) At(11, 2, Time(race.Lap)); if (race.Last > 0 && race.Lap < 4) { Mid(4, $"LAP {race.Laps}  {Time(race.Last)}"); if (race.NewBest && blink) Mid(5, "BEST LAP"); } else if (race.Best > 0) At(22, 2, $"B{N(race.Best, "0.00")}");
        }
        if (b.On("osd_home")) { V3 d = q.Home - q.Pos; int a = (int)Math.Round((Math.Atan2(d.X, -d.Z) - q.Yaw) / (2 * Math.PI) * 16); a = (a % 16 + 16) % 16; At(1, 4, $"{C(Home)}{C(Arrow + a)}{N(Math.Sqrt(d.X * d.X + d.Z * d.Z), "0")}{C(Metre)}"); }
        if (b.On("osd_horizon"))
        {   // nine columns that lean against the picture
            V3 up = q.Att.Unrotate(V3.Up); double tilt = q.C.B.CameraTilt * M.Deg, uy = up.Y * Math.Cos(tilt) - up.Z * Math.Sin(tilt) * -1, uz = up.Z * Math.Cos(tilt) - up.Y * Math.Sin(tilt); double pitch = Math.Atan2(-uz, Math.Sqrt(uy * uy + up.X * up.X)), roll = Math.Atan2(up.X, uy);
            for (int x = -4; x <= 4; x++) { double y = 8 * 9 + 4 + x * 6 * Math.Tan(M.Clamp(roll, -1.2, 1.2)) * 1.0 + pitch * 100; int k = (int)Math.Round(y), r = (int)Math.Floor(k / 9.0); if (r is >= 3 and <= 12) text[r * Cols + 15 + x] = (byte)(Bar + (k - r * 9)); }
            text[8 * Cols + 8] = SideL; text[8 * Cols + 22] = SideR;
        }
        if (b.On("osd_cross")) { text[8 * Cols + 14] = CrossL; text[8 * Cols + 15] = CrossM; text[8 * Cols + 16] = CrossR; }
        if (warn == "" && b.On("osd_warn") && q.Armed) warn = cell < b.Get("vbat_min") ? "LAND NOW" : cell < b.Get("vbat_warn") ? "LOW BATTERY" : link.Noise > 0.55 && blink ? "WEAK VIDEO" : "";
        if (warn != "" && (blink || warn.Length > 14)) Mid(11, warn);
    }
}
