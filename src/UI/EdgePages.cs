using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using Godot; using HeliSim.Edge;
using Curve = HeliSim.Edge.Curve;
namespace HeliSim;

/// <summary>The model pages, in EdgeTX's order and words.</summary>
public partial class EdgeScreen
{
    static T Copy<T>(T a) where T : class { var c = (T)Activator.CreateInstance(typeof(T))!; foreach (var f in typeof(T).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)) { var v = f.GetValue(a); f.SetValue(c, v is Array r ? r.Clone() : v); } return c; }
    static string Pc(double v) => $"{Math.Round(v * 100) + 0.0:0}"; static string P1(int tenth) => (tenth / 10.0).ToString("0.0", CultureInfo.InvariantCulture); static string Tenths(int t) => P1(t) + " s";
    string ChName(int c) => $"CH{c}" + (M.Outputs[c - 1].Name is { Length: > 0 } n ? " " + n : ""); string InName(int i) => $"I{i}" + (M.InputNames[i - 1] is { Length: > 0 } n ? " " + n : "");
    int sel; // line the soft keys act on
    EdgeLine Row(float[] tabs, int i, Func<string[]> read, Action enter) => Add(new EdgeLine(tabs, 18, 26) { Read = read, Enter = enter, Bold = 0, OnFocus = () => { sel = i; variable = null; } });
    void Header(float[] tabs, params string[] t) => pane.AddChild(new EdgeLine(tabs, 16, 22) { FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, Read = () => t, Tint = Lcd.Faded });
    EdgeLine Plain(Func<string> s) => Add(new EdgeLine(new[] { 0f }, 18, 25) { Read = () => new[] { s() } });
    EdgeLine Still(Func<string> s) { var l = Plain(s); l.FocusMode = FocusModeEnum.None; l.MouseFilter = MouseFilterEnum.Ignore; return l; }
    void Say(string msg) { message = msg != "" ? msg : storeError; storeError = ""; Touch(); Rebuild(); message = ""; }

    // ---- models
    void ModelsPage()
    {
        var all = ModelList(); for (int i = 0; i < all.Count; i++) { var m = all[i]; Row(new[] { 0f, 330 }, i, () => new[] { m.current ? M.Name : m.name, m.current ? "Selected" : "" }, () => { LoadModel(m.id); Say(""); }); }
        SoftKey("Select", Key.Enter, () => { if (sel < all.Count) { LoadModel(all[sel].id); Say(""); } }); SoftKey("New", Key.N, PickTemplate); SoftKey("Copy", Key.C, () => { if (sel < all.Count) { DuplicateModel(all[sel].id); Say(""); } });
        SoftKey("Rename", Key.R, () => { if (sel < all.Count) Ask("Model name", all[sel].name, 15, t => { if (t != "") { RenameModel(all[sel].id, t); Say(""); } }); });
        SoftKey("Delete", Key.Delete, () => { if (sel >= all.Count) return; if (all.Count == 1) { Say("This is the only model. Make another before deleting it."); return; } var m = all[sel]; Confirm($"Delete {m.name}?", "The model is removed from the sim. This cannot be undone.", "Delete model", () => { DeleteModel(m.id); Say(""); }); });
        SoftKey("Import", Key.I, ImportDialog); foot.Text = "Import reads a model file from your radio's SD card, such as MODELS/model01.yml. Your radio is not changed.";
    }
    static readonly (string name, string about, Func<EdgeModel> make)[] Templates =
    {
        ("Flybarless", "Normal, idle-up 1 and idle-up 2 with their own throttle and pitch curves. SF is throttle hold, SB picks the mode, SH is rescue.", EdgeModels.Flybarless),
        ("Beginner", "One flight mode with soft sticks and gentle pitch. SF is throttle hold, SH is rescue.", EdgeModels.Beginner),
        ("Empty", "No inputs or mixes. Every channel stays at zero until you add them.", () => new EdgeModel { Name = "New model" }),
    };
    void PickTemplate()
    {
        var v = V(4); LcdButton? first = null; foreach (var t in Templates) { var b = new LcdButton(t.name, () => { CloseOverlay(true); NewModel(t.make()); Say(""); }, false, 21); v.AddChild(b); first ??= b; v.AddChild(Margin(12, 0, 8, 8).With(m => m.AddChild(Lcd.Text(t.about, 18, false, Lcd.Faded, true)))); }
        Cover("New model from", v); first?.GrabFocus();
    }
    FileDialog? dialog;
    void ImportDialog()
    {
        var d = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenFile, Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = true, Title = "Choose a model from your radio's SD card", Filters = new[] { "*.yml,*.yaml;EdgeTX model" } }; AddChild(d); d.FileSelected += p => { d.QueueFree(); ImportFile(p); }; d.Canceled += d.QueueFree; d.PopupCentered(new Vector2I(900, 560)); dialog = d;
    }
    /// <summary>Reads a radio's model file and shows what the sim could and could not use.</summary>
    public void ImportFile(string path)
    {
        string text; try { if (new System.IO.FileInfo(path).Length > 1 << 20) { Say("That file is too big to be a model."); return; } text = System.IO.File.ReadAllText(path); } catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException) { Say($"Could not read that file: {e.Message}"); return; }
        ModelList(); var r = EdgeYaml.Read(text); if (!r.Ok || r.Model == null) { Go(Page.Models); Say("Nothing was imported. " + r.Error); return; } NewModel(r.Model); Go(Page.Models);
        Open(() =>
        {
            title.Text = $"Imported {M.Name}"; void Part(string head, List<string> l, string none) { Heading($"{head} ({l.Count})"); foreach (var s in l) Add(new EdgeLine(new[] { 0f }, 18, 25) { Read = () => new[] { s }, TooltipText = s }); if (l.Count == 0) Note(none); }
            Part("Working in the sim", r.Applied, "Nothing in this file could be used."); if (r.Changed.Count > 0) Part("Adapted", r.Changed, ""); Part("Left out", r.Ignored, "Nothing was left out."); foot.Text = "Your own file is unchanged. Check directions and curves here before you fly.";
        });
    }

    // ---- model setup
    void SetupPage()
    {
        Named("Model name", () => M.Name, t => { if (t != "") M.Name = t; }, 15);
        Heading("Timers"); for (int i = 0; i < 3; i++) { int k = i; Field($"Timer {k + 1}", () => { var t = M.Timers[k]; return t.Mode == TimerMode.Off ? "Off" : $"{Clock(R.TimerValue(k))}  {(t.Name == "" ? TimerWords(t.Mode) : t.Name)}"; }, null, () => Open(() => TimerPage(k))); }
        Heading("Throttle and trims"); Choice("Throttle source", () => M.ThrottleSource, s => M.ThrottleSource = s, new[] { "Thr", "S1", "S2" }.Concat(Enumerable.Range(1, 32).Select(c => "CH" + c)).ToArray(), s => Lab(s)); Toggle("Throttle reversed", () => M.ThrottleReversed, v => M.ThrottleReversed = v); Toggle("Throttle trim, idle only", () => M.ThrottleTrimIdleOnly, v => M.ThrottleTrimIdleOnly = v); Toggle("Extended trims", () => M.ExtendedTrims, v => M.ExtendedTrims = v); Toggle("Extended limits, to 150%", () => M.ExtendedLimits, v => M.ExtendedLimits = v);
        Field("Trims", () => "Set all to zero", null, () => { foreach (var f in M.FlightModes) for (int t = 0; t < 4; t++) f.Trims[t].Value = 0; Touch(); });
        Heading("Receiver channels"); Note("The channel the flight controller reads for each function. Leave these unless your model uses another order."); var x = R.Map;
        void Ch(string l, Func<int> get, Action<int> set) => Field(l, () => ChName(get()), d => set(Math.Clamp(get() + d, 1, 32))); Ch("Aileron", () => x.Ail, v => x.Ail = v); Ch("Elevator", () => x.Ele, v => x.Ele = v); Ch("Throttle", () => x.Thr, v => x.Thr = v); Ch("Rudder", () => x.Rud, v => x.Rud = v); Ch("Tail gain", () => x.Gain, v => x.Gain = v); Ch("Collective pitch", () => x.Col, v => x.Col = v); Ch("Bank", () => x.Bank, v => x.Bank = v); Ch("Rescue", () => x.Rescue, v => x.Rescue = v);
    }
    static string TimerWords(TimerMode m) => m switch { TimerMode.Off => "Off", TimerMode.On => "Always", TimerMode.Start => "From switch", TimerMode.Throttle => "Throttle up", TimerMode.ThrottlePercent => "Throttle %", _ => "From first throttle" };
    void TimerPage(int k)
    {
        var t = M.Timers[k]; title.Text = $"Timer {k + 1}"; Named("Name", () => t.Name, s => t.Name = s, 8); Choice("Mode", () => t.Mode, m => t.Mode = m, Enum.GetValues<TimerMode>(), TimerWords); Switch("Switch", () => t.Switch, s => t.Switch = s); Field("Start", () => t.Start == 0 ? "Counts up" : "Down from " + Clock(t.Start), d => t.Start = Math.Clamp(t.Start + d * 5, 0, 5999), null, s => { if (Parse(s, out double v)) t.Start = (int)Math.Clamp(v, 0, 5999); });
        Toggle("Minute call", () => t.MinuteBeep, v => t.MinuteBeep = v); Choice("Countdown", () => t.Countdown, v => t.Countdown = v, new[] { 0, 1, 2, 3 }, v => new[] { "Silent", "Beeps", "Voice", "Haptic" }[Math.Clamp(v, 0, 3)]); Toggle("Persistent", () => t.Persistent, v => t.Persistent = v); Field("Now", () => Clock(R.TimerValue(k)), null, () => R.ResetTimer(k)); foot.Text = "Enter on Now resets the timer. Beeps, voice and haptic are kept but not played.";
    }

    // ---- heli setup: throttle and pitch curves for each flight mode, side by side
    const int HoldTab = 9;
    void HeliPage()
    {
        mode = Math.Clamp(mode, 0, HoldTab); if (mode == HoldTab && HoldLine(R.Map.Col) == null || mode is > 0 and < 9 && !Used(mode)) mode = 0; var row = H(4); pane.AddChild(row);
        for (int i = 0; i <= HoldTab; i++) { int k = i; if (i is > 0 and < 9 ? !Used(i) : i == HoldTab && HoldLine(R.Map.Col) == null) continue; var b = new LcdButton("", () => { mode = k; Rebuild(); }, true, 19) { Mark = i == mode }; row.AddChild(b); live.Add(() => { bool now = k == HoldTab ? R.SwitchOn(HoldLine(R.Map.Col)?.Switch ?? "!ON") : R.FlightMode == k; string t = (k == HoldTab ? "Throttle hold" : $"FM{k} {M.FlightModes[k].Name}".Trim()) + (now ? " ●" : ""); if (b.Text != t) b.Text = t; }); }
        var h = H(8); h.CustomMinimumSize = new Vector2(0, 336); pane.AddChild(Lcd.Gap(6)); pane.AddChild(h); EdgeGraph? cur = null;
        EdgeGraph? A(string name, int ch, bool from0)
        {
            var box = V(2); box.SizeFlagsHorizontal = SizeFlags.ExpandFill; h.AddChild(box); int c = CurveFor(ch, mode); if (c == 0)
            {
                box.AddChild(Lcd.Text($"{name}, {ChName(ch)}", 19, true)); if (mode == HoldTab) { box.AddChild(Lcd.Text("Throttle hold cuts the motor, so there is no curve.", 18, false, Lcd.Faded, true)); return null; }
                box.AddChild(Lcd.Text($"This flight mode has no {name.ToLowerInvariant()} curve.", 18, false, Lcd.Faded, true)); box.AddChild(new LcdButton("Give it one", () => { OwnCurve(ch, mode); Say(message); }, true, 19)); return null;
            }
            var gr = Graph(c - 1, CurveInput(c - 1)); gr.Title = $"{name}   {CurveName(c)}"; gr.From0 = from0; gr.SizeFlagsVertical = SizeFlags.ExpandFill; box.AddChild(gr); gr.FocusEntered += () => cur = gr;
            var shared = mode == HoldTab ? new() : Enumerable.Range(0, 9).Where(m => m != mode && (m == 0 || Used(m)) && CurveFor(ch, m) == c).Select(m => "FM" + m).ToList(); var low = new MarginContainer { CustomMinimumSize = new Vector2(0, 30) }; box.AddChild(low); if (shared.Count > 0) low.AddChild(Soft($"Same as {string.Join(", ", shared)}. Separate it", () => { OwnCurve(ch, mode); Say(message); }, 17)); return gr;
        }
        var th = A("Throttle", R.Map.Thr, true); var pi = A("Pitch", R.Map.Col, false); cur = pi ?? th;
        void All(Func<int, int, int, int> f, EdgeGraph? to = null) { to ??= cur; if (to == null) return; var p = to.Points(); int y = (int)p[Math.Min(to.Sel, p.Length - 1)].Y; for (int i = 0; i < p.Length; i++) to.Move!(i, new Vector2(p[i].X, f(i, p.Length, y))); }
        SoftKey("Flat at this point", Key.F, () => All((_, _, y) => y)); SoftKey("Straight line", Key.S, () => All((i, n, _) => (int)Math.Round(-100 + 200.0 * i / (n - 1)))); if (th != null) SoftKey("Throttle in a V", Key.X, () => All((i, n, _) => (int)Math.Round(40 + 60 * Math.Abs(2.0 * i / (n - 1) - 1)), th));
        Heading("Swash mixing in the radio"); Choice("Swash type", () => M.Swash.Type, v => M.Swash.Type = v, Enum.GetValues<SwashType>(), v => v == SwashType.None ? "Off" : v.ToString().Replace("Deg", "").Replace("X", "x") + "°", true);
        if (M.Swash.Type == SwashType.None) { foot.Text = "Drag points, or pick one with ← → and move it with ↑ ↓. Swash mixing stays off with a flybarless unit."; return; }
        foot.Text = "The flybarless unit mixes the swash itself. Turn this off unless you know you need CYC1 to CYC3."; var s = M.Swash; Number("Ring", () => s.Ring, v => s.Ring = v, 0, 100); Source("Collective from", () => s.Collective, v => s.Collective = v); Number("Collective weight", () => s.CollectiveWeight, v => s.CollectiveWeight = v, -100, 100, "%"); Source("Aileron from", () => s.Aileron, v => s.Aileron = v); Number("Aileron weight", () => s.AileronWeight, v => s.AileronWeight = v, -100, 100, "%"); Source("Elevator from", () => s.Elevator, v => s.Elevator = v); Number("Elevator weight", () => s.ElevatorWeight, v => s.ElevatorWeight = v, -100, 100, "%");
    }
    bool Used(int fm) => M.FlightModes[fm].Switch != ""; static bool On(int off, int fm) => (off >> fm & 1) == 0; static bool Custom(CurveRef c) => c.Type == CurveRefType.Custom && !c.Value.IsSource && c.Value.Value > 0;
    MixLine? HoldLine(int ch) => M.Mixes.FirstOrDefault(m => m.Channel == ch && m.Switch != "" && Custom(m.Curve));
    MixLine? ModeLine(int ch, int fm) => M.Mixes.FirstOrDefault(m => m.Channel == ch && m.Switch == "" && On(m.FlightModesOff, fm) && Custom(m.Curve));
    /// <summary>The curve (1-based) that shapes a channel in a flight mode, in its mixes or in the input feeding them. 0 = none.</summary>
    int CurveFor(int ch, int fm)
    {
        if (fm == HoldTab) return HoldLine(ch)?.Curve.Value.Value ?? 0; if (ModeLine(ch, fm) is { } hit) return hit.Curve.Value.Value;
        foreach (var m in M.Mixes) if (m.Channel == ch && m.Switch == "" && On(m.FlightModesOff, fm) && m.Source.StartsWith('I') && int.TryParse(m.Source.AsSpan(1), out int i)) { var n = M.Inputs.FirstOrDefault(x => x.Input == i && On(x.FlightModesOff, fm) && Custom(x.Curve)); if (n != null) return n.Curve.Value.Value; } return 0;
    }
    void OwnCurve(int ch, int fm)
    {
        int free = Array.FindIndex(M.Curves, c => c.IsEmpty); if (free < 0 || M.Mixes.Count >= 64) { message = free < 0 ? "All 32 curves are in use." : "All 64 mix lines are in use."; return; }
        int now = CurveFor(ch, fm); var line = ModeLine(ch, fm); var src = now > 0 ? Copy(M.Curves[now - 1]) : ch == R.Map.Thr ? new Curve("", 40, 40, 40, 40, 40) : new Curve("", -100, -50, 0, 50, 100); src.Name = (ch == R.Map.Thr ? "TH" : "PT") + fm; M.Curves[free] = src;
        var stick = M.Mixes.FirstOrDefault(m => m.Channel == ch && m.Switch == "" && m.Source != "MAX" && m.Source != "MIN")?.Source ?? "Thr"; var add = line != null ? Copy(line) : new MixLine { Source = stick }; add.Channel = ch; add.Curve = new CurveRef(CurveRefType.Custom, free + 1); add.FlightModesOff = 0x1ff & ~(1 << fm);
        if (line != null) line.FlightModesOff |= 1 << fm; else foreach (var m in M.Mixes) if (m.Channel == ch && m.Switch == "" && m.Multiplex == Multiplex.Add) m.FlightModesOff |= 1 << fm;
        int at = M.Mixes.FindIndex(m => m.Channel >= ch); M.Mixes.Insert(at < 0 ? M.Mixes.Count : at, add); // ahead of the hold line, which replaces it
    }

    // ---- flight modes
    void ModesPage()
    {
        float[] t = { 0, 74, 190, 280, 400, 480 }; Header(t, "", "Name", "Switch", "Trims", "Fade in", "Fade out");
        for (int i = 0; i < 9; i++) { int k = i; var f = M.FlightModes[k]; string Tr(int n) { var x = f.Trims[n]; return x.Off ? "-" : x.UseMode == k ? ":" + k : (x.Add ? "+" : "=") + x.UseMode; } var l = Row(t, k, () => new[] { $"FM{k}" + (R.FlightMode == k ? " ●" : ""), f.Name, k == 0 ? "Default" : Lab(f.Switch), string.Join(" ", Enumerable.Range(0, 4).Select(Tr)), Tenths(f.FadeIn), Tenths(f.FadeOut) }, () => Open(() => ModePage(k))); l.Active = () => k == 0 || f.Switch != ""; }
        SoftKey("Edit", Key.Enter, () => Open(() => ModePage(sel))); foot.Text = "The lowest numbered mode whose switch is on wins. FM0 runs when none is. ● is on now.";
    }
    void ModePage(int k)
    {
        k = Math.Clamp(k, 0, 8); var f = M.FlightModes[k]; title.Text = $"Flight mode {k}"; Named("Name", () => f.Name, s => f.Name = s, 10); if (k > 0) Switch("Switch", () => f.Switch, s => f.Switch = s); Number("Fade in", () => f.FadeIn, v => f.FadeIn = v, 0, 250, " s", 0.1); Number("Fade out", () => f.FadeOut, v => f.FadeOut = v, 0, 250, " s", 0.1); Heading("Trims");
        for (int i = 0; i < 4; i++)
        {
            int n = i; var opts = new List<(int m, bool add, bool off)> { (k, false, true), (k, false, false) }; for (int m = 0; m < 9; m++) if (m != k) { opts.Add((m, false, false)); opts.Add((m, true, false)); }
            Field($"{EdgeNames.Sticks[n]} trim", () => { var x = f.Trims[n]; return x.Off ? "Off" : x.UseMode == k ? "Its own" : x.Add ? $"FM{x.UseMode} plus its own" : $"Same as FM{x.UseMode}"; }, d => { ref var x = ref f.Trims[n]; int at = Math.Max(0, opts.IndexOf(x.Off ? (k, false, true) : (x.UseMode, x.UseMode != k && x.Add, false))); var o = opts[((at + d) % opts.Count + opts.Count) % opts.Count]; x.Off = o.off; x.UseMode = o.m; x.Add = o.add; });
            Number($"{EdgeNames.Sticks[n]} trim value", () => f.Trims[n].Value, v => f.Trims[n].Value = v, -TrimMax, TrimMax);
        }
    }

    // ---- inputs and mixes
    static readonly string[] Ops = { "+=", "*=", ":=" };
    void ListKeys<T>(List<T> list, Func<T, int> id, Action<T, int> setId, Action<int> edit, Action add) where T : class
    {
        SoftKey("Edit", Key.Enter, () => { if (sel < list.Count) edit(sel); }); SoftKey("Add", Key.A, () => { if (Room(list.Count)) add(); }); SoftKey("Copy", Key.C, () => { if (sel < list.Count && Room(list.Count)) { list.Insert(sel + 1, Copy(list[sel])); Moved(sel + 1); } });
        SoftKey("Up", Key.Up, () => Shift(-1), true); SoftKey("Down", Key.Down, () => Shift(1), true); SoftKey("Delete", Key.Delete, () => { if (sel < list.Count) { list.RemoveAt(sel); Moved(Math.Min(sel, list.Count - 1)); } });
        void Shift(int d)
        {   // past its neighbours it changes channel, as on the radio
            if (sel >= list.Count) return; var x = list[sel]; int j = sel + d; if (j >= 0 && j < list.Count && id(list[j]) == id(x)) { (list[sel], list[j]) = (list[j], list[sel]); Moved(j); } else { int n = id(x) + d; if (n < 1 || n > 32) return; setId(x, n); Moved(sel); }
        }
    }
    void Moved(int to) { Touch(); Rebuild(false); if (to >= 0) FocusLine(to); }
    bool Room(int n) { if (n < 64) return true; Say("All 64 lines are in use."); return false; }

    void InputsPage()
    {
        float[] t = { 0, 88, 156, 250, 320, 420, 520 }; Header(t, "", "Weight", "Source", "Switch", "Curve", "Modes", "Now"); int last = 0, n = 0;
        foreach (var x in M.Inputs) { int k = n++; bool first = x.Input != last; last = x.Input; var l = Row(t, k, () => new[] { first ? InName(x.Input) : "", Short(x.Weight), Lab(x.Source) + (x.Side == InputSide.Positive ? " >0" : x.Side == InputSide.Negative ? " <0" : ""), x.Switch == "" ? "" : Lab(x.Switch), RefText(x.Curve), x.FlightModesOff == 0 ? "" : MaskText(x.FlightModesOff), first ? Pc(R.SourceValue("I" + x.Input)) : "" }, () => Open(() => InputPage(x))); l.Active = () => R.ActiveInputs[k]; }
        if (M.Inputs.Count == 0) Note("No inputs yet. Mixes can also read the sticks directly.");
        ListKeys(M.Inputs, x => x.Input, (x, i) => x.Input = i, i => { var x = M.Inputs[i]; Open(() => InputPage(x)); }, () => { int i = Enumerable.Range(1, 32).FirstOrDefault(i => !M.Inputs.Exists(x => x.Input == i), 1); var x = new InputLine { Input = i, Source = "Ail" }; M.Inputs.Add(x); SortLines(); Moved(M.Inputs.IndexOf(x)); Open(() => InputPage(x)); }); foot.Text = "Pale lines are not in use right now, because of their switch or flight mode.";
    }
    void SortLines() { void S<T>(List<T> l, Func<T, int> by) { var o = l.OrderBy(by).ToList(); l.Clear(); l.AddRange(o); } S(M.Inputs, x => x.Input); S(M.Mixes, x => x.Channel); }
    void InputPage(InputLine x)
    {
        title.Text = "Input " + InName(x.Input); Beside(() => x.Source, () => x.Curve, () => x.Weight, () => x.Offset); Named("Input name", () => M.InputNames[x.Input - 1], s => M.InputNames[x.Input - 1] = s, 4); Named("Line name", () => x.Name, s => x.Name = s, 6); Source("Source", () => x.Source, s => x.Source = s); Value("Weight", () => x.Weight, v => x.Weight = v, -100, 100); Value("Offset", () => x.Offset, v => x.Offset = v, -100, 100); Switch("Switch", () => x.Switch, s => x.Switch = s); CurveFields(() => x.Curve, c => x.Curve = c); ModesOff(() => x.FlightModesOff, v => x.FlightModesOff = v);
        Choice("Side", () => x.Side, v => x.Side = v, new[] { InputSide.Both, InputSide.Positive, InputSide.Negative }, v => v switch { InputSide.Both => "Whole stick", InputSide.Positive => "x > 0", InputSide.Negative => "x < 0", _ => "Off" }); Choice("Trim", () => x.Trim, v => x.Trim = v, new[] { "ON", "OFF" }.Concat(EdgeNames.Trims).ToArray(), v => v == "ON" ? "The stick's own" : v == "OFF" ? "Off" : v); foot.Text = "Type a number, or use ← →. V swaps a number for a global variable.";
    }
    void MixesPage()
    {
        float[] t = { 0, 100, 132, 200, 296, 366, 466, 540 }; Header(t, "", "", "Weight", "Source", "Switch", "Curve", "Modes", "Now"); int last = 0, n = 0;
        foreach (var x in M.Mixes) { int k = n++; bool first = x.Channel != last; last = x.Channel; var l = Row(t, k, () => new[] { first ? ChName(x.Channel) : "", first ? "" : Ops[(int)x.Multiplex], Short(x.Weight), Lab(x.Source), x.Switch == "" ? "" : Lab(x.Switch), RefText(x.Curve), x.FlightModesOff == 0 ? "" : MaskText(x.FlightModesOff), first ? Pc(R.Mixes[x.Channel - 1]) : "" }, () => Open(() => MixPage(x))); l.Active = () => R.ActiveMixes[k]; }
        if (M.Mixes.Count == 0) Note("No mixes yet. Without one, a channel stays at zero.");
        ListKeys(M.Mixes, x => x.Channel, (x, c) => x.Channel = c, i => { var x = M.Mixes[i]; Open(() => MixPage(x)); }, () => { int c = sel < M.Mixes.Count ? M.Mixes[sel].Channel : 1; var x = new MixLine { Channel = c, Source = "Ail" }; M.Mixes.Insert(Math.Min(sel + 1, M.Mixes.Count), x); SortLines(); Moved(M.Mixes.IndexOf(x)); Open(() => MixPage(x)); }); foot.Text = "Pale lines are not in use right now, because of their switch or flight mode.";
    }
    void MixPage(MixLine x)
    {
        title.Text = "Mix " + ChName(x.Channel); Beside(() => x.Source, () => x.Curve, () => x.Weight, () => x.Offset); Field("Channel", () => ChName(x.Channel), d => { x.Channel = Math.Clamp(x.Channel + d, 1, 32); SortLines(); title.Text = "Mix " + ChName(x.Channel); }); Named("Name", () => x.Name, s => x.Name = s, 6); Source("Source", () => x.Source, s => x.Source = s); Value("Weight", () => x.Weight, v => x.Weight = v, -500, 500); Value("Offset", () => x.Offset, v => x.Offset = v, -500, 500); Toggle("Trim", () => x.IncludeTrim, v => x.IncludeTrim = v); CurveFields(() => x.Curve, c => x.Curve = c); ModesOff(() => x.FlightModesOff, v => x.FlightModesOff = v); Switch("Switch", () => x.Switch, s => x.Switch = s);
        Choice("Multiplex", () => x.Multiplex, v => x.Multiplex = v, Enum.GetValues<Multiplex>(), v => $"{v}  {Ops[(int)v]}"); double D(bool fine) => fine ? 0.01 : 0.1; Number("Delay up", () => x.DelayUp, v => x.DelayUp = v, 0, 250, " s", D(x.DelayFine)); Number("Delay down", () => x.DelayDown, v => x.DelayDown = v, 0, 250, " s", D(x.DelayFine)); Number("Slow up", () => x.SlowUp, v => x.SlowUp = v, 0, 250, " s", D(x.SlowFine)); Number("Slow down", () => x.SlowDown, v => x.SlowDown = v, 0, 250, " s", D(x.SlowFine)); foot.Text = "Type a number, or use ← →. V swaps a number for a global variable.";
    }
    /// <summary>The resulting line, drawn above the settings that shape it.</summary>
    void Beside(Func<string> source, Func<CurveRef> curve, Func<Num> weight, Func<Num> offset)
    {
        var gr = new EdgeGraph { FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 150), Eval = x => Preview(curve(), x) * Val(weight()) / 100 + Val(offset()), Live = () => source() == "" ? 0 : R.SourceValue(source()) * 100 }; pane.AddChild(gr); live.Add(gr.Sync);
    }

    // ---- outputs
    void OutputsPage()
    {
        float[] t = { 0, 100, 166, 230, 294, 340, 410 }; Header(t, "", "Subtrim", "Min", "Max", "Dir", "Curve", "Now"); for (int i = 0; i < 32; i++) { int k = i; var l = Row(t, k, () => { var o = M.Outputs[k]; return new[] { ChName(k + 1), P1(o.Subtrim), P1(o.Min), P1(o.Max), o.Reverse ? "INV" : "---", o.Curve == 0 ? "" : CurveName(o.Curve), Pc(R.Channels[k]) }; }, () => Open(() => OutputPage(k))); l.Bar = () => R.Channels[k]; l.Active = () => M.Mixes.Exists(m => m.Channel == k + 1); }
        SoftKey("Edit", Key.Enter, () => Open(() => OutputPage(sel))); SoftKey("Reverse", Key.R, () => { M.Outputs[sel].Reverse ^= true; Touch(); }); SoftKey("Reset", Key.Delete, () => { M.Outputs[sel] = new OutputLine { Name = M.Outputs[sel].Name }; Moved(sel); }); foot.Text = "Leave travel at -100 and 100 and subtrim at 0. The flybarless unit does its own travel and centring.";
    }
    void OutputPage(int k)
    {
        k = Math.Clamp(k, 0, 31); var o = M.Outputs[k]; int lim = M.ExtendedLimits ? 1500 : 1000; title.Text = "Output " + ChName(k + 1); Named("Name", () => o.Name, s => o.Name = s, 6); Number("Subtrim", () => o.Subtrim, v => o.Subtrim = v, -1000, 1000, "%", 0.1, 5); Number("Min", () => o.Min, v => o.Min = v, -lim, 0, "%", 0.1, 5); Number("Max", () => o.Max, v => o.Max = v, 0, lim, "%", 0.1, 5); Field("Direction", () => o.Reverse ? "Inverted" : "Normal", _ => o.Reverse ^= true); Field("Curve", () => CurveName(o.Curve), d => o.Curve = Math.Clamp(o.Curve + d, -32, 32)); Number("PPM centre", () => o.PpmCenter, v => o.PpmCenter = v, -500, 500, " µs"); Field("Subtrim mode", () => o.Symmetrical ? "Symmetrical" : "Centre only", _ => o.Symmetrical ^= true);
        var l = Add(new EdgeLine(FormTabs) { FocusMode = FocusModeEnum.None, Read = () => new[] { "Output now", Pc(R.Channels[k]) }, Bar = () => R.Channels[k] }); foot.Text = "PPM centre is kept with the model but does nothing in the sim.";
    }

    // ---- curves
    EdgeGraph Graph(int c, Func<double>? input)
    {
        var gr = new EdgeGraph { CustomMinimumSize = new Vector2(0, 220), SizeFlagsHorizontal = SizeFlags.ExpandFill }; Curve C() => M.Curves[c]; gr.Points = () => Points(C()); gr.Move = (i, p) => { var k = C(); if (i >= k.Y.Length) return; k.Y[i] = (int)p.Y; if (k.X is { } x && i > 0 && i < k.Y.Length - 1 && i < x.Length) x[i] = (int)p.X; Touch(); }; gr.FreeX = C().X != null; gr.Eval = x => CurveAt(C(), x); gr.Live = input; live.Add(gr.Sync); return gr;
    }
    static Vector2[] Points(Curve c) { int n = c.Y.Length; var p = new Vector2[n]; for (int i = 0; i < n; i++) p[i] = new(c.X is { } x && i > 0 && i < n - 1 && x.Length == n ? x[i] : -100 + 200f * i / (n - 1), c.Y[i]); return p; }
    /// <summary>Curve value in percent, for drawing. The radio's own integer version runs in EdgeRadio.</summary>
    static double CurveAt(Curve c, double x)
    {
        var p = Points(c); int n = p.Length; if (n < 2) return n == 1 ? p[0].Y : x; x = Math.Clamp(x, -100, 100); int i = 0; while (i < n - 2 && x > p[i + 1].X) i++; double w = Math.Max(1e-3, p[i + 1].X - p[i].X), t = (x - p[i].X) / w; if (!c.Smooth) return p[i].Y + (p[i + 1].Y - p[i].Y) * t;
        double S(int a) => (p[a + 1].Y - p[a].Y) / Math.Max(1e-3, p[a + 1].X - p[a].X); double T(int a) { if (a == 0) return S(0); if (a == n - 1) return S(n - 2); double l = S(a - 1), r = S(a); if (l * r <= 0) return 0; double m = (l + r) / 2, lim = 3 * Math.Min(Math.Abs(l), Math.Abs(r)); return Math.Clamp(m, -lim, lim); }
        double t2 = t * t, t3 = t2 * t; return (2 * t3 - 3 * t2 + 1) * p[i].Y + (t3 - 2 * t2 + t) * w * T(i) + (3 * t2 - 2 * t3) * p[i + 1].Y + (t3 - t2) * w * T(i + 1);
    }
    /// <summary>What feeds this curve now, for the live cross.</summary>
    Func<double>? CurveInput(int c) { bool Uses(CurveRef r) => Custom(r) && r.Value.Value == c + 1; string s = M.Mixes.FirstOrDefault(m => Uses(m.Curve))?.Source ?? M.Inputs.FirstOrDefault(i => Uses(i.Curve))?.Source ?? ""; return s == "" ? null : () => R.SourceValue(s) * 100; }
    string UsedBy(int k) { bool U(CurveRef r) => r.Type == CurveRefType.Custom && !r.Value.IsSource && Math.Abs(r.Value.Value) == k + 1; return string.Join(", ", M.Mixes.Where(m => U(m.Curve)).Select(m => "CH" + m.Channel).Concat(M.Inputs.Where(m => U(m.Curve)).Select(m => "I" + m.Input)).Concat(M.Outputs.Select((o, j) => (o, j)).Where(o => Math.Abs(o.o.Curve) == k + 1).Select(o => $"CH{o.j + 1} output")).Distinct()); }
    void CurvesPage()
    {
        float[] t = { 0, 60, 170, 330 }; Header(t, "", "Name", "Points", "Used by"); for (int i = 0; i < 32; i++) { int k = i; string used = UsedBy(k); var l = Row(t, k, () => { var c = M.Curves[k]; return new[] { $"CV{k + 1}", c.Name, c.IsEmpty ? "" : $"{c.Y.Length}{(c.X != null ? ", custom x" : "")}{(c.Smooth ? ", smooth" : "")}", used }; }, () => Open(() => CurvePage(k))); l.Active = () => !M.Curves[k].IsEmpty; }
        SoftKey("Edit", Key.Enter, () => Open(() => CurvePage(sel))); SoftKey("Mirror", Key.M, () => { var y = M.Curves[sel].Y; for (int i = 0; i < y.Length; i++) y[i] = -y[i]; Touch(); }); SoftKey("Clear", Key.Delete, () => { M.Curves[sel] = new Curve(); Moved(sel); });
    }
    void CurvePage(int k)
    {
        k = Math.Clamp(k, 0, 31); title.Text = $"Curve {k + 1}"; var gr = Graph(k, CurveInput(k)); pane.AddChild(gr); Named("Name", () => M.Curves[k].Name, s => M.Curves[k].Name = s, 3); Toggle("Smooth", () => M.Curves[k].Smooth, v => M.Curves[k].Smooth = v);
        Field("Points", () => M.Curves[k].Y.Length.ToString(), d => { int all = M.Curves.Sum(c => c.Y.Length); if (d > 0 && all + d > EdgeModel.MaxCurvePoints) return; Resample(M.Curves[k], Math.Clamp(M.Curves[k].Y.Length + d, 2, 17)); CallDeferred(MethodName.RebuildKeep); }); Field("Type", () => M.Curves[k].X == null ? "Standard" : "Custom x", _ => { var c = M.Curves[k]; c.X = c.X != null ? null : Points(c).Select(p => (int)MathF.Round(p.X)).ToArray(); CallDeferred(MethodName.RebuildKeep); });
        for (int i = 0; i < M.Curves[k].Y.Length; i++) { int n = i; if (M.Curves[k].X != null && n > 0 && n < M.Curves[k].Y.Length - 1) Field($"Point {n + 1}, in", () => M.Curves[k].X![n].ToString(), d => { var x = M.Curves[k].X!; x[n] = Math.Clamp(x[n] + d, x[n - 1] + 1, x[n + 1] - 1); }); Number($"Point {n + 1}, out", () => M.Curves[k].Y[n], v => M.Curves[k].Y[n] = v, -100, 100); } foot.Text = "Drag a point, or pick it with ← → and move it with ↑ ↓. Shift moves faster." + (gr.FreeX ? " Comma and full stop move it sideways." : "");
    }
    static void Resample(Curve c, int n) { var old = Copy(c); c.Y = Enumerable.Range(0, n).Select(i => (int)Math.Round(CurveAt(old, -100 + 200.0 * i / (n - 1)))).ToArray(); if (c.X != null) c.X = Enumerable.Range(0, n).Select(i => (int)Math.Round(-100 + 200.0 * i / (n - 1))).ToArray(); }

    // ---- global variables
    static string Gv(int v, int k, GVar g) => v > 1024 ? "FM" + (v - 1025 >= k ? v - 1024 : v - 1025) : (g.OneDecimal ? P1(v) : v.ToString()) + (g.Percent ? "%" : "");
    void GVarsPage()
    {
        float[] t = { 0, 90, 146, 202, 258, 314, 370, 426, 482, 538 }; Header(t, new[] { "" }.Concat(Enumerable.Range(0, 9).Select(i => "FM" + i)).ToArray()); for (int i = 0; i < 9; i++) { int k = i; Row(t, k, () => new[] { $"GV{k + 1} {M.GVars[k].Name}" }.Concat(Enumerable.Range(0, 9).Select(m => Gv(M.FlightModes[m].GVars[k], m, M.GVars[k]))).ToArray(), () => Open(() => GVarPage(k))); }
        SoftKey("Edit", Key.Enter, () => Open(() => GVarPage(sel))); foot.Text = "Each flight mode has its own value, or uses another mode's.";
    }
    void GVarPage(int k)
    {
        k = Math.Clamp(k, 0, 8); var v = M.GVars[k]; title.Text = $"Global variable {k + 1}"; Named("Name", () => v.Name, s => v.Name = s, 3); Field("Unit", () => v.Percent ? "%" : "None", _ => v.Percent ^= true); Field("Precision", () => v.OneDecimal ? "0.0" : "0", _ => v.OneDecimal ^= true); Number("Min", () => v.Min, x => v.Min = x, -1024, 1024); Number("Max", () => v.Max, x => v.Max = x, -1024, 1024); Toggle("Popup", () => v.Popup, x => v.Popup = x); Heading("Value in each flight mode");
        for (int i = 0; i < 9; i++) { int m = i; var f = M.FlightModes[m]; int lo() => Math.Min(v.Min, v.Max); int hi() => Math.Max(v.Min, v.Max); var l = Field($"FM{m} {f.Name}", () => Gv(f.GVars[k], m, v), d => { int x = f.GVars[k]; f.GVars[k] = x > 1024 ? Math.Clamp(x + d, 1025, 1032) : Math.Clamp(x + d, lo(), hi()); }, null, s => { if (Parse(s, out double x)) f.GVars[k] = (int)Math.Clamp(Math.Round(x * (v.OneDecimal ? 10 : 1)), lo(), hi()); }); if (m > 0) l.OnFocus = () => variable = () => { f.GVars[k] = f.GVars[k] > 1024 ? 0 : 1025; Touch(); }; } foot.Text = "V swaps a mode between its own value and another mode's.";
    }

    // ---- logical switches
    static string Fn1(LogicFunc f) => f switch { LogicFunc.None => "---", LogicFunc.VEqual => "a=x", LogicFunc.VAlmostEqual => "a~x", LogicFunc.VGreater => "a>x", LogicFunc.VLess => "a<x", LogicFunc.AbsGreater => "|a|>x", LogicFunc.AbsLess => "|a|<x", LogicFunc.And => "AND", LogicFunc.Or => "OR", LogicFunc.Xor => "XOR", LogicFunc.Edge => "Edge", LogicFunc.Equal => "a=b", LogicFunc.Greater => "a>b", LogicFunc.Less => "a<b", LogicFunc.DiffGreater => "d≥x", LogicFunc.AbsDiffGreater => "|d|≥x", LogicFunc.Timer => "Timer", _ => "Sticky" };
    static bool IsPair(LogicFunc f) => f is LogicFunc.Equal or LogicFunc.Greater or LogicFunc.Less; static bool IsSwitches(LogicFunc f) => f is LogicFunc.And or LogicFunc.Or or LogicFunc.Xor or LogicFunc.Sticky;
    string[] LogicText(int k)
    {
        var x = M.Logical[k]; if (x.Func == LogicFunc.None) return new[] { $"L{k + 1}", "---" }; bool sw = IsSwitches(x.Func);
        string a = sw || x.Func == LogicFunc.Edge ? Lab(x.SwitchA) : x.Func == LogicFunc.Timer ? Tenths(x.TimeA) : Lab(x.SourceA), b = sw ? Lab(x.SwitchB) : IsPair(x.Func) ? Lab(x.SourceB) : x.Func == LogicFunc.Timer ? Tenths(x.TimeB) : x.Func == LogicFunc.Edge ? Tenths(x.TimeA) + (x.TimeB > 0 ? " to " + Tenths(x.TimeB) : "") : x.Value.ToString();
        return new[] { $"L{k + 1}" + (R.Logical[k] ? " ●" : ""), Fn1(x.Func), a, b, x.And == "" ? "" : Lab(x.And), x.Duration == 0 ? "" : Tenths(x.Duration), x.Delay == 0 ? "" : Tenths(x.Delay) };
    }
    void LogicalPage()
    {
        float[] t = { 0, 70, 150, 260, 370, 440, 520 }; Header(t, "", "Function", "V1", "V2", "AND", "Duration", "Delay"); int show = Math.Min(64, Array.FindLastIndex(M.Logical, l => l.Func != LogicFunc.None) + 9); for (int i = 0; i < show; i++) { int k = i; var l = Row(t, k, () => LogicText(k), () => Open(() => LogicPage(k))); l.Active = () => M.Logical[k].Func != LogicFunc.None; }
        SoftKey("Edit", Key.Enter, () => Open(() => LogicPage(sel))); SoftKey("Copy to next free", Key.C, () => { int to = Array.FindIndex(M.Logical, l => l.Func == LogicFunc.None); if (to >= 0) { M.Logical[to] = Copy(M.Logical[sel]); Moved(to); } }); SoftKey("Clear", Key.Delete, () => { M.Logical[sel] = new LogicalSwitch(); Moved(sel); }); foot.Text = "● is on now.";
    }
    void LogicPage(int k)
    {
        k = Math.Clamp(k, 0, 63); var x = M.Logical[k]; title.Text = $"Logical switch {k + 1}"; Choice("Function", () => x.Func, f => { x.Func = f; if (f == LogicFunc.Timer) { x.TimeA = Math.Max(1, x.TimeA); x.TimeB = Math.Max(1, x.TimeB); } }, Enum.GetValues<LogicFunc>(), Fn1, true); if (x.Func == LogicFunc.None) return; bool st = x.Func == LogicFunc.Sticky;
        if (IsSwitches(x.Func)) { Switch(st ? "Turns on with" : "V1", () => x.SwitchA, s => x.SwitchA = s); Switch(st ? "Turns off with" : "V2", () => x.SwitchB, s => x.SwitchB = s); } else if (x.Func == LogicFunc.Edge) { Switch("V1", () => x.SwitchA, s => x.SwitchA = s); Number("Held at least", () => x.TimeA, v => x.TimeA = v, 0, 600, " s", 0.1); Field("Held at most", () => x.TimeB == 0 ? "No limit" : x.TimeB < 0 ? "Fire at once" : Tenths(x.TimeB), d => x.TimeB = Math.Clamp(x.TimeB + d, -1, 600)); }
        else if (x.Func == LogicFunc.Timer) { Number("On for", () => x.TimeA, v => x.TimeA = v, 1, 1750, " s", 0.1); Number("Off for", () => x.TimeB, v => x.TimeB = v, 1, 1750, " s", 0.1); } else { Source("V1", () => x.SourceA, s => x.SourceA = s); if (IsPair(x.Func)) Source("V2", () => x.SourceB, s => x.SourceB = s); else Number("V2", () => x.Value, v => x.Value = v, -30000, 30000); }
        Switch("AND switch", () => x.And, s => x.And = s); Number("Duration", () => x.Duration, v => x.Duration = v, 0, 250, " s", 0.1); Number("Delay", () => x.Delay, v => x.Delay = v, 0, 250, " s", 0.1); if (st) Toggle("Persistent", () => x.Persistent, v => x.Persistent = v); Still(() => R.Logical[k] ? "Now on" : "Now off");
    }

    // ---- special functions
    static string SfName(SpecialFunc f) => f switch { SpecialFunc.OverrideChannel => "Override", SpecialFunc.AdjustGVar => "Adjust GV", SpecialFunc.ResetTimer => "Reset timer", SpecialFunc.SetTimer => "Set timer", SpecialFunc.ResetTrims => "Reset trims", SpecialFunc.InstantTrim => "Instant trim", SpecialFunc.PlaySound => "Play sound", _ => "Not in the sim" };
    string SfText(SpecialFunction x) => x.Func switch { SpecialFunc.OverrideChannel => $"CH{x.Index} to {x.Value}%", SpecialFunc.AdjustGVar => $"GV{x.Index} " + x.Adjust switch { GVarAdjust.Constant => $"= {x.Value}", GVarAdjust.Increment => (x.Value < 0 ? "" : "+") + x.Value, _ => "= " + Lab(x.Source) }, SpecialFunc.ResetTimer => $"Timer {x.Index}", SpecialFunc.SetTimer => $"Timer {x.Index} to {Clock(x.Value)}", SpecialFunc.Unsupported => x.Original, _ => "" };
    void FunctionsPage()
    {
        float[] t = { 0, 60, 150, 290, 540 }; Header(t, "", "Switch", "Function", "", "Enabled"); int n = 0; var f = M.Functions; foreach (var x in f) { int k = n++; var l = Row(t, k, () => new[] { $"SF{k + 1}", Lab(x.Switch), SfName(x.Func), SfText(x), x.Enabled ? "On" : "Off" }, () => Open(() => FunctionPage(x))); l.Active = () => x.Enabled && x.Func != SpecialFunc.Unsupported; }
        if (n == 0) Note("No special functions. Add one to override a channel, adjust a variable or reset a timer from a switch."); void Shift(int d) { int j = sel + d; if (sel < f.Count && j >= 0 && j < f.Count) { (f[sel], f[j]) = (f[j], f[sel]); Moved(j); } }
        SoftKey("Edit", Key.Enter, () => { if (sel < f.Count) { var x = f[sel]; Open(() => FunctionPage(x)); } }); SoftKey("Add", Key.A, () => { if (!Room(f.Count)) return; var x = new SpecialFunction { Func = SpecialFunc.ResetTimer }; f.Add(x); Moved(f.Count - 1); Open(() => FunctionPage(x)); }); SoftKey("Copy", Key.C, () => { if (sel < f.Count && Room(f.Count)) { f.Insert(sel + 1, Copy(f[sel])); Moved(sel + 1); } });
        SoftKey("Up", Key.Up, () => Shift(-1), true); SoftKey("Down", Key.Down, () => Shift(1), true); SoftKey("Delete", Key.Delete, () => { if (sel < f.Count) { f.RemoveAt(sel); Moved(Math.Min(sel, f.Count - 1)); } });
    }
    void FunctionPage(SpecialFunction x)
    {
        title.Text = "Special function"; Switch("Switch", () => x.Switch, s => x.Switch = s); if (x.Func == SpecialFunc.Unsupported) { Still(() => $"From your radio: {x.Original}"); foot.Text = "The sim keeps this line but cannot run it."; return; }
        Choice("Function", () => x.Func, f => { x.Func = f; x.Index = 1; x.Value = 0; }, Enum.GetValues<SpecialFunc>().Where(f => f != SpecialFunc.Unsupported).ToArray(), SfName, true); switch (x.Func)
        {
            case SpecialFunc.OverrideChannel: Field("Channel", () => ChName(x.Index), d => x.Index = Math.Clamp(x.Index + d, 1, 32)); Number("Value", () => x.Value, v => x.Value = v, -150, 150, "%"); break;
            case SpecialFunc.AdjustGVar: Field("Variable", () => "GV" + x.Index, d => x.Index = Math.Clamp(x.Index + d, 1, 9)); Choice("How", () => x.Adjust, v => { x.Adjust = v; x.Source = v == GVarAdjust.GVar ? "GV1" : ""; }, Enum.GetValues<GVarAdjust>(), v => v == GVarAdjust.GVar ? "Another variable" : v.ToString(), true); if (x.Adjust is GVarAdjust.Constant or GVarAdjust.Increment) Number("Value", () => x.Value, v => x.Value = v, -1024, 1024); else Source("From", () => x.Source, s => x.Source = s, s => x.Adjust == GVarAdjust.GVar ? s.StartsWith("GV") : !s.StartsWith("GV")); break;
            case SpecialFunc.ResetTimer or SpecialFunc.SetTimer: Field("Timer", () => x.Index.ToString(), d => x.Index = Math.Clamp(x.Index + d, 1, 3)); if (x.Func == SpecialFunc.SetTimer) Number("Seconds", () => x.Value, v => x.Value = v, 0, 5999); break;
        }
        Toggle("Enabled", () => x.Enabled, v => x.Enabled = v); if (x.Func == SpecialFunc.PlaySound) foot.Text = "Kept with the model. The sim does not play radio sounds.";
    }

    // ---- channel monitor
    bool mixesShown;
    void MonitorPage()
    {
        var h = H(8); pane.AddChild(h); for (int s = 0; s < 2; s++) { var v = V(0); v.SizeFlagsHorizontal = SizeFlags.ExpandFill; h.AddChild(v); for (int i = s * 8; i < s * 8 + 8; i++) { int k = i; double Now() => mixesShown ? R.Mixes[k] : R.Channels[k]; Add(new EdgeLine(new[] { 0f, 92 }, 18, 30) { FocusMode = FocusModeEnum.None, MouseFilter = MouseFilterEnum.Ignore, Read = () => new[] { ChName(k + 1), Pc(Now()) }, Bar = Now, Active = () => M.Mixes.Exists(m => m.Channel == k + 1) }, v); } }
        Heading("Logical switches"); Still(() => { var on = Enumerable.Range(0, 64).Where(i => R.Logical[i]).Select(i => $"L{i + 1}").ToList(); return on.Count == 0 ? "None on" : "On: " + string.Join("  ", on); });
        Heading("What the flight controller gets"); Still(() => { var u = R.ToControls(); return $"Aileron {Pc(u.Aileron)}    Elevator {Pc(u.Elevator)}    Rudder {Pc(u.Rudder)}    Pitch {Pc(u.Collective)}"; }); Still(() => { var u = R.ToControls(); return u.ThrottleHold ? "Throttle hold, motor off" : $"Throttle {Pc(u.Throttle)}    Bank {u.FlightMode + 1}{(u.Rescue ? "    Rescue" : "")}"; });
        hot.Add((Key.M, false, Flop)); var b = Soft(mixesShown ? "Show outputs  [M]" : "Show mixes  [M]", Flop, 17); keys.AddChild(b); void Flop() { mixesShown ^= true; Rebuild(); } foot.Text = mixesShown ? "Mixes, before outputs." : "Outputs, as the receiver sends them.";
    }
}
