using System;
namespace HeliSim.Physics;

/// <summary>Mean wind with a height profile plus correlated gusts.</summary>
public sealed class Wind
{
    public double Speed, FromDeg, Gust; // m/s, degrees the wind comes from (0 = -Z), 0..1
    Rng rng = new(0xD1B54A32D192ED03); double gx, gy, gz, slow; V3 mean;
    public V3 Mean => mean;
    public V3 Step(double dt, double height)
    {
        double a = FromDeg * M.Deg; mean = new V3(-Math.Sin(a), 0, Math.Cos(a)) * Speed;
        if (Speed < 0.01) return V3.Zero;
        double prof = M.Clamp(Math.Pow(Math.Max(height, 0.3) / 10, 0.16), 0.4, 1.4);
        void Ou(ref double v, double tau, double sigma, ref Rng r) => v += -v * dt / tau + sigma * Math.Sqrt(2 * dt / tau) * r.Gauss();
        double s = Gust * Speed;
        Ou(ref slow, 4.0, 0.30 * Gust, ref rng); Ou(ref gx, 0.6, 0.16 * s, ref rng); Ou(ref gz, 0.6, 0.16 * s, ref rng);
        Ou(ref gy, 0.4, 0.09 * s * M.Clamp(height / 6, 0.1, 1), ref rng);
        return mean * (prof * Math.Max(0, 1 + slow)) + new V3(gx, gy, gz);
    }
}
