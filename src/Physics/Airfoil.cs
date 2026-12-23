using System;
namespace HeliSim.Physics;

public static class Airfoil
{
    /// <summary>Symmetric section over the full +-180 degrees: thin-airfoil lift below stall, flat plate beyond.</summary>
    public static void Eval(double sinA, double cosA, double cd0, double clMax, out double cl, out double cd)
    {
        const double a0 = 5.7;
        double lin = a0 * sinA;                         // sin is close enough below stall
        double x = (Math.Abs(lin) - 1.12 * clMax) / (0.07 * clMax);
        double stalled = cosA <= 0 ? 1 : x < -3 ? 0 : x > 3 ? 1 : 0.5 + x * (0.25 - x * x / 108.0); // smooth step on [-3,3]
        double plateL = 2.0 * sinA * cosA, s2 = sinA * sinA;
        cl = lin + (plateL - lin) * stalled;
        cd = cd0 + (1.6 * cd0 + 0.35 * s2) * Math.Min(1, s2 * 40) + stalled * 1.7 * s2;
    }
}
