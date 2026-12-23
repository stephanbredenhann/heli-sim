using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text;
namespace HeliSim.Edge;

/// <summary>Outcome of reading a model file. When Ok is false nothing was changed and Error says why.</summary>
public sealed class ImportResult
{
    public bool Ok; public string Error = ""; public EdgeModel? Model;
    /// <summary>Plain sentences for the user: what was taken over, what was adapted, what the sim leaves out.</summary>
    public readonly List<string> Applied = new(), Changed = new(), Ignored = new();
}

/// <summary>EdgeTX 2.8 to 2.11 model files (YAML). Only the small part of YAML the radio itself writes; bounded in size and depth, never throws on bad input.</summary>
public static class EdgeYaml
{
    public const int MaxChars = 1_000_000; const int MaxLines = 60_000, MaxLine = 600, MaxDepth = 12, MaxNotes = 60;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    sealed class Node
    {
        public string Value = ""; public bool IsItem; public List<(string Key, Node Node)>? Kids;
        public Node? this[string key] { get { if (Kids != null) foreach (var k in Kids) if (k.Key == key) return k.Node; return null; } }
        public string Str(string key) => this[key]?.Value ?? "";
        public IEnumerable<(int Index, Node Node)> Indexed(int max) { if (Kids == null) yield break; int next = 0; foreach (var k in Kids) { int i = k.Key == "" ? next : int.TryParse(k.Key, NumberStyles.None, Inv, out int n) ? n : -1; next = i < max ? i + 1 : max; if (i >= 0 && i < max) yield return (i, k.Node); } }
    }

    static Node? Parse(string text, out string error)
    {
        error = ""; if (text.Length > MaxChars) { error = "The file is too large to be a radio model."; return null; }
        var root = new Node(); var stack = new List<(int Indent, Node Node)> { (-1, root) }; int lines = 0, pos = 0;
        while (pos < text.Length)
        {
            int end = text.IndexOf('\n', pos); if (end < 0) end = text.Length; var line = text.AsSpan(pos, end - pos).TrimEnd("\r \t"); pos = end + 1;
            if (++lines > MaxLines) { error = "The file has too many lines to be a radio model."; return null; }
            if (line.Length > 0 && line[0] == '\uFEFF') line = line[1..]; if (line.IndexOf('\0') >= 0) { error = "This is not a text file."; return null; }
            int ind = 0; while (ind < line.Length && line[ind] == ' ') ind++; var c = line[ind..]; if (c.Length == 0 || c[0] == '#' || (ind == 0 && (c.SequenceEqual("---") || c.SequenceEqual("...")))) continue;
            if (line.Length > MaxLine) { error = $"Line {lines} is far longer than anything a radio writes."; return null; }
            while (c.Length > 0 && c[0] == '-' && (c.Length == 1 || c[1] == ' '))
            {
                while (stack[^1].Indent > ind || (stack[^1].Indent == ind && stack[^1].Node.IsItem)) stack.RemoveAt(stack.Count - 1);
                var item = new Node { IsItem = true }; Add("", item, ind); if (stack.Count > MaxDepth) { error = $"Line {lines} is nested too deeply."; return null; }
                int skip = 1; while (skip < c.Length && c[skip] == ' ') skip++; c = c[skip..]; ind += skip;
            }
            if (c.Length == 0) continue;
            string key; int colon;
            if (c[0] == '"') { int q = c[1..].IndexOf('"'); if (q < 0) { error = $"Line {lines} has an unfinished quote."; return null; } key = c.Slice(1, q).ToString(); c = c[(q + 2)..]; colon = c.IndexOf(':'); }
            else { colon = c.IndexOf(':'); key = colon < 0 ? "" : c[..colon].TrimEnd().ToString(); }
            if (colon < 0) { error = $"Line {lines} is not something a radio model contains."; return null; }
            while (stack[^1].Indent >= ind) stack.RemoveAt(stack.Count - 1);
            var node = new Node { Value = Unquote(c[(colon + 1)..].Trim()) }; Add(key.Length == 0 ? "?" : key, node, ind); if (stack.Count > MaxDepth) { error = $"Line {lines} is nested too deeply."; return null; }
        }
        return root;
        void Add(string key, Node n, int indent) { (stack[^1].Node.Kids ??= new()).Add((key, n)); stack.Add((indent, n)); }
    }
    static string Unquote(ReadOnlySpan<char> v)
    {
        if (v.Length < 1 || v[0] != '"') return v.ToString(); var b = new StringBuilder();
        for (int i = 1; i < v.Length && v[i] != '"'; i++)
        {
            if (v[i] != '\\' || i + 1 >= v.Length) { b.Append(v[i]); continue; }
            i++; if (v[i] == 'x' && i + 2 < v.Length && byte.TryParse(v.Slice(i + 1, 2), NumberStyles.AllowHexSpecifier, Inv, out byte h)) { b.Append((char)h); i += 2; } else b.Append(v[i]);
        }
        return b.ToString();
    }

    static readonly (string Key, string Text)[] Skipped =
    {
        ("moduleData", "Radio link settings (module, receiver, channel range)"), ("failsafeChannels", "Failsafe positions"), ("trainerData", "Trainer port settings"), ("scriptsData", "Lua scripts"),
        ("screenData", "Main screens and widgets"), ("topbarData", "Top bar widgets"), ("varioData", "Vario settings"), ("rssiAlarms", "Signal strength alarms"), ("rfAlarms", "Signal strength alarms"),
        ("usbJoystickCh", "USB joystick channel layout"), ("switchWarning", "Start-up switch checks"), ("switchWarningState", "Start-up switch checks"), ("potsWarnPosition", "Start-up knob checks"), ("customSwitches", "Function switch setup"), ("functionSwitchConfig", "Function switch setup")
    };

    sealed class Reader
    {
        public readonly ImportResult R = new(); public readonly string[] Tele = new string[99]; readonly HashSet<string> seen = new(); bool full;
        public void Note(List<string> l, string s) { if (full || !seen.Add(s)) return; if (seen.Count > MaxNotes) { R.Ignored.Add("There were more notes than fit here."); full = true; return; } l.Add(s); }
        public void Ignored(string s) => Note(R.Ignored, s); public void Changed(string s) => Note(R.Changed, s);
        public static string Clean(string s, int max) { var b = new StringBuilder(); foreach (char c in s) { if (b.Length >= max) break; if (!char.IsControl(c) && !char.IsSurrogate(c)) b.Append(c); } return b.ToString().TrimEnd(); }
        public int Int(Node? n, int lo, int hi, int def, string what)
        {
            if (n == null || n.Value == "") return def; if (!long.TryParse(n.Value, NumberStyles.AllowLeadingSign, Inv, out long v)) { Changed($"{what}: \"{Clean(n.Value, 12)}\" is not a number; {def} is used."); return def; }
            if (v < lo || v > hi) { long c = Math.Clamp(v, lo, hi); Changed($"{what}: {v} is out of range; {c} is used."); return (int)c; }
            return (int)v;
        }
        static bool Arg(string s, string head, out int n) { n = 0; return s.StartsWith(head, StringComparison.Ordinal) && s.EndsWith(')') && int.TryParse(s.AsSpan(head.Length, s.Length - head.Length - 1), NumberStyles.None, Inv, out n) && n < 1000; }
        /// <summary>Radio's token to the sim's name. False when the sim has no such source.</summary>
        public bool Source(string t, out string name, string where)
        {
            name = ""; t = t.Trim(); string not = ""; if (t.StartsWith('!')) { not = "!"; t = t[1..]; } if (t is "" or "NONE") return true; int n;
            if (t.Length is 2 or 3 && t[0] == 'I' && int.TryParse(t.AsSpan(1), NumberStyles.None, Inv, out n)) name = "I" + (n + 1);
            else if (Arg(t, "ls(", out n)) name = "L" + n; else if (Arg(t, "ch(", out n)) name = "CH" + (n + 1); else if (Arg(t, "gv(", out n)) name = "GV" + (n + 1);
            else if (t.Length == 2 && t[0] == 'T' && t[1] is >= '1' and <= '4') name = EdgeNames.Trims[t[1] - '1']; else if (t.StartsWith("TIMER", StringComparison.Ordinal)) name = "Tmr" + t[5..];
            else if (Arg(t, "tele(", out n) || Arg(t, "tele(-", out n) || Arg(t, "tele(+", out n))
            {
                name = n < Tele.Length ? Tele[n] ?? "" : ""; if (name == "") { Ignored($"{where}: telemetry sensor {n + 1} does not exist in the sim."); return false; }
                if (t[5] is '-' or '+') Changed($"{where}: uses the live {name} instead of its recorded {(t[5] == '-' ? "minimum" : "maximum")}.");
            }
            else if (t is "P1") name = "S1"; else if (t is "P2") { name = "S2"; Changed("Knob P2 is read as S2. On a TX16S P2 is the six-button row, so check anything that uses it."); }
            else name = t;
            if (EdgeRadio.ParseSource(name, out _)) { name = not + name; return true; }
            name = ""; Ignored($"{where}: the source \"{Clean(t, 16)}\" does not exist in the sim."); return false;
        }
        /// <summary>A switch the sim lacks becomes one that never turns on (or, negated, always on), and is listed.</summary>
        public string Switch(string t, string where)
        {
            t = t.Trim(); string not = ""; if (t.StartsWith('!')) { not = "!"; t = t[1..]; } if (t is "" or "NONE") return ""; if (t == "OFF") return not == "" ? "!ON" : "ON";
            if (EdgeRadio.ParseSwitch(t, out _)) return not + t; Changed($"{where}: the switch \"{Clean(t, 16)}\" does not exist in the sim and counts as off."); return not == "" ? "!ON" : "ON";
        }
        public Num Number(Node? n, int lim, int def, string where)
        {
            string t = n?.Value.Trim() ?? ""; if (t == "") return def; if (char.IsAsciiDigit(t[0]) || (t[0] == '-' && t.Length > 1 && char.IsAsciiDigit(t[1]))) return Int(n, -lim, lim, def, where);
            if (t.StartsWith("-GV", StringComparison.Ordinal)) t = "!" + t[1..]; if (Source(t, out string s, where) && s != "") return new Num(s); Changed($"{where}: {def} is used instead."); return def;
        }
        public CurveRef Curve(Node? n, string where)
        {
            if (n == null) return default; int t = Int(n["type"], 0, 3, 0, where + " curve type"); var v = Number(n["value"], t == 3 ? EdgeModel.MaxCurves : t == 2 ? 6 : 100, 0, where + " curve");
            if (t >= 2 && v.IsSource) { Changed($"{where}: a curve chosen by a source is not supported; no curve is used."); return default; } return new CurveRef((CurveRefType)t, v);
        }
        public static int Modes(string bits) { int m = 0; for (int i = 0; i < bits.Length && i < EdgeModel.MaxModes; i++) if (bits[i] == '1') m |= 1 << i; return m; }
    }

    /// <summary>Reads a model file. Never throws.</summary>
    public static ImportResult Read(string? text)
    {
        try { return ReadModel(text ?? ""); }
        catch (Exception) { return new ImportResult { Error = "The file is damaged and could not be read." }; }
    }

    static readonly string[] LsFuncs = { "FUNC_NONE", "FUNC_VEQUAL", "FUNC_VALMOSTEQUAL", "FUNC_VPOS", "FUNC_VNEG", "FUNC_APOS", "FUNC_ANEG", "FUNC_AND", "FUNC_OR", "FUNC_XOR", "FUNC_EDGE", "FUNC_EQUAL", "FUNC_GREATER", "FUNC_LESS", "FUNC_DIFFEGREATER", "FUNC_ADIFFEGREATER", "FUNC_TIMER", "FUNC_STICKY" };
    static readonly string[] TimerModes = { "OFF", "ON", "START", "THR", "THR_REL", "THR_START" }, Mltpx = { "ADD", "MUL", "REPL" }, SwashTypes = { "TYPE_NONE", "TYPE_120", "TYPE_120X", "TYPE_140", "TYPE_90" };
    static readonly string[] Sounds = { "Bp1", "Bp2", "Bp3", "Wrn1", "Wrn2", "Chee", "Rata", "Tick", "Sirn", "Ring", "SciF", "Robt", "Chrp", "Tada", "Crck", "Alrm" };

    static ImportResult ReadModel(string text)
    {
        var rd = new Reader(); var r = rd.R; if (string.IsNullOrWhiteSpace(text)) { r.Error = "The file is empty."; return r; }
        var root = Parse(text, out string err); if (root == null) { r.Error = err; return r; }
        if (root["mixData"] == null && root["expoData"] == null && root["flightModeData"] == null) { r.Error = root["header"] != null ? "This model has no inputs or mixes." : "This is not an EdgeTX model. Look for modelNN.yml in the MODELS folder of the SD card."; return r; }
        var m = new EdgeModel { Name = Reader.Clean(root["header"]?.Str("name") ?? "", 15) }; if (m.Name == "") m.Name = "Imported";
        string Nm(Node n, int max) => Reader.Clean(n.Str("name"), max); int Bit(string k) => rd.Int(root[k], 0, 1, 0, k);
        m.ThrottleTrimIdleOnly = Bit("thrTrim") == 1; m.ExtendedLimits = Bit("extendedLimits") == 1; m.ExtendedTrims = Bit("extendedTrims") == 1; m.ThrottleReversed = Bit("throttleReversed") == 1;
        if (rd.Int(root["thrTrimSw"], 0, 7, 0, "Throttle trim") != 0) rd.Changed("Throttle trim: moved to another trim on the radio; here it stays on the throttle stick.");
        if (root["telemetrySensors"] is { } ts)
        {
            bool other = false; foreach (var (i, n) in ts.Indexed(rd.Tele.Length)) { rd.Tele[i] = n.Str("label").ToUpperInvariant() switch { "RPM" or "HSPD" or "ERPM" or "HEAD" => "RPM", "VBAT" or "RXBT" or "VFAS" or "EBAT" or "ESCV" => "VBat", "CURR" or "ESCC" => "Curr", "CAPA" or "ESCK" => "Capa", _ => "" }; other |= rd.Tele[i] == ""; }
            if (other) rd.Ignored("Telemetry sensors other than head speed, battery voltage, current and capacity used.");
        }

        if (root["inputNames"] is { } names) foreach (var (i, n) in names.Indexed(EdgeModel.MaxInputs)) m.InputNames[i] = Reader.Clean(n.Str("val"), 4);
        foreach (var n in root["expoData"]?.Kids?.Select(k => k.Node) ?? Enumerable.Empty<Node>())
        {
            int ch = rd.Int(n["chn"], 0, 31, 0, "Input number") + 1; string w = $"Input {(m.InputNames[ch - 1] != "" ? m.InputNames[ch - 1] : "I" + ch)}"; if (m.Inputs.Count >= EdgeModel.MaxInputLines) { rd.Ignored("Input lines beyond 64."); break; }
            if (!rd.Source(n.Str("srcRaw"), out string s, w) || s == "") { if (n.Str("srcRaw") is not ("" or "NONE")) rd.Ignored($"{w}: a line without a usable source."); continue; }
            int trim = rd.Int(n["trimSource"] ?? n["carryTrim"], -32, 31, 0, w + " trim"); if (trim < -4) rd.Changed($"{w}: trims T5 and up do not exist in the sim; no trim is used.");
            m.Inputs.Add(new InputLine
            {
                Input = ch, Name = Nm(n, 6), Source = s, Weight = rd.Number(n["weight"], 100, 0, w + " weight"), Offset = rd.Number(n["offset"], 100, 0, w + " offset"), Curve = rd.Curve(n["curve"], w), Switch = rd.Switch(n.Str("swtch"), w), FlightModesOff = Reader.Modes(n.Str("flightModes")),
                Side = (InputSide)rd.Int(n["mode"], 0, 3, 0, w + " side"), Scale = rd.Int(n["scale"], 0, 16383, 0, w + " scale"), Trim = trim == 0 ? "ON" : trim is < 0 and >= -4 ? EdgeNames.Trims[-trim - 1] : "OFF"
            });
        }
        foreach (var n in root["mixData"]?.Kids?.Select(k => k.Node) ?? Enumerable.Empty<Node>())
        {
            int ch = rd.Int(n["destCh"], 0, 31, 0, "Mix channel") + 1; string w = $"Mix on CH{ch}"; if (m.Mixes.Count >= EdgeModel.MaxMixes) { rd.Ignored("Mixer lines beyond 64."); break; }
            if (!rd.Source(n.Str("srcRaw"), out string s, w) || s == "") { if (n.Str("srcRaw") is not ("" or "NONE")) rd.Ignored($"{w}: a line without a usable source."); continue; }
            m.Mixes.Add(new MixLine
            {
                Channel = ch, Name = Nm(n, 6), Source = s, Weight = rd.Number(n["weight"], 500, 0, w + " weight"), Offset = rd.Number(n["offset"], 500, 0, w + " offset"), Curve = rd.Curve(n["curve"], w), Switch = rd.Switch(n.Str("swtch"), w), FlightModesOff = Reader.Modes(n.Str("flightModes")),
                Multiplex = (Multiplex)Pick(rd, Mltpx, n.Str("mltpx"), w + " multiplex"), IncludeTrim = rd.Int(n["carryTrim"], 0, 1, 0, w + " trim") == 0, Warning = rd.Int(n["mixWarn"], 0, 3, 0, w + " warning"),
                DelayFine = rd.Int(n["delayPrec"], 0, 1, 0, w) == 1, SlowFine = rd.Int(n["speedPrec"], 0, 1, 0, w) == 1, DelayUp = rd.Int(n["delayUp"], 0, 250, 0, w + " delay"), DelayDown = rd.Int(n["delayDown"], 0, 250, 0, w + " delay"), SlowUp = rd.Int(n["speedUp"], 0, 250, 0, w + " slow"), SlowDown = rd.Int(n["speedDown"], 0, 250, 0, w + " slow")
            });
        }
        m.Inputs = m.Inputs.OrderBy(x => x.Input).ToList(); m.Mixes = m.Mixes.OrderBy(x => x.Channel).ToList();

        int outputs = 0; if (root["limitData"] is { } lims) foreach (var (i, n) in lims.Indexed(EdgeModel.MaxChannels))
        {
            string w = $"Output CH{i + 1}"; var o = m.Outputs[i]; outputs++; int Lm(string k, int lo, int hi) { if (n.Str(k).Contains("GV")) { rd.Changed($"{w}: a global variable as limit or subtrim is not supported; the standard value is used."); return 0; } return rd.Int(n[k], lo, hi, 0, $"{w} {k}"); }
            o.Name = Nm(n, 6); o.Min = Lm("min", -500, 2500) - 1000; o.Max = Lm("max", -2500, 500) + 1000; o.Subtrim = Lm("offset", -1000, 1000); o.Symmetrical = rd.Int(n["symetrical"], 0, 1, 0, w) == 1; o.Reverse = rd.Int(n["revert"], 0, 1, 0, w) == 1; o.Curve = rd.Int(n["curve"], -32, 32, 0, w + " curve"); o.PpmCenter = rd.Int(n["ppmCenter"], -500, 500, 0, w + " centre");
            if (o.PpmCenter != 0) rd.Ignored($"{w}: pulse centre {1500 + o.PpmCenter} µs (the sim works in percent)."); // kept in the model, without effect
        }

        var pts = new int[EdgeModel.MaxCurvePoints]; if (root["points"] is { } pn) foreach (var (i, n) in pn.Indexed(pts.Length)) pts[i] = rd.Int(n["val"], -100, 100, 0, "Curve point");
        var heads = new Node?[EdgeModel.MaxCurves]; int curves = 0, at = 0; if (root["curves"] is { } cn) foreach (var (i, n) in cn.Indexed(heads.Length)) heads[i] = n;
        for (int i = 0; i < heads.Length; i++)
        {
            var c = m.Curves[i]; var n = heads[i]; int count = n == null ? 5 : rd.Int(n["points"], -3, 12, 0, $"Curve {i + 1} points") + 5; bool custom = n != null && rd.Int(n["type"], 0, 1, 0, $"Curve {i + 1} type") == 1;
            if (at + count + (custom ? count - 2 : 0) > pts.Length) { rd.Ignored($"Curves from number {i + 1} on: the file has too many points."); break; }
            c.Y = pts[at..(at + count)]; at += count; if (custom) { c.X = new int[count]; c.X[0] = -100; c.X[^1] = 100; for (int k = 1; k < count - 1; k++) c.X[k] = pts[at++]; }
            if (n != null) { c.Name = Nm(n, 3); c.Smooth = rd.Int(n["smooth"], 0, 1, 0, $"Curve {i + 1} smooth") == 1; } if (!c.IsEmpty) curves++;
        }

        int modes = 0; if (root["flightModeData"] is { } fms) foreach (var (i, n) in fms.Indexed(EdgeModel.MaxModes))
        {
            var f = m.FlightModes[i]; string w = $"Flight mode {i}"; modes++; f.Name = Nm(n, 10); f.Switch = rd.Switch(n.Str("swtch"), w); f.FadeIn = rd.Int(n["fadeIn"], 0, 250, 0, w + " fade"); f.FadeOut = rd.Int(n["fadeOut"], 0, 250, 0, w + " fade");
            if (n["trim"] is { } tr) foreach (var (t, x) in tr.Indexed(4))
            {
                int mode = rd.Int(x["mode"], 0, 31, 0, w + " trim"); if (mode is >= 18 and < 31) { rd.Changed($"{w}: a trim used as a three-position switch is not supported; it is off."); mode = 31; }
                f.Trims[t] = new Trim { Value = rd.Int(x["value"], -512, 512, 0, w + " trim"), Off = mode == 31, UseMode = mode == 31 ? 0 : mode >> 1, Add = mode != 31 && (mode & 1) == 1 };
            }
            if (n["gvars"] is { } gv) foreach (var (g, x) in gv.Indexed(EdgeModel.MaxGVars)) f.GVars[g] = rd.Int(x["val"], -1024, i == 0 ? 1024 : 1032, 0, w + " global variable");
        }
        if (root["gvars"] is { } gvs) foreach (var (g, n) in gvs.Indexed(EdgeModel.MaxGVars))
        {
            string w = $"Global variable {g + 1}"; m.GVars[g] = new GVar { Name = Nm(n, 3), Min = -1024 + rd.Int(n["min"], 0, 2048, 0, w), Max = 1024 - rd.Int(n["max"], 0, 2048, 0, w), Popup = rd.Int(n["popup"], 0, 1, 0, w) == 1, OneDecimal = rd.Int(n["prec"], 0, 1, 0, w) == 1, Percent = rd.Int(n["unit"], 0, 3, 0, w) == 1 };
        }

        int logical = 0; if (root["logicalSw"] is { } lss) foreach (var (i, n) in lss.Indexed(EdgeModel.MaxLogical))
        {
            string w = $"Logical switch L{i + 1}"; var l = m.Logical[i]; var func = (LogicFunc)Pick(rd, LsFuncs, n.Str("func"), w); if (func == LogicFunc.None) continue; var d = n.Str("def").Split(','); string D(int k) => k < d.Length ? d[k].Trim() : ""; int T(int k) => rd.Int(new Node { Value = D(k) }, 0, 1750, 0, w + " time");
            bool ok = true; switch (func)
            {
                case LogicFunc.And: case LogicFunc.Or: case LogicFunc.Xor: case LogicFunc.Sticky: l.SwitchA = rd.Switch(D(0), w); l.SwitchB = rd.Switch(D(1), w); break;
                case LogicFunc.Edge: l.SwitchA = rd.Switch(D(0), w); l.TimeA = T(1); l.TimeB = D(2) switch { "<" => -1, "-" or "" => 0, _ => T(2) }; break;
                case LogicFunc.Timer: l.TimeA = T(0); l.TimeB = T(1); break;
                case LogicFunc.Equal: case LogicFunc.Greater: case LogicFunc.Less: ok = rd.Source(D(0), out l.SourceA, w) & rd.Source(D(1), out l.SourceB, w); break;
                default: ok = rd.Source(D(0), out l.SourceA, w); l.Value = rd.Int(new Node { Value = D(1) }, -32768, 32767, 0, w + " value"); break;
            }
            if (!ok) { rd.Ignored($"{w}: compares something the sim does not have, so it stays off."); l.SourceA = l.SourceB = ""; continue; }
            l.Func = func; logical++; l.And = rd.Switch(n.Str("andsw"), w); l.Delay = rd.Int(n["delay"], 0, 250, 0, w + " delay"); l.Duration = rd.Int(n["duration"], 0, 250, 0, w + " duration"); l.Persistent = rd.Int(n["lsPersist"], 0, 1, 0, w) == 1; l.State = rd.Int(n["lsState"], 0, 1, 0, w) == 1;
        }

        int timers = 0; if (root["timers"] is { } tms) foreach (var (i, n) in tms.Indexed(EdgeModel.MaxTimers))
        {
            string w = $"Timer {i + 1}"; var t = m.Timers[i]; t.Name = Nm(n, 8); t.Mode = (TimerMode)Pick(rd, TimerModes, n.Str("mode"), w); t.Switch = rd.Switch(n.Str("swtch"), w); t.Start = rd.Int(n["start"], 0, 86399, 0, w); t.Value = rd.Int(n["value"], -86399, 86399, 0, w);
            t.Countdown = rd.Int(n["countdownBeep"], 0, 3, 0, w); t.MinuteBeep = rd.Int(n["minuteBeep"], 0, 1, 0, w) == 1; t.Persistent = rd.Int(n["persistent"], 0, 3, 0, w) != 0; t.ShowElapsed = rd.Int(n["showElapsed"], 0, 1, 0, w) == 1; if (t.Mode != TimerMode.Off) timers++;
        }
        if (root["thrTraceSrc"] is { Value: not "" } tt && rd.Source(tt.Value, out string ths, "Throttle source for timers") && ths != "") m.ThrottleSource = ths;

        int funcs = 0; if (root["customFn"] is { } cf) foreach (var (i, n) in cf.Indexed(EdgeModel.MaxFunctions))
        {
            var f = Function(rd, n, i); if (f == null) continue; m.Functions.Add(f); if (f.Func != SpecialFunc.Unsupported) funcs++;
        }
        if (root["swashR"] is { } sw)
        {
            var h = m.Swash; h.Type = (SwashType)Pick(rd, SwashTypes, sw.Str("type"), "Swash mixer"); h.Ring = rd.Int(sw["value"], 0, 100, 0, "Swash ring"); rd.Source(sw.Str("collectiveSource"), out h.Collective, "Swash collective"); rd.Source(sw.Str("aileronSource"), out h.Aileron, "Swash aileron"); rd.Source(sw.Str("elevatorSource"), out h.Elevator, "Swash elevator");
            h.CollectiveWeight = rd.Int(sw["collectiveWeight"], -100, 100, 0, "Swash collective"); h.AileronWeight = rd.Int(sw["aileronWeight"], -100, 100, 0, "Swash aileron"); h.ElevatorWeight = rd.Int(sw["elevatorWeight"], -100, 100, 0, "Swash elevator");
            if (h.Type != SwashType.None) rd.Changed("The radio's swash mixer is in use. The sim's flight controller mixes the swash itself, so its channels will not fly the helicopter correctly unless you turn this mixer off.");
        }
        foreach (var (k, t) in Skipped) if (root[k]?.Kids != null) rd.Ignored(t + ".");
        void Count(int n, string one, string many) { if (n > 0) r.Applied.Add(n == 1 ? "1 " + one : $"{n} {many}"); }
        Count(m.Inputs.Count, "input line", "input lines"); Count(m.Mixes.Count, "mixer line", "mixer lines"); Count(outputs, "output", "outputs"); Count(curves, "curve", "curves"); Count(modes, "flight mode", "flight modes"); Count(logical, "logical switch", "logical switches"); Count(funcs, "special function", "special functions"); Count(timers, "timer", "timers");
        r.Model = m; r.Ok = true; return r;
    }

    static int Pick(Reader rd, string[] names, string v, string where) { if (v == "") return 0; int i = Array.IndexOf(names, v); if (i >= 0) return i; rd.Changed($"{where}: \"{Reader.Clean(v, 20)}\" is not known; {names[0]} is used."); return 0; }

    static SpecialFunction? Function(Reader rd, Node n, int index)
    {
        string w = $"Special function SF{index + 1}", func = n.Str("func"), def = n.Str("def"), sw = n.Str("swtch"); if (sw is "" or "NONE") return null; if (func == "") func = "OVERRIDE_CHANNEL"; // first entry of the radio's list
        var d = def.Split(','); string D(int k) => k < d.Length ? d[k].Trim() : ""; int I(int k, int lo, int hi, string what) => rd.Int(new Node { Value = D(k) }, lo, hi, 0, $"{w} {what}"); int used = 1;
        var f = new SpecialFunction { Switch = rd.Switch(sw, w) }; bool ok = true;
        switch (func)
        {
            case "OVERRIDE_CHANNEL": f.Func = SpecialFunc.OverrideChannel; f.Index = I(0, 0, 31, "channel") + 1; f.Value = I(1, -150, 150, "value"); used = 2; break;
            case "ADJUST_GVAR":
                f.Func = SpecialFunc.AdjustGVar; f.Index = I(0, 0, 8, "variable") + 1; used = 3; string how = D(1);
                if (how is "Cst" or "IncDec") { f.Adjust = how == "Cst" ? GVarAdjust.Constant : GVarAdjust.Increment; f.Value = I(2, -1024, 1024, "value"); }
                else if (how is "Src" or "SrcRaw" or "GVar")
                {
                    f.Adjust = how == "Src" ? GVarAdjust.Source : how == "GVar" ? GVarAdjust.GVar : GVarAdjust.SourceRaw; ok = rd.Source(D(2), out f.Source, w) && f.Source != "";
                    if (f.Source.Contains("Trim")) { rd.Ignored($"{w}: a trim that adjusts a global variable (the sim has no trim buttons)."); ok = false; }
                }
                else ok = false; break;
            case "RESET" when D(0) is "Tmr1" or "Tmr2" or "Tmr3": f.Func = SpecialFunc.ResetTimer; f.Index = D(0)[3] - '0'; break;
            case "RESET" when D(0) == "All": f.Func = SpecialFunc.ResetTimer; f.Index = 0; rd.Changed($"{w}: \"reset flight\" resets the timers only."); break;
            case "RESET" when D(0) == "Trims": f.Func = SpecialFunc.ResetTrims; break;
            case "SET_TIMER" when D(0) is "Tmr1" or "Tmr2" or "Tmr3": f.Func = SpecialFunc.SetTimer; f.Index = D(0)[3] - '0'; f.Value = I(1, 0, 86399, "time"); used = 2; break;
            case "INSTANT_TRIM": f.Func = SpecialFunc.InstantTrim; used = 0; break;
            case "PLAY_SOUND" when Array.IndexOf(Sounds, D(0)) >= 0: f.Func = SpecialFunc.PlaySound; f.Index = Array.IndexOf(Sounds, D(0)) + 1; break;
            default: ok = false; break;
        }
        if (!ok) { f = new SpecialFunction { Switch = f.Switch, Func = SpecialFunc.Unsupported, Original = Reader.Clean(func + ": " + def, 80) }; rd.Ignored($"{w}: \"{Reader.Clean(func, 24).Replace('_', ' ').ToLowerInvariant()}\" does nothing in the sim."); return f; }
        if (D(used) == "0" && !(f.Func == SpecialFunc.PlaySound && used + 1 >= d.Length)) f.Enabled = false; return f;
    }

    // ---------------------------------------------------------------- writing, for the sim's own storage
    static string Token(string? s) // sim name to the radio's token
    {
        if (string.IsNullOrEmpty(s)) return "NONE"; string not = ""; if (s[0] == '!') { not = "!"; s = s[1..]; } if (!EdgeRadio.ParseSource(s, out int c)) return "NONE";
        return not + (c < EdgeRadio.SStick ? $"I{c - 1}" : c is >= EdgeRadio.STrim and < EdgeRadio.SCyc ? $"T{c - EdgeRadio.STrim + 1}" : c is >= EdgeRadio.SCh and < EdgeRadio.SGv ? $"ch({c - EdgeRadio.SCh})" : c is >= EdgeRadio.SGv and < EdgeRadio.SLs ? $"gv({c - EdgeRadio.SGv})" : c is >= EdgeRadio.SLs and < EdgeRadio.STmr ? $"ls({c - EdgeRadio.SLs + 1})" : c >= EdgeRadio.STele ? $"tele({c - EdgeRadio.STele})" : s);
    }
    static string Q(string? s)
    {
        var b = new StringBuilder("\""); foreach (char c in s ?? "") if (c is >= ' ' and < (char)127 && c is not ('"' or '\\')) b.Append(c); else if (c < 256) b.Append("\\x").Append(((int)c).ToString("X2", Inv)); return b.Append('"').ToString();
    }
    static string SwQ(string? s) => Q(string.IsNullOrEmpty(s) ? "NONE" : EdgeRadio.ParseSwitch(s, out _) ? s : "!ON");
    static string N(Num n) => n.Source != null ? Q(Token(n.Source)) : n.Value.ToString(Inv);
    static string Bits(int m) { var c = new char[EdgeModel.MaxModes]; for (int i = 0; i < c.Length; i++) c[i] = (m >> i & 1) == 1 ? '1' : '0'; return new string(c); }
    static int B(bool b) => b ? 1 : 0;

    /// <summary>The model in EdgeTX's layout. For the sim's own files only: do not copy it to a real radio.</summary>
    public static string Write(EdgeModel m)
    {
        var b = new StringBuilder(); void L(int ind, string s) => b.Append(' ', ind).Append(s).Append('\n');
        void Curve(CurveRef c) { L(3, "curve: "); L(6, $"type: {(int)c.Type}"); L(6, $"value: {N(c.Value)}"); }
        L(0, "semver: 2.11.0"); L(0, "header: "); L(3, $"name: {Q(m.Name)}");
        L(0, "timers: "); for (int i = 0; i < m.Timers.Length; i++) { var t = m.Timers[i]; L(3, $"{i}: "); foreach (var s in new[] { $"start: {t.Start}", $"swtch: {SwQ(t.Switch)}", $"value: {t.Value}", $"mode: {TimerModes[(int)t.Mode]}", $"countdownBeep: {t.Countdown}", $"minuteBeep: {B(t.MinuteBeep)}", $"persistent: {B(t.Persistent)}", $"showElapsed: {B(t.ShowElapsed)}", $"name: {Q(t.Name)}" }) L(6, s); }
        L(0, $"thrTrim: {B(m.ThrottleTrimIdleOnly)}"); L(0, $"extendedLimits: {B(m.ExtendedLimits)}"); L(0, $"extendedTrims: {B(m.ExtendedTrims)}"); L(0, $"throttleReversed: {B(m.ThrottleReversed)}");
        L(0, "mixData: "); foreach (var x in m.Mixes.OrderBy(x => x.Channel))
        {
            L(1, "- "); L(3, $"destCh: {x.Channel - 1}"); L(3, $"srcRaw: {Q(Token(x.Source))}"); L(3, $"carryTrim: {B(!x.IncludeTrim)}"); L(3, $"mixWarn: {x.Warning}"); L(3, $"mltpx: {Mltpx[(int)x.Multiplex]}"); L(3, $"delayPrec: {B(x.DelayFine)}"); L(3, $"speedPrec: {B(x.SlowFine)}"); L(3, $"flightModes: {Bits(x.FlightModesOff)}");
            L(3, $"weight: {N(x.Weight)}"); L(3, $"offset: {N(x.Offset)}"); L(3, $"swtch: {SwQ(x.Switch)}"); Curve(x.Curve); L(3, $"delayUp: {x.DelayUp}"); L(3, $"delayDown: {x.DelayDown}"); L(3, $"speedUp: {x.SlowUp}"); L(3, $"speedDown: {x.SlowDown}"); L(3, $"name: {Q(x.Name)}");
        }
        L(0, "limitData: "); for (int i = 0; i < m.Outputs.Length; i++) { var o = m.Outputs[i]; L(3, $"{i}: "); foreach (var s in new[] { $"min: {o.Min + 1000}", $"max: {o.Max - 1000}", $"ppmCenter: {o.PpmCenter}", $"offset: {o.Subtrim}", $"symetrical: {B(o.Symmetrical)}", $"revert: {B(o.Reverse)}", $"curve: {o.Curve}", $"name: {Q(o.Name)}" }) L(6, s); }
        L(0, "expoData: "); foreach (var x in m.Inputs.OrderBy(x => x.Input))
        {
            int t = Array.IndexOf(EdgeNames.Trims, x.Trim); L(1, "- "); L(3, $"mode: {(int)x.Side}"); L(3, $"scale: {x.Scale}"); L(3, $"trimSource: {(x.Trim == "ON" ? 0 : t >= 0 ? -t - 1 : 1)}"); L(3, $"srcRaw: {Q(Token(x.Source))}"); L(3, $"weight: {N(x.Weight)}"); L(3, $"offset: {N(x.Offset)}"); L(3, $"swtch: {SwQ(x.Switch)}"); Curve(x.Curve); L(3, $"chn: {x.Input - 1}"); L(3, $"flightModes: {Bits(x.FlightModesOff)}"); L(3, $"name: {Q(x.Name)}");
        }
        L(0, "curves: "); var pts = new List<int>(); for (int i = 0; i < m.Curves.Length; i++)
        {
            var c = m.Curves[i]; int n = c.Y.Length; bool ok = n is >= 2 and <= EdgeModel.MaxPoints; if (!ok) n = 5; bool custom = ok && c.X != null && c.X.Length == n; L(3, $"{i}: "); L(6, $"type: {B(custom)}"); L(6, $"smooth: {B(c.Smooth)}"); L(6, $"points: {n - 5}"); L(6, $"name: {Q(c.Name)}");
            for (int k = 0; k < n; k++) pts.Add(ok ? c.Y[k] : 0); if (custom) for (int k = 1; k < n - 1; k++) pts.Add(c.X![k]);
        }
        L(0, "points: "); for (int i = 0; i < pts.Count; i++) if (pts[i] != 0) { L(3, $"{i}: "); L(6, $"val: {pts[i]}"); }
        L(0, "logicalSw: "); for (int i = 0; i < m.Logical.Length; i++)
        {
            var l = m.Logical[i]; if (l.Func == LogicFunc.None) continue; string S(string? s) => string.IsNullOrEmpty(s) ? "NONE" : EdgeRadio.ParseSwitch(s, out _) ? s : "!ON";
            string d = l.Func switch { LogicFunc.And or LogicFunc.Or or LogicFunc.Xor or LogicFunc.Sticky => $"{S(l.SwitchA)},{S(l.SwitchB)}", LogicFunc.Edge => $"{S(l.SwitchA)},{l.TimeA},{(l.TimeB < 0 ? "<" : l.TimeB == 0 ? "-" : l.TimeB.ToString(Inv))}", LogicFunc.Timer => $"{l.TimeA},{l.TimeB}", LogicFunc.Equal or LogicFunc.Greater or LogicFunc.Less => $"{Token(l.SourceA)},{Token(l.SourceB)}", _ => $"{Token(l.SourceA)},{l.Value}" };
            L(3, $"{i}: "); foreach (var s in new[] { $"func: {LsFuncs[(int)l.Func]}", $"def: {Q(d)}", $"andsw: {SwQ(l.And)}", $"lsPersist: {B(l.Persistent)}", $"lsState: {B(l.State)}", $"delay: {l.Delay}", $"duration: {l.Duration}" }) L(6, s);
        }
        L(0, "customFn: "); for (int i = 0; i < m.Functions.Count && i < EdgeModel.MaxFunctions; i++)
        {
            var f = m.Functions[i]; if (string.IsNullOrEmpty(f.Switch)) continue; int e = B(f.Enabled), colon = f.Original.IndexOf(": ", StringComparison.Ordinal);
            var (fn, d) = f.Func switch
            {
                SpecialFunc.OverrideChannel => ("OVERRIDE_CHANNEL", $"{f.Index - 1},{f.Value},{e}"), SpecialFunc.InstantTrim => ("INSTANT_TRIM", $"{e}"), SpecialFunc.ResetTrims => ("RESET", $"Trims,{e}"), SpecialFunc.ResetTimer => ("RESET", $"{(f.Index == 0 ? "All" : "Tmr" + f.Index)},{e}"), SpecialFunc.SetTimer => ("SET_TIMER", $"Tmr{f.Index},{f.Value},{e}"),
                SpecialFunc.AdjustGVar => ("ADJUST_GVAR", $"{f.Index - 1},{f.Adjust switch { GVarAdjust.Constant => "Cst", GVarAdjust.Increment => "IncDec", GVarAdjust.GVar => "GVar", GVarAdjust.Source => "Src", _ => "SrcRaw" }},{(f.Adjust is GVarAdjust.Constant or GVarAdjust.Increment ? f.Value.ToString(Inv) : Token(f.Source))},{e}"),
                SpecialFunc.PlaySound => ("PLAY_SOUND", $"{Sounds[Math.Clamp(f.Index, 1, Sounds.Length) - 1]},{e},1x"), _ => colon > 0 ? (new string(f.Original[..colon].Where(c => char.IsAsciiLetterOrDigit(c) || c == '_').ToArray()), f.Original[(colon + 2)..]) : ("TEST", "")
            };
            L(3, $"{i}: "); L(6, $"swtch: {SwQ(f.Switch)}"); L(6, $"func: {fn}"); L(6, $"def: {Q(d)}");
        }
        var h = m.Swash; L(0, "swashR: "); foreach (var s in new[] { $"type: {SwashTypes[(int)h.Type]}", $"value: {h.Ring}", $"collectiveSource: {Q(Token(h.Collective))}", $"aileronSource: {Q(Token(h.Aileron))}", $"elevatorSource: {Q(Token(h.Elevator))}", $"collectiveWeight: {h.CollectiveWeight}", $"aileronWeight: {h.AileronWeight}", $"elevatorWeight: {h.ElevatorWeight}" }) L(3, s);
        L(0, "flightModeData: "); for (int i = 0; i < m.FlightModes.Length; i++)
        {
            var f = m.FlightModes[i]; L(3, $"{i}: "); L(6, "trim: "); for (int t = 0; t < 4; t++) { var x = f.Trims[t]; L(9, $"{t}: "); L(12, $"value: {x.Value}"); L(12, $"mode: {(x.Off ? 31 : x.UseMode * 2 + B(x.Add))}"); }
            L(6, $"name: {Q(f.Name)}"); L(6, $"swtch: {SwQ(f.Switch)}"); L(6, $"fadeIn: {f.FadeIn}"); L(6, $"fadeOut: {f.FadeOut}"); L(6, "gvars: "); for (int g = 0; g < f.GVars.Length; g++) { L(9, $"{g}: "); L(12, $"val: {f.GVars[g]}"); }
        }
        L(0, $"thrTraceSrc: {Q(Token(m.ThrottleSource))}");
        L(0, "gvars: "); for (int g = 0; g < m.GVars.Length; g++) { var v = m.GVars[g]; L(3, $"{g}: "); foreach (var s in new[] { $"name: {Q(v.Name)}", $"min: {v.Min + 1024}", $"max: {1024 - v.Max}", $"popup: {B(v.Popup)}", $"prec: {B(v.OneDecimal)}", $"unit: {B(v.Percent)}" }) L(6, s); }
        L(0, "inputNames: "); for (int i = 0; i < m.InputNames.Length; i++) if (!string.IsNullOrEmpty(m.InputNames[i])) { L(3, $"{i}: "); L(6, $"val: {Q(m.InputNames[i])}"); }
        L(0, "telemetrySensors: "); for (int i = 0; i < 4; i++) { L(3, $"{i}: "); L(6, $"label: {Q(EdgeNames.Telemetry[i])}"); }
        return b.ToString();
    }

    // ---------------------------------------------------------------- radio.yml: whether the simulated radio is used, and the receiver wiring
    internal static void ReadRadio(string text, EdgeRadio r)
    {
        var root = Parse(text, out _); if (root == null) return; r.Enabled = root.Str("enabled") == "1"; if (root["rxMap"] is not { } m) return;
        int G(string k, int def) => int.TryParse(m.Str(k), NumberStyles.None, Inv, out int v) && v <= EdgeModel.MaxChannels ? v : def; var d = new RxMap();
        r.Map = new RxMap { Ail = G("ail", d.Ail), Ele = G("ele", d.Ele), Thr = G("thr", d.Thr), Rud = G("rud", d.Rud), Gain = G("gain", d.Gain), Col = G("col", d.Col), Bank = G("bank", d.Bank), Rescue = G("rescue", d.Rescue) };
    }
    internal static string WriteRadio(EdgeRadio r) { var m = r.Map; return $"enabled: {B(r.Enabled)}\nrxMap: \n   ail: {m.Ail}\n   ele: {m.Ele}\n   thr: {m.Thr}\n   rud: {m.Rud}\n   gain: {m.Gain}\n   col: {m.Col}\n   bank: {m.Bank}\n   rescue: {m.Rescue}\n"; }
}

public sealed partial class EdgeRadio
{
    string dir = "";
    /// <summary>Opens the radio kept in a folder. Missing or damaged files give the flybarless default; never throws.</summary>
    public static EdgeRadio Load(string dir)
    {
        var r = new EdgeRadio { dir = dir ?? "" }; EdgeModel? m = null;
        try { if (Text("radio.yml") is { } t) EdgeYaml.ReadRadio(t, r); if (Text("model.yml") is { } y) { var i = EdgeYaml.Read(y); if (i.Ok) m = i.Model; else File.Copy(Path.Combine(r.dir, "model.yml"), Path.Combine(r.dir, "model.bad.yml"), true); } } catch (Exception) { }
        r.Model = m ?? EdgeModels.Flybarless(); return r;
        string? Text(string f) { string p = Path.Combine(r.dir, f); return r.dir != "" && File.Exists(p) && new FileInfo(p).Length <= EdgeYaml.MaxChars ? File.ReadAllText(p) : null; }
    }
    /// <summary>Not empty when the last Save could not write.</summary>
    public string SaveError { get; private set; } = "";
    public void Save()
    {
        if (dir == "") return; SaveError = "";
        for (int i = 0; i < NT; i++) if (model.Timers[i].Persistent) model.Timers[i].Value = tVal[i];
        for (int i = 0; i < NL; i++) if (model.Logical[i].Func == LogicFunc.Sticky) model.Logical[i].State = lsState[fm * NL + i];
        try { Directory.CreateDirectory(dir); Put("model.yml", EdgeYaml.Write(model)); Put("radio.yml", EdgeYaml.WriteRadio(this)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { SaveError = "The radio settings could not be saved."; }
        void Put(string f, string text) { string p = Path.Combine(dir, f); File.WriteAllText(p + ".tmp", text); File.Move(p + ".tmp", p, true); }
    }
    /// <summary>Takes over a model file from a real radio. If it cannot be used the current model stays. Call Save() to keep it.</summary>
    public ImportResult ImportYaml(string text) { var r = EdgeYaml.Read(text); if (r.Ok) Model = r.Model!; return r; }
}
