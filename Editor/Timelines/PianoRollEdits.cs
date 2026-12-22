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
using System.Linq;
using Csound.Unity.Timelines;

namespace Csound.Unity
{
    /// <summary>
    /// What the piano roll does to the notes and the curves of a part. Selections are sets of note indices;
    /// an edit puts the notes back in order and returns where the selected ones ended up.
    /// </summary>
    internal static class PianoRollEdits
    {
        internal const double ShortestNote = 1 / 32.0;

        /// <summary>The nearest line of the grid, or the beat itself when the grid is off.</summary>
        public static double Snap(double beat, double grid) => grid > 0 ? Math.Round(beat / grid) * grid : beat;

        /// <summary>The start of the cell of the grid the beat falls in.</summary>
        public static double SnapDown(double beat, double grid) => grid > 0 ? Math.Floor(beat / grid + 1e-6) * grid : beat;

        /// <summary>
        /// The next wider spacing for the lines of the grid. It always lands on the beats, then on the bars, so
        /// that triplets and bars of three never drift away from them.
        /// </summary>
        public static double Coarser(double step, double bar)
        {
            if (step >= bar) return step * 2;
            var whole = step < 1 ? Math.Min(1, bar) : bar;
            var times = whole / (step * 2);
            return times >= 1 - 1e-6 && Math.Abs(times - Math.Round(times)) < 1e-6 ? step * 2 : whole;
        }

        /// <summary>Changes the selected notes, or adds changed copies of them.</summary>
        public static HashSet<int> Transform(NotePart part, ICollection<int> selected, Func<PhraseNote, PhraseNote> change, bool copy = false)
        {
            var changed = selected.Where(i => i >= 0 && i < part.notes.Count).Select(i => change(part.notes[i])).ToList();
            if (!copy) Delete(part, selected);
            return Insert(part, changed);
        }

        /// <summary>Adds notes and selects them.</summary>
        public static HashSet<int> Insert(NotePart part, IEnumerable<PhraseNote> notes)
        {
            var all = part.notes.Select(n => (note: n, added: false)).Concat(notes.Select(n => (note: n, added: true)))
                .OrderBy(n => n.note.start).ThenBy(n => n.note.midi).ToList();
            part.notes = all.Select(n => n.note).ToList();
            return new HashSet<int>(Enumerable.Range(0, all.Count).Where(i => all[i].added));
        }

        public static HashSet<int> Delete(NotePart part, ICollection<int> selected)
        {
            part.notes = part.notes.Where((_, i) => !selected.Contains(i)).ToList();
            return new HashSet<int>();
        }

        /// <summary>
        /// Limits a move so that the group keeps its shape: no note goes before the start, past the last beat
        /// or off the rows.
        /// </summary>
        public static (double beats, int rows) LimitMove(IEnumerable<PhraseNote> notes, Func<int, int> rowOf, int rowCount,
            double lengthBeats, double beats, int rows)
        {
            double first = double.MaxValue, last = 0;
            int top = int.MaxValue, bottom = 0;
            foreach (var note in notes)
            {
                first = Math.Min(first, note.start);
                last = Math.Max(last, note.start);
                top = Math.Min(top, rowOf(note.midi));
                bottom = Math.Max(bottom, rowOf(note.midi));
            }
            if (top == int.MaxValue) return (0, 0);
            beats = Math.Max(-first, Math.Min(beats, Math.Max(0, lengthBeats - ShortestNote - last)));
            return (beats, Math.Max(-top, Math.Min(rows, rowCount - 1 - bottom)));
        }

        public static PhraseNote Resize(PhraseNote note, double beats)
        {
            note.length = Math.Max(ShortestNote, note.length + beats);
            return note;
        }

        public static PhraseNote WithVelocity(PhraseNote note, float velocity)
        {
            // A velocity of 0 is a note off in MIDI, and no note at all to an instrument.
            note.velocity = Math.Max(1 / 127f, Math.Min(1f, velocity));
            return note;
        }

        /// <summary>Puts the starts on the grid. A note keeps its length.</summary>
        public static PhraseNote Quantize(PhraseNote note, double grid, double lengthBeats)
        {
            var start = Snap(note.start, grid);
            note.start = start >= lengthBeats ? SnapDown(note.start, grid) : start;
            return note;
        }

        /// <summary>How far after itself a selection is repeated: its span, in whole cells of the grid.</summary>
        public static double Span(IEnumerable<PhraseNote> notes, double grid)
        {
            var all = notes.ToList();
            if (all.Count == 0) return 0;
            var span = all.Max(n => n.start + n.length) - all.Min(n => n.start);
            var cell = grid > 0 ? grid : 0.25;
            // Notes played slightly long do not push the copy one cell further.
            return Math.Max(1, Math.Ceiling(span / cell - 0.25)) * cell;
        }

        /// <summary>
        /// The points a stroke of the mouse leaves: one on each line of the grid it crosses, or one at the start of
        /// its cell when it crosses none.
        /// </summary>
        /// <param name="drawn">The stroke, a value for each pixel from left to right.</param>
        /// <param name="cell">The spacing of the grid.</param>
        /// <param name="lengthBeats">Where the phrase ends.</param>
        public static List<ControlPoint> Stroke(IReadOnlyList<ControlPoint> drawn, double cell, double lengthBeats)
        {
            var points = new List<ControlPoint>();
            if (drawn.Count == 0) return points;
            var line = SnapDown(drawn[0].beat, cell);
            var pixel = drawn.Count > 1 ? drawn[1].beat - drawn[0].beat : 0;
            if (drawn[0].beat - line <= pixel) Add(line, drawn[0].value);
            foreach (var point in drawn)
            {
                var next = SnapDown(point.beat, cell);
                if (next <= line + 1e-6) continue;
                line = next;
                Add(line, point.value);
            }
            if (points.Count == 0) Add(line, drawn[drawn.Count - 1].value);
            return points;

            void Add(double beat, float value)
            {
                if (beat <= lengthBeats) points.Add(new ControlPoint { beat = beat, value = value });
            }
        }

        /// <summary>Writes values over a stretch of a curve, in place of the points it had there.</summary>
        /// <param name="lane">The curve.</param>
        /// <param name="points">The values.</param>
        /// <param name="until">Where the stretch ends, when it goes past the last value.</param>
        public static void Draw(ControlLane lane, IEnumerable<ControlPoint> points, double until = 0)
        {
            var drawn = points.OrderBy(p => p.beat).ToList();
            if (drawn.Count == 0) return;
            until = Math.Max(until, drawn[drawn.Count - 1].beat) + 1e-6;
            lane.points.RemoveAll(p => p.beat >= drawn[0].beat - 1e-6 && p.beat <= until);
            var after = lane.points.FindIndex(p => p.beat > drawn[0].beat);
            lane.points.InsertRange(after < 0 ? lane.points.Count : after, drawn);
        }
    }
}

#endif
