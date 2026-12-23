## [Unreleased]

- [Fix] (alpha) A Timelines clip that lasts as long as the looping timeline, or longer, starts over at every loop, and `ClipEnded` reports it as `Loop`
- [Fix] (alpha) The extra p-fields of a Timelines clip reach the instrument, from `p5` on, in Swarm, Arpeggio, Euclidean, Stochastic and Chord, and the inspector shows them
- [Fix] A `chnset` audio channel is found when its source is an expression or a call, like `chnset (aL + aR) * 0.6, "echo"`, and can be routed. A control value stays one even when its function starts with an a, like `abs(kValue)`
- [Change] (alpha) `TableLoader` with **Force To Mono** on fills the table with the samples only. An interleaved table still starts with the number of channels
- [Fix] (alpha) Audio Route Graph: the help line of the toolbar is shown whole
- [Add] Timelines: a **Notes** mode plays a `CsoundUnityNoteSequence`, an asset with the notes and control curves of several parts, each with its own instrument. `SetSequence` moves a clip or a track on to another sequence at the next beat, bar or end of phrase
- [Add] *CsoundUnity > Import MIDI File...* turns one or more MIDI files into a note sequence, matches its parts to the instruments of the csd by name, keeps a drum track as one part with a sound for each key, and holds the notes for as long as the sustain pedal does
- [Add] *CsoundUnity > Piano Roll* writes and edits the notes, velocities and control curves of a sequence, also while it plays. What changes in Play Mode is a draft, to save to the asset or to drop
- [Add] Adaptive music: a `CsoundUnityAdaptiveMusic` asset holds the sections of a piece over one Timeline, the changes between them, and its parameters and stingers. `CsoundUnityAdaptiveMusicPlayer` plays it, and the game calls `RequestSection`, `SetParameter` and `PlayStinger`. Its inspector tries them in Play Mode

## [4.0.0-alpha.4] - 2026-12-21

- [Fix] The package declares the Unity modules it uses, so it compiles in a project that was built without them: audio, IMGUI, JSON serialize, UnityWebRequest with its audio handler, and Android JNI
- [Change] (alpha) Publishing a child's output block is opt-in: `CsoundUnityChild.updateOutputBuffer` gates `OutputBuffer` and `OutputBlock`, which stay empty while it is off, so an inspector that is not drawing them costs nothing
- [Add] A **Signal Scanner** sample: a tunable receiver and a directional antenna recover a voice from radio interference, with Unity sending `tuning` and `alignment` while the orchestra repeats grains of recent speech, flutters, mutes or squelches as reception weakens
- [Change] (alpha) **Show Unity Audio Meters** is a toggle that remembers its state, and Unity's VU and DSP time meters stay off until it is on, because they repaint the inspector continuously
- [Add] Named audio channels can be added and removed while the orchestra runs, and `CsoundUnityChild.SetAudioChannel(slot, name)` selects one by name: the slot keeps that name when earlier channels are removed, stays silent while it is absent, and takes the first block when it comes back
- [Fix] (alpha) Audio input routes: a destination the instance cannot write is refused and reported, the routing block covers whole ksmps periods, and a ksmps that does not divide the DSP buffer is reported
- [Fix] (alpha) FLooper sample: the flanger sounds, and no preset clips
- [Change] (alpha) The Csd Asset picker has a search field, and a csd whose name is not unique shows the folder it sits in
- [Fix] (alpha) Slider and Basic Timeline work with their category imported alone, and String Channels reports the waveform actually in use
- [Change] (alpha) The inspector oscilloscope reads a continuous history written as the audio is produced, so a tone whose period is longer than a DSP block holds still, Frames sets the span it draws, and a stop starts the history again
- [Change] (alpha) OutputBlock pairs interleaved samples with their format, all parent audio paths expose normalized Csound output, and AudioDisplay offers waveform, spectrum, oscilloscope, Lissajous and raw interleaved views. CsoundUnityAudioChannel reads mono DSP blocks including main_out_N.
- [Add] Procedural Sound Effects generates sounds in real time, from bow strings and material impacts to fractures, charges and spells. Interactive Shield routes four generators through a shared bus. Spell Forge mixes independent engines and its 3D arena shares spatial emitters across actors.
- [Fix] A visionOS build links: the visionOS folder holds libraries built for visionOS, where it held the iOS ones
- [Add] The low latency audio input plugin for visionOS, device and simulator
- [Add] An Apple build takes the libraries of the SDK selected in Player Settings, device or simulator
- [Change] The iOS libraries ship as a device archive and a simulator archive, in place of the XCFrameworks
- [Change] An iOS build requires iOS 15, a visionOS build visionOS 1.0
- [Add] A MIDI source connected after the scene starts is picked up, on macOS, iOS and visionOS
- [Fix] (alpha) A Cabbage 3 csd whose widget section is a JSON array, rather than an object, is read as Cabbage 3
- [Add] `MacroControl` maps one slider to several Csound widget channels with per-channel offsets and ranges. Energy Charge demonstrates how to recapture the slider reference after loading a preset.
- [Add] `#include` files (`.udo`, `.orc`, `.inc`) inside `<CsInstruments>` are resolved in the Editor, watched for changes, and expanded in memory so shared opcodes work across all platforms including Android and WebGL
- [Fix] On WebGL, `Stop()` tears down the Csound instance and asset URLs with colons load intact
- [Fix] (alpha) **Preset on start** applies in a WebGL build too
- [Fix] (alpha) CoreMIDI and WinMM input callbacks handle invalid packets, x86_64 alignment, and teardown safely
- [Fix] Native Csound string marshaling uses UTF-8 across channels, orchestras, score events, and environment paths
- [Change] MIDI input and dispatch queue value-type messages to avoid per-message heap allocations
- [Change] Android native libraries are stripped of debug symbols to reduce package size
- [Fix] (alpha) Native audio input synchronizes `Close()` with in-flight callbacks and drains input while paused
- [Fix] (alpha) `CsoundWorker` runs under IL2CPP and joins its performance thread before freeing native handles
- [Fix] `LogCsoundMessages()` drains the full Csound message buffer and teardown synchronizes with the audio thread
- [Fix] `CsoundUnityChild` recovers across disable, re-enable, and late parent initialization
- [Fix] (alpha) `AudioOutputRecorder` streams WAV and AIFF files in chunks and synchronizes stop with the audio callback
- [Fix] `WaveformDrawer` draws the full duration of stereo AudioClips
- [Fix] (alpha) `CsoundUnityDoppler` initializes when an AudioListener appears late
- [Fix] (alpha) Timelines format score events independently of the system locale and keep clip timing aligned
- [Fix] (alpha) Timelines assemblies compile only when `com.unity.timeline` is installed
- [Fix] The CSD parser tolerates malformed attributes and strips inline comments on `chnset` audio channels
- [Fix] (alpha) JSON export and clipboard operations destroy temporary preset objects
- [Fix] `CsoundFileWatcher` avoids reload race conditions
- [Change] Inspectors, Audio Monitor, and Timelines editors reduce per-frame overhead and throttle Play Mode repaints
- [Change] (alpha) A play mode transition with a CsoundUnity selected puts the inspector selection aside and back, so no component header is drawn for an object the transition destroyed
- [Add] (alpha) `CsoundUnityDoppler.Bind(host, prefix)` points an emitter at the instance and the channel prefix it drives, with no child audio source needed, and `Publish()` sends the channels at once from where the source is now, for one that has just been placed rather than moved: a pooled emitter parented onto a new owner, or a teleport. An orchestra that reads the propagation delay when a note starts would otherwise open the voice on the position the source had a frame earlier

## [4.0.0-alpha.3] - 2026-11-28

- [Fix] Timeline object lookups and sample serialization support Unity 6.6
- [Add] The sample materials work in both Built-in and URP
- [Add] Importing the Timelines samples offers to install Unity's Timeline package when the project does not have it
- [Add] Entering play mode in a project that uses only the new Input System logs once why the sample controls do not respond
- [Fix] The iOS Csound framework uses a unique asset GUID compatible with Unity Version Control
- [Fix] Bouncing Ball formats score-event numbers independently of the system locale
- [Add] TableLoader exposes OnTableLoaded with the table number after verified creation and sample copy; Partikkel 2 starts from this event
- [Add] `CsoundStart()` starts a compiled orchestra explicitly after reset
- [Change] `CsoundReset()` returns **`bool`**: false when the reset was refused, and the instance is left as it was
- [Change] `CompiledWithoutError()` and `HasCompiled` answer true only while the instance holds a compiled engine
- [Fix] Resetting a Csound instance keeps the host sample rate, ksmps, audio IO and message buffer
- [Fix] Resetting a Csound instance holds its audio callbacks silent while it runs, and refuses the reset when one of them does not leave in time. Audio resumes after explicit compilation and start
- [Change] `CsoundWorker.Reset()` answers false and names the way around it: the worker owns its performance thread, so another orchestra takes a new worker
- [Fix] WebGL compilation status reflects successful CSD initialization
- [Add] Engine Constants diagnostic scene with native output recording and WebGL limitation reporting
- [Fix] On WebGL the engine getters report the compiled sample rate, control rate, ksmps, channel counts, 0dbfs and version
- [Add] Table Copy Load diagnostic scene with baseline comparisons, queue saturation and per-block DSP timing peaks
- [Fix] The Voice Changer and Read Environment Paths sample scenes no longer log a parse error when Unity opens them
- [Change] Docs updated, with a new page for Wwise and FMOD users
- [Change] The API reference documents every public member of the runtime assemblies, with their parameters, return values and enum values
- [Add] **Preset on start** takes only a preset of the assigned csd, and the preset lists follow the same rule
- [Remove] `CsoundUnityPreset.csoundFileGUID` and the fourth argument of `CreatePreset`. The csd is matched by file name
- [Change] A global JSON preset is recognized by the `(GLOBAL)` suffix in its file name, not by the word "global" anywhere in its path
- [Add] Reassign one or more preset assets to another csd from the preset inspector. A preset can hold a reference to its csd asset, for the inspector only
- [Fix] Setting a preset from JSON returns the applied preset on success and null if the preset is rejected
- [Fix] Read string channels without assuming a fixed maximum string size
- [Add] Track the submission and completion of asynchronous table copies
- [Fix] Preserve the guard sample when copying into a Csound function table
- [Change] `CsoundUnityEncoder.Value` is now **`ChannelValue`**, the name the other widgets already use for the value that reaches Csound. `Value` is the UI side, which an encoder does not have
- [Remove] `CsoundUnitySlider.Active`. Starting and stopping an instrument belongs to the scene, and is one `SendScoreEvent` call
- [Change] Three sequencer setters say what they set: `SetScale`, `SetChordType` and `SetSwarmGrainDurationVariation`, in place of `SetScaleIndex`, `SetChordTypeIndex` and `SetSwarmNoteDurationVariation`
- [Remove] `CsoundUnityTimelineController.SetPatternBpm`. The BPM belongs to the clip, and `SetBpm` sets it
- [Fix] A `CsoundUnityDropdown` on a Cabbage 3 combobox counting from zero reports the value Csound received, instead of adding one to it
- [Fix] Csound's own cleanup no longer runs at process exit, where Unity has already taken down the scripting runtime
- [Change] The docs say that Audio Input Routes are inactive in a WebGL player, and what to do in a browser instead

## [4.0.0-alpha.2] - 2026-11-11

- [Fix] Trapped in Convert plays completed named-channel blocks instead of reading live buffers across instances. Its spectrum displays use independent readers, and missing blocks produce silence instead of repeating old audio.
- [Fix] Cabbage snapshots import every preset's final value, accept whitespace between entries, and parse numbers independently of the system language. Inspector import targets the current CSD and separates converted presets by CSD, with a configurable destination subfolder.
- [Fix] Overwriting a preset asset preserves its GUID and references from scenes and prefabs.
- [Fix] A short write to a named audio channel pads the rest of the block with silence instead of leaving the previous samples there.
- [Add] `GetAudioChannel(channel, dest)` reads a named audio channel into a caller buffer with no allocation; a destination shorter than ksmps is refused.
- [Add] `CarrierClip.Build(name)` creates a carrier clip filled with ones, matching Unity's output channels and sample rate.
- [Fix] File-copy retries and failures no longer report premature success or wait indefinitely after an error.
- [Fix] **MIDI input on macOS and iOS no longer drops messages that arrive together.** CoreMIDI puts several events into one packet when they share a timestamp, and everything past the first was thrown away without a word: measured on the IAC bus, that was 6.7% of the messages while playing at an ordinary rate and 23.5% under a stress run, which is why notes were left sounding
- [Fix] A MIDI message too long for the space left in Csound's buffer waits for the next callback instead of being cut in half. Only Android could send one long enough to hit it
- [Fix] On Windows a one byte MIDI message, a clock or an active sensing, no longer carries two bytes behind it. Many keyboards send an active sensing every 300 ms, and those two bytes were read as data belonging to the message before them
- [Fix] `GetTableSample` with a negative index answers 0, as documented, instead of reading the element in front of the table
- [Add] The function table API is documented, and the smoke test and a PlayMode test cover what the calls answer for a missing table, an index outside it and a source shorter than the table
- [Add] **Cabbage 3** csds, sample and checks: the widgets are a JSON object inside `<Cabbage>`, a widget can carry several channels, and a combobox counts its options from zero. Whatever the csd declares that this version does not act on is named, and Cabbage 2 csds are unchanged
- [Change] A csd's limitations are named once instead of on every reload. The file watcher calls the parser again on each save, so the same lines were printed each time a csd was touched with the scene open
- [Add] PVS channels, spectral processing sample and smoke checks.
- [Add] Audio array channels (`a[]`), sample and smoke checks.
- [Add] UTF-8 string array channels (`S[]`), sample and smoke checks.
- [Add] Native numeric array channels (`i[]`/`k[]`), sample and smoke checks.
- [Add] Timeline playback events for clips, notes and steps, with a visual sample.
- [Add] Experimental **Musical Transport** with a dedicated sample: advance the director with Master BPM for shared Pattern/Step BPM-step clips.
- [Add] **Shared tempo**: Master BPM on the controller, per-clip Tempo Scale and support for tempo automation.
- [Add] **Shared Beat Clock**: a common beat grid for Pattern/Step in BPM-step mode. Timeline duration stays in seconds; Precise keeps its existing limitations.
- [Add] **StepAndPatternTimeline_MasterClock** sample: tempo automation and sync across clips of different lengths.
- [Change] The Timeline components carry the package prefix: **CsoundUnityTimelineController**, **CsoundUnityTimelineStarter**. Scenes keep theirs, code has to be updated
- [Add] **Score State**: an asset holding what sequencer clips play, in every mode. A whole timeline from the controller inspector, one clip from its own, where it works as a preset
- [Add] Docs: a page each for the runtime sequencer panels and the sequencer presets in `timelines.md`
- [Fix] The Step and Pattern panels follow the Timeline when it rebuilds its graph, and a **Restore** button offers back what the rebuild discarded
- [Fix] A Pattern or Step clip no longer sends its cycle twice when the graph is rebuilt while it plays
- [Fix] A clip field a Timeline curve drives is no longer written back to the asset a frame late
- [Fix] A clip with an animated field no longer rebuilds the Timeline graph on every frame while it is selected in the Timeline window
- [Add] A sequencer clip carries a **clip id**, so a saved state finds its clip however the timeline is reordered or the clip renamed
- [Add] **CsoundUnityTimelineDebugMonitor**: an on-screen panel for a Timeline while it runs. It names the director, where the playhead is and how long the timeline lasts, then lists every Csound track with its channel and the clip under the playhead, and says which ones are muted, which have no CsoundUnity bound and which have one that never initialised
- [Add] **CsoundUnityDoppler**: Unity's Doppler cannot shift what Csound synthesises, since it works by resampling a clip, so this component sends the distance, the closing speed and a frequency ratio into channels and the orchestra makes the shift itself. With a delay line it also gets the propagation delay, which Unity never had
- [Fix] Docs: `dopplerLevel` is left alone in the CsoundUnityChild example. Unity's Doppler shifts a pitch by resampling an AudioClip, and CsoundUnity writes its audio in the filter callback, so the level does nothing to what Csound synthesises, on either audio path. With **Process Audio Clip** ON it does reach the clip going into Csound
- [Add] A **Doppler** sample: a sound that passes by, with the shift and the propagation delay made in the orchestra, and the preset synth behind it, so the same flyby can be an engine, an alarm or a wind storm, changed while it runs
- [Add] A **Diagnostics** sample: three scenes that report what the package is doing. One exercises the public API and prints what every method answered, one records where each Csound channel lands on the speakers, and one walks the listener past a sound with the Doppler level on a button
- [Add] **AudioOutputRecorder**: put it next to the AudioListener and it writes what Unity finally plays into a WAV or an AIFF, every channel of it, in a player too. It can ask the mixer for a wider speaker mode than the machine has, which is how a 5.1 mix is recorded on a stereo laptop, it reports the peak and the RMS of each channel by name, and it names the blocks that arrived late, which is the click you hear and cannot find in the file
- [Add] Sending MIDI to a csd that never asked Csound for a MIDI device prints a warning, once per instance. Csound collects what the host queues only when the csd has `-M` in its `<CsOptions>`, so without it every `SendMidiNoteOn` and the rest were queued and never read, with nothing to see and nothing to hear
- [Change] A Cabbage level meter is named by its orientation, **vmeter** or **hmeter**, and a horizontal prefab ships beside the vertical one. A csd that says `meter` is no longer recognised and has to be renamed
- [Change] The **Csd Asset** field's picker lists csd files only
- [Fix] **Create UI**, and the Generate UI of the Step and Pattern builders, give the scene an EventSystem when it has none, with the input module the project is set to. Without one the generated widgets are drawn and answer nothing
- [Fix] The **Step and Pattern** sample carries the UI its builders generate, so the scene plays as it opens
- [Add] **visionOS** among the platforms of the Csound Global Environment Folders
- [Update] **Csound 7.0.0** on every platform, visionOS included: the native libraries and the WebGL bundle are built from the 7.0.0 release, commit `c58f4de6`. The visionOS library is the iOS build, copied into its folder and untested on a headset
- [Change] Csound for Android carries libsndfile inside `libcsoundandroid.so`, along with FLAC, ogg, vorbis, opus, LAME, mpg123 and libsamplerate. The separate `libsndfile.so` is no longer shipped, which takes 4 to 6 MB off an APK for each ABI it builds
- [Add] **Scan On External Save**, in the inspector's Settings: reading a csd's channels means running it, and Csound can take the editor down from inside an orchestra that compiles, so a save made in another editor no longer has to start that. Assigning a csd and the refresh button still scan. Two scans never run at once either, whichever instance asked
- [Change] **Loud Volume Warning** guards all three audio paths and its threshold is now a ceiling: a sample louder than it, either way it swings, is clamped to it rather than silenced, so a runaway comes out as a clipped version of itself instead of a waveform full of holes. A sample that is not a number becomes silence whatever the threshold is set to. The warning names the instance and the level it reached, is printed on the main thread rather than from the audio callback, and the inspector shows it while it is happening, because a clamp sounds like a loud mix rather than like a fault
- [Fix] CsoundUnityChild maps its channels one to one to Unity's output on both of its paths: the speakers past its channel count are silent instead of repeating its last channel, and a spatialized component is placed as one point source. Its two paths used to disagree in every configuration, and a MONO component on IAudioGenerator with a spatialized AudioSource reached six times full scale on a 5.1 output
- [Change] A MONO CsoundUnityChild plays at the level the parent gives the same signal: the half-level gain is gone and it reaches every speaker. A project mixed against the old level plays louder, so turn that AudioSource's volume down
- [Fix] OnAudioFilterRead maps Csound's channels one to one to Unity's output, and a spatialized instance is placed as one point source: the speakers past `nchnls` no longer carry a copy of Csound's last channel, so a stereo orchestra behind the listener is heard with both of them
- [Change] An instance on RootOutput with `processClipAudio` enabled now falls back to `OnAudioFilterRead` and prints why, as IAudioGenerator already did. Clip audio is only read in that callback, and RootOutput skips it: the clip used to reach neither Csound nor a warning
- [Fix] A csd that declares no nchnls is treated as mono, which is what Csound does, instead of storing zero channels: the route graph and the audio route drawer had no output channels to offer for it
- [Add] A preset records the **asset GUID** of the csd it was saved from, so a preset meant for another csd with the same file name is refused instead of writing its values onto channels that mean something else. Presets saved before this, and csds loaded from a string, carry no GUID and are matched by name as before
- [Add] A preset's name can be edited from its inspector, and the asset is renamed with it. When the two have already drifted apart the inspector says so, and offers to settle it either way
- [Fix] A preset whose name carries folders, as in `Tests/testPreset`, is written: the folders are created instead of the save failing. The name stored in the preset is kept equal to the asset's own file name, including when the name is taken and the file becomes `_0`, so the two cannot drift apart
- [Add] Applying a preset whose values fall outside the range the csd declares now warns, naming every channel that is out. The values are applied as they are, because a preset carries what was saved: clamping it would alter that data, and lose it if the range widens again. Reported once per preset and channel, and the inspector marks those channels, warning that editing the field clamps the value and loses it
- [Add] `EnvType.CS_USER_PLUGINDIR` and `EnvType.CS_UDO_DIR`: where Csound looks for your own plugin opcodes and your UDOs, separately from the opcode directory the package sets for itself
- [Change] The Csound Test sample is now **Read Environment Paths**, under Environment: it lists the instance's own environment settings next to what Csound answers for each, in the scene and in the console. It carries no csd, because those paths come from the settings and not from an orchestra
- [Add] NativeAudioInput: the input device is chosen from the machine's own list, read in the inspector before play, with the system's own at the top and chosen by default, so a scene opens the microphone its user has selected. A position the list no longer reaches says so instead of resolving to whatever sits there
- [Add] NativeAudioInput: the device's sample rate is chosen from the rates it declares, with Follow Csound first; on Apple platforms the device is set to the one chosen and put back on close
- [Add] NativeAudioInput (Windows): the inputs past the stereo pair Windows exposes are reachable in exclusive mode. An interface that shows a 2-channel endpoint while granting 4 to the driver now reports 4 and opens them; shared mode still gets the engine's layout, and says so in the console
- [Add] CsoundUnityNativeAudioInputMonitor: the rates the open device declares, as a row that changes it while the scene plays (macOS)
- [Add] TableLoader sets the clip's own sample rate on a channel named `table<number>Rate`, so an orchestra can work out how long a table lasts instead of dividing by its own `sr`. A table carries no rate, so the two answers differ whenever the clip was not recorded at the project's rate: the Partikkel, AudioClip Reader and Simple Sequencer samples read the channel and now play at the pitch of the file
- [Add] Settings foldout: a ↺ beside Sample Rate (sr) reads the rate Unity is running at again and hands it to Csound. The number there is the running rate, which is what Csound is given, and not necessarily the one in Project Settings → Audio: that one takes effect when the audio system restarts
- [Change] NativeAudioInputManager is now **CsoundUnityNativeAudioInput**, and CsoundUnityNativeInputMonitor is **CsoundUnityNativeAudioInputMonitor**, matching CsoundUnityMidiInput. Scenes and prefabs keep their components, since Unity binds them by the file's GUID; code that names either type has to be updated
- [Add] SceneObjectUtils: `FindAny<T>()` and `FindAll<T>()`, the scene lookups through whichever call the running Unity offers
- [Change] Unity 6.4 imports the package without deprecation warnings; 2022.3 stays the minimum
- [Fix] Csound opens no audio device of its own, whatever a csd's CsOptions ask for. A csd carrying `-odac` was given a second device, unrelated to Unity's, whose driver then paced Csound from the audio thread; one asking for more channels than that device has failed to start altogether
- [Fix] A Csound session that compiles but fails to start says so in the console instead of passing in silence
- [Fix] A button channel no longer fires its instrument after Restart(). The csd zeroes the channel inside Csound, which the serialised copy never sees, so the stored 1 was poured back in on the next init
- [Fix] Csound no longer loads plugin opcodes from a Csound installed on the machine: on the editor and on desktop the search points at a folder that has none, and an opcode folder set in the Environment Settings is used instead when there is one. The channel scan in the inspector follows the same rule, so it sees what the running instance will see
- [Fix] WebGL: two CsoundUnity instances on one page each keep their own Csound, whichever order the two finish starting in, so a channel write lands on the instance that sent it
- [Fix] WebGL: a channel read the browser cannot answer, because the instance has not finished starting or because it threw, is answered all the same, so the next read of that channel goes out. The cached value is kept, and the name buffer every read allocates is released
- [Fix] Audio shared between instances is handed over whole: a slot carries no version stamp while it is being written, and a barrier on each side keeps the stamp and the samples in that order, so a consumer the producer has lapped mid-copy drops the block instead of delivering a mix of two. The ordering is what makes it hold on ARM, where the Android and iOS players run
- [Fix] MIDI on macOS, iOS and visionOS: **Include Only Sources Containing** is the whole decision while it holds anything, so a source named there is connected whatever **Exclude Sources Containing** says. With the default `IAC` exclusion in place, an IAC port is reached by naming it
- [Fix] WriteAudioFileUtils: a destination with no extension, with the WAV fallback on, is written to `name.wav`
- [Fix] The **TestWebGL** sample opens by saying that a browser holds all audio until the page is clicked, the Unity Audio Sources included, and that Csound is created on that click

## [4.0.0-alpha.1] - 2026-10-18

- [Add] Unity Timelines integration: Channel (Fixed/Random/RandomSmooth) and Score (Score/Swarm/Arpeggio/Euclidean/Stochastic/Chord/Pattern/Step) clips, CsoundUnityTimelineStarter
- [Add] Timeline Sequencer UI: runtime UGUI builders for Step and Pattern modes with chip navigation, per-step popup (note/vel/dur), randomize and named presets (SequencerPreset); CsoundUnityTimelineController exposes PlayableGraph traversal and a runtime BPM/step/pattern API
- [Add] Audio Input Routing: feed one CsoundUnity instance's audio into another's spin buffer, with cycle detection, mute toggle and per-route level. Each hop carries one DSP buffer of latency
- [Add] AudioRouteGraphWindow: interactive node/edge editor for the audio route graph across all scene instances
- [Add] IAudioGenerator audio path (Unity 6+): drives the AudioSource through CsoundUnity.Process with no carrier clip and constant latency. Opt-in; it adds a per-block `Configure` hook and a sample-accurate DSP clock on the audio thread
- [Add] RootOutput audio path (Unity 6+): writes Csound's output into Unity's main output, bypassing the AudioMixer and needing no AudioSource. Audio Output Path is its own inspector section
- [Add] Lifecycle API: initializeOnAwake toggle, Initialize(), Stop(), Restart()
- [Add] LoadCsdFromString: load a raw CSD from a string at runtime, with the string-based parsers ParseCsdString, ParseCsdStringForNchnls and ParseCsdStringForKsmps
- [Add] LoadCsdFromPath: load a CSD from a file at runtime. The synchronous overload takes filesystem paths and refuses StreamingAssets on Android and WebGL with an explicit error; the callback overload reads StreamingAssets and http/https URLs
- [Add] Cabbage widgets CsoundUnity cannot build a control for (listbox, gentable, signaldisplay, …) are warned about when the csd is assigned and listed above the Control Channels foldout
- [Add] CsoundUnityMidiInput: platform-agnostic MIDI input (macOS/iOS/visionOS CoreMIDI, Android android.media.midi API 23+, Windows WinMM — short messages only)
- [Add] Waveform, spectrum, spectrogram, oscilloscope and Lissajous monitors in the inspector, with zoom sliders; the selection persists across selections and restarts
- [Add] OutputBuffer and the OnCsoundPerformKsmps callback: OutputBuffer hands back a complete DSP block, safe to poll from the main thread at any rate, returning the previous block when no new one has been produced. CsoundUnityChild has its own OutputBuffer / OutputChannels, interleaved and in Unity's ±1 range — prefer them to namedAudioChannelData
- [Add] GetAudioChannelReader(channel): reads the audio a named channel publishes, one finished block at a time, from any thread. Each reader keeps its own position in the stream, so a meter, a visualiser and a gameplay script on the same channel all receive every block
- [Add] MusicUtils: scales, chords, arpeggios and Euclidean rhythms
- [Add] Utility scripts: AudioDisplay, FFTUtils, TableLoader, WriteAudioFileUtils, CopyFilesToPersistentDataPath, RemapUtils
- [Add] AudioSamplesUtils.Rms() and Peak()
- [Add] CsoundUnityVectorMorph: bilinear blending between four CsoundUnityPresets, with an interactive editor
- [Add] Copy / Paste of control channels through the system clipboard, from the Control Channels context menu or with CopyChannelsToClipboard() / PasteChannelsFromClipboard() at runtime. A clipboard snapshot and a .json preset use the same format; pasting from a different csd applies the channels whose names match and reports the rest
- [Add] UI components with prefabs: CsoundUnitySlider (hslider/vslider), CsoundUnityKnob (rslider), CsoundUnityEncoder (encoder), CsoundUnityButton, CsoundUnityToggle, CsoundUnityDropdown, CsoundUnityXYPad, CsoundUnityKeyboard, CsoundUnityLabel, CsoundUnityMeter, CsoundUnityNSlider, CsoundUnityPianoKey, CsoundUnityRangeSlider. They follow their channel while the scene runs, including when a preset is applied or channels are pasted
- [Add] UI auto-layout: **Create UI** and **Update UI** build a Canvas from Cabbage bounds; `CsoundUnityUISettings` maps widget types to prefabs and sets font scale
- [Add] NativeAudioInput: low-latency multichannel input through each platform's own API — CoreAudio/AUHAL, AudioUnit, AAudio exclusive (4 ms @ 48 kHz) and WASAPI. Captured frames reach Csound's spin buffer every ksmps, so `inch` reads them. Device, channel count and capture reserve size themselves, and every one of them can be pinned by hand
- [Add] WebGLAudioInput: routes the browser microphone (`getUserMedia`) into Csound behind the same Open/Close API as NativeAudioInputManager, up to 2 channels
- [Add] WebGLMidiReceiver, and CsoundUnityMidiInput on WebGL, through the Web MIDI API; needs HTTPS, Chrome or Edge
- [Add] CsoundUnityNativeInputMonitor: on-screen panel for a native input that stays silent — which device is open, whether anything is arriving, an input meter, and a device list that switches without leaving play mode. Needs no Canvas or EventSystem
- [Add] CsoundUnityAudioInputRouter: enables NativeAudioInputManager in the Editor and in standalone builds and WebGLAudioInput in WebGL builds, so one scene covers every target
- [Add] WebGL: CompileOrc, SendScoreEvent and SetStringChannel are implemented
- [Add] WebGL: `-odac` is set by default when the csd declares no output, `-iadc` when it declares input channels, and `-n` is dropped from the compiled copy so a csd written for the native input path also runs in the browser
- [Add] WebGL Spatialization, a per instance toggle: with it on, the position is sent to the csd as the channels azimuth, elevation and rolloff once a frame, which is how a source is placed where Csound plays through the browser rather than through Unity. Off for a csd that does not read them, or that uses those names for something else
- [Add] CsoundUnity.IsWaitingForUserGesture: true while a browser withholds audio until the page is clicked, false on every other platform, so a "click to start" notice needs no platform check
- [Add] WebGL docs: the user gesture Csound needs before it starts
- [Add] Cabbage parser: encoder widget (channel, increment, value, text/popupPrefix, and a warning when reading the initial value and step from `range()`) and form widget (size → canvas dimensions)
- [Add] Two-value Cabbage widgets — xypad, hrange and vrange — in the parser, the inspector, the preset editor, and in preset morphing and blending
- [Add] SampleInputSystemFixer: patches imported sample scenes for Unity's new Input System
- [Add] CSD refresh button and CREATE from template button in the inspector
- [Add] Many new samples across new and existing categories: Timelines, UI, Samplers, Collisions, Miscellaneous, Presets, Engines
- [Add] **GameObject > CsoundUnity** holds everything the package creates: the CsoundUnity and CsoundUnity Child objects, and the UI widgets below them
- [Add] **GameObject > CsoundUnity > UI** creates any of the UI widgets, making the Canvas and the EventSystem when the scene has none. A selected CsoundUnity gets the Canvas as its child, so the widget finds its instance without a field being assigned
- [Add] OnCsoundStopped and OnCsoundPerformanceFinished events
- [Add] pauseProcessing: silences the output and stops Csound performing, at no DSP cost. The score freezes, so clearing the flag resumes from where it stopped, and nothing is torn down
- [Add] `fadeInSeconds` on CsoundUnity and CsoundUnityChild ramps the output up from silence on start, masking the transient of chained sources. Honoured by every audio path, and 0 by default
- [Change] Minimum Unity version is 2022.3 LTS
- [Change] **mute means silence, not freeze.** The output is silenced while Csound keeps performing, so the score stays in time and unmuting drops back in on the beat; audio input routes, native audio input and clip audio keep flowing in. Use pauseProcessing to freeze instead
- [Change] **OnAudioFilterRead plays at full level.** The carrier clip matches the output width, so this path measures the same as the csd rendered outside Unity and the same as the other two paths. A project mixed against the old level plays 3 dB louder: turn the AudioSource volume down by 3 dB
- [Change] **The audio path of a component that has never been configured is OnAudioFilterRead**, on CsoundUnity and CsoundUnityChild alike, which covers 3.x scenes and components created at runtime with AddComponent. Both Unity 6 paths are one dropdown away
- [Change] **CsoundUnityChild no longer forces its AudioSource to 3D on every Play.** `spatialBlend`, `velocityUpdateMode` and `spatializePostEffects` are applied once, when the component is added or on `Init()` for a Child built by script, so later changes are honoured and 2D output is possible. A 3.x scene usually serialized `spatialBlend` 0, so those children now play 2D: set it back to 1
- [Change] **`CurrentPreset` returns the preset, not its name**, so the one picked in the inspector is applied again when Csound starts. The name is `CurrentPresetName`; a global preset sets only the name
- [Change] `CsoundUnityBridge.OnApplicationQuit()` is now `Destroy()`. Code calling `bridge.OnApplicationQuit()` must call `bridge.Destroy()`
- [Change] `EnvType` uses the Csound 7 names: `OPCODE7DIR`, `OPCODE7DIR64`, `CSOUND7RC`. Scenes and presets are unaffected, code naming a member is not
- [Update] **Csound 7.0** on macOS, Windows, iOS, Android and WebGL. visionOS stays on Csound 6
- [Update] CsoundCsharp.cs and CsoundUnityBridge.cs follow the Csound 7 API (breaking changes in csoundCreate, csoundCompileOrc, csoundCompileCSD, csoundEventString, csoundGetChannels and others)
- [Update] Inspector: sr/kr/ksmps redesigned with a single override toggle
- [Update] CsoundUnitySlider applies skew and increment from its ChannelController
- [Update] Presets: Load and Save folders default to a Presets folder beside the CSD, with a "Next to Csd" shortcut, "All To JSON" bulk convert, tooltips, and a list that shrinks to fit
- [Fix] WebGL: Csound holds its start until the page's first click, tap or key press. Starting into a suspended audio context made the start promise time out and resolve with no node, which left the instance mute and without a microphone for the whole session, and nothing retried it
- [Fix] WebGL: the control channels are set before the first performance pass, so an instrument that reads one at init time, as i-rate chnget does, sees the value the inspector holds instead of zero
- [Fix] WebGL: a file in the assets list that the server does not have is skipped with a warning. The failed request's error page used to be written under the name the csd expects, so the opcode reading it reported something unrelated instead of a missing file
- [Fix] WebGL sample: BinauralTest.csd glides the elevation and the rolloff it receives. A host sends them once a frame, and a gain applied in steps is zipper noise: small interruptions that sound like a fault in the audio path and are a missing line in the csd
- [Fix] WebGL sample: BinauralTest.csd declares two output channels. With one, Csound kept the left ear of the HRTF pair and dropped the right, saying so only as "Excess channels ignored": the sources still changed with direction, since one ear carries that too, but without the difference between the ears that places them left or right
- [Fix] Every teardown route frees the native Csound instance exactly once — Stop, OnDisable, OnDestroy, scene change and quit alike
- [Fix] Teardown shuts the bridge to the audio thread and waits for any in-flight callback to leave before freeing, on all three audio paths. A teardown asked for from inside an audio callback is refused with an explanation
- [Fix] The carrier AudioClip is stopped with the instance and paused while the component is disabled, on CsoundUnityChild too, and every path that returns without writing a block zeroes it: a stopped, finished or csd-less component no longer puts full-scale DC on the output
- [Fix] CsoundUnityChild reads the completed blocks its parent publishes at the end of each DSP period, so it cannot pick up a half-written block and falls silent when its parent stops
- [Fix] A change of audio device rebuilds the carrier AudioClip on CsoundUnity and CsoundUnityChild instead of leaving the instance silent. A device at a different sample rate is reported, and `Restart()` picks the new rate up
- [Fix] A change of DSP buffer size resizes the per-channel buffers, so routed destinations and CsoundUnityChild are no longer handed a short block padded with silence
- [Fix] With Domain Reload disabled a finished score no longer stays finished into the next Play session
- [Fix] The channel name→index map is rebuilt on demand, so SetChannel and GetChannelController keep working after a script recompile
- [Fix] An AudioClip assigned to the AudioSource while Process Audio Clip is off is ignored with a warning instead of being multiplied into Csound's output; turning Process Audio Clip on with no clip assigned warns as well
- [Fix] Selecting a CsoundUnityChild no longer logs NullReferenceException from Unity's built-in audio filter meter
- [Fix] Multi-object editing is disabled in the inspector, instead of overwriting every selected component with the first one's csd, score, settings and channel values
- [Fix] Applying a preset sets values only — the channel definition stays the csd's, and the preset carries the value plus the second value of an xypad or range widget
- [Fix] Presets: combobox channels apply the right option, and a saved preset's stale options no longer overwrite the current csd's. **A csd that added 1 to a combobox channel to work around the old behaviour has to drop that compensation**; the Dr B. Samplers csds are updated
- [Fix] Presets: AssetDatabase.ImportAsset crash on JSON save, null checks in SetPreset/UpdateAssignablePresets, "To JSON" saves alongside the SO asset by default, JSON list filtered to the current CSD
- [Fix] Presets: folder pickers keep the folder that was picked, open at the right one, and no longer clear it on cancel
- [Fix] Cabbage parser: caption/text truncation with several quoted attributes on one line, and whitespace before '(' not recognised
- [Fix] Cabbage parser: `_channelsIndexDict` index when a form widget is at position 0, and stale entries after a Domain Reload
- [Fix] Table API: `GetTableArgs` no longer frees memory owned by Csound and returns -1 for a table that does not exist; `TableCopyIn` no longer reads past the end of its buffer
- [Fix] CsoundFileWatcher handles atomic saves from modern editors
- [Fix] Hang on exit: an end-score event is sent before csoundDestroy, so indefinitely-running instruments stop cleanly
- [Fix] BasicMicrophoneAnalyzer sample: waits for `Microphone.GetPosition > 0` before `AudioSource.Play()` and uses `AudioSettings.outputSampleRate` as the capture rate, so the mic clip no longer produces zeros for the lifetime of the scene
- [Fix] Partikkel sample: the parameter cubes no longer log a MissingReferenceException every frame once the scene is left

## [3.5.2] - 2025-04-28

- [Fix] Version bump

## [3.5.1] - 2025-04-15

- [Add] Support for visionOS

## [3.5.0] - 2024-08-10

- [Add] WebGL support (experimental)
- [Add] Ability to set sampling rate and control rate
- [Fix] Got rid of null refs errors on editor when going into play mode

## [3.4.3] - 2024-04-26

- [Fix] Unity crash on macOS
- [Fix] Couldn't set a global preset in editor
- [Remove] Commented section when searching for new presets. Apparently useless, saving resources
- [Remove] Useless call to SaveAssets after creating a new preset
- [Fix] Avoid calling AssetDatabase.Refresh() when presets are saved

## [3.4.2] - 2024-01-20

- [Update] Android libraries to Csound 6.19 beta, to fix sound font issues

## [3.4.1] - 2023-10-21

This release is a collection of hot fixes made in the last year, some of those were already on the master branch for quite some time.

- [Fix] Android crash in Unity versions above 2021.3.27  
- [Fix] Unity Editor crashing on Windows if having a different version of Csound installed  
- [Fix] Apps targeting Android ARM7 devices now build and run correctly  
- [Fix] iOS builds correctly  
- [Fix] Drag&Drop issue on Windows editor  

## [3.4.0] - 2022-10-30

- added CsoundUnityPresets!
- added Plugin EnvironmentSetting to be able to LoadPlugins on Android
- added LoadPlugins method
- added the possibility to edit multiple CsoundUnity components at once
- added skew and increment to ChannelControllers for future implementation on Editor sliders
- added lots of utilities methods
- updated Csound libraries to Csound 6.18 (Silicon support for Mac!)
- updated GetSamples method to not require the origin
- updated Samples
- fix for CsoundUnityWatcher enabling CsoundUnity instance when it's disabled
- fix for comboboxes and controller text not being set

## [3.3.1] - 2022-04-11

- fix for LinkButton not available in Unity versions < 2021.1

## [3.3.0] - 2022-03-27

- added VU Meters to the inspector;
- better Environment Settings handling;

## [3.2.1] - 2022-03-06

- hotfixes for errors on import
- fix for links in github pages

## [3.2.0] - 2022-03-06

- added iOS support;
- updated Csound libs to version 6.17;
- added customizable EnvironmentSettings, to set Csound Environment Variables;
- added SFDIR sample;
- heavy cleaning;
- updated documentation with newest features;
- updated README;

## [3.1.1] - 2022-01-28

- updated changelog
- updated version in package.json

## [3.1.0] - 2022-01-27

- added support for Android x86_64;
- added dripwater sample;
- added Basic Collision sample;
- added Basic FM Synth sample;
- added first Table morphing sample;
- added Basic Microphone Analyzer scene;
- added Partikkel sample;
- added ProcessClipAudio sample;
- fix for crash in GetChannelList;
- fix for comboboxes channels not initialized correctly on Start;
- fix for CsoundUnity being null on CsoundUnityChild Awake;
- fix for namedAudioChannelData of CsoundUnityChild not initialized;
- fix to avoid setting a dummy clip when processClipAudio is selected;

## [3.0.1] - 2021-09-14

- Spatialization issue fix
- Some little changes in how CsoundUnityChild is initialized, to be able to create children from code
- Small editor fixes for Cabbage buttons
- Removed csd content from logs
- CsoundFileWatcher enabled by default

## [3.0.0] - 2021-05-03

## Release of version 3.0 ##

**Changes from 2.3**

**New Features**
- Restructured the code in the form of a Unity Package (https://docs.unity3d.com/Manual/PackagesList.html).
- Updated libraries to **Csound 6.15**.
- Implemented most of the Csound API.
- Several improvements of the Editor inspector: 
	- Now the changes made to the *Control Channels* found in the csd are correctly serialised and saved in the Scene, and are fully compatible with Unity Inspector presets.
	- Added Edit Csd Section, to be able to edit the csd from Unity, and save its content on disk.
	- Added Test Score Section, to be able to send score to Unity when testing in Editor.
	- Added **AudioChannels**: the csd file is scanned for *chnseta* opcodes, and the resulting Audio Channels can be seen in the inspector, and publicly accessed from a dictionary.
	- Added folded groups:
		- Settings
		- Edit Csd Section
		- Test Score Section
		- Control Channels
		- AudioChannels
- Added **CsoundUnityChild**, to be able to read audio from the AudioChannels of a CsoundUnity instance.
- Added **CsoundFileWatcher** to detect changes made by an external program to the csds used in the scene, and update them. Add *FILEWATCHER_ON* in your project *Scripting Define Symbols*.
- Added Android libraries, builds working on **Android 64bit**.
- Added an utility method to load samples from AudioClips (currently from Resources folder only).
- Added CreateTable methods, to be able to create Csound tables from float arrays.
- Added a toggle to show warnings and hard filtering output samples with values higher than a threshold.
- **Cabbage widgets**: Added support for *ComboBoxes*.
- Added IsInitialized property and OnCsoundInitialized event.
- Added PerformanceFinished property.
- Added Samples: *Csound Test*, *Basic Test*, *CsoundUnityChild Test*, *Simple Sequencer*, *AudioClip Reader*.
- Overriding the sample rate and control rate of the csd using Unity Audio Project Settings.
- Improved Logging.
- Updated **macOS library** to use a .bundle instead of a .framework, to be able to build for macOS straight out of the box.
- Totally removed the need to use the StreamingAssets folder to store csds, libraries and audio files, the csd is saved into the CsoundUnity instance as soon as it is dragged in the *Csd Asset* inspector field.
- Removed the overwriting of the *Path* variable of the operating system.

**Fixes**
- Crash on exit.
- Fixes for distorted audio output when reading mono files.
- Build/Editor *DLLNotFound* issues on macOS.

## [3.0.0] - 2020-04-07

Started development!
