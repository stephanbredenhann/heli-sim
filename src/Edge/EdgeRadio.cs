using System; using System.Globalization; using HeliSim.Physics;
namespace HeliSim.Edge;

/// <summary>Runs an EdgeTX model the way the firmware (2.11) does: same integer arithmetic, same order of work, 10 ms clock.
/// After editing Model call Apply(). Step does not allocate. Step, Apply and Save belong on one thread.</summary>
public sealed partial class EdgeRadio
{
    // Source codes. A negative code is an inverted source.
    internal const int SInput = 1, SStick = 40, SPot = 44, SSw = 46, SMax = 54, SMin = 55, STrim = 56, SCyc = 60, SCh = 70, SGv = 110, SLs = 120, STmr = 190, STele = 200;
    // Switch codes: 1..24 positions, then these. A negative code is negated.
    const int WLs = 30, WFm = 100, WOn = 110, WOne = 111;
    const int NI = EdgeModel.MaxInputs, NC = EdgeModel.MaxChannels, NF = EdgeModel.MaxModes, NL = EdgeModel.MaxLogical, NG = EdgeModel.MaxGVars, NX = EdgeModel.MaxMixes, NT = EdgeModel.MaxTimers, Init = -32768, MaxAct = 0xffff, Undefined = int.MinValue;

    EdgeModel model = new();
    /// <summary>The model being flown. Assigning one starts it fresh; after changing fields of it call Apply().</summary>
    public EdgeModel Model { get => model; set { model = value ?? new(); Apply(); Reset(); } }
    public bool Enabled;
    public RxMap Map = new();
    public RadioHardware Hardware;
    /// <summary>Set once the hold switch position is really known. Until then ToControls keeps throttle hold on.</summary>
    public bool SwitchesKnown;
    /// <summary>What telemetry sources read: RPM, volts x 10, amps x 10, mAh. Only used while TelemetryOn.</summary>
    public readonly double[] Telemetry = new double[4]; public bool TelemetryOn;
    /// <summary>Channels after outputs, -1..1 (to 1.5 with extended limits). Mixes: the same before outputs.</summary>
    public double[] Channels { get; } = new double[NC];
    public double[] Mixes { get; } = new double[NC];
    public int FlightMode { get; private set; }
    public bool[] Logical { get; } = new bool[NL];
    /// <summary>Which lines are working right now, by their place in Model.Mixes and Model.Inputs.</summary>
    public bool[] ActiveMixes { get; } = new bool[NX];
    public bool[] ActiveInputs { get; } = new bool[EdgeModel.MaxInputLines];
    /// <summary>Counts up each time a "play sound" function starts; LastSound is its number.</summary>
    public int SoundCount { get; private set; }
    public int LastSound { get; private set; }

    struct Val { public bool Src; public int V; }
    struct CurveC { public int Type; public Val V; public bool Any; }
    struct ExpoC { public int Chn, Src, Mode, Sw, Off, Trim, Scale, Line; public Val W, O; public CurveC C; }
    struct MixC { public int Ch, Src, Sw, Off, Mltpx, DUp, DDn, SUp, SDn, SMul, Line; public bool Trim; public Val W, O; public CurveC C; }
    struct LimC { public int Min, Max, Ofs, Curve; public bool Rev, Sym; }
    struct LsC { public LogicFunc F; public int A, B, Y, T1, T2, And, Delay, Dur; public bool Inst, NoMax; }
    struct FnC { public int Sw, Idx, Val, Src; public SpecialFunc F; public GVarAdjust Adj; }
    struct FmC { public int Sw, In, Out; }
    struct TmC { public TimerMode Mode; public int Sw, Start; }
    sealed class CrvC { public bool Smooth; public int[]? X; public int[] Y = new int[5]; }
    sealed class Program
    {
        public EdgeModel M = null!; public ExpoC[] Expo = Array.Empty<ExpoC>(); public MixC[] Mix = Array.Empty<MixC>(); public LimC[] Lim = new LimC[NC];
        public CrvC[] Crv = new CrvC[EdgeModel.MaxCurves]; public LsC[] Ls = new LsC[NL]; public int LsUsed; public FnC[] Fn = Array.Empty<FnC>(); public FmC[] Fm = new FmC[NF]; public TmC[] Tm = new TmC[NT];
        public int[] Gv = new int[NF * NG], GvMin = new int[NG], GvMax = new int[NG]; public bool[] GvPrec = new bool[NG]; public Trim[] Tr = new Trim[NF * 4];
        public int SwashType, Ring, SCol, SAil, SEle, WCol, WAil, WEle, ThrSrc; public bool ExtTrim, ThrRev, ThrTrim;
    }
    Program p = null!;

    // Running state, named as in the firmware.
    readonly int[] stick = new int[4], pot = new int[2], swPos = new int[8], tele = new int[4], anas = new int[NI], vTrim = new int[NI], trims = new int[4], cyc = new int[3], chans = new int[NC], exChans = new int[NC], outs = new int[NC], safety = new int[NC], sum = new int[NC];
    readonly int[] mNow = new int[NX], mPrev = new int[NX], mDelay = new int[NX], act = new int[NX], fpAct = new int[NF];
    readonly bool[] actMix = new bool[NX], fnOn = new bool[EdgeModel.MaxFunctions];
    readonly int[] lsLast = new int[NF * NL], lsDur = new int[NF * NL], lsTimer = new int[NF * NL], lsPhase = new int[NF * NL], lsDelta = new int[NF * NL]; readonly bool[] lsState = new bool[NF * NL];
    readonly int[] tVal = new int[NT], t10 = new int[NT], tState = new int[NT], tCnt = new int[NT], tSum = new int[NT], anas0 = new int[NI];
    int fm, lastFm = 255, fade, fadeDelta, cnt100; double clock; bool firstDone;

    public EdgeRadio() { Array.Fill(safety, Undefined); Apply(); Reset(); }

    /// <summary>Takes up edits to Model without disturbing what is running (timers, latched switches, slow mixes).</summary>
    public void Apply() => p = Compile(model);

    /// <summary>As if the model had just been selected.</summary>
    public void Reset()
    {
        Array.Clear(anas); Array.Fill(vTrim, -1); Array.Clear(cyc); Array.Clear(chans); Array.Clear(exChans); Array.Clear(outs); Array.Fill(safety, Undefined);
        Array.Clear(mNow); Array.Clear(mPrev); Array.Clear(mDelay); Array.Clear(act); Array.Clear(fpAct); Array.Clear(fnOn);
        Array.Fill(lsLast, Init); Array.Clear(lsDur); Array.Clear(lsTimer); Array.Clear(lsPhase); Array.Clear(lsDelta); Array.Clear(lsState);
        for (int i = 0; i < NL; i++) if (model.Logical[i] is { Func: LogicFunc.Sticky, Persistent: true, State: true }) for (int f = 0; f < NF; f++) lsLast[f * NL + i] = 1;
        for (int i = 0; i < NT; i++) { TimerReset(i); if (model.Timers[i].Persistent) tVal[i] = model.Timers[i].Value; }
        fm = 0; lastFm = 255; fade = fadeDelta = cnt100 = 0; clock = 0; firstDone = false;
        // Until the first Step the outputs sit where a receiver would hold them: everything centred, throttle off.
        Array.Clear(Channels); Array.Clear(Mixes); Array.Clear(Logical); Array.Clear(ActiveMixes); Array.Clear(ActiveInputs); FlightMode = 0;
        if (Map.Thr is >= 1 and <= NC) Channels[Map.Thr - 1] = -1;
    }

    // ---------------------------------------------------------------- arithmetic (maths.cpp, edgetx.h, curves.cpp)
    internal static int DivRound(int n, int d) => d == 0 ? 0 : (n < 0) ^ (d < 0) ? (n - d / 2) / d : (n + d / 2) / d;
    internal static int Pct(int x) => DivRound(x * 1024, 100);
    static int Pct10(int x) => DivRound(x * 1024, 1000);
    static int Lim(int lo, int v, int hi) => v < lo ? lo : v > hi ? hi : v;
    static uint ExpoU(uint x, uint k) { k = (uint)DivRound((int)k * 256, 100); uint v = (x * x * k) >> 8; v *= x; v >>= 12; v += (256 - k) * x + 128; return v >> 8; }
    internal static int Expo(int x, int k)
    {
        if (k == 0) return x; bool neg = x < 0; if (neg) x = -x; if (x > 1024) x = 1024;
        int y = k < 0 ? 1024 - (int)ExpoU((uint)(1024 - x), (uint)-k) : (int)ExpoU((uint)x, (uint)k); return neg ? -y : y;
    }
    static int IntPol(CrvC c, int x)
    {
        int n = c.Y.Length, erg; x += 1024;
        if (x <= 0) erg = c.Y[0] * 256; else if (x >= 2048) erg = c.Y[n - 1] * 256;
        else
        {
            int a = 0, b = 0, i;
            if (c.X != null) { for (i = 0; i < n - 1; i++) { a = b; b = i == n - 2 ? 2048 : 1024 + Pct(c.X[i + 1]); if (x <= b) break; } if (i > n - 2) i = n - 2; }
            else { int d = 2048 / (n - 1); i = x / d; if (i > n - 2 && x >= (n - 1) * d) return (short)(c.Y[n - 1] * 256) / 25; a = i * d; b = a + d; } // the radio reads one point too far here (last 1 to 8 steps of travel)
            erg = c.Y[i] * 256 + (b == a ? 0 : (x - a) * (c.Y[i + 1] - c.Y[i]) * 256 / (b - a));
        }
        return (short)erg / 25;
    }
    static int Slope(CrvC c, int i)
    {
        int dy = 1024 * (c.Y[i + 1] - c.Y[i]); if (c.X == null) return dy / (200 / (c.Y.Length - 1)); int dx = c.X[i + 1] - c.X[i]; return dx > 0 ? dy / dx : 0;
    }
    static int Tangent(CrvC c, int i)
    {
        int n = c.Y.Length; if (i == 0) return Slope(c, 0); if (i == n - 1) return Slope(c, n - 2);
        int d0 = Slope(c, i - 1), d1 = Slope(c, i), m = (d0 + d1) / 2;
        if (d0 == 0 || d1 == 0 || (d0 > 0 && d1 < 0) || (d0 < 0 && d1 > 0)) return 0;
        if (1024 * m / d0 > 3072) return 3 * d0; if (1024 * m / d1 > 3072) return 3 * d1; return m;
    }
    static int Spline(CrvC c, int x)
    {
        int n = c.Y.Length; x = Lim(-1024, (short)x, 1024);
        for (int i = 0; i < n - 1; i++)
        {
            int p0 = c.X != null ? i > 0 ? Pct(c.X[i]) : -1024 : -1024 + i * 2048 / (n - 1), p3 = c.X != null ? i < n - 2 ? Pct(c.X[i + 1]) : 1024 : -1024 + (i + 1) * 2048 / (n - 1);
            if (x < p0 || x > p3) continue;
            int y0 = Pct(c.Y[i]), y3 = Pct(c.Y[i + 1]), m0 = Tangent(c, i), m3 = Tangent(c, i + 1), h = p3 - p0, t = h > 0 ? 1024 * (x - p0) / h : 0, t2 = t * t / 1024, t3 = t2 * t / 1024;
            int y = y0 * (2 * t3 - 3 * t2 + 1024) + h * (m0 * (t3 - 2 * t2 + t) / 1024) + y3 * (-2 * t3 + 3 * t2) + h * (m3 * (t3 - t2) / 1024); return (short)(y / 1024);
        }
        return 0;
    }
    static int CustomCurve(Program p, int x, int idx) { var c = p.Crv[idx]; return c.Smooth ? Spline(c, x) : IntPol(c, x); }
    int ApplyCurve(Program p, int x, in CurveC c)
    {
        switch (c.Type)
        {
            case 0: { int k = Field(p, c.V, -100, 100); if (k > 0 && x < 0) return unchecked(x * (1000 - k)) / 1000; if (k < 0 && x > 0) return unchecked(x * (1000 + k)) / 1000; return x; }
            case 1: return Expo(x, Field(p, c.V, -100, 100) / 10);
            case 2: return c.V.V switch { 1 => x < 0 ? 0 : x, 2 => x > 0 ? 0 : x, 3 => x < 0 ? -x : x, 4 => x > 0 ? 1024 : 0, 5 => x < 0 ? -1024 : 0, 6 => x > 0 ? 1024 : -1024, _ => x };
            default: { int k = c.V.V; if (k < 0) { x = -x; k = -k; } return k is > 0 and <= EdgeModel.MaxCurves ? CustomCurve(p, x, k - 1) : x; }
        }
    }
    /// <summary>getSourceNumFieldValue: result in tenths.</summary>
    int Field(Program p, in Val v, int min, int max)
    {
        int r; if (v.Src) { r = Get(p, v.V); int a = Math.Abs(v.V); if (a is >= SGv and < SGv + NG) { if (!p.GvPrec[a - SGv]) r *= 10; } else r = DivRound(r * 1000, 1024); } else r = v.V * 10;
        return Lim(min * 10, r, max * 10);
    }

    // ---------------------------------------------------------------- sources and switches
    int Get(Program p, int s)
    {
        if (s < 0) return -Get(p, -s);
        if (s < SStick) return s == 0 ? 0 : anas[s - SInput]; if (s < SPot) return stick[s - SStick]; if (s < SSw) return pot[s - SPot]; if (s < SMax) return swPos[s - SSw] * 1024;
        if (s == SMax) return 1024; if (s == SMin) return -1024; if (s < SCyc) return 8 * TrimValue(p, fm, s - STrim); if (s < SCh) return cyc[s - SCyc]; if (s < SGv) return exChans[s - SCh];
        if (s < SLs) return p.Gv[GvMode(p, fm, s - SGv) * NG + s - SGv]; if (s < STmr) return lsState[fm * NL + s - SLs] ? 1024 : -1024; return s < STele ? tVal[s - STmr] : tele[s - STele];
    }
    bool On(int w)
    {
        if (w == 0) return true; int a = w < 0 ? -w : w; bool r;
        if (a < WLs) r = swPos[(a - 1) / 3] == (a - 1) % 3 - 1; else if (a < WFm) r = lsState[fm * NL + a - WLs]; else if (a < WOn) r = a - WFm == fm; else r = a == WOn || !firstDone;
        return w > 0 ? r : !r;
    }
    static int GvMode(Program p, int f, int g)
    {
        for (int i = 0; i < NF; i++) { if (f == 0) return 0; int v = p.Gv[f * NG + g]; if (v <= 1024) return f; int r = v - 1025; if (r >= f) r++; f = r > 8 ? 0 : r; }
        return 0;
    }
    void SetGv(Program p, int g, int v) { int f = GvMode(p, fm, g); if (p.Gv[f * NG + g] == v) return; p.Gv[f * NG + g] = v; p.M.FlightModes[f].GVars[g] = v; }
    static int TrimValue(Program p, int f, int t)
    {
        int r = 0; for (int i = 0; i < NF; i++) { ref var v = ref p.Tr[f * 4 + t]; if (v.Off) return r; if (v.UseMode == f || f == 0) return r + v.Value; f = v.UseMode; if (v.Add) r += v.Value; }
        return 0;
    }
    static void SetTrim(Program p, int f, int t, int value)
    {
        for (int i = 0; i < NF; i++)
        {
            ref var v = ref p.Tr[f * 4 + t]; if (v.Off) return;
            if (v.UseMode == f || f == 0) { v.Value = value; p.M.FlightModes[f].Trims[t].Value = value; return; }
            if (!v.Add) f = v.UseMode; else { v.Value = Lim(-512, value - TrimValue(p, v.UseMode, t), 512); p.M.FlightModes[f].Trims[t].Value = v.Value; return; }
        }
    }
    /// <summary>Trim in use now (0 Rud, 1 Ele, 2 Thr, 3 Ail), and what the trim buttons do: change it in whichever flight mode owns it.</summary>
    public int GetTrim(int stick) => (uint)stick < 4 ? TrimValue(p, fm, stick) : 0;
    public void SetTrim(int stick, int value) { if ((uint)stick < 4) { int m = p.ExtTrim ? 512 : 128; SetTrim(p, fm, stick, Lim(-m, value, m)); } }
    int StickTrim(Program p, int t, int v)
    {
        if (t < 0) return 0; int r = trims[t];
        if (t == 2) { if (p.ThrRev) r = -r; if (p.ThrTrim) { r += p.ExtTrim ? 1024 : 256; r = r * (1024 - v) / 2048; } }
        return r;
    }
    int SourceTrim(Program p, int src, int v)
    {
        int a = Math.Abs(src), o = a is >= SStick and < SPot ? a - SStick : a is >= SInput and < SInput + NI ? vTrim[a - SInput] : -1; if (o < 0) return 0; int r = StickTrim(p, o, v); return src < 0 ? -r : r;
    }

    // ---------------------------------------------------------------- one flight mode (evalFlightModeMixes)
    void Inputs(Program p, bool normal)
    {
        int cur = -1; if (normal) Array.Clear(ActiveInputs);
        for (int i = 0; i < p.Expo.Length; i++)
        {
            ref var e = ref p.Expo[i]; if (e.Chn == cur || (e.Off & 1 << fm) != 0 || !On(e.Sw)) continue;
            int v = Get(p, e.Src); if (Math.Abs(e.Src) >= STele && e.Scale > 0) v = (int)Math.Clamp(v * 1024L / e.Scale, -1024, 1024); v = Lim(-1024, v, 1024);
            if (v < 0 ? (e.Mode & 1) == 0 : (e.Mode & 2) == 0) { anas[e.Chn] = 0; continue; }
            if (normal) ActiveInputs[e.Line] = true; cur = e.Chn; if (e.C.Any) v = ApplyCurve(p, v, e.C);
            v = DivRound(v * Field(p, e.W, -100, 100), 1000); int o = Field(p, e.O, -100, 100); if (o != 0) v += DivRound(Pct(o), 10);
            int a = Math.Abs(e.Src); vTrim[cur] = e.Trim >= 0 ? e.Trim : e.Trim == -1 && a is >= SStick and < SPot ? a - SStick : -1; anas[cur] = v;
        }
        for (int t = 0; t < 4; t++) trims[t] = TrimValue(p, fm, t) * 2;
    }

    void Swash(Program p)
    {
        int e = Get(p, p.SEle), a = Get(p, p.SAil);
        if (p.Ring != 0) { long v = (long)e * e + (long)a * a; int q = Pct(p.Ring); if (v > (long)q * q) { int d = (int)Math.Sqrt(v); e = e * q / d; a = a * q / d; } }
        int vp = (e + SourceTrim(p, p.SEle, 0)) * p.WEle / 100, vr = (a + SourceTrim(p, p.SAil, 0)) * p.WAil / 100, vc = Get(p, p.SCol) * p.WCol / 100;
        static int X(int x) => x - x / 8 - x / 128 - x / 512;
        switch (p.SwashType)
        {
            case 1: vr = X(vr); cyc[0] = vc - vp; cyc[1] = vc + vp / 2 + vr; cyc[2] = vc + vp / 2 - vr; break;
            case 2: vp = X(vp); cyc[0] = vc - vr; cyc[1] = vc + vr / 2 + vp; cyc[2] = vc + vr / 2 - vp; break;
            case 3: cyc[0] = vc - vp; cyc[1] = vc + vp + vr; cyc[2] = vc + vp - vr; break;
            case 4: cyc[0] = vc - vp; cyc[1] = vc + vr; cyc[2] = vc - vr; break;
        }
    }

    void Mode(Program p, bool normal, int tick)
    {
        Inputs(p, normal); if (tick != 0) LogicalEval(p); if (p.SwashType != 0) Swash(p); else cyc[0] = cyc[1] = cyc[2] = 0;
        Array.Clear(chans); uint dirty = uint.MaxValue; int pass = 0;
        do
        {
            uint passDirty = 0;
            for (int i = 0; i < p.Mix.Length; i++)
            {
                if (normal && pass == 0) actMix[i] = false; ref var m = ref p.Mix[i]; if ((dirty & 1u << m.Ch) == 0) continue;
                bool first = i == 0 || p.Mix[i - 1].Ch != m.Ch; if (first) chans[m.Ch] = 0;
                bool cond = m.Off != 0 || m.Sw != 0; int en = (m.Off & 1 << fm) == 0 && On(m.Sw) ? 4 : 0, v = Get(p, m.Src), sa = Math.Abs(m.Src);
                if (sa is >= SCh and < SCh + NC && sa - SCh != m.Ch)
                {
                    int sc = sa - SCh; uint upper = m.Ch == 0 ? uint.MaxValue : ~((1u << m.Ch) - 1);
                    if ((dirty & 1u << sc & (passDirty | upper)) != 0) passDirty |= 1u << m.Ch;
                    if (sc < m.Ch || pass > 0) v = chans[sc] >> 8; // as 2.11 does: "!" on a channel source is lost here
                }
                if (!cond) en = v;
                bool shape = true;
                if (normal && (en > mNow[i] + 3 || en < mNow[i] - 3)) { if (mDelay[i] == 0) mPrev[i] = mNow[i]; mDelay[i] = en > mNow[i] ? m.DUp : m.DDn; mNow[i] = en; }
                if (normal && mDelay[i] > 0) { mDelay[i] = Math.Max(0, mDelay[i] - tick); if (!cond) v = mPrev[i]; else if (en != 0) continue; }
                else
                {
                    if (normal) mNow[i] = mPrev[i] = en;
                    if (en == 0) { if ((m.SDn != 0 || m.SUp != 0) && m.Mltpx != 2) { if (cond) { v = m.Mltpx == 0 ? 0 : 1024; shape = false; } } else if (cond) continue; }
                }
                if (normal && (!cond || en != 0 || mDelay[i] != 0)) actMix[i] = true;
                if (shape && m.Trim) v += SourceTrim(p, m.Src, v);
                int w = DivRound(Field(p, m.W, -1024, 1024) * 256, 100);
                if (m.SUp != 0 || m.SDn != 0)
                {
                    int ta = act[i], diff = (short)(v - (ta >> 8));
                    if (diff != 0)
                    {
                        if (tick != 0 || !firstDone)
                        {
                            int rate = tick << 19, c = v << 8;
                            if (diff > 0) { if (firstDone && m.SUp > 0) { int n = ta + rate / (m.SMul * m.SUp); if (n < c) c = n; } }
                            else if (firstDone && m.SDn > 0) { int n = ta - rate / (m.SMul * m.SDn); if (n > c) c = n; }
                            act[i] = ta = c;
                        }
                        v = ta >> 8;
                    }
                }
                if (shape && m.C.Type != 0 && m.C.Any) v = ApplyCurve(p, v, m.C);
                int dv = DivRound(unchecked(v * w), 10);
                if (shape) { int o = Field(p, m.O, -1024, 1024); if (o != 0) dv += DivRound(Pct(o), 10) << 8; }
                if (m.C.Type == 0 && m.C.Any) dv = ApplyCurve(p, dv, m.C);
                if (first) chans[m.Ch] = dv;
                else if (m.Mltpx == 2) { chans[m.Ch] = dv; if (normal) for (int k = i - 1; k >= 0 && p.Mix[k].Ch == m.Ch; k--) actMix[k] = false; }
                else if (m.Mltpx == 1) chans[m.Ch] = unchecked((dv >> 8) * chans[m.Ch]) >> 10;
                else chans[m.Ch] = unchecked(chans[m.Ch] + dv);
            }
            tick = 0; dirty &= passDirty;
        } while (++pass < 5 && dirty != 0);
    }

    // ---------------------------------------------------------------- logical switches (switches.cpp)
    int LsValue(Program p, int s)
    {
        int r = Get(p, s); if (s is >= SInput and < SInput + NI) { int t = vTrim[s - SInput]; if (t >= 0) r += t == 2 && p.ThrRev ? -trims[t] : trims[t]; }
        return r;
    }
    void LogicalEval(Program p) { for (int i = 0; i < p.LsUsed; i++) lsState[fm * NL + i] = LogicalOne(p, i); for (int i = p.LsUsed; i < NL; i++) lsState[fm * NL + i] = false; }
    bool LogicalOne(Program p, int i)
    {
        ref var l = ref p.Ls[i]; int k = fm * NL + i; bool r;
        if (l.F == LogicFunc.None || (l.And != 0 && !On(l.And))) { if (l.F is not (LogicFunc.Sticky or LogicFunc.Edge)) lsLast[k] = Init; r = false; }
        else switch (l.F)
        {
            case LogicFunc.And: r = On(l.A) && On(l.B); break;
            case LogicFunc.Or: r = On(l.A) || On(l.B); break;
            case LogicFunc.Xor: r = On(l.A) ^ On(l.B); break;
            case LogicFunc.Timer: r = lsLast[k] <= 0; break;
            case LogicFunc.Sticky: case LogicFunc.Edge: r = (lsLast[k] & 1) != 0; break;
            case LogicFunc.Equal: r = LsValue(p, l.A) == LsValue(p, l.B); break;
            case LogicFunc.Greater: r = LsValue(p, l.A) > LsValue(p, l.B); break;
            case LogicFunc.Less: r = LsValue(p, l.A) < LsValue(p, l.B); break;
            default:
                int x = LsValue(p, l.A), y = l.Y; if (l.A >= STele && !TelemetryOn) { r = false; break; }
                switch (l.F)
                {
                    case LogicFunc.VEqual: r = x == y; break;
                    case LogicFunc.VAlmostEqual: r = l.A is >= SGv and < SGv + NG ? x == y : Math.Abs(x - y) < 16; break;
                    case LogicFunc.VGreater: r = x > y; break;
                    case LogicFunc.VLess: r = x < y; break;
                    case LogicFunc.AbsGreater: r = Math.Abs(x) > y; break;
                    case LogicFunc.AbsLess: r = Math.Abs(x) < y; break;
                    default:
                        if (lsLast[k] == Init) lsLast[k] = (short)x; int d = (short)(x - lsLast[k]); bool upd = false;
                        if (l.F == LogicFunc.DiffGreater) { if (y >= 0) { r = d >= y; upd = d < 0; } else { r = d <= y; upd = d > 0; } } else r = Math.Abs(d) >= y;
                        if (r) lsDelta[k] = 10; else if (lsDelta[k] > 0) { lsDelta[k]--; r = true; }
                        if (r || upd) lsLast[k] = (short)x; break;
                }
                break;
        }
        if (l.Delay != 0 || l.Dur != 0)
        {
            if (r)
            {
                if (lsPhase[k] == 0) { lsPhase[k] = 1; lsTimer[k] = l.F == LogicFunc.Edge ? 0 : l.Delay; }
                if (lsPhase[k] == 1) { if (lsTimer[k] != 0) r = false; else { lsPhase[k] = 2; lsTimer[k] = l.Dur; } }
                if (lsPhase[k] == 2) { r = l.Dur == 0 || lsTimer[k] > 0; if (!r && l.F == LogicFunc.Sticky) lsLast[k] &= ~1; }
            }
            else if (lsPhase[k] == 2 && l.Dur > 0 && lsTimer[k] > 0) r = true;
            else { lsPhase[k] = 0; lsTimer[k] = 0; }
        }
        return r;
    }
    void LogicalTick(Program p) // every 100 ms
    {
        for (int f = 0; f < NF; f++) for (int i = 0; i < p.LsUsed; i++)
        {
            ref var l = ref p.Ls[i]; int k = f * NL + i; ref int last = ref lsLast[k];
            if (l.F == LogicFunc.Timer) { if (last is 0 or Init) last = -l.T1; else if (last < 0) { if (++last == 0) last = l.T2; } else if (--last == 0) last = -l.T1; }
            else if (l.F == LogicFunc.Sticky)
            {
                bool set = (last & 1) != 0, before = (last & 2) != 0; int w = set ? l.B : l.A;
                if (w != 0 && On(w) != before) { last ^= 2; if (!before) last = set ? last & ~1 : last | 1; }
            }
            else if (l.F == LogicFunc.Edge)
            {
                if (last == Init) lsDur[k] = 0; last = 0;
                if (On(l.A)) { if (l.Inst && lsDur[k] == l.T1) last = 1; if (lsDur[k] < 1000) lsDur[k]++; }
                else { if (lsDur[k] > l.T1 && (l.NoMax || lsDur[k] <= l.T2)) last = 1; lsDur[k] = 0; }
            }
            if (lsTimer[k] > 0) lsTimer[k]--;
        }
    }

    // ---------------------------------------------------------------- the whole radio (evalMixes, applyLimits, timers, functions)
    static int LimitsOf(Program p, int ch, int value, int over)
    {
        if (over != Undefined) return Pct(over); ref var l = ref p.Lim[ch];
        if (l.Curve > 0) value = 256 * CustomCurve(p, value / 256, l.Curve - 1); else if (l.Curve < 0) value = 256 * CustomCurve(p, -value / 256, -l.Curve - 1);
        int hi = Pct10(l.Max), lo = Pct10(l.Min), o = Pct10(l.Ofs); if (o > hi) o = hi; if (o < lo) o = lo; value = Lim(-262144, value, 262144);
        if (value != 0) { value *= l.Sym ? value > 0 ? hi : -lo : value > 0 ? hi - o : -lo + o; o += (value + (value < 0 ? (1 << 17) - 1 : 1 << 17)) >> 18; }
        if (o > hi) o = hi; if (o < lo) o = lo; return l.Rev ? -o : o;
    }

    void Mixer(Program p, int tick)
    {
        int now = 0; for (int i = 1; i < NF; i++) if (p.Fm[i].Sw != 0 && On(p.Fm[i].Sw)) { now = i; break; }
        if (lastFm != now)
        {
            if (lastFm == 255) fpAct[now] = MaxAct;
            else
            {
                int t = Math.Max(p.Fm[lastFm].Out, p.Fm[now].In), mask = 1 << lastFm | 1 << now;
                if (t != 0) { fade |= mask; fadeDelta = MaxAct / 10 / t; } else { fade &= ~mask; fpAct[lastFm] = 0; fpAct[now] = MaxAct; }
                int a = lastFm * NL, b = now * NL; Array.Copy(lsLast, a, lsLast, b, NL); Array.Copy(lsDur, a, lsDur, b, NL); Array.Copy(lsTimer, a, lsTimer, b, NL); Array.Copy(lsPhase, a, lsPhase, b, NL); Array.Copy(lsDelta, a, lsDelta, b, NL); Array.Copy(lsState, a, lsState, b, NL);
            }
            lastFm = now;
        }
        int weight = 0; bool fading = fade != 0;
        if (fading)
        {
            Array.Clear(sum);
            for (int f = 0; f < NF; f++) if ((fade & 1 << f) != 0) { fm = f; Mode(p, f == now, f == now ? tick : 0); for (int i = 0; i < NC; i++) sum[i] = unchecked(sum[i] + Lim(-0x6fff, chans[i] >> 4, 0x6fff) * fpAct[f]); weight += fpAct[f]; }
            fm = now; if (weight == 0) weight = 1;
        }
        else { fm = now; Mode(p, true, tick); }
        if (tick != 0) Functions(p);
        for (int i = 0; i < NC; i++) { int q = fading ? sum[i] / weight << 4 : chans[i]; exChans[i] = (short)(q / 256); outs[i] = LimitsOf(p, i, q, safety[i]); }
        if (tick != 0 && fading)
        {
            int d = fadeDelta * tick & 0xffff;
            for (int f = 0; f < NF; f++) if ((fade & 1 << f) != 0)
            {
                if (f == now) { if (MaxAct - fpAct[f] > d) fpAct[f] += d; else { fpAct[f] = MaxAct; fade &= ~(1 << f); } }
                else if (fpAct[f] > d) fpAct[f] -= d; else { fpAct[f] = 0; fade &= ~(1 << f); }
            }
        }
    }

    void Functions(Program p)
    {
        Array.Fill(safety, Undefined);
        for (int i = 0; i < p.Fn.Length; i++)
        {
            ref var f = ref p.Fn[i]; bool on = f.Sw != 0 && On(f.Sw), rise = on && !fnOn[i]; fnOn[i] = on; if (!on) continue;
            switch (f.F)
            {
                case SpecialFunc.OverrideChannel: safety[f.Idx] = f.Val; break;
                case SpecialFunc.ResetTimer: if (f.Idx < 0) { if (rise) for (int t = 0; t < NT; t++) TimerReset(t); } else TimerReset(f.Idx); break;
                case SpecialFunc.SetTimer: TimerReset(f.Idx); tVal[f.Idx] = f.Val; break;
                case SpecialFunc.ResetTrims: for (int t = 0; t < 4; t++) SetTrim(p, fm, t, 0); break;
                case SpecialFunc.InstantTrim: if (rise) InstantTrim(p); break;
                case SpecialFunc.PlaySound: if (rise) { SoundCount++; LastSound = f.Idx + 1; } break;
                case SpecialFunc.AdjustGVar:
                    int g = f.Idx, lo = p.GvMin[g], hi = p.GvMax[g];
                    switch (f.Adj)
                    {
                        case GVarAdjust.Constant: SetGv(p, g, f.Val); break;
                        case GVarAdjust.GVar: SetGv(p, g, Get(p, f.Src)); break;
                        case GVarAdjust.Increment: if (rise) SetGv(p, g, Lim(lo, p.Gv[GvMode(p, fm, g) * NG + g] + f.Val, hi)); break;
                        case GVarAdjust.Source: SetGv(p, g, Lim(lo, DivRound(Get(p, f.Src) * 100, 1024), hi)); break;
                        case GVarAdjust.SourceRaw: SetGv(p, g, Lim(lo, Get(p, f.Src), hi)); break;
                    }
                    break;
            }
        }
    }

    void InstantTrim(Program p)
    {
        int a = stick[0], b = stick[1], c = stick[2], d = stick[3]; stick[0] = stick[1] = stick[2] = stick[3] = 0; Inputs(p, false); Array.Copy(anas, anas0, NI);
        stick[0] = a; stick[1] = b; stick[2] = c; stick[3] = d; Inputs(p, false);
        for (int s = 0; s < 4; s++)
        {
            if (s == 2) continue; bool add = false; int delta = 0;
            for (int i = 0; i < p.Expo.Length; i++)
            {
                ref var e = ref p.Expo[i]; if (e.Src != SStick + s) continue; if (e.Trim >= 0) { add = false; break; }
                int n = anas[e.Chn] - anas0[e.Chn]; if (add && n != delta) { add = false; break; } add = true; delta = n;
            }
            if (add && Math.Abs(delta) >= 10) SetTrim(p, fm, s, Lim(-512, (delta + trims[s]) / 2, 512));
        }
    }

    void TimerReset(int i) { tState[i] = 0; tVal[i] = p.Tm[i].Start; t10[i] = 0; }
    /// <summary>What the radio shows for a timer, in seconds.</summary>
    public int TimerValue(int i) => (uint)i < NT ? tVal[i] : 0;
    public void ResetTimer(int i) { if ((uint)i < NT) TimerReset(i); }

    void Timers(Program p, int thr, int tick)
    {
        for (int i = 0; i < NT; i++)
        {
            ref var t = ref p.Tm[i]; if (t.Mode == TimerMode.Off) continue;
            if (tState[i] == 0 && t.Mode is not (TimerMode.ThrottleStart or TimerMode.Start)) { tState[i] = 1; tCnt[i] = tSum[i] = 0; }
            if (t.Mode == TimerMode.ThrottlePercent) { tCnt[i]++; tSum[i] += thr; }
            if ((t10[i] += tick) < 100) continue; if (Math.Abs(tVal[i]) >= 8388607 / 2) continue; t10[i] -= 100;
            int v = t.Start != 0 ? t.Start - tVal[i] : tVal[i]; bool on = On(t.Sw);
            if (t.Mode == TimerMode.Start) { if (on && tState[i] == 0) tState[i] = 1; if (tState[i] != 0) v++; }
            else if (on) switch (t.Mode)
            {
                case TimerMode.On: v++; break;
                case TimerMode.Throttle: if (thr != 0) v++; break;
                case TimerMode.ThrottlePercent: if (tSum[i] / Math.Max(1, tCnt[i]) >= 128) { v++; tSum[i] -= 128 * tCnt[i]; } tCnt[i] = 0; break;
                case TimerMode.ThrottleStart: if (thr > 13 && tState[i] == 0) tState[i] = 1; if (tState[i] != 0) v++; break;
            }
            tVal[i] = t.Start != 0 ? t.Start - v : v;
        }
    }

    int ThrottleTrace(Program p)
    {
        if (p.ThrSrc < SCh) return 1024 + Get(p, p.ThrSrc) >> 4; ref var l = ref p.Lim[p.ThrSrc - SCh]; int v = outs[p.ThrSrc - SCh], hi = Pct10(l.Max), lo = Pct10(l.Min);
        v = l.Rev ? -v + hi : v - lo; if (l.Sym) v -= Pct10(l.Ofs); hi -= lo; if (hi != 0 && hi != 2048) v = (v << 11) / hi; return Math.Max(0, v) >> 4;
    }

    static int Raw(double x) => double.IsNaN(x) ? 0 : (int)Math.Round(Math.Clamp(x, -1, 1) * 1024);
    /// <summary>Advances the radio. Any rate will do; the firmware's 10 ms clock runs inside.</summary>
    public void Step(double dt)
    {
        var p = this.p; ref var h = ref Hardware;
        stick[0] = Raw(h.Rud); stick[1] = Raw(h.Ele); stick[2] = p.ThrRev ? -Raw(h.Thr) : Raw(h.Thr); stick[3] = Raw(h.Ail); pot[0] = Raw(h.S1); pot[1] = Raw(h.S2);
        swPos[0] = Math.Sign(h.SA); swPos[1] = Math.Sign(h.SB); swPos[2] = Math.Sign(h.SC); swPos[3] = Math.Sign(h.SD); swPos[4] = Math.Sign(h.SE); swPos[5] = Math.Sign(h.SF); swPos[6] = Math.Sign(h.SG); swPos[7] = Math.Sign(h.SH);
        for (int i = 0; i < 4; i++) tele[i] = TelemetryOn && Math.Abs(Telemetry[i]) < 1e8 ? (int)Math.Round(Telemetry[i]) : 0;
        if (dt > 0) clock += Math.Min(dt, 0.25); int ticks = (int)(clock * 100 + 1e-6); clock = Math.Max(0, clock - ticks * 0.01); if (!firstDone && ticks == 0) ticks = 1;
        if (ticks == 0) Mixer(p, 0);
        else for (int n = 0; n < ticks; n++) { Mixer(p, 1); firstDone = true; Timers(p, ThrottleTrace(p), 1); if (++cnt100 >= 10) { cnt100 = 0; LogicalTick(p); } }
        FlightMode = fm; for (int i = 0; i < NC; i++) { Channels[i] = outs[i] / 1024.0; Mixes[i] = exChans[i] / 1024.0; } Array.Copy(lsState, fm * NL, Logical, 0, NL);
        Array.Clear(ActiveMixes); for (int i = 0; i < p.Mix.Length; i++) ActiveMixes[p.Mix[i].Line] = actMix[i];
    }

    /// <summary>Live value of any source: sticks, inputs, channels and switches -1..1; global variables, timers (seconds) and telemetry as numbers. 0 if the name is unknown.</summary>
    public double SourceValue(string name)
    {
        if (!ParseSource(name, out int s)) return 0; int a = Math.Abs(s); double v = Get(p, s); return a is >= SGv and < SGv + NG ? p.GvPrec[a - SGv] ? v / 10 : v : a >= STmr ? v : v / 1024;
    }
    /// <summary>Live state of any switch name; "" is always on.</summary>
    public bool SwitchOn(string name) => ParseSwitch(name, out int w) && On(w);

    // ---------------------------------------------------------------- receiver side
    double Rx(int ch, double none = 0) => ch is >= 1 and <= NC ? Channels[ch - 1] : none;
    /// <summary>Tail gyro gain channel, -1..1. Controls has no field for it.</summary>
    public double TailGain => Rx(Map.Gain);
    /// <summary>What the flight controller gets from the receiver channels.</summary>
    public Controls ToControls()
    {
        double t = Math.Clamp((Rx(Map.Thr, -1) + 1) / 2, 0, 1), b = Rx(Map.Bank, -1); bool hold = !SwitchesKnown || !firstDone || t < 0.05;
        return new Controls
        {
            Aileron = Math.Clamp(Rx(Map.Ail), -1, 1), Elevator = Math.Clamp(Rx(Map.Ele), -1, 1), Rudder = Math.Clamp(Rx(Map.Rud), -1, 1), Collective = Math.Clamp(Rx(Map.Col), -1, 1),
            FlightMode = b < -1 / 3.0 ? 0 : b < 1 / 3.0 ? 1 : 2, ThrottleHold = hold, Throttle = hold ? 0 : t, Rescue = Rx(Map.Rescue, -1) > 0.5
        };
    }

    // ---------------------------------------------------------------- names and model to numbers
    static bool Num1(ReadOnlySpan<char> s, int lo, int hi, out int n) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= lo && n <= hi;
    internal static bool ParseSource(string? name, out int code)
    {
        code = 0; if (string.IsNullOrEmpty(name)) return true; var s = name.AsSpan(); bool neg = s[0] == '!'; if (neg) s = s[1..]; int n;
        if (s.Length < 2) return false;
        if (s.SequenceEqual("Rud")) code = SStick; else if (s.SequenceEqual("Ele")) code = SStick + 1; else if (s.SequenceEqual("Thr")) code = SStick + 2; else if (s.SequenceEqual("Ail")) code = SStick + 3;
        else if (s.SequenceEqual("MAX")) code = SMax; else if (s.SequenceEqual("MIN")) code = SMin;
        else if (s.StartsWith("Trim")) code = s[4..] switch { "Rud" => STrim, "Ele" => STrim + 1, "Thr" => STrim + 2, "Ail" => STrim + 3, _ => 0 };
        else if (s.StartsWith("Tmr")) { if (Num1(s[3..], 1, NT, out n)) code = STmr + n - 1; }
        else if (s.StartsWith("CYC")) { if (Num1(s[3..], 1, 3, out n)) code = SCyc + n - 1; }
        else if (s.StartsWith("CH")) { if (Num1(s[2..], 1, NC, out n)) code = SCh + n - 1; }
        else if (s.StartsWith("GV")) { if (Num1(s[2..], 1, NG, out n)) code = SGv + n - 1; }
        else if (s[0] == 'S' && s.Length == 2) code = s[1] is >= 'A' and <= 'H' ? SSw + s[1] - 'A' : s[1] is '1' or '2' ? SPot + s[1] - '1' : 0;
        else if (s[0] == 'I') { if (Num1(s[1..], 1, NI, out n)) code = SInput + n - 1; }
        else if (s[0] == 'L') { if (Num1(s[1..], 1, NL, out n)) code = SLs + n - 1; }
        else for (int i = 0; i < 4; i++) if (s.SequenceEqual(EdgeNames.Telemetry[i])) code = STele + i;
        if (code == 0) return false; if (neg) code = -code; return true;
    }
    internal static bool ParseSwitch(string? name, out int code)
    {
        code = 0; if (string.IsNullOrEmpty(name)) return true; var s = name.AsSpan(); bool neg = s[0] == '!'; if (neg) s = s[1..]; int n;
        if (s.SequenceEqual("ON")) code = WOn; else if (s.SequenceEqual("ONE")) code = WOne;
        else if (s.Length == 3 && s[0] == 'S' && s[1] is >= 'A' and <= 'H' && s[2] is >= '0' and <= '2') code = (s[1] - 'A') * 3 + s[2] - '0' + 1;
        else if (s.StartsWith("FM")) { if (Num1(s[2..], 0, NF - 1, out n)) code = WFm + n; }
        else if (s.Length > 1 && s[0] == 'L' && Num1(s[1..], 1, NL, out n)) code = WLs + n - 1;
        if (code == 0) return false; if (neg) code = -code; return true;
    }
    static int Src(string? s) { ParseSource(s, out int c); return c; }
    static int Sw(string? s) => ParseSwitch(s, out int c) ? c : -WOn; // a switch the sim does not know never turns on
    static Val V(Num n, int lo, int hi) => n.Source != null ? new Val { Src = true, V = Src(n.Source) } : new Val { V = Lim(lo, n.Value, hi) };
    static CurveC Crv(CurveRef c)
    {
        int t = Lim(0, (int)c.Type, 3); if (t >= 2 && c.Value.Source != null) return default; var v = V(c.Value, t == 3 ? -EdgeModel.MaxCurves : -100, 100); return new CurveC { Type = t, V = v, Any = v.Src || v.V != 0 };
    }
    /// <summary>The steps EdgeTX can store: 0.1 s to 2 s, then 0.5 s to a minute, then whole seconds.</summary>
    internal static int LsTime(int t) { t = Lim(0, t, 1750); return t < 20 ? t : t < 600 ? t / 5 * 5 : t / 10 * 10; }

    static Program Compile(EdgeModel m)
    {
        var p = new Program { M = m, ExtTrim = m.ExtendedTrims, ThrRev = m.ThrottleReversed, ThrTrim = m.ThrottleTrimIdleOnly };
        var ex = new System.Collections.Generic.List<ExpoC>(); for (int i = 0; i < m.Inputs.Count && i < EdgeModel.MaxInputLines; i++)
        {
            var e = m.Inputs[i]; int s = Src(e.Source); if (s == 0 || e.Input is < 1 or > NI) continue;
            ex.Add(new ExpoC { Chn = e.Input - 1, Src = s, Mode = (int)e.Side, Sw = Sw(e.Switch), Off = e.FlightModesOff, Trim = e.Trim == "ON" ? -1 : Array.IndexOf(EdgeNames.Trims, e.Trim) is >= 0 and var t ? t : -2, Scale = e.Scale, Line = i, W = V(e.Weight, -100, 100), O = V(e.Offset, -100, 100), C = Crv(e.Curve) });
        }
        ex.Sort((a, b) => a.Chn != b.Chn ? a.Chn.CompareTo(b.Chn) : a.Line.CompareTo(b.Line)); p.Expo = ex.ToArray();
        var mx = new System.Collections.Generic.List<MixC>(); for (int i = 0; i < m.Mixes.Count && i < NX; i++)
        {
            var x = m.Mixes[i]; int s = Src(x.Source); if (s == 0 || x.Channel is < 1 or > NC) continue; int d = x.DelayFine ? 1 : 10;
            mx.Add(new MixC { Ch = x.Channel - 1, Src = s, Sw = Sw(x.Switch), Off = x.FlightModesOff & 0x1ff, Mltpx = (int)x.Multiplex, DUp = Lim(0, x.DelayUp, 250) * d, DDn = Lim(0, x.DelayDown, 250) * d, SUp = Lim(0, x.SlowUp, 250), SDn = Lim(0, x.SlowDown, 250), SMul = x.SlowFine ? 1 : 10, Line = i, Trim = x.IncludeTrim, W = V(x.Weight, -1024, 1023), O = V(x.Offset, -1024, 1023), C = Crv(x.Curve) });
        }
        mx.Sort((a, b) => a.Ch != b.Ch ? a.Ch.CompareTo(b.Ch) : a.Line.CompareTo(b.Line)); p.Mix = mx.ToArray();
        for (int i = 0; i < NC; i++) { var o = m.Outputs[i]; p.Lim[i] = new LimC { Min = Lim(-1500, o.Min, 1500), Max = Lim(-1500, o.Max, 1500), Ofs = Lim(-1000, o.Subtrim, 1000), Curve = Lim(-EdgeModel.MaxCurves, o.Curve, EdgeModel.MaxCurves), Rev = o.Reverse, Sym = o.Symmetrical }; }
        for (int i = 0; i < EdgeModel.MaxCurves; i++)
        {
            var c = m.Curves[i]; var r = p.Crv[i] = new CrvC { Smooth = c.Smooth }; int n = c.Y.Length; if (n is < 2 or > EdgeModel.MaxPoints) continue;
            r.Y = new int[n]; for (int k = 0; k < n; k++) r.Y[k] = Lim(-100, c.Y[k], 100);
            if (c.X is { } xs && xs.Length == n) { r.X = new int[n]; for (int k = 0; k < n; k++) r.X[k] = k == 0 ? -100 : k == n - 1 ? 100 : Lim(r.X[k - 1], xs[k], 100); }
        }
        for (int i = 0; i < NL; i++)
        {
            var l = m.Logical[i]; bool sw = l.Func is LogicFunc.And or LogicFunc.Or or LogicFunc.Xor or LogicFunc.Sticky or LogicFunc.Edge; int a = sw ? Sw(l.SwitchA) : Src(l.SourceA), t1 = LsTime(l.TimeA), t2 = LsTime(l.TimeB);
            p.Ls[i] = new LsC { F = l.Func, A = a, B = sw ? Sw(l.SwitchB) : Src(l.SourceB), Y = a is >= SGv and < SLs or >= STmr ? Lim(-32768, l.Value, 32767) : Pct(Lim(-1000, l.Value, 1000)), T1 = l.Func == LogicFunc.Timer ? Math.Max(1, t1) : t1, T2 = l.Func == LogicFunc.Timer ? Math.Max(1, t2) : t2, Inst = l.TimeB < 0, NoMax = l.TimeB == 0 || (l.TimeB > 0 && t1 == t2), And = Sw(l.And), Delay = Lim(0, l.Delay, 250), Dur = Lim(0, l.Duration, 250) };
            if (l.Func != LogicFunc.None) p.LsUsed = i + 1;
        }
        var fn = new System.Collections.Generic.List<FnC>(); foreach (var f in m.Functions)
        {
            if (fn.Count >= EdgeModel.MaxFunctions) break; int max = f.Func switch { SpecialFunc.OverrideChannel => NC, SpecialFunc.AdjustGVar => NG, SpecialFunc.ResetTimer or SpecialFunc.SetTimer => NT, _ => 99 }, s = Src(f.Source); bool bad = f.Index < (f.Func == SpecialFunc.ResetTimer ? 0 : 1) || f.Index > max;
            if (f.Func == SpecialFunc.AdjustGVar && f.Adjust is (GVarAdjust.Source or GVarAdjust.SourceRaw or GVarAdjust.GVar) && (s == 0 || Math.Abs(s) is >= STrim and < SCyc)) bad = true;
            int v = f.Func == SpecialFunc.OverrideChannel ? Lim(-150, f.Value, 150) : f.Func == SpecialFunc.SetTimer ? Lim(0, f.Value, 86399) : Lim(-1024, f.Value, 1024);
            fn.Add(new FnC { Sw = f.Enabled && !bad && !string.IsNullOrEmpty(f.Switch) ? Sw(f.Switch) : 0, F = f.Func, Idx = f.Index - 1, Val = v, Src = s, Adj = f.Adjust }); // kept in place so running state stays with its line
        }
        p.Fn = fn.ToArray();
        for (int f = 0; f < NF; f++)
        {
            var x = m.FlightModes[f]; p.Fm[f] = new FmC { Sw = f == 0 || string.IsNullOrEmpty(x.Switch) ? 0 : Sw(x.Switch), In = Lim(0, x.FadeIn, 250), Out = Lim(0, x.FadeOut, 250) };
            for (int g = 0; g < NG; g++) p.Gv[f * NG + g] = f == 0 && x.GVars[g] > 1024 ? 0 : Lim(-1024, x.GVars[g], 1024 + 8);
            for (int t = 0; t < 4; t++) { var r = x.Trims[t]; r.Value = Lim(-512, r.Value, 512); r.UseMode = Lim(0, r.UseMode, NF - 1); p.Tr[f * 4 + t] = r; }
        }
        for (int g = 0; g < NG; g++) { p.GvMin[g] = Lim(-1024, m.GVars[g].Min, 1024); p.GvMax[g] = Lim(p.GvMin[g], m.GVars[g].Max, 1024); p.GvPrec[g] = m.GVars[g].OneDecimal; }
        for (int i = 0; i < NT; i++) { var t = m.Timers[i]; p.Tm[i] = new TmC { Mode = t.Mode, Sw = Sw(t.Switch), Start = Lim(0, t.Start, 86399) }; }
        var w = m.Swash; p.SwashType = (int)w.Type; p.Ring = Lim(0, w.Ring, 100); p.SCol = Src(w.Collective); p.SAil = Src(w.Aileron); p.SEle = Src(w.Elevator); p.WCol = Lim(-100, w.CollectiveWeight, 100); p.WAil = Lim(-100, w.AileronWeight, 100); p.WEle = Lim(-100, w.ElevatorWeight, 100);
        int ts = Src(m.ThrottleSource); p.ThrSrc = ts is SStick + 2 or SPot or SPot + 1 or (>= SCh and < SCh + NC) ? ts : SStick + 2; return p;
    }
}
