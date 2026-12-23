# Current handoff · 2026-12-23, late afternoon

## New: workshop, failures, FPV drones
- `src/Physics/HeliBuild.cs` parts per helicopter (applied in `Game.LoadHeli`), `Fault.cs` failures and the `Drill` that times and judges them, `src/Game/HeliPaint.cs` paint and LED sets.
- `src/Fpv/` pure C# (no Godot): `Quad` flight model, `Betaflight` settings and modes, `QuadConfig` parts, `Course` solids and gates, `Race` laps, `AnalogLink` radio link, `AutoPilot`.
- `src/Drone/` what you see and hear: `DroneView`, `CourseView`, `FpvScreen` (lens, analog picture, 30 x 16 character display), `DroneAudio`. Shaders and models in `assets/drone/`.
- `src/Game/GameDrone.cs` joins it to the game. `Game.Drone` is null while a helicopter is out; then none of the drone code runs. `src/UI/BfScreen.cs` is the setup screen, `TrackMap.cs` the course plan.
- Rebuild models: `$BLENDER -b -P blender/build_drone.py`. Motor sound: Blender's Python with `audio_src/make_prop.py`.
- Tests: `tests/FpvTests` (`dotnet build -c Release`, then run the DLL; `pace` and `trace` print more), `src/Drone/drone_test.tscn` (part of `tests/headless.sh`; `OUT=folder` in a real window saves pictures, but saving stalls the sim and can pause it, so judge pass or fail headless).
- Tests run with `--noradio`, or a radio plugged into the computer opens its set-up screen in the middle of them.
- By hand: `tests/fly.sh NAME -- --heli=quad250 --demo=race --pace=20 --view=fpv`; `--at=x,y,z,yaw` places the drone.
- The simulated EdgeTX model is skipped for drones: its throttle hold curve would keep them from arming.

## Installers
- `./build.sh`, then `installer/build_installers.sh [windows|linux|deb|arch|tarball]` fills `dist/`. `VERSION=0.1.1` sets the version; change it in `project.godot` and `export_presets.cfg` too.
- Windows wizard: `installer/heli-sim.nsi`, built with NSIS 3.13 from Debian, unpacked in `tools/nsis` (not part of the source; fetch `nsis` and `nsis-common` again if it is missing).
- Checked 2026-12-23: .deb on Debian 12 and Ubuntu 24.04, Arch package, tarball on Fedora, each installed, flown headless and removed in a clean container. Wizard, game and uninstaller checked in Wine 11.23, not on real Windows. In Wine do not disable `mscoree`, or .NET fails to start.
- The game unpacks its .NET files into the user's cache folder on first start and refreshes them after an update.
- The installers are unsigned. Read the GPL note in the README before handing them to others.

# Earlier the same afternoon


Supersedes the sections below. Nothing committed, pushed or distributed.

## Added this afternoon
- **Four helicopters:** 250, 500, 600, 800. Numbers in `src/Physics/HeliConfig.cs`; models from `blender/build_heli.py` (`sized()` scales a base frame, each has its own canopy shape and paint style), then `blender/build_heli_lite.py`. To add one: a `HeliConfig` in `All`, a `CFG` entry, run both scripts, then `tests/run.sh` and `tests/demos.sh`. The menu, sound and flight controller pick it up by themselves.
- **Light:** six times of day (`src/Field/SkyInfo.cs`, `blender/build_sky.py`), sun strength measured from the HDR photos, cloud shadows, light through leaves and grass, shading baked into the helicopters, lacquer on paint and carbon, contact shadow at the skids, finer near shadows.
- **Trees:** Medium and up blend their edges (`impostor_soft.gdshader`). This relies on each group being stored far to near from the pilot (`BuildTrees`).
- **Night:** lit blades and navigation lights in `HeliView.NightLights`, rings in `rotor_blur.gdshader`.
- **Rotor wash** on the grass (`FlyingField.SetWash`).
- **Physics:** the tail rotor's own drag now twists the boom; a reset clears the tail rotor and rotor noise state.

## Test commands
- `tests/run.sh` flight model, all six (`HELIS="trex250"` picks some). `dotnet run` in tests/SetupTests and tests/QualityTests.
- `PhysicsTests.dll trex250 YawP=0.1` tries one value without editing the file.
- `tests/headless.sh` menus and game. `tests/demos.sh` every helicopter, every demo.
- `tests/fly.sh NAME -- --heli=trex800 --sky=night --demo=circuit --view=chase --tier=3 --time=5` screenshot on a real display. `--film=orbit|ground` hides the menus and films the model.

- `tools/env.sh` turns off the shared compiler: left running after a build, it kept `/tmp/helisim.lock` and every later run timed out.
- `game_test.tscn` with `OUT=folder` on a real display saves a picture of each time of day.
- Test runs are muted unless `--film=` is given (`--film=none` keeps the normal view). `media/` holds the film and stills; it is left out of the exports.

## Known soft spots
- The 250 sits close to several test limits (stick banging, autorotation); retune with care. Its autorotation test flares lower, in proportion to its size.
- The controller shake test accepts 6 Hz and up (was 8): the 600 and 800 rock more slowly.
- Not testable here: a real radio, the Windows build, a truly weak PC, how it sounds through speakers.

---

# Earlier handoff · 2026-12-23, 12:33 SAST

This section supersedes the earlier open list. See [README.md](../README.md) for the pilot guide and [CONTRACT.md](CONTRACT.md) for the interfaces. Nothing committed, pushed or distributed.

## Work completed

- Fixed the duplicate UI test variable and a nullable lookup. The FBL Basis alias was already present. Added deterministic headless UI sizing, explicit controller tab navigation and a real game integration test with simulated devices.
- Radio input pins the device and pauses on loss, overrun, lost focus or long stalls. Hold takes priority over the mixer. Calibration exercises all axes, confirms off then on, and checks hold before Finish. After reset or replacement, arm with a deliberate hold-on then release in flight. Name-only radio profiles need recalibration. Input is queued for 1 ms steps. Linux uses evdev timestamps. Godot and keyboard events only have delivery timestamps.
- Kept the transmitter preview live with own mixes and preserved drawn controls during edits. Saved self-level separately from physical switch positions. Deferred automatic renderer and tier changes to the menu and checked renderer config writes. Fixed a false Vulkan failure on explicit Linux OpenGL launches.
- Fixed inverted ground effect, reversed collective, tail disc terrain and obstacle strikes, battery power reduction and cutoff. The new strike test exposed a 450 skid rebound during autorotation. Changed contact damping from 12 to 24 without changing dimensions or relaxing the landing test. Fixed the crash and flip scripts, HUD indications and audio shutdown.
- Added the pilot guide, [transmitter limits](research/edge.md), [EdgeTX notice](../assets/licenses/EdgeTX.md) and GPLv2 text. Treat the combined sim as GPLv2-bound before distribution.
- Concurrent edits appeared despite the initial single-editor assumption. Preserved the incoming controller reference and handoff notes, field and tree shaders, Ultra graphics, camera and helicopter visual changes. The exports below include the 12:27 graphics edits.

## Observed results

- Debug build passed with zero warnings and errors. Both physics suites passed, 152 checks combined. Setup passed including 394 mixer checks. Quality passed 36 checks. Offline MixTest passed 34 checks against the shipped WAVs.
- `tests/headless.sh` passed at 1280×720 with 43 UI, 34 transmitter, 18 controller and 22 game checks. Headless field rebuilds at all five tiers measured a maximum height discrepancy of 0.0000462 m over 14,400 samples per tier.
- Both helicopters completed hover, circuit, flips and crash at every tier. All 40 headless 12-second runs exited zero without logged errors or warnings. Only the ten crash demos reported a crash. The simulation clock was fixed at 60 FPS, so these runs provide no GPU performance data.
- Both local x86-64 exports succeeded. The headless editor logged sandbox-denied IDE and TCP listeners plus related RichTextLabel image errors. These did not appear in game runs. The Linux executable started in an empty directory with fresh XDG folders and no project .NET runtime on PATH. Menu, 450 hover, 450 crash and a forced OpenGL Ultra circuit all exited zero. Windows was identified as PE32+ only.
- Reviewed existing UI and FBL screenshots and the concurrent grass comparison images. In the 1280×720 c1/ab_old, ab_new and ab_new2 captures, the grass region at rows 285–589 excluding columns 590–690 had 130, 0 and 0 isolated dark pixels respectively. This supports the incoming grass fix. No live display or GPU was available in this sandbox.

## Still open

- Check the final exports visually, especially grass, distant trees, rotor blur, crash shadow, zoom, UI at different sizes and High versus Ultra. Measure automatic tier selection and warm-up hitches on a GPU with `tests/perf.sh "2 4" circuit`. Check weak hardware and listen to the sound.
- Test a physical radio, actual hotplug and overrun recovery, identical radios without serial numbers, the native import picker, Windows startup and graphics fallback. The supplied Godot template archive contains no standalone ANGLE DLLs. The review's proposed DLL extraction does not apply to that archive.
- Source `tools/env.sh` in each shell. Use fresh XDG data, config and cache directories under /tmp. Lock each build and run with `flock /tmp/helisim.lock`, one Godot process at a time under 60 seconds. The new headless script handles its own locks and XDG directories. For exports use `flock /tmp/helisim.lock ./build.sh`. Logs from this pass are in `/tmp/hswork` and `/tmp/helisim-tests.PyPHphq2`.

---


<details>
<summary>Historical handover and earlier reports, retained for reference</summary>

# Handover (2026-12-23, about 12:12)

RC helicopter flight sim, Godot 4.8 C#, Linux and Windows. T-Rex 450 and 700, RadioMaster radios over USB.
Musts from the user: runs well on weak hardware AND very high fidelity on good machines; EdgeTX-style radio setup;
flight controller setup with the settings of the major brands. Leave Co-Authored-By lines off commits. Do not commit or push unless asked.

## Layout
- src/Physics flight model (1 kHz, no Godot types). src/Fbl flight controller engine, brands, setup. src/Edge simulated EdgeTX radio.
- src/Game game loop, input, camera, sound, quality. src/Field scenery. src/UI menus, HUD, setup screens. docs/CONTRACT.md has the interfaces.
- `source tools/env.sh` sets $GODOT, $BLENDER, dotnet (all portable, in tools/). Take `flock /tmp/helisim.lock` around every dotnet build and Godot run.

## Commands
- tests/run.sh                 headless flight tests, both helis (about 5-20 s)
- tests/SetupTests             flight controller setup and radio mixer tests (dotnet run)
- tests/fly.sh NAME -- --demo=hover|circuit|flips|crash --tier=0..4 --view=pilot|chase|close [--edge] [--heli=trex450] --time=5
- UI test: $GODOT --path . --rendering-method gl_compatibility --audio-driver Dummy --resolution 1280x720 res://src/UI/ui_test.tscn -- out=DIR
- ./build.sh                   exports build/linux and build/windows

## Done
Flight model reviewed and fixed; controller engine; helicopter models; sound; Linux evdev radio reader; menus, HUD, calibration wizard;
Game wiring for flight controller and simulated radio (Game.cs ThroughEdge, SetBank); both screens in the menu; both exports worked earlier today.

## Open, in order
1. Everything builds and all test suites pass (UI test was just extended with rescue and the two new screens).
2. Black 1-2 pixel specks on the mown grass at Medium and High.
3. Findings from the Codex review, once checked.
4. Demos at every tier: errors, crash and flips behaviour, High versus Ultra.
5. README.md for the user: start, radio setup, keys, builds, known limits, licences.
6. Re-export both builds, start the Linux one from an empty folder with a throwaway XDG_DATA_HOME.

## Not testable here
A real radio, the Windows build, a truly weak PC, how it sounds.

## Reports from the agents that just stopped
- Build: src/UI/UiTest.cs:65 has a duplicate local `open` (rename it). FblScreen.cs:91 once failed on an ambiguous `Basis`; check. After that rerun the UI test (its 7 failures at 12:09 came from a stale build).
- src/Edge: 389 checks passed. Add tests for two fixed bugs: a logical switch used as a source compares in percent; the end of unevenly dividing curves. List the unsupported EdgeTX features in docs.
- src/Edge LICENCE: it closely follows EdgeTX's GPL code. State this in README and assets/licenses: treat the sim as GPL-bound before any distribution.
- src/Fbl brands: 5 range checks were fixed but not rerun: run tests/SetupTests. FblTest.cs scene: 6 checks failed only in a tiled 461x508 window; rerun at a fixed 1280x720 and view the screenshots. Set explicit up/down focus neighbours in FblScreen.Tabs(). A reversed collective direction gives no lift because the engine clamps it at 0; it should push down instead. Write docs/research/fbl.md from the `Basis` marks and brand file comments. Defaults: Rotorflight mostly from source; Spirit, VBar, BeastX partly the sim's own; Brain mostly; Align second-hand.
- src/UI/Edge*: scripted test passes at 1280x720. Untested: import file dialog, the screen inside the real game. Check that Game.ThroughEdge does not overwrite on-screen stick clicks when no radio is connected, and that "own mixes" is the default with a real radio.
- Field and performance agents were still stopping; look for their latest changes in src/Field, src/Game/AutoQuality.cs, QualityLogic.cs, tests/perf.sh.
- Field: finished, all tiers, both renderers. GPU at 1080p pilot view: Potato about 1 ms, Medium 4.4, High 8.3, Ultra 19 (over the 16.7 ms budget at 60 fps). Last edit (Ultra/High blade count) is uncompiled.
- Black specks, not fixed. Counts: Medium 13, High 17, Ultra 0, Potato 1. Cause unproven; suspects are SSAO or MSAA on sliver grass blades. At High disable SSAO, then MSAA, then grass, counting with /tmp/claude-1000/s/293985568431/scratchpad/field/specks.sh PNG. If it is the grass, discard collapsed tufts (`k` near 0) in assets/field/shaders/grass.gdshader.
- Transmitter screen in the real game, confirmed by reading Game.cs, three fixes needed: (a) ThroughEdge overwrites the sticks every frame, so drawn sticks cannot be dragged: only take real sticks when they move or a radio is connected; (b) EdgeChanged sets edgeFresh, so SF, SB, SH snap back after every model edit: do not set it there; (c) Edge.Step only runs while Edge.Enabled, so the screen freezes with "own mixes": also step it (without using its output) while the transmitter screen is open. Throttle hold safety must stay intact.
- Performance agent, finished. RX 580 hover at 720p, frame/GPU ms: Potato 1.0/0.4, Low 1.5/1.1, Medium 3.0/2.7, High 6.0/5.6, Ultra 15.2/14.5. At 1080p High 10.3, Ultra 21.4. Tier search, dynamic resolution, no-Vulkan fallback with a single relaunch, light helicopter for Potato/Low are in.
  Still to do: build, run tests/QualityTests, then `tests/perf.sh "2 4" circuit` and expect no hitches after 0.3 s (new shader warm-up is untested; before it, circuits hitched 43-75 ms). Check automatic tier search on the real GPU. Ultra looks hazier than High and draws 7.6M primitives: reduce volumetric fog and grass or tree geometry so Ultra clearly beats High. All Claude agents have now stopped.
- DeepSeek is drafting two documents, so skip writing them: docs/research/fbl.md and docs/research/edgetx-unsupported.md. Claude will check and add them after 12:33. Claude then also does the on-screen and GPU checks.
- 12:23, Claude is back and OWNS these until noted otherwise: src/Field/*, assets/field/*, HeliView.cs visuals, Hud.cs, and all on-screen checks (open item 2 and the visual half of item 4). Astra: please leave those files alone; everything else is yours. Confirmed on the GPU: crash, flips and circuit demos clean at the tiers tried, warm-up fix works (no hitches after 0.1 s on Medium and High).
- 12:28 Claude: copied into the project: speck fix (grass.gdshader), dashes above far trees (impostor.gdshaderinc), Ultra sharper and cheaper (MSAA 8 instead of TAA, thinner haze), rotor blur visible, pilot camera zooms closer, small blob shadow after a crash. Exports must be redone after this; Claude does the final export.

</details>
