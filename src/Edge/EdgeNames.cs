using System; using System.Collections.Generic; using System.Globalization;
namespace HeliSim.Edge;

/// <summary>Valid source and switch names, for pick lists, labels and checks.</summary>
public static class EdgeNames
{
    public static readonly string[] Sticks = { "Rud", "Ele", "Thr", "Ail" }, Pots = { "S1", "S2" }, SwitchIds = { "SA", "SB", "SC", "SD", "SE", "SF", "SG", "SH" }, Trims = { "TrimRud", "TrimEle", "TrimThr", "TrimAil" }, Telemetry = { "RPM", "VBat", "Curr", "Capa" };
    /// <summary>SF and SH have two positions on RadioMaster radios (up and down only); the rest have three.</summary>
    public static bool TwoPosition(int sw) => sw is 5 or 7;
    public static readonly string[] CurveFunctions = { "---", "x>0", "x<0", "|x|", "f>0", "f<0", "|f|" };

    public static List<string> Sources(EdgeModel? m = null)
    {
        var l = new List<string> { "" }; l.AddRange(Sticks); l.AddRange(Pots); l.AddRange(SwitchIds);
        for (int i = 1; i <= EdgeModel.MaxInputs; i++) if (m == null || m.InputNames[i - 1] != "" || m.Inputs.Exists(x => x.Input == i)) l.Add("I" + i);
        l.Add("MAX"); l.Add("MIN"); l.AddRange(Trims); for (int i = 1; i <= 3; i++) l.Add("CYC" + i);
        for (int i = 1; i <= EdgeModel.MaxChannels; i++) l.Add("CH" + i); for (int i = 1; i <= EdgeModel.MaxGVars; i++) l.Add("GV" + i);
        for (int i = 1; i <= EdgeModel.MaxLogical; i++) if (m == null || m.Logical[i - 1].Func != LogicFunc.None) l.Add("L" + i);
        for (int i = 1; i <= EdgeModel.MaxTimers; i++) l.Add("Tmr" + i); l.AddRange(Telemetry); return l;
    }
    public static List<string> Switches(EdgeModel? m = null)
    {
        var l = new List<string> { "" };
        for (int s = 0; s < 8; s++) for (int p = 0; p < 3; p++) if (p != 1 || !TwoPosition(s)) l.Add(SwitchIds[s] + p);
        for (int i = 1; i <= EdgeModel.MaxLogical; i++) if (m == null || m.Logical[i - 1].Func != LogicFunc.None) l.Add("L" + i);
        for (int i = 0; i < EdgeModel.MaxModes; i++) l.Add("FM" + i); l.Add("ON"); l.Add("ONE"); return l;
    }
    /// <summary>"SA0" as "SA↑", "" as "---", an input or channel with its given name.</summary>
    public static string Label(string name, EdgeModel? m = null)
    {
        if (string.IsNullOrEmpty(name)) return "---"; string not = ""; if (name[0] == '!') { not = "!"; name = name[1..]; }
        if (name.Length == 3 && name[0] == 'S' && name[2] is >= '0' and <= '2') return not + name[..2] + (name[2] == '0' ? "↑" : name[2] == '1' ? "-" : "↓");
        if (m != null && name.Length > 1 && int.TryParse(name.AsSpan(name.StartsWith("CH") ? 2 : 1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1)
        {
            if (name[0] == 'I' && n <= EdgeModel.MaxInputs && m.InputNames[n - 1] != "") return not + m.InputNames[n - 1];
            if (name.StartsWith("CH") && n <= EdgeModel.MaxChannels && m.Outputs[n - 1].Name != "") return $"{not}CH{n}:{m.Outputs[n - 1].Name}";
        }
        return not + name;
    }
}
