using System; using Godot; using HeliSim.Physics;
namespace HeliSim;

/// <summary>Plays the helicopter: four pitched loops, field ambience and a crash. Six voices in all.</summary>
public partial class HeliAudio : Node3D
{
    static readonly string[] Files = { "rotor", "load", "motor", "tail" };
    readonly AudioStreamPlayer3D[] loops = new AudioStreamPlayer3D[HeliMix.Loops];
    readonly HeliMix mix = new(); AudioStreamPlayer ambience = null!; AudioStreamPlayer3D crash = null!;
    Heli? sim; bool wasCrashed, wasGone; float duck; double lastTime;

    public override void _Ready() => Build();
    void Build()
    {
        if (crash != null) return;
        for (int i = 0; i < loops.Length; i++) loops[i] = Voice(Files[i], true);
        crash = Voice("crash", false);
        ambience = new AudioStreamPlayer { Stream = Wav("ambience", true), VolumeDb = -80 }; AddChild(ambience);
    }
    static AudioStreamWav Wav(string name, bool loop)
    {
        var w = GD.Load<AudioStreamWav>($"res://assets/audio/{name}.wav"); w.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
        if (loop) { w.LoopBegin = 0; w.LoopEnd = (int)Math.Round(w.GetLength() * w.MixRate); }
        return w;
    }
    AudioStreamPlayer3D Voice(string name, bool loop)
    {   // HeliMix does distance and Doppler; Godot only pans
        var p = new AudioStreamPlayer3D { Stream = Wav(name, loop), VolumeDb = -80, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.Disabled, AttenuationFilterCutoffHz = 20500, DopplerTracking = AudioStreamPlayer3D.DopplerTrackingEnum.Disabled, PanningStrength = 0.7f, MaxDb = 3 };
        AddChild(p); return p;
    }

    public override void _ExitTree() => StopAll();
    public void StopAll() { foreach (var p in loops) p?.Stop(); crash?.Stop(); ambience?.Stop(); }

    public void Init(Heli heli) { Build(); sim = heli; mix.Reset(); crash.Stop(); wasCrashed = wasGone = false; lastTime = 0; }

    /// <param name="active">false in the menu: quieter</param>
    public void Sync(float dt, bool active)
    {
        if (sim == null || dt <= 0) return;
        var o = sim.Origin; GlobalPosition = new Vector3((float)o.X, (float)o.Y, (float)o.Z);
        if (sim.Time < lastTime) { mix.CutDoppler(); wasCrashed = wasGone = false; crash.Stop(); } // reset
        lastTime = sim.Time;
        var cam = GetViewport().GetCamera3D(); float dist = cam != null ? cam.GlobalPosition.DistanceTo(GlobalPosition) : 9;
        duck += ((active ? 1f : 0.3f) - duck) * Math.Min(1, dt * 6);
        mix.Update(sim, dist, dt);
        for (int i = 0; i < loops.Length; i++)
        {
            float g = mix.Gain[i] * duck; var p = loops[i];
            if (g < 0.0005f) { if (p.Playing) p.Stop(); continue; }
            p.PitchScale = mix.Pitch[i]; p.VolumeDb = Mathf.LinearToDb(g); if (!p.Playing) p.Play();
        }
        bool hit = (sim.Crashed && !wasCrashed) || (sim.BladesGone && !wasGone); wasCrashed = sim.Crashed; wasGone = sim.BladesGone;
        if (hit) { float hard = sim.BladesGone ? 1f : Math.Clamp((float)sim.ImpactSpeed / 6f, 0.35f, 0.9f); crash.PitchScale = sim.C.R < 0.5 ? 1.25f : 0.95f; crash.VolumeDb = Mathf.LinearToDb(0.6f * hard * (float)HeliMix.Distance(dist)); crash.Play(); }
        float wind = Math.Clamp((float)sim.WindNow.Length / 10f, 0, 1); ambience.VolumeDb = Mathf.LinearToDb((0.03f + 0.17f * wind) * (active ? 1f : 0.7f)); if (!ambience.Playing) ambience.Play();
    }
}
