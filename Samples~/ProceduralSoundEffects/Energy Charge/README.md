# Energy Charge

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `EnergyCharge.unity` in the **Energy Charge** folder and enter Play Mode.

- Hold **Hold to charge**. The pitch rises and a resonant filter opens across the two coil oscillators. Near full charge, their jitter and waveform-shape modulation settle.
- Release the button to store the charge. The coil keeps sounding and the arcs become sparser.
- Press **Discharge** to fire. The discharge sweeps down from the last pitch of the first coil oscillator, shifted by **Discharge pitch offset**.
- Press **Cancel** to drain the charge gradually.

## Game view controls

**Charge time** sets how long it takes to go from empty to full. **Cancel time** sets how long it takes to drain from full to empty. Both are in seconds and stay set when you switch sound presets.

Move the macros while charge is stored to hear the coil change. **Blast** shapes the next discharge. Each slider moves a group of existing **Control Channels** in the Inspector. Loading a preset moves each slider to a marked starting position based on the first channel in its group. Return the slider to its marker to restore all of that group’s starting values. If you edit a grouped channel directly, the next slider adjustment starts from the edited values. Each target has its own bounds, so a macro's response depends on the preset it starts from.

| Macro | What it changes |
| --- | --- |
| **Weight** | Fundamental pitch and the first oscillator's level. Moving right makes the coil deeper and stronger. |
| **Sweep** | How far the pitch rises from empty to full charge. |
| **Heat** | Filter sweep, resonance and coil pulse width. |
| **Movement** | The amount and speed of irregular pitch jitter and the stored-charge ripple. |
| **Complexity** | Level and detune of the second oscillator. Each oscillator jitters independently. |
| **Electricity** | Mains hum level and the level, density and tone of the arcs. |
| **Blast** | Discharge level, length, pitch offset and snap. |

In **Control Channels**, set **Output level** for overall gain and **Mains frequency** to 50 or 60 Hz. The narrow mains pulse produces upper harmonics as well as the fundamental. Try **Spark tone** to move from longer, lower resonances to shorter, brighter ones. At a **Spark rate** of zero the coil stops emitting arcs. **Discharge snap** separately controls the arcs triggered by the discharge.

**Charge curve power** sets when the pitch rises. At **1** the rise in octaves is linear, **0.5** is a square-root curve, and **1.25** puts more of the rise near the end. Try **−2** for a fast initial leap or **4** for a late climb. The control extends values below 0.5 into small positive exponents so the curve still starts at zero and ends at full rise. **Sweep** sets how far the pitch rises.

Use the **Spark trigger** dropdown (`sparkTrigger` in the Unity Inspector) to compare **Random (dust)** with **Mains synced** at the same stored charge and Spark rate. Mains synced is the default. The dropdown changes the timing of the coil's arcs during playback.

The two `vco2` oscillators share the charge, jitter amount and jitter rate, with independent jitter trajectories. The CSD routes modulation per emitter, so one jitter-depth control independently scales both trajectories while charge also moves the resonant filter. Use **Coil waveform** to crossfade from triangle/ramp to pulse and **Coil saturation** to add more drive as charge builds. The mains pulse uses a 50 or 60 Hz clock, and arcs can fire on each half-cycle. Each arc excites a waveguide and two comb filters whose delays contract during the spark. Each voice has its own tuning and pan. The Game view waveform reads the rendered left channel through `GetAudioChannelReader`.

## Presets

In Play Mode, select a preset in the Game view. Compare the sounds at the same stored charge, then try **Discharge** with each one. The grid shows all presets for the active CSD.

| Preset | What to listen for |
| --- | --- |
| **Twin Coil** | The default triangle/ramp pair with a close detune and a 50 Hz hum. |
| **Slow Drift** | A lower, slower coil with sparse, darker arcs. |
| **Unstable Field** | Stronger jitter and denser arcs that settle as the tone locks at full charge. |
| **Hot Filament** | A pulse-heavy waveform, stronger resonance and brighter arcs. |

### Gameplay presets

| Preset | Gameplay use | Sound |
| --- | --- | --- |
| **Arc Welder** | Tool or repair beam | Dense random crackle, bright sparks and a short release. |
| **Capacitor Shot** | Charged ability or ranged shot | Late pitch climb with a short, bright discharge. |
| **Containment Leak** | Failing machinery or hazard | Wide pitch wander, irregular arcs and a restless tone at full charge. |
| **Docking Lock** | Door lock or device confirmation | Compact pitch climb and an upward-offset release with a short snap. |
| **Orbital Charge** | Portal or ability wind-up | Early climb, slow full-charge vibrato and a long downward release. |
| **Pulse Drive** | Motor under load or sustained thruster | A nearly steady pitch with fast beating between pulse oscillators, followed by a short power-down. |
| **Reactor Inertia** | Generator or engine shutdown | Low mains hum, a slow pitch rise and a long, deep power-down. |
| **Security Beacon** | Alarm or attention cue | High coil tone with a pronounced cyclic pitch wobble at full charge. |
| **Sensor Ready** | Scanner or interactable ready state | Clean upper register, sparse sparks and a soft chirp on release. |
| **Shield Reserve** | Shield or buff held active | Steady low bed with slow vibrato, gentle beating and few sparks. |
| **Static Bloom** | Electrical interference or arcing machinery | Dense random sparks over a faint coil, with a bright discharge. |
| **Surge Breaker** | Overload or circuit trip | Late resonant climb, dense mains-synced arcs and a forceful release. |

Try the full-charge vibrato in **Shield Reserve**, **Orbital Charge**, and **Security Beacon**. Hold the charge until full to compare their depth and rate.

To make a preset, adjust the sliders under **Control Channels** or move the Game view macros. Open **Presets → SAVE**, use **Browse…** to select the sample’s `Resources/Presets` folder, enter a name, and click **Save Preset as ScriptableObject**. Re-enter Play Mode to load the updated list. Presets store the channel values. The amount of energy stored during play comes from the game.

## Credits

Some of the synthesis techniques here are inspired by the electricity and alarm patches in Andy Farnell's *Designing Sound* (MIT Press), a good place to start if you want to build sounds like this yourself. The Csound code is our own.

The sample is MIT-licensed. See [LICENSE.md](LICENSE.md).
