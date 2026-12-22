## Controlling Csound from the Unity Editor

Once you have loaded a csound file into your CsoundUnity component, you are able to control parameters of your Csound code using GUI widgets generated in the inspector. 

Each of these graphical components corresponds with a Csound channel that can be used in the csound orchestra section to control various parameters of your sound. To reveal a channel in the editor, write [**Cabbage widget**](https://cabbageaudio.com/docs/cabbage_syntax/) declarations (classic Cabbage 2 syntax or Cabbage 3 JSON) between `<Cabbage> </Cabbage>` tags at the top of your **Csound** files (`.csd`).

<img src="images/controlChannels.png" alt="The Control Channels foldout" width="900" height="817"/>

```csound
<Cabbage>
form caption("SimpleFreq")
hslider channel("freq1"), text("Frequency Slider"), range(0, 10000, 0)
button channel("trigger"), text("Push me")
checkbox channel("mute")
</Cabbage>
```



The block above is an example of a Cabbage GUI section that will create graphical elements for 3 channels: a slider, a button and a checkbox(toggle). Notice that each graphical element should be on its own line and that starts with the controller type followed by  other identifiers which describe attributes of the graphical element such as *channel()*, *text()*, and *range()*.  

* Each control MUST specify a channel using the **channel()** identifier.  
* The **range()** identifier must be used if the controller type is a slider.  
* The **text()** identifier displays a label beside a control and can be useful to give a control context to a user. If no **text()** is provided, the **channel()** name will be used as the control's label. 
* The **caption()** identifier can be used in with the *form* element and is used to display some simple help text to the user.


**CsoundUnity** supports these widgets from **Cabbage**:

| Widget | Inspector / UI control |
|---|---|
| `hslider` / `vslider` | CsoundUnitySlider |
| `rslider` | CsoundUnityKnob |
| `button` / `checkbox` | CsoundUnityButton / CsoundUnityToggle |
| `combobox` | CsoundUnityDropdown |
| `xypad` | CsoundUnityXYPad |
| `keyboard` | CsoundUnityKeyboard |
| `label` | CsoundUnityLabel |
| `vmeter` / `hmeter` | CsoundUnityMeter |
| `nslider` | CsoundUnityNSlider |
| `hrange` / `vrange` | CsoundUnityRangeSlider |
| `encoder` | CsoundUnityEncoder |

Cabbage and CsoundUnity do not always use the same word. **`rslider` is a rotary slider in
Cabbage, and a Knob here**: the component is `CsoundUnityKnob`, the prefab `CsoundUnity_Knob`, the
menu entry *Knob*, and the sample is in the `Knob` folder. The table above is the translation; the
csd keeps Cabbage's word, everything you touch in Unity keeps ours.

See [UI Components](ui_components.md) for detailed documentation on each component and its prefab.

See [**Cabbage Widgets**](https://cabbageaudio.com/docs/cabbage_syntax/) for the full Cabbage syntax reference.

### Cabbage 3 (JSON widgets)

CsoundUnity 4.0 also reads **Cabbage 3** `<Cabbage>` sections formatted as a JSON array (or JSON object containing widget entries). Supported widget types map to the same Inspector and UI controls listed above. See the [**Cabbage 3 documentation**](https://cabbageaudio.com/docs/) for the full JSON widget reference.

Key differences and caveats when working with Cabbage 3:
- **Combobox indexing**: Cabbage 3 comboboxes count from `0` by default unless configured otherwise; `CsoundUnityDropdown` follows the channel's declared base index.
- **Diagnostics**: unknown JSON keys, unsupported widget types, string channels, and pointer-event channels are reported once in the Unity Console when the CSD is loaded, while the orchestra itself continues to run normally.
- **Converting Cabbage 2 to Cabbage 3**: Cabbage 3 can convert Cabbage 2 `.csd` files into Cabbage 3 JSON automatically, but its converter rewrites channel access to use `cabbageSet` and `cabbageGet`. Since CsoundUnity does not support `cabbage*` opcodes (see below), replace those calls with standard `chnset` and `chnget` in the orchestra after converting.

See the **Basic / Cabbage 3** sample for a working JSON widget CSD.

<img src="images/cabbage3Inspector.png" alt="The channels of a Cabbage 3 csd in the inspector" width="600" height="699"/>

### Converting CsoundQT widgets

If you have existing CsoundQt `.csd` files with `<bsbPanel>` widgets, use **CsoundUnity → Tools → Convert CsoundQt → Cabbage** to convert a single file or a folder of CSDs into `<Cabbage>` widget declarations.

<img src="images/csoundQtConverter.png" alt="The CsoundQt to Cabbage converter" width="600" height="427"/>

### Cabbage-specific opcodes are not supported

`cabbageSet`, `cabbageGetValue` and other `cabbage*` opcodes belong to the
**Cabbage** framework, not to standard Csound, and do not compile under
CsoundUnity. Any `.csd` imported from a Cabbage project must be adapted by
replacing those calls with the standard channel opcodes:

| Cabbage           | CsoundUnity equivalent |
|---|---|
| `cabbageSet ...`        | `chnset` (write to a control or string channel)         |
| `cabbageGetValue ...`   | `chnget` (read from a control or string channel)        |

Note that the **semantics differ**: in Cabbage these opcodes can also
manipulate widget properties (visibility, range, colours, …), which has
no direct equivalent on the CsoundUnity side — those parts of the original
patch typically need to be driven from C# (e.g. by enabling/disabling
GameObjects, calling `SetChannel`, etc.) rather than from Csound.

___

## Audio Rates: sr, kr, and ksmps

> These three live in the **Settings** foldout, together with everything else that is not the csd,
> the channels or the presets. [The Settings foldout](inspector_settings.md) covers the rest.

The CsoundUnity Inspector exposes controls for Csound's three fundamental rate parameters:

| Parameter | Meaning |
|---|---|
| **sr** (Sample Rate) | Audio sample rate in Hz — how many audio samples Csound processes per second |
| **kr** (Control Rate) | Control periods per second: how often k-rate opcodes (envelopes, LFOs, channels) are updated |
| **ksmps** | Samples per control period: `ksmps = sr / kr` |

### How CsoundUnity sets these values

CsoundUnity always passes `sr` to Csound at startup via `--sample-rate`, overriding whatever `sr` is declared inside your `.csd` file.

`ksmps` and `kr` are passed only when explicitly set in the Inspector. Otherwise the values declared in your `.csd` are used.

### Override sample rate (sr)

The Inspector toggle **"Override sample rate (sr)"** controls whether you set `sr` manually or let it follow the device:

**Override OFF (default)**

`sr` is set to `AudioSettings.outputSampleRate` — the actual sample rate of the audio driver on the device running the application (commonly 44100 Hz or 48000 Hz, but hardware-dependent). This ensures Csound's internal clock stays in sync with Unity's audio engine.

`ksmps` defaults to whatever value is declared inside your `.csd` file. You can override it directly in the Inspector without enabling the Override toggle — the `ksmps` field is always editable. `kr` is derived automatically as `sr / ksmps`.

**Override ON**

`sr` is also set manually instead of following the device. Use this only when you have a specific reason to run Csound at a sample rate different from the device — for example, offline rendering or a specialised instrument. Be aware that if `sr` does not match `AudioSettings.outputSampleRate`, Csound's clock will run at a different speed than Unity's, and scheduled note onsets will arrive at the wrong real time. This is especially audible in Timeline Pattern Precise mode, where entire cycles are pre-scheduled up to ≈1 second ahead.

### ksmps and CPU usage

Csound processes audio in blocks of `ksmps` samples. Unity's audio engine requests audio in fixed-size blocks (typically 1024 samples). CsoundUnity fills each Unity block by calling `PerformKsmps()` repeatedly until the block is full. With `ksmps = 1`, that means 1024 calls per audio callback; with `ksmps = 32`, only 32 calls. The per-call overhead adds up quickly at low values.

`ksmps` therefore controls the trade-off between timing precision and CPU cost:

- **ksmps = 1** — Csound updates k-rate values (envelopes, LFOs, channels) every single sample. Maximum precision, but the highest number of `PerformKsmps` calls per block and therefore the highest CPU usage.
- **ksmps = 16–64** — A good practical range. K-rate updates happen every 16–64 samples, reducing the number of calls per block significantly while keeping control resolution high enough for smooth modulation.
- **Very high ksmps** — K-rate modulation becomes coarser. Envelopes may step noticeably; channels driven from Unity will update less smoothly.

**To reduce CPU usage** without changing `sr`: leave override off (or set `sr` to the device rate), then set `ksmps` to 16–64 in the Inspector. The `kr` field updates automatically as `sr / ksmps`.

### Example

Device running at 48000 Hz, targeting ksmps ≈ 20:

- Override OFF
- sr: 48000 (read-only, from device)
- ksmps: 20  ← set this directly in the Inspector
- kr: 2400  (derived automatically)

The `ksmps` declared in your `.csd` is read and used as the default value shown in the Inspector. `sr` is always overridden by the device rate (or the manual value when Override is ON). You can change `ksmps` in the Inspector at any time.

### ksmps and IAudioGenerator (Unity 6+)

When using the **IAudioGenerator** audio path, Unity requests audio in fixed-size blocks (typically 512 samples). For glitch-free performance, the block size must be an exact multiple of `ksmps`. CsoundUnity logs a warning at startup if this is not the case.

Common safe values at a 512-sample block size: `1, 2, 4, 8, 16, 32, 64, 128, 256, 512`.

See [IAudioGenerator](iaudiogenerator.md) for more details.

___

### How much Cabbage you need

None, to make sound. CsoundUnity borrows one thing from
[**Cabbage**](https://cabbageaudio.com/): the widget syntax above, which it reads to build the
inspector. A `.csd` with no `<Cabbage>` section plays exactly the same, and you drive it from script
with [`SetChannel`](controlling_csound_from_unity.md). Cabbage itself is a framework for building
VST and AU plugins out of Csound, and CsoundUnity is not built on it.

Cabbage is still a good place to write and hear an instrument before it comes into Unity, and it
comes with a lot of examples. Most of those need adapting: the widgets they use go beyond the list
above, and the `cabbage*` opcodes do not compile here. If you would like one of them supported, ask
on the [**Cabbage Forum**](https://forum.cabbageaudio.com/).