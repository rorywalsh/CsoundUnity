## MIDI Input ##

> **New in v4.0.0**

CsoundUnity provides platform-agnostic MIDI input via the `CsoundUnityMidiInput` component. It selects the appropriate native backend automatically based on the target platform.

### Supported platforms ###

| Platform | Backend |
|---|---|
| macOS | CoreMIDI |
| iOS / visionOS | CoreMIDI |
| Android (API 23+) | android.media.midi |
| Windows | WinMM (short MIDI messages; SysEx not currently supported) |
| WebGL | Web MIDI API (Chrome / Edge only) |

### Setup ###

Add a `CsoundUnityMidiInput` component to the same GameObject as your `CsoundUnity` instance. The component will automatically forward MIDI messages to Csound's MIDI input buffer.

No additional configuration is required on macOS, iOS, visionOS or Windows. On Android, MIDI permission is requested automatically at runtime; on WebGL the browser asks for access the first time, and the requirements are below.

#### Several instances on Android and WebGL

On these two platforms the backend delivers messages with `UnitySendMessage`, which addresses a
**GameObject by name**. Two GameObjects with the same name are indistinguishable to it, and every
message goes to whichever one Unity finds first — so a second instance named the same as the first
receives nothing. Duplicating a GameObject is safe, since Unity names the copy "Name (1)", but this
bites as soon as the copies are renamed back or built by script.

Give each GameObject carrying a `CsoundUnityMidiInput` a distinct name. The other backends
(CoreMIDI, WinMM) address the receiver directly and are not affected.

#### WebGL — Web MIDI API

On WebGL builds `CsoundUnityMidiInput` uses `WebGLMidiReceiver` internally, which calls `navigator.requestMIDIAccess()` to connect all available MIDI input devices and forward incoming messages to Csound's MIDI buffer.

**Browser requirements:**
- Requires **HTTPS** — `requestMIDIAccess` is blocked on plain HTTP (`localhost` works for local testing).
- Supported on **Chrome and Edge** only. Firefox and Safari do not implement the Web MIDI API.

No extra setup is needed in the inspector — attach `CsoundUnityMidiInput` exactly as on other platforms.

### Choosing which MIDI sources to connect ###

On macOS, iOS, visionOS and Windows the component connects to every MIDI source it finds. Two
inspector fields narrow that down, matching substrings case-insensitively:

| Field | Effect |
|---|---|
| **Include Only Sources Containing** | when non-empty, only sources whose name contains one of these strings are connected |
| **Exclude Sources Containing** | sources whose name contains one of these strings are ignored |

<img src="images/midiInput.png" alt="The Midi Input inspector with two excluded sources" width="600" height="249"/>

*The `Basic MIDI` sample, which leaves out `Port 2` as well.*

Include takes priority: while it is non-empty, Exclude is not consulted. **Exclude defaults to
`IAC`**, so the macOS IAC Driver ports are left alone unless you clear the field. Include is the one
to use with a keyboard that exposes several ports — `Port 1` connects only the first.

Both are also properties, `IncludeOnlySourcesContaining` and `ExcludeSourcesContaining`. Changing
them at runtime applies at the next call to `RestartMidiInput()`.

Android and WebGL connect every available device; these two fields do not apply there.

### A device connected after the scene starts ###

| Platform | Picked up |
|---|---|
| macOS, iOS, visionOS | yes: CoreMIDI reports the change and the sources are scanned again |
| WebGL | yes: through the Web MIDI `statechange` event |
| Windows | no: the devices are the ones WinMM listed when the port opened |
| Android | no: the devices are the ones MidiManager listed when the plugin opened |

`RestartMidiInput()` builds the receiver again and so enumerates again, on every platform. A scene
that has to pick up a keyboard on Windows or Android can call it, from a button or when the player
asks for it.

### Using MIDI in Csound ###

Once `CsoundUnityMidiInput` is attached, MIDI data is available to Csound instruments using standard MIDI opcodes:

```csound
<CsOptions>
-+rtmidi=null -M0
</CsOptions>
<CsInstruments>
ksmps = 32
nchnls = 2
0dbfs  = 1

instr 1   ; triggered by MIDI note-on on channel 1
    iFreq cpsmidi
    iAmp  ampmidi 0.5
    aOut  oscili iAmp, iFreq
    outs  aOut, aOut
endin
</CsInstruments>
<CsScore>
f0 z
</CsScore>
```

### MIDI channel and instrument mapping ###

Csound's standard instrument-to-MIDI-channel mapping applies. Use the `-M` flag in `<CsOptions>` and assign instruments to MIDI channels with `massign`. Without that flag Csound never collects what the host sends, so `SendMidiNoteOn` and the rest are queued and never read: the first time one of them is called on such a csd, the console warns and gives the line to add.

```csound
<CsOptions>
-+rtmidi=null -M0
</CsOptions>
<CsInstruments>
massign 1, 1   ; MIDI channel 1 → instrument 1
massign 2, 2   ; MIDI channel 2 → instrument 2
</CsInstruments>
```

### Reacting to MIDI in C# ###

While it forwards messages to Csound, `CsoundUnityMidiInput` raises four events. The MIDI channel is
1-based, as in Csound:

| Event | Arguments |
|---|---|
| `NoteOn` | channel, note, velocity |
| `NoteOff` | channel, note, velocity |
| `ControlChange` | channel, controller, value |
| `ProgramChange` | channel, program |

A Note On with velocity 0 raises `NoteOff`.

```csharp
var midi = GetComponent<CsoundUnityMidiInput>();
midi.ControlChange += (channel, controller, value) => _targetVolume = value / 127f;
```

**On macOS, iOS, visionOS and Windows the handlers run on the platform MIDI thread**, where the Unity
API is not available: store the value and read it from `Update()`. On Android and WebGL the messages
arrive on the main thread.

### Sending MIDI from Unity ###

You can also send MIDI messages programmatically from C# using `CsoundUnity.SendMidiNoteOn`, `SendMidiNoteOff`, `SendMidiControlChange`, and `SendMidiProgramChange`:

```csharp
csound.SendMidiNoteOn(channel: 1, note: 60, velocity: 100);
csound.SendMidiNoteOff(channel: 1, note: 60, velocity: 0);
csound.SendMidiControlChange(channel: 1, controller: 7, value: 100);
csound.SendMidiProgramChange(channel: 1, program: 0);
```
