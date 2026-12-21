# Spell Forge 3D

Follow a spell by ear as it leaves the caster, flies past you and hits a target. The projectile carries the sound of the caster’s aura. The target supplies the material sound.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `SpellForge3D.unity` in the **Spell Forge 3D** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**[WebGL](../README.md#webgl)** — The arena plays in mono with flight Doppler.

**Try it.** Press **`M`** to silence the continuous caster sounds and lower **Speed** to `6 units/s`, then press **`1`** twice in quick succession. *Chrono Shard* and *Plasma Lance* both launch with distinct Doppler-shifted mono flight timbres.

**Live tuning.** The projectile captures its contact profile at launch. Both arena targets and standalone targets read their `ImpactBodyAsset` when struck, so you can edit the profile in the Inspector during Play Mode.

## Controls & Presets

- **`1`–`9` (or click `cast` on a row of the Roster)**: Cast at that target from the next ready caster (shown in the **next** row; hover a caster's name to see its aura preset). There are four targets at startup. **Aura** and **Charge** in the roster affect the next caster you add. Existing casters keep their sounds.
- **`WASD` + `Q`/`E` + `Shift` + hold `RMB`**: Fly the listener camera around the arena.
- **Aura / `M`**: Adjust all caster beds (`−30` to `0 dB`, starting at `−9 dB`) or mute/restore them while flights, target resonances, and bursts keep their level.
- **Mute** a layer by checking its box or pressing its key. The shortcuts also work with the panel hidden. Voices keep running, so restoring a layer reveals any remaining tail. Room reverb stays active.
  - **Aura** (`M`) silences the stationary caster sounds.
  - **Charge** (`C`) silences the wind-up, sparks and full-charge cue.
  - **Launch** (`L`) silences both the throw and the discharge, including discharge sparks. Your launch mode stays selected.
  - **Flight** (`F`) silences the travelling orb.
  - **Burst** (`B`) silences the elemental sound on landing.
  - **Impact** (`I`) silences the target material.
- **Compare two overlapping hits.** Leave only **Impact** unchecked. Press `1` twice quickly to hear both hits on Metal Armour. Restore **Burst** and repeat. Mute **Impact** to hear the elemental sounds alone.
- **Launch Audio Mode**: Toggle live between **`Throw + Discharge`** (EnergyCharge + SpellRouting), **`Discharge Only`** (EnergyCharge's 6 preset discharge styles), and **`Throw Only`** (SpellRouting's filtered-noise whoosh).
- **Start autocast** lets each ready caster choose random targets. Turn on **Free after launch** to reload while the projectile is still flying. Otherwise the caster waits for the impact before its next pause.
- **Pool Full Policy**: Toggle live between **`DropAndWarn`** (default — skips new voices with a throttled warning so ringing tails are never cut) and **`StealFarthest`**.
- **`H`**: Hide or show the HUD.

## Use in Your Own Project

### Add a caster to your scene

Use the [shared engines and caster prefabs](../README.md#start-with-the-3d-prefabs). `SpellCaster.CastAt(SpellTarget)` takes a scene reference. It fires after wind-up and plays the material of the target the orb actually hits. A missed shot expires without an impact. For a moving caster, keep the prefab root at unit scale so the child projectile keeps its intended radius.

**Spell Projectile** is nested in **Spell Caster**. Keep the projectile on the caster's **Orb** field. Its Rigidbody, Sphere Collider, Renderer and `SpellProjectile` component belong on the same GameObject. At launch, a source under the audio engine starts following the projectile.

### Extend the arena demo

- **Reuse spells**: Assign two `SpellDefinition` assets to **Spell Definitions** on `SpellCaster3D` to choose the starting casters in order (when empty, the arena loads *Chrono Shard* and *Plasma Lance* by name). Each definition references its aura and charge presets.
- **Projectiles**. The two starting orbs are instances of **Spell Projectile** under **Spatial Spell System**. Match **Initial Projectiles** to **Initial Casters** in order. Keep the orbs separate from the casters so a shot can land after its caster is removed. When **Free after launch** needs another orb, the arena reuses an idle spare or creates one from **Projectile Prefab** up to **Max Orbs**. Assign the asset from `Shared/Prefabs` here.
- **Cast from C#** with `CastAtTarget(0)` for the first target. This has the same effect as pressing **1**. The call does nothing if the index is outside the roster or no caster is ready.
- **Edit a starting target** by selecting it under **Spatial Spell System** in the Hierarchy. Each is an instance of the **Spell Target** prefab. Set **Profile** and **Impact Force** on its `SpellTarget` component before entering Play Mode. **Initial Targets** on `SpellCaster3D` sets the order of the number keys.
- **Add a target** during Play Mode by choosing **Armour** in the roster and clicking **Add a target**. The arena instantiates **Target Prefab** from `Shared/Prefabs` and assigns the chosen profile to that instance. Removing a target lets its sounds finish at their last positions.
- **Adding actors** reuses the same audio sources. Every active sound takes a slot. Check the counters if a sound is missing.
- **Room acoustics**: All 3D emitters are dry and feed a single post-mix **`AudioReverbFilter`** on `Main Camera` (`AudioListener`). Disable it for dry monitoring.

## How It Works (4-Engine Pooled Architecture)

To inspect a live source, expand its audio engine in the Hierarchy. Sources stay under the engine and follow their assigned objects in world space. Disabling the standalone **Spell Caster** prefab stops its charge, aura and flight. In the arena, an orb already in flight can land after its caster is removed. A hit can keep ringing where a target disappeared.

The three generators sit under one **Spell Audio Engine** prefab. `SpellAudioEngine` on its root holds the four pools and turns `IsReady` on only once all four are ready, and a `SpellCaster` with no engine assigned in the Inspector finds it through `SpellAudioEngine.Instance`, so one engine in a scene needs no wiring.

| Shared `CsoundUnity` Engine | Pool Component | 3D `CsoundUnityChild` Slots | What each source follows |
| --- | --- | --- | --- |
| `EnergyCharge.csd` | `EnergyChargeVoices` | **8** (`charge_1..8`) | Caster during wind-up and optional discharge |
| `ElementalAura.csd` | `ElementalAuraVoices` | **16** (`aura_1..16`) | Up to **8** continuous caster beds. Bursts on targets use the remaining slots. |
| `MaterialImpacts.csd` | `ImpactAudioEngine` | **16** (`impact_1..16`) | One impact emitter per struck target, with a silent contact profile |
| `SpellRouting.csd` | `SpellLaunchVoices` + `SpellFlightVoices` | **8** (`launch_1..8`) + **8** (`flight_1..8` + `CsoundUnityDoppler`) | Launches on throwing casters; Doppler flights on flying orbs |

- **Voice budget.** Four host sources and 56 pooled emitters give 60 `AudioSource` components, and each one holds a real voice for as long as it exists, whether or not its channel is making a sound. **Project Settings → Audio → Max Real Voices** defaults to **32**, so set it to **64** before opening the scene. Above the limit Unity virtualises the least audible sources and they stop producing, which the panel reports as **virtual**.
- **Pool limits.** The **dropped** counter includes out-of-range hits, full pools and refused beds. If a hit is missing, check the Console before changing the pool size. Every pool culls at **Spatial Range**, 120 m here and 160 m for flights. If eight caster beds are already running, a ninth is refused even with **Steal Farthest**. This is separate from Unity virtualising a source.
- **One distance scale per scene.** With logarithmic rolloff a source plays at `Min Distance / distance`, so pools that declare different **Min Distance** values drift apart as the listener walks away. All five pools ship at **8 m** and fall off together. Change it for a scene where the action is closer or wider, and change it on every pool at once: `Material Impacts 3D` uses 3.5 m because its objects land a few metres from the camera. Use the generator gains for the mix instead, because a **Min Distance** that differs between pools moves the balance with the distance and no preset gain can follow it.
- **Flight & contact**: The [shared UDOs](../Shared/UDOs/README.md) put the mono flight and stereo bed in the same element file (`SpellFlightVoice` in `ElementalAura.udo`, `FlightDoppler` in `Core/Spatial.udo`). `SpellRouting.csd` renders the mono orb voice with Doppler (`Launch Colour` adds a small brightness offset); caster monitor level and mute do not affect a projectile already in flight. At contact, only the target material rings (with optional **Striker Override** for mass, hardness, and grain) and its elemental burst starts `20 ms` later on an aura emitter.
- **Csound as single source of truth**: Timing and capacity constants (`holdMin`, `holdFixed`, `holdSlipScale`, `holdDecayScale`, `bedRows`, `maxBurstDur`, `maxDischargeDur`, `throwDur`) are published once by each `.csd` at init time (`instr 0`) and read by C# via `GetChannel()` at startup.

MIT-licensed. See [LICENSE.md](LICENSE.md).
