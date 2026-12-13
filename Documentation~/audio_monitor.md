## Audio Monitor ##

> **New in v4.0.0**

The Audio Monitor is a real-time visual display built into the CsoundUnity inspector. The views draw during **Play mode** and several can be shown at once.

<img src="images/audioMonitor.gif" alt="The Audio Monitor while a scene plays" width="700" height="886"/>

All five views on the same signal, left and right side by side.

Enable or disable each view independently using the toggles in the **Audio Monitor** section of the inspector. The toggles can be set outside Play mode too, so a scene can be prepared before running it.

The choice of views is a preference of the editor, not of the instance: it is shared by every CsoundUnity and kept across selection changes, domain reloads and Unity restarts. Turn the waveform on once and it stays on for whatever you select next — which is what comparing two instances needs. Nothing is written to the scene.

Enable **Update Output Buffer** in **Audio Monitor** on the component you want to inspect. The parent also exposes the same switch in Settings. On a parent,
the monitor shows every Csound output normalized by 0dbfs before Unity channel mapping, startup
fade and peak protection. Values can exceed ±1. A four-channel CSD still exposes four channels
on a stereo AudioSource. The child shows the signal it emits after its own gain and fade.

Read `OutputBlock` once on the main thread for matching samples and format.

```csharp
var block = csoundUnity.OutputBlock;
if (block.IsValid && block.Channels >= 2)
{
    for (int frame = 0; frame < block.Frames; frame++)
    {
        int offset = frame * block.Channels;
        float left = block.Samples[offset];
        float right = block.Samples[offset + 1];
        // Plot (left, right) as one point.
    }
}
```

The samples are borrowed. Copy them before editing, retaining across reads or sending to another
thread. Multiple callers can read the latest block. Polling can skip intermediate blocks.
While capture is off or waiting for the first block, `IsValid` is false and the `OutputBuffer`
shortcut returns an empty array. A captured block of silence is valid. For one output channel
you can also use `GetAudioChannelReader("main_out_0")` independently of this switch.

---

### Waveform ###

Displays the raw time-domain signal for each channel as a bar graph. A vertical slider on the right controls the amplitude zoom (1×–20×).

Channels are colour-coded: green for L (ch 0), blue for R (ch 1), and a fixed palette for additional channels.

---

### Spectrum ###

Displays the frequency content of each channel as a dB bar graph using an FFT.

- The **vertical slider** controls the dB floor (range: −20 dB to −140 dB)
- The **Max frequency** slider sets the upper limit for both spectral views. Drag left to focus on low frequencies
- dB grid lines and frequency labels are drawn automatically

---

### Spectrogram ###

A scrolling time–frequency plot using a logarithmic frequency scale. The colour scheme goes from black (silence) through blue/cyan/green/yellow to orange-red (loud).

- Shares **Max frequency** with Spectrum. The newest data appears on the right
- The **vertical slider** controls the dB sensitivity

---

### Lissajous ###

An X–Y phase plot between two channels, useful for checking stereo width and phase correlation. Displayed as a 120×120 square.

- The **zoom slider** below the square controls the display amplitude (1×–20×)
- When `nchnls > 2`, the **X / Y** menus let you choose which channels to plot

---

### Oscilloscope ###

A triggered oscilloscope that stabilises the waveform display. Unlike the Waveform view, the oscilloscope searches for a **rising zero-crossing** on the trigger channel before drawing, so periodic signals appear stationary.

- The **zoom slider** below the square controls amplitude zoom (1×–20×)
- **Trace** overlays all channels by default. Pick a channel to isolate it.
- **Trigger** selects the rising zero crossing independently. For example, trigger on L while inspecting R.
- **Frames** sets at most how much signal the trace covers, from 128 to 2048 samples, 512 by
  default. Half a DSP block is the ceiling, because the trigger needs signal before the span it
  draws. A repaint is handed the newest block, not every block, so the span searched for the edge
  is the run of blocks that arrived one after another: it grows when the inspector repaints faster
  than Csound produces blocks, and it is one block when it does not.

---

### DSP Load ###

When **Measure DSP Load** is enabled on a `CsoundUnity` component, a coloured bar and percentage are shown at the top of the inspector and inside the Audio Route Graph nodes. The colour transitions from green (< 50%) through yellow to red (> 80%).

---

### In the scene: AudioDisplay ###

**AudioDisplay** uses a LineRenderer in the scene and works in a build.

Add it to a GameObject with a `LineRenderer`. Choose **Source**, then **View** when more than one view is available.

| Source | Reads | View |
|---|---|---|
| Unity Audio Listener | channel 0 of the scene mix | Spectrum |
| Unity Audio Source | channel 0 of an AudioSource | Spectrum |
| Csound Output | interleaved Csound output | Waveform, Spectrum, Oscilloscope, Lissajous or Raw Interleaved |
| Csound Audio Channel | one published channel, including `main_out_N` | Waveform or Spectrum |
| Raw Samples (SetSamples) | samples passed to `SetSamples` | Waveform or Spectrum |

Select an AudioDisplay to see its outline and centre guides in the Scene view, even without audio.
**Frame Display** focuses the Scene view on that area. The Inspector shows the anchor and whether
the Line Renderer uses local or world coordinates. These guides do not appear in the Game view.

**Fit View** is off by default. A waveform normally uses **Offset Y** as its centre.
Enable **Fit View** to use the same bottom edge and height as the spectrum and give the
waveform its own **Display gain**, initially 1. This keeps the spectrum gain intact.
For example, Theremin uses a height of 8.08 and a bottom edge of 0. With Fit View on,
the waveform centre is 4.04. Display gain affects only the drawing. The scale stays fixed. Peaks outside
the display are drawn at the edges without changing the height of other samples or later blocks.
Lissajous clips each axis independently. A flat edge can result from display gain alone.
The underlying audio samples remain unchanged.

For a **mono waveform or spectrum**, select **Csound Audio Channel**, assign the instance and enter
`main_out_0` for the first output, `main_out_1` for the second, or a published orchestra channel.
This works with **Update Output Buffer** off. Each display reads the latest complete DSP block.
Main outputs are normalized by 0dbfs. Named orchestra channels retain their Csound scale.
Register dynamic channels with `AddAudioChannel` when the CSD parser cannot discover them.
The first reader enables snapshots of all published channels on that instance. Disabling the
display leaves channel publication active. For synchronized X/Y data use **Csound Output**.

**Csound Output needs Update Output Buffer** on in that instance's Settings, like the inspector
monitors. The view selects how the line is drawn. Channel indices start at zero.
`CurrentSamples` and `OnDataUpdated` keep the complete interleaved signal in every output view.

- **Spectrum** analyses only the selected channel.
- **Waveform** plots one selected channel across the full block.
- **Oscilloscope** plots at most **Frames** samples, 512 by default, and never more than half a
  DSP block. It draws from the newest rising zero crossing of the trigger channel within the run of
  blocks that reached the component one after another. A frame slower than the audio misses blocks,
  and what it misses is not drawn: the trace holds one block of signal, so a period longer than
  that half block leaves no edge to lock on and the trace free runs. With no crossing in that span it plots the newest frames. That
  history is what holds a low tone still, down to about 13 Hz. For several traces at once, give
  each display the **Csound Audio Channel** source with `main_out_0`, `main_out_1` and so on:
  each one then reads the stream at its own position.
- **Lissajous** plots the selected X and Y channels from each frame. **Offset** is the centre.
  Resizing expands both axes around it. Lissajous ignores **Fit View** and shares the fitted waveform gain.
- **Raw Interleaved** plots every value in memory order. Adjacent points can belong to
  different channels and produce a zigzag.

> **AudioSource mode does not see Csound.** Unity's `GetSpectrumData` reads the clip, not what
> `OnAudioFilterRead` wrote over it, so a CsoundUnity instance shows up as its carrier clip, or as
> silence. Choose **Csound Output** or **Csound Audio Channel** and set **View** to **Spectrum**.

Both Csound sources use a Hann window on the latest complete DSP block. **FFT Size Limit**
defaults to **Auto**, the largest power of two that fits in that block. A smaller limit uses
the newest samples. **Max Frequency (Hz)** zooms the horizontal axis. Zero shows the full
spectrum. The minimum span is one bin (Unity output sample rate divided by FFT size).
Changing the view leaves the time-domain data in `CurrentSamples` and `OnDataUpdated` intact.

The display box, the line width, the amplification and the response curve are all in the inspector.
For Csound and raw samples the FFT runs on the first frame with data and then once every **FFT Update Rate** frames, 4 by default, which is the knob to turn if a
scene draws several of these.

The prefab `CsoundUnity_SpectrumDisplay` is one already set up.

`OnDataUpdated` fires every frame with the array that was just drawn, for sending the same data on
to a shader or a second visualiser.
