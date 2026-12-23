# FBL Brand Reference

This lists what the sim's screens contain. It is not setup advice for a real helicopter: always use the maker's own manual for that.

## Sources read while building the layouts

- Rotorflight 2: https://github.com/rotorflight/rotorflight-firmware (`src/main/pg/pid.h`, `src/main/pg/governor.h`) and https://github.com/rotorflight/rotorflight-lua-scripts/wiki
- Spirit: https://manual.spirit-system.com/ (among others the Governor page)
- VBar: https://www.vstabi.info/en/node/1676 and the VBar setup manual
- BeastX and Brain / iKON: the makers' manuals (Brain: the Spektrum, Jeti and analog versions)
- Align: https://www.align.com.tw/index.php/manuals-en/flybarless/ , Align's FAQ and https://www.france-helico.com/topic/23340-align-gpro/ (a forum, second-hand)

## Legend

- **Basis**: `M` = Maker (read in the maker's manual, wiki or source code), `R` = Reported (second-hand, not checked against the maker), `S` = Sim (unknown, chosen for this sim). Range basis is listed first, default basis second.
- **Effect**: *no effect in sim* = the setting has no action in the sim; *approximate* = partial approximation. The sim's starting value is noted when it differs from the default.
- A dash `—` means the source leaves the unit empty.

---

## Rotorflight 2 (`rotorflight`)

**Follows:** Rotorflight 2 radio pages, with directions from the Configurator's Mixer tab. Names, ranges and defaults come from the firmware source and the radio's Lua pages.

### Rates

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| rate_roll | Roll Max Rate | °/s | 0–1000 (step 5) | 250 | M | M | |
| rate_pitch | Pitch Max Rate | °/s | 0–1000 (step 5) | 250 | M | M | |
| rate_yaw | Yaw Max Rate | °/s | 0–1000 (step 5) | 400 | M | M | |
| rate_coll | Coll Max | ° | 0–25 (step 0.5) | 12.5 | M | M | |
| expo_roll | Roll Expo | % | 0–100 | 40 | M | M | |
| expo_pitch | Pitch Expo | % | 0–100 | 40 | M | M | |
| expo_yaw | Yaw Expo | % | 0–100 | 50 | M | M | |
| expo_coll | Coll Expo | % | 0–100 | 0 | M | M | |
| shape_roll | Roll Shape | — | 0–100 | 12 | M | M | no effect in sim |
| shape_pitch | Pitch Shape | — | 0–100 | 12 | M | M | no effect in sim |
| shape_yaw | Yaw Shape | — | 0–100 | 12 | M | M | no effect in sim |
| resp_roll | Roll Response Time | ms | 0–250 (step 5) | 0 | M | M | |
| resp_pitch | Pitch Response Time | ms | 0–250 (step 5) | 0 | M | M | |
| resp_yaw | Yaw Response Time | ms | 0–250 (step 5) | 0 | M | M | |
| accel_roll | Roll Max Accel | °/s² | 0–50000 (step 250) | 0 | M | M | |
| accel_pitch | Pitch Max Accel | °/s² | 0–50000 (step 250) | 0 | M | M | |
| accel_yaw | Yaw Max Accel | °/s² | 0–50000 (step 250) | 0 | M | M | |

### PID Gains

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| p_roll | Roll P | — | 0–1000 | 50 | M | M | |
| p_pitch | Pitch P | — | 0–1000 | 50 | M | M | |
| p_yaw | Yaw P | — | 0–1000 | 80 | M | M | |
| i_roll | Roll I | — | 0–1000 | 100 | M | M | |
| i_pitch | Pitch I | — | 0–1000 | 100 | M | M | |
| i_yaw | Yaw I | — | 0–1000 | 120 | M | M | |
| d_roll | Roll D | — | 0–1000 | 0 | M | M | |
| d_pitch | Pitch D | — | 0–1000 | 40 | M | M | |
| d_yaw | Yaw D | — | 0–1000 | 10 | M | M | |
| f_roll | Roll FF | — | 0–1000 | 100 | M | M | |
| f_pitch | Pitch FF | — | 0–1000 | 100 | M | M | |
| f_yaw | Yaw FF | — | 0–1000 | 0 | M | M | |
| b_roll | Roll B | — | 0–1000 | 0 | M | M | |
| b_pitch | Pitch B | — | 0–1000 | 0 | M | M | |
| b_yaw | Yaw B | — | 0–1000 | 0 | M | M | |
| o_roll | Roll HSI Offset Gain | — | 0–1000 | 50 | M | M | approximate |
| o_pitch | Pitch HSI Offset Gain | — | 0–1000 | 50 | M | M | approximate |

### Profile - Various

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| coll_pitch_ff | Coll to pitch gain | — | 0–250 | 0 | M | M | |
| cross_gain | Cross-Coupling Gain | — | 0–250 | 50 | M | M | |
| cross_ratio | Cross-Coupling Ratio | % | 0–200 | 0 | M | M | no effect in sim |
| cross_cutoff | Cross-Coupling Cutoff | Hz | 1–250 | 25 | M | M | no effect in sim |
| stop_cw | CW stop gain | — | 25–250 | 120 | M | M | |
| stop_ccw | CCW stop gain | — | 25–250 | 80 | M | M | |
| yaw_cyclic_ff | Cyclic FF gain | — | 0–250 | 10 | M | M | |
| yaw_coll_ff | Coll FF gain | — | 0–250 | 60 | M | M | |
| yaw_precomp_cut | Precomp cutoff | Hz | 0–250 | 5 | M | M | no effect in sim |
| yaw_inertia | Inertia gain | — | 0–250 | 0 | M | M | no effect in sim |
| decay_cyclic | Error decay time | s | 0–25 (step 0.1) | 25 | M | M | |
| piro_comp | Piro compensation | — | Off, On | On | S | S | |
| angle_strength | Angle: Leveling gain | — | 0–200 | 40 | M | M | |
| angle_limit | Angle: Maximum angle | ° | 10–90 | 55 | M | M | |
| horizon_strength | Horizon: Leveling gain | — | 0–200 | 40 | M | M | no effect in sim (sim has no Horizon mode) |
| trainer_gain | Acro Trainer: Leveling gain | — | 25–255 | 75 | M | M | no effect in sim (sim has no Acro Trainer mode) |
| trainer_limit | Acro Trainer: Maximum angle | ° | 10–80 | 20 | M | M | no effect in sim |
| bw_roll | Roll Bandwidth | Hz | 0–250 | 50 | M | M | no effect in sim |
| bw_pitch | Pitch Bandwidth | Hz | 0–250 | 50 | M | M | no effect in sim |
| bw_yaw | Yaw Bandwidth | Hz | 0–250 | 100 | M | M | no effect in sim |

### Profile - Rescue

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| resc_on | Enable rescue | — | Off, On | Off | M | M | approximate; sim starts On |
| resc_pull | Pull-up collective | % | 0–100 | 65 | M | M | |
| resc_pull_t | Pull-up time | s | 0–25 (step 0.1) | 0.3 | M | M | no effect in sim |
| resc_flip | Flip to upright | — | Off, On | On | M | M | |
| resc_flip_t | Flip fail time | s | 0–25 (step 0.1) | 2 | M | M | no effect in sim |
| resc_flip_gain | Flip gain | — | 5–250 | 200 | M | M | no effect in sim |
| resc_climb | Climb collective | % | 0–100 | 45 | M | M | no effect in sim |
| resc_climb_t | Climb time | s | 0–25 (step 0.1) | 1 | M | M | no effect in sim |
| resc_hover | Hover collective | % | 0–100 | 35 | M | M | no effect in sim |
| resc_exit_t | Exit time | s | 0–25 (step 0.1) | 0.5 | M | M | no effect in sim |
| resc_level | Leveling gain | — | 5–250 | 100 | M | M | no effect in sim |
| resc_rate | Max leveling rate | °/s | 1–1000 (step 5) | 300 | M | M | |
| resc_accel | Max leveling accel | °/s² | 1–10000 (step 50) | 3000 | M | M | no effect in sim |

### Profile - Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| gov_rpm | Full headspeed | rpm | 0–50000 (step 10) | 1000 | M | M | sim starts at the helicopter's own speed (Start = c.HeadSpeeds[b]) |
| gov_max | Max throttle | % | 10–100 | 100 | M | M | no effect in sim |
| gov_min | Min throttle | % | 0–100 | 10 | M | M | no effect in sim |
| gov_gain | PID master gain | — | 0–250 | 40 | M | M | applied in Finish (effect full) |
| gov_p | P-gain | — | 0–250 | 40 | M | M | applied in Finish (effect full) |
| gov_i | I-gain | — | 0–250 | 50 | M | M | applied in Finish (effect full) |
| gov_d | D-gain | — | 0–250 | 0 | M | M | no effect in sim |
| gov_f | FF-gain | — | 0–250 | 10 | M | M | applied in Finish (effect full) |
| gov_yaw | Yaw precomp | — | 0–250 | 10 | M | M | no effect in sim |
| gov_cyc | Cyclic precomp | — | 0–250 | 10 | M | M | applied in Finish (effect full) |
| gov_col | Collective precomp | — | 0–250 | 50 | M | M | applied in Finish (effect full) |
| gov_tta | TTA gain | — | 0–250 | 0 | M | M | no effect in sim (sim helicopters have belt or shaft tail) |

### Servos

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| servo_center | Center | µs | 375–2250 | 1500 | S | S | no effect in sim |
| servo_rate | Rate | Hz | 25–1000 | 333 | S | S | no effect in sim |

### Mixer

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| swash_type | Swashplate Type | — | 120°, 135°, 140°, 90° L, 90° V | 120° | M | M | no effect in sim |
| rotor_dir | Main Rotor Direction | — | Clockwise, Counter-Clockwise | Clockwise | M | M | |
| ele_dir | Elevator Control Direction | — | Normal, Reversed | Normal | M | S | |
| ail_dir | Aileron Control Direction | — | Normal, Reversed | Normal | M | S | |
| col_dir | Collective Control Direction | — | Normal, Reversed | Normal | M | S | |
| yaw_dir | Yaw Control Direction | — | Normal, Reversed | Normal | M | S | |
| geo | Geo correction | % | -25–25 (step 0.2) | 0 | M | M | no effect in sim |
| cyc_limit | Cyclic blade pitch limit | ° | 0–20 (step 0.1) | 12.5 | S | M | |
| swash_ring | Swashring | % | 0–100 | 100 | M | M | |
| phase | Phase angle | ° | -180–180 (step 0.5) | 0 | M | M | |
| tilt_pos | Pos coll tilt corr | % | -100–100 | 0 | M | M | no effect in sim |
| tilt_neg | Neg coll tilt corr | % | -100–100 | 10 | M | M | no effect in sim |
| trim_roll | Roll trim | % | -100–100 (step 0.1) | 0 | M | M | |
| trim_pitch | Pitch trim | % | -100–100 (step 0.1) | 0 | M | M | |
| tail_idle | Motor idle thrott | % | 0–25 (step 0.1) | 0 | M | S | no effect in sim (sim helicopters have belt or shaft tail) |

### Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| gov_mode | Mode | — | None, Limit, Direct, Electric, Nitro | None | M | M | sim starts on Electric (index 3); firmware ships with None |
| gov_startup | Startup time | s | 0–60 (step 0.1) | 20 | M | M | no effect in sim |
| gov_spoolup | Spoolup time | s | 0–60 (step 0.1) | 10 | M | M | |
| gov_tracking | Tracking time | s | 0–60 (step 0.1) | 5 | M | M | no effect in sim |
| gov_recovery | Recovery time | s | 0–60 (step 0.1) | 3 | M | M | |
| gov_ar_to | Autorotation TO | s | 0–25 (step 0.1) | 1.5 | M | M | no effect in sim |
| gov_handover | Handover throttle | % | 10–100 | 25 | M | M | no effect in sim |

---

## Spirit (`spirit`)

**Follows:** tabs of Spirit Settings, the maker's set-up software. Names and tabs are from the maker's online manual, which gives recommended values more often than ranges.

### General

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| position | Position | — | As fitted, Turned round, Upside down, Upside down turned round | As fitted | S | S | |
| swash | Swashplate | — | CCPM 120°, CCPM 135°, CCPM 140°, CCPM 90°, Mechanical (H1) | CCPM 120° | R | S | no effect in sim |
| receiver | Receiver | — | S-BUS, PPM, SRXL / SUMD, Spektrum, PWM | S-BUS | R | S | no effect in sim (the sim's radio needs none) |
| style | Flight style | — | 0–10 | 4 | R | M | approximate |

### Servos

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| servo_pulse | Type: Neutral pulse | — | 1520 µs, 960 µs, 760 µs | 1520 µs | R | S | no effect in sim |
| servo_freq | Type: Frequency | — | 50 Hz, 200 Hz, 333 Hz, 560 Hz | 333 Hz | R | S | no effect in sim |
| sub_ail | Subtrim: Aileron | — | -127–127 | 0 | R | R | approximate |
| sub_ele | Subtrim: Elevator | — | -127–127 | 0 | R | R | approximate |
| rev_ele | Reverse: CH2 elevator | — | Normal, Reversed | Normal | M | S | approximate |
| rev_ail | Reverse: CH1 aileron | — | Normal, Reversed | Normal | M | S | approximate |
| rev_pit | Reverse: CH3 pitch | — | Normal, Reversed | Normal | M | S | approximate |
| rev_rud | Reverse: CH4 rudder | — | Normal, Reversed | Normal | M | S | |

### Limits

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| pitch_range | Collective pitch range | — | 32–255 | 200 | R | S | |
| ring | Cyclic Ring | — | 32–255 | 200 | R | S | |
| rud_l | Rudder: Left limit | — | 32–255 | 200 | R | S | |
| rud_r | Rudder: Right limit | — | 32–255 | 200 | R | S | |

### Sensor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| cyc_gain | Cyclic gain | % | 0–100 | 55 | S | M | |
| rud_common | Rudder Common Gain | x | 0.5–2 (step 0.05) | 1 | S | M | |
| rud_gain | Rudder Gain | % | -100–100 | 50 | M | M | |
| speed_cyc | Rotation speed: Cyclic | °/s | 50–1000 (step 10) | 250 | M | M | |
| speed_rud | Rotation speed: Rudder | °/s | 50–2000 (step 10) | 400 | M | S | |

### Stabi

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| stabi | Function | — | Disabled, Rescue (Normal), Rescue (Acro), Stabilisation (Normal) | Disabled | M | S | approximate; sim starts with Rescue (Normal) (index 1) |
| resc_pitch | Rescue collective pitch | % | 0–100 | 60 | M | S | |
| stick_prio | Sticks priority | — | 0–16 | 5 | R | S | no effect in sim |
| dir_rate | Direction control rate | — | 0–5 | 3 | R | S | approximate |
| acro_delay | Acro Delay | s | 0–5 (step 0.1) | 0 | S | S | no effect in sim |
| resc_time | Rescue Duration | s | 0.1–5 (step 0.1) | 2 | R | S | no effect in sim |
| hover_pitch | Hovering Collective Pitch | % | 0–100 | 40 | S | M | no effect in sim |

### Advanced

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| geometry | Geometry 6° | — | 64–250 | 125 | R | S | no effect in sim |
| coll_dir | Collective Direction | — | Normal, Reversed | Normal | M | S | |
| ele_filter | Elevator filter | — | 0–10 | 1 | R | M | |
| cyc_ff | Cyclic feed forward | — | 0–10 | 4 | S | R | |
| rud_delay | Rudder delay | — | 0–30 | 5 | R | M | |
| rud_ff | Rudder Feed Forward | — | 0–20 | 5 | S | M | |
| revomix | Rudder Revomix | — | 0–10 | 1 | M | M | |
| revomix_cyc | Cyclic Mix | — | 0–10 | 0 | S | M | |
| piro | Pirouette consistency | — | 130–250 | 160 | R | M | |

### Expert Settings

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| rotor_dir | Rotor Rotation Direction | — | Clockwise, Counter clockwise | Clockwise | M | S | |
| phase | Cyclic phase | ° | -90–90 | 0 | S | M | |
| antigrav | Anti-Gravity | — | 0–5 | 1 | S | M | no effect in sim |
| pitchup | Pitchup Compensation | — | 0–4 | 1 | R | M | |
| pump | Pitch Pump Booster | — | 0–4 | 0 | R | R | no effect in sim |
| swash_i | Swashplate Integral | — | 0–20 | 9 | R | M | |
| swash_damp | Swashplate Dampening | — | 0–20 | 0 | S | M | |
| stop_cw | Rudder Stop Gain CW | % | 0–250 | 120 | R | M | |
| stop_ccw | Rudder Stop Gain CCW | % | 0–250 | 80 | R | M | |
| tta_p | Torque Tail Assist P | — | 0–50 | 0 | M | S | no effect in sim (for motor-driven tails only) |
| filter | Motion Sensor Filter | — | Low Latency, Standard, Strong | Standard | M | R | no effect in sim |
| deadband | Stick deadband | — | 0–30 | 8 | R | M | approximate |

### Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| gov | Governor | — | Off, On | Off | M | R | sim starts with it on |
| max_head | Max. Head Speed | rpm | 500–6000 (step 10) | 2500 | S | S | sim starts at the helicopter-dependent MaxHead(c) |
| thr_min | Throttle Range - Min. | µs | 800–1500 | 1100 | S | M | no effect in sim |
| thr_max | Throttle Range - Max. | µs | 1500–2200 | 1900 | S | M | no effect in sim |
| divider | Sensing Divider | — | 1–10 | 5 | S | S | no effect in sim |
| spool | Spoolup rate | — | Slow, Medium, Fast | Slow | S | M | |
| gov_resp | Governor Response | — | 1–10 | 5 | S | S | |
| gov_hold | Holding Performance | — | 1–10 | 5 | S | S | |
| gov_limit | Holding Limit | % | 0–100 | 80 | S | M | no effect in sim |
| bailout | Autorotation Bailout rate | — | 1–10 | 6 | S | S | |

---

## VBar NEO (`vbar`)

**Follows:** VBar NEO as set up on VBar Control, with the Pro Parameter app. The maker publishes sensible values and some defaults, rarely hard limits.

### Main Rotor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| m_expo | Exponential | — | 0–100 | 20 | S | M | |
| m_style | Style | — | 0–150 | 85 | S | M | approximate |
| m_agility | Agility | — | 20–200 | 90 | S | M | |
| m_gain | Gain | — | 20–200 | 90 | S | M | sim starts at a size-dependent value (65 or 90) |
| autotrim | Autotrim | — | Off, On | Off | M | R | no effect in sim (sim helicopters need no trim) |

### Tail Rotor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| t_expo | Exponential | — | 0–100 | 50 | S | M | |
| t_rate | Rate | — | 20–200 | 110 | S | M | |
| t_gain | Gain | — | 20–200 | 90 | S | M | sim starts at a size-dependent value (60 or 90) |

### Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| g_rpm | Headspeed | rpm | 500–5000 (step 10) | 1900 | S | S | sim starts at c.HeadSpeeds[b] |
| g_gain | Governor Gain | — | 0–150 | 30 | S | M | |

### Rescue

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| r_mode | Mode | — | Off, Rescue, Rescue and hover | Rescue | S | S | approximate |
| r_coll | Collective after Rescue | — | 0–100 | 60 | S | S | |

### Pro: Mainrotor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| e_elev | Elev. Prec. | — | 0–100 | 0 | S | M | |
| e_paddle | Paddlesim. | — | 0–100 | 0 | S | M | approximate |
| e_size | Heli size | — | 20–100 | 50 | S | M | approximate; sim starts at a size-dependent value (40 or 50) |
| e_int | Integral | — | 0–150 | 70 | S | M | |
| e_pump | Pitch Pump | — | 0–100 | 0 | S | M | no effect in sim |
| e_ring | Cyclic Ring | — | 30–120 | 85 | S | M | |
| e_opt | Optimizer | — | Off, On | Off | M | S | no effect in sim |
| e_bal | Collective Balance | — | 0–50 | 35 | R | M | no effect in sim |

### Pro: Tailrotor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| x_acc | Acceleration | — | 10–100 | 55 | S | M | |
| x_p | P Gain | — | 0–200 | 80 | S | M | |
| x_i | I Gain | — | 0–200 | 90 | S | M | |
| x_ilim | I Limit | — | 0–120 | 0 | S | M | no effect in sim |
| x_idis | I Discharge | — | 0–100 | 0 | S | M | approximate |
| x_sa | Stop Gain A | — | 0–100 | 20 | S | M | |
| x_sb | Stop Gain B | — | 0–100 | 20 | S | M | |
| x_d | D Gain | — | 0–100 | 0 | S | M | |
| x_tc | Torque Compensation Collective | — | 0–150 | 25 | S | M | |
| x_ty | Torque Compensation Cyclic | — | 0–100 | 8 | S | M | |
| x_oa | Optimizer Side A | — | 0–100 | 30 | S | M | no effect in sim |
| x_ob | Optimizer Side B | — | 0–100 | 30 | S | M | no effect in sim |

### Pro: Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| v_mode | Governor Mode | — | External Governor, VStabi e-Governor | VStabi e-Governor | M | S | |
| v_col | Collective Add | — | 0–100 | 30 | S | S | |
| v_cyc | Cyclic Add | — | 0–100 | 10 | S | M | approximate |
| v_dyn | Collective Dynamic | — | 0–80 | 0 | M | S | no effect in sim |
| v_base | Basic Throttle | — | 0–100 | 50 | S | S | no effect in sim |
| v_int | Integral | — | 0–100 | 30 | S | S | |
| v_run | Runup Limit | — | 1–10 | 3 | S | M | |

### Setup

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| s_orient | Sensor orientation | — | As fitted, Turned round, Upside down, Upside down turned round | As fitted | S | S | |
| s_swash | Swashplate type | — | 120°, 135°, 140°, H4 90°, H1 | 120° | R | S | no effect in sim |
| s_rotor | Rotor direction | — | Clockwise, Counter clockwise | Clockwise | M | S | |
| s_coll | Collective Direction | — | Normal, Reversed | Normal | M | S | |
| s_s1 | Servo Directions: back | — | Normal, Reversed | Normal | M | S | approximate |
| s_s2 | Servo Directions: left | — | Normal, Reversed | Normal | M | S | approximate |
| s_s3 | Servo Directions: right | — | Normal, Reversed | Normal | M | S | approximate |
| s_cmax | Collective Endpoint + | — | 20–120 | 100 | S | S | |
| s_cmin | Collective Endpoint - | — | 20–120 | 100 | S | S | |
| s_cyc | Cyclic Setup | — | 40–150 | 95 | S | S | |
| s_tail | Tail servo direction | — | Normal, Reversed | Normal | M | S | |
| s_tl | Tail limit left | — | 40–120 | 100 | S | M | |
| s_tr | Tail limit right | — | 40–120 | 100 | S | M | |

---

## BeastX Microbeast Plus (`beastx`)

**Follows:** lettered menus of Microbeast Plus with ProEdition firmware 5. Most settings are five steps with no published numbers.

### Setup Menu

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| a | A  Device orientation | — | Flat, socket to the tail; Flat, socket forward; Upside down, socket to the tail; Upside down, socket forward | Flat, socket to the tail | M | S | |
| b | B  Swashplate servo frequency | — | 50 Hz, 65 Hz, 120 Hz, 165 Hz, 200 Hz | 200 Hz | R | S | no effect in sim |
| c | C  Rudder pulse width | — | 760 µs, 960 µs, 1520 µs | 1520 µs | M | R | no effect in sim |
| d | D  Rudder servo frequency | — | 50 Hz, 165 Hz, 270 Hz, 333 Hz, 560 Hz | 333 Hz | R | S | no effect in sim |
| e_l | E  Rudder limit left | % | 20–100 | 100 | S | S | |
| e_r | E  Rudder limit right | % | 20–100 | 100 | S | S | |
| f | F  Rudder control direction | — | Normal, Reversed | Normal | M | S | |
| g | G  Swashplate mixer | — | Mechanical, 90°, 120°, 140°, 135°/140° (1:1) | 120° | M | R | no effect in sim |
| g_rot | G  Virtual swash rotation | ° | -90–90 | 0 | R | R | |
| h1 | H  Servo reverse CH1 elevator | — | Normal, Reversed | Normal | M | S | approximate |
| h2 | H  Servo reverse CH2 aileron | — | Normal, Reversed | Normal | M | S | approximate |
| h3 | H  Servo reverse CH3 aileron | — | Normal, Reversed | Normal | M | S | approximate |
| i_ele | I  Elevator direction | — | Normal, Reversed | Normal | M | S | |
| i_ail | I  Aileron direction | — | Normal, Reversed | Normal | M | S | |
| j_ele | J  Swash trim elevator | — | -50–50 | 0 | S | M | approximate |
| j_ail | J  Swash trim aileron | — | -50–50 | 0 | S | M | approximate |
| k | K  Cyclic throw | ° | 3–9 (step 0.1) | 6 | S | M | |
| l_max | L  Collective pitch maximum | % | 20–100 | 100 | S | S | |
| l_min | L  Collective pitch minimum | % | 20–100 | 100 | S | S | |
| m | M  Servo limit | % | 20–100 | 100 | S | S | |
| n | N  Governor | — | Off, Electric, Nitro | Off | R | R | sim starts on Electric |

### Governor Menu

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| gb | B  Throttle low position | µs | 900–1500 | 1100 | S | S | no effect in sim |
| gc | C  Throttle high position | µs | 1500–2100 | 1900 | S | S | no effect in sim |
| gd1 | D  Rotor speed, normal | rpm | 800–5000 (step 10) | 1900 | M | S | sim starts at c.HeadSpeeds[0] |
| gd2 | D  Rotor speed, idle-up 1 | rpm | 800–5000 (step 10) | 1900 | M | S | sim starts at c.HeadSpeeds[1] |
| gd3 | D  Rotor speed, idle-up 2 | rpm | 800–5000 (step 10) | 1900 | M | S | sim starts at c.HeadSpeeds[2] |
| ge | E  Signal divider | — | 1–7 | 5 | M | S | no effect in sim |
| gf | F-H  Main gear ratio | — | 1–20 (step 0.05) | 10 | S | S | no effect in sim (sim starts at c.Gear) |

### Gains

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| dial1 | Dial 1  Cyclic gain | % | 50–150 | 100 | M | M | sim starts at CycGain(c) (75 or 100) |
| dial2 | Dial 2  Cyclic feed forward | % | 50–150 | 100 | R | R | |
| dial3 | Dial 3  Tail gyro response | % | 50–150 | 100 | S | S | |
| tail | Tail gyro gain | % | 0–100 | 50 | M | S | |
| tail_mode | Tail gyro mode | — | Normal-Rate, HeadingLock | HeadingLock | M | S | |

### Parameter Menu

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| pa_ele | A  Quick trim elevator | — | -20–20 | 0 | S | R | approximate |
| pa_ail | A  Quick trim aileron | — | -20–20 | 0 | S | R | approximate |
| pb | B  Control style | — | Normal, Sport, Pro, Extreme, Transmitter | Sport | M | M | |
| pc | C  Speed flight stability | — | Very low, Low, Medium, High, Very high | Medium | M | R | approximate |
| pd | D  Rudder rate consistency | — | Very low, Low, Medium, High, Very high | Medium | M | R | |
| pe | E  Stick deadzone | — | Very small, Small, Medium, Large, Very large | Small | M | R | approximate |
| pf | F  RevoMix | — | Off, Low normal direction, High normal direction, Low reverse direction, High reverse direction | Off | M | R | approximate |
| pg | G  Cyclic response | — | Normal, Slightly increased, Increased, High, Very high | Normal | M | R | approximate |
| ph | H  Pitch boost | — | Off, Low, Medium, High, Very high | Off | M | R | no effect in sim |
| pi | I  Throttle response | — | Soft, Normal, Slightly aggressive, Aggressive, Very aggressive | Normal | R | R | |
| pj | J  Slow rampup speed | rpm/s | 50–400 (step 10) | 100 | R | R | |
| pk | K  Fast rampup speed | rpm/s | 300–900 (step 10) | 500 | R | R | |

### AttitudeControl

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| att | L  Operation mode | — | Bailout rescue, Bailout rescue with pitch, 3D mode, 3D mode with pitch, Angular mode | Bailout rescue with pitch | M | S | |
| att_pitch | M  AttitudeControl pitch | % | 0–100 | 60 | S | S | |
| att_gain | AttitudeControl gain | % | 1–100 | 50 | M | M | |
| att_boost | Pitch boost | % | 0–100 | 0 | S | S | no effect in sim |
| att_angle | Maximum tilt angle | ° | 10–80 | 45 | S | R | |

---

## Brain 2 / iKON 2 (`brain`)

**Follows:** advanced sections of the Brain 2 / iKON 2 set-up software. Setup 1 to 3 are the banks. Names and ranges come from the maker's integration documents; the maker's defaults are not published there, so most defaults are the sim's own.

### Orientation

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| orient | Orientation | — | Top up, wires to the back; Top up, wires to the front; Bottom up, wires to the back; Bottom up, wires to the front | Top up, wires to the back | M | S | |

### CCPM

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| ring | Cyclic Ring | — | 50–100 | 90 | M | S | |
| pit_max | Pitch Out Max | — | 20–60 | 50 | M | S | |
| rev_pitch | Rev. Pitch | — | Normal, Reversed | Normal | M | S | |
| ail_max | Aileron Out Max | — | 25–65 | 45 | M | S | |
| ele_max | Elevator Out Max | — | 25–65 | 45 | M | S | |
| swash | Swashplate Type | — | H-1 90°, CCPM 120°, CCPM R120°, CCPM 135°, CCPM 140°, H-4X | CCPM 120° | M | S | no effect in sim |
| phase | Swashplate phasing | ° | -180–180 | 0 | M | R | |

### Servos

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| cyc_hz | Cyclic Hz | Hz | 50–1150 | 200 | R | S | no effect in sim |
| tail_hz | Tail Hz | Hz | 50–1150 | 333 | R | S | no effect in sim |
| rev1 | Servo 1 Reverse | — | Normal, Reversed | Normal | M | S | approximate |
| rev2 | Servo 2 Reverse | — | Normal, Reversed | Normal | M | S | approximate |
| rev3 | Servo 3 Reverse | — | Normal, Reversed | Normal | M | S | approximate |
| rev4 | Servo 4 Reverse (tail) | — | Normal, Reversed | Normal | M | S | |

### Throttle & Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| s1 | Speed 1 | rpm | 500–6500 (step 10) | 1700 | M | S | sim starts at c.HeadSpeeds[0] |
| s2 | Speed 2 | rpm | 500–6500 (step 10) | 1900 | M | S | sim starts at c.HeadSpeeds[1] |
| s3 | Speed 3 | rpm | 500–6500 (step 10) | 2100 | M | S | sim starts at c.HeadSpeeds[2] |
| gp | P Gain | — | 0–100 | 50 | M | R | |
| gi | I Gain | — | 0–100 | 40 | M | S | |
| gd | D Gain | — | 0–100 | 0 | M | S | no effect in sim |
| gpp | Pitch Precomp. | — | 0–100 | 25 | M | S | |
| gcp | Cyclic Precomp. | — | 0–100 | 10 | M | S | approximate |
| gtp | Tail Precomp. | — | 0–100 | 0 | M | S | no effect in sim |
| up | Ramp Up | — | 1–20 | 10 | M | S | no effect in sim |
| down | Ramp Down | — | 1–20 | 10 | M | S | no effect in sim |
| spool | Spoolup Ramp | — | 1–3 | 2 | M | R | |
| dead | Deadzone | — | 0–120 | 0 | M | R | no effect in sim |
| bail_to | Bailout Timeout | s | 0–60 | 30 | M | S | no effect in sim |
| bail | Bailout Ramp | — | 5–70 | 35 | M | S | |

### Input

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| cdb | Cyclic Stick Deadband | % | 0–10 (step 0.1) | 1 | M | S | |
| tdb | Tail Stick Deadband | % | 0–10 (step 0.1) | 3 | M | R | |
| xa | Aileron Exponential | % | -50–50 | 25 | M | S | |
| xe | Elevator Exponential | % | -50–50 | 25 | M | S | |
| xt | Tail Exponential | % | -50–50 | 20 | M | S | |
| xp | Pitch Exponential | % | -50–50 | 0 | M | R | |
| tdyn | Tail Dynamic | — | 0–100 | 50 | M | S | |
| pump | Pitch Pump | — | 0–100 | 0 | M | R | no effect in sim |

### Cyclic

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| ap | Aileron: Proportional Gain | — | 0–100 | 50 | M | S | |
| ai | Aileron: Integral Gain | — | 0–100 | 50 | M | S | |
| ad | Aileron: Derivate Gain | — | 0–100 | 0 | M | S | |
| af | Aileron: Feed Forward Gain | — | 0–100 | 50 | M | S | |
| ar | Aileron: Max Rotation Speed | °/s | 80–1000 (step 10) | 270 | M | S | sim starts at c.CyclicRate |
| ep | Elev.: Proportional Gain | — | 0–100 | 50 | M | S | |
| ei | Elev.: Integral Gain | — | 0–100 | 50 | M | S | |
| ed | Elev.: Derivate Gain | — | 0–100 | 10 | M | S | |
| ef | Elev.: Feed Forward Gain | — | 0–100 | 50 | M | S | |
| er | Elev.: Max Rotation Speed | °/s | 80–1000 (step 10) | 270 | M | S | sim starts at c.CyclicRate |
| agility | Agility | — | 0–100 | 30 | M | S | approximate |
| drag | Tail Drag Compensation | — | -30–30 | 0 | M | R | |

### Tail

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| tp | Tail: Proportional Gain | — | -100–100 | 50 | M | S | |
| ti | Tail: Integral Gain | — | 0–100 | 30 | M | R | |
| td | Tail: Derivate Gain | — | 0–100 | 25 | M | R | |
| tpp | Tail: Pitch Precomp. | — | -100–100 | 25 | M | S | |
| tcp | Tail: Cyclic Precomp. | — | -100–100 | 8 | M | S | |
| asym | Tail: Asymmetry | — | -90–90 | 0 | M | S | approximate |
| tr | Tail: Max Rotation Speed | °/s | 100–1000 (step 10) | 420 | M | S | sim starts at c.YawRate |

### Gov & Level

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| use_gov | Use Governor | — | Off, On | Off | M | R | sim starts with it on |
| use_resc | Use Rescue | — | Off, On | Off | M | R | approximate; sim starts with it on |
| angle | Max Angle | ° | 10–90 | 45 | R | R | |
| lgain | Auto Level Gain | — | 1–100 | 25 | R | R | |
| rpitch | Resc. Max Pitch | % | 0–100 | 60 | S | S | |
| rdur | Resc. Pitch Dur. | s | 0–10 (step 0.1) | 2 | S | S | no effect in sim |

### Cyclic Gains

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| blade | Blade Length | mm | 155–806 | 700 | M | S | no effect in sim; sim starts at 325 or 700 depending on c.R |
| gains | Cyclic Gains A+E | — | 5–100 | 50 | M | S | |

---

## Align 3GX (`align`)

**Follows:** the Align 3GX and its PC software, version 2.1. The real unit has no banks and no rescue. Names and defaults come from an owner's copy of the software's help, not from Align itself.

### Flight Mode 1

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| cond | Flight Condition Control | % | 0–100 | 40 | R | R | |
| elev_pre | Collective Pitch Elev. Precompensation | % | 0–100 | 50 | R | R | |
| ring | Cyclic Ring | % | 0–100 | 85 | R | R | |
| expo | Cyclic Pitch Exponential | — | 0–5 | 0 | R | R | sim starts at 2 |
| flybar | Simulated Flybar | — | 0–100 | 0 | R | R | approximate |

### Flight Mode 2

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| roll | Aileron Roll Rate | % | 0–100 | 50 | R | R | sim starts at 100 |
| flip | Elevator Flip Rate | % | 0–100 | 50 | R | R | sim starts at 100 |
| ail_lim | Aileron Travel Limit | % | 0–100 | 70 | R | R | approximate |
| ele_lim | Elevator Travel Limit | % | 0–100 | 70 | R | R | approximate |
| damp | Cyclic Pitch Dampening | — | 0–100 | 50 | R | R | |
| cdamp | Collective Pitch Dampening | — | 0–100 | 50 | R | R | no effect in sim |
| accel | Cyclic Pitch Acceleration | — | 0–100 | 0 | S | R | |
| caccel | Collective Pitch Acceleration | — | 0–100 | 0 | S | R | no effect in sim |
| level | Swashplate Level Speed | — | 0–100 | 50 | R | R | no effect in sim |

### Gyro dials

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| d_ail | AIL | % | 0–100 | 50 | R | R | |
| d_ele | ELE | % | 0–100 | 50 | R | R | |

### Rudder

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| r_gain | Rudder gyro gain | % | 0–100 | 70 | S | S | |
| r_rate | Rudder rate | °/s | 100–800 (step 10) | 400 | S | S | |
| r_lock | Rudder Locking Gain | — | 0–100 | 70 | S | R | |
| r_acc | Rudder Acceleration | — | 0–100 | 0 | R | R | |
| r_anti | Anti Torque Compensation | — | 0–100 | 20 | R | R | |
| r_delay | DELAY | % | 0–100 | 0 | R | S | |
| r_lim | LIMIT | % | 20–100 | 100 | S | S | |
| r_servo | 1520 / 760 | — | 1520 µs, 760 µs | 1520 µs | M | S | no effect in sim |
| r_type | DS / AS | — | Digital, Analog | Digital | R | S | no effect in sim |

### Governor

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| gov | Governor | — | Off, On | Off | R | R | sim starts with it on |
| g_resp | Governor Response | % | 0–100 | 50 | R | R | |
| g_start | Slow Start | s | 1–30 | 9 | R | S | |
| g_poles | Pole count | — | 1–12 | 5 | R | S | no effect in sim |

### Set-up

| Setting | Name | Unit | Range | Default | Range basis | Default basis | Effect / notes |
|---|---|---|---|---|---|---|---|
| mount | Installation direction | — | Normal, label up; Inverted, label down | Normal, label up | R | R | |
| s1 | Servo direction, back | — | Normal, Reversed | Normal | S | S | approximate |
| s2 | Servo direction, left | — | Normal, Reversed | Normal | S | S | approximate |
| s3 | Servo direction, right | — | Normal, Reversed | Normal | S | S | approximate |
| e_rev | E.REV | — | Normal, Reversed | Normal | M | S | |
| a_rev | A.REV | — | Normal, Reversed | Normal | M | S | |
| r_rev | NOR / REV | — | Normal, Reversed | Normal | M | S | |
