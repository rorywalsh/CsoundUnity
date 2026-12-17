## Supported Platforms ##

CsoundUnity v4.0.0 ships **Csound 7.0.0** on every supported platform: native libraries on desktop/mobile and a WASM bundle (`@csound/browser`) on WebGL.

| Platform | Csound | NativeAudioInput | MIDI |
|---|---|---|---|
| **macOS** | Csound 7 | CoreAudio / AUHAL | CoreMIDI |
| **Windows** | Csound 7 | WASAPI | WinMM |
| **iOS** | Csound 7 | AudioUnit RemoteIO | CoreMIDI |
| **visionOS** | Csound 7 | AudioUnit RemoteIO | CoreMIDI |
| **Android** | Csound 7 | AAudio (API ≥ 26) / Microphone fallback | android.media.midi |
| **WebGL** | Csound 7 | `getUserMedia` (stereo max, HTTPS) | Web MIDI API (Chrome/Edge, HTTPS) |
| **Linux** | Not available | Not available | Not available |

> **iOS and visionOS have only ever run in a simulator.** Both build, link Csound 7 and play, in
> the iOS Simulator and in the visionOS one, and the low latency input plugin captures in both of
> them. Neither has run on a device: there is no iPhone and no headset here. MIDI
> goes through CoreMIDI, as on macOS, but a simulator exposes none of the Mac's MIDI sources, so
> that path waits for a device as well. If you have a device and a developer account, try it and
> open an issue either way: we would rather ship it tested than claim it.

Select **Device SDK** or **Simulator SDK** in the platform's Player Settings before exporting.
CsoundUnity picks the matching Csound, libsndfile and native input libraries on its own. An Xcode
build for a device compiles without signing; installing it on a device needs signing and a
provisioning profile.

---

### Minimum requirements ###

| Platform | Minimum |
|---|---|
| Unity | 2022.3 LTS or later, tested up to 6.6 (Unity 6 required for IAudioGenerator and RootOutput) |
| macOS | 10.14 Mojave |
| iOS | iOS 15, ARM64 |
| visionOS | visionOS 1.0, ARM64 |
| Android | API 21 (AAudio low-latency path requires API 26) |
| Windows | Windows 10 |

---

### WebGL ###

WebGL uses **Csound 7** via the `@csound/browser` WASM bundle, embedded in `csound.jspre` inside the package — no CDN dependency at runtime. [WebGL support](webgl_support.md) states the exact build and covers setup and limitations.

---

### Android ###

For minimum latency, set **Project Settings → Audio → System Sample Rate** to `48000`. On supported hardware the AAudio exclusive-mode path reports ≈4 ms of **input** latency at that rate; devices on API < 26 fall back to the Unity Microphone API, where the code assumes ≈50 ms. Neither figure is measured, and neither includes output — see [Native Audio Input](native_audio_input.md).

See [Native Audio Input](native_audio_input.md) for the full setup guide.

---

### iOS and visionOS — Microphone permission & static linking ###

NativeAudioInput requires microphone access. Add `NSMicrophoneUsageDescription` to your `Info.plist` before submitting to the App Store. CsoundUnity requests the permission automatically on first use.

Csound and `libsndfile` (both **LGPL 2.1**) are currently shipped as **static** archives (`.a`) on iOS and visionOS. The App Store itself is not a problem: Apple's standard EULA bars reverse engineering, but makes an exception for what the licence of any open-source component in the app permits, which is the condition the LGPL sets. What remains is the relink requirement, and a written offer for the object files of your build covers it, without opening your source. [Third party notices](third_party_notices.md) spells out what to put in your credits.

---

### Windows — WASAPI ###

Exclusive mode reaches the lowest latency but prevents other apps from using the device at the same time. Enable **Exclusive Mode** in the CsoundUnityNativeAudioInput inspector. The plugin falls back to shared mode automatically if exclusive is unavailable.

---

### IAudioGenerator (Unity 6+) ###

On Unity 6 and above, two further audio paths can be selected per component: **IAudioGenerator**, whose latency is one block and perfectly steady, and **RootOutput**, which does not use the AudioSource. The default stays `OnAudioFilterRead`. See [Audio Output Path](audio_output_path.md).

---

### IL2CPP and AOT ###

CsoundUnity supports both Mono and **IL2CPP** scripting backends on desktop, mobile, and WebGL. Native callbacks invoked from Csound, CoreMIDI, WinMM, and WebGL (`csound.jslib`) use static methods marked with `[AOT.MonoPInvokeCallback]` so AOT compilation succeeds without runtime JIT code generation. If you extend the native bridge or register custom Csound callbacks from user code, keep your callback methods `static` and decorate them with `[AOT.MonoPInvokeCallback]`.
