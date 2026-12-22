## Audio Input Routing ##

> **New in v4.0.0**

Audio Input Routing lets you feed the audio output of one `CsoundUnity` instance directly into the spin buffer of another. This allows you to chain Csound instruments together — for example, routing an oscillator bank into a reverb or effects processor — without leaving the Csound/Unity audio graph.

Routes work with all three native audio paths: **OnAudioFilterRead**, **IAudioGenerator**, and **RootOutput**.

> **Not WebGL.** A route is applied on the per block path, and Unity never calls that path in a
> browser: there Csound plays into the browser's own audio graph. A scene built for WebGL keeps its
> routes in the inspector and the player ignores them. See
> [WebGL support](webgl_support.md#audio-input-routing) for what to do instead.

---

### Concepts ###

Each route is defined by:

| Field | Description |
|---|---|
| **Source** | The `CsoundUnity` instance producing audio |
| **Channel** | The named audio channel on the source (e.g. `main_out_0`, `audioL`) |
| **Dest Spin Channel** | The spin buffer index on the destination instance, counting from **0** |
| **Level** | A linear gain applied to the routed signal (0–2, default 1) |

### Where `main_out_N` comes from

The `main_out_0`, `main_out_1`, … channels offered as sources are not declared anywhere: there is
one per output channel of the source's orchestra, taken from its `nchnls`.

A csd that declares no `nchnls` has **one** of them, not none. That is what Csound does: an
orchestra without `nchnls` runs at 1 channel, and so does one that declares `nchnls = 0`. This
holds even for a csd that writes nothing to `out` and only publishes named channels with `chnset`:
its `main_out_0` exists and carries silence, so routing it is allowed and gives you exactly that.

The destination receives the mixed signal in its `<CsInstruments>` via `inch` or by reading `ain`
directly. **Dest Spin Channel counts from 0 and `inch` counts from 1**, so spin channel 0 is `inch 1`:

```csound
instr FxProcessor
    ain1 inch 1    ; spin channel 0
    ain2 inch 2    ; spin channel 1
    aWet reverb ain1 + ain2, 1.8
    outs aWet, aWet
endin
```

---

### Setting up routes in the inspector ###

1. Select the **destination** GameObject (the one receiving audio)
2. Expand **Audio Input Routes** in the CsoundUnity inspector
3. Press **+** to add a route
4. Set **Source**, **Channel**, **Dest Spin Channel**, and **Level**

<img src="images/audioInputRoutes.png" alt="Two audio input routes in the inspector" width="600" height="330"/>

Use the **Mute** toggle to silence all routes on a destination without removing them — useful for debugging.

#### Routing Buffer Size ####

The **Routing Buffer Size** popup controls how many frames of route mix are computed in one go (default: 512), and it is a **CPU setting, not a latency one**: the mix is recomputed once per routing block instead of once per ksmps, which at small ksmps is the difference between 44100 and 86 evaluations per second. It changes nothing about when audio arrives — the delay below is set by the DSP buffer. The size is raised to a whole number of `ksmps` periods, so a block boundary never cuts a period in half.

A `ksmps` that does not divide the DSP buffer is another matter: the last Csound period of each callback then reaches past the block the source has published, and the rest of that period reads silence on its routed spin channels. CsoundUnity reports it once per run. Pick a `ksmps` that divides the DSP buffer: Unity's buffer sizes are powers of two, so any power of two up to that size divides it. Check it against the buffer the project runs with, not against a round number.

---

### Audio Route Graph ###

Open the interactive route graph via **CsoundUnity → Audio Route Graph** or the **⬡** button in the inspector. The graph shows all `CsoundUnity` instances in the active scene as nodes, with edges representing active routes.

<img src="images/audioRouteGraph.png" alt="The Audio Route Graph window" width="1400" height="525"/>

*The `FM Audio Chain` sample: three instances, four routes, and the DSP load of each one while it
plays.*

<img src="images/audioRouteGraphConnect.gif" alt="Drawing a route from one instance to another" width="900" height="320"/>

*Drag from the green port of the source to the destination, then choose the channel.*

**Interactions:**

- **Drag** a node to reposition it
- **Click an edge** to select it — an info panel appears at the bottom with editable controls (channel, spin channel, level) and a **Remove** button
- **Drag from the output port** (right circle) of a node and **drop on another node** to create a new route via a configuration popup
- **Click a node** to select its GameObject in the inspector
- **Scroll wheel** or **middle-mouse drag** to pan the canvas
- **Auto Layout** button to reset node positions
- **Delete / Backspace** to remove a selected edge

Runtime DSP load bars are displayed inside each node when **Measure DSP Load** is enabled.

---

### Cycle detection ###

CsoundUnity automatically detects routing cycles (A → B → A) and prevents them by default. The `AddAudioInputRoute` method returns an `AudioRouteResult` value:

| Result | Meaning |
|---|---|
| `Added` | Route added, no cycle in the graph |
| `AddedWithCycle` | Route added over a cycle, because `forceConnection` was `true` |
| `RejectedCycle` | Route refused: it would close a feedback loop |
| `InvalidSource` | `source` was `null` |
| `AlreadyExists` | An identical route already exists (same source, channel and spin channel) |

To deliberately allow a cycle (e.g. for feedback effects), enable **Force** in the route popup or pass `forceConnection: true` in code.

---

### Latency and thread safety ###

A route always carries exactly **one DSP buffer** of latency: the source publishes each finished block, and the destination mixes the most recently published one.

This is deliberate. Unity does not define the order in which `OnAudioFilterRead` runs across AudioSources, so a destination cannot know whether its source has already produced the current block. Reading the source's live buffer would mean sometimes mixing a block that is only half written — audible as intermittent clicks, and on 32-bit ARM builds as torn samples. Publishing a completed snapshot trades a fixed, predictable delay for a signal that is always intact.

The buffer that matters here is Unity's **DSP buffer**, not Routing Buffer Size: the source publishes once per DSP block, when that block is finished. At a 512-frame DSP buffer and 48 kHz that is about 11 ms per hop, so three instances in a row, which is two hops, add about 21 ms. Lower it in **Project Settings → Audio → DSP Buffer Size** and the per-hop cost falls proportionally.

A source that is muted, paused, or whose performance has finished, publishes silence — its destinations will not repeat the last block it produced.

---

### Silencing an instance: which switch to use ###

Four different things can stop an instance from being heard, and they do **not** behave the same way once that instance is part of a routing graph.

| | Own output | Csound keeps performing | Routed destinations receive | On return |
|---|---|---|---|---|
| `AudioSource.mute` | silent¹ | yes | **the signal, at full level** | — |
| `mute` | silent | yes | silence | back in time |
| `pauseProcessing` | silent | **no** | silence | resumes where it stopped |
| `Stop()` / GameObject disabled | silent | no | silence | must be reinitialised |

¹ `AudioSource.mute` has no effect on the **RootOutput** audio path, which writes to Unity's main output and does not use an AudioSource at all.

The distinction that matters most in a chain: **`AudioSource.mute` is a monitor mute.** It stops you hearing an instance locally while it carries on feeding everything routed from it — useful for auditioning one stage of a chain. `mute` is a channel mute: the signal stops at the source, and everything downstream goes quiet with it.

`mute` keeps Csound performing, so the score advances while silenced and unmuting drops back in on the beat. Input keeps flowing in too — audio input routes, native audio input and clip audio all continue to reach Csound, so effects fed by them stay warm. Use `pauseProcessing` when you want the DSP cost gone as well: it freezes the score, so clearing it resumes from exactly the point it stopped. Unlike disabling the GameObject, nothing is torn down and resuming is immediate.

---

### Code API ###

```csharp
// Add a route from 'source' to 'dest'
var result = dest.AddAudioInputRoute(
    source,
    sourceChannelName: "main_out_0",
    destSpinChannel:   0,
    level:             1f,
    forceConnection:   false);

Debug.Log(result); // Added, AddedWithCycle, RejectedCycle, InvalidSource, AlreadyExists, InvalidDestination

// Remove route at index 0
dest.RemoveAudioInputRoute(0);

// Mute / unmute all routes
dest.muteAudioInputRoutes = true;

// Check for a cycle
bool wouldCycle = dest.WouldCreateCircle(source);
```

---

### Example: reverb send ###

**Oscillators.csd** (source) writes to its main output — CsoundUnity publishes `main_out_0` and `main_out_1` automatically from `outs`:

```csound
<CsInstruments>
nchnls = 2
0dbfs  = 1

instr Osc
    aL oscili 0.3, 440
    aR oscili 0.3, 660
    outs aL, aR
endin
</CsInstruments>
```

**Reverb.csd** (destination) reads from spin channels 0 and 1:

```csound
<CsInstruments>
nchnls = 2
0dbfs  = 1

instr FxReverb
    aInL inch 1
    aInR inch 2
    aWetL, aWetR reverbsc aInL, aInR, 0.85, 8000
    outs aWetL, aWetR
endin
</CsInstruments>
```

In the inspector, add routes on the Reverb component:
- Source: `Oscillators`, Channel: `main_out_0`, Dest Spin Channel: `0`
- Source: `Oscillators`, Channel: `main_out_1`, Dest Spin Channel: `1`

---

### Several sources into one bus ###

A destination has as many spin channels as its own `nchnls_i`, so a bus gathering four stereo
engines declares `nchnls_i = 8` and reads them with `inch 1` to `inch 8`. Each source contributes
two routes, `main_out_0` and `main_out_1`, landing on a pair of spin channels of its own, and the
bus is then free to do what no single engine can: hold the loudness of each one to the same
reference, duck a continuous bed when another source sends a transient, or let one modulate
another.

The sources stay audible to Csound and silent to the speakers, which is `CsoundUnity.mute = false`
with `AudioSource.mute = true`. See **Silencing an instance: which switch to use** above.

The **Audio Routing** samples are the minimal cases: `Basic Chain` with one route, `FM Audio Chain`
with four over three instances. In **Procedural Sound Effects**, `Interactive Shield` does the eight
into two fan-in, gathering four independent engines so that its bus can ring modulate the impacts
with the energy layer and duck both continuous beds under a transient. See [Samples](samples.md).

When engines only need to be heard together, let Unity mix them at their own levels.
`Spell Forge` and `Spell Forge 3D` use an `AudioReverbFilter` on the listener for room acoustics.
In the 3D arena, Unity positions each emitter before mixing. Summing all voices into a single
stereo bus first would lose those separate positions.
