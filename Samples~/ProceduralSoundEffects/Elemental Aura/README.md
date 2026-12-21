# Elemental Aura

Shape a continuous sound, then trigger a short **Surge** or a larger **Burst**. Choose Fire, Ice, Water, Wind, Earth or Arcane.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `ElementalAura.unity` in the **Elemental Aura** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**Try it.** Choose **Arcane → Void Rift**. Press **M** to mute the continuous sound, **Space** for a surge and **B** for a burst. Switch to **Healing Aura** and press **B** again. Brightness changes the Arcane burst from an implosion to a bright nova.

## Controls & Presets

- **Preset Filter Bar**: Automatically filters the **30 presets** by each preset's `element` channel (`All`, `Fire`, `Ice`, `Water`, `Wind`, `Earth`, `Arcane`) without manual tagging.
- **Left / Right**: Browse the active preset filter. Click the selected preset again to restore its controls.
- **10 Live Sliders**: `Intensity`, `Turbulence`, `Detail density`, `Pitch scale`, `Brightness`, `Resonance / Tone`, `Orbit motion & width` (`motion`), `Sub-bass weight` (`subWeight`), `Surge / burst air shock` (`surgeAir`), and `Output gain`.
- **`Space`**: Trigger an elemental **Surge** (short whoosh, sweep, or scatter).
- **`D`, `B` or `Shift + Space`**: Trigger an elemental **Burst** (Fireball, Glacial Shatter, Wave Crash with white-water foam, Thunderclap, Earthquake, or brightness-adaptive Arcane Void Implosion vs Radiant Nova).
- **`M`**: Mute or unmute the continuous aura. Surge and Burst remain available.
- **`H`**: Toggle the on-screen interface while audio keeps playing.

## Use in Your Own Project

**One source in 2D.** Add `CsoundUnity` with `ElementalAura.csd` and the `ElementalAura` panel script. Once Csound is ready, call `ApplyPreset(preset)`, `TriggerSurge()` or `TriggerBurst()` on the panel. The `bedGainDb` channel changes the continuous sound (the *bed*) and its particles. Set it to −60 dB to mute just that layer. The scene supplies any reverb.

**Several emitters in 3D.** Use [ElementalAuraVoices](../README.md) with one `ElementalAura.csd` instance. `AuraBed.cs` defines a settings struct. Attach `ElementalAuraVoices` alongside `CsoundUnity`. The pool sets the standalone stereo **Intensity** to zero before the generator starts. Each spatial bed uses its own intensity and fades in over 120 ms. Bursts keep their full attack.

1. Wait for `voices.IsReady`. Use a unique integer ID per actor and call `voices.Bed(id, actorTransform, AuraBedSettings.FromPreset(preset))`. Check the return value before updating the sound.
2. Use `ChangeBed(id, settings)` to update it. Set `intensity` to zero to mute the aura and raise it again to resume. Call `StopBed(id)` when the actor disappears. The old voice keeps its timbre during the 40 ms fade even if a new actor takes its row immediately. `SetBedGainDb` trims all beds together.
3. Call `Burst(targetTransform, element, strength)` for a one-shot at the target. Beds and bursts share 16 emitters, with up to 8 continuous beds.

## How It Works (`ElementalAura.csd` + `Shared/UDOs/ElementalAura.udo`)

The models draw on Andy Farnell's *Designing Sound* (Practicals 11–18). The Element selector, `AuraBedSettings.element` and score events use the same IDs, from 0 (Fire) to 5 (Arcane).

| Index | Element | Physical / Procedural Synthesis Model | Surge (`i 20`) | Burst (`i 21`) |
| :---: | :--- | :--- | :--- | :--- |
| 0 | **Fire** | Convection flame lapping + warm low roar + combustion hiss + stochastic gas-pocket crackles | Ignition whoosh & ember flurry | Fireball detonation + billowing tail |
| 1 | **Ice** | Polar frost shimmer + 3 drifting frozen glass resonances + high-Q crystal motes + dispersive lake-ice creaks | Flash-freeze crystal sweep | Glacial shatter + icicle cascade |
| 2 | **Water** | Stereo liquid stream eddies + physical Minnaert rising-pitch bubbles | Wave splash & plunge bubbles | Tidal crash + deep bubble boil |
| 3 | **Wind** | Low pressure buffeting + broadband stereo gusts + Karman/Aeolian resonant whistles | Cyclonic gust & rising howl | Multi-tap rolling thunderclap (Farnell Practical 17) |
| 4 | **Earth** | Deep seismic sub-rumble + basalt friction + low-Q modal pebble & gravel grains | Seismic stomp & rock scatter | Earthquake shockwave & rockslide |
| 5 | **Arcane** | Velvety detuned suspended harmonic chord + airy astral shimmer + pentatonic chime motes | Harmonic bloom & chime swell | Void Implosion below 0.35 Brightness, Radiant Nova from 0.35 |

- **Score routing**: Send `i 20 0 1 <element> <strength> [dest]` for a Surge (featuring Doppler `AirDeparture` shockwaves from `Shared/UDOs/Elements/Air.udo`) or `i 21 0 1 <element> <strength> [dest] [pitch] [brightness]` for a Burst. `dest = 0` selects the dry stereo mix; `dest = 1..16` selects a mono output (`aura_1` through `aura_16`). For direct score events, a missing or non-positive strength selects the default (0.8 for Surge, 1 for Burst). Both accept up to 1.2. Skip the event for silence. The supplied presets contain a `room` value that this CSD ignores.
- **Shared UDOs**: The [element models](../Shared/UDOs/README.md) group each bed, particle voice, flight, Surge, and Burst by sound (the Ice and Wind presets use `Elements/Frost.udo` and `Elements/Air.udo` respectively). `Shared/UDOs/Bursts.udo` exposes the two dry one-shots; `ElementalAura.csd` schedules secondary particles in `instr 20` and `21` (`instr 30–36`) and handles routing; `Shared/UDOs/ElementalAura.udo` includes those voices, the mono flight dispatcher, and `ElemMasterReturn`.

MIT-licensed. See [LICENSE.md](LICENSE.md).
