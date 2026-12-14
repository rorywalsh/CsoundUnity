# Bow Draw

Import **Procedural Sound Effects** from CsoundUnity in the Package Manager. Open `BowDraw.unity` in the **Bow Draw** folder and enter Play Mode.

Drag the arrow to the left to draw the bow, and let go to shoot. The creak only sounds while the string is actually moving, so a slow pull and a fast one are two different sounds even at the same draw. Release below 2.5% and nothing is shot. Use **Left** and **Right**, or the bracket keys, to change bow.

**Record** writes what you play to a file, named after the bow and the moment, and turns into **Stop & Save**. Once a take is saved, **Copy path** puts its location on the clipboard. The recording goes through the package's `AudioOutputRecorder`, on the `CsoundUnity` object.

| Bow | What to listen for |
| --- | --- |
| **Practice Bow** | A light creak and a quiet, short release. The arrow barely departs. |
| **Hunting Bow** | A heavy wooden creak, a low string, and a dark arrow that stays close. |
| **Medieval Longbow** | The loudest creak of all, the lowest string at 78 Hz, and a long ringing release with a deep flight. |
| **Horse Bow** | A strong creak on a compact body, with the string a fifth above the longbow's. |
| **Competition Recurve** | Little creak, a high bright string, and the second shortest ring. The arrow keeps its high end all the way out. |
| **Compound Bow** | The draw pitch barely rises: that is the cam letting off. The release is a mechanical snap, with the strongest Doppler drop in the set. |
| **Siege Crossbow** | Almost no draw at all, then the loudest release in the set. A mechanism, not a bow. |
| **Enchanted Bow** | A sung tone over the creak, the longest ring in the set at a quarter of a second, and an arrow that takes half again as long to go. |
| **Toy Bow** | A thin, high string and a release that is over in 30 ms. |

## Drive the bow from a game

The draw is two channels, and the sample controller owns them while enabled:

- `CsoundUnity.SetChannel("tension", value)`, 0 at rest and 1 at full draw. It sets the pitch and the weight of the creak.
- `CsoundUnity.SetChannel("movement", value)`, how fast the string is moving right now, 0 when it is still. The creak is gated by this, so a bow held at full draw is silent.

The shot is a score event, not a channel:

```csharp
csound.SendScoreEvent($"i 2 0 {flightTime} {pull}");
```

`p4` is the draw the arrow left with, which scales the release and the flight together. `p3` is the arrow's time of flight, and the sample measures it on screen, dividing the distance left to travel by a speed that comes from the draw. Pass your own flight time and the arrow's departure stretches or shortens with it.

Under **Control Channels** the three phases are separate. **Draw creak level**, **Draw tone level**, **Draw start pitch**, **Draw pitch rise** and **Draw tone brightness** shape the pull. **Release level**, **Release string pitch**, **Release ring decay** and **Release click level** shape the shot itself. The six **Arrow** channels shape the flight: level, low-pass, duration multiplier, fade strength, and the Doppler drop with the point where it starts and how long it sweeps. Each bow stores all sixteen.

## Synthesis

The draw runs for the whole session as `instr 1`. A `phasor` at 8 to 24 Hz, irregular by `randomi`, shapes noise into grains, and three resonances colour them: the limb at 142 Hz, the grip at 368 Hz and a band-passed rub that opens as you pull. Over that sits the string under tension, a `poscil` fundamental with its octave, low-passed by the brightness setting, rising in pitch with the draw and wavering with `rspline`.

The release is `instr 2`. A contact burst of a few milliseconds excites `repluck` for the string, two modes for the limb and the frame, and a band-passed click. The same burst feeds `AirDeparture` from the shared `Air.udo`, so the string and the arrow leave from one gesture: the arrow fades, loses its high end and drops in pitch as it goes.

`instr 99` is the output stage, with `Saturate` from the shared `SoftLimit.udo` keeping the sum under control.

Presets are CsoundUnity preset assets in `Resources/Presets/`. They store the bow, not the draw: the live `tension` and `movement` channels stay where the player left them.

The sample is MIT-licensed. See [LICENSE.md](LICENSE.md).
