## Adaptive music

> **New in v4.0.0**

Music that follows the game: calm while the player explores, tense when an enemy is near, full when
the fight starts, and every change on a bar line. The music stays a [Timeline](timelines.md), an
asset says which tracks play in each state, and the game makes three calls:

```csharp
music.RequestSection("Combat");          // go to another state, on the bar
music.SetParameter("intensity", 0.6f);   // a value the music follows
music.PlayStinger("Hit");                // a short accent over it, on the beat
```

<img src="images/adaptivePlayer.png" alt="The adaptive music player in Play" width="600" height="420"/>

The player while the scene runs. *Explore* plays, *Tension* has been asked for and comes in on the
next boundary, and the slider moves the *intensity* that opens and closes some of the parts.

---

## The pieces

| Piece | What it is |
|---|---|
| **Section** | A state of the music, with the tracks that are heard in it: Explore, Combat, Victory |
| **Track** | A Score track of the Timeline. In each section it can play different [note sequences](note_sequences.md) |
| **Change** | How the music goes from one section to another: when, with which fade, through which fill |
| **Parameter** | A value set by the game. It opens and closes tracks and parts, and can reach a Csound channel |
| **Stinger** | A short phrase or a single note played over the rest |

Everything is kept in an **Adaptive Music** asset. The **CsoundUnity Adaptive Music Player** component
plays it. Nothing is added to the Timeline while the game runs: all the tracks are there from the
start, and the sections decide which notes are sent to Csound.

<img src="images/adaptiveTimeline.png" alt="The Timeline of an adaptive piece" width="900" height="150"/>

The Timeline of the example on this page: two tracks in [Notes mode](note_sequences.md#the-notes-clip)
and a shaker in Pattern mode, each with one clip as long as the Timeline.

---

## Making one

1. **Prepare the Timeline.** One Score track per layer of the music, each bound to a CsoundUnity and
   with one clip that covers the whole Timeline. It should last a whole number of bars.
2. **Add the player.** Put **CsoundUnity → CsoundUnity Adaptive Music Player** on a GameObject, the one
   with the Playable Director for example.
3. **Make the asset.** Press **New** next to *Music*. It makes an asset for the Timeline of the scene,
   with a first section where every track plays.
4. **Press the buttons in the warnings.** The inspector lists what is missing or set in a way that
   does not suit, such as a director that does not loop, and most lines have a button that puts it right.
5. **Add the sections**, choose their tracks, and press Play to try them from the inspector.

The asset can also be made from **Assets → Create → CsoundUnity → Adaptive Music**.

| Field of the player | Description |
|---|---|
| Music | The asset |
| Controller | The [Timeline controller](timelines.md#csoundunitytimelinecontroller), which gives the tempo. Empty takes the one on this object, then one in the scene |
| Csound | The instance that plays the stingers, and the tracks bound to none. Empty takes the one of the first track |
| Play On Start | Starts with the scene, as soon as Csound is ready |
| Events | **On Section Changed** gives the name of the section that comes in, or an empty name when the music ends. **On Stinger** gives the name of the stinger that is heard |

---

## Sections

<img src="images/adaptiveSection.png" alt="A section with its tracks" width="600" height="854"/>

*Explore* uses two of the three tracks. *Music* alternates two sequences, and its bass and hat come in
as the intensity grows.

| Field | Description |
|---|---|
| Name | The name the game asks for |
| Phrase Bars | How long its phrase is, for the changes that wait for the end of it. 0 takes the longest sequence of the section |
| Ends After Bars | After how many bars it ends on its own. 0 plays it until another one is asked for |
| Then | Shown when it ends on its own: the section that follows, or *The Music Ends* |
| Preset | A [preset](presets.md) whose channel values are set as the section comes in |
| Preset Seconds | How long the channels take to get there. 0 sets them at once |

Below, tick the tracks that are heard. **A track that is in no section at all is always heard**, which
suits an ambience that never stops. Open a track for its options:

| Field | Description |
|---|---|
| Plays | For a track in Notes mode, the sequence it plays in this section. Drop a second one below it, and they take turns. Empty, it plays the one of its clip |
| Take Turns | **In Order**, **Random**, or **No Repeat**, which never plays the same one twice in a row |
| Heard | With the section, or only while a parameter is between two values |
| Gain Channel | A Csound channel that fades the track. See [Fades](#fades) |
| Parts | The parts of a sequence, the sounds of a drum kit or the lanes of a pattern: each can follow a parameter of its own |

---

## Changes, parameters and stingers

<img src="images/adaptiveChanges.png" alt="Changes and a parameter" width="600" height="852"/>

Going to *Combat* happens on the next bar, with a stinger. Coming back to *Explore* goes through a one
bar fill and fades in.

### Changes

**Every other change** holds the general rule. Add a change for the cases that need something else:
the most specific one is used, first the exact pair, then *Any* to a section, then a section to *Any*.

| Field | Description |
|---|---|
| Changes At | **Immediate**, **Next Beat**, **Next Bar** or **End Of Phrase** |
| Comes In From | **Start** plays the new sequences from their beginning. **Same Point** goes on from the beat the old ones had reached, for versions of the same music |
| Through | A section played once in between, such as a fill |
| Stinger | Plays on the change |
| Fade Out, Fade In | Seconds, from the moment of the change. Only for what has a gain channel |

A track that plays the same sequence in both sections goes on without a break.

The last section asked for wins. Asking for the one that is playing calls off a change that is waiting.
During a fill, asking for another section changes where the fill leads.

### Parameters

| Field | Description |
|---|---|
| Lowest, Highest | The range. Values outside are brought into it |
| Starts At | The value until the game sets one |
| Channel | A Csound channel that receives it. Empty, it only opens and closes tracks and parts |
| Smoothing | Seconds the channel takes to follow a change |

The channel moves at once. Tracks and parts come in and go out on the bar line, so a value that jumps
around does not chop the music.

### Stingers

A stinger plays a note sequence, or a single note when it has none: then choose the **Instrument**, the
**Seconds** it lasts and its **P-fields** from `p4` on. **Plays At** is the moment, and **Not Again
For** the seconds before it can play again. The control curves of its sequence are not sent.

### More

**Layer Fade** is the length of the fades made by a parameter. **Section Channel** is a Csound channel that
receives the number of the section that plays, from 0, for an orchestra that wants to know.

---

## Fades

Turning a track off stops its next notes. A note already playing, such as a long pad, goes on to its
end. To fade the sound itself, give the track a **Gain Channel** and multiply the output by it in the csd:

```csound
instr Pad
  kCutoff   portk chnget:k("cutoff"), 0.05
  kGain     portk chnget:k("padGain"), 0.01
  aEnv      linsegr 0, 0.4, 1, 0.8, 0
  aTone     vco2 p4 * 0.2, p6
  aTone     moogladder aTone, kCutoff, 0.1
            outs aTone * aEnv * kGain, aTone * aEnv * kGain
endin
```

The player moves the channel to 1 when the track comes in and to 0 when it goes out. If the same csd
is also used without a player, give the channel a widget with a default of 1, or it stays at 0.

Two tracks with the same gain channel cannot fade one into the other: the channel stays at 1 as long as one of
them is heard. The inspector points it out.

---

## Changing the sound with the section

A **preset** gives a section its own sound: a darker filter, a longer reverb. It is applied to the
instances that run the csd it was made for. Channels the music already moves are left alone: the
parameters, the gain channels, the section channel and the control curves of the sequences. The inspector
lists them under the preset, as in *Not set, the music moves them: intensity, padGain*.

---

## Trying it in Play

The player's inspector becomes a panel with a button per section, a slider per parameter and a button
per stinger. The section that plays is green, the one that is waiting is orange, and **Cancel** calls the
change off. The list below shows what is heard now, and next to each part the parameter
it follows and between which values.

<img src="images/adaptiveMusic.gif" alt="Sections, a parameter and a stinger tried in Play" width="600" height="469"/>

The asset can be edited while the music plays, and the changes are heard. As with the
[piano roll](note_sequences.md#editing-while-the-scene-plays), they go into a draft: **Save to Asset**
keeps them, **Restore** goes back.

---

## From code

```csharp
using Csound.Unity.Timelines;
using UnityEngine;

public class CombatMusic : MonoBehaviour
{
    public CsoundUnityAdaptiveMusicPlayer music;
    public Transform player, enemy;

    private void OnEnable() => music.OnSectionChanged.AddListener(SectionChanged);
    private void OnDisable() => music.OnSectionChanged.RemoveListener(SectionChanged);

    private void Update()
    {
        var distance = Vector3.Distance(player.position, enemy.position);
        music.SetParameter("intensity", Mathf.InverseLerp(30, 5, distance));
    }

    public void FightStarts() => music.RequestSection("Combat");
    public void FightEnds() => music.RequestSection("Victory");
    public void EnemyHit() => music.PlayStinger("Hit");

    // It comes on the bar the section starts: the place to change the lights with the music.
    private void SectionChanged(string section) => Debug.Log($"Now playing: {section}");
}
```

| Member | Description |
|---|---|
| `Play(string section = null)` | Starts the music, from the first section or from another one |
| `Stop(NoteSwitchTime at = NoteSwitchTime.Immediate, float fadeOut = 0f)` | Ends it, at once or on a boundary. What has a gain channel fades, the rest finishes the notes that are playing |
| `RequestSection(string section)` | Asks for a section. False when it does not exist or the music is not playing |
| `SetParameter(string parameter, float value)` | Can be called on every frame, before the music starts too |
| `GetParameter(string parameter)` | The value it was last set to |
| `PlayStinger(string stinger)` | False when it is already waiting, or has played too recently |
| `IsPlaying`, `ActiveSection`, `PendingSection` | What plays, and where the music is going |
| `BeatsToChange` | Beats left before the section changes, or -1 when it does not |
| `OnSectionChanged`, `OnStinger` | The events, raised when the change or the stinger is heard |

A name that does not exist writes a warning in the Console and leaves the music as it is.

---

## Good to know

- **Tracks in Notes mode start their phrase on the change.** The other modes keep following the Timeline: they are
  heard from the right bar, at the point of their cycle the Timeline has reached.
- **A clip in Score mode can't be silenced by a section**, because it sends its text once.
- **Pattern and Step clips should use BPM-step scheduling.** In Precise they send a whole cycle
  ahead, and a change reaches them late. The inspector offers to switch them.
- **While a player runs a track, `SetSequence` is refused** for it. Ask the player for a section.
- **Presets and channels move with the frame**, so they can come slightly before or after the first note of a section.
- **A stall of the game longer than a tenth of a second** can make the notes due in that moment late. The change of
  section stays on its beat.
- **Recorded music is not part of it.** Sections play Csound instruments, and an instrument can play a
  recording. For vertical layers of audio files, use one instrument per file and a gain channel each.
