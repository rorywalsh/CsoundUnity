# Energy Charge

Build up a sound, hold it and fire. The discharge starts from the pitch you reached during the charge.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `EnergyCharge.unity` in the **Energy Charge** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**Try it.** Select **Plasma Railgun**. Hold **Space** until the full-charge cue sounds. Release Space to keep the energy stored. Move **Heat** to hear the tone sharpen, then press **D** to fire.

## Controls & Presets

A **macro** changes several sound settings together. Click the selected preset again to restore its controls. **Charge time** sets how long it takes to fill the meter and **Cancel time** sets how long a full charge takes to drain.

- **Hold `Space` (or Hold to charge)**: Climb from 0% to 100%. Near 98.5%, jitter locks down and the optional **Lock Cue** fires (*Relay Clack*, *Crystal Ping*, or *Target Lock*). Release to hold the charge and tweak any of the **10 Macros** live.
- **`D` (or Discharge)**: Fire the selected preset’s discharge once the meter reaches 1%. The six styles are *Coil Plunge*, *Railgun Whip*, *Turbine Vent*, *Crystal Nova*, *Void Implosion*, *Laser Burst*.
- **`Backspace` / `Esc` (or Cancel)**: Drain smoothly.
- **Left / Right**: Browse presets in the active filter (**`All · Clean · Air/FM · Shimmer · Hum · Sparks`**).
- **`H`**: Hide or show the UI panel.

**Sample highlights from the 33 presets** (stored in `Resources/Presets/`):
- **Plasma Railgun** (*Railgun Whip* + FM plasma + Relay Clack)
- **Ion Turbine Spin-Up** (*Turbine Vent* + stereo turbine air + decelerating rotor)
- **Arcane Crystal Surge** (*Crystal Nova* + 5th harmonic + crystalline shimmer + Crystal Ping)
- **Void Singularity** (*Void Implosion* + 78 ms reverse suction → seismic sub-detonation)
- **Laser Target Lock** (*Laser Burst* triple surgical chirp + accelerating chopper + Target Lock beep)
- **Tesla Overload** (*Coil Plunge* + 60 Hz hum + dense arc storm)
- **Heavy Mech Reactor** (*Turbine Vent* low pressure dump + heavy sub-octave + Relay Clack)
- **Chrono Pulse Staff** (*Crystal Nova* alien shimmer + wide stereo rotor)
- **Repulsor Beam** (*Railgun Whip* high harmonic recoil + 2.85-octave sweep)

## Use in Your Own Project

### One weapon in 2D

Assign `EnergyCharge.csd` to `CsoundUnity`. Disable the demo `EnergyCharge` component if you drive the same channels yourself. Import `Csound.Unity` and `Csound.Unity.Samples.ProceduralSoundEffects`. If copying files, keep `Shared/Scripts/EnergyChargeDefaults.cs` too.

Some presets omit optional layers. Reset them before applying the next preset so a sound such as Shimmer cannot carry over. Call this method with an Energy Charge preset when the engine is ready. Reset your own charge meter at the same time.

```csharp
static void SelectCharge(CsoundUnity csound, CsoundUnityPreset preset)
{
    if (!csound.IsInitialized || !csound.HasCompiled || !preset) return;
    if (preset.csoundFileName != csound.csoundFileName) return;

    csound.SetChannel("charge", 0f);
    csound.SetChannel("charging", 0f);
    csound.SendScoreEvent("i 97 0 0.001");
    EnergyChargeDefaults.Apply(csound);
    csound.SetPreset(preset);
}
```

While charging, send the meter value (0–1) to `charge` and set `charging` to 1. Set `charging` to 0 when holding. To fire, send the current value before clearing the meter.

```csharp
static void Fire(CsoundUnity csound, float charge)
{
    if (!csound.IsInitialized || !csound.HasCompiled || charge < 0.01f) return;
    csound.SendScoreEvent(System.FormattableString.Invariant($"i 2 0 0.1 {charge}"));
    csound.SetChannel("charging", 0f);
    csound.SetChannel("charge", 0f);
}
```

### Several weapons in 3D

Use [EnergyChargeVoices](../README.md) with one `EnergyCharge.csd` instance. Once `IsReady` is true, call `BeginCharge(caster, EnergyChargeSettings.FromPreset(preset))`. Keep the returned `ChargeLease`. If `lease.IsValid`, call `UpdateCharge(lease, charge, charging)` as the meter changes, then `EndCharge(lease, fireDischarge, charge)` to fire or cancel. Up to eight emitters can follow different weapons.

## How It Works (`EnergyCharge.csd` + `Shared/UDOs/EnergyCharge.udo`)

Built on Csound 7 with zero-global-bus UDOs (`EnergyCoilVoice`, `EnergyCoilCore`, `EnergyHumLayer`, `EnergyPlasmaAir`, `EnergyPulseRotor`, `EnergyShimmerLayer`, `EnergySparkVoice`, `EnergyLockCue`, `EnergyDischargeVoice` reusing `AirDeparture` from `Shared/UDOs/Elements/Air.udo`, and `EnergyMasterReturn` with idle gating and `SoftLimitPair` from `Shared/UDOs/Core/SoftLimit.udo`). See the [UDO guide](../Shared/UDOs/README.md) for Csound details.

| Row | Macro | Channels Driven |
| :---: | :--- | :--- |
| 1 | **Weight** | `chargePitch`, `chargeLevel`, `subLevel` (deeper fundamental + sub-octave weight) |
| 1 | **Sweep** | `chargeRise` (total climb in octaves from 0% to 100%) |
| 1 | **Heat** | `chargeDrive`, `coilResonance`, `coilPulseWidth` (stereo `moogladder` sweep & bite) |
| 1 | **Plasma FM** | `fmDepth`, `coilSaturation` (nonlinear FM/PM plasma overtones & harmonic drive) |
| 1 | **Movement** | `coilJitter`, `coilJitterRate`, `holdRipple`, `coil2Level`, `coil2Detune` |
| 2 | **Air / Jet** | `airLevel`, `airTone`, `stereoWidth` (stereo ionized corona / turbine aspiration) |
| 2 | **Pulse** | `pulseDepth`, `pulseRate`, `pulseShape` (charge-accelerating stereo rotor / chopper) |
| 2 | **Shimmer** | `shimmerLevel`, `shimmerTone` (high-band crystalline / alien harmonic pings) |
| 2 | **Electricity** | `humLevel`, `sparkLevel`, `sparkRate`, `sparkTone` (50/60 Hz hum + stereo arcs) |
| 2 | **Blast** | `dischargeLevel`, `dischargeMs`, `dischargePitch`, `dischargeSnap`, `dischargeBoom`, `dischargeCrack`, `lockCueLevel` |

MIT-licensed. See [LICENSE.md](LICENSE.md).
