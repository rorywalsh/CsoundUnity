# Breaking Objects

Hear an object hit a surface, break apart and scatter. Changing the surface changes both the first impact and the way the pieces bounce.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `BreakingObjects.unity` in the **Breaking Objects** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**Try it.** Choose **Glass → Wine Glass** under **Object**. Press **Tab** to edit **Surface**, choose **Stone → Marble Tile** and press **C**. Repeat with **Fabric → Heavy Carpet**. Listen for the shorter, softer bounces.

**Live tuning.** Edit the selected object or surface asset in the Inspector during Play Mode. Press **I** or **Space** to hear the change. Events already scheduled keep their original profiles. Marking the current object **Unbreakable** moves the selection to another breakable object if available.

## Controls & Presets

- **Object** is what breaks. The picker shows only breakable profiles. By default, water, rubber and granular materials are excluded, along with individual profiles marked `Unbreakable`.
- **Surface** is what the object hits and where the pieces land. All profiles are available here, including unbreakable ones. Only the object breaks. Press **Tab** to switch pickers. Selecting an object previews a break. Selecting a surface previews an intact hit.
- **I** plays an intact hit. **Space** breaks the object. **C** plays two hits followed by a break. **Multiple Breaks** spreads the selected number of breaks over **Duration**.
- **L** cycles through **Both**, **Object only** and **Surface only**. Even when you mute the surface, its hardness still affects the bounces.
- **Force** changes the blow. **Frangibility** changes how much the object fragments. On metal, try 0.5 for a bend and 1.2 for a break. Wood adds a row of creak controls.
- **Drop Height** changes how long the pieces fall. **Size Scale** changes the object's size and pitch. **Output Gain** adjusts the listening level.

## Try a break in Material Impacts 3D

1. Exit Play Mode and open `MaterialImpacts3D.unity` in the **Material Impacts** folder.
2. Enter Play Mode and press **3**. Listen for the bottle hitting the stone floor, the glass breaking and the pieces bouncing. The bottle disappears when it breaks.
3. Press **3** again to restore and drop the bottle, or **R** to reset all props.
4. To change how easily the bottle breaks, select **Physics Props → Glass Bottle** in the Hierarchy. It already has `ImpactSurface` and `BreakableSurface`. Raise **Break Speed Threshold** on `BreakableSurface` and repeat the drop. The floor only needs `ImpactSurface`.

## Use in Your Own Project

Try the [Breakable Object prefab](../README.md#start-with-the-3d-prefabs) for physics-driven breakage. In 2D, create one `ImpactPlayer` and call this method with an initialised, compiled `BreakingObjects.csd` generator. The first contact leaves the object intact. The second event breaks it half a second later. The game decides when the object breaks.

```csharp
static void Drop(ImpactPlayer player, CsoundUnity generator, ImpactBodyAsset bottle, ImpactBodyAsset floor)
{
    var body = bottle.Resolve();
    var surface = floor.Resolve();
    player.HitBeforeBreak(generator, body, surface, 0.3f);
    player.Fracture(generator, body, surface, 0.9f, heightM: 1.2f, delay: 0.5f);
}
```

### Build the 3D setup by hand

For a bottle falling onto a floor, set up three GameObjects in a scene with an Audio Listener.

| GameObject | Components | Setup |
| --- | --- | --- |
| **Audio engine** | `CsoundUnity` and `ImpactAudioEngine` | Assign `MaterialImpacts.csd` to **Csd Asset**. This one engine plays both impacts and fractures. |
| **Bottle** | Collider, Rigidbody, `ImpactSurface` and `BreakableSurface` | Put both scripts on the same GameObject as the Rigidbody. Enable gravity, turn off **Is Kinematic** and place the bottle above the floor. Assign a glass **Body Asset** on `ImpactSurface`. |
| **Floor** | Collider and `ImpactSurface` | Assign a stone **Body Asset**. Leave `BreakableSurface` off the floor so it stays intact. |

See the [3D impact setup](../Material%20Impacts/README.md) for the shared engine and body profiles.

- On the bottle's `BreakableSurface`, set **Break Speed Threshold** in metres per second. Enable **Use Integrity** for damage from repeated smaller hits.
- With **Detect Ground Below** enabled, the script looks for an `ImpactSurface` beneath the break point. A bottle struck from the side can drop pieces onto a carpet below. Assign **Floor Override** to choose a specific landing surface.
- From C#, call `BreakNow()` and then `ResetIntact()` on the bottle's `BreakableSurface`. Subscribe to `OnBroken` to add your own visual fragments.

## How It Works (`BreakingObjects.csd`)

The 2D panel uses the [shared impact profiles](../Material%20Impacts/README.md). The Inspector's material selectors expose all 13 engine models. The breakability filter applies to the panel's object picker. The supplied library has 43 choices for Object and 71 for Surface.

| Material Class | Fracture Behavior |
| --- | --- |
| **Glass & Ceramic** | Rayleigh onset click, stereo Poisson micro-grain dust cloud, coherent primary potsherds/shards, and 4-generation recursive Rayleigh-damped micro-splinters. |
| **Wood & Cardboard** | Fibrous grain split (`rspline` tear) + a cascade of cracks followed by tumbling pieces (`WoodImpact × Surface`). |
| **Stone & Granular** | Deep mineral shockwave + heavy stone blocks & gravel (`StoneImpact × Surface`). |
| **Metal** | Dual-mode via `Frangibility`: `< 0.75` bends a plate using two detuned `MetalImpact` responses in `FractureMetalPlate`; `>= 0.75` blends structural plate failure with bouncing metallic debris (`MetalImpact × Surface`). |
| **Plastic** | Sharp polymer whip snaps (`BipImpulse`) + tumbling hollow ABS shells. |
| **Ice** | Deep cold internal pressure cracks (`120–560 Hz`) + granular frost/slush crunch + dull viscoelastic ice chunks (`IceImpact × Surface`). |
| **Leather & Fabric** | Contact slap + sparse accelerating fibrous tear. |
| **Rubber & Water** | Pressurized elastic pop / fluid dispersion burst. |

### Signal flow

- Includes `Shared/UDOs/Fractures.udo` and reuses `Shared/UDOs/Impacts.udo` for the first contact and bouncing pieces. Each [material model](../Shared/UDOs/README.md) supplies its own fracture profile.
- The first blow uses the same object and surface profiles as the intact hit. `instr 22` handles bouncing pieces and further breakage. `FracturePieceImpact` uses the same contact model for the fragments and a lighter surface response.
- **Score entry points**: `instr 11` (intact two-body impact), `instr 20` (fracture), `instr 40` (compact event forwarded to `instr 20`), `instr 97` (reset).
- **Audio channels**: `break_1`..`break_8` (8 dry 3D buses).
- **Control & telemetry channels**: `materialA/B` (`0..12`), `pitchA/B`, `decayA/B`, `brightA/B`, `massA/B`, `hardA/B`, `grainA/B`, `levelA/B`, `force`, `frangibility`, `height`, `outputGain`, `listen` (`0/1/2`), triggers `break`, `testImpact`, `impactToBreak`, and read-only `activeVoices` (k-rate).

MIT-licensed. See [LICENSE.md](LICENSE.md).
