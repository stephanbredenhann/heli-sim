FlightController.cs  engine: Controls + FcSensors + FblTune -> FcOutputs, stepped at 1 kHz by Physics/Heli.cs. No Godot types.
FblTune.cs           neutral settings (shared contract)
FblBrands.cs         types for brand definitions (page, setting, set-up step), the list of brands, and helpers to write them (Kit)
Brand*.cs            one brand each: pages of settings in its own names, ranges and defaults, mapped to FblTune, plus its first set-up
FblSetup.cs          stored values (brand, 3 banks, per helicopter), load/save, Compile(bank) -> FblTune; FblBench shows directions on the bench
Every range and default is marked Maker, Reported or Sim: see Basis and docs/research/fbl.md. Tests: tests/SetupTests.
