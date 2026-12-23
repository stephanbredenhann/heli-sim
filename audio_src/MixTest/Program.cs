using System.Linq; // Renders the sim's mix offline from the real flight model and checks levels, loop seams and frequencies.
// usage: MixTest <assets/audio> <output dir>
using System; using System.IO; using System.Threading.Tasks; using HeliSim; using HeliSim.Physics;
const int R = 32000, Frame = R / 60; string dir = args[0], outDir = args[1]; Directory.CreateDirectory(outDir); int fails = 0;
float[] Load(string n) { var b = File.ReadAllBytes($"{dir}/{n}.wav"); var x = new float[(b.Length - 44) / 2]; for (int i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(b, 44 + 2 * i) / 32768f; return x; }
void Save(string n, float[] x) { using var w = new BinaryWriter(File.Create($"{outDir}/{n}.wav")); w.Write("RIFF"u8); w.Write(36 + x.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(R); w.Write(R * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(x.Length * 2); foreach (var v in x) w.Write((short)(Math.Clamp(v, -1, 1) * 32767)); }
void Check(string n, bool ok, string info) { lock (outDir) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {n,-26} {info}"); if (!ok) fails++; } }
double Rms(float[] x, double a, double b) { double s = 0; int i0 = (int)(a * R), i1 = Math.Min(x.Length, (int)(b * R)); for (int i = i0; i < i1; i++) s += x[i] * x[i]; return Math.Sqrt(s / Math.Max(1, i1 - i0)); }
double Db(double v) => 20 * Math.Log10(Math.Max(1e-6, v));
double Tone(float[] x, double a, double len, double f) { int i0 = (int)(a * R), n = (int)(len * R); double c = 0, s = 0; for (int i = 0; i < n; i++) { double h = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n), p = 2 * Math.PI * f * i / R; c += x[i0 + i] * h * Math.Cos(p); s += x[i0 + i] * h * Math.Sin(p); } return 4 * Math.Sqrt(c * c + s * s) / n; }

string[] names = { "rotor", "load", "motor", "tail" }; var loops = Array.ConvertAll(names, Load);
foreach (var n in new[] { "rotor", "load", "motor", "tail", "ambience" })
{   // the seam must look like any other sample step, in value and in slope
    var x = Load(n); int N = x.Length; double d1 = 0, d2 = 0; for (int i = 2; i < N; i++) { d1 = Math.Max(d1, Math.Abs(x[i] - x[i - 1])); d2 = Math.Max(d2, Math.Abs(x[i] - 2 * x[i - 1] + x[i - 2])); }
    double s1 = Math.Abs(x[0] - x[N - 1]), s2 = Math.Max(Math.Abs(x[0] - 2 * x[N - 1] + x[N - 2]), Math.Abs(x[1] - 2 * x[0] + x[N - 1])); float pk = 0; double dc = 0; foreach (var v in x) { pk = Math.Max(pk, Math.Abs(v)); dc += v; }
    Check($"loop {n}", s1 <= d1 && s2 <= d2 && pk < 0.99 && Math.Abs(dc / N) < 0.01, $"seam step {s1:F4} (max inside {d1:F4}), bend {s2:F4} ({d2:F4}), peak {pk:F2}, dc {dc / N:F4}, {N / (double)R:F2}s");
}

float[] Render(HeliConfig c, double secs, double dist, Action<Heli> init, Func<Heli, double, Controls> fly, Action<Heli, double, HeliMix>? watch = null, Func<double, double>? distance = null)
{
    var h = new Heli(c, new FlatWorld()); init(h); var mix = new HeliMix(); var o = new float[(int)(secs * R)]; var ph = new double[4]; var g = new double[4]; double acc = 0;
    for (int s = 0; s + Frame <= o.Length; s += Frame)
    {
        double t = s / (double)R; var u = fly(h, t); acc += 1 / 60.0; while (acc >= Heli.Dt) { h.Step(u); acc -= Heli.Dt; }
        mix.Update(h, distance?.Invoke(t) ?? dist, 1 / 60.0); watch?.Invoke(h, t, mix);
        for (int k = 0; k < 4; k++)
        {   // cubic resampling and a per-block volume ramp, as Godot's mixer does
            var x = loops[k]; int N = x.Length; double g0 = g[k], g1 = mix.Gain[k];
            for (int i = 0; i < Frame; i++) { int j = (int)ph[k]; float f = (float)(ph[k] - j), a = x[(j + N - 1) % N], b = x[j], d = x[(j + 1) % N], e = x[(j + 2) % N]; float v = b + 0.5f * f * (d - a + f * (2 * a - 5 * b + 4 * d - e + f * (3 * (b - d) + e - a))); o[s + i] += v * (float)(g0 + (g1 - g0) * i / Frame); ph[k] = (ph[k] + mix.Pitch[k]) % N; }
            g[k] = g1;
        }
    }
    return o;
}
var hover = new double[HeliConfig.All.Length]; var centroid = new double[HeliConfig.All.Length];
Parallel.ForEach(Enumerable.Range(0, HeliConfig.All.Length), idx =>
{
    var c = HeliConfig.All[idx]; string id = c.Id; double I = 0; double hc = c.R < 0.5 ? 0.36 : 0.24;
    double Alt(Heli h, double y) { double e = Math.Clamp(y - h.Origin.Y, -1.5, 1.5), v = h.Vel.Y; I = Math.Clamp(I + (e * 0.8 - v) * 0.013, -0.9, 0.9); return Math.Clamp(I + (e * 0.8 - v) * 0.25, -1, 1); }
    void Finish(string n, float[] x) { float pk = 0; foreach (var v in x) pk = Math.Max(pk, Math.Abs(v)); Save($"{id}_{n}", x); Check($"{id} {n}", pk < 0.95 && pk > 0.05, $"peak {pk:F2}, rms {Db(Rms(x, 0, x.Length / (double)R)):F1} dB"); }
    void Air(Heli h, double y, int mode) { h.PlaceInAir(new V3(0, y, 0), 0, c.HeadSpeeds[mode]); I = hc; }

    Finish("spoolup", Render(c, 12, 9, h => { }, (h, t) => new Controls { FlightMode = 1, Collective = -0.2, ThrottleHold = t < 1 }));

    double wm = 0, wr = 0, wt = 0; var x = Render(c, 6, 9, h => Air(h, 3, 1), (h, t) => new Controls { FlightMode = 1, SelfLevel = true, Collective = Alt(h, 3) }, (h, t, m) => { wr = h.Main.Omega / Math.PI; wm = h.Main.Omega * c.Gear / (2 * Math.PI); wt = h.Main.Omega * c.TailGear / Math.PI; });
    Finish("hover", x); hover[idx] = Rms(x, 3, 6);
    foreach (var (n, f) in new[] { ("blade pass", wr), ("tail pass", wt), ("motor", wm * 5) })
    {   // strongest line near the predicted frequency must sit on it
        double best = 0, bf = 0; for (double q = f * 0.96; q < f * 1.04; q += 0.5) { double a = Tone(x, 4, 1.5, q); if (a > best) { best = a; bf = q; } }
        Check($"{id} {n} pitch", Math.Abs(bf / f - 1) < 0.012, $"physics {f:F1} Hz, sound {bf:F1} Hz, {Db(best):F0} dB");
    }
    double num = 0, den = 0; for (double f = 40; f < 12000; f += 6) { double a = Tone(x, 4, 0.25, f); num += Math.Log(f) * a * a; den += a * a; } centroid[idx] = Math.Exp(num / den);

    x = Render(c, 5, 12, h => Air(h, 4, 2), (h, t) => new Controls { FlightMode = 2, SelfLevel = true, Collective = t < 2 ? Alt(h, 4) : t < 3.2 ? 1 : 0.1 }); Finish("punch", x);
    Check($"{id} punch is louder", Rms(x, 2.1, 3) > 1.3 * Rms(x, 1, 1.9), $"{Db(Rms(x, 2.1, 3) / Rms(x, 1, 1.9)):F1} dB over hover");

    double mBefore = 0, mAfter = 0, rAfter = 0, rBefore = 0;
    x = Render(c, 7, 25, h => Air(h, 60, 2), (h, t) => new Controls { FlightMode = 2, SelfLevel = true, ThrottleHold = t > 2, Collective = t < 2 ? Alt(h, 60) : -0.12, Elevator = t < 2 ? 0 : 0.4 }, (h, t, m) => { if (t < 1.9) { mBefore = m.Gain[2]; rBefore = m.Gain[0] + m.Gain[1]; } if (t < 2.5) { mAfter = m.Gain[2]; rAfter = m.Gain[0] + m.Gain[1]; } });
    Finish("autorotation", x); Check($"{id} hold drops the motor", mAfter < 0.05 * mBefore && rAfter > 0.35 * rBefore, $"motor {mBefore:F3} -> {mAfter:F4}, blades {rBefore:F3} -> {rAfter:F3} half a second later");

    x = Render(c, 8, 20, h => Air(h, 150, 1), (h, t) => new Controls { FlightMode = 1, SelfLevel = true, Collective = t < 2 ? Alt(h, 150) : hc * 0.55 }, (h, t, m) => { if (args.Length > 2 && Math.Abs(t * 2 - Math.Round(t * 2)) < 0.01) Console.WriteLine($"  {id} t={t:F1} vrs={h.Main.Vrs:F2} sink={h.Vel.Y:F1} fwd={Math.Sqrt(h.Vel.X * h.Vel.X + h.Vel.Z * h.Vel.Z):F1} T={h.Main.Thrust / c.Mass / 9.81:F2} stall={h.Main.StallFrac:F2} gain={m.Gain[0]:F3} {m.Gain[1]:F3}"); }); Finish("vortexring", x); Check($"{id} vortex ring is audible", Rms(x, 2.4, 4.4) > 1.25 * Rms(x, 1, 2), $"{Db(Rms(x, 2.4, 4.4) / Rms(x, 1, 2)):F1} dB over hover");
    
    x = Render(c, 6, 0, h => Air(h, 5, 1), (h, t) => new Controls { FlightMode = 1, SelfLevel = true, Collective = Alt(h, 5) }, null, t => Math.Sqrt(100 + Math.Pow((t - 3) * 25, 2))); Finish("flyby", x);
    double up = 0, dn = 0, ua = 0, da = 0; for (double q = wr * 0.85; q < wr * 1.15; q += 0.5) { double a = Tone(x, 0.8, 1, q), b = Tone(x, 4.2, 1, q); if (a > ua) { ua = a; up = q; } if (b > da) { da = b; dn = q; } }
    Check($"{id} doppler", up / dn is > 1.10 and < 1.20, $"{up:F1} Hz approaching, {dn:F1} Hz leaving at 25 m/s");
    // worst case: right next to the camera, full collective
    x = Render(c, 3, 1, h => Air(h, 20, 2), (h, t) => new Controls { FlightMode = 2, SelfLevel = true, Collective = t < 1 ? 0.2 : 1 }); float p = 0; foreach (var v in x) p = Math.Max(p, Math.Abs(v)); Check($"{id} no clipping up close", p < 0.98, $"peak {p:F2}");
});
Check("450 is lighter and higher", hover[1] < hover[4] && centroid[1] > centroid[4] * 1.15, $"hover {Db(hover[1]):F1} vs {Db(hover[4]):F1} dB, centroid {centroid[1]:F0} vs {centroid[4]:F0} Hz");
Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails;
