using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.Json;
using HeliSim.Physics;
namespace HeliSim.Fbl;

/// <summary>Stored flight controller settings of one helicopter: the chosen brand, and each brand's own values in three banks.
/// Only values that differ from the starting ones are kept, so better defaults reach old files.</summary>
public sealed class FblSetup
{
    public const int Banks = 3;
    sealed class Data { public string Brand { get; set; } = ""; public Dictionary<string, Dictionary<string, double[]>> Values { get; set; } = new(); }
    Data d = new(); string file = "";
    public string HeliId { get; private set; } = ""; public HeliConfig Heli { get; private set; } = HeliConfig.Trex700();
    /// <summary>Why the last load fell back to defaults; empty when all is well.</summary>
    public string Problem { get; private set; } = "";
    public FblBrand Current => FblBrands.Find(d.Brand);
    /// <summary>Brand id. Changing it keeps each brand's own values.</summary>
    public string Brand { get => Current.Id; set => d.Brand = FblBrands.Find(value).Id; }

    public static FblSetup Load(string dir, string heliId)
    {
        var s = new FblSetup { HeliId = heliId, Heli = HeliConfig.All.FirstOrDefault(h => h.Id == heliId) ?? HeliConfig.Trex700(), file = Path.Combine(dir, $"fbl_{heliId}.json") };
        if (!File.Exists(s.file)) return s;
        try { s.d = JsonSerializer.Deserialize<Data>(File.ReadAllText(s.file)) ?? new(); s.Tidy(); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            s.d = new(); s.Problem = "The saved flight controller settings could not be read, so these are the defaults.";
            try { File.Copy(s.file, s.file + ".bad", true); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
        return s;
    }
    void Tidy()
    {   // drop what this version does not know, pull the rest into range
        d.Brand ??= ""; d.Values ??= new();
        foreach (var (b, vals) in d.Values.ToArray())
        {
            var brand = FblBrands.All.FirstOrDefault(x => x.Id == b); if (brand == null || vals == null) { d.Values.Remove(b); continue; }
            foreach (var (id, v) in vals.ToArray()) if (brand.Find(id) is not { } p || v is not { Length: Banks }) vals.Remove(id); else for (int i = 0; i < Banks; i++) v[i] = p.Clean(v[i]);
        }
    }
    public void Save()
    {
        if (file == "") return; Directory.CreateDirectory(Path.GetDirectoryName(file)!); string tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(d, new JsonSerializerOptions { WriteIndented = true })); File.Move(tmp, file, true);
    }

    FblParam Param(string id) => Current.Find(id) ?? throw new ArgumentException($"{Current.Name} has no setting '{id}'");
    static int Check(int bank) => bank is >= 0 and < Banks ? bank : throw new ArgumentOutOfRangeException(nameof(bank));
    public double Start(string id, int bank) => Param(id).StartFor(Heli, Check(bank));
    public double Get(string id, int bank) => d.Values.TryGetValue(Brand, out var b) && b.TryGetValue(id, out var v) ? v[Check(bank)] : Start(id, bank);
    /// <summary>Set one value; settings that are not banked change in all three.</summary>
    public void Set(string id, int bank, double value)
    {
        var p = Param(id); Check(bank); value = p.Clean(value); var v = new double[Banks]; for (int i = 0; i < Banks; i++) v[i] = i == bank || !p.PerBank ? value : Get(id, i);
        if (!d.Values.TryGetValue(Brand, out var b)) d.Values[Brand] = b = new();
        if (Enumerable.Range(0, Banks).All(i => v[i] == p.StartFor(Heli, i))) b.Remove(id); else b[id] = v;
    }
    public bool Changed(string id, int bank) => Get(id, bank) != Start(id, bank);
    /// <summary>Settings that differ from the starting values in this bank.</summary>
    public List<FblParam> Changes(int bank) => Current.All.Where(p => Changed(p.Id, bank)).ToList();
    public void Reset(string id, int bank) => Set(id, bank, Start(id, bank));
    /// <summary>Everything of the current brand back to its starting values.</summary>
    public void ResetToDefaults() => d.Values.Remove(Brand);
    public void CopyBank(int from, int to) { Check(from); Check(to); foreach (var p in Current.All) if (p.PerBank) Set(p.Id, to, Get(p.Id, from)); }

    /// <summary>The current brand's values, to undo a set-up that is abandoned halfway.</summary>
    public Dictionary<string, double[]> Snapshot() => d.Values.TryGetValue(Brand, out var b) ? b.ToDictionary(x => x.Key, x => (double[])x.Value.Clone()) : new();
    public void Restore(Dictionary<string, double[]> s) => d.Values[Brand] = s.ToDictionary(x => x.Key, x => (double[])x.Value.Clone());
    /// <summary>First set-up: a unit fresh from the box does not know which way anything moves. At least one direction is wrong.</summary>
    public void ScrambleDirections(Random r)
    {
        var u = Current.Unknown; if (u.Length == 0) return; int sure = r.Next(u.Length);
        for (int i = 0; i < u.Length; i++) Set(u[i], 0, i == sure || r.Next(2) == 0 ? 1 : 0);
    }

    public FblTune Compile(int bank, HeliConfig c)
    {
        var t = FblTune.For(c); var b = Current; Check(bank);
        foreach (var p in b.All) if (!p.Late) p.Apply(t, Get(p.Id, bank), c);
        b.Finish?.Invoke(t, id => Get(id, bank), c);
        foreach (var p in b.All) if (p.Late) p.Apply(t, Get(p.Id, bank), c);
        return t;
    }
}

/// <summary>What the swash and tail do on the bench with a given tune: signs to compare with what they should do.</summary>
public static class FblBench
{
    /// <summary>Swash tilt right and forward, -1..1, for sticks and for the helicopter being turned by hand (rate right, nose down).</summary>
    public static (double right, double forward, double up) Swash(FblTune t, double ail, double ele, double col, double handRight, double handForward)
    {
        double S(int a, double stick, double hand) => M.Clamp(Math.Sign(t.MaxRate[a]) * stick * Math.Min(1, t.F[a]) - (t.GyroReversed[a] ? -1 : 1) * hand * Math.Min(1, t.P[a]), -1, 1);
        return (S(0, ail, handRight), M.Clamp(S(1, ele, handForward) + t.CollectiveToPitch / 8 * col, -1, 1), col * M.Clamp(col > 0 ? t.CollectiveMax : t.CollectiveMin, -1, 1));
    }
    /// <summary>Tail thrust that pushes the nose right, for the rudder stick and for the nose being turned right by hand.</summary>
    public static double Tail(FblTune t, double rud, double handRight) => M.Clamp(Math.Sign(t.MaxRate[2]) * rud - (t.GyroReversed[2] ? -1 : 1) * handRight, -1, 1);
}
