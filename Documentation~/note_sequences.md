## Note sequences and the piano roll

> **New in v4.0.0**

A **note sequence** is a piece of music kept as an asset: a phrase with one part per instrument, each
with its notes and its control curves. It comes from MIDI files, or it is written by hand in the
**piano roll**. A Score clip in **Notes** mode plays it on the [Timeline](timelines.md), and
[Adaptive music](adaptive_music.md) puts several of them together to follow the game.

<img src="images/pianoRoll.png" alt="The piano roll with four parts" width="900" height="468"/>

A four bar phrase in the piano roll: the parts on the left, the notes of the piano, and their
velocities below. The grey notes behind belong to the other parts.

Notes are written in beats, so a sequence follows the tempo of whatever plays it. The tempo of the
MIDI file is remembered and shown, and does not change the playback.

Unity's Timeline package is required, as for the rest of [Timelines](timelines.md#requirements).

---

## Quick start

1. Export the MIDI from your DAW: one file with every track, or one file per instrument.
2. Open **CsoundUnity → Import MIDI File...** and drop the files on the window.
3. Choose the **Csound** instance that will play. The parts are matched with the instruments of its
   csd by name.
4. If a Timeline is open, tick **Add a track to** it. Press **Import** and choose where to keep the asset.
5. Press Play. The notes are heard in Play only: the Timeline preview is silent.

---

## Importing MIDI

<img src="images/notesImport.png" alt="The MIDI import window" width="600" height="673"/>

Four files that become the four parts of one sequence. The drum part is open: each key has a name
and an instrument of its own.

The window also opens from the MIDI files of the project: select them and press **Import as Note
Sequence...** in the inspector, or choose **Assets → Create → CsoundUnity → Note Sequence from MIDI**.
A clip and a sequence have an **Import MIDI...** button.

| Field | Description |
|---|---|
| MIDI Files | The files, each with its length in bars and what was changed while reading it |
| Start every file on bar 1 | Takes away the empty bars at the start of each file. Turn it off when those bars keep the files in time with each other |
| Starts again after | Shown when the files are not equally long: which length the phrase has. A shorter part stays silent until the phrase starts again |
| Csound | The instance that will play. Its instruments and channels fill the menus |
| Sequence | A sequence whose notes the import replaces. Empty makes a new asset |

**Importing again.** Give the same sequence in **Import Into** and its notes are replaced. The choices
made for each part stay. A part whose notes were changed by hand is kept as it is, unless you
untick **Keep what was changed by hand**.

### What is read

| In the file | Becomes |
|---|---|
| A track, or each channel of a track that uses several | A part |
| Channel 10, or a track with *drum*, *percuss* or *beat* in its name | A drum kit, with one sound per key |
| Note, velocity | A note, with its velocity from 0 to 1 |
| Control change | A control curve of the part, to be sent to a Csound channel |
| Sustain pedal (CC64) | Longer notes: each one lasts as long as the pedal holds it |
| Time signature | The beats per bar. If it changes along the file, the first one is used |
| Tempo | Remembered. Tempo changes are not followed |

Pitch bend and aftertouch are left out. The window says so when a file has them.

---

## Parts

The same list of parts appears in the import window, in the clip, in the sequence asset and in the
piano roll. Each row has a colour, a name, the Csound instrument, and **M** and **S** for mute and
solo. Open a row for the rest:

| Field | Description |
|---|---|
| Name | The name of the part |
| P-fields | What the instrument receives, and in which order. See below |
| Pan | From -1 (left) to 1 (right), for the orders that have a pan |
| Starts at Bar | The bar of the first note. Change it to move the whole part |
| Control curves | One row per controller of the MIDI file: the channel that receives it, the values its bottom and top become (**Min**, **Max**), and whether it moves smoothly between points |
| Use as Drum Kit | Gives each key a name and an instrument of its own. **Use One Instrument** goes back |
| Remove Part | Takes the part away, with its notes |

**Add Part** makes an empty part, for one instrument or for a drum kit.

### What the csd receives

Every note is a score event. `p2` and `p3` are the start and the length in seconds. From `p4` on, the
part decides:

| P-fields | p4 | p5 | p6 |
|---|---|---|---|
| p4 velocity, p5 pan, p6 Hz (Step) | velocity 0 to 1 | pan -1 to 1 | pitch in Hz |
| p4 velocity, p5 pan (Pattern) | velocity 0 to 1 | pan -1 to 1 | |
| p4 Hz, p5 velocity | pitch in Hz | velocity 0 to 1 | |
| p4 Hz, p5 velocity, p6 pan | pitch in Hz | velocity 0 to 1 | pan -1 to 1 |
| p4 MIDI note, p5 velocity | MIDI note number | velocity 0 to 1 | |

The first one is the default, and the same instrument can be played by a clip in Step mode:

```csound
instr Bass
  iVelocity = p4                      ; 0 to 1
  iPan      = p5 * 0.5 + 0.5          ; -1 to 1, brought to 0 to 1
  iHz       = p6
  aEnv      linsegr 0, 0.005, 1, 0.08, 0
  aTone     vco2 iVelocity * 0.4, iHz
  aTone     moogladder aTone, 900, 0.2
            outs aTone * aEnv * sqrt(1 - iPan), aTone * aEnv * sqrt(iPan)
endin
```

---

## The Notes clip

<img src="images/notesClip.png" alt="A Score clip in Notes mode" width="600" height="647"/>

A Score clip in Notes mode. The parts of its sequence can be changed here too.

<img src="images/notesTimeline.png" alt="The notes drawn in the clip" width="900" height="86"/>

The clip draws its notes in the colours of the parts. The thin line in the middle is where the
phrase starts again.

| Field | Description |
|---|---|
| Sequence | The asset that is played. Two clips can share it |
| Open Piano Roll, Import MIDI... | Edit the sequence, or replace its notes |
| Loop | Starts the phrase again when the clip is longer. Off, it plays once |
| Clip Length | Makes the clip as long as the phrase, or 2, 3 or 4 turns of it |
| Tempo | **Follow Shared Tempo** takes the BPM from the [Timeline controller](timelines.md#shared-tempo), **Own BPM** is used otherwise. **Tempo Scale** plays at half or double the speed. **Lookahead** is how many seconds ahead the notes are sent, 0 for a tenth of a second |
| Length in Bars, Beats per Bar | The phrase itself. **Fit to Notes** makes it end on the bar where its last note ends |

---

## The piano roll

Open it with the **Open Piano Roll** button of a clip or of a sequence, with a double click on a sequence in
the Project window, with a right click on a clip in the Timeline, or from **CsoundUnity → Piano Roll**.
It edits one part at a time, the one selected on the left.

The colour of a note is its velocity, from violet (soft) through green to red (loud). A drum kit has one row per
sound:

<img src="images/pianoRollDrums.png" alt="A drum kit in the piano roll" width="900" height="468"/>

Below the grid is the velocity of each note, or one of the control curves of the part, chosen from
the menu on its left:

<img src="images/pianoRollCurve.png" alt="A control curve under the notes of a pad" width="900" height="468"/>

The cutoff curve of a pad. The bar above it says where it goes: the channel `cutoff`, from 200 to 6000.

### Toolbar

| Button | What it does |
|---|---|
| Parts | Shows or hides the list of parts |
| Grid | The step notes snap to, from a bar to 1/32, with triplets. **Off** leaves them free |
| Draw (B) | A single click writes a note |
| Fold | Shows only the keys that have notes |
| Follow | In Play, scrolls with the music |
| Hear Notes | In Play, plays a note as you write or select it |
| Show All (A) | Fits the whole phrase in the window |
| ? | The list of the gestures below |

### Mouse and keyboard

<img src="images/pianoRollEdit.gif" alt="Writing, moving and resizing a note in the piano roll" width="900" height="480"/>

*A double click writes a note, a drag moves it, its right edge changes the length, and the bar below
the grid the velocity.*

| To | Do this |
|---|---|
| Write a note | Double click on the grid. With **Draw** on, click, and drag to set the length |
| Delete a note | Double click it, or select it and press Delete |
| Move notes | Drag them, or use the arrow keys. Shift+Up and Shift+Down move by an octave |
| Copy notes while moving | Alt+drag |
| Change a length | Drag the right edge of a note |
| Change a velocity | Cmd/Ctrl+drag a note up or down, or drag its bar below the grid |
| Draw several velocities | Drag across the bars below the grid. With several notes selected, only those change |
| Ignore the grid | Hold Cmd/Ctrl once a drag has started |
| Select | Drag on the empty grid. Shift adds to the selection |
| Put the selection on the grid | Q |
| Zoom in time | Pinch, Cmd/Ctrl+wheel, `+` and `-`, or the **Time** slider |
| Zoom the keys | Alt+wheel, or the **Keys** slider |
| Zoom to the selection | F or Z |
| Edit a control curve | Double click adds or removes a point, dragging on the empty part draws |

Copy, Cut, Paste, Duplicate, Select All and Undo work as in the rest of Unity.

### Editing while the scene plays

Changes made in Play are heard at once, and go into a **draft**. The asset stays as it was until you
decide:

<img src="images/pianoRollDraft.png" alt="The draft bar in Play" width="900" height="189"/>

**Save to Asset** keeps the changes, **Restore** goes back to what the asset holds. The draft
survives the end of Play and a restart of the Editor, so there is no need to decide before stopping.
Outside Play, changes go straight to the asset.

---

## From code

The controller of the Timeline makes a track play another sequence, on a musical boundary:

```csharp
using Csound.Unity.Timelines;
using UnityEngine;

public class BassSwitch : MonoBehaviour
{
    public CsoundUnityTimelineController controller;
    public CsoundUnityNoteSequence busyBass;

    public void PlayBusyBass()
    {
        // "Bass" is the name of the Score track
        controller.SetSequence("Bass", busyBass, NoteSwitchTime.NextBar, NoteSwitchEntry.Start);
    }
}
```

| Moment | When the new sequence comes in |
|---|---|
| `Immediate` | As soon as the notes already sent allow, about a tenth of a second |
| `NextBeat` | On the next beat |
| `NextBar` | On the next bar. This is the default |
| `EndOfPhrase` | When the phrase that is playing ends |

`NoteSwitchEntry.Start` plays the new sequence from its beginning. `SamePoint` goes on from the beat
the old one had reached, for two versions of the same music.

A phrase can be read from a MIDI file at runtime too, or built note by note:

```csharp
using System.IO;
using Csound.Unity.Timelines;
using UnityEngine;

public class PhraseFromCode : MonoBehaviour
{
    public NotePhrase FromFile(string path) => NotePhrase.FromMidi(File.ReadAllBytes(path));

    public NotePhrase Written()
    {
        var part = new NotePart { name = "Bass", instrument = "Bass" };
        part.Add(new PhraseNote(0, 1, 36));             // start and length in beats, MIDI note
        part.Add(new PhraseNote(1.5, 0.5, 43, 0.6f));   // and velocity
        var phrase = new NotePhrase { lengthBeats = 4 };
        phrase.parts.Add(part);
        return phrase;
    }
}
```

`CsoundUnityScorePlayableBehaviour.SetSequence` takes a `NotePhrase` or an asset. The same behaviour has
`AddNote`, `SetNote` and `RemoveNote` for the phrase that is playing, `PhraseBeat` for its position, and
`CancelPendingSequence`, `HasPendingSequence` and `BeatsToNextSequence` for a change that is waiting.
See [Reaching a behaviour without the controller](timelines.md#reaching-a-behaviour-without-the-controller).
Every clip plays a copy of its sequence, so none of these calls touches the asset.

---

## Good to know

- **Notes are sent about a tenth of a second ahead**, unless **Lookahead** says otherwise, and Csound places each one on its sample. If the
  game stalls for longer than that, the notes that were due in the meantime come late.
- **A note already sent plays to its end.** Muting a part or changing the sequence stops the notes that
  come after.
- **One phrase, one tempo, one time signature.** A piece that changes them is best split into several
  sequences.
