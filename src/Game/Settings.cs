using System; using System.Collections.Generic; using System.Text.Json; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

public enum Fn { Collective, Rudder, Elevator, Aileron, Hold, Mode, Level, Reset, Rescue }

/// <summary>One function's source on the radio: an axis with measured travel, or a button.</summary>
public sealed class Binding { public int Axis { get; set; } = -1; public int Button { get; set; } = -1; public float Min { get; set; } = -1; public float Mid { get; set; } public float Max { get; set; } = 1; public bool Invert { get; set; } }
public sealed class RadioProfile { public Dictionary<Fn, Binding> Map { get; set; } = new(); }

public sealed class FlightLog { public int Flights { get; set; } public double Seconds { get; set; } public int Crashes { get; set; } public int Saves { get; set; } }

public sealed class Settings
{
    public string Heli { get; set; } = "trex700";
    public int Tier { get; set; } = -1;                 // -1 = pick automatically
    public bool TierWasAuto { get; set; } = true;
    public int TargetFps { get; set; } = 60; public bool Vsync { get; set; } = true; public bool Fullscreen { get; set; }
    public string Sky { get; set; } = "afternoon";     // time of day, see SkyInfo
    public float Volume { get; set; } = 0.8f;
    public float RateScale { get; set; } = 1f; // training aid on top of the flight controller's own rates
    public float CollectiveScale { get; set; } = 1f;
    public bool SelfLevel { get; set; } = true; public bool InfiniteBattery { get; set; } = true; public bool Crashes { get; set; } = true;
    public float WindSpeed { get; set; } = 1.5f; public float WindGust { get; set; } = 0.3f; public float WindFrom { get; set; } = 60;
    public bool AutoZoom { get; set; } = true; public bool ShowSticks { get; set; } = true;
    public int StickMode { get; set; } = 2;             // which gimbal each function is drawn on, 1-4
    public Dictionary<string, RadioProfile> Radios { get; set; } = new();   // by backend, device and layout

    public Dictionary<string, HeliBuild> Builds { get; set; } = new(); public Dictionary<string, QuadBuild> Drones { get; set; } = new();   // parts fitted, by aircraft
    public int FailWhen { get; set; } public Fault FailWhat { get; set; } public float FailWithin { get; set; } = 60; public bool FailTell { get; set; } = true;   // 0 never, 1 on F, 2 by surprise
    public bool Analog { get; set; } = true; public Dictionary<string, double> BestLaps { get; set; } = new(); public FlightLog Log { get; set; } = new();

    static string PathOnDisk => ProjectSettings.GlobalizePath("user://settings.json");
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
    public static Settings Load()
    {
        try { if (System.IO.File.Exists(PathOnDisk)) return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(PathOnDisk)) is { } s ? s.Mend() : new(); }
        catch (Exception e) { GD.PushWarning($"settings unreadable, using defaults: {e.Message}"); }
        return new();
    }
    /// <summary>A hand-edited or older file may leave holes.</summary>
    Settings Mend() { Builds ??= new(); Drones ??= new(); BestLaps ??= new(); Log ??= new(); Radios ??= new(); foreach (var d in Drones.Values) if (d != null) { d.Bf ??= new(); d.Bf.Values ??= new(); d.Colour ??= "orange"; d.Motor = Math.Max(0, d.Motor); d.Prop = Math.Max(0, d.Prop); d.Pack = Math.Max(0, d.Pack); d.Age = Math.Clamp(d.Age, 0, 2); d.Vtx = Math.Clamp(d.Vtx, 0, 3); d.Antenna = Math.Clamp(d.Antenna, 0, 1); d.Goggles = Math.Clamp(d.Goggles, 0, 1); } foreach (var b in Builds.Values) if (b != null) { b.Paint ??= "factory"; b.Lights ??= "factory"; b.Age = Math.Clamp(b.Age, 0, 2); b.Motor = Math.Clamp(b.Motor, 0, HeliBuild.Motors.Length - 1); b.Blades = Math.Clamp(b.Blades, 0, HeliBuild.BladeSets.Length - 1); b.Dampers = Math.Clamp(b.Dampers, 0, HeliBuild.DamperSets.Length - 1); b.Servos = Math.Clamp(b.Servos, 0, HeliBuild.ServoSets.Length - 1); b.PackForward = Math.Clamp(b.PackForward, -40, 40); } FailWhen = Math.Clamp(FailWhen, 0, 2); return this; }
    public bool Save()
    {
        try { string t = PathOnDisk + ".tmp"; System.IO.File.WriteAllText(t, JsonSerializer.Serialize(this, Opt)); System.IO.File.Move(t, PathOnDisk, true); return true; }
        catch (Exception e) { GD.PushWarning($"could not save settings: {e.Message}"); return false; }
    }
}
