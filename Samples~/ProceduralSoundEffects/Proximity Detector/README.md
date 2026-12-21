# Proximity Detector

Move closer to a target to hear faster clicks. Each preset gives the sensor a different tone, rhythm and decay.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `ProximityDetector.unity` in the **Proximity Detector** folder and enter Play Mode.

**Try it.** Start with Geiger and drag towards **Near**. Leave the slider there and switch to Sonar to compare the sound.

## Controls & Presets

- **Far ↔ Near slider**: Drag towards **Near** to approach the target. Leave the slider in place while switching presets to compare timbre and cadence at the same distance. The waveform display shows the left channel of the stereo output.
- **H**: Hide or show the on-screen panel.

| Preset | What to listen for |
| --- | --- |
| **Geiger** | Dry, irregular ticks that stay distinct as they accelerate. |
| **Radar** | Evenly spaced pings with a longer ring. |
| **Sonar** | Slower, rounded pings with a longer ring; distance changes the ping spacing. |
| **Horror Sensor** | Low, slightly detuned tones that crowd together as the target approaches. |
| **Relay** | Dry, low mechanical ticks with an almost regular cadence. |
| **Alien Lock** | Fast, detuned metallic pulses that blend into a buzz up close. |

## Use in Your Own Project

Assign `ProximityDetector.csd` to a `CsoundUnity` component and disable the demo `ProximityDetector` script. Once `csound.IsInitialized && csound.HasCompiled`, set `value` to the distance divided by your maximum sensor range, clamped to 0–1.

```csharp
csound.SetChannel("distance", value); // 0 = contact, 1 = maximum sensor reach
```

Presets are stored as CsoundUnity preset assets in `Resources/Presets/` and save all detector settings independently of the live `distance` channel. You can also tune the sensor directly under **Control Channels** on the `CsoundUnity` component:

- **Detection range**: Normalized distance where pulses begin (beyond it, or at `1`, new clicks stop while active tails decay naturally).
- **Far rate / Near rate / Rate curve**: Pulse cadence at the boundary, at contact, and how steeply it accelerates (set both rates to `0` to mute).
- **Click tone / Click detune / Tail / interval / Timing jitter**: Set the base pitch, random pitch variation per click, ring length and timing irregularity. **Tail / interval** is a ratio. At 1, the requested ring lasts one click interval. Higher values allow overlap. The actual duration is limited to 1–260 ms.
- **Output gain (dB)**: Up to `+12 dB` before soft limiting (the 6 included presets use `+6 dB`).

## How It Works (`ProximityDetector.csd`)

- A smoothed `distance` channel drives `metro`, with timing jitter from `randomh`. Each tick sends a one-sample impulse into a `mode` resonator. Both outputs carry the same signal. Distance controls the timing. The preset sets the pitch and its random variation.
- The click's frequency and decay determine its `Q`, and event duration is rounded up to a control block so even a short click fires reliably across `ksmps` settings.
- With the voice cap disabled, 288 offline runs at a `90 Hz` near rate and a `2` tail ratio (`44.1`, `48`, and `96 kHz`, `ksmps` `16..128`) reached 5 simultaneous click voices at a fixed distance and 6 during distance changes. The shipped cap is **16 click voices**.

MIT-licensed. See [LICENSE.md](LICENSE.md).
