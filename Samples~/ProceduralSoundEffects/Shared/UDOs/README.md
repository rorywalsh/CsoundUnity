# Procedural Sound Effects · Csound 7 UDOs

A user-defined opcode (UDO) is a reusable Csound function. Include a library inside `<CsInstruments>`. Examples below assume a CSD one directory below the sample root. Keep the relative layout of `Shared/UDOs/` when copying it. Each library has an include guard, and CsoundUnity resolves nested dependencies in the Editor and embeds them in the scene for builds.

[Adding a new material](AddingANewMaterial.md) walks through a cork preset, a standalone Csound response and registration in Unity.

## Where the numbers come from

Use the following labels when documenting a value or a group of related values. The labels describe the source of the number. Units such as Hz, seconds or kg describe how to use it.

| Label | Evidence | Examples in this library |
| --- | --- | --- |
| `[Model]` | A mathematical identity or a stated physical assumption | `DrivenMode` uses ln(1000) for a 60 dB amplitude drop. `ElemOrbitField` converts cycles to radians with 2π. `GravityMetersPerSecSq` in Unity assumes 9.81 m/s² for falling pieces. |
| `[Measured]` | An acoustic observation with a traceable source, units, test conditions and extraction method | No shipped material profile currently documents that evidence. Treat an undocumented modal table as authored. |
| `[Design]` | A setting chosen to shape the sound or balance its layers | Modal ratios and weights, attack and tail limits, droplet damping, drive, trims and preset defaults. The 1.35 kHz wood corner belongs here. |

Read `i...Weight`, `i...Trim`, `i...Drive` and `i...Boost` mix settings as `[Design]` across materials, elements and fractures. This also applies to the plate, scrape and snap weights in `Metal.udo` and the tear and burst trims in `Fractures.udo`. A derived gain such as `sqrt(sr / 48000)` compensates for the sample rate. Its role is different from the trim multiplied by it.

A formula may mix categories. The exponential decay equation comes from the model. The number of seconds fed into it can come from listening or measurement. Tag just the part supported by the evidence. A measured pitch alone does not establish a measured decay or level. Index limits, channel IDs and numerical safety guards are implementation constraints. Keep them separate from sound controls.

For a new measurement, record the object, dimensions, support and strike position, reference recording or publication, sample rate, analysis method, units and any adjustment made by ear. A measurement of the synthesiser output tests the implementation. It cannot establish the acoustic properties of a real object.

## Choose a starting point

| To change | Open |
| --- | --- |
| A solid object's impact and break sound | `Materials/<name>.udo`, including its fracture profile |
| A liquid impact, droplets or a wave | `Elements/Water.udo` |
| The sound of a spell in the caster's hand, in flight or at the target | Its file in `Elements/` |
| How two bodies exchange a single pressure pulse | `Impacts.udo` |
| Fragments, dust, fibre tears, elastic rupture or bounce state | `Fractures.udo` |
| Elemental Surge and Burst selection | `Bursts.udo` |
| Mono flight selection and stereo bed output | `ElementalAura.udo` |
| Coils, hum, plasma, sparks, lock cues and discharges | `EnergyCharge.udo` |

`Core/` contains the shared resonators in `Modal.udo`, pulses and surface coupling in `Exciter.udo`, the common material profile type in `FractureProfile.udo`, orbit, propagation delay and stereo positioning in `Spatial.udo`, and output protection in `SoftLimit.udo`. The time argument of `ModePing` is T40; `DrivenMode` uses T60 (both in seconds). T40 and T60 are the times it takes for the sound level to drop by 40 and 60 dB respectively.

## Play a single material

Save the following as `Examples/Wood.csd` under the sample root, with `Examples` and `Shared` side by side. Assign it to a `CsoundUnity` component and press Play. The score starts instrument 1 immediately for one second.

`WoodImpact` takes a pressure signal, pitch in Hz, decay in seconds, brightness, position, area and grain. The last four values range from 0 to 1. Try doubling the pitch from 142 to 284 Hz.

~~~csound
<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
sr = 48000
ksmps = 32
nchnls = 2
0dbfs = 1

#include "../Shared/UDOs/Materials/Wood.udo"

instr 1
  aDrive ImpactPulse 0.4, 0.001
  aWood WoodImpact aDrive, 142, 0.110, 0.38, 0.65, 0.20, 0.24
  out aWood * 0.25, aWood * 0.25
endin
</CsInstruments>
<CsScore>
i 1 0 1
</CsScore>
</CsoundSynthesizer>
~~~

For the next examples, replace the include and instrument inside `<CsInstruments>` and change the event inside `<CsScore>` as indicated.

## Play a pair

`Impacts.udo` includes every impact model. Use `i 2 0 2` for a washer against a wooden panel. The event fields are force, slip, area, position on A, position on B, mass multiplier and hardness offset. Route the two mono returns separately for spatial audio.

~~~csound
#include "../Shared/UDOs/Impacts.udo"

instr 2
  iA:ImpactBody = ImpactBodyPreset(1)
  iB:ImpactBody = ImpactBodyPreset(8)
  iHit:ImpactEvent init 0.65, 0.05, 0.15, 0.5, 0.7, 1, 0
  aA, aB ImpactPair iA, iB, iHit
  aMix = (aA + aB) * 0.2
  out aMix, aMix
endin
~~~

The 24 template IDs used by `ImpactBodyPreset` are distinct from the 13 material IDs used by `MakeImpactBody`. `MaterialImpacts.csd` uses `instr 10` for templates and `instr 11` for explicit profiles; `instr 50` keeps the resonators alive across repeated hits. Include `Fractures.udo` for the full engine used by `instr 20` in both impact hosts (it includes `Impacts.udo`).

| ID | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Material | Metal | Wood | Glass | Stone | Plastic | Leather | Ceramic | Rubber | Granular | Cardboard | Fabric | Ice | Water |

Tune the response and fracture profile in the same file. `FractureRatios` selects the fragment tuning; intact wood and plastic have independent modal banks. Keep IDs stable when adding models and update the dispatchers, the C# enums and the host controls together.

## Trigger a dry elemental burst

Try `i 3 0 2 0` for fire or `i 3 0 2 1` for frost. After the element ID, the inputs are strength, pitch multiplier, brightness and the air layer level. The third output is the duration in seconds.

~~~csound
#include "../Shared/UDOs/Bursts.udo"

instr 3
  aL, aR, iDur ElemBurstVoice p4, 0.8, 1, 0.55, 0.5
  p3 = iDur
  out aL, aR
endin
~~~

`ElemSurgeVoice` has the same signature. The full sample adds secondary events such as embers and droplets in `ElementalAura.csd` (`instr 20` and `21`), which own the destination channels and schedule particles on `instr 30–36`. Include `ElementalAura.udo` for the bed return and `SpellFlightVoice` as well (the flight dispatcher takes element, pitch, brightness, turbulence, detail, whistle, intensity and launch colour).

| Element ID | Preset label | Source | Bed |
| --- | --- | --- | --- |
| 0 | Fire | `Elements/Fire.udo` | `ElemFireBed` |
| 1 | Ice | `Elements/Frost.udo` | `ElemIceBed` |
| 2 | Water | `Elements/Water.udo` | `ElemWaterBed` |
| 3 | Wind | `Elements/Air.udo` | `ElemWindBed` |
| 4 | Earth | `Elements/Earth.udo` | `ElemEarthBed` |
| 5 | Arcane | `Elements/Arcane.udo` | `ElemArcaneBed` |

The Ice preset models frost (strike a block of ice with `Materials/Ice.udo`). Earth models a seismic event, while `Materials/Stone.udo` and `Materials/Granular.udo` cover rock and loose ground; Water serves both roles. The Elemental Aura selector, `AuraBedSettings.element` and score events all use the IDs in the table (0–5).

## Tune a sound without changing its controls

For one object, change the profile in Unity. Edit a material UDO when you want the change to apply to every profile that uses that model. The named mix settings are local `i` variables. Csound reads them once when each voice starts. They add no sliders, preset fields or score arguments.

For example, open `Materials/Metal.udo` and find the mix at the end of `FractureMetalPlate`. In Breaking Objects, choose **Object → Metal → Steel Plate**, set **Frangibility** to **0.5** and press **Space**. Change one setting at a time, refresh the includes and replay the same event.

| To hear | Change | What to listen for |
| --- | --- | --- |
| Less scrape | Lower `iScrapeWeight` from 0.48 to 0 | The rasp during the fold disappears. The ring and snap remain. |
| A stronger attack | Raise `iSnapWeight` relative to `iPlateWeight` | More of the short crack reaches the saturator. |
| Less saturation | Lower `iDrive` from 7.2 | Peaks round off less. Match the listening level before judging the tone. |
| The same tone at a lower level | Lower `iOutputTrim` from 0.90 to 0.45 | The opcode's output amplitude halves, about 6 dB down. |

These weights are sound-design choices. The layers start at different levels, so the weights are not percentages. The same values feed both stereo channels. A weight goes **inside** `tanh` and can affect the other layers as the mix saturates. An output trim goes **after** it. `kEndEnv` fades the voice to silence.

Other numbers come from the signal model. In `Core/Modal.udo`, `6.907755` is approximately `ln(1000)`. It converts a 60 dB decay time to a per-sample multiplier. Adjust the decay time to change the ring.

## Using the library in a custom CSD

Use `../Shared/UDOs/` as the include prefix from a sample folder. Include `Impacts.udo` for collisions or `Fractures.udo` for breakage. Use `Core/Modal.udo` for pings and resonators, `Core/Exciter.udo` for contact pulses, `Core/SoftLimit.udo` for limiting and `Elements/Air.udo` for air movement. Refresh **Includes** on your `CsoundUnity` component and save the scene.

MIT-licensed. See [LICENSE.md](../LICENSE.md).
