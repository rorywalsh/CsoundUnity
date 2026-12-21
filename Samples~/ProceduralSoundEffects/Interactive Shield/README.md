# Interactive Shield

The energy field absorbs part of each hit. The shield itself loses integrity and eventually breaks. You can recharge the field or repair the whole shield.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `InteractiveShield.unity` in the **Interactive Shield** folder and enter Play Mode. Press **F1** or click **? Guide** for tips. Hover over control labels for more detail.

**[WebGL](../README.md#webgl)** — The generators play directly, bypassing the Shield Bus.

**Try it.** Choose **Tidal Ward**, turn off **Auto-regen** and press **Space** several times. Watch the two bars fall. Hold **R** to recharge the field, then try **Shift + Space**. When the shield breaks, press **Esc** to repair it.

## Controls & Presets

- **`Space`**: **Hit** — strikes the shield, flares energy/elemental layers, and drains barrier & integrity.
- **`Shift + Space`**: **Heavy Hit**.
- **`D`**: **Discharge** — releases stored energy while the shield is intact and the meter is at least 8% full. An active aura also produces a burst.
- **Hold `R`**: **Hold Recharge** — charges the energy and elemental barrier at the preset's own charge rate.
- **`Backspace` / `Esc`**: **Repair** — restores shield integrity and starting energy.
- **Left / Right**: Browse the active preset filter (**`All · Medieval · Arcane · Elemental · Tactical · Sci-Fi`**). Click the selected preset again to restore its controls.
- **`H`**: Hide or show the panel.
- **Hit force** changes how hard you strike. **Field coupling** controls how strongly the energy layer reacts to a hit. Try a charged Sci-Fi shield and compare the two ends of the slider.
- **Continuous scale** changes the hum and the aura together. **Auto-regen** restores the field after a pause.

The filters group the 24 shields by theme. **Elemental** lists eight shields, but other categories can have an aura too. For example, **Iron Bulwark** uses Void Rift. The assigned presets and their mix levels determine which layers play. The primary body and optional second body form the shield. The striker is what hits it.

## Use in Your Own Project

### Connect your own game

Keep the configured generators and their input routes described below. Remove `InteractiveShield` from your copy and construct `new ShieldPlayer(impacts, breaking, energy, bus, elemental)` with the five `CsoundUnity` components. When `IsReadyForPreset` becomes true, call `SelectPreset(asset)` once. Keep calling `Tick` or `Follow` every frame, even when idle. After a preset switch the player holds each generator awake until its reset completes. Hits during that interval update damage immediately and play as soon as the generator confirms the reset. Selecting another preset discards any pending sounds from the previous one. If a generator fails to confirm within two seconds, its queued sounds are discarded and the Console names the CSD to check.

Choose one control path.

- **Your game owns damage.** Call `Follow(integrity, energy, charging)` every Update with both levels in the range 0–1. On a hit, call `PlayContact(force, fracture: false)`. For a break, call `PlayContact(force, fracture: true)` once before sending zero integrity. A later positive integrity restores the shield.
- **Use the example rules.** Call `Tick(rechargeHeld)` every Update. Trigger `Strike(force, heavy)`, `Discharge()` and `Repair()` from your input or gameplay. Read `Integrity`, `Energy` and `IsBroken` to update your visuals.

Call `Stop()` on disable, then select the asset again on reactivation. `SetMix(coupling, continuousScale)` adjusts how the layers interact and how loud the continuous layers sound together.

### Extend the demo catalog

1. Start with the configured shield scene. Duplicate a shield preset or choose **Create → CsoundUnity → Procedural SFX → Interactive Shield Preset**. Assign a shield body and a striker. To hear an aura, assign its preset and raise **Elemental Level** above zero.
2. Add the asset to **Presets** on `InteractiveShield`. If this list has no usable entries, the script loads assets from `Resources/ShieldPresets`.
3. Once the scene is ready, call `Strike(0.7f)` or `Strike(1f, true)`. Use `Discharge()` to empty the field, `Repair()` to reset the shield and `SelectPreset(index)` to switch shields.

## How It Works (`ShieldBus.csd`)

Four sound generators send stereo pairs to a fifth `CsoundUnity` instance through `AudioInputRoute`. The bus can use the impact signal to change the energy sound before the listener hears the mix.

| Generator | What it contributes | Bus input channels (zero-based) |
| --- | --- | --- |
| `MaterialImpacts.csd` | The hit | 0–1 |
| `BreakingObjects.csd` | The break | 2–3 |
| `EnergyCharge.csd` | Hum and discharge | 4–5 |
| `ElementalAura.csd` | Aura, surges and bursts | 6–7 |

On each generator, keep `CsoundUnity.mute = false` (so Csound continues performing and publishing `main_out_0/1`) and set `AudioSource.mute = true` to silence direct speaker monitoring.

The bus combines eight inputs into two outputs in five steps.

1. Per-preset loudness parity (`impactLevel`, `breakLevel`, `energyLevel`, `elementalLevel`, `dischargeGain`), with `continuousScale` moving the energy and elemental levels together so the preset's balance holds at every setting.
2. Low-integrity physical stress saturation & high-frequency crackle as `integrity → 0`.
3. Real-time **impact ↔ energy cross-modulation** (deflection flare).
4. Transient ducking on continuous beds, bypassed & boosted via `dischargeGate` during `Discharge` / barrier collapse / Elemental Burst.
5. A shared `SoftLimitPair` ceiling.

MIT-licensed. See [LICENSE.md](LICENSE.md).
