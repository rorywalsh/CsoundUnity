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
using System.Text;
using UnityEngine;

namespace Csound.Unity.Timelines
{
    public partial class CsoundUnityScorePlayableBehaviour
    {
        /// <summary>The sequence a clip in Notes mode plays, unless it holds its own <see cref="notes"/>.</summary>
        [Tooltip("The sequence a clip in Notes mode plays.")]
        public CsoundUnityNoteSequence noteSequence;

        /// <summary>
        /// On a clip asset, notes that belong to this clip alone and play instead of
        /// <see cref="noteSequence"/>; empty by default. On a running clip, the copy that is playing.
        /// </summary>
        [HideInInspector] public NotePhrase notes = new NotePhrase();

        internal const double DefaultNotesLookahead = 0.1;

        /// <summary>What Notes mode carries from frame to frame, and across a rebuild of the graph.</summary>
        internal sealed class NotesState
        {
            public NotePhraseCursor Cursor = new NotePhraseCursor();
            /// <summary>The cursor belongs to the controller's <see cref="INoteGuide"/>, which chooses the phrases.</summary>
            public bool Guided;
            /// <summary>Counts beats when the clip does not follow the controller's beat clock.</summary>
            public readonly CsoundUnitySharedBeatClock LocalClock = new CsoundUnitySharedBeatClock();
            public readonly Dictionary<ControlLane, float> Sent = new Dictionary<ControlLane, float>();
            public bool Anchored;
            public bool Shared;
            public int Epoch;
            public double Scale;
            public double Beat;
            /// <summary>The notes were chosen or changed by a script, so a rebuild must not bring the asset's back.</summary>
            public bool SetAtRuntime;
        }

        /// <summary>A sequence asked for while the clip was not being evaluated, kept until it is.</summary>
        private sealed class NotesRequest
        {
            public NotePhrase Phrase;
            public NoteSwitchTime Time;
            public NoteSwitchEntry Entry;
        }

        private NotesState _notesState;
        private NotesRequest _notesRequest;
        private bool _notesFromStart;
        private readonly List<NotePhraseCursor.Due> _dueNotes = new List<NotePhraseCursor.Due>();
        private readonly StringBuilder _noteLines = new StringBuilder();

        #region Notes API

        /// <summary>Whether a sequence given to <see cref="SetSequence(CsoundUnityNoteSequence, NoteSwitchTime, NoteSwitchEntry)"/> is waiting for its moment.</summary>
        public bool HasPendingSequence => _notesRequest != null || _notesState != null && _notesState.Cursor.HasNext;

        /// <summary>Beats left before the waiting sequence starts, or -1 when none is waiting or the clip is not playing.</summary>
        public double BeatsToNextSequence => _notesState == null ? -1 : _notesState.Cursor.BeatsToNext(_notesState.Beat);

        /// <summary>Where the clip is inside the phrase it plays, in beats, or -1 when it is not playing one.</summary>
        public double PhraseBeat => IsCurrentlyActive && _notesState != null && _notesState.Anchored &&
            _notesState.Cursor.TryPosition(_notesState.Beat, out var position) ? position : -1;

        /// <summary>Makes this clip play another sequence. Notes that are already sounding end on their own.</summary>
        /// <param name="sequence">The sequence. The clip plays a copy of it.</param>
        /// <param name="at">When to move on to it. A clip that is not playing starts with it.</param>
        /// <param name="from">Where the new sequence starts from.</param>
        /// <returns>False when the clip is not in Notes mode or the sequence is missing.</returns>
        public bool SetSequence(CsoundUnityNoteSequence sequence, NoteSwitchTime at = NoteSwitchTime.NextBar,
            NoteSwitchEntry from = NoteSwitchEntry.Start)
            => sequence != null && Ask(sequence.CopyToPlay(), at, from);

        /// <summary>Makes this clip play another phrase, for music built or changed by a script.</summary>
        /// <param name="phrase">The phrase. The clip plays a copy of it.</param>
        /// <param name="at">When to move on to it. A clip that is not playing starts with it.</param>
        /// <param name="from">Where the new phrase starts from.</param>
        /// <returns>False when the clip is not in Notes mode or the phrase is missing.</returns>
        public bool SetSequence(NotePhrase phrase, NoteSwitchTime at = NoteSwitchTime.NextBar,
            NoteSwitchEntry from = NoteSwitchEntry.Start)
            => phrase != null && Ask(phrase.Clone(), at, from);

        private bool Ask(NotePhrase copy, NoteSwitchTime at, NoteSwitchEntry from)
        {
            if (scoreInfo.mode != ScoreMode.Notes) return false;
            if (_notesState != null && _notesState.Guided)
            {
                Debug.LogWarning($"[CsoundUnity][Timelines] \"{trackName}\" plays what the adaptive music chooses: ask its player for another section instead.");
                return false;
            }
            // Between a rebuild of the graph and its first frame the clip is new and has no position yet.
            if (IsCurrentlyActive && _notesState != null && _notesState.Anchored) _notesState.Cursor.Queue(copy, at, from);
            else _notesRequest = new NotesRequest { Phrase = copy, Time = at, Entry = from };
            return true;
        }

        internal bool HasNotesRequest => _notesRequest != null;

        /// <summary>Takes over the sequence asked of the clip this one replaces, when its graph was rebuilt.</summary>
        internal void TakeNotesRequest(CsoundUnityScorePlayableBehaviour replaced)
        {
            if (replaced == this || _notesRequest != null) return;
            _notesRequest = replaced._notesRequest;
            replaced._notesRequest = null;
        }

        /// <summary>Forgets a sequence that is still waiting.</summary>
        public void CancelPendingSequence()
        {
            _notesRequest = null;
            _notesState?.Cursor.CancelNext();
        }

        /// <summary>Adds a note to the phrase that is playing. It lasts until the graph is built again.</summary>
        /// <param name="part">The index of the part in <see cref="NotePhrase.parts"/>.</param>
        /// <param name="note">The note.</param>
        /// <returns>The index of the note in its part, or -1 when there is no such part.</returns>
        public int AddNote(int part, PhraseNote note)
        {
            if (!TryPart(part, out var target)) return -1;
            NotesChanged();
            return target.Add(note);
        }

        /// <summary>Removes a note from the phrase that is playing.</summary>
        /// <param name="part">The index of the part in <see cref="NotePhrase.parts"/>.</param>
        /// <param name="index">The index of the note in its part.</param>
        /// <returns>False when there is no such note.</returns>
        public bool RemoveNote(int part, int index)
        {
            if (!TryPart(part, out var target) || index < 0 || index >= target.notes.Count) return false;
            target.notes.RemoveAt(index);
            NotesChanged();
            return true;
        }

        /// <summary>Replaces a note of the phrase that is playing.</summary>
        /// <param name="part">The index of the part in <see cref="NotePhrase.parts"/>.</param>
        /// <param name="index">The index of the note in its part.</param>
        /// <param name="note">What it becomes.</param>
        /// <returns>The note's index, which changes when its start does, or -1 when there is no such note.</returns>
        public int SetNote(int part, int index, PhraseNote note)
            => RemoveNote(part, index) ? AddNote(part, note) : -1;

        private bool TryPart(int index, out NotePart part)
        {
            part = notes?.parts != null && index >= 0 && index < notes.parts.Count ? notes.parts[index] : null;
            return part != null;
        }

        private void NotesChanged()
        {
            stateSetAtRuntime = true;
            // From here on the notes are the script's, and later edits of the asset are not theirs.
            notes.source = null;
            if (_notesState == null) _notesState = new NotesState();
            _notesState.SetAtRuntime = true;
            _notesState.Cursor.Replace(notes);
        }

        #endregion Notes API

        #region Notes scheduling

        /// <summary>Gives a running clip its own copy of the notes its asset plays.</summary>
        internal void CopyNotesFrom(CsoundUnityScorePlayableBehaviour template)
        {
            var plays = template.scoreInfo != null && template.scoreInfo.mode == ScoreMode.Notes;
            if (plays && template.HoldsOwnNotes) notes = template.notes.Clone();
            else notes = plays && template.noteSequence != null ? template.noteSequence.CopyToPlay() : new NotePhrase();
        }

        /// <summary>What a clip asset plays: its own notes when it has any, its sequence otherwise.</summary>
        internal NotePhrase AuthoredNotes
            => HoldsOwnNotes ? notes : noteSequence != null ? noteSequence.Current : null;

        internal bool HoldsOwnNotes => notes != null && !notes.IsEmpty;

        private void RestartNotes()
        {
            if (_notesState != null && _notesState.Guided) return;
            // What was waiting for its moment is what the clip starts over with.
            var waiting = _notesState?.Cursor.Next;
            if (waiting != null && _notesRequest == null) _notesRequest = new NotesRequest { Phrase = waiting };
            var setAtRuntime = _notesState != null && _notesState.SetAtRuntime;
            _notesState = new NotesState { SetAtRuntime = setAtRuntime };
            _notesFromStart = true;
        }

        private void ResumeNotes(NotesState state)
        {
            _notesFromStart = false;
            if (state == null) return;
            _notesState = state;
            if (state.Guided) notes = state.Cursor.Phrase ?? notes;
            else if (state.SetAtRuntime && state.Cursor.Phrase != null) notes = state.Cursor.Phrase;
            else state.Cursor.Replace(notes);
        }

        private void ScheduleNotes(double currentTime, double clipDur)
        {
            var guided = _eventController != null && _eventController.Guide != null ? _eventController.Guide.CursorOf(track) : null;
            if (guided != null)
            {
                ScheduleGuidedNotes(guided);
                return;
            }
            if (_notesState == null || _notesState.Guided) _notesState = new NotesState();
            var state = _notesState;
            var cursor = state.Cursor;
            cursor.PlayOnce = scoreInfo.notesPlayOnce;

            var controller = _tempoProvider as CsoundUnityTimelineController;
            var shared = IsUsingSharedBeatClock;
            var frame = shared ? controller.SampleBeatClock() : state.LocalClock.Sample(currentTime, EffectiveBpm);
            var scale = shared ? Math.Max(1.0, frame.Bpm * Math.Max(0.001, tempoScale)) / frame.Bpm : 1.0;
            var beat = frame.Beat * scale;

            if (!state.Anchored || state.Epoch != frame.Epoch && state.Shared == shared)
            {
                // A new epoch is a clock that went back: the clip starts over from where it is now.
                var waiting = _notesRequest?.Phrase ?? cursor.Next;
                if (waiting != null)
                {
                    notes = waiting;
                    _notesRequest = null;
                    state.SetAtRuntime = stateSetAtRuntime = true;
                }
                var origin = NotesOrigin(frame, scale, currentTime);
                cursor.Start(notes, origin, _notesFromStart ? origin : beat);
                _notesFromStart = false;
                state.Anchored = true;
            }
            else if (state.Shared != shared)
            {
                cursor.Shift(beat - state.Beat);
            }
            else if (state.Scale != scale)
            {
                cursor.Shift(frame.Beat * (scale - state.Scale));
            }
            state.Shared = shared;
            state.Epoch = frame.Epoch;
            state.Scale = scale;
            state.Beat = beat;
            _sharedBeatCursor = new CsoundUnitySharedBeatCursor { Initialized = shared, Epoch = frame.Epoch };

            if (_notesRequest != null)
            {
                cursor.Queue(_notesRequest.Phrase, _notesRequest.Time, _notesRequest.Entry);
                _notesRequest = null;
            }

            // Onsets are in real seconds, the end of the clip in the director's.
            var positionBpm = shared && controller.IsUsingMusicalTransport ? frame.PreviousBpm : frame.Bpm;
            var remaining = (clipDur - currentTime) * positionBpm / frame.Bpm;
            var lookahead = LookaheadOf(scoreInfo);
            FollowEdits(cursor);
            if (cursor.Take(beat, frame.Bpm * scale, lookahead, remaining, _dueNotes))
            {
                notes = cursor.Phrase;
                state.SetAtRuntime = true;
                state.Sent.Clear();
                stateSetAtRuntime = true;
                if (verboseLog) Debug.Log($"[CsoundScore] NOTES-SWITCH  beat={beat:F4}  origin={cursor.Origin:F4}  length={notes.lengthBeats:F2}");
            }

            SendDueNotes();
            SendControls(beat);
            ShowPlaying(cursor, beat);
        }

        /// <summary>
        /// Plays the phrases the guide chooses, on beats that go on across a loop of the Timeline. The end of the
        /// clip holds nothing back: where the Timeline loops, the clip that starts over is this one.
        /// </summary>
        private void ScheduleGuidedNotes(NotePhraseCursor cursor)
        {
            if (_notesState == null || !_notesState.Guided) _notesState = new NotesState { Guided = true, Anchored = true };
            var state = _notesState;
            state.Cursor = cursor;
            var frame = _eventController.SampleBeatClock();
            state.Beat = frame.Continuous;
            _notesRequest = null;

            FollowEdits(cursor);
            var lookahead = LookaheadOf(scoreInfo);
            if (cursor.Take(state.Beat, frame.Bpm, lookahead, double.PositiveInfinity, _dueNotes)) state.Sent.Clear();
            if (cursor.Phrase == null) return;

            notes = cursor.Phrase;
            _dueNotes.RemoveAll(due => !IsHeard(due));
            SendDueNotes();
            SendControls(state.Beat);
            ShowPlaying(cursor, state.Beat);
        }

        /// <summary>A note is heard when its part is, and so is its sound when the part is a drum kit.</summary>
        private bool IsHeard(NotePhraseCursor.Due due)
            => _eventController.IsHeard(track, PartName(due.Part.name, due.Part.instrument), due.Delay, due.Part.SoundOf(due.Note.midi)?.name);

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void ShowPlaying(NotePhraseCursor cursor, double beat)
        {
#if UNITY_EDITOR
            var playing = notes.source;
            if (playing == null || !cursor.TryPosition(beat, out var position)) return;
            playing.playingBeat = position;
            playing.playingFrame = Time.frameCount;
            playing.playingOn = _csound;
#endif
        }

        /// <summary>Takes a new copy of a sequence that was edited after this clip took its own.</summary>
        private void FollowEdits(NotePhraseCursor cursor)
        {
            if (IsOutOfDate(cursor.Phrase))
            {
                notes = cursor.Phrase.source.CopyToPlay();
                cursor.Replace(notes);
                _notesState.Sent.Clear();
            }
            if (IsOutOfDate(cursor.Next)) cursor.ReplaceNext(cursor.Next.source.CopyToPlay());
        }

        private static bool IsOutOfDate(NotePhrase phrase)
            => phrase != null && phrase.source != null && phrase.source.revision != phrase.revision;

        /// <summary>
        /// The beat the clip starts on. The clock is sampled once a frame, so the start of a clip placed on
        /// the grid comes out a fraction of a frame away from it, and is put back on the sixteenth.
        /// </summary>
        private static double NotesOrigin(CsoundUnitySharedBeatClock.Frame frame, double scale, double clipAge)
        {
            var origin = frame.BeatAtRecentTime(frame.Time - Math.Max(0, clipAge)) * scale;
            var onGrid = Math.Round(origin * 4) / 4;
            var frameBeats = Math.Max(0, frame.Time - frame.PreviousTime) * frame.PreviousBpm / 60.0 * scale;
            return Math.Abs(origin - onGrid) <= Math.Min(frameBeats, 0.125) + 1e-6 ? onGrid : origin;
        }

        /// <summary>Sends the notes of this frame as one string, so that a chord reaches Csound whole.</summary>
        private void SendDueNotes()
        {
            _noteLines.Clear();
            foreach (var due in _dueNotes)
            {
                if (string.IsNullOrWhiteSpace(due.Part.InstrumentOf(due.Note.midi))) continue;
                if (_noteLines.Length > 0) _noteLines.Append('\n');
                due.Part.AppendScoreLine(_noteLines, due.Note, due.Delay, due.Seconds);
            }
            if (_noteLines.Length == 0) return;

            var lines = _noteLines.ToString();
            if (verboseLog) Debug.Log($"[CsoundScore] NOTES  {lines}");
            _csound.SendScoreEvent(lines);

            if (_eventController == null) return;
            foreach (var due in _dueNotes)
            {
                var instrument = due.Part.InstrumentOf(due.Note.midi);
                if (string.IsNullOrWhiteSpace(instrument)) continue;
                _eventController.PublishNote(this, _csound, instrument, due.Delay, due.Seconds,
                    Csound.Unity.Utilities.MusicUtils.MidiToHz(due.Note.midi), due.Note.velocity, due.Part.PanOf(due.Note.midi),
                    -1, due.PartIndex, due.Part.name, due.NoteIndex);
            }
        }

        /// <summary>
        /// Writes the control curves, each only when its value moves, so that a channel someone else sets
        /// keeps what it was given until the curve has something new to say.
        /// </summary>
        private void SendControls(double beat)
        {
            if (!_notesState.Cursor.TryPosition(beat, out var position)) return;
            // A phrase that is about to come in writes its curves a little early, for notes that read them as they start.
            var ahead = Math.Max(0, _notesState.Cursor.Origin - beat);
            foreach (var part in notes.parts)
            {
                if (!part.enabled) continue;
                var heard = _eventController == null || _eventController.IsHeardAfter(track, PartName(part.name, part.instrument), ahead);
                foreach (var lane in part.controls)
                {
                    if (!heard)
                    {
                        // A part that comes back writes its curves again, whatever moved the channels meanwhile.
                        _notesState.Sent.Remove(lane);
                        continue;
                    }
                    if (string.IsNullOrEmpty(lane.channel) || !lane.TryEvaluate(position, out var value)) continue;
                    if (_notesState.Sent.TryGetValue(lane, out var last) && last == value) continue;
                    _notesState.Sent[lane] = value;
                    _csound.SetChannel(lane.channel, value);
                }
            }
        }

        #endregion Notes scheduling
    }
}

#endif
