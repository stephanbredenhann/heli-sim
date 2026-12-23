# Contracts between parts
World axes: +X right, +Y up, -Z forward. Metres. Pilot stands near (0, 1.7, 9) looking at -Z. Heli starts at the origin, nose to -Z (tail-in).

## Heli GLB  (assets/heli/ID.glb and ID_lite.glb for each id in HeliConfig.All)
Origin = mast axis on the plane of the skid bottoms. Nose -Z, up +Y (after glTF export).
Nodes, exact names. Pivots must have identity rotation at rest:
- Body         everything static (frames, boom, skids, servos, motor...), may have child meshes
- Canopy       separate mesh, so it can fly off
- MainRotor    pivot at hub centre, spins about local Y; children: hub parts, Grip_A (+X), Grip_B (-X)
  - Grip_A/B   pivots on the feathering axis (local X); contain the grip and Blade_A / Blade_B
- Swash        pivot on mast at the swashplate, tilts about X/Z, slides on Y
- TailRotor    pivot at tail hub, spins about local X; children TailGrip_A (+Y), TailGrip_B (-Y) with TailBlade_A/B
- MainGear     pivot on mast, spins about local Y
Beside each GLB, a JSON file with measured positions (metres): mainHub, tailHub, skidPoints[4], canopyNose, finBottom, mainRadius, tailRadius, mainChord, tailChord, linkArm, tipColor (linear RGB, for the rotor blur). Vertex colours of the full model hold baked shading.

## Field  (src/Field/FlyingField.cs)
`public partial class FlyingField : Node3D, IWorld` with
`void Build(Quality q)` (idempotent, called again when quality changes), `Vector3 PilotPosition`, `Vector3 HeliStart`,
`void SetWind(Vector3 metresPerSecond)` for windsock, grass and trees.

## UI  (src/UI/*.cs)
`public partial class Ui : CanvasLayer` with `void Init(IGame game)` and `void Sync(float dt)` (called every frame by Game).
The UI only talks to IGame. Game handles gameplay keys; Ui handles menu navigation, and owns calibration through `Calibrator`.

## Audio  (src/Game/HeliAudio.cs)
`public partial class HeliAudio : Node3D` with `void Init(Heli heli)` and `void Sync(float dt, bool active)`; positions itself at the helicopter.

## Flight controller  (src/Fbl, namespace HeliSim.Fbl, no Godot types)
- `FlightController`: `void Reset()`, `FblTune Tune { get; set; }` (swappable in flight without a bump), `FcOutputs Step(in Controls u, in FcSensors s, double dt)`. Constructed with a HeliConfig. Heli owns one as `Heli.Fc`.
- `FblSetup`: `string Brand`, `static FblSetup Load(string dir, string heliId)`, `void Save()`, `double Get(string id, int bank)`, `void Set(string id, int bank, double v)`, `FblTune Compile(int bank, HeliConfig c)`, `void ResetToDefaults()`. Changing `Brand` keeps each brand's own values.
- `FblBrands.All`: `FblBrand(Id, Name, Pages)`; `FblPage(Title, Params)`; `FblParam(Id, Label, Unit, Min, Max, Step, Default, PerBank, Options?, Help, Effect, Apply)`. `Effect` is Full, Approximate or None; None is shown but labelled "no effect in the sim". `Apply(FblTune, double value, HeliConfig)`.
- Screen: `src/UI/FblScreen.cs`, `public partial class FblScreen : Control` with `void Init(IGame g, Action close)` and `void Sync(float dt)`.

## Simulated EdgeTX radio  (src/Edge, namespace HeliSim.Edge, no Godot types)
- `EdgeModel` (all model data), `EdgeRadio`: `EdgeModel Model`, `bool Enabled` (false = the real radio's own mixes are used), `RxMap Map`, `RadioHardware Hardware`, `void Step(double dt)`, `double[] Channels` (32, -1..1 after outputs), `double[] Mixes`, `int FlightMode`, `bool[] Logical`, `double SourceValue(string name)`, `Controls ToControls()`, `static EdgeRadio Load(string dir)`, `void Save()`, `ImportResult ImportYaml(string text)` for a model file from a real radio's SD card.
- Screen: `src/UI/EdgeScreen.cs`, `public partial class EdgeScreen : Control` with `void Init(IGame g, Action close)` and `void Sync(float dt)`.

## Drones  (assets/drone/quad250.glb, quad180.glb; src/Fpv, src/Drone)
- Metres, nose to -Z, origin at the centre of gravity. Mesh nodes `Body`, `Cam` (pivot at its centre), `Bell` (pivot at the prop plane, 14 mm above the origin) and `P2R P2L P3R P3L P4R P4L` (props, 100 mm across, R turns clockwise from above). The sim places, scales and spins them.
- Materials recoloured at run time: `Accent`, `PropPlastic`, `LED`.
- Motor order as Betaflight numbers them: rear right, front right, rear left, front left.
- `Course.Solids` is the only description of the park: collisions, video blocking, the mesh and the map all read it.
- `FpvScreen` sits on canvas layer -1, above the 3D picture and below the HUD.
