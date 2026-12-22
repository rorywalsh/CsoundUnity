## Getting Started ##

**GameObject > CsoundUnity > CsoundUnity** makes a ready GameObject in one step. The same menu
holds the CsoundUnity Child and, under **UI**, every widget.

To put it on a GameObject you already have, press **Add Component** in the inspector, search for
**CsoundUnity**, and pick it. Either way an **Audio Source** comes with it, since the component
requires one.

<img src="images/addCsoundUnityComponent.gif" alt="Add CsoundUnity component" width="900" height="1030"/>

Once the component has been added, assign a `.csd`: click the **Csd Asset** field and pick one, or drag the file in from your project assets. The list has a search box, and shows the folder a csd sits in when two of them share a name. The inspector reads the file straight away, and **Control Channels** fills with one row per widget the csd declares. When Play mode starts, Csound compiles the file and begins sending audio to the Audio Source — integrating seamlessly with Unity's spatial audio, mixer, and effects pipeline.

**You do not need to install Csound.** The package carries the Csound libraries for every platform
it supports, and runs them inside your game: there is nothing to install on the machine, and nothing
to keep running alongside Unity.

<img src="images/addCsoundFile.gif" alt="Assigning a csd fills the Control Channels" width="900" height="1120"/>

---

### Namespace ###

All CsoundUnity types live in the `Csound.Unity` namespace. Add the following using directive to any script that references CsoundUnity:

```csharp
using Csound.Unity;
```

---

### Waiting for initialisation ###

**When Csound is ready depends on the platform.** On every platform except WebGL, compilation happens
inside `Awake`, synchronously: by the time any other component's `Start` runs, Csound is up. On WebGL
the WASM bridge loads in the background and `IsInitialized` stays false for a while.

Checking `IsInitialized` before calling channel or score methods covers both, which is why it is the
pattern to use:

```csharp
using Csound.Unity;
using UnityEngine;

public class MyAudioController : MonoBehaviour
{
    private CsoundUnity _csound;

    void Start()
    {
        _csound = GetComponent<CsoundUnity>();
    }

    void Update()
    {
        if (!_csound.IsInitialized) return;
        _csound.SetChannel("gain", 0.5);
    }
}
```

Alternatively, subscribe to the `OnCsoundInitialized` event — see [Lifecycle API](lifecycle.md) for the full set of initialisation patterns.

---

### New in v4.0.0 ###

| New | Doc |
|---|---|
| Csound 7 on all platforms | [Supported Platforms](platforms.md) |
| IAudioGenerator audio path (Unity 6+) | [IAudioGenerator](iaudiogenerator.md) |
| RootOutput audio path (Unity 6+) | [RootOutput](root_output.md) |
| Native low-latency audio input (macOS, iOS, Android, Windows) | [Native Audio Input](native_audio_input.md) |
| MIDI input (CoreMIDI, WinMM, android.media.midi, Web MIDI) | [MIDI Input](midi.md) |
| UI components (Slider, Button, Toggle, XYPad, Keyboard, Meter, …) | [UI Components](ui_components.md) |
| Audio Input Routing and the Route Graph editor | [Audio Input Routing](audio_input_routing.md) |
| Timeline integration (score events, channel automation) | [Timelines](timelines.md) |
| MIDI file import and a piano roll | [Note sequences](note_sequences.md) |
| Adaptive music: sections, layers and stingers that follow the game | [Adaptive music](adaptive_music.md) |
| Lifecycle API (Initialize, Stop, Restart) | [Lifecycle API](lifecycle.md) |
| Audio Monitor in the inspector | [Audio Monitor](audio_monitor.md) |
| Doppler made in the orchestra, since Unity's cannot shift what Csound synthesises | [Doppler](doppler.md) |
| Audio Output Recorder, which writes what Unity plays into a WAV or an AIFF | [Audio Output Recorder](audio_output_recorder.md) |

Things that already existed and **changed** — namespaces, `mute`, combobox channel values, the
minimum Unity version — are in the [migration guide](migration_3_to_4.md).
[Presets](presets.md) are among them: they are not new, but how they are stored and applied is
different. The complete list of changes is in the
[CHANGELOG](https://github.com/rorywalsh/CsoundUnity/blob/master/CHANGELOG.md).
