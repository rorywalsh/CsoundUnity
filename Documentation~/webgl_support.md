## WebGL support ##

From version 3.5.0 experimental WebGL platform support was added.
There are some differences in the CsoundUnity API given the async context, and also some limitations.

> **Csound version:** WebGL uses **Csound 7** (`@csound/browser 7.0.0`). The bundle comes from the npm package and is embedded in `csound.jspre`.


### Silence with no error: the two causes

Neither of these prints anything that points at the cause, so they are worth reading before
anything else. The second one the package now handles for you.

#### Csound starts on the page's first gesture, and the package waits for it

A browser lets no page play sound before the user has interacted with it, and keeps its AudioContext
suspended until then. The package handles this for you: Csound compiles its csd, then holds its start
until the page gets a click, a tap or a key press, and starts there. The console says so:

```
[CsoundUnity] the browser allows no audio yet: Csound will start on the page's first click, tap or key press.
[CsoundUnity] audio context running, starting Csound
```

**There is nothing to switch on and no click to catch.** The scene runs from the first frame, Csound
included. `OnCsoundInitialized` fires when the start goes through, which on WebGL is after the
gesture, and every component that waits on `IsInitialized` waits with it.

To tell the user that a click is needed, read `IsWaitingForUserGesture`. It is true only while the
browser is withholding audio, and **always false on every other platform**, so a notice can be shown
without a platform check:

```csharp
void Update() => _notice.SetActive(_csound.IsWaitingForUserGesture);
```

The `WebGL/NativeAudioInputWebGL` sample does exactly this, with `WebGLAudioStartNotice`.

A microphone follows the same order. When the csd reads input, Csound opens the device inside its own
start, so the browser's permission prompt appears after the click and not before it.

A quick way to tell whether Csound is performing at all, without relying on hearing anything: give
the csd an instrument that prints on a timer, and start it from the score. `printks` only prints
while a performance is running.

```csound
instr 100
    printks "ALIVE t=%.1f\n", 1, times()
endin
```

```csound
i 100 0 z
```

#### Output: `-odac` is the default

On every other platform CsoundUnity sets `-n` itself and takes Csound's output from the spout, so
whatever the csd's `<CsOptions>` says about output is irrelevant. On WebGL CsoundUnity sets no
options of its own, so a csd that declares no output would open Csound's dummy interface and render
to a virtual `test.wav` that nobody can hear:

```
setting dummy interface
writing 1024-byte blks of shorts to test.wav (WAV)
```

**A csd that names no output now gets `-odac`**, and says so:

```
[CsoundUnity] the csd declares no output, defaulting to -odac
writing 512 sample blks of 64-bit floats to dac
```

It is a default, not an override. An option set before the csd is compiled takes precedence over
`<CsOptions>`, so a csd that deliberately renders to a file — `-o render.wav` — keeps doing it, and
nothing is added. A commented-out `-o` does not count as a declaration.

### Spatialization

Unity doesn't support the OnAudioFilterRead callback on the WebGL platform, so instead of writing and reading samples in that callback, we are creating Csound instances and sending their output directly to the speakers. 
To be able to spatialize the sources like regular AudioSources, we are sending info from Unity to Csound regarding the rotation and distance from the audio listener:

- azimuth: the horizontal rotation relative to the listener
- elevation: the vertical rotation relative to the listener
- rolloff: the volume by distance from the listener

These three names are written by CsoundUnity on every instance, every frame, for as long as the
instance lives. Use them for the position and nothing else: a csd that keeps something of its own
under one of those names finds it overwritten, with nothing on screen to say why.

In your csd you should use the received channel values to apply spatialization, using HRTF files.
You will need to add HRTF files (with the right sample rate) to your StreamingAssets folder: see the [Read files](webgl_support.md#read-files) section below.
 
**Declare two output channels.** `hrtfmove2` returns a pair, one signal per ear, and the difference
between the two is the whole of the effect. With `nchnls = 1` Csound keeps the left one, drops the
right, and says so in a single line that is easy to miss:

```
warning: Excess channels ignored
```

What is left still changes with direction, because one ear is filtered too, so it sounds like it
half works. It does not: what is missing is the difference between the ears, which is what places a
source left or right.

This Csound code shows how you should setup the output of your csd:
```csound
nchnls = 2 ; two ears, two channels

gS_HRTF_left   =           "hrtf-44100-left.dat" ; sr should match
gS_HRTF_right  =           "hrtf-44100-right.dat"
giSine ftgen       0, 0, 2^12, 10, 1

instr 1
	aSig oscili 0.8, 440, giSine ; test signal
	; -- apply binaural 3d processing --
	; azimuth (direction in the horizontal plane)
	kAz chnget "azimuth"
	; elevation (direction in the vertical plane)
	kElev chnget "elevation"
	; rolloff (volume by distance)
	kRoll chnget "rolloff"
	; apply hrtfmove2 opcode to audio source - create stereo ouput
	aLeft, aRight  hrtfmove2   aSig, kAz, kElev, gS_HRTF_left, gS_HRTF_right
	; audio to outputs
	outs        aLeft * kRoll, aRight * kRoll
endin
```

The rolloff value is evaluated using the 3D Sound Settings of the AudioSource, so you can tweak the curve there to achieve a different rolloff behaviour.

The above code will always listen for "azimuth", "elevation" and "rolloff" channels, but they're only set on the WebGL platform when running on the browser. 
So kAz, kElev and kRoll will be always 0 when running on the Unity editor.
This means you won't hear anything as the final output will be zeroed.
The CsoundUnity.Update method runs on WebGL only, and it is responsible for those channels being set.
To be able to test your sounds on the editor, you could add a Cabbage checkbox widget in your csd to toggle between the editor and the WebGL build:

`checkbox bounds(34, 30, 130, 54) channel("isWebGL") text("Is WebGL") value(1)`

so your full csd could look like this:

```csound
<Cabbage>
form caption("Binaural Test") size(400, 300), guiMode("queue"), pluginId("bin1")
checkbox bounds(34, 30, 130, 54) channel("isWebGL") text("Is WebGL") value(1) fontColour:1(0, 255, 0, 255) 
</Cabbage>
<CsoundSynthesizer>
<CsOptions>
-odac
</CsOptions>
<CsInstruments>

sr = 44100
ksmps = 32
nchnls = 2
0dbfs = 1

giSine          ftgen       0, 0, 2^12, 10, 1
giSquare        ftgen       0, 0, 2^12, 10, 1, 0, 1, 0             
giLFOShape      ftgen       0, 0, 131072, 19, 0.5,1,180,1 ; U-shape parabola\

gS_HRTF_left   =           "hrtf-44100-left.dat"
gS_HRTF_right  =           "hrtf-44100-right.dat"

instr 1

seed 0
ifreq random 40, 600
irate random 1, 10

kAz   init 0
kElev init 0
kRoll init 1
    
; create an audio signal
krate          oscil       irate,0.2,giLFOShape            ; rate of impulses
; amplitude envelope: a repeating pulse
kEnv           loopseg     krate,0, 0,0, 0.015,1, 0.05, 0
aSig           oscili kEnv, ifreq,giSquare                            

; get the isWebGL channel once (changing it at runtime will have no effect)
iWebGL chnget "isWebGL"

// default values when it's not webGL - i.e. the editor maybe?
// remember to set "isWebGL" channel from the host!
if iWebGL == 0 then
; no binaural 3d processing
    outs aSig, aSig
else
    ; -- apply binaural 3d processing --
    ; azimuth (direction in the horizontal plane)
    kAz chnget "azimuth"
    ; elevation (direction in the vertical plane)
    kElev chnget "elevation"
    ; rolloff (volume by distance)
    kRoll chnget "rolloff"

; apply hrtfmove2 opcode to audio source - create stereo ouput
aLeft, aRight  hrtfmove2   aSig, kAz, kElev, gS_HRTF_left, gS_HRTF_right
               outs        aLeft * kRoll, aRight * kRoll            ; audio to outputs
endif

endin

</CsInstruments>
<CsScore>
i 1 0 z ; instr 1 plays forever
</CsScore>
</CsoundSynthesizer>
;original example by Iain McCurdy
; tweaked for CsoundUnity - WebGL by gb

```
In the above example there's no binaural 3d processing when isWebGL is set to false in the CsoundUnity inspector, or its checkbox widget value  is set to 0.

### Supported API methods

- `SetChannel(string channel, MYFLT value)`
- `GetChannel(string channel, Action<MYFLT> callback)`
- `SendScoreEvent(string scoreEvent)` — send a score event (e.g. `"i 1 0 1"`)
- `SendMidiMessage(byte[] data)` — send a raw MIDI message to the Csound WASM instance (along with the convenience helpers `SendMidiNoteOn`, `SendMidiNoteOff`, `SendMidiControlChange`, and `SendMidiProgramChange`)

#### GetChannel

To retrieve a channel on WebGL, use the callback overload:

`CsoundUnity.GetChannel(string channel, Action<MYFLT> callback);`

On WebGL the call is asynchronous because it waits for the browser Promise to resolve. The same overload works on every platform (on native platforms it invokes the callback immediately), so you do not need platform `#if` guards:

```csharp
using Csound.Unity;

double _testChannel;

void Update()
{
    if (!csound || !csound.IsInitialized) return;
    csound.GetChannel("test", value => _testChannel = value);
}
```

#### Spatialization toggle

By default, `WebGLSpatialization` is enabled and sends `azimuth`, `elevation`, and `rolloff` once per frame whenever the source or `AudioListener` moves. Turn **WebGL Spatialization** off in the Inspector Settings foldout (or set `csound.WebGLSpatialization = false`) if your CSD does not use those channels or uses those names for something else.



### Audio input routing

**Audio Input Routes do nothing in a WebGL player.** A route copies a named audio channel of the
source into the spin buffer of the destination on the per block path, and in a browser Unity never
calls that path: Csound plays into the browser's own audio graph, and the `main_out_N` channels a
route usually reads are never created. The route list stays editable, so that one scene still builds
for every platform, and in a browser it is simply inactive.

To chain instruments in a browser, keep them in one csd and let them feed each other through named
channels, with `chnset` on one side and `chnget` on the other. Routing through the browser's audio
graph, which is where it belongs on this platform, is planned for a later version.

### MIDI input

CsoundUnity supports MIDI input on WebGL via the **Web MIDI API** (`navigator.requestMIDIAccess`).

Add a `CsoundUnityMidiInput` component to the same GameObject as `CsoundUnity`, exactly as on the
other platforms: on a WebGL build it uses `WebGLMidiReceiver` internally, connects every available
MIDI input device and forwards the messages to Csound's MIDI buffer, so the instruments that respond
to MIDI elsewhere work unchanged. Setup, the C# events and the Csound side are in
[MIDI Input](midi.md).

**Browser limitations:**
- Requires **HTTPS** — `requestMIDIAccess` is blocked on plain HTTP (`localhost` works for local testing).
- Supported on **Chrome and Edge** only. Firefox and Safari do not implement the Web MIDI API.

---

### Audio input

> **Simplest path (WebGL-only workflow):** Microphone input is supported out of the box if your CSD uses opcodes that grab audio input, like [`inch`](https://csound.com/docs/manual/inch.html) — there is no need to add any Unity component or use Unity's Microphone API. The Csound WASM bundle will call `getUserMedia` automatically when the instrument requests input.

`WebGLAudioInput` is an *optional* component that wraps that built-in behaviour behind the same `Open()`/`Close()` API, `IsOpen` property, and *Open On Initialized* toggle that `CsoundUnityNativeAudioInput` provides on native platforms. It is only needed if you want **`CsoundUnityAudioInputRouter`** to switch automatically between native and browser input in the same scene — useful when you develop with Editor + native audio and also publish a WebGL build.

#### Setup

Add a `WebGLAudioInput` component to the same GameObject as `CsoundUnity`. Enable **Open On Initialized** in the inspector to request microphone access automatically when Csound is ready, or call `Open()` from code.

The CSD must declare `nchnls_i ≥ 1`:

```csound
<CsInstruments>
sr     = 44100
ksmps  = 128
nchnls = 2
nchnls_i = 1   ; declare at least one input channel
0dbfs  = 1

instr 1
    aIn inch 1     ; read from browser microphone
    outs aIn, aIn
endin
</CsInstruments>
```

#### ⚠️ Two-channel limit (browser restriction)

All current browsers hard-cap `getUserMedia` audio constraints at **stereo (2 channels)**, regardless of the audio interface connected to the user's machine. Requesting more channels via `channelCount` is silently clamped to 2.

This means:
- `nchnls_i = 1` or `nchnls_i = 2` work as expected.
- `nchnls_i > 2` compiles and runs, but channels 3+ will always contain silence.
- **Multi-channel audio interfaces** (USB, FireWire, Thunderbolt, etc.) are not accessible via the Web Audio API — only the system default stereo pair is exposed, regardless of the hardware capabilities.

There is no workaround within the Web Audio standard. For multi-channel input, use [NativeAudioInput](native_audio_input.md) on desktop/mobile builds.

#### Serving over HTTPS

`getUserMedia` requires a **secure context**. Always serve your WebGL build over HTTPS (or `localhost` for local testing). On plain HTTP the microphone request will fail silently and `WebGLAudioInput.IsOpen` will remain false.

---

### Native audio input: Editor vs. WebGL build

When working on a project that targets WebGL, the Unity Build Settings platform is set to **WebGL**. In this configuration `UNITY_WEBGL` is defined — even inside the Editor. `CsoundUnityNativeAudioInput` detects this and routes correctly:

| Context | Component active |
|---|---|
| Editor (any build target) | `CsoundUnityNativeAudioInput` (native CoreAudio / WASAPI) |
| Standalone WebGL build | `WebGLAudioInput` (`getUserMedia`) |

Use **`CsoundUnityAudioInputRouter`** to automate this without any `#if` code in your scenes. Add all three components to the same GameObject:

1. `CsoundUnityNativeAudioInput` — configured for desktop/mobile
2. `WebGLAudioInput` — configured for browser
3. `CsoundUnityAudioInputRouter` — enables the correct one at runtime

`CsoundUnityAudioInputRouter` runs in `Awake` (execution order -50), enables the appropriate component for the current platform, and disables the other. The same scene therefore works in the Editor, in a standalone build, and in a WebGL build without any manual changes.

> **Editor note:** `CsoundUnityNativeAudioInput` is always used in the Unity Editor, regardless of the active Build Target — including when the target is WebGL. You can therefore test native audio input from the Editor even while iterating on a WebGL build.

<a name="read-files"></a>
### Read files

On WebGL, Csound can only read from the StreamingAssets folder, and **`Application.persistentDataPath`
cannot be used** — not even through `CopyFilesToPersistentDataPath`, which is the right answer on
every other platform.

The reason is worth knowing, because it also explains the rules below. A WebGL build runs **two
separate WASM modules**: Unity's, and Csound's. Each has its own Emscripten file system, and
neither can see the other's. `persistentDataPath` belongs to Unity's, mounted on the browser's
IndexedDB; Csound runs in a Worker and has no access to it.

CsoundUnity fills Csound's file system by **fetching each file over HTTP** and writing it in. That
is why a file has to be reachable at a URL — and in a build, `StreamingAssets` is the only folder
that stays on disk as a real served folder, while everything else is packed into the `.data` and
reachable only through Unity's own web requests.

Two consequences:

- the list of files has to be known **in advance**, because they are fetched when Csound is
  created. That is what the WebGL assets list is for;
- the path your csd uses must match where the file is **written inside Csound's file system**,
  which is not necessarily the URL it came from. A csd asking for `./sounds/kick.wav` will not
  find a file written as `./StreamingAssets/sounds/kick.wav`: either align the paths, or point
  `SFDIR` at the right folder.

#### How to create the list of files to be loaded in WebGL

First of all, place the files you want to load in the StreamingAssets folder. If you don't have any in your project, create one.
To specify the files you want to load for a specific Csound instance, go on the related CsoundUnity inspector, Settings, Csound Global Environment Folders and add a new setting pressing the + button in the bottom right corner.
Select WebGL, StreamingAssets, and eventually type a suffix.
If there are files in the chosen folder, you should see the WebGLFilesList variable (found on top of the CsoundUnity inspector) populate with the found files. You can remove the files you don't want that Csound instance to load selecting it and pressing the '-' button. 

Remember to add an environment setting for the platform you're developing with to point to the same folder you have selected above or it won't load the files when running on the editor.
