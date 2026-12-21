# Material Impacts

Hear both sides of a collision. A glass and a wooden block each ring differently, and each changes how the other sounds.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `MaterialImpacts.unity` (2D UI) or `MaterialImpacts3D.unity` (3D Physics) in the **Material Impacts** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**[WebGL](../README.md#webgl)** — The 3D scene plays in mono.

**Try it.** In 2D, leave Body A alone. Select Body B, choose a glass object and press **Space**. Repeat with a wooden object. Switch to **B only** and compare again.

**Live tuning.** Select an existing `ImpactBodyAsset` in the Project window and edit it in the Inspector during Play Mode. Set **Variation** to 0 and press **Space** after each change. The next hit uses the new values with the current Size and Ring settings. A running sequence keeps the profiles it started with.

## Controls & Presets

In **`MaterialImpacts.unity`** (2D Workbench)

- **Body A / Body B**: Pick any two of the 71 `ImpactBodyAsset` profiles (`Resources/ImpactBodies/`) using the material filter bar (**`Tab`** switches the active slot).
- **10 Macros (2 per row)**: **Force** and **Slip / Slide**, **Contact Area** and **Variation** (`0` keeps the same strike settings, `1` varies force, slip and position), plus per-body **Strike Pos A / B** (Corner → Centre), **Size Scale A / B**, and **Ring A / B** (decay multiplier: `< 1` damped, `> 1` free to ring).
- **Listen (`Both` / `A only` / `B only`)**: Isolate one body while keeping the other body's physical contact response active.
- **Hit (`Space`)**, **Multiple Hits**, **3 Strengths**, **3 Positions**: Audition single hits or rapid modal re-excitation.

In **`MaterialImpacts3D.unity`**, click a prop to toss it or press **1–8** to try different scenarios. Press **1** to hit the bucket or **3** to drop the glass bottle onto stone. Press **3** again to restore the bottle and repeat the drop. **Space** drops everything and **R** resets all props. Watch the emitter count as you switch **3D Routing**.

**13 Canonical Materials (append-only IDs `0..12`)**: `Metal (0)`, `Wood (1)`, `Glass (2)`, `Stone (3)`, `Plastic (4)`, `Leather (5)`, `Ceramic (6)`, `Rubber (7)`, `Granular / Gravel / Dirt (8)`, `Cardboard (9)`, `Fabric / Foliage (10)`, `Ice (11)`, `Water (12)`.

## Use in Your Own Project

For a ready-made 3D setup, use the [Impact Audio Engine and Impact Object prefabs](../README.md#start-with-the-3d-prefabs). To author your own object, follow [Adding a new material](../Shared/UDOs/AddingANewMaterial.md).

### Play one 2D hit from a game event

Create one `ImpactPlayer` and keep it. Pass a `CsoundUnity` running `MaterialImpacts.csd`. Wait for `IsInitialized` and `HasCompiled`. This method plays a washer against the supplied body. The last three optional arguments on `Hit` control strike positions A and B and delay in seconds.

```csharp
static void Tap(ImpactPlayer player, CsoundUnity generator, ImpactBodyAsset target)
{
    var washer = ImpactBodyData.FromPresetId(ImpactPairPresetId.MetalWasher);
    player.Hit(generator, washer, target.Resolve(), force: 0.7f);
}
```

### First collision in 3D

1. Start with a scene that has an AudioListener. Create an empty GameObject and add **CsoundUnity**. Assign `MaterialImpacts.csd` in **Csd Asset**. Add **ImpactAudioEngine** on the same object. You can also copy the configured engine object from `MaterialImpacts3D.unity`.
2. Give a cube a Collider, a non-kinematic Rigidbody and **ImpactSurface**. Place it above a static floor with a Collider and its own **ImpactSurface**.
3. Assign different **Body Asset** profiles from `Resources/ImpactBodies`, or choose **Built In Preset** on each surface. Press Play and listen as the cube falls. A collider without `ImpactSurface` uses the other surface's fallback preset by default.
4. For a water volume, choose a water profile, enable **Is Trigger** on its Collider and **Trigger On Enter** on `ImpactSurface`. For a destructible prop, add [BreakableSurface](../Breaking%20Objects/README.md).

A body with zero output level still shapes the contact but uses no emitter or resonator. Csound can sustain 24 resonating bodies. When a new body takes a slot, the previous voice fades out over 40 ms. If all 24 slots are already changing hands, the engine skips the new body.

The engine creates up to 16 spatial emitters and keeps them awake by default to avoid a wake-up delay. **Auto** separates nearby bodies and shares an emitter for distant contacts. **Split Bodies** requests separate emitters. **Shared Contact Point** uses one. When a hit is skipped, check the Console. For a distance warning, adjust **Spatial Range** on the engine instance or move closer. For a full pool, reduce simultaneous hits or choose **Steal Farthest** if you can afford to cut off a distant sound.

To inspect an emitter, expand **Impact Audio Engine** in the Hierarchy. The emitter follows the contact point as the body moves. If the body is destroyed, the sound finishes at its last position.

For a scripted hit, call `ImpactSurface.TriggerHit` with the other body, force and world position. See the [files to copy](../README.md) if you only need the 3D engine.

## How It Works (`MaterialImpacts.csd`)

- Includes `Shared/UDOs/Fractures.udo` (which also provides `Shared/UDOs/Impacts.udo` and `Core/SoftLimit.udo`). To use only the collision engine in your own CSD, include `Impacts.udo` directly. See the [UDO guide](../Shared/UDOs/README.md) for individual material models.
- Every impact computes one shared Hertzian contact pressure signal (`PairContact`) from reduced mass, surface hardness, strike velocity, glancing slip, contact area, and surface grain, and injects it into persistent live body resonators (`instr 50`) for both colliding objects — enabling genuine phase-coherent re-excitation on rapid hits.
- **Score entry points**:
  - `instr 10`: 24 built-in Csound templates (`0..23` in `Impacts.udo`).
  - `instr 11`: Explicit 8-field Body A + Body B + event + spatial bus `destA/destB` (`0..16`).
  - `instr 20`: Coherent 3D/2D physical fracture.
- **Audio channels**: `impact_1`..`impact_16` (16 dry 3D buses), `bodyA`, `bodyB` (2D monitors).
- **Control & telemetry channels**: `activeVoices` (k-rate voice count, read-only), `listen` (`0 = Both`, `1 = A`, `2 = B`), `outputGain` (`-24..+12 dB`).

MIT-licensed. See [LICENSE.md](LICENSE.md).
