using HeliSim.Physics;
namespace HeliSim;

public enum GameState { Menu, Flying }

/// <summary>What the UI may read and do. Implemented by Game (src/Game/Game.cs).</summary>
public interface IGame
{
    GameState State { get; }
    Settings Settings { get; }
    Heli Sim { get; }
    RadioInput Radio { get; }
    Quality Quality { get; }        // tier in use right now
    bool TuningQuality { get; }     // automatic tier search is running
    bool IsCompatibility { get; }   // OpenGL renderer active
    string GpuName { get; }
    float Fps { get; }
    float GpuMs { get; }            // 0 when the driver cannot report it
    float PhysicsMs { get; }        // per frame
    float RenderScale { get; }      // dynamic resolution, 0..1
    View View { get; set; }
    bool ShowPerf { get; set; }

    void Fly();                     // leave the menu, keeps the current flight
    void OpenMenu();
    void ResetHeli();
    void SelectHeli(string id);     // an Id from HeliConfig.All
    void SetTier(int tier);         // -1 = automatic; may restart the sim to change renderer
    bool TierNeedsRestart(int tier);
    void ApplySettings();           // after editing Settings: applies volume, vsync, fullscreen, wind, rates..., and saves
    void Quit();

    // workshop, failures, logbook
    HeliBuild HeliParts => new(); Fpv.QuadBuild? DroneParts => null; void PartsChanged() { } void DroneTuned() { } double Flown => 0; string Verdict => "";
    // the drone being flown, null while a helicopter is out
    Fpv.Quad? Drone => null; Fpv.Race? Race => null; Fpv.Course? Course => null; bool Goggles => false; bool AutoLap => false; void ShowLap() { }   // the autopilot flies the course

    // default bodies so test doubles need not implement them
    Fbl.FblSetup Fbl => throw new System.NotSupportedException();     // flight controller settings of the current helicopter
    void FblChanged() { }                                             // after editing Fbl: recompile into the running sim and save
    Edge.EdgeRadio Edge => throw new System.NotSupportedException();  // simulated EdgeTX transmitter
    void EdgeChanged() { }                                            // after editing the radio: save
}
