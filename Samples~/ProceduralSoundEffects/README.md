# Procedural Sound Effects (CsoundUnity · Csound 7)

Every sound here is generated in real time. Open a scene and press **Play** to try it. You can explore the presets, change the sound and record a take without writing Csound code.

## Try it

1. **Start with a gesture.** Open [Bow Draw](Bow%20Draw/README.md) (`BowDraw.unity`). Drag the arrow left slowly, hold still, then release. Compare Toy Bow with Medieval Longbow.
2. **Change one thing.** In [Material Impacts](Material%20Impacts/README.md), keep Body A fixed, change Body B and press **Space** after each change. Select **B only** to hear the object you hit.
3. **Hear the same idea in a game.** In [Spell Forge](Spell%20Forge/README.md), press **M** to mute the aura and **D** to cast. Change targets, then try the [3D arena](Spell%20Forge%203D/README.md).

Click the Game view before using shortcuts. In scenes with a **? Guide** button, press **F1** to open or close the guide and hover over labelled controls for tips.

## Scene map

| Sample | Scene | Try this |
| --- | --- | --- |
| [Bow Draw](Bow%20Draw/README.md) | `BowDraw.unity` | Compare a slow draw with a quick one. |
| [Proximity Detector](Proximity%20Detector/README.md) | `ProximityDetector.unity` | Move from Far to Near to speed up the clicks. |
| [Material Impacts](Material%20Impacts/README.md) | `MaterialImpacts.unity`, `MaterialImpacts3D.unity` | Pair two objects in 2D or toss them around in 3D. |
| [Breaking Objects](Breaking%20Objects/README.md) | `BreakingObjects.unity` | Break the same object on a hard surface and on carpet. |
| [Energy Charge](Energy%20Charge/README.md) | `EnergyCharge.unity` | Charge a weapon, shape the held sound and fire it. |
| [Elemental Aura](Elemental%20Aura/README.md) | `ElementalAura.unity` | Compare a continuous sound with a short surge and a larger burst. |
| [Interactive Shield](Interactive%20Shield/README.md) | `InteractiveShield.unity` | Hear the shield weaken as it absorbs hits. |
| [Spell Forge](Spell%20Forge/README.md) | `SpellForge.unity` | Compare the same spell against metal, wood and glass. |
| [Spell Forge 3D](Spell%20Forge%203D/README.md) | `SpellForge3D.unity` | Follow a spell by ear from caster to target. |

## WebGL

Click or tap the player to enable sound. Csound runs in the browser and sends audio directly to the output. Use the Unity Editor for recording, Unity mixer effects, voice counts and monitoring the Unity audio signal.

- **Material Impacts 3D and Spell Forge 3D** keep their moving objects, voice pools and range checks. Flight still uses the Doppler channels. You hear the same dry mix on both sides, without Unity panning, distance attenuation or room effects.
- **Custom routing** is optional. By default the pools add a small output instrument at startup (100 on each engine, 101 for flight). To route the voices yourself, set `PooledEmitter.UseWebGLMonoMix = false;` in `Awake` before the pools start. Read the numbered channels such as `impact_1`, `aura_1`, `charge_1`, `launch_1` and `flight_1` on their respective engines. With the default mix off, you must supply the output.
- **Spell Forge** plays dry. **Interactive Shield** plays its four generators directly. The Unity bus that links the layers, adds stress and ducks the mix is bypassed, so levels and interactions can differ. When reusing `ShieldPlayer` on WebGL, omit the Shield Bus or turn off **Initialize On Awake** on that instance before playback.

## Record a take

Press **Record**, play the sound, then press **Stop & Save**. **Copy path** copies the file location to the clipboard. The recorder on **Main Camera** captures the scene mix for up to 30 seconds with the supplied settings. Material Impacts 3D has no recording bar.

To keep the sound responsive to gameplay, reuse the generator and its presets in your scene.

## Use in Your Own Project

### Start with the 3D prefabs

Open `Shared/Prefabs`. Start in an empty scene with one Audio Listener. The prefabs contain no demo panel, camera, input bindings or room effect. Use **one instance of each required engine** per scene. Keep the engines active while their objects are in use.

| Goal | Drag into the scene | Connect |
| --- | --- | --- |
| Drop a wooden crate | **Impact Audio Engine** and **Impact Object** | Add a Plane at y = 0. Put the crate at (-1, 2, 0). Add `ImpactSurface` to the plane to pick the landing material. |
| Break a glass bottle | **Breakable Object** and the same **Impact Audio Engine** | Put the bottle at (1, 2, 0) above the plane. Its `BreakableSurface` responds to a hard landing. |
| Cast at a target | **Spell Audio Engine**, **Impact Audio Engine**, **Spell Caster** and **Spell Target** | Place caster and target at (-3, 1, 0) and (3, 1, 0). Drag the target into **Target** on `SpellCaster`. Leave **Voices** empty to find the shared spell engine automatically. |

For a drop, press Play. If the scene takes longer to initialise than the fall, drop the object after `ImpactAudioEngine.IsReady` becomes true. For a spell, wait for the aura, then open the **Spell Caster** component menu and choose **Cast**. The projectile must hit the target collider. The spell engine handles charge, launch, flight and burst. The impact engine supplies the sound of the struck material. Change **Profile** on the target and repeat. Keep the flight path clear.

Call `caster.CastAt(target)` from your own code, or connect `Cast()` to a UnityEvent. Each caster has one projectile. A busy caster rejects a second cast. Duplicate the caster to add another one. Both casters can share the same engines. For a spawned prefab, call `caster.Configure(voices, spell)` between shots. Disable a caster to cancel its shot. Keep the target script on the collider.

### Use a player without a demo panel

These are ordinary C# classes. Construct them from your own MonoBehaviour, keep the instance and call it from the main thread. The players take explicit scene references and never load a preset catalog. Use dedicated generators for each 2D player because presets and mixer settings belong to the generator.

| Player | Files needed, in addition to the CsoundUnity package | First action |
| --- | --- | --- |
| `ImpactPlayer` | `ImpactPlayer.cs` and `ImpactBodyAsset.cs` | [Play a hit](Material%20Impacts/README.md) or [a break](Breaking%20Objects/README.md) |
| `SpellPlayer` | Both impact files, `SpellPlayer.cs`, `SpellDefinition.cs`, `EnergyChargeDefaults.cs` and `ElementalAuraDefaults.cs` | [Select a spell and a target](Spell%20Forge/README.md) |
| `ShieldPlayer` | Both impact files, `ShieldPlayer.cs`, `InteractiveShieldPreset.cs` and the same two Defaults files | [Drive a shield from your own health values](Interactive%20Shield/README.md) |

### Assemble a custom system

A **CSD** is the file that runs on a `CsoundUnity` component and generates sound. A **UDO** (user-defined opcode) is a reusable Csound function. A control channel carries a value such as distance. An audio channel carries sound. A **pool** is a set of audio sources shared by multiple objects.

Start with the individual sample's setup instructions. For a 3D pool, put the listed pool component and `CsoundUnity` on the same GameObject, assign its CSD and wait for the pool's `IsReady` before playing a sound. The pool creates its own `CsoundUnityChild` emitters. For a custom controller, use the `Csound.Unity` and `Csound.Unity.Samples.ProceduralSoundEffects` namespaces.

If you extract files, keep each CSD one folder below the sample root, next to the `Shared` folder. Copy `Shared/UDOs/` with its subfolders. The **Includes** foldout on `CsoundUnity` lists the files each CSD uses. Keep referenced preset assets too. The demo panels also use `Shared/Scripts/` and `Shared/Prefabs/PanelPresetButton.prefab`.

| Feature | Scripts to copy | CSD |
| --- | --- | --- |
| 3D energy charge | `Energy Charge/EnergyChargeVoices.cs` | `EnergyCharge.csd` |
| 3D elemental aura | `Elemental Aura/ElementalAuraVoices.cs` and `Elemental Aura/AuraBed.cs` | `ElementalAura.csd` |
| 3D impacts | `ImpactBodyAsset.cs`, `ImpactAudioEngine.cs` and `ImpactSurface.cs` in `Material Impacts/` | `MaterialImpacts.csd` |
| 3D fractures | All 3D impact scripts plus `Breaking Objects/BreakableSurface.cs` | `MaterialImpacts.csd` also handles fractures |
| 3D launch and Doppler flight | `SpellLaunchVoices.cs` and `SpellFlightVoices.cs` in `Spell Forge 3D/`, plus `Elemental Aura/AuraBed.cs` for `AuraBedSettings` | `SpellRouting.csd` |
| Shared spell definition | `Spell Forge/SpellDefinition.cs` and `Material Impacts/ImpactBodyAsset.cs` | Data asset used by the 2D and 3D controllers |

For the standalone caster and target, use the 3D charge, aura, launch, flight, impacts and shared definition rows above, plus `SpellAudioEngine.cs`, `SpellCaster.cs`, `SpellProjectile.cs` and `SpellTarget.cs`. The arena controller and its UI stay in the demo.

**Every 3D pool in the table also needs two files from `Shared/Scripts/`**. Copy `ProceduralPoolPolicy.cs` and `PooledEmitter.cs` once, even if you use several pools. A standalone `SpellDefinition` only needs the two files in its row.

## Shared UDO Libraries

Start with the [UDO guide](Shared/UDOs/README.md) for working Csound examples, material IDs, and the mapping between the Ice/Wind presets and the Frost/Air models.

| Entry point | What it provides |
| --- | --- |
| `Impacts.udo` | Contact dynamics, 13 material responses, and 24 built-in body templates |
| `Fractures.udo` | Impacts plus fracture profiles, pieces, dust, tears, and bounce contexts |
| `Bursts.udo` | Dry elemental surges and bursts |
| `ElementalAura.udo` | Element beds, particle voices, mono flight, bursts, and master return |
| `EnergyCharge.udo` | Charge, lock, and discharge synthesis |
