# Spell Forge

Build a spell from an aura, a charge and a throw. The target gives the hit its material sound. A fully charged cast can also break the target. How a target gives way follows its material: wood, stone, glass, ceramic and plastic come apart, metal buckles and sheds a few loose pieces, and leather tears.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `SpellForge.unity` in the **Spell Forge** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**[WebGL](../README.md#webgl)** — The room preview is unavailable.

**Try it.** Keep **Ember Lance** selected and press **M** to mute the aura. Press **D** on **Metal → Anvil**, wait for the spell to return to idle, then repeat on **Wood → Oak Door** and **Glass → Crystal Shell**. Changing the target affects the next cast. The sound you hear at rest belongs to the caster.

**Live tuning.** Edits to the **Striker Override** body asset take effect on the next launch. Target body assets are read when the spell lands.

## Controls & Presets

- **`D`**: Cast immediately.
- **Hold `Space` (or the charge button) & release**: Wind up and cast. Charge to **85% or more** for a fracture and elemental detonation. **`Esc` / `Backspace`** cancels charging.
- **Aura / `M`**: Trims the continuous bed and its particles (`−30` to `0 dB`, starting at `−9 dB`). **`M`** mutes and restores that bed while keeping launch, elemental flare, and impact audible.
- **Preview room**: Starts on **Dry** (recommended when recording). **Dungeon**, **Arena**, and **Cavern** switch on the workbench's assigned Unity `AudioReverbFilter`.
- **Target distance / Spell speed**: Separate the throw from the impact (default flight is `0.5 s`: `12 m` at `24 m/s`). Changes during flight apply to the next cast.
- **Left / Right**: Step through spells within the selected element. **`H`** hides the panel.

## Use in Your Own Project

### Play without the workbench

Keep the five generators from the scene. Remove `SpellForge` from your copy and construct `new SpellPlayer(impacts, breaking, energy, elemental, fx)` using the corresponding `CsoundUnity` components. The final generator runs `SpellForgeFx.csd`. The player sets their AudioSource levels. Your scene owns the room effect.

1. Once `IsReady` is true, call `SetSpell(definition)`, `SetTarget(body)` and optionally `SetAuraLevel(-9f)` in dB. Supply both an aura and a charge preset in the definition. A burst delay of zero triggers the burst on the same update as the impact. Repeat setup after a generator restarts.
2. Call `Tick()` every Update, including after release. It advances the charge and schedules hits using unscaled time.
3. On press call `BeginCharge()`. On release call `Cast(0.5f)` for half a second of flight. `CancelCharge()` aborts charging. Calling `Cast` from idle plays a light strike. A charge of 85% or more triggers the critical fracture.
4. Read `CurrentPhase` and `Charge` for your own UI. Change the target while idle. Stop the generators when removing this system to silence the continuous aura.

### Extend the demo catalog

The catalog contains 30 inline entries and **5 shared `SpellDefinition` assets** in `Resources/SpellDefinitions` (*Chrono Shard*, *Plasma Lance*, *Reactor Slam*, *Siege Lock*, *Void Crown*), plus 40 `ImpactBodyAsset` targets across 8 material groups.

1. Duplicate a shared asset into your own folder under `Assets`, or choose **Create → CsoundUnity → Procedural SFX → Spell Definition**. Give **Spell Name** a unique value. A new asset starts as *Ember Lance*, which would replace the existing entry in 2D. Duplicating the asset keeps references to the original presets. Before removing the sample, copy and reassign the aura, charge and any contact profile you want to keep.
2. Assign the asset in **Spell Definitions**. In the 2D workbench an explicit list replaces the automatically loaded definitions (overriding inline spells with the same name or appending new ones). In the 3D arena the first two entries drive the initial casters.
3. Choose matching elements for the spell and the aura preset. Both 2D and 3D scenes share the charge, aura, wind-up, and contact profile. Swing and burst delay belong to 2D, while launch colour belongs to 3D.
4. Leave **Preview Reverb** unassigned in a custom scene to keep its own acoustics.

A `SpellDefinition` stores the recipe. The demo controllers play it. In 3D, call `CastAtTarget(0)` on `SpellCaster3D` to fire at the first target. The 2D panel handles its own input. Its `Cast` method is private.

## How It Works

- Five `CsoundUnity` instances feed the scene mix:
  - **Energy Charge** (`EnergyCharge.csd`): wind-up and discharge.
  - **SpellForgeFx** (`SpellForgeFx.csd`): throw and low accent on a critical hit.
  - **Material Impacts** (`MaterialImpacts.csd`): excites the selected target with a silent impulse (both layers of a composite target can ring).
  - **Elemental Aura** (`ElementalAura.csd`): continuous bed, bringing in the spell's element `20 ms` after an ordinary hit.
  - **Breaking Objects** (`BreakingObjects.csd`): combined with the elemental burst on a critical hit using the spell's burst delay.
- **Striker Override** is optional: it takes only mass, hardness, and grain from an `ImpactBodyAsset` and uses **Striker Size Scale** to multiply that mass by the cube of the scale. The size setting only applies with an override. An empty override gives all elements the same short impulse. The striker has no audible resonance.

MIT-licensed. See [LICENSE.md](LICENSE.md).
