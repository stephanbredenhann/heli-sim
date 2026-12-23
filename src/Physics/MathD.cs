using System;
using System.Runtime.CompilerServices;
namespace HeliSim.Physics;

public struct V3
{
    public double X, Y, Z;
    public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
    public static readonly V3 Zero = new(0, 0, 0), Right = new(1, 0, 0), Up = new(0, 1, 0), Back = new(0, 0, 1);
    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator -(V3 a) => new(-a.X, -a.Y, -a.Z);
    public static V3 operator *(V3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static V3 operator *(double s, V3 a) => new(a.X * s, a.Y * s, a.Z * s);
    public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static V3 Cross(V3 a, V3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public readonly double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public readonly V3 Normalized() { double l = Length; return l > 1e-12 ? this * (1 / l) : Up; }
    public readonly bool Finite => double.IsFinite(X + Y + Z);
    public override readonly string ToString() => $"({X:F3}, {Y:F3}, {Z:F3})";
}

public struct Q4
{
    public double W, X, Y, Z;
    public Q4(double w, double x, double y, double z) { W = w; X = x; Y = y; Z = z; }
    public static readonly Q4 Identity = new(1, 0, 0, 0);
    /// <summary>Body to world.</summary>
    public readonly V3 Rotate(V3 v) { var q = new V3(X, Y, Z); var t = 2 * V3.Cross(q, v); return v + W * t + V3.Cross(q, t); }
    /// <summary>World to body.</summary>
    public readonly V3 Unrotate(V3 v) { var q = new V3(-X, -Y, -Z); var t = 2 * V3.Cross(q, v); return v + W * t + V3.Cross(q, t); }
    public static Q4 AxisAngle(V3 axis, double a) { axis = axis.Normalized(); double s = Math.Sin(a / 2); return new(Math.Cos(a / 2), axis.X * s, axis.Y * s, axis.Z * s); }
    public static Q4 operator *(Q4 a, Q4 b) => new(
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z, a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);
    /// <summary>Advance by a body-frame angular velocity.</summary>
    public readonly Q4 Integrate(V3 w, double dt)
    {
        double l = w.Length * dt;
        var d = l < 1e-9 ? new Q4(1, w.X * dt / 2, w.Y * dt / 2, w.Z * dt / 2) : AxisAngle(w, l);
        var r = this * d; double n = 1 / Math.Sqrt(r.W * r.W + r.X * r.X + r.Y * r.Y + r.Z * r.Z);
        return new(r.W * n, r.X * n, r.Y * n, r.Z * n);
    }
}

public static class M
{
    public const double Deg = Math.PI / 180, Rho = 1.225, G = 9.81;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static double Clamp(double v, double a, double b) => v < a ? a : v > b ? b : v;
    public static double Smooth(double a, double b, double x) { double t = Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    public static double Toward(double v, double target, double step) => v < target ? Math.Min(v + step, target) : Math.Max(v - step, target);
    public static double Rpm(double radPerSec) => radPerSec * 60 / (2 * Math.PI);
    public static double Rad(double rpm) => rpm * 2 * Math.PI / 60;
}

/// <summary>Allocation-free, repeatable noise source.</summary>
public struct Rng
{
    ulong s; public Rng(ulong seed) { s = seed | 1; }
    public double Next() { s ^= s << 13; s ^= s >> 7; s ^= s << 17; return (s >> 11) * (1.0 / (1UL << 53)); }
    public double Gauss() => (Next() + Next() + Next() + Next() + Next() + Next() - 3) * 1.4142;
}
