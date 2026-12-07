# Proximity Detector

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `ProximityDetector.unity` in the **Proximity Detector** folder and enter Play Mode.

Drag from **Far** towards **Near** to approach the target. Leave the slider in place while switching presets to compare their timbre and cadence at the same distance. The waveform shows the left channel of the rendered stereo output. Press **H** to hide or show the panel.

| Preset | What to listen for |
| --- | --- |
| **Geiger** | Dry, irregular ticks that stay distinct as they accelerate. |
| **Radar** | Evenly spaced, higher-pitched pings with a short room tail. |
| **Sonar** | Slower, rounded pings with a wider stereo tail. Distance changes the spacing of the pings. |
| **Horror Sensor** | Low, slightly detuned tones that crowd together as the target approaches. |
| **Relay** | Dry, low mechanical ticks with an almost regular cadence. |
| **Alien Lock** | Fast, detuned metallic pulses that blend into a buzz up close. |

## Drive the detector from a game

Send normalized distance through `CsoundUnity.SetChannel("distance", value)`. Use 0 for contact and 1 for the end of the sensor's maximum reach. The sample controller owns that channel while enabled. Replace it with your own distance driver to connect the sound to a game object.

Under **Control Channels**, set **Detection range** to choose where detection starts within that normalized span. Beyond it, or at a distance of 1, new clicks stop immediately. Already triggered clicks and room reflections decay naturally. **Far rate** is the cadence at the detection boundary, and **Near rate** is the cadence at contact. The included presets start detecting after the first 2% of the slider and pulse roughly once per second near that boundary. **Rate curve** controls how late the cadence rises as you approach. Set both rates to zero to mute the clock.

**Click tone**, **Click detune**, and **Tail / interval** let you shape the clicks independently of their cadence. The tail ratio is a fraction of the nominal period, bounded to 1–260 ms. Above 1, adjacent clicks can overlap. **Timing jitter** varies the spacing around that nominal period. **Room send** adds stereo reverb.

**Output gain (dB)** adds up to 12 dB to the final stereo mix before soft peak limiting. Use it to match the detector to the rest of the scene. Each preset stores its own output gain. The six included presets use +6 dB.

## Synthesis

A smoothed distance drives `metro`, with timing jitter from `randomh`. Each tick launches an event with a one-sample impulse into a `mode` resonator. The click's frequency and decay determine its Q, and event duration is rounded up to a control block so even a short click can fire when `ksmps` changes.

With the cap disabled, 288 offline runs at a near rate of 90 Hz and a tail ratio of 2 reached five simultaneous click voices at a fixed distance and six during distance changes. The runs covered 44.1, 48 and 96 kHz, with `ksmps` from 16 to 128. The shipped cap is 16 click voices.

Presets are CsoundUnity preset assets in `Resources/Presets/`. They store the detector settings independently of the live distance channel.

The sample is MIT-licensed. See [LICENSE.md](LICENSE.md).
