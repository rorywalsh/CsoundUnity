# Third Party Notices

CsoundUnity's own code is MIT licensed (see `LICENSE.md`). The native libraries redistributed with
the package are not, and neither is some of the material in the samples. This file accounts for both —
libraries first, samples at the end.

Some of these are not separate files: the Csound binaries have other libraries **linked inside
them**, so they travel with the package even though you never see them in the folder listing. They
are listed here for that reason.

---

## Csound

- **Licence:** LGPL 2.1 — full text in `LICENSE-LGPL-2.1.txt`
- **Copyright:** The Csound developers (Barry Vercoe, John ffitch, Victor Lazzarini, Steven Yi,
  Michael Gogins, and many others)
- **Source:** https://github.com/csound/csound
- **Version:** 7.0.0, built from commit `c58f4de6`

| Platform | File | Linkage |
|---|---|---|
| Windows | `Runtime/Win64/csound64.dll` | dynamic |
| macOS | `Runtime/macOS/CsoundLib64.bundle` | dynamic |
| Android | `Runtime/Android/{arch}/libcsoundandroid.so` | dynamic |
| iOS | `Runtime/iOS/libCsoundLib-device.a`, `Runtime/iOS/libCsoundLib.a` | **static** |
| visionOS | `Runtime/visionOS/libcsound.a`, `Runtime/visionOS/libcsound-simulator.a` | **static** |
| WebGL | `Runtime/WebGL/csound.jspre` (bundled `@csound/browser` 7.0.0 WASM) | bundled |

## Libraries linked inside the binaries

Where each one actually ends up depends on the platform, and on which binary it was linked into.
Checked against the binaries in this repository by **defined symbols** rather than by strings, since
a string only proves a library was mentioned, not that its code is there:

| | Windows `csound64.dll` | macOS `CsoundLib64` | Android `libcsoundandroid.so` | iOS and visionOS `libsndfile` |
|---|---|---|---|---|
| libFLAC | yes | yes | yes | — |
| libogg | yes | yes | yes | a few symbols |
| libvorbis | yes | yes | yes | — |
| libopus | yes | yes | yes | — |
| LAME | yes | yes | yes | — |
| mpg123 | yes | yes | yes | — |
| libsamplerate | yes | yes | yes | — |
| libsndfile | yes | yes | yes | (is this file) |

On Windows, macOS and Android everything is welded into the one Csound binary — the Windows DLL
imports nothing but `KERNEL32`, `SHLWAPI` and `WS2_32`, the macOS bundle nothing but system
libraries, and `libcsoundandroid.so` nothing but `libm`, `libdl` and `libc`. On iOS and visionOS
Csound only *references* libsndfile, which ships as its own file.

> **On Android there is no separate `libsndfile.so`.** It is linked into `libcsoundandroid.so`,
> which carries libFLAC, libogg and libvorbis with it, so the LGPL obligation rests on that one
> file. It is still a shared library anyone can replace, unlike iOS and visionOS, where the static
> libraries end up inside the application.

> **PortMidi is not redistributed**, although Csound can use it. In Csound's build it is a separate
> plugin module — `make_plugin(pmidi pmidi.c)` in `InOut/CMakeLists.txt`, built only when PortMIDI is
> found — so it is never inside the Csound library, and no plugin module travels with the library:
> no `pmidi`, no `ipmidi`, no `rtpa`, no opcode plugin folder. One sample ships an opcode plugin on
> purpose, Csound's `scansyn`, to demonstrate loading one at runtime; it is listed with the samples
> below. The name appears as a string in the Windows and macOS binaries because the core knows the
> names of the I/O modules it can load, not because the library is there. CsoundUnity's MIDI is its
> own code (`CsoundUnityMidiInput`, CoreMIDI on Apple platforms, `android.media.midi` on Android,
> WinMM on Windows).

*How to re-check*: `nm -g <file>` for the Mach-O and static archives, `nm -D <file>` for the Android
`.so`, then count symbols by prefix (`FLAC__`, `ogg`, `vorbis`, `opus_`, `lame_`, `mpg123_`,
`sf_`, `src_`), keeping defined and undefined apart.

| Library | Licence | Copyright / project |
|---|---|---|
| libsndfile | LGPL 2.1 | Erik de Castro Lopo — https://github.com/libsndfile/libsndfile |
| libFLAC | BSD 3-Clause | Xiph.Org Foundation — https://xiph.org/flac/ |
| libogg | BSD 3-Clause | Xiph.Org Foundation — https://xiph.org/ogg/ |
| libvorbis | BSD 3-Clause | Xiph.Org Foundation — https://xiph.org/vorbis/ |
| libopus | BSD 3-Clause | Xiph.Org Foundation — https://opus-codec.org/ |
| libsamplerate | BSD 2-Clause from 0.2.0, and we ship 0.2.2 | Erik de Castro Lopo — https://github.com/libsndfile/libsamplerate |
| LAME | LGPL 2.1 | The LAME project — https://lame.sourceforge.io/ |
| mpg123 | LGPL 2.1 | The mpg123 project — https://www.mpg123.de/ |

## libsndfile, shipped separately as well

- **Licence:** LGPL 2.1
- `Runtime/iOS/libsndfile-device.a`, `Runtime/iOS/libsndfile.a`, `Runtime/visionOS/libsndfile.a`, and `Runtime/visionOS/libsndfile-simulator.a` (**static**)

iOS and visionOS each distribute libsndfile separately from Csound, with a device archive and
a simulator archive built for that platform.

## CsoundUnity native plugins

`CsoundNativeInput` (`Win64/CsoundNativeInput.dll`, `macOS/CsoundNativeInput.bundle`,
`Android/{arch}/libcsnativeinput.so`, `iOS/libCsoundNativeInput.a`,
`visionOS/libCsoundNativeInput.a` and the Apple `-simulator.a` variants) and
`Runtime/Plugins/Android/CsoundUnityMidi.aar` are part of CsoundUnity, MIT licensed like the rest.

- **Source:** https://github.com/giovannibedetti/CsoundUnityNativeTools

---

## What the LGPL asks of you when you ship a game

Worth reading, because it lands on you rather than on us. It concerns Csound, libsndfile, LAME and
mpg123; the BSD and MIT libraries above only ask to be credited, which this file does.

The LGPL lets you use these libraries from code under any licence, including closed-source and
commercial. Nothing here forces your game to be open source. What it asks is that whoever receives
your game can **replace the LGPL library with their own build of it**, and that you say the
libraries are there and where their source lives.

How hard that is depends on the linkage:

**Dynamic — Windows, macOS, Android.** Already satisfied. The library is its own file in your build,
and anyone who wants to swap it can. Keep this notice, and do not merge the library into your
executable.

**Static — iOS and visionOS.** Not satisfied by shipping the app alone. The library is welded into
your binary, so there is no file left for anyone to replace. LGPL 2.1 §6 gives two ways out, and the
second is the light one:

- **§6a**, ship the material needed to relink alongside the app;
- **§6c**, a written offer, valid for three years, to give that material to anyone who asks for it.

What you would hand over are the object files of your own build, enough to relink against a rebuilt
Csound. Not your source. In practice the whole obligation comes down to a line in your credits
naming the libraries and pointing at their source, the licence text, and an address to write to.

**The App Store is not an obstacle.** Apple's standard Licensed Application EULA prohibits reverse
engineering, which is where the belief that copyleft cannot ship on the App Store comes from. That
same sentence, however, ends with an exception for whatever "the licensing terms governing use of
any open-sourced components" in the application permit. Permitting reverse engineering for
debugging your own modifications is exactly what LGPL 2.1 §6 asks of the terms you distribute
under, so the two do not collide, and no custom EULA is needed. The case this reputation rests on,
VLC being pulled from the App Store, concerned the **GPL**, which is stricter and has no such
exception. Csound has been shipping inside App Store applications for years.

**Consoles are a different matter**, and CsoundUnity does not ship for them: there is no public
Csound build for PS5, Xbox or Switch. If you are porting one yourself, note that platform terms
forbid the reverse engineering §6 requires you to permit, and that console object files are covered
by platform NDA, so §6a cannot be honoured either.

Nothing here is legal advice. It is a reading of the licence, which ships with this package in
`LICENSE-LGPL-2.1.txt`. If you ship commercially, read §6 yourself; it is one page.

---

# Third-party material in the samples

The scenes under `Samples~` carry other people's work: instrument definitions, and recorded sound.
CsoundUnity's own code is MIT, these are not. Importing a sample copies these files into your
project, so what they ask applies to you.

Anything under `Samples~` that is not listed below is CsoundUnity's own and MIT, recorded material
included.

## Read this one first: six files are non-commercial

| | |
|---|---|
| **Author** | Iain McCurdy |
| **Licence** | CC BY-NC-SA 4.0 — https://creativecommons.org/licenses/by-nc-sa/4.0/ |

- `Basic/Theremin/Theremin.csd`
- `WebGL/TestWebGL/BinauralTest.csd`
- `Miscellaneous/Csound Haiku/Resources/All_Haikus.csd`
- `Timelines/Step and Pattern/StepAndPatternTimeline.csd`
- `Presets/Voice Changer/VoiceChanger.csd`
- `Samplers/Dr B. Samplers/Resources/CAB-RCB-pvsBlur.csd`

**NonCommercial** means these six `.csd` files cannot go into something you sell, and **ShareAlike**
means a modified version has to carry the same licence. That is a stricter rule than anything else in
this package, and it is easy to miss, because the samples are meant to be copied and edited. They are
there to be learned from. If you want one of these instruments in a commercial game, ask Iain McCurdy
or write your own. The licence terms are stated in full at the top of each file.

## Everything else, file by file

| File | Author | Licence | What it asks |
|---|---|---|---|
| `UI/XYPad/XYPad.csd` | Rory Walsh, 2021, ported by Giovanni Bedetti | CC0 1.0 | nothing |
| `Sequencers/Simple Sequencer/Resources/Samples/*.wav` — nine xylophone recordings — and `Samplers/AudioClip Reader/Resources/Samples/`, which reuses one of them plus a reversed copy | DANMITCH3LL, via Freesound (sounds 232001–232009) | CC BY 4.0 | credit the author; the reversed copy is a derivative, which the licence allows |
| `Miscellaneous/Trapped in Convert/Resources/trapped.csd` — *Trapped in Convert*, 1979 | Richard Boulanger | LGPL 2.1+ | ships inside Csound's own `examples/`, so it stands on the same footing as Csound. The author asked for the least restrictive of the licences it could carry, which is this one |
| `Environment/Load Plugins/Resources/scanu2.csd` | John ffitch | GFDL 1.2+ | from the Csound Manual (`docs/examples/scanu2.csd`), **not** the LGPL that covers Csound; licence text in that sample's folder |
| `Environment/Load Plugins/Plugins/Android/arm64-v8a/libscansyn.so` and `armeabi-v7a/libscansyn.so`, `Resources/MacOS/libscansyn.bytes`, `Resources/Win/scansyn.bytes` | the Csound developers | LGPL 2.1 | Csound's own `scansyn` opcode plugin (`Opcodes/scansyn.c`), built for four platforms and shipped so the sample can demonstrate loading a plugin through `OPCODE7DIR64`. Same footing as Csound, and each is a separate file anyone can replace. The Windows and macOS copies are renamed `.bytes` so Unity does not treat them as plugins to load itself |
| `Environment/Load Plugins/Resources/string-128.bytes` | the Csound project | LGPL 2.1+ | byte-identical to Csound's own `tests/soak/string-128.matrix`, the scan matrix the example reads; renamed so Unity imports it as a TextAsset |
| `GranularSynthesis/Partikkel/partikkel-2.csd` | Joachim Heintz and Oeyvind Brandtsegg, 2008 | LGPL 2.1+ | from Csound's own `tests/soak/partikkel-2.csd`, so it stands on the same footing as Csound; the manual publishes the same example too. Ported to Unity and slightly mixed with `partikkel-panlaws.csd` for the panning, which the file header states; that second file is the manual's own `docs/examples/partikkel-panlaws.csd` |
| `Environment/SFDIR/sfload.csd` | Menno Knevel, 2020 | GFDL 1.2+ | from the Csound Manual (`docs/examples/sfload.csd`) |
| `Environment/SFDIR/Resources/sf_GMbank.bytes` | the Csound project | LGPL 2.1+ | byte-identical to Csound's own `samples/sf_GMbank.sf2`, renamed so Unity imports it as a TextAsset |
| `Environment/SFDIR/Resources/07AcousticGuitar.bytes` | the Csound Manual | GFDL 1.2+ | byte-identical to the manual's `docs/examples/07AcousticGuitar.sf2`, which is not in the Csound source tree; renamed so Unity imports it as a TextAsset |
| `Samplers/Dr B. Samplers/Resources/CAB-RCB-flooper.csd`, `CAB-RCB-mincer.csd`, and the 20 recordings in `Resources/sounds/` | “Sound design and presets by Dr. Richard Boulanger and his students at Berklee”, ported by Giovanni Bedetti, 2023 | CC BY 4.0 | credit the author |
| the `Engines` sample: `drive_engines.csd` and the five `m_scene_*.udo` files | Jeanette C. — http://juliencoder.de/, https://youtube.com/@jeanette_c3896 and https://github.com/jeanette-c; `m_scene_boat_engine.udo` is heavily based on `engine.csd` by Oeyvind Brandtsegg, and `m_scene_engine.udo` follows a model described by Andy Farnell in *Designing Sound*, after a Csound implementation by Rory Walsh | CC BY 4.0 | credit Jeanette C. and her channel, and Oeyvind Brandtsegg for the boat engine |
| `Samplers/Process Audio Clip/Resources/Guitar3.wav` | Cabbage — https://github.com/rorywalsh/cabbage | GPL 3.0 | from Cabbage's `Examples/Widgets/`; licence text in that sample's folder |
| `fox.wav` — in `Presets/Voice Changer`, `WebGL/TestWebGL`, `GranularSynthesis/Partikkel/Resources` and `Samplers/Process Audio Clip/Resources` (also used by Signal Scanner) | the Csound project | LGPL 2.1+ | from Csound's own `tests/commandline/`, and in CsoundQt's `SourceMaterials`; licence text in the package root and in `Samplers/Process Audio Clip` |
| `Collisions/Bouncing Ball/BouncingBall.csd` | Marijana Janevska, James Anderson and Joachim Heintz — Incontri, Institute for contemporary music at the HMTM Hannover — after a model described by Andy Farnell in *Designing Sound* | CC BY 4.0 | credit the authors and link to https://github.com/incontri-hannover/ICSC2022 |



