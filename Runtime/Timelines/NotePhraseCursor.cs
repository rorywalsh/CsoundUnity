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

namespace Csound.Unity.Timelines
{
    /// <summary>When a clip in Notes mode moves on to the sequence it was given.</summary>
    public enum NoteSwitchTime
    {
        /// <summary>As soon as the notes already sent allow, about a tenth of a second.</summary>
        Immediate,
        /// <summary>On the next beat.</summary>
        NextBeat,
        /// <summary>On the next bar.</summary>
        NextBar,
        /// <summary>When the phrase that is playing comes to its end.</summary>
        EndOfPhrase
    }

    /// <summary>Where the new sequence starts from.</summary>
    public enum NoteSwitchEntry
    {
        /// <summary>From its first beat.</summary>
        Start,
        /// <summary>From the point the current one has reached, for two versions of the same music.</summary>
        SamePoint
    }

    /// <summary>
    /// Works out which notes of a phrase are due. It keeps one position, the beat up to which every note has
    /// been handed out, and each call hands out the notes between there and the lookahead: a note is taken
    /// exactly once however the frames fall, and notes can be added or removed while it runs.
    /// </summary>
    internal sealed class NotePhraseCursor
    {
        internal struct Due
        {
            public NotePart Part;
            public int PartIndex;
            public int NoteIndex;
            public PhraseNote Note;
            /// <summary>Seconds from now until the note sounds.</summary>
            public double Delay;
            /// <summary>How long the note lasts, in seconds.</summary>
            public double Seconds;
        }

        /// <summary>How late, in seconds, a note may still be sent after a stall. Older ones are dropped.</summary>
        internal const double MaxLate = 0.15;

        private const double Epsilon = 1e-9;

        public NotePhrase Phrase { get; private set; }
        public bool PlayOnce;

        /// <summary>The beat at which the current phrase started.</summary>
        public double Origin { get; private set; }

        private double _grid;
        private double _taken;

        private NotePhrase _next;
        private NoteSwitchTime _nextTime;
        private NoteSwitchEntry _nextEntry;
        private double _nextBeat;
        private double? _nextOrigin;

        public NotePhrase Next => _next;
        public bool HasNext => _next != null;

        /// <summary>How many beats are left before the switch, or -1 when none is waiting.</summary>
        public double BeatsToNext(double beat) => _next == null ? -1 : Math.Max(0, _nextBeat - beat);

        /// <param name="phrase">What to play.</param>
        /// <param name="origin">The beat its first beat falls on, which is also where bars are counted from.</param>
        /// <param name="from">The beat to start handing out notes at.</param>
        public void Start(NotePhrase phrase, double origin, double from)
        {
            Phrase = phrase;
            Origin = _grid = origin;
            _taken = from;
            _next = null;
        }

        /// <summary>Puts another phrase in place of the current one, at the point it has reached.</summary>
        public void Replace(NotePhrase phrase) => Phrase = phrase;

        /// <summary>Puts another version of the phrase that is waiting in its place.</summary>
        public void ReplaceNext(NotePhrase phrase) => _next = phrase;

        /// <summary>Moves every position, for a beat axis that has just been rescaled.</summary>
        public void Shift(double beats)
        {
            Origin += beats;
            _grid += beats;
            _taken += beats;
            _nextBeat += beats;
            _nextOrigin += beats;
        }

        public void Queue(NotePhrase phrase, NoteSwitchTime time, NoteSwitchEntry entry)
        {
            _next = phrase;
            _nextTime = time;
            _nextEntry = entry;
            _nextOrigin = null;
            _nextBeat = NextBoundary();
        }

        /// <summary>Puts another phrase in line for a beat that was chosen outside.</summary>
        /// <param name="phrase">What to play.</param>
        /// <param name="beat">When to move on to it.</param>
        /// <param name="origin">The beat its first beat falls on, before the switch for one that comes in halfway.</param>
        public void QueueAt(NotePhrase phrase, double beat, double origin)
        {
            _next = phrase;
            _nextBeat = beat;
            _nextOrigin = origin;
        }

        public void CancelNext() => _next = null;

        /// <summary>The first end of the phrase past the notes handed out so far.</summary>
        public double NextEnd => Origin + (Math.Floor((_taken - Origin) / Phrase.lengthBeats + Epsilon) + 1) * Phrase.lengthBeats;

        private double NextBoundary()
        {
            if (Phrase == null) return _taken;
            switch (_nextTime)
            {
                case NoteSwitchTime.NextBeat: return Boundary(_grid, 1);
                case NoteSwitchTime.NextBar: return Boundary(_grid, Phrase.beatsPerBar);
                case NoteSwitchTime.EndOfPhrase: return Boundary(Origin, Phrase.lengthBeats);
                default: return _taken;
            }
        }

        private double Boundary(double from, double unit)
            => unit > 0 ? from + Math.Ceiling((_taken - from) / unit - Epsilon) * unit : _taken;

        /// <summary>The position inside the phrase, in beats. False when a phrase that plays once has ended.</summary>
        public bool TryPosition(double beat, out double position)
        {
            position = beat - Origin;
            if (Phrase == null || Phrase.lengthBeats <= 0) return false;
            if (position < 0) position = 0;
            if (position < Phrase.lengthBeats) return true;
            if (PlayOnce) return false;
            position -= Math.Floor(position / Phrase.lengthBeats) * Phrase.lengthBeats;
            return true;
        }

        /// <summary>Hands out the notes that are due.</summary>
        /// <param name="beat">Where the music is now.</param>
        /// <param name="bpm">The tempo it is moving at.</param>
        /// <param name="lookahead">How far ahead to take notes, in seconds.</param>
        /// <param name="remaining">How much of the clip is left, in seconds. Nothing is taken past its end.</param>
        /// <param name="due">Cleared and filled with the notes.</param>
        /// <returns>True when the music moved on to the phrase that was waiting.</returns>
        public bool Take(double beat, double bpm, double lookahead, double remaining, List<Due> due)
        {
            due.Clear();
            if (Phrase == null && _next == null || !(bpm > 0) || double.IsNaN(beat) || double.IsInfinity(beat)) return false;

            var secondsPerBeat = 60.0 / bpm;
            var horizon = beat + Math.Min(Math.Max(0, lookahead), remaining) / secondsPerBeat;
            _taken = Math.Max(_taken, beat - MaxLate / secondsPerBeat);

            var switched = false;
            while (true)
            {
                if (_next != null && _nextBeat <= _taken + Epsilon)
                {
                    Phrase = _next;
                    _next = null;
                    if (_nextOrigin.HasValue) Origin = _grid = _nextOrigin.Value;
                    else if (_nextEntry == NoteSwitchEntry.Start) Origin = _grid = _nextBeat;
                    switched = true;
                }
                if (_taken >= horizon) return switched;

                var to = _next != null ? Math.Min(horizon, _nextBeat) : horizon;
                Collect(_taken, to, beat, secondsPerBeat, due);
                _taken = to;
            }
        }

        private void Collect(double from, double to, double beat, double secondsPerBeat, List<Due> due)
        {
            if (Phrase == null || Phrase.IsEmpty || !(Phrase.lengthBeats > 0)) return;
            var length = Phrase.lengthBeats;

            var pass = Math.Max(0, Math.Floor((from - Origin) / length) - 1);
            for (; ; pass++)
            {
                var start = Origin + pass * length;
                if (start >= to || (PlayOnce && pass > 0)) return;

                for (var p = 0; p < Phrase.parts.Count; p++)
                {
                    var part = Phrase.parts[p];
                    if (!part.enabled) continue;
                    for (var n = part.FirstNoteAt(from - start - Epsilon); n < part.notes.Count; n++)
                    {
                        var note = part.notes[n];
                        var onset = start + note.start;
                        if (note.start >= length || onset >= to) break;
                        if (onset < from || part.SoundOf(note.midi)?.enabled == false) continue;
                        due.Add(new Due
                        {
                            Part = part, PartIndex = p, NoteIndex = n, Note = note,
                            Delay = Math.Max(0, (onset - beat) * secondsPerBeat),
                            Seconds = note.length * secondsPerBeat
                        });
                    }
                }
            }
        }
    }
}

#endif
