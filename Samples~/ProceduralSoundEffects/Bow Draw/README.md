# Bow Draw

Pull back the string to hear the wood creak and the pitch rise. Release it to hear the string snap back and the arrow fly away.

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `BowDraw.unity` in the **Bow Draw** folder and enter Play Mode.

**Try it.** Pull slowly, hold still, then release. Try the same movement with Toy Bow and Medieval Longbow. Listen to how long the string rings.

## Controls & Presets

- **H** hides or shows the controls. Hiding them cancels a draw in progress.
- **Drag the arrow left** to draw the bow, and **release** to shoot. The creak only sounds while the string is moving, so a slow pull and a fast pull sound different even at the same draw. Releasing below 2.5% cancels the shot.
- **Left / Right** (or **`[`** / **`]`**): Switch between the 9 bow presets.
- **Record / Stop & Save / Copy path**: Record your performance to an audio file via the `AudioOutputRecorder` component on **Main Camera**, next to the `AudioListener`.

| Bow | What to listen for |
| --- | --- |
| **Practice Bow** | Light creak and a quiet, short release; the arrow barely departs. |
| **Hunting Bow** | Heavy wooden creak, low string, and a dark arrow that stays close. |
| **Medieval Longbow** | Loudest creak, lowest draw tone (78 Hz) over the lowest string (128 Hz), and a long ringing release with a deep flight. |
| **Horse Bow** | Strong creak on a compact body, with the string tuned a sixth above the longbow. |
| **Competition Recurve** | Subtle creak, high bright string, short 70 ms ring, and an arrow that keeps its high end all the way out. |
| **Compound Bow** | Draw pitch barely rises (cam let-off); mechanical snap on release with the strongest Doppler drop. |
| **Siege Crossbow** | Almost no draw sound, followed by the loudest mechanical release in the set. |
| **Enchanted Bow** | Sung harmonic tone over the creak, longest ring (255 ms), and a slow-departing arrow. |
| **Toy Bow** | Thin, high string and a release that finishes in 30 ms. |

## Use in Your Own Project

Assign `BowDraw.csd` to a `CsoundUnity` component. In the demo scene, disable `BowDraw` before taking over the controls. Once `csound.IsInitialized && csound.HasCompiled`, send two values between 0 and 1 to that instance.

- `csound.SetChannel("tension", value)` — `0` at rest, `1` at full draw. Controls draw pitch and creak weight.
- `csound.SetChannel("movement", value)` — current string speed (`0` when still). Gates the creak so holding at full draw is silent.

On release, save the final draw amount in `pull` and the base flight time in seconds in `flightTime`. Send the shot to the same component.

```csharp
csound.SetChannel("tension", 0f);
csound.SetChannel("movement", 0f);
csound.SendScoreEvent(System.FormattableString.Invariant($"i 2 0 {flightTime} {pull}"));
```

- `flightTime` (`p3`) is multiplied by **Arrow duration (x)**. The sample derives the base time from screen distance and the draw amount at release.
- `pull` (`p4`, `0..1`) scales the release snap and arrow flight together.

Under **Control Channels** the three phases are separate: **Draw creak level**, **Draw tone level**, **Draw start pitch**, **Draw pitch rise**, and **Draw tone brightness** shape the pull; **Release level**, **Release string pitch**, **Release ring decay**, and **Release click level** shape the shot; and the seven **Arrow** channels shape the flight (level, low-pass, duration multiplier, fade strength, Doppler drop in semitones, its start and its sweep). Presets in `Resources/Presets/` store all 16 channels without resetting live `tension` or `movement`.

## How It Works (`BowDraw.csd`)

- **Draw (`instr 1`)**: Runs for the whole session. A `phasor` at 8–24 Hz (made irregular by `randomi`) shapes noise into grains, coloured by three resonances: the limb at 142 Hz, the grip at 368 Hz, and a band-passed rub that opens as you pull. Over that sits a `poscil` string fundamental with its octave, low-passed by brightness, rising in pitch with draw and wavering with `rspline`.
- **Release & Flight (`instr 2`)**: A short contact burst excites `repluck` for the string, two modes for the limb and frame, and a band-passed click. The same burst feeds `AirDeparture` from [Shared/UDOs/Elements/Air.udo](../Shared/UDOs/README.md), so the string and arrow leave from one gesture (fading, losing high end, and dropping in pitch).
- **Output (`instr 99`)**: Uses `Saturate` from `Shared/UDOs/Core/SoftLimit.udo` to keep the sum under control.

MIT-licensed. See [LICENSE.md](LICENSE.md).
