using System;

namespace HeliSim.Field;

/// <summary>The one source of truth for ground height. A fixed, non-uniform grid (fine near the
/// flying area, coarse towards the hills) is sampled once from noise; Height() interpolates the
/// very triangles that get rendered, so skids and picture always agree. The grid never depends on
/// quality. Immutable after construction, so reads are thread-safe and allocation-free.</summary>
public sealed class Terrain
{
    public const double FlatX = 98, FlatZ = 62;    // |x|,|z| inside this box: height is exactly 0
    public static readonly Terrain Shared = new();

    public readonly double[] Axis;                 // grid lines, same for x and z, symmetric about 0
    public readonly int N;
    readonly float[] _h;                           // [iz * N + ix]
    readonly short[] _lut;                         // metre -> grid interval
    readonly double _min, _max;

    Terrain()
    {
        var half = new System.Collections.Generic.List<double> { 0, 20, 40, 62 };
        while (half[^1] < 130) half.Add(half[^1] + 4);
        while (half[^1] < 250) half.Add(half[^1] + 6);
        double step = 6;
        while (half[^1] < 3200) { step *= 1.07; half.Add(half[^1] + step); }
        int m = half.Count;
        N = 2 * m - 1;
        Axis = new double[N];
        for (int i = 0; i < m; i++) { Axis[m - 1 + i] = half[i]; Axis[m - 1 - i] = -half[i]; }
        _min = Axis[0]; _max = Axis[N - 1];

        _h = new float[N * N];
        for (int iz = 0; iz < N; iz++)
            for (int ix = 0; ix < N; ix++)
                _h[iz * N + ix] = (float)Analytic(Axis[ix], Axis[iz]);

        _lut = new short[(int)Math.Ceiling(_max - _min) + 2];
        for (int i = 0, k = 0; i < _lut.Length; i++)
        {
            while (k < N - 2 && Axis[k + 1] <= _min + i) k++;
            _lut[i] = (short)k;
        }
    }

    public float GridHeight(int ix, int iz) => _h[iz * N + ix];

    int Cell(double v)
    {
        int k = _lut[(int)(v - _min)];
        while (k < N - 2 && Axis[k + 1] <= v) k++;
        return k;
    }

    public double Height(double x, double z)
    {
        if (x > -FlatX && x < FlatX && z > -FlatZ && z < FlatZ) return 0;
        if (!(x > _min)) x = _min; else if (x > _max) x = _max;     // also catches NaN
        if (!(z > _min)) z = _min; else if (z > _max) z = _max;
        int ix = Cell(x), iz = Cell(z), o = iz * N + ix;
        double u = (x - Axis[ix]) / (Axis[ix + 1] - Axis[ix]);
        double v = (z - Axis[iz]) / (Axis[iz + 1] - Axis[iz]);
        double h10 = _h[o + 1], h01 = _h[o + N];
        // Diagonal runs from (x1,z0) to (x0,z1), matching the index order in BuildMesh.
        if (u + v <= 1) { double h00 = _h[o]; return h00 + u * (h10 - h00) + v * (h01 - h00); }
        double h11 = _h[o + N + 1];
        return h11 + (1 - u) * (h01 - h11) + (1 - v) * (h10 - h11);
    }

    /// <summary>The smooth function behind the grid. Only for building and for shading normals.</summary>
    public static double Analytic(double x, double z)
    {
        double dx = Math.Max(0, Math.Abs(x) - FlatX), dz = Math.Max(0, Math.Abs(z) - FlatZ);
        double d = Math.Sqrt(dx * dx + dz * dz);
        if (d <= 0) return 0;
        double near = Smooth(0, 90, d), r = Math.Sqrt(x * x + z * z);
        double h = near * (4.5 * Fbm(x / 170, z / 170, 3) + 0.7 * Fbm(x / 38 + 9, z / 38 - 4, 2) - 0.6);
        double hills = Smooth(300, 1900, r);
        if (hills > 0)
        {
            double n = Fbm(x / 1050 + 3.7, z / 1050 + 1.3, 5);
            double ridge = 1 - Math.Abs(Fbm(x / 1500 - 8.1, z / 1500 + 5.5, 4)) * 1.7;
            h += hills * (55 * n + 150 * Math.Max(0, ridge) * Smooth(900, 2600, r) + 22 * hills);
        }
        return h;
    }

    static double Smooth(double a, double b, double x)
    { double t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

    static double Fbm(double x, double y, int oct)
    {
        double s = 0, a = 1, n = 0;
        for (int i = 0; i < oct; i++) { s += a * Noise(x, y); n += a; a *= 0.5; x = x * 2.03 + 17.1; y = y * 2.03 - 5.3; }
        return s / n * 1.5;
    }

    static double Noise(double x, double y)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y);
        int ix = (int)fx, iy = (int)fy; x -= fx; y -= fy;
        double u = x * x * x * (x * (x * 6 - 15) + 10), v = y * y * y * (y * (y * 6 - 15) + 10);
        double a = Grad(ix, iy, x, y), b = Grad(ix + 1, iy, x - 1, y);
        double c = Grad(ix, iy + 1, x, y - 1), d = Grad(ix + 1, iy + 1, x - 1, y - 1);
        return a + u * (b - a) + v * (c - a + u * (a - b - c + d));
    }

    static double Grad(int ix, int iy, double x, double y)
    {
        unchecked
        {
            uint h = (uint)ix * 374761393u + (uint)iy * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            double a = h * (Math.PI * 2 / 4294967296.0);
            return Math.Cos(a) * x + Math.Sin(a) * y;
        }
    }
}
