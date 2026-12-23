# Heli Sim

Practise flying six T-Rex helicopters from the edge of a model flying field, or put on the goggles and race one of two FPV drones through a park with an unfinished building. The helicopter starts tail-in, facing away from you. Try the 700 first. It responds more slowly than the small ones.

| Helicopter | Rotor | Weight | Battery | Character |
| --- | --- | --- | --- | --- |
| T-Rex 250 | 0.46 m | 0.34 kg | 3S | Nervous, pushed about by wind, little energy for an autorotation |
| T-Rex 450 | 0.71 m | 0.82 kg | 3S | Small and quick |
| T-Rex 500 | 1.05 m | 2.0 kg | 6S | Quick, but steadier in wind |
| T-Rex 600 | 1.35 m | 3.9 kg | 12S | Strong climb, crisp tail |
| T-Rex 700 | 1.58 m | 4.9 kg | 12S | Large, smooth and stable |
| T-Rex 800 | 1.74 m | 5.3 kg | 12S | Slowest and smoothest |

| Racing drone | Props | Weight | Battery | Character |
| --- | --- | --- | --- | --- |
| Racer 250 | 5 or 6 inch | 0.56 kg | 4S, also 3S or 6S | Carries speed, shrugs off wind |
| Racer 180 | 4 inch | 0.36 kg | 4S, also 3S or 6S | Smaller, fits through more |

Sizes, gearing, motors and blades follow published figures where they could be found. Values that are not published, such as inertia, drag and some tail and boom details, are estimates scaled between the models. The paint schemes are original.

## Install

Download the file for your computer from the [releases page](https://github.com/stephanbredenhann/heli-sim/releases).

| Computer | File | How |
| --- | --- | --- |
| Windows 10 or 11 | `HeliSim-0.1.0-Windows-Setup.exe` | Double-click and follow the wizard. No administrator password needed. The file is not signed, so Windows may say it protected your PC: choose **More info**, then **Run anyway**. |
| Debian, Ubuntu, Mint, Pop!_OS | `heli-sim_0.1.0_amd64.deb` | `sudo apt install ./heli-sim_0.1.0_amd64.deb` |
| Arch, Omarchy, Manjaro, EndeavourOS | `heli-sim-0.1.0-1-x86_64.pkg.tar.zst` | `sudo pacman -U heli-sim-0.1.0-1-x86_64.pkg.tar.zst` |
| Fedora, openSUSE and any other 64-bit Linux | `heli-sim-0.1.0-linux-x86_64.tar.gz` | Unpack it and run `./install.sh`. No password needed. |

Then start **Heli Sim** from the menu, or type `heli-sim` in a Linux terminal.

To remove it: **Settings → Apps** on Windows, `sudo apt remove heli-sim`, `sudo pacman -R heli-sim`, or `./install.sh --uninstall`. Your settings stay unless you tick them in the Windows uninstaller.

The files are made with `./build.sh` and then `installer/build_installers.sh`, which puts them in `dist/`. Without installing, `build/linux/HeliSim.x86_64` and `build/windows/HeliSim.exe` also run on their own.

## First flight with the keyboard

1. Choose **Aircraft** and pick the 700. Under **Flying settings**, leave self-level on and turn wind down to calm. Self-level helps keep the rotor level. You still control height and drift.
2. Choose **Fly**. **Throttle hold** cuts motor power. Leave it on while you check the sticks. W raises collective pitch and S lowers it. The keyboard starts below centre and keeps the position you set.
3. Press **H** once to release hold. Wait until the rotor speed is close to the target. Raise collective gently past centre. Use small taps of the arrows to stop drift.
4. Lower collective gently to land. Engage hold once down. **R** resets the helicopter on the pad with hold on and a fresh battery. **Esc** pauses and opens the menu.

The blades can keep spinning with hold on. Collective still changes blade pitch. In idle-up, low collective can push the helicopter down hard.

## Connect a RadioMaster or other EdgeTX transmitter

Physical radios are untested in this build. Use a separate simulator model, with the real aircraft powered off. Leave the transmitter's RF modules off for simulator use.

1. Set up four separate, full-travel stick channels for collective, rudder, elevator and aileron. Use a straight collective curve. Leave swash mixing off. Put hold on its own two-position switch channel, independent of collective. Use a three-position channel for flight mode if available.
2. Plug in a USB data cable while in the menu. Choose **USB Joystick (HID)** on the transmitter. On **Radio**, check the device name and choose **Set up this radio**. Use **Set up again** after changing the USB layout or channel order. Older name-only calibrations need to be redone.
3. Move both sticks through the corners, then centre all four axes, including collective. Follow each direction prompt, wait for confirmation and centre that stick. Sweep the full range again when asked. **Stick mode** changes the diagrams.
4. At the hold prompt, set hold **off** while the sim is paused and press **Next**. Then switch hold **on** and leave it there. Assign flight mode, self-level, rescue and reset, or **Skip** a switch to use its key. Check the stick directions and the motor-cut message before **Finish**.
5. Start with hold on. Choose **Fly**, then release hold deliberately. After a reset, helicopter change, calibration or reconnect, the sim needs to see hold on again before release. If prompted, move both sticks and the switch so their positions register. With no hold binding, use H.

A disconnect pauses flight. Check the selected device before resuming. Connect one controller at a time, especially if two radios have the same name and no serial number. Return to the menu to connect a radio when flying by keyboard.

### Why Linux reads the radio directly

An EdgeTX radio can identify itself as a gamepad. The normal gamepad mapping can hide channels 7 and 8, squeeze channels 3 and 6 into trigger ranges and report zero until an axis moves. For recognised radios the sim first tries Linux's direct input interface, evdev. With the classic USB layout, channels 1–8 are axes and 9–32 are buttons.

If sticks or switches are missing, check the cable, USB mode and transmitter channel monitor. If Linux denies access, ask the machine's administrator to check the desktop session's **udev** permissions for the radio's specific `/dev/input/event*` device. Avoid granting access to all input devices. The gamepad fallback may expose fewer channels. Use keyboard shortcuts for missing switches.

## Controls

| Key | Action |
| --- | --- |
| W / S | Raise / lower collective |
| Left / Right | Roll left / right |
| Up / Down | Pitch nose down / up |
| A / D | Turn nose left / right |
| H | Toggle throttle hold |
| 1 / 2 / 3 | Normal / idle-up 1 / idle-up 2 |
| L | Toggle self-level |
| Space | Hold for rescue. The response depends on the controller setup. Turns a drone over when it lies on its back. |
| R | Reset on the pad |
| C | Next camera |
| F | Make something fail, if set up under **Failures** |
| V | Drone video interference on or off |
| F3 / F11 | Performance numbers / full screen |
| Esc | Pause, go back one menu level, or resume from the main list |

A bound switch takes priority over H, L or the mode keys. For an ordinary gamepad the intended layout is left stick for collective and rudder, right stick for cyclic, A for hold, B for reset, X for self-level and Y to cycle modes. In menus use arrows, Enter and Esc.

## FPV racing drones

Choose **Aircraft → Racer 250** or **Racer 180**. **Fly** shows a map of the course: twelve gates, two of them inside the building, a short tunnel and a gap between containers. **Watch the autopilot fly a lap** shows the way round in about 30 seconds.

1. Press **H** to arm. On a radio, the throttle hold switch arms.
2. The drone starts in position 1, ANGLE + ALTHOLD: it levels itself and keeps its height. W climbs, S sinks, A and D turn, the arrows fly.
3. Key 2 is ANGLE, where you work the throttle yourself. Key 3 is ACRO, which holds whatever angle you leave it at. HORIZON can be put on any position. The throttle has to be down to arm in these.
4. Fly through the checkered gate to start the clock. The next gate glows, and the display shows its number, direction and distance. Best laps are kept for each drone.
5. **Space** calls GPS RESCUE, which climbs, flies home and lands.

The picture comes over a simulated 5.8 GHz analog link. Distance, transmitter power, both antennas and whatever stands in between decide how much snow, tearing, ghosting and colour loss you get. Fly behind the building to see it. **V** turns the interference off.

**Flight controller** opens a set-up screen laid out like Betaflight: PIDs with three profiles, rates in three styles with three profiles, filters, flight modes, motors, receiver, failsafe and the on-screen display. A graph shows what your settings do to a full-stick roll. Changes work at once. A drone takes your sticks as they are, so the simulated EdgeTX model is skipped.

## Workshop

**Workshop** changes the parts on the aircraft you are flying, and each aircraft keeps its own set.

- Helicopters: battery size, age and position, motor, main blades, head dampers, servos, paint and night lights. The page flies a short hover in the background and reports weight, hover time and climb.
- Drones: motors, propellers, battery, camera tilt and lens, 4:3 or 16:9, video power, antennas, goggles, filter capacitor and colour.

**Flying settings → Endless battery** is on at first. Turn it off to feel the difference between packs. A beep warns below 20 %.

## Failures

**Failures** lets you practise emergencies: never, when you press **F**, or by surprise. A helicopter can lose its motor, tail drive, tail servo, one swash servo, the radio signal for a moment, or part of its battery. A drone can lose its signal or a propeller. Land a broken helicopter upright and the sim shows how hard you touched down. The logbook on **Fly** counts flights, hours, crashes and saves.

## Time of day

**Flying settings → Time of day** offers midday, afternoon, golden hour, sunset, overcast and night. At night the helicopter carries lit blades, red lights on the left skid, green on the right and white at the tail, so you can still see which way it points. Low sun is pretty but can shine in your eyes, as at a real field.

## Transmitter model

Choose **Transmitter model → Open the transmitter**. Pick one place to do the mixing.

- **Use my radio's own mixes** is the initial choice. The sim uses the calibrated stick and switch positions directly. You can preview a simulated model without flying it.
- **Mix inside the sim** sends the sticks through an EdgeTX-style model. Use plain channels on the physical radio so curves and expo are applied only once. In the Flybarless template SF controls hold, SB selects flight mode and SH requests rescue. The pilot's hold still cuts motor power.

Under **Models**, try Beginner or Flybarless, or use **Import** with a copy of a model such as `MODELS/model01.yml`. Read the import report. Check **Model setup → Receiver channels** and **Channel monitor** before flying. The default order is aileron, elevator, throttle, rudder, gain, collective, bank and rescue. Tail gain is set in the flight controller.

Use **Heli setup** to edit throttle and pitch curves. A shared curve affects more than one mode. The other pages cover inputs, mixes, outputs, trims, flight modes, global variables, logical switches and special functions. Follow the shortcuts at the bottom of each page. With no radio connected, try dragging a stick and clicking switches in the preview.

## Flight controller

Open **Flight controller** and choose a layout under **Brand**. The choices are Rotorflight 2, Spirit, VBar NEO, BeastX Microbeast Plus, Brain 2 / iKON 2 and Align 3GX. Settings are kept separately for each helicopter and brand.

Select a page, then press Enter or Right. Use Left and Right to edit, Shift for larger steps and Delete for the starting value. Keys 1–3 select the bank to edit. In flight the bank follows normal, idle-up 1 or idle-up 2, or the simulated receiver's bank channel. Some settings apply to all banks. Check **Changes** or **Copy or reset** to undo experiments.

**First set-up** is an optional exercise. It deliberately starts with some directions wrong. Check them on the simulated bench. Esc cancels before the last step. Saving a reversed control or gyro can cause an immediate crash.

## Graphics and sound

Start with **Automatic** in **Graphics and sound**. Give it time to measure in the menu. If control feels delayed, try a lower level. Confirm the change with **Use** or **Restart**. Changing renderer can restart the sim.

| Level | What changes |
| --- | --- |
| Potato | OpenGL, simpler helicopter, no 3D grass or directional shadows |
| Low | Simpler helicopter, nearby grass and short shadows |
| Medium | More detailed helicopter, longer shadows, smoother edges and soft tree outlines |
| High | Denser scenery, longer view distances and more detailed lighting |
| Ultra | Longest view distances, extra lighting, 8× edge smoothing and volumetric fog |

The sim can lower drawing resolution in flight to help meet the frame-rate target. F3 shows the current level and scale. Some lighting effects are unavailable in OpenGL. The same menu sets volume, vertical sync and full screen.

## Limits and licences

- This is a practice simulator. The physics and brand settings are approximations. Some controls are labelled **no effect**. The drones, their controller and the video link are modelled on typical published figures, not measured on real aircraft. See [controller sources and limits](docs/research/fbl.md).
- Import supports part of EdgeTX. Radio links, Lua, widgets and other hardware features are outside the simulation. The native file picker and real radio operation remain untested. See [transmitter limits](docs/research/edge.md).
- Ultra can be demanding: about 50 frames per second at 1920×1080 on a Radeon RX 580, where High holds 60. Performance on a truly weak PC and the Windows graphics fallback have not been checked.
- The [field asset list](assets/licenses/field.md) records CC0 sources. Barlow Condensed uses the [SIL Open Font License](assets/licenses/BarlowCondensed-OFL.txt). Helicopter and drone models and synthesised sounds were built for this project. The Betaflight-style screen follows its layout and terms; the code is written from scratch and is not made or approved by that project.
- The simulated radio closely follows EdgeTX's GPLv2 code. **Treat the combined simulator as GPLv2-bound before distribution.** See the [EdgeTX notice](assets/licenses/EdgeTX.md) and [licence text](assets/licenses/GPL-2.0-only.txt). These builds have not been cleared for distribution.
