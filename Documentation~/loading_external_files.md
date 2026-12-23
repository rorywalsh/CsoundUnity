## Loading external files in CsoundUnity

Csound can read many kinds of external resources at runtime — audio
files, sound fonts, plain text data, opcode plugins, and more. This
page covers how to make them reachable to Csound from a Unity project,
and the trade-offs between the available delivery mechanisms.

The mechanisms that physically deliver files to a location Csound can
open — using the `CopyFilesToPersistentDataPath` component, setting environment variables, etc. —
are documented in [Environment Variables](environment_variables.md);
this page focuses on the file-loading workflow and the trade-offs
between the available approaches.

---

## File types

### Audio files

Format support depends on the opcode you use:

- `diskin`, `diskin2`, `soundin`, and `GEN01` read audio through the
  [libsndfile](https://libsndfile.github.io/libsndfile/) library, which
  supports WAV, AIFF, AU/SND, RAW, FLAC, and Ogg Vorbis — plus MP3
  since libsndfile 1.1.0.
- `mp3in` uses a dedicated MP3 decoder and reads only MP3 files
  (mono or stereo).

For format-specific behaviour and limits, see the
[Csound manual](https://csound.com/docs/manual/index.html) entry for
each opcode below.

Csound-side loaders:

| Opcode | Auto-resamples to orchestra `sr` | Notes |
|---|---|---|
| `diskin2` (default `iwsize=4`) | Yes | Recommended for general playback |
| `diskin2` with `iwsize=1` | No | Faster but file plays at wrong pitch when its sr differs |
| `diskin` | No | Older / simpler; same pitch issue |
| `mp3in` | Yes | Mono / stereo MP3; carries its own sr in the bitstream |
| `soundin` | No | Streaming reader |
| `GEN01` (score `f` statement) | No | Loads the file into an ftable as raw samples |

CsoundUnity also offers a managed-side path: read the AudioClip in C#,
push the samples into a Csound function table, and read with `tab` /
`table` opcodes. Useful when the audio is already a Unity asset.

→ See [Sample rate considerations](#sample-rate-considerations) below
for what happens when the file sample rate differs from Csound's `sr`.

### Sound fonts (`.sf2`)

Loaded with the soundfont opcode family (`sfload`, `sfilist`, `sfinstr`,
`sfplay`, `sfplay3`, ...) — see the
[Csound manual](https://csound.com/docs/manual/SiggenSample.html) for the
full opcode reference.

Sound fonts are typically located via the `SFDIR` environment variable.
See the **Environment / SFDIR** sample for a complete working example.

### Plain text / data files

Generic data can be read with `GEN23` (text → ftable) and the file I/O
opcodes (`fout`, `fin`, `fink`, `fini`, `fiopen`, ...). Useful for
loading parameter sets, mapping tables, or analysis data.

### Csound opcode plugins (`.dll` / `.dylib` / `.so`)

Compiled libraries that add extra opcodes to Csound. Csound auto-loads
every plugin found in the directory pointed to by the `OPCODE7DIR64`
environment variable at startup.

The way to ship these libraries with a Unity project depends on the
platform:

- **Desktop (Windows / macOS)**: include the plugin libraries in your
  Unity project (e.g. via `CopyFilesToPersistentDataPath`) and point
  `OPCODE7DIR64` at the destination folder.
- **Mobile (Android, iOS)**: place the platform-specific native
  libraries (`.so` / `.dylib`) under `Plugins/<Platform>/<arch>/` in
  your Unity project. Unity bundles them into the build's native
  library directory automatically. Csound finds them at runtime via
  the dedicated `Plugins` base folder option in CsoundUnity's
  Environment Variables settings.

See the [Csound plugins manual](https://csound.com/docs/manual/CommandEnvironment.html)
for the loader details, [Environment Variables](environment_variables.md)
for the per-platform setup in CsoundUnity, and the **Environment /
Load Plugins** sample for a working configuration.

---

## Where Unity stores files

Unity offers two folders that matter for runtime file access. Each one
behaves differently, and the difference dictates which delivery
mechanism you need to use.

### `Resources/`

Files placed in any `Resources/` folder go through Unity's **asset
pipeline**. Unity tries to import each file as a recognised asset:

- `.wav` / `.aif` / `.mp3` / `.ogg` / ... → `AudioClip`
- `.txt` / `.json` / `.bytes` → `TextAsset`
- `.png` / `.jpg` → `Texture2D`
- ... etc.

Files Unity does **not** recognise are simply not imported — they will
not be present in the build at all. This is the case for
`.sf2` (sound fonts), `.dll` / `.dylib` / `.so` (opcode plugins),
`.mid`, and most non-mainstream binary formats.

The standard workaround is to **rename the file's extension to `.bytes`
or `.txt`** so Unity imports it as a `TextAsset`. The original
extension is restored at runtime when the file is written to disk
(this is exactly what `CopyFilesToPersistentDataPath` does — see
mechanism 3 below).

> Unity also re-encodes `AudioClip` assets into its own internal format
> at build time. The original file bytes are not preserved. Use
> `AudioSamplesUtils.GetSamples(AudioClip)` to recover the decoded
> samples in C#, but you cannot point Csound directly at the
> AudioClip's underlying file from disk.

### `StreamingAssets/`

Files in `Assets/StreamingAssets/` are copied **verbatim** into the
build — no asset import, no transformation. The bytes you put in are
the bytes you get out.

How they are reached depends on the platform:

- **Desktop / iOS**: files live on the file system at
  `Application.streamingAssetsPath`. Csound can open them directly with
  `diskin2`, `sfload`, etc.
- **Android**: `StreamingAssets` is packaged inside the compressed APK.
  The path returned by `Application.streamingAssetsPath` does **not**
  point at a regular file — it can only be read via `UnityWebRequest`.
  Csound has no way to perform a `UnityWebRequest`, so files need to be
  extracted to a real location on disk first.
  `Application.persistentDataPath` is that location;
  `CopyFilesToPersistentDataPath` performs the extraction
  transparently.

This means: **on Android, a file in `StreamingAssets` is not
accessible to Csound until it has been copied to
`Application.persistentDataPath`.**

**On WebGL it is the other way round**, and this is the one platform where
`CopyFilesToPersistentDataPath` does not help. A WebGL build runs two separate
WASM modules — Unity's and Csound's — each with its own file system, and neither
sees the other's: `persistentDataPath` is Unity's, so Csound cannot reach it at
all. Files get into Csound's file system by being **fetched over HTTP** when
Csound is created, which is why they have to live in `StreamingAssets`, the only
folder that stays served as real files in a build, and why the list of them has
to be declared in advance. See
[WebGL support → Read files](webgl_support.md#read-files).

The same applies to the `.csd` itself. `LoadCsdFromPath()` comes in two
overloads for exactly this reason: the synchronous one refuses a
StreamingAssets path on Android and WebGL with an explicit error, and the
callback overload reads it through `UnityWebRequest`. See
[Lifecycle → LoadCsdFromPath](lifecycle.md).

---

## Delivery mechanisms

Putting it all together — the four ways to make a file available to
Csound at runtime:

### 1. AudioClip to in-memory function table

Audio only. The AudioClip is decoded by Unity's asset pipeline, the
samples are extracted with `AudioSamplesUtils.GetSamples`, and pushed
into a Csound function table with `CsoundUnity.CreateTable`. Csound
never touches the file system.

```csharp
var samples = AudioSamplesUtils.GetSamples(audioClip);    // float[] interleaved
csoundUnity.CreateTable(9000, samples);
// CSD reads from ftable 9000 with `tab` / `table`
```

The `TableLoader` component (under `Utilities/Components/`) wraps this
flow if you prefer not to script it, and sets the clip's own sample rate
on a channel named `table<number>Rate` so the orchestra can work out how
long the table lasts. See **Avoiding the transposition** below.

Two of its options decide what the table holds:

| Force To Mono | Split Channels | Tables |
|---|---|---|
| on (default) | on or off | one, with the samples of **Channel** and nothing else |
| off | on | one per channel, numbered from **Table Number** up, with the samples and nothing else |
| off | off | one, interleaved. **Index 0 is the number of channels**, and the samples begin at index 1 |

An interleaved table read in a circle has to skip index 0: played as a sample, a channel
count is a click at full scale.

- ✅ No file system / streaming concerns
- ✅ Fast random access from Csound (entire file resident in memory)
- ❌ Memory cost scales with clip length × channels × sample size
- ❌ AudioClip must be Decompress on load (or otherwise readable) so
  `GetSamples` can read it
- 🎵 Pitch shifts on `sr` mismatch (see below)

Sample: **Samplers / AudioClip Reader**.

### 2. AudioSource clip to Csound spin buffer (`processClipAudio`)

Audio only, **OnAudioFilterRead path only** (not available with
IAudioGenerator — see [IAudioGenerator](iaudiogenerator.md)). The
AudioSource plays the clip normally, and Unity's audio thread feeds
each block of samples into Csound's spin buffer where it appears as
`ain` / `ins` / `inch` in the orchestra.

**It is off by default.** Assign the clip to the AudioSource, then tick
**Process Audio Clip** in the CsoundUnity inspector, or set
`csoundUnity.processClipAudio = true` from a script. Without it the clip plays
through the AudioSource as usual and never reaches the orchestra — which looks
exactly like a csd that is not reading its input.

- ✅ Real-time, no upfront load — works for arbitrarily long clips
- ✅ Uses Unity's existing AudioClip pipeline (compressed formats OK)
- ❌ OAFR-only; mutually exclusive with IAudioGenerator
- 🎵 Pitch shifts only if Csound's `sr` is overridden to differ from `AudioSettings.outputSampleRate` (Unity already resamples the clip to the output rate before `OnAudioFilterRead`)

Sample: **Samplers / Process Clip Audio**.

### 3. `CopyFilesToPersistentDataPath` + Environment Variable

Universal mechanism that works on every platform — including Android —
and for **every** file type listed above. The component gathers files
from your Unity project (from `Resources` and / or `StreamingAssets`)
and writes them to `Application.persistentDataPath` before Csound
starts. Files are copied **only once on first launch**; on subsequent
launches the component skips any that already exist in the destination,
so startup stays fast. An environment variable (`SFDIR`, `SADIR`,
`SSDIR`, `OPCODE7DIR64`, ...) is then set to point Csound at that
directory.

> `Application.persistentDataPath` is reachable by the end user on
> most platforms (visible in the file system on desktop, browseable on
> Android). If the assets you ship need to remain private, consider
> shipping them encrypted in `Resources` and decrypting only when
> handing them to Csound, or use a different delivery strategy.

The component handles the Unity-side specifics for you. The four
input slots, summarised:

| Slot | Source | Result on disk |
|---|---|---|
| Audio files | `AudioClip` from Resources | Re-encoded as 16-bit WAV / AIFF from the imported AudioClip |
| Plugins | `TextAsset` (renamed `.bytes`) under `Resources/Plugins/Win` or `Resources/Plugins/MacOS` | `<name>.dll` (Windows) or `lib<name>.dylib` (macOS) |
| Additional files | `TextAsset` (renamed `.bytes` / `.txt`) from Resources | Original file restored with the extension you specify (`.sf2`, custom binary, …) |
| StreamingAssets files | Files in `Assets/StreamingAssets/...` | Same file copied to persistentDataPath; on Android extracted via `UnityWebRequest`, plain copy elsewhere |

> Audio files are **re-encoded** from the imported `AudioClip` — the
> original byte-for-byte file is not preserved. This means the sample
> rate of the file on disk is whatever Unity used for the AudioClip
> after import (controlled by the AudioClip Import Settings → Sample
> Rate Setting). If you need to preserve a specific sample rate, set
> the AudioClip's import settings explicitly, or place the file in
> StreamingAssets instead.

Use this approach whenever the file is not reachable any other way —
in particular it is **mandatory on Android** for any file Csound has
to read from disk.

See [Environment Variables → CopyFilesToPersistentDataPath](environment_variables.md)
for the full procedure and per-platform notes.

Samples: **Environment / SFDIR**, **Environment / Load Plugins**.

### 4. Direct read from `StreamingAssets` (desktop / iOS only)

If you only target desktop and / or iOS, you can skip the copy step
entirely: place the files in `Assets/StreamingAssets/...` and point
the relevant environment variable directly at
`Application.streamingAssetsPath`. Csound opens the files in place.

- ✅ No copy step, no rename, no asset-import transformation
- ✅ Works for any file format Csound can read (`.sf2`, `.wav`,
  custom binary, …)
- ❌ **Does not work on Android** — see the
  [previous section](#streamingassets) for why; use mechanism 3 there

This is the simplest mechanism when Android is not a target. For
cross-platform code, use mechanism 3 (which can copy *from*
StreamingAssets too, so you can keep your file layout consistent).

---

## Sample rate considerations

When the audio you load has a sample rate different from Csound's `sr`,
the **opcode reading the file** decides whether you get a pitch shift
or correctly-pitched playback.

The full sample-rate chain is:

```
audio file native sr  →  Csound sr  →  AudioSettings.outputSampleRate  →  audio device sr
```

Csound's `sr` follows `AudioSettings.outputSampleRate` by default
(see [Audio Rates: sr, kr, and ksmps](controlling_csound_from_the_unity_editor.md#audio-rates-sr-kr-and-ksmps)),
and Unity in turn negotiates with the OS. **The only mismatch you
actively need to manage is between the file and Csound's `sr`.**

### Which path resamples?

| Loading path | Resamples to Csound `sr`? | Pitch shift on mismatch? |
|---|---|---|
| Mechanism 1 — AudioClip → ftable + `tab` / `table` | No | Yes |
| Mechanism 2 — `processClipAudio` (spin buffer) | No | Yes |
| Mechanism 3 / 4 — `diskin2` (default `iwsize ≥ 2`) | Yes | No |
| Mechanism 3 / 4 — `diskin2` with `iwsize=1` | No | Yes |
| Mechanism 3 / 4 — `diskin` | No | Yes |
| Mechanism 3 / 4 — `mp3in` | Yes | No |
| Mechanism 3 / 4 — `soundin` | No | Yes |
| Mechanism 3 / 4 — GEN01 in score | No | Yes |

### What the pitch shift looks like

| File sr | Csound sr | Result with non-resampling opcode |
|---|---|---|
| 44100 | 44100 | original pitch ✓ |
| 44100 | 48000 | played ≈8.8% faster → ≈+1.5 semitones |
| 48000 | 44100 | played ≈8.2% slower → ≈−1.4 semitones |
| 22050 | 48000 | played ≈2.2× faster → ≈+1 octave + ≈+3 semitones |

### Avoiding the transposition

- **Match the file sr to your project sr** in your DAW / audio editor
  before importing — easiest fix
- Prefer `diskin2` with default `iwsize` over `diskin` / `soundin`
  when reading from disk
- For raw-table playback (mechanisms 1, 2 or `GEN01`), read the table at
  the file's own rate. The orchestra cannot work it out: a table is an
  array of numbers and carries no rate, while `sr` answers for the
  orchestra. `TableLoader` sets it on a channel named after the table:
  ```csound
  iFileSr chnget "table100Rate"  ; the rate TableLoader read off the clip
  if iFileSr <= 0 then
      iFileSr = sr               ; nothing published one: read at the orchestra's rate
  endif
  aPhs phasor iFileSr/iLen
  ```
  Creating the table yourself with `CreateTable` means publishing the rate
  yourself too: `csoundUnity.SetChannel($"table{number}Rate", audioClip.frequency)`.
  The **Samplers / AudioClip Reader** sample does it that way
- Pick a single project sample rate and set Unity → Project Settings →
  Audio → System Sample Rate to match it; import all audio files at
  that rate

### A note on `AudioSettings.outputSampleRate`

48000 Hz is the most common rate across modern devices and audio
interfaces, but the value is ultimately platform- and device-dependent.
If your project is multi-platform, your file may sound at the right
pitch in the editor but transposed in a build — or vice versa. Pinning
**System Sample Rate** in Project Settings → Audio is the simplest way
to keep the chain consistent.

> Some Android devices report a default output sample rate of 24000 Hz
> even though they are capable of running at 48000 Hz. If you hear
> obvious pitch shifts on Android, set **System Sample Rate** to 48000
> in Project Settings → Audio explicitly before building.

---

## Include files in CsInstruments ##

You can share Csound code such as User Defined Opcodes across multiple CSDs with standard `#include` directives inside `<CsInstruments>`:

```csound
<CsInstruments>
#include "../Shared/UDOs/Core/SoftLimit.udo"

instr 1
    ...
endin
</CsInstruments>
```

When you assign or save a CSD in the Editor, CsoundUnity resolves each `#include` path (relative to the CSD directory, or in any `INCDIR` / `CS_UDO_DIR` folder configured on the component) and serializes the file's text inside the component (`IncludedFiles`). Before compiling, `BuildEffectiveCsdString()` expands those resolved includes in memory, so builds on every platform (including Android, iOS, visionOS, and WebGL) need no separate include files on disk, while the source `.csd` stays compatible with standalone Csound.

- **Nested includes and cycles**: included files can `#include` other files; each resolved file is expanded once and circular references are guarded.
- **Inspector and live reload**: when a CSD has resolved includes, the Inspector shows an **Includes (N)** foldout with **Select** and **Refresh** buttons, and [CsoundFileWatcher](csound_file_watcher.md) watches those files alongside the `.csd` so saving an included `.udo` updates the component automatically.
- **Runtime fallback**: any `#include` that cannot be resolved in the Editor is left untouched so runtime `INCDIR` / `CS_UDO_DIR` lookups still apply. Calling `LoadCsdFromString()` clears serialized includes because the CSD no longer backs onto an Editor asset.

---

## Writing a file back out ##

Everything above is about getting a file **to** Csound. For the other direction there is
`WriteAudioFileUtils`, which writes an `AudioClip` out as WAV or AIFF:

```csharp
using Csound.Unity.Utilities;

WriteAudioFileUtils.WriteAudioFile(clip, Path.Combine(Application.persistentDataPath, "take.wav"));
```

The extension decides the format. Pass `fallbackToWav: true` to accept a path with no extension or
an unknown one, and `bitsPerSample` for anything other than 16. `WriteWav` and `WriteAif` take a
float array directly when there is no clip to hand, for instance the samples read out of
`OutputBlock.Samples` or out of a named audio channel. For interleaved data, use the channel count from the same valid block.

It returns `false` rather than throwing when the write fails.

> For a recording made **inside** Csound, `fout` and its relatives write the file themselves. This
> is for audio that is already in C#.
