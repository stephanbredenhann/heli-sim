using System; using System.Collections.Generic; using System.Linq; using Godot; using HeliSim.Fpv; using HeliSim.Physics;
namespace HeliSim;

/// <summary>The parts of the game added around the helicopters: workshop, failures, logbook, and the FPV drones with their park.</summary>
public partial class Game
{
    // ---- workshop
    static T Of<T>(Dictionary<string, T> d, string id) where T : new() { if (!d.TryGetValue(id, out var v) || v == null) d[id] = v = new T(); return v; }
    public HeliBuild HeliParts => Of(Settings.Builds, Sim.C.Id); public QuadBuild? DroneParts => Drone == null ? null : Of(Settings.Drones, Drone.C.Id);
    /// <summary>After editing the parts: fit them. Puts the aircraft back at the start.</summary>
    public void PartsChanged() { if (Drone != null) LoadDrone(Drone.C.Id); else LoadHeli(Sim.C.Id); Radio.OnReset(); SaveSettings(); }
    /// <summary>After editing the drone's flight controller: takes effect in the air.</summary>
    public void DroneTuned() { Drone?.Refit(); SaveSettings(); }

    // ---- failures and logbook
    public Drill Drill { get; } = new(); double droneDue = -1, droneAir, droneDrop; public double Flown { get; private set; } double beepAt; bool wasAir, wasDown; public string Verdict { get; private set; } = "";
    void Watch(double dt)
    {
        var s = Settings; Drill.When = s.FailWhen; Drill.What = s.FailWhat; Drill.Within = s.FailWithin; bool air, down; double soc; 
        if (Drone is { } q) { air = !q.OnGround && q.Armed; down = q.Broken; soc = q.Endless ? 1 : q.Soc; DroneFaults(q, dt); }
        else { air = !Sim.OnGround; down = Sim.Crashed; soc = Sim.Tune.InfiniteBattery ? 1 : 1 - Sim.ChargeUsed / Sim.Capacity; if (Drill.Step(Sim, dt)) { Verdict = $"{Faults.Name(Sim.Fault)}, touched down at {Drill.Touch:0.0} m/s"; if (pilot == null && demo == null) s.Log.Saves++; } if (Sim.Fault == Fault.None) Verdict = ""; }
        if (air) { Flown += dt; s.Log.Seconds += dt; if (!wasAir && Flown < dt * 1.5) s.Log.Flights++; } if (down && !wasDown) s.Log.Crashes++; wasAir = air; wasDown = down;
        if (air && soc < 0.2 && (beepAt -= dt) < 0) { beepAt = soc < 0.1 ? 0.7 : 1.8; droneAudio?.Beep(); }
    }
    void DroneFaults(Quad q, double dt)
    {
        if (droneDrop > 0 && (droneDrop -= dt) <= 0) q.SignalLost = false; if (Settings.FailWhen != 2 || q.OnGround || droneDue < -1) return;
        if (droneDue < 0) droneDue = 6 + Random.Shared.NextDouble() * Math.Max(1, Settings.FailWithin - 6); if ((droneAir += dt) >= droneDue) { FailDrone(q); droneDue = -2; }
    }
    void FailDrone(Quad q) { bool signal = Settings.FailWhat == Fault.Signal || (Settings.FailWhat == Fault.None && Random.Shared.Next(2) == 0); if (signal) { q.SignalLost = true; droneDrop = 6; } else q.PropGone[Random.Shared.Next(4)] = true; }
    public void FailNow() { if (Settings.FailWhen == 0) return; if (Drone is { } q) { if (!q.OnGround && !q.Broken && droneDrop <= 0 && !q.PropGone.Any(p => p)) FailDrone(q); } else Drill.Now(Sim); }
    void Fresh() { Flown = 0; droneDue = -1; droneAir = droneDrop = 0; Drill.Reset(); Verdict = ""; wasAir = wasDown = false; }

    // ---- drones
    public Quad? Drone { get; private set; } public Race? Race { get; private set; } Course? parkPlan; public Course? Course => Drone == null ? null : parkPlan; public AnalogLink Link { get; } = new(); CourseView? park; string parkKey = ""; DroneView? droneView; DroneAudio? droneAudio; FpvScreen? fpv; AutoPilot? pilot; double linkAcc; int linkLog; FlightMode wasFlight;
    public bool Goggles => Drone != null && cam.Mode == HeliSim.View.Fpv && State == GameState.Flying && cam.Film.Trim() == "";
    public string OsdLine(int row) => fpv?.Line(row) ?? "";
    static bool IsDrone(string id) => id.StartsWith("quad");
    void LoadDrone(string id)
    {
        if (Sim == null) LoadHeli("trex700"); else Sim.Reset(V3.Zero, 0); parkPlan ??= HeliSim.Fpv.Course.Park(); var c = QuadConfig.Get(id, Of(Settings.Drones, id)); Drone = new Quad(c, field) { Course = parkPlan }; Race = new Race(parkPlan) { Best = Settings.BestLaps.GetValueOrDefault(id) }; if (!Radio.Drone && !Radio.Bound(Fn.Mode)) Radio.Mode = 0; Radio.Drone = true;
        if (droneView == null) { droneView = new DroneView { Name = "Drone" }; AddChild(droneView); fpv = new FpvScreen { Name = "Goggles" }; AddChild(fpv); StartWarmUp(); } droneView.Init(Drone, field, field.Night, Quality.ShadowSize > 0); droneView.Visible = true; view.Visible = false; field.SetWash(Vector3.Zero, 1, 0); ShowPark(); PlaceDrone(); ApplySim(); if (cam.Mode is HeliSim.View.Pilot or HeliSim.View.Close) cam.Mode = HeliSim.View.Fpv; cam.Snap();
    }
    void UnloadDrone() { Drone = null; pilot = null; Race = null; Radio.Drone = Radio.Spring = false; if (!Radio.Bound(Fn.Mode)) Radio.Mode = 1; droneAudio?.StopAll(); if (droneView != null) droneView.Visible = false; if (fpv != null) fpv.Visible = false; if (park != null) park.Visible = false; view.Visible = true; if (cam.Mode == HeliSim.View.Fpv) cam.Mode = HeliSim.View.Pilot; }
    public bool AutoLap => pilot != null && demo == null;
    public void ShowLap() { if (Drone == null) return; pilot = null; ResetHeli(); pilot = new AutoPilot(Course!) { Pace = 20 }; Fly(); }
    void ShowPark() { if (Drone == null) return; string k = $"{field.Night}{Quality.Tier}"; if (park == null) { park = new CourseView { Name = "Park" }; AddChild(park); } park.Visible = true; if (k != parkKey) { parkKey = k; park.Build(parkPlan!, field.Night, Quality); } }
    void PlaceDrone() { Drone!.Reset(Course!.Start, Course.StartYaw); Race!.Reset(); Link.Reset(); droneAudio?.Reset(); Fresh(); wasFlight = Drone.Now; }
    void StepDrone(Quad q, Controls u)
    {
        if (pilot != null) u = Radio.Now = q.Time < 0.4 ? new Controls { FlightMode = Math.Max(0, Array.IndexOf(q.T.Modes, FlightMode.Acro)), Collective = -1 } : pilot.Fly(q, Race!.Next); q.Step(u); int g = Race!.Step(q.Pos, Quad.Dt); if (g == 2 && pilot == null && Race.NewBest) { Settings.BestLaps[q.C.Id] = Race.Best; SaveSettings(); }
        if (q.Now != wasFlight) { if (wasFlight == FlightMode.AltHold && !q.OnGround) Radio.KeyCollective((float)(((q.DutyFor(q.C.Weight / 4) - q.T.Idle) / (1 - q.T.Idle)) * 2 - 1)); wasFlight = q.Now; } Radio.Spring = q.Now is FlightMode.AltHold or FlightMode.GpsRescue && q.Armed;
        if ((linkAcc += Quad.Dt) >= 0.004) { var p = field.PilotPosition; Link.Step(linkAcc, q.C.B, q.Pos + new V3(0, 0.05, 0), q.Att, q.Vel, new V3(p.X, p.Y, p.Z), Course, field.Obstacles, q.Amps, q.Volts, q.C.Cells); linkAcc = 0; if (args.ContainsKey("linklog") && (int)(q.Time * 10) != linkLog) { linkLog = (int)(q.Time * 10); GD.Print($"link {q.Time:0.0} {q.Pos} {Link.Dbm:0} dBm block {Link.Block:0.0} noise {Link.Noise:0.00} tear {Link.Tear:0.00}"); } }
    }
    void SyncDrone(Quad q, float dt, bool flying)
    {
        droneView!.Sync(dt); park?.Next(flying ? Race!.Next : -1); bool on = Goggles; droneView.Inside(on); if (fpv!.Visible != on) fpv.Visible = on; if (on) { cam.Ride(droneView.Eye); fpv.Sync(q, Link, Race!, Course!, cam, dt, Settings.Analog, Flown, DroneWarning(q)); } else cam.Follow(droneView, 0.36f, dt, groundAt ??= (x, z) => (float)field.Height(x, z), !flying); droneAudio?.Sync(q, on, dt, flying);
    }
    /// <summary>Why it does not fly, in the words of the on-screen display.</summary>
    string DroneWarning(Quad q) => AutoLap ? "AUTOPILOT  R ENDS IT" : q.Broken ? "CRASHED  R RESETS" : q.SignalLost ? "RXLOSS" : q.Rescuing ? "RESCUE" : q.Turtled ? "SPACE TURNS IT OVER" : !q.Endless && q.Soc <= 0 ? "BATTERY EMPTY" : !q.Armed && Radio.Now.ThrottleHold ? "DISARMED" : !q.Armed ? "THROTTLE DOWN TO ARM" : "";
}
