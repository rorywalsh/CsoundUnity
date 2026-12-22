/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

#if USE_TIMELINES

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Csound.Unity.Utilities;
using UnityEngine;

namespace Csound.Unity.Timelines
{
    /// <summary>The p-fields an instrument receives after p1 (instrument), p2 (onset) and p3 (duration).</summary>
    public enum NotePFields
    {
        /// <summary>p4 velocity 0-1, p5 pan, p6 pitch in Hz. The same order as Step mode.</summary>
        [InspectorName("p4 velocity, p5 pan, p6 Hz (Step)")] VelocityPanHz = 0,
        /// <summary>p4 velocity 0-1, p5 pan. The same order as Pattern mode, for drums.</summary>
        [InspectorName("p4 velocity, p5 pan (Pattern)")] VelocityPan = 1,
        /// <summary>p4 pitch in Hz, p5 velocity 0-1.</summary>
        [InspectorName("p4 Hz, p5 velocity")] HzVelocity = 2,
        /// <summary>p4 pitch in Hz, p5 velocity 0-1, p6 pan.</summary>
        [InspectorName("p4 Hz, p5 velocity, p6 pan")] HzVelocityPan = 3,
        /// <summary>p4 MIDI note number, p5 velocity 0-1.</summary>
        [InspectorName("p4 MIDI note, p5 velocity")] MidiNoteVelocity = 4
    }

    /// <summary>One note of a <see cref="NotePart"/>. Positions and lengths are in quarter-note beats.</summary>
    [Serializable]
    public struct PhraseNote
    {
        /// <summary>Where the note starts, in beats from the start of the phrase.</summary>
        [Tooltip("Where the note starts, in beats from the start of the phrase.")]
        public double start;
        /// <summary>How long the note lasts, in beats.</summary>
        [Tooltip("How long the note lasts, in beats.")]
        public double length;
        /// <summary>MIDI note number, 0 to 127. 60 is middle C.</summary>
        [Tooltip("MIDI note number, 0 to 127. 60 is middle C.")]
        public int midi;
        /// <summary>Velocity, 0 to 1.</summary>
        [Tooltip("Velocity, 0 to 1.")]
        public float velocity;

        /// <summary>Creates a note.</summary>
        /// <param name="start">Where it starts, in beats from the start of the phrase.</param>
        /// <param name="length">How long it lasts, in beats.</param>
        /// <param name="midi">MIDI note number, 0 to 127.</param>
        /// <param name="velocity">Velocity, 0 to 1.</param>
        public PhraseNote(double start, double length, int midi, float velocity = 0.8f)
        {
            this.start = start;
            this.length = length;
            this.midi = midi;
            this.velocity = velocity;
        }
    }

    /// <summary>One value of a <see cref="ControlLane"/>.</summary>
    [Serializable]
    public struct ControlPoint
    {
        /// <summary>Where the value is set, in beats from the start of the phrase.</summary>
        [Tooltip("Where the value is set, in beats from the start of the phrase.")]
        public double beat;
        /// <summary>The value, 0 to 1. The lane's range maps it onto the channel.</summary>
        [Tooltip("The value, 0 to 1. The lane's range maps it onto the channel.")]
        public float value;
    }

    /// <summary>A control curve of a <see cref="NotePart"/>, written to a Csound channel while the phrase plays.</summary>
    [Serializable]
    public class ControlLane
    {
        internal const int SustainPedal = 64;

        /// <summary>The MIDI controller number the curve came from.</summary>
        [Tooltip("The MIDI controller number the curve came from.")]
        public int controller;
        /// <summary>The Csound channel it writes. Empty sends nothing.</summary>
        [Tooltip("The Csound channel it writes. Empty sends nothing.")]
        public string channel;
        /// <summary>What a value of 0 becomes on the channel.</summary>
        [Tooltip("What a value of 0 becomes on the channel.")]
        public float min;
        /// <summary>What a value of 1 becomes on the channel.</summary>
        [Tooltip("What a value of 1 becomes on the channel.")]
        public float max = 1f;
        /// <summary>Move in a straight line from one point to the next instead of holding each value.</summary>
        [Tooltip("Move in a straight line from one point to the next instead of holding each value.")]
        public bool interpolate;
        /// <summary>The points, in order.</summary>
        [Tooltip("The points, in order.")]
        public List<ControlPoint> points = new List<ControlPoint>();

        /// <summary>Reads the curve and maps it onto <see cref="min"/> and <see cref="max"/>.</summary>
        /// <param name="beat">The position, in beats from the start of the phrase.</param>
        /// <param name="value">The channel value.</param>
        /// <returns>False before the first point, where the curve says nothing.</returns>
        public bool TryEvaluate(double beat, out float value)
        {
            value = 0;
            var next = 0;
            for (var high = points.Count; next < high;)
            {
                var middle = (next + high) / 2;
                if (points[middle].beat <= beat) next = middle + 1;
                else high = middle;
            }
            if (next == 0) return false;

            var level = points[next - 1].value;
            if (interpolate && next < points.Count)
            {
                var span = points[next].beat - points[next - 1].beat;
                if (span > 0) level = Mathf.Lerp(level, points[next].value, (float)((beat - points[next - 1].beat) / span));
            }
            value = Mathf.LerpUnclamped(min, max, level);
            return true;
        }
    }

    /// <summary>One sound of a drum part: what a key of the keyboard plays.</summary>
    [Serializable]
    public class DrumSound
    {
        /// <summary>The MIDI note number that plays it, 0 to 127.</summary>
        [Tooltip("The MIDI note number that plays it, 0 to 127.")]
        public int midi;
        /// <summary>The sound's name.</summary>
        [Tooltip("The sound's name.")]
        public string name;
        /// <summary>The Csound instrument that plays it. Empty uses the part's.</summary>
        [Tooltip("The Csound instrument that plays it. Empty uses the part's.")]
        public string instrument = string.Empty;
        /// <summary>A disabled sound keeps its notes and sends nothing.</summary>
        [Tooltip("A disabled sound keeps its notes and sends nothing.")]
        public bool enabled = true;
        /// <summary>Stereo pan, -1 left to 1 right, added to the part's.</summary>
        [Tooltip("Stereo pan, -1 left to 1 right, added to the part's.")]
        [Range(-1f, 1f)] public float pan;
    }

    /// <summary>
    /// The notes and control curves of one voice inside a <see cref="NotePhrase"/>: a Csound instrument, or a
    /// drum kit with an instrument for each sound.
    /// </summary>
    [Serializable]
    public class NotePart
    {
        /// <summary>The part's name, taken from the MIDI track when it was imported.</summary>
        [Tooltip("The part's name, taken from the MIDI track when it was imported.")]
        public string name;
        /// <summary>The Csound instrument that plays it, as a number or a name.</summary>
        [Tooltip("The Csound instrument that plays it, as a number or a name.")]
        public string instrument = "1";
        /// <summary>A disabled part keeps its notes and sends nothing.</summary>
        [Tooltip("A disabled part keeps its notes and sends nothing.")]
        public bool enabled = true;
        /// <summary>The order of the p-fields the instrument reads.</summary>
        [Tooltip("The order of the p-fields the instrument reads.")]
        public NotePFields pFields;
        /// <summary>Stereo pan, -1 left to 1 right, for the orders that carry it.</summary>
        [Tooltip("Stereo pan, -1 left to 1 right, for the orders that carry it.")]
        [Range(-1f, 1f)] public float pan;
        /// <summary>The notes, ordered by start.</summary>
        [Tooltip("The notes, ordered by start.")]
        public List<PhraseNote> notes = new List<PhraseNote>();
        /// <summary>The control curves.</summary>
        [Tooltip("The control curves.")]
        public List<ControlLane> controls = new List<ControlLane>();
        /// <summary>The sounds of a drum part, one per key. Empty for a part that plays one instrument.</summary>
        [Tooltip("The sounds of a drum part, one per key. Empty for a part that plays one instrument.")]
        public List<DrumSound> sounds = new List<DrumSound>();

        /// <summary>The file and the track it was imported from, which stay when the part is renamed. Empty for a part written by hand.</summary>
        [HideInInspector] public string importedFrom;
        /// <summary>The notes were changed by hand, so importing the MIDI file again asks before replacing them.</summary>
        [HideInInspector] public bool edited;

        /// <summary>Whether each key of this part has a sound of its own.</summary>
        public bool IsDrums => sounds != null && sounds.Count > 0;

        /// <summary>The sound a key plays, or null when the part is not a drum part or gives that key none.</summary>
        /// <param name="midi">MIDI note number.</param>
        /// <returns>The sound.</returns>
        public DrumSound SoundOf(int midi)
        {
            if (sounds == null) return null;
            foreach (var sound in sounds)
            {
                if (sound.midi == midi) return sound;
            }
            return null;
        }

        /// <summary>The Csound instrument that plays a key, empty when none is chosen.</summary>
        /// <param name="midi">MIDI note number.</param>
        /// <returns>The instrument, as a number or a name.</returns>
        public string InstrumentOf(int midi)
        {
            var own = SoundOf(midi)?.instrument;
            return string.IsNullOrWhiteSpace(own) ? instrument : own;
        }

        /// <summary>The pan a key plays with: the part's, moved by that of its sound.</summary>
        /// <param name="midi">MIDI note number.</param>
        /// <returns>The pan, -1 left to 1 right.</returns>
        public float PanOf(int midi)
        {
            var sound = SoundOf(midi);
            return sound == null ? pan : Mathf.Clamp(pan + sound.pan, -1f, 1f);
        }

        /// <summary>
        /// Makes this a drum part, with a sound for every key its notes play. Sounds it already has are kept.
        /// </summary>
        public void MakeDrums()
        {
            if (sounds == null) sounds = new List<DrumSound>();
            foreach (var note in notes)
            {
                if (SoundOf(note.midi) == null)
                {
                    sounds.Add(new DrumSound { midi = note.midi, name = DrumNames.Of(note.midi) });
                }
            }
            sounds.Sort((a, b) => a.midi.CompareTo(b.midi));
        }

        /// <summary>
        /// Takes everything but the notes from another version of this part: instruments, mutes, pan and the
        /// channels its curves write.
        /// </summary>
        internal void CopySettingsFrom(NotePart other)
        {
            instrument = other.instrument;
            enabled = other.enabled;
            pFields = other.pFields;
            pan = other.pan;
            if (!other.IsDrums) sounds.Clear();
            else
            {
                MakeDrums();
                foreach (var theirs in other.sounds)
                {
                    var mine = SoundOf(theirs.midi);
                    if (mine == null) continue;
                    mine.name = theirs.name;
                    mine.instrument = theirs.instrument;
                    mine.enabled = theirs.enabled;
                    mine.pan = theirs.pan;
                }
            }
            foreach (var lane in controls)
            {
                var theirs = other.controls.Find(c => c.controller == lane.controller);
                if (theirs == null) continue;
                lane.channel = theirs.channel;
                lane.min = theirs.min;
                lane.max = theirs.max;
                lane.interpolate = theirs.interpolate;
            }
        }

        /// <summary>Adds a note where its start puts it.</summary>
        /// <param name="note">The note to add.</param>
        /// <returns>Its index in <see cref="notes"/>.</returns>
        public int Add(PhraseNote note)
        {
            var index = FirstNoteAt(note.start);
            while (index < notes.Count && notes[index].start <= note.start) index++;
            notes.Insert(index, note);
            return index;
        }

        /// <summary>
        /// Moves every note and curve in time. What would fall before the start of the phrase is kept on its
        /// first beat.
        /// </summary>
        /// <param name="beats">How far to move them, negative to play them earlier.</param>
        public void Shift(double beats)
        {
            for (var i = 0; i < notes.Count; i++)
            {
                var note = notes[i];
                note.start = Math.Max(0, note.start + beats);
                notes[i] = note;
            }
            foreach (var control in controls)
            {
                for (var i = 0; i < control.points.Count; i++)
                {
                    var point = control.points[i];
                    point.beat += beats;
                    control.points[i] = point;
                }
                // A curve starts from the value it had reached there.
                var reached = control.points.FindLastIndex(p => p.beat <= 0);
                if (reached < 0) continue;
                var first = control.points[reached];
                first.beat = 0;
                control.points[reached] = first;
                control.points.RemoveRange(0, reached);
            }
        }

        /// <summary>
        /// Lengthens the notes let go while the sustain pedal is down, up to where it is lifted, the same key
        /// is struck again or the limit is reached. The notes have to be in order.
        /// </summary>
        /// <returns>How many notes grew.</returns>
        internal int ApplySustain(double limit)
        {
            var pedal = controls.Find(c => c.controller == ControlLane.SustainPedal)?.points;
            if (pedal == null || pedal.Count == 0) return 0;

            var grown = 0;
            var nextStart = new Dictionary<int, double>();
            for (var i = notes.Count - 1; i >= 0; i--)
            {
                var note = notes[i];
                var end = note.start + note.length;
                var last = pedal.FindLastIndex(p => p.beat <= end);
                if (last >= 0 && pedal[last].value >= 0.5f)
                {
                    var lifted = pedal.FindIndex(last, p => p.value < 0.5f);
                    var until = Math.Min(limit, lifted >= 0 ? pedal[lifted].beat : limit);
                    if (nextStart.TryGetValue(note.midi, out var again)) until = Math.Min(until, again);
                    if (until > end)
                    {
                        note.length = until - note.start;
                        notes[i] = note;
                        grown++;
                    }
                }
                nextStart[note.midi] = note.start;
            }
            return grown;
        }

        /// <summary>
        /// Puts notes and points in order. Two points on the same beat stay as they are: the second one is the
        /// value that holds.
        /// </summary>
        internal void Sort()
        {
            if (!InOrder(notes, (a, b) => a.start != b.start ? a.start.CompareTo(b.start) : a.midi.CompareTo(b.midi)))
            {
                notes = notes.OrderBy(n => n.start).ThenBy(n => n.midi).ToList();
            }
            foreach (var lane in controls)
            {
                if (!InOrder(lane.points, (a, b) => a.beat.CompareTo(b.beat))) lane.points = lane.points.OrderBy(p => p.beat).ToList();
            }
        }

        private static bool InOrder<T>(List<T> items, Comparison<T> compare)
        {
            for (var i = 1; i < items.Count; i++)
            {
                if (compare(items[i - 1], items[i]) > 0) return false;
            }
            return true;
        }

        internal int FirstNoteAt(double beat)
        {
            int low = 0, high = notes.Count;
            while (low < high)
            {
                var middle = (low + high) / 2;
                if (notes[middle].start < beat) low = middle + 1;
                else high = middle;
            }
            return low;
        }

        internal void AppendScoreLine(StringBuilder text, PhraseNote note, double onset, double seconds)
        {
            text.Append('i').Append(InstrumentField(InstrumentOf(note.midi))).Append(' ')
                .Append(Number(onset)).Append(' ').Append(Number(Math.Max(0.001, seconds))).Append(' ');
            var velocity = Number(note.velocity);
            var pan = Number(PanOf(note.midi));
            var hz = Number(MusicUtils.MidiToHz(note.midi));
            switch (pFields)
            {
                case NotePFields.VelocityPanHz: text.Append(velocity).Append(' ').Append(pan).Append(' ').Append(hz); break;
                case NotePFields.VelocityPan: text.Append(velocity).Append(' ').Append(pan); break;
                case NotePFields.HzVelocity: text.Append(hz).Append(' ').Append(velocity); break;
                case NotePFields.HzVelocityPan: text.Append(hz).Append(' ').Append(velocity).Append(' ').Append(pan); break;
                case NotePFields.MidiNoteVelocity: text.Append(note.midi).Append(' ').Append(velocity); break;
            }
        }

        /// <summary>A named instrument is quoted in a score line, a numbered one is not.</summary>
        internal static string InstrumentField(string instrument)
        {
            var name = (instrument ?? string.Empty).Trim();
            if (name.StartsWith("\"") || double.TryParse(name, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                return name;
            }
            return $" \"{name}\"";
        }

        private static string Number(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A piece of music in quarter-note beats: one or more parts, each with its notes and control curves.
    /// It follows the tempo of the clip that plays it.
    /// </summary>
    [Serializable]
    public class NotePhrase
    {
        /// <summary>How long the phrase lasts, in beats. It starts again from here when the clip is longer.</summary>
        [Tooltip("How long the phrase lasts, in beats. It starts again from here when the clip is longer.")]
        public double lengthBeats = 4;
        /// <summary>How many quarter-note beats a bar lasts: 4 in 4/4, 3 in 3/4 and 6/8.</summary>
        [Tooltip("How many quarter-note beats a bar lasts: 4 in 4/4, 3 in 3/4 and 6/8.")]
        public double beatsPerBar = 4;
        /// <summary>The tempo written in the MIDI file. The clip's tempo is the one that plays.</summary>
        [Tooltip("The tempo written in the MIDI file. The clip's tempo is the one that plays.")]
        public float sourceBpm = 120f;
        /// <summary>The parts, one per instrument.</summary>
        [Tooltip("The parts, one per instrument.")]
        public List<NotePart> parts = new List<NotePart>();

        /// <summary>The asset a playing copy was taken from, and which edit of it. A script's own phrase has none.</summary>
        [NonSerialized] internal CsoundUnityNoteSequence source;
        [NonSerialized] internal int revision;

        /// <summary>Whether there is anything to play.</summary>
        public bool IsEmpty => parts == null || parts.Count == 0;

        /// <summary>The length in bars.</summary>
        public double Bars => beatsPerBar > 0 ? lengthBeats / beatsPerBar : 0;

        /// <summary>A copy that shares nothing with this one, with its notes and points in order.</summary>
        /// <returns>The copy.</returns>
        public NotePhrase Clone()
        {
            var copy = JsonUtility.FromJson<NotePhrase>(JsonUtility.ToJson(this));
            copy.Sort();
            return copy;
        }

        /// <summary>Puts notes and control points in order. Playback relies on it.</summary>
        public void Sort()
        {
            if (parts == null) return;
            foreach (var part in parts) part.Sort();
        }

        /// <summary>
        /// How far past a bar line the last note may ring, in beats, without adding a bar to the phrase.
        /// </summary>
        internal const double BarTolerance = 0.25;

        /// <summary>Takes away the whole empty bars before the first note of the phrase.</summary>
        /// <returns>How many bars were taken away.</returns>
        public int TrimStart()
        {
            var first = double.MaxValue;
            foreach (var part in parts)
            {
                foreach (var note in part.notes) first = Math.Min(first, note.start);
            }
            var bar = beatsPerBar > 0 ? beatsPerBar : 4;
            // A note played slightly ahead of a bar line belongs to the bar it leads into.
            var bars = first < double.MaxValue ? (int)Math.Floor((first + BarTolerance) / bar) : 0;
            if (bars <= 0) return 0;
            foreach (var part in parts) part.Shift(-bars * bar);
            FitLength();
            return bars;
        }

        /// <summary>Makes the phrase as many whole bars as its enabled parts need, and at least one.</summary>
        public void FitLength()
        {
            double end = 0, lastStart = 0;
            foreach (var part in parts)
            {
                if (!part.enabled) continue;
                foreach (var note in part.notes)
                {
                    end = Math.Max(end, note.start + note.length);
                    lastStart = Math.Max(lastStart, note.start);
                }
            }
            var bar = beatsPerBar > 0 ? beatsPerBar : 4;
            lengthBeats = Math.Max(1, Math.Max(Math.Ceiling((end - BarTolerance) / bar), Math.Floor(lastStart / bar) + 1)) * bar;
        }

        /// <summary>
        /// Reads a Standard MIDI File. Every track gives one part, or one part per channel when it holds
        /// several, and every controller gives a control curve with no channel assigned. Tracks with one name
        /// that play one after the other become a single part. Notes held by the sustain pedal are lengthened.
        /// </summary>
        /// <param name="bytes">The contents of the file.</param>
        /// <param name="warnings">Filled with what the file holds and the phrase does not, when given.</param>
        /// <returns>The phrase.</returns>
        /// <exception cref="FormatException">The bytes are not a Standard MIDI File.</exception>
        public static NotePhrase FromMidi(byte[] bytes, List<string> warnings = null)
            => MidiFileReader.Read(bytes, warnings);
    }

    /// <summary>
    /// A phrase kept as an asset: imported from a MIDI file or written by hand, and played by a Score clip in
    /// Notes mode. A running clip plays its own copy, so the asset stays as it was saved.
    /// </summary>
    [CreateAssetMenu(fileName = "NewNoteSequence", menuName = "CsoundUnity/Note Sequence")]
    public class CsoundUnityNoteSequence : ScriptableObject
    {
        /// <summary>The version <see cref="schemaVersion"/> holds in an asset saved now.</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>The version of the format this asset was saved with.</summary>
        [HideInInspector] public int schemaVersion = CurrentSchemaVersion;

        /// <summary>The music.</summary>
        [Tooltip("The music.")]
        public NotePhrase phrase = new NotePhrase();

        /// <summary>The version being edited during Play, which the running clips follow. The asset keeps its own.</summary>
        [NonSerialized] internal NotePhrase draft;

        /// <summary>Goes up with every edit, so that a running clip knows its copy is out of date.</summary>
        [NonSerialized] internal int revision;

        /// <summary>What plays alone, as the index of a part and a key of it, or <see cref="WholePart"/>.</summary>
        [NonSerialized] internal readonly HashSet<(int part, int midi)> solo = new HashSet<(int part, int midi)>();
        internal const int WholePart = -1;

        /// <summary>The music as it is being edited: the draft when there is one, the asset's otherwise.</summary>
        internal NotePhrase Current => draft ?? phrase;

#if UNITY_EDITOR
        [NonSerialized] internal double playingBeat;
        [NonSerialized] internal int playingFrame = -1;
        [NonSerialized] internal CsoundUnity playingOn;
#endif

        /// <summary>The copy a running clip plays.</summary>
        internal NotePhrase CopyToPlay()
        {
            var copy = Current.Clone();
            copy.source = this;
            copy.revision = revision;
            DropLostSolos();
            if (solo.Count > 0) Isolate(copy);
            return copy;
        }

        /// <summary>Ends the solo of what is no longer there, which would silence everything else.</summary>
        internal void DropLostSolos() => solo.RemoveWhere(s =>
            s.part >= Current.parts.Count || s.midi != WholePart && Current.parts[s.part].SoundOf(s.midi) == null);

        private void Isolate(NotePhrase copy)
        {
            for (var i = 0; i < copy.parts.Count; i++)
            {
                var part = copy.parts[i];
                part.enabled = solo.Contains((i, WholePart));
                if (part.enabled || !part.IsDrums) continue;
                // Keys with no sound of their own get one, so that they can be silent too.
                part.MakeDrums();
                foreach (var sound in part.sounds)
                {
                    sound.enabled = solo.Contains((i, sound.midi));
                    part.enabled |= sound.enabled;
                }
            }
        }
    }

    /// <summary>The names General MIDI gives to drum keys.</summary>
    internal static class DrumNames
    {
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { 35, "Kick 2" }, { 36, "Kick" }, { 37, "Side Stick" }, { 38, "Snare" }, { 39, "Clap" }, { 40, "Snare 2" },
            { 41, "Floor Tom Low" }, { 42, "Hi-Hat Closed" }, { 43, "Floor Tom High" }, { 44, "Hi-Hat Pedal" },
            { 45, "Tom Low" }, { 46, "Hi-Hat Open" }, { 47, "Tom Mid Low" }, { 48, "Tom Mid High" }, { 49, "Crash" },
            { 50, "Tom High" }, { 51, "Ride" }, { 52, "China" }, { 53, "Ride Bell" }, { 54, "Tambourine" },
            { 55, "Splash" }, { 56, "Cowbell" }, { 57, "Crash 2" }, { 58, "Vibraslap" }, { 59, "Ride 2" },
            { 60, "Bongo High" }, { 61, "Bongo Low" }, { 62, "Conga Mute" }, { 63, "Conga High" }, { 64, "Conga Low" },
            { 65, "Timbale High" }, { 66, "Timbale Low" }, { 67, "Agogo High" }, { 68, "Agogo Low" }, { 69, "Cabasa" },
            { 70, "Maracas" }, { 75, "Claves" }, { 76, "Wood Block High" }, { 77, "Wood Block Low" }, { 80, "Triangle Mute" },
            { 81, "Triangle" }
        };

        public static string Of(int midi) => Names.TryGetValue(midi, out var name) ? name : MusicUtils.MidiToNoteName(midi);
    }
}

#endif
