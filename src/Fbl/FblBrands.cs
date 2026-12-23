using System; using System.Collections.Generic; using System.Globalization; using System.Linq;
using HeliSim.Physics;
namespace HeliSim.Fbl;

/// <summary>How well the sim can act on a setting. None is shown, labelled "no effect in the sim".</summary>
public enum Effect { Full, Approximate, None }

/// <summary>Where a range or default comes from. Maker: read in the maker's manual, wiki or source code. Reported: second-hand,
/// not checked against the maker. Sim: unknown, chosen for this sim. Sources are listed in docs/research/fbl.md.</summary>
public enum Basis { Maker, Reported, Sim }

/// <summary>Changes a tune from the value of one setting, for one helicopter.</summary>
public delegate void FblApply(FblTune t, double value, HeliConfig c);

/// <summary>One setting under the brand's own name. Values are in the brand's own numbers; Options makes it a choice (value = index).</summary>
public sealed record FblParam(string Id, string Label, string Unit, double Min, double Max, double Step, double Default, bool PerBank, string[]? Options, string Help, Effect Effect, FblApply Apply)
{
    public Basis RangeBasis = Basis.Sim, DefaultBasis = Basis.Sim;
    public bool Late;                                       // sign changes: applied after everything else
    public Func<HeliConfig, int, double>? Start;            // starting value where it depends on the helicopter or bank
    /// <summary>What a fresh set-up holds, for this helicopter and bank.</summary>
    public double StartFor(HeliConfig c, int bank) => Clean(Start?.Invoke(c, bank) ?? Default);
    /// <summary>Nearest legal value.</summary>
    public double Clean(double v) => double.IsFinite(v) ? Math.Round(M.Clamp(Math.Round(v / Step) * Step, Min, Max), 6) : Default;
    public string Show(double v)
    {
        if (Options != null) return Options[Math.Clamp((int)Math.Round(v), 0, Options.Length - 1)];
        int d = Step >= 1 ? 0 : Step >= 0.1 ? 1 : 2; string s = v.ToString("F" + d, CultureInfo.InvariantCulture);
        return Unit == "" ? s : Unit is "%" or "°" or "x" ? s + Unit : $"{s} {Unit}";
    }
}
public sealed record FblPage(string Title, FblParam[] Params);

/// <summary>What to look at on the bench during a set-up step.</summary>
public enum BenchCheck { None, Collective, CyclicStick, CyclicGyro, RudderStick, RudderGyro }
/// <summary>One step of the guided first set-up.</summary>
public sealed record FblStep(string Title, string Text, string[] Params, BenchCheck Check = BenchCheck.None);

public sealed record FblBrand(string Id, string Name, FblPage[] Pages)
{
    public string Follows = "";                             // which product and version the pages follow
    public FblStep[] Setup = Array.Empty<FblStep>();
    public string[] Unknown = Array.Empty<string>();        // directions a new unit cannot know: first set-up starts them at random
    public Action<FblTune, Func<string, double>, HeliConfig>? Finish; // effects that need several settings at once
    Dictionary<string, FblParam>? byId;
    public IEnumerable<FblParam> All => Pages.SelectMany(p => p.Params);
    public FblParam? Find(string id) => (byId ??= All.ToDictionary(p => p.Id)).GetValueOrDefault(id);
}

public static class FblBrands
{
    public static readonly FblBrand[] All = { BrandRotorflight.Make(), BrandSpirit.Make(), BrandVBar.Make(), BrandBeastX.Make(), BrandBrain.Make(), BrandAlign.Make() };
    public static FblBrand Find(string id) => All.FirstOrDefault(b => b.Id == id) ?? All[0];
}

/// <summary>Helpers to write a brand's pages as data. Basis strings: range then default, M maker, R reported, S the sim's own.</summary>
static class Kit
{
    public static readonly string[] OffOn = { "Off", "On" }, NorRev = { "Normal", "Reversed" };
    static Basis B(char c) => c switch { 'M' => Basis.Maker, 'R' => Basis.Reported, _ => Basis.Sim };
    /// <summary>A number. No action means no effect in the sim.</summary>
    public static FblParam Num(string id, string label, string unit, double min, double max, double step, double def, string basis, string help, FblApply? a = null, bool bank = true, bool approx = false, Func<HeliConfig, int, double>? start = null, bool late = false)
        => new(id, label, unit, min, max, step, def, bank, null, help, a == null ? Effect.None : approx ? Effect.Approximate : Effect.Full, a ?? ((_, _, _) => { })) { RangeBasis = B(basis[0]), DefaultBasis = B(basis[1]), Start = start, Late = late };
    /// <summary>A choice.</summary>
    public static FblParam Pick(string id, string label, string[] options, int def, string basis, string help, FblApply? a = null, bool bank = false, bool approx = false, Func<HeliConfig, int, double>? start = null, bool late = false)
        => new(id, label, "", 0, options.Length - 1, 1, def, bank, options, help, a == null ? Effect.None : approx ? Effect.Approximate : Effect.Full, a ?? ((_, _, _) => { })) { RangeBasis = B(basis[0]), DefaultBasis = B(basis[1]), Start = start, Late = late };
    /// <summary>A two-way direction that is right at Normal on the sim's helicopters.</summary>
    public static FblParam Dir(string id, string label, string help, Action<FblTune> flip) => Pick(id, label, NorRev, 0, "MS", help, (t, v, _) => { if (v > 0.5) flip(t); }, late: true);

    /// <summary>Brand number to multiplier: its default is 1. Capped where the loop would long since be shaking.</summary>
    public static double G(double v, double def, double cap = 4) => M.Clamp(v / def, 0, cap);
    public static void Rate(FblTune t, int axis, double degPerSec) => t.MaxRate[axis] = degPerSec;
    public static void Cyc(double[] a, double k) { a[0] *= k; a[1] *= k; }
    public static double Pct(HeliConfig c, double fraction) => fraction * c.MaxCollective / M.Deg;

    // --- wrong directions. A reversed output turns both the stick and the gyro correction round; a reversed sensor only the correction.
    public static void Output(FblTune t, int axis) { t.GyroReversed[axis] = !t.GyroReversed[axis]; t.MaxRate[axis] = -t.MaxRate[axis]; }
    public static void Collective(FblTune t) { t.CollectiveMax = -t.CollectiveMax; t.CollectiveMin = -t.CollectiveMin; }
    public static void RotorTurnsOtherWay(FblTune t) { t.TailCollectiveFF = -t.TailCollectiveFF; t.CrossCoupling = -t.CrossCoupling; }
    /// <summary>Unit fitted as told (0), turned round (1), upside down (2), or upside down and turned round (3).</summary>
    public static void Mounting(FblTune t, int how) { if (how is 1 or 3) t.GyroReversed[1] = !t.GyroReversed[1]; if (how is 1 or 2) t.GyroReversed[0] = !t.GyroReversed[0]; if (how >= 2) t.GyroReversed[2] = !t.GyroReversed[2]; }
    /// <summary>120 degree swash with one servo at the back and one each side in front, each running normally (1) or backwards (-1).</summary>
    public static void Servos(FblTune t, double back, double left, double right)
    {
        double sides = (left + right) / 2, col = (back + left + right) / 3, pitch = (2 * back + sides) / 3, tilt = (sides - back) / 2;
        t.CollectiveMax *= col; t.CollectiveMin *= col; t.CollectiveToPitch += 8 * tilt; Axis(0, sides); Axis(1, pitch);
        void Axis(int a, double k) { if (k < 0) Output(t, a); k = Math.Abs(k); t.P[a] *= k; t.I[a] *= k; t.D[a] *= k; t.F[a] *= k; t.Boost[a] *= k; }
    }
    public static double Sign(double reversed) => reversed > 0.5 ? -1 : 1;
}
