using System; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Four motors, four voices, each at its own speed. In the goggles you hear them from the frame, otherwise from where you stand.</summary>
public partial class DroneAudio : Node3D
{
    readonly AudioStreamPlayer3D[] motor = new AudioStreamPlayer3D[4]; AudioStreamPlayer3D crash = null!; AudioStreamPlayer beep = null!; double last = -1, radial; bool wasBroken; float duck;
    public override void _Ready()
    {
        AudioStreamWav W(string n, bool loop) { var w = GD.Load<AudioStreamWav>($"res://assets/audio/{n}.wav"); w.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled; if (loop) { w.LoopBegin = 0; w.LoopEnd = (int)Math.Round(w.GetLength() * w.MixRate); } return w; }
        AudioStreamPlayer3D V(string n, bool loop) { var p = new AudioStreamPlayer3D { Stream = W(n, loop), VolumeDb = -80, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, AttenuationFilterCutoffHz = 20500, PanningStrength = 0.6f, MaxDb = 3 }; AddChild(p); return p; }
        for (int i = 0; i < 4; i++) motor[i] = V("prop", true); crash = V("crash", false);
        var d = new byte[2 * 5512]; for (int i = 0; i < 5512; i++) { short s = (short)(9000 * Math.Sign(Math.Sin(i * 2 * Math.PI * 2000 / 22050)) * Math.Min(1, Math.Min(i, 5512 - i) / 200.0)); d[i * 2] = (byte)s; d[i * 2 + 1] = (byte)(s >> 8); } beep = new AudioStreamPlayer { Stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = 22050, Data = d }, VolumeDb = -8 }; AddChild(beep);
    }
    public void Beep() { if (!beep.Playing) beep.Play(); }
    public void StopAll() { foreach (var m in motor) m?.Stop(); crash?.Stop(); beep?.Stop(); }
    public override void _ExitTree() => StopAll();
    public void Reset() { last = -1; wasBroken = false; crash.Stop(); }
    public void Sync(Quad q, bool goggles, float dt, bool active)
    {
        if (dt <= 0) return; GlobalPosition = HeliView.G(q.Pos); duck += ((active ? 1f : 0.3f) - duck) * Math.Min(1, dt * 6); var cam = GetViewport().GetCamera3D(); double dist = cam != null ? cam.GlobalPosition.DistanceTo(GlobalPosition) : 5;
        if (goggles) { dist = 2.6; last = -1; radial = 0; } else { if (last >= 0) { double v = (dist - last) / dt; if (Math.Abs(v) < 90) radial += (v - radial) * Math.Min(1, dt / 0.05); } last = dist; } double dop = 343 / (343 + M.Clamp(radial, -60, 60)), far = Math.Pow(Math.Min(1, 4 / Math.Max(dist, 0.1)), 0.95);
        for (int i = 0; i < 4; i++)
        {
            double rps = q.Omega[i] / (2 * Math.PI), k = rps / 380, load = q.PropGone[i] ? 0.15 : 1; float g = (float)(0.24 * Math.Pow(Math.Min(1.25, k), 1.1) * load * far * duck); var p = motor[i]; if (g < 0.0005f) { if (p.Playing) p.Stop(); continue; }
            p.PitchScale = (float)Math.Clamp(rps / 100 * dop * (q.C.P.Blades / 3.0 * 0.5 + 0.5), 0.05, 6); p.VolumeDb = Mathf.LinearToDb(g); if (!p.Playing) p.Play((float)i * 0.23f);
        }
        if ((q.Broken && !wasBroken) || q.HardHit > 2.5) { crash.PitchScale = q.Broken ? 1.5f : 2.1f; crash.VolumeDb = Mathf.LinearToDb((q.Broken ? 0.55f : 0.22f) * (float)Math.Max(0.1, far)); crash.Play(); } q.HardHit = 0; wasBroken = q.Broken;
    }
}
