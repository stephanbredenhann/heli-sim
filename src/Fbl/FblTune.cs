using HeliSim.Physics;
namespace HeliSim.Fbl;

/// <summary>Brand-neutral flight controller settings: the only thing the engine reads. Gains are multipliers on
/// values that already suit the helicopter, so 1 everywhere flies well. Brands map their own numbers onto this.</summary>
public sealed class FblTune
{
    // --- stick feel, per axis: roll, pitch, yaw
    public double[] MaxRate = { 270, 270, 420 };        // deg/s
    public double[] Expo = { 0.25, 0.25, 0.20 };        // 0..1
    public double[] Deadband = { 0, 0, 0.01 };          // fraction of stick
    public double[] Response = { 1, 1, 1 };             // how fast the setpoint may move, 1 = default, higher = snappier
    public double[] AccelLimit = { 0, 0, 0 };           // deg/s2, 0 = only the airframe's own limit
    // --- cyclic loops, roll and pitch
    public double[] P = { 1, 1 }, I = { 1, 1 }, D = { 0, 0 }, F = { 1, 1 }, Boost = { 0, 0 };   // F feed-forward, Boost extra on stick movement
    public double IDecay = 0;                           // 1/s, bleeds the integrators in flight ("flybar" feel)
    public double ILimit = 0.6;                         // fraction of cyclic travel
    public bool PiroComp = true;
    public double CrossCoupling = 1;                    // decoupling of roll from pitch, 1 = correct
    public double CollectiveToPitch = 0;                // elevator added on collective, against pitching up; +-1 useful
    // --- tail
    public double TailP = 1, TailI = 1, TailD = 0, TailF = 1;
    public double StopCw = 1, StopCcw = 1;              // stop hardness, nose right / nose left
    public double TailCollectiveFF = 1, TailCyclicFF = 0; // torque precompensation (RevoMIX)
    public bool HeadingHold = true;
    public double TailLimitCw = 1, TailLimitCcw = 1;    // fraction of mechanical travel
    // --- swash
    public double CollectiveMax = 1, CollectiveMin = 1; // fraction of the helicopter's maximum, up and down
    public double CollectiveExpo = 0;
    public double CyclicRing = 1;                       // fraction of maximum cyclic
    public double SwashPhaseDeg = 0;                    // extra rotation of the swash, 0 = correct
    public double TrimRollDeg = 0, TrimPitchDeg = 0;
    public bool[] GyroReversed = { false, false, false }; // a classic set-up mistake: crashes on lift-off
    // --- governor
    public bool Governor = true;                        // off = throttle channel drives the motor directly
    public double[] HeadSpeeds = { 0, 0, 0 };           // rpm per flight mode, 0 = helicopter default
    public double GovP = 1, GovI = 1, GovF = 0;         // F: throttle added with collective and cyclic
    public double SpoolSeconds = 9, BailoutSeconds = 1.6;
    // --- self-level and rescue
    public double LevelAngle = 40, LevelGain = 1;
    public double RescueCollectiveDeg = 7, RescueSeconds = 0.6; // pull after levelling; time allowed to roll upright
    public bool RescueToNearest = false;                // true = may stay inverted, false = always upright

    /// <summary>Settings that fly the given helicopter well.</summary>
    public static FblTune For(HeliConfig c) { var t = new FblTune(); t.MaxRate[0] = t.MaxRate[1] = c.CyclicRate; t.MaxRate[2] = c.YawRate; return t; }

    public FblTune Clone()
    {
        var t = (FblTune)MemberwiseClone();
        foreach (var f in typeof(FblTune).GetFields()) if (f.GetValue(this) is System.Array a) f.SetValue(t, a.Clone());
        return t;
    }
}

public struct FcSensors
{
    public V3 Gyro;            // rad/s, body frame
    public V3 Up;              // world up in the body frame (from the attitude estimate)
    public double HeadSpeed;   // rad/s
    public bool OnGround;
    public double Thrust;      // N, stands in for the accelerometer
    public double FollowRate, SwashPhase, TailInflow; // what a well set-up unit knows about its helicopter
    public double BladeRatio;  // motor speed over no-load speed at full voltage, 0..1.x
}

public struct FcOutputs { public double SwashX, SwashZ, Collective, TailPitch /* rad, before the servos */, Duty /* 0..1 */; }
