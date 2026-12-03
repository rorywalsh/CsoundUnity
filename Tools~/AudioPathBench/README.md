# Parent audio callback benchmark

This directory contains a macOS comparison of two package revisions. It runs each compiled package on the Unity Mono CLI with the Csound native binary belonging to that revision. The callback runs synchronously on one thread. The test drives OAFR, Generator.Process and Root.EndProcessing, including the Generator's subsequent OAFR monitor hook. The input to the OAFR carrier is unity gain. The benchmark uses no microphone or audio routes.

## Reproduction

Use an imported macOS Unity 6 development project that has compiled CsoundUnity, a matching Unity.app, a .NET SDK on PATH and Python 3.12 or newer. From this directory run the following command with paths to your project and Editor. The CSV destination must be a new file.

```sh
python3 run.py --project /path/to/CsoundUnity_Development \
  --unity /Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app \
  --baseline 8425a51e --csv /tmp/csound-audio-ab.csv
```

The runner compiles the baseline from Git and the current worktree with the project's Editor compilation references and optimisation enabled. The native engine compiles and starts each orchestra. Setup supplies the component state normally installed by Unity and calls the package's own channel initialisation. The check suppresses the one-time ksmps size warning because the standalone Mono host has no Unity console.

## Recorded run

The CSV contains 180 independent process runs on macOS arm64 with Unity 6000.3.10f1 Mono, Csound 7 double precision, 48 kHz and two Unity output channels. Each of five configurations has six repetitions per path and revision. Path order rotates and before/after order alternates. Each process warms up for 512 callbacks and measures 5,000. Timings include the managed callback, Csound and publication. Timing excludes preparing the carrier and checking the output. The CSV gives nearest-rank percentiles in microseconds.

The first 32 measured blocks per run contribute to the PCM hash. Every case requires identical hashes across all paths and both revisions. The checker reads the first two published main outputs, the right named channel when enabled, and the first two monitor channels when enabled. It also checks monitor width and buffer length. The 6-channel orchestra thus exercises all six tap writes while audio comparison covers the two channels delivered to Unity. The named-channel case adds one chnset of the existing right signal to MappingTone2. Publication errors count attempted channel reads with no fresh full block.

Median of the six run medians, in microseconds per callback, with 256 Unity frames and ksmps 32:

| Orchestra | Monitor | OAFR before / after | Generator before / after | Root before / after |
|---|---|---:|---:|---:|
| PathTone | Off | 36.85 / 18.85 | 8.70 / 8.40 | 8.70 / 8.40 |
| MappingTone2 | On | 39.60 / 21.25 | 8.90 / 8.65 | 10.50 / 8.95 |
| MappingTone6 | On | 86.40 / 32.00 | 16.65 / 16.30 | 21.00 / 17.20 |

At 256/48 the baseline gave 1,486 wrong tap samples per verification window on both Unity 6 paths, plus 991 wrong monitor samples on Root. At 32/96 each Unity 6 path missed 60 fresh channel reads per window. The revised runtime produced zero tap, monitor or publication errors in all cases. For 32/96 the median moved from 0.6 to 1.2 µs on Generator and from 0.5 to 1.3 µs on Root as the previously skipped callbacks began publishing. See macos-mono.csv for p95 and p99 and the individual runs.

These timings describe warm managed callbacks with native DSP. Unity graph scheduling, the AudioMixer, device latency, audio-thread deadlines and IL2CPP require separate Player measurements. The Editor regression fixture AudioPathRenderTest uses a Unity GameObject, the Channel Mapping sample and independent checks of events, main output, named channel and monitor data, including startup.
