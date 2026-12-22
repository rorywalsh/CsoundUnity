## Samples ##

CsoundUnity includes a collection of sample scenes that demonstrate different
features and use cases. Samples are **not imported automatically** — you choose
which ones to bring into your project.

### Licences ###

Six of the sample `.csd` files are CC BY-NC-SA 4.0: they cannot go into something
you sell. The samples are made to be copied and edited, so that is easy to miss.
The full list, and what the LGPL asks of you when you ship a game that links
Csound, is in [Third party notices](third_party_notices.md).

### Importing samples ###

1. Open **Window → Package Manager**
2. On the left select **In Project** (a dropdown at the top in older versions of Unity), then find **CsoundUnity** in the list
3. Click the **Samples** tab
4. Press **Import** next to the category you want — each entry imports
   an entire folder containing one or more scenes and scripts

<img src="images/packageManagerSamples.png" alt="The Samples tab of CsoundUnity in the Package Manager" width="900" height="640"/>

Imported samples land in `Assets/Samples/CsoundUnity/<version>/`.

In URP projects, imported sample materials are adapted automatically to URP/Lit, preserving their
colors. For samples imported earlier, use **CsoundUnity > Fix Sample Materials for Current Render
Pipeline**. Built-in projects and package source materials are unchanged; in unsupported render
pipelines (including HDRP), imported materials remain Built-in.

The **Timelines** samples need Unity's Timeline package (`com.unity.timeline`). Importing
them into a project that does not have it offers to install it, and until it is installed
the scenes open with their scripts missing and play nothing. It can also be installed later
from **CsoundUnity > Install the Timeline Package**.

---

### Sample categories ###

<img src="images/samplesGallery.png" alt="Six sample scenes" width="900" height="339"/>

*From the top left: Bow Draw, Energy Charge, Material Impacts 3D, Interactive Shield, Signal Scanner
and Elemental Aura.*

**Basic**  
Core CsoundUnity features: channel communication, CsoundUnityChild, lifecycle events, and value remapping.
- **Array Channels** demonstrates native `i[]`/`k[]` round trips with audible chords, editable UTF-8 `S[][]` strings echoed by Csound, a 2 × 3 matrix, producer resizing, insufficient buffers, an audio-thread `a[]` round trip, pause and restart.
- **PVS Channels** visualizes the spectrum of a saw wave and filters its bins in C# before Csound resynthesizes it, with input/processed listening, cutoff and gain controls.
- **Cabbage 3** is a csd whose widgets are written in Cabbage 3's JSON instead of Cabbage 2's lines, and shows what the parser made of them: one widget carrying two channels, an `xyPad`'s two axes, and a combobox whose selection counts from zero.

**UI**  
CsoundUnity built-in UI components, based on Unity's uGUI system.

**Collisions**  
Physics-driven sound using Csound instruments.

**Engines**  
Procedural vehicle engine audio simulations.

**FM Synthesis**  
FM synthesis examples.

**Granular Synthesis**  
Granular synthesis in interactive 3D scenes.

**Miscellaneous**  
Assorted demos covering a variety of CsoundUnity features.

**Presets**  
Saving and recalling CsoundUnity presets at runtime.

**Samplers**  
Audio clip playback, processing, and external audio file handling through Csound.
See [Loading external files](loading_external_files.md) for the loading mechanisms these samples illustrate.
- **Signal Scanner** uses a tunable receiver and directional antenna to recover a voice from
  radio interference. Unity sends `tuning` and `alignment` to Csound. Under weak reception,
  Csound can repeat grains of recently received speech, flutter, mute, or simulate a squelch
  with a noise burst when it reopens. Switch between **Digital Stream**, **Early AM** and
  **Walkie-talkie** in Game View. The Cabbage controls in the CsoundUnity Inspector expose
  noise colour, dropout chance and length, grain length, filtering, drive and crackle.
  The sample uses **Process Audio Clip** on the default audio path in native builds and
  *fox.wav* from **Process Audio Clip**. Replace the AudioSource clip to try your own
  transmission. The scanner is MIT and the recording is LGPL-2.1-or-later. Both licence
  texts are included in the imported Samplers category.

**Sequencers**  
Step sequencers built with CsoundUnity channels.

**Timelines**  
Integration with Unity's Timeline system: score events, channel animations, and procedural audio.
Needs the Timeline package.

**Audio Analysis**  
Microphone input analysis using Csound opcodes.

**Native Audio Input**  
Low latency multichannel input through the native plugins in a single cross-platform scene.
See [Native Audio Input](native_audio_input.md).

**MIDI**  
MIDI input from a hardware controller across desktop, mobile, and WebGL. See [MIDI](midi.md).

**Audio Routing**  
Audio sent from one instance to another through named channels. `Basic Chain` is the
minimal case, `FM Audio Chain` a guided tour over three instances and four routes.
See [Audio Input Routing](audio_input_routing.md).

**Audio Output Path**  
The three audio paths side by side. See [Audio Output Path](audio_output_path.md).

**Environment**  
Loading external Csound plugins and soundfont directories.
Demonstrates `CopyFilesToPersistentDataPath` and Environment Variables —
see [Loading external files](loading_external_files.md) and
[Environment Variables](environment_variables.md).
- **SFDIR**, in three scenes, shows activation after copying, explicit initialization of an already active object, and prefab instantiation after copying.
- **Load Plugins** uses the same shared initializer for explicit startup.
- **Read Environment Paths** needs no files and reports paths only.

**WebGL**  
WebGL-specific setup and considerations.

**Doppler**  
A sound that passes by. Unity's `dopplerLevel` cannot shift what Csound synthesises, so the shift is
made in the orchestra from what [CsoundUnityDoppler](doppler.md) sends it, and the propagation delay
comes free with it. The sound is the preset synth from **Presets**, so the same flyby can be an
engine, an alarm or a wind storm, changed while it runs.

**Procedural Sound Effects**

These scenes generate sound in real time from your actions. Import **Procedural Sound Effects**
and open its `README.md` under `Assets/Samples/CsoundUnity/<version>/Procedural Sound Effects/`.
Each sample folder has its own instructions for playing the scene and reusing the sound in a game.
You can try every scene in the Unity Editor without writing Csound code.

On [WebGL](webgl_support.md), click or tap to start audio. Both 3D scenes keep their gameplay
and send the same dry mix to both speakers. Spatialisation is up to your project. Spell Forge
retains flight Doppler. Interactive Shield bypasses its Unity mixing bus. Use the Editor for
room effects and recording. See the collection README for custom output routing.

**Where to start**

- **Bow Draw** — Open `BowDraw.unity` and drag the arrow left. Listen as the string stops creaking
  when you hold still. Release to shoot. The draw uses continuous control values and the shot
  starts with a single event.
- **Proximity Detector** — Move towards Near to speed up the clicks. Change presets to hear a
  different pitch and rhythm at the same distance.
- **Material Impacts** — Keep one body fixed and change the other. Each object contributes its
  own sound. Try the same models in `MaterialImpacts3D.unity`, where `ImpactSurface` sends collisions
  to one shared `ImpactAudioEngine`.
- **Breaking Objects** — Choose the **Object** that breaks and the **Surface** it hits. The surface
  also changes how the fragments bounce. Only breakable profiles appear under Object. In 3D, add
  `BreakableSurface` to a prop for a speed threshold and optional accumulated damage.
- **Energy Charge** — Hold Space, release to store the charge, then press D to fire. Each
  [macro](controlling_csound_from_unity.md) moves several sound controls together.
- **Elemental Aura** — Press M to mute the continuous layer. Compare a short surge with Space
  and a larger burst with B. Try different elements.

**Combining sounds**

- **Interactive Shield** uses [Audio Input Routing](audio_input_routing.md) to feed four stereo
  generators into `ShieldBus.csd`. A hit makes the energy field flare and briefly lowers the
  continuous layers so you can hear the impact.
- **Spell Forge** mixes five independent engines in Unity. Cast the same spell at wood, glass
  and metal. The target supplies the resonance. Choose Dry or preview a room on the listener.
- **Spell Forge 3D** uses four shared engines and five pools of [spatial emitters](csoundunity_child.md).
  The caster's aura shapes the sound of the projectile in flight.
  [CsoundUnityDoppler](doppler.md) supplies movement cues, and the listener's
  [AudioReverbFilter](audio_output_path.md) adds the room. When the pool is full, a new sound
  can be skipped or a distant voice reused. A continuous aura can also reach its own limit.
  Its 60 sources need **Max Real Voices** raised to **64**, above Unity's default of 32: see
  [pooling children](csoundunity_child.md#pooling-children-onto-moving-objects).

In scenes with **? Guide**, press **F1** for listening tips and an explanation of the setup.
Use **Record** and **Stop & Save** to capture the mix with the
[Audio Output Recorder](audio_output_recorder.md). Material Impacts 3D has no recording bar.

**Reusing the sounds**

A CSD is the sound program assigned to `CsoundUnity`. The CSDs use shared functions called
[user-defined opcodes](loading_external_files.md) in `Shared/UDOs/`. Keep the folder layout
when copying files. The collection README lists the scripts needed for each 3D pool.

Bow, detector, energy and aura sounds use [preset assets](presets.md). The samples also provide
`ImpactBodyAsset` for physical profiles, `InteractiveShieldPreset` for shield behaviour and mix,
and `SpellDefinition` for spell settings shared by the 2D and 3D scenes.

**Csound instrument reference**

The numbers below identify instruments within each CSD. Start with the scene controls above
and use this table when following a call from C# into Csound.

| Sample | Scene | CSD | Instruments |
| --- | --- | --- | --- |
| Bow Draw | `BowDraw.unity` | `BowDraw.csd` | `1` draw creak and tension, `2` release and arrow flight, `99` mix |
| Proximity Detector | `ProximityDetector.unity` | `ProximityDetector.csd` | `1` distance clock, `2` click voice, `99` mix |
| Material Impacts | `MaterialImpacts.unity`, `MaterialImpacts3D.unity` | `MaterialImpacts.csd` | `2` audition, `10` and `11` strike dispatch, `50` two-body resonators, `20` to `28` fracture voices, `97` reset, `99` mix |
| Breaking Objects | `BreakingObjects.unity` | `BreakingObjects.csd` | `1` dispatch, `11` intact hit, `20` fracture, `22` bouncing fragments, `21` and `23` to `28` other voices, `40` compact fracture dispatch, `97` reset, `99` mix |
| Energy Charge | `EnergyCharge.unity` | `EnergyCharge.csd` | `1` live channels, `9` to `11` charge voices, `2`, `4`, `6` discharge, `3`, `5` sparks, `7` lock cue, `8` and `15` pooled spark and cue, `12` to `14` pooled charge, `97` reset, `98` and `99` mix |
| Elemental Aura | `ElementalAura.unity` | `ElementalAura.csd` | `1` live channels, `10` to `12` beds, `30` to `36` micro particles, `20` surge, `21` burst, `97` reset, `99` mix |
| Interactive Shield | `InteractiveShield.unity` | `ShieldBus.csd`, plus four of the engines above | `1` coupling bus, `97` reset |
| Spell Forge | `SpellForge.unity` | `SpellForgeFx.csd`, plus four engines | `10` cast sweep, `11` detonation accent, `97` reset, `99` mix |
| Spell Forge 3D | `SpellForge3D.unity` | `SpellRouting.csd`, plus three engines | `10` launch, `11` Doppler flight, `99` mix |

**Diagnostics**  
Scenes for looking at what the package is doing, rather than for learning what it offers.
- **API Smoke Test** calls the public methods one at a time and prints what each answered, as a list of passes and failures, including numeric/string/audio array types and shape, UTF-8 text, whole-block copies, producer resizing and PVS frame metadata/counters. On WebGL it checks the explicit `UnsupportedPlatform` results instead.
- **Channel Mapping** records where each Csound channel lands on the speakers, with the [Audio Output Recorder](audio_output_recorder.md), and can ask the mixer for 5.1 on a machine whose output is stereo.
- **Doppler** moves a steady tone past the listener, or the listener past it, and plays it from five sources at once: a CsoundUnity, its children, a plain AudioSource, a clip fed through Csound, and an orchestra making its own shift. See [Doppler](doppler.md).
- **Engine Constants** checks the engine configuration on native platforms and WebGL. Its four-tone scene records the Unity listener mix to a WAV on native platforms, with per-channel peak/RMS reports for virtual-device checks. WebGL reports its browser audio and recording limitations.
- **Table Copy Load** compares a baseline with queued table reads or writes while oscillators use the same table. It reports DSP block timing peaks, over-budget blocks, submission time, completion latency, queue saturation and GC collections. Run it in a player as well as the Editor and listen for interruptions. Its scene includes instructions and a copyable report.

Each ends in something that can be pasted into a bug report.

---

### Input System compatibility ###

The sample scripts use the **legacy Unity Input Manager** (`UnityEngine.Input`).
This is intentional: adding a
hard dependency on the new Input System package would break projects that have
not adopted it, or that use no input handling at all (audio-only, headless).

All `Input.*` calls are wrapped with:

```csharp
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
    // input code
#endif
```

| Project input setting | Result |
|---|---|
| Input Manager (Old) | All samples fully interactive |
| Both | All samples fully interactive |
| Input System Package (New) only | Audio runs normally; on-screen UI works; mouse/keyboard controls in scripts silently disabled |

Entering play mode in such a project logs a one-time warning, so you know why the
controls are not responding. Some samples log one of their own as well.

On-screen UI keeps working in a new Input System project: the package swaps the EventSystem of
every imported sample scene to `InputSystemUIInputModule` as it arrives. For scenes imported
before, or after switching the project over, run
**CsoundUnity → Fix Sample Scenes for New Input System** once.

If you want to enable full interaction in a new-IS project, replace the
`#if` block with new Input System equivalents. The most common mappings:

| Legacy (`UnityEngine.Input`) | New Input System |
|---|---|
| `Input.mousePosition` | `Mouse.current.position.ReadValue()` |
| `Input.GetMouseButtonDown(0)` | `Mouse.current.leftButton.wasPressedThisFrame` |
| `Input.GetMouseButton(0)` | `Mouse.current.leftButton.isPressed` |
| `Input.GetKey(KeyCode.X)` | `Keyboard.current.xKey.isPressed` |
| `Input.GetKeyDown(KeyCode.X)` | `Keyboard.current.xKey.wasPressedThisFrame` |
| `Input.GetAxis("Horizontal")` | `Gamepad.current?.leftStick.x.ReadValue()` |
| `Input.touchCount` | `Touchscreen.current?.touches.Count` |

### Starting an instrument after loading a table

`TableLoader.OnTableLoaded` is a `UnityEvent<int>` carrying the completed table number. Connect it in the Inspector or with `AddListener`. It runs on the main thread after the table has the expected length, its queued sample copy succeeds, and `table<number>Rate` is set. Split-channel loading emits one event per completed table. A failed or timed-out load logs an error and emits no success event for that table. Verified loading requires native Csound performance to advance and is unavailable on WebGL.

Partikkel 2 connects the loader's event directly to `CsoundUnity.SendScoreEvent` in the Inspector, with the static string argument `i 1 0 -1`. Its score keeps Csound running while the source loads.
