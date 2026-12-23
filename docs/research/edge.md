# Simulated transmitter limits

The mixer follows EdgeTX 2.11 arithmetic and uses a 10 ms internal clock. The model reader handles a subset of the SD card YAML format. Import a copy and inspect the report, channel monitor, throttle cut and switch directions. Keep the original on the radio.

- The virtual transmitter has four sticks, two pots and switches SA through SH. The real controller supplies calibrated sticks, hold, mode and rescue. Extra physical switches do not automatically become virtual switches.
- The model supports up to 32 inputs, 64 input lines, 64 mixes, 32 output channels, 9 flight modes, 9 global variables, 64 logical switches, 64 special functions and 3 timers. Curves are limited to 32 with up to 17 points each and 512 stored curve values in total.
- Radio modules, RF links, receiver binding, failsafe positions, trainer settings, USB channel layouts, function-switch configuration and start-up checks are outside the simulation.
- Lua, widgets, custom screens, top bar layouts, variometer settings and signal alarms are skipped. Telemetry covers simulated rotor speed, pack voltage, current and capacity used. Unknown sources and unsupported comparisons can disable lines.
- Timer audio, voice, haptics and playback of radio sounds are not implemented. Some special functions are retained without execution. Servo pulse centre does not affect percentage outputs.
- The gain channel is available in the mixer but does not set the simulated flight controller's tail gain. A governor can regulate head speed independently of the throttle curve. The pilot's hold always takes priority over the simulated throttle channel.

See `src/Edge/EdgeYaml.cs` for import warnings and `src/Edge/EdgeRadio.cs` for channel conversion. See the [EdgeTX notice](../../assets/licenses/EdgeTX.md) before distributing a build.
