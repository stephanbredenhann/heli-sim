using System;
namespace HeliSim.Physics;

public enum Fault { None, Motor, TailDrive, TailServo, SwashServo, Signal, Cell }

/// <summary>Names and advice for each failure.</summary>
public static class Faults
{
    public static readonly Fault[] All = { Fault.Motor, Fault.TailDrive, Fault.TailServo, Fault.SwashServo, Fault.Signal, Fault.Cell };
    public static string Name(Fault f) => f switch { Fault.Motor => "Motor stopped", Fault.TailDrive => "Tail drive broken", Fault.TailServo => "Tail servo stuck", Fault.SwashServo => "Swash servo stuck", Fault.Signal => "Signal dropout", Fault.Cell => "Battery failing", _ => "Nothing" };
    public static string Advice(Fault f) => f switch
    {
        Fault.Motor => "Lower the collective to keep the rotor turning. Flare, then cushion the landing.",
        Fault.TailDrive => "It will spin. Put throttle hold on and autorotate straight away.",
        Fault.TailServo => "The nose drifts when you change power. Find the collective where it is steady and land there.",
        Fault.SwashServo => "One servo no longer answers. Small, slow inputs, and land now.",
        Fault.Signal => "The controls freeze for a moment. Be ready when they come back.",
        Fault.Cell => "Power is falling. No punches, come in and land.",
        _ => ""
    };
}

/// <summary>Practice with failures: decides when something breaks and judges the landing. No Godot types.</summary>
public sealed class Drill
{
    /// <summary>0 = never, 1 = on the key, 2 = by surprise.</summary>
    public int When; public Fault What; /* None = any */ public double Within = 60;
    public bool Landed { get; private set; } public double Touch { get; private set; }
    readonly Random rng; double due = -1, air, still; double lastTime;
    public Drill(int seed = -1) { rng = seed < 0 ? new Random() : new Random(seed); }
    public void Reset() { due = -1; air = still = 0; Landed = false; Touch = 0; lastTime = 0; }
    public bool Active(Heli h) => h.Fault != Fault.None && !Landed;
    /// <summary>The pilot pressed the key.</summary>
    public bool Now(Heli h) { if (When == 0 || h.Fault != Fault.None || h.Crashed || h.OnGround) return false; Break(h); return true; }
    void Break(Heli h) { h.Fail(What == Fault.None ? Faults.All[rng.Next(Faults.All.Length)] : What, rng.Next(3)); Landed = false; still = 0; }
    /// <summary>Call every frame while flying.</summary>
    /// <returns>true at the moment of a safe landing after a failure</returns>
    public bool Step(Heli h, double dt)
    {
        if (h.Time < lastTime) Reset(); lastTime = h.Time; if (h.Crashed) return false;
        if (h.Fault == Fault.None)
        {
            if (h.OnGround || h.Altitude < 1.5) return false; air += dt; if (When != 2) return false;
            if (due < 0) due = 6 + rng.NextDouble() * Math.Max(1, Within - 6); if (air >= due) Break(h); return false;
        }
        if (Landed) return false; still = h.OnGround && h.Vel.Length < 0.25 && h.W.Length < 0.3 ? still + dt : 0;
        if (still < 0.7) return false; Landed = true; Touch = h.ImpactSpeed; return true;
    }
}
