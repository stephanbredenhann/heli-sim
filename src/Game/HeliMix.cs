using System; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Loop pitches and gains from the flight model. No Godot types, so audio_src/MixTest can render
/// exactly what the sim plays. Pitches are relative to the base frequencies in audio_src/make_audio.py.</summary>
public sealed class HeliMix
{
    public const int Rotor = 0, Load = 1, Motor = 2, Tail = 3, Loops = 4;
    const double RotorBase = 60, MotorBase = 300, TailBase = 270, SoundSpeed = 343;
    public readonly float[] Pitch = { 1, 1, 1, 1 }, Gain = new float[Loops];   // linear gain, distance included
    double motorOmega, motorOn, load, rough, radial, lastDist = -1, time;

    public void Reset() { motorOmega = motorOn = load = rough = radial = 0; lastDist = -1; Array.Clear(Gain); }
    /// <summary>Call when the camera jumps, so the jump is not heard as Doppler.</summary>
    public void CutDoppler() { lastDist = -1; radial = 0; }

    static double Ease(double v, double to, double dt, double tau) => v + (to - v) * (1 - Math.Exp(-dt / tau));
    /// <summary>1 up close, then falling with distance; k above 1 loses treble-heavy sounds sooner.</summary>
    public static double Distance(double d, double k = 1) => Math.Pow(Math.Min(1, 6 / Math.Max(d, 0.1)), 0.85 * k);

    public void Update(Heli h, double dist, double dt)
    {
        dt = Math.Clamp(dt, 1e-4, 0.1); var c = h.C;
        double w = h.Main.Omega, top = M.Rad(c.HeadSpeeds[2]), rel = w / top, big = Math.Sqrt(c.R / 0.791); // 1 for a 700, 0.67 for a 450
        if (lastDist >= 0) { double v = (dist - lastDist) / dt; if (Math.Abs(v) < 90) radial = Ease(radial, v, dt, 0.06); }
        lastDist = dist; double doppler = SoundSpeed / (SoundSpeed + Math.Clamp(radial, -60, 60));

        // the one-way bearing lets the motor drop away when the blades overrun it
        double shaft = w * c.Gear; bool pulling = h.Amps > 0.01;
        motorOmega = pulling ? Ease(motorOmega, shaft, dt, 0.05) : Ease(motorOmega, 0, dt, 0.7);
        motorOn = Ease(motorOn, pulling ? 0.30 + 0.70 * Math.Sqrt(Math.Min(1, h.Amps / c.MaxCurrent)) : 0, dt, pulling ? 0.05 : 0.10);

        double weights = h.BladesGone ? 0 : Math.Abs(h.Main.Thrust) / (c.Mass * M.G);
        load = Ease(load, Math.Min(6, weights), dt, 0.025);
        double stall = M.Smooth(0.08, 0.5, h.Main.StallFrac);
        rough = Ease(rough, Math.Max(stall, Math.Pow(h.Main.Vrs, 0.6)), dt, 0.05);
        double air = h.BladesGone ? 0 : Math.Pow(Math.Min(1.2, rel), 2.2);   // aerodynamic noise climbs steeply with tip speed
        double pitch = Math.Abs(h.Collective) / c.MaxCollective, hard = Math.Pow(load, 0.6);
        // vortex ring thrashes: uneven beating a few times a second
        time = (time + dt) % 1000; double thrash = 1 + 0.55 * h.Main.Vrs * Math.Sin(time * 23) * Math.Sin(time * 8.3 + 1);

        Set(Rotor, w / Math.PI / RotorBase * doppler, air * big * (0.22 + 0.24 * hard + 0.20 * rough) * thrash * Distance(dist, 0.9));
        Set(Load, w / Math.PI / RotorBase * doppler, air * (0.4 + 0.6 * big) * (0.17 + 0.10 * hard + 0.14 * pitch + 0.70 * rough) * thrash * Distance(dist, 1.15));
        double sum = Gain[Rotor] + Gain[Load]; if (sum > 0.80) { float k = (float)((0.80 + (sum - 0.80) * 0.35) / sum); Gain[Rotor] *= k; Gain[Load] *= k; } // ease off before the loudspeaker would distort
        Set(Motor, motorOmega / (2 * Math.PI) / MotorBase * doppler, M.Smooth(0.01, 0.25, motorOmega / (top * c.Gear)) * motorOn * 0.32 * Distance(dist, 1.1));
        double tl = h.BladesGone ? 0 : Math.Min(1.5, Math.Abs(h.TailPitch) / 0.3);
        double tw = h.TailOmega, tr = Math.Pow(Math.Min(1.2, tw / (top * c.TailGear)), 2.2);
        Set(Tail, tw / Math.PI / TailBase * doppler, (h.BladesGone ? 0 : tr) * (0.6 + 0.4 * big) * (0.07 + 0.13 * tl) * Distance(dist));
    }
    void Set(int i, double pitch, double gain)
    {   // below a tenth of base speed a loop is only a rumble: fade it out
        double fade = M.Smooth(0.06, 0.16, pitch); Pitch[i] = (float)Math.Clamp(pitch, 0.05, 4); Gain[i] = (float)(gain * fade);
    }
}
