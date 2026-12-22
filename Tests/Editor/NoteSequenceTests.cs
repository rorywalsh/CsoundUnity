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
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Csound.Unity.Timelines;

namespace Csound.Unity.Tests
{
    /// <summary>
    /// The notes a phrase hands out: each exactly once however the frames fall, and from the right phrase on
    /// either side of a switch.
    /// </summary>
    public class NotePhraseCursorTests
    {
        private const double Bpm = 120, SecondsPerBeat = 0.5;

        private static NotePhrase Phrase(double beats, params (double start, int midi)[] notes)
        {
            var part = new NotePart { name = "part" };
            foreach (var (start, midi) in notes) part.Add(new PhraseNote(start, 0.25, midi));
            return new NotePhrase { lengthBeats = beats, parts = { part } };
        }

        private static NotePhrase Eighths(double beats, int midi)
            => Phrase(beats, Enumerable.Range(0, (int)(beats * 2)).Select(i => (i * 0.5, midi)).ToArray());

        /// <summary>Runs the cursor in frames of uneven length and returns the beat and pitch of every note.</summary>
        private static List<(double beat, int midi)> Run(NotePhraseCursor cursor, double fromBeat, double toBeat,
            double clipEnd = double.MaxValue, Action<double> eachFrame = null, int seed = 1)
        {
            var random = new System.Random(seed);
            var due = new List<NotePhraseCursor.Due>();
            var heard = new List<(double, int)>();
            for (var beat = fromBeat; beat < toBeat; beat += (0.004 + random.NextDouble() * 0.04) / SecondsPerBeat)
            {
                eachFrame?.Invoke(beat);
                cursor.Take(beat, Bpm, 0.1, (clipEnd - beat) * SecondsPerBeat, due);
                heard.AddRange(due.Select(d => (beat + d.Delay / SecondsPerBeat, d.Note.midi)));
            }
            return heard;
        }

        [Test]
        public void Every_note_is_taken_once_across_repeats([Values(1, 2, 3)] int seed)
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Phrase(3.7, (0, 60), (0, 64), (1.3, 62), (3.6999, 65)), 0, 0);

            var heard = Run(cursor, 0, 370, seed: seed);

            foreach (var midi in new[] { 60, 64, 62, 65 })
                Assert.That(heard.Count(n => n.midi == midi), Is.EqualTo(100).Within(1), $"note {midi}");
            var first = heard.Where(n => n.midi == 60).Select(n => n.beat).ToList();
            for (var i = 0; i < first.Count; i++) Assert.AreEqual(i * 3.7, first[i], 0.03);
        }

        [Test]
        public void A_switch_on_the_bar_starts_the_new_phrase_from_its_first_beat([Values(0.1, 3.0, 3.75, 3.9, 3.99)] double askedAt)
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Eighths(8, 60), 0, 0);
            var next = Phrase(4, (0, 72), (1, 73));
            var asked = false;

            var heard = Run(cursor, 0, 16, eachFrame: beat =>
            {
                if (asked || beat < askedAt) return;
                asked = true;
                cursor.Queue(next, NoteSwitchTime.NextBar, NoteSwitchEntry.Start);
            });

            // Asked for after 3.8, the notes already sent reach past beat 4 and the next bar is the one at 8.
            var at = askedAt < 3.8 ? 4 : 8;
            Assert.AreEqual(at, heard.First(n => n.midi == 72).beat, 1e-6);
            Assert.AreEqual(at + 1, heard.First(n => n.midi == 73).beat, 1e-6);
            Assert.AreEqual(at * 2, heard.Count(n => n.midi == 60));
            Assert.IsFalse(heard.Any(n => n.midi == 60 && n.beat >= at));
        }

        [Test]
        public void A_switch_can_keep_the_point_the_music_has_reached()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Eighths(8, 60), 0, 0);
            cursor.Queue(Phrase(8, (0, 70), (4, 74)), NoteSwitchTime.NextBar, NoteSwitchEntry.SamePoint);

            Run(cursor, 0, 1);
            cursor.Queue(Phrase(8, (0, 70), (4, 74)), NoteSwitchTime.NextBar, NoteSwitchEntry.SamePoint);
            var heard = Run(cursor, 1, 10);

            Assert.AreEqual(4, heard.First(n => n.midi == 74).beat, 1e-6);
            Assert.AreEqual(8, heard.First(n => n.midi == 70).beat, 1e-6);
        }

        [Test]
        public void A_switch_can_wait_for_the_end_of_the_phrase()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Eighths(12, 60), 2, 2);
            Run(cursor, 2, 3);
            cursor.Queue(Phrase(4, (0, 72)), NoteSwitchTime.EndOfPhrase, NoteSwitchEntry.Start);

            Assert.AreEqual(14, Run(cursor, 3, 20).First(n => n.midi == 72).beat, 1e-6);
        }

        [Test]
        public void A_phrase_that_plays_once_stops_at_its_end()
        {
            var cursor = new NotePhraseCursor { PlayOnce = true };
            cursor.Start(Eighths(4, 60), 0, 0);

            Assert.AreEqual(8, Run(cursor, 0, 20).Count);
            Assert.IsFalse(cursor.TryPosition(5, out _));
        }

        [Test]
        public void Nothing_starts_past_the_end_of_the_clip()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Eighths(4, 60), 0, 0);

            Assert.AreEqual(12, Run(cursor, 0, 6, clipEnd: 6).Count);
        }

        [Test]
        public void A_long_stall_drops_what_is_late_and_keeps_the_rest_in_place()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Eighths(4, 60), 0, 0);
            var due = new List<NotePhraseCursor.Due>();
            cursor.Take(0, Bpm, 0.1, 1000, due);

            cursor.Take(10.4, Bpm, 0.1, 1000, due);
            Assert.AreEqual(1, due.Count, "only the note at 10.5 is inside the window");
            Assert.AreEqual(0.05, due[0].Delay, 1e-6);
        }

        [Test]
        public void A_note_added_ahead_of_the_music_is_heard()
        {
            var phrase = Phrase(4, (0, 60));
            var cursor = new NotePhraseCursor();
            cursor.Start(phrase, 0, 0);
            Run(cursor, 0, 1);
            phrase.parts[0].Add(new PhraseNote(2, 1, 65));

            Assert.AreEqual(2, Run(cursor, 1, 4).First(n => n.midi == 65).beat, 1e-6);
        }
    }

    /// <summary>Reading Standard MIDI Files.</summary>
    public class MidiFileReaderTests
    {
        private static byte[] Variable(int value)
        {
            var bytes = new List<byte> { (byte)(value & 0x7F) };
            while ((value >>= 7) > 0) bytes.Insert(0, (byte)(value & 0x7F | 0x80));
            return bytes.ToArray();
        }

        private static byte[] Track(params (int delta, byte[] message)[] events)
        {
            var body = events.SelectMany(e => Variable(e.delta).Concat(e.message)).Concat(new byte[] { 0, 0xFF, 0x2F, 0 }).ToArray();
            return Encoding.ASCII.GetBytes("MTrk").Concat(BitConverter.GetBytes(body.Length).Reverse()).Concat(body).ToArray();
        }

        private static byte[] File(int format, params byte[][] tracks)
            => Encoding.ASCII.GetBytes("MThd").Concat(new byte[] { 0, 0, 0, 6, 0, (byte)format, 0, (byte)tracks.Length, 1, 0xE0 })
                .Concat(tracks.SelectMany(t => t)).ToArray();

        private static byte[] Meta(byte type, params byte[] data) => new byte[] { 0xFF, type, (byte)data.Length }.Concat(data).ToArray();
        private static byte[] Name(string name) => Meta(3, Encoding.UTF8.GetBytes(name));
        private static byte[] On(int channel, byte key, byte velocity = 127) => new[] { (byte)(0x90 | channel), key, velocity };
        private static byte[] Off(int channel, byte key) => new byte[] { (byte)(0x80 | channel), key, 0 };

        [Test]
        public void Tracks_become_parts_with_their_names_and_beats()
        {
            var phrase = NotePhrase.FromMidi(File(1,
                Track((0, Meta(0x51, 0x0A, 0x2C, 0x2A)), (0, Meta(0x58, 3, 2, 24, 8))),
                Track((0, Name("Bass")), (0, On(0, 36)), (480, Off(0, 36))),
                Track((0, Name("Lead")), (240, On(0, 72, 64)), (120, Off(0, 72)), (1440, On(0, 74)), (240, Off(0, 74)))));

            Assert.AreEqual(new[] { "Bass", "Lead" }, phrase.parts.Select(p => p.name));
            Assert.AreEqual(90f, phrase.sourceBpm, 0.01f);
            Assert.AreEqual(3, phrase.beatsPerBar);
            Assert.AreEqual(6, phrase.lengthBeats);
            var note = phrase.parts[1].notes[0];
            Assert.AreEqual((0.5, 0.25, 72), (note.start, note.length, note.midi));
            Assert.AreEqual(64 / 127f, note.velocity, 1e-6f);
        }

        [Test]
        public void One_track_with_several_channels_gives_a_part_for_each()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, Name("All")), (0, On(0, 60)), (0, On(9, 36)),
                (480, Off(0, 60)), (0, Off(9, 36)))));

            Assert.AreEqual(new[] { "All ch 1", "All ch 10" }, phrase.parts.Select(p => p.name));
            Assert.AreEqual(new[] { "1", "2" }, phrase.parts.Select(p => p.instrument));
        }

        [Test]
        public void Running_status_and_zero_velocity_note_offs_are_read()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, On(0, 60)), (480, new byte[] { 60, 0 }),
                (0, new byte[] { 62, 100 }), (0, Meta(6, 65)), (480, new byte[] { 62, 0 }))));

            Assert.AreEqual(new[] { (0.0, 1.0, 60), (1.0, 1.0, 62) },
                phrase.parts[0].notes.Select(n => (n.start, n.length, n.midi)));
        }

        [Test]
        public void The_same_key_struck_twice_ends_in_order_and_a_held_one_ends_with_the_track()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, On(0, 60)), (240, On(0, 60)), (240, Off(0, 60)), (480, On(1, 50)),
                (480, new byte[] { 0xF0, 2, 1, 0xF7 }))));

            Assert.AreEqual(new[] { (0.0, 1.0), (0.5, 2.5) }, phrase.parts[0].notes.Select(n => (n.start, n.length)));
            Assert.AreEqual((2.0, 1.0), (phrase.parts[1].notes[0].start, phrase.parts[1].notes[0].length));
        }

        [Test]
        public void The_sustain_pedal_holds_a_note_until_it_is_lifted_or_the_key_is_struck_again()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, On(0, 60)), (0, On(0, 64)), (240, new byte[] { 0xB0, 64, 127 }),
                (0, Off(0, 60)), (0, Off(0, 64)), (480, On(0, 60)), (240, Off(0, 60)), (480, new byte[] { 0xB0, 64, 0 }))));

            Assert.AreEqual(new[] { (0.0, 1.5, 60), (0.0, 3.0, 64), (1.5, 1.5, 60) },
                phrase.parts[0].notes.Select(n => (n.start, n.length, n.midi)));
            Assert.AreEqual(4, phrase.lengthBeats);
        }

        [Test]
        public void Regions_with_one_name_are_joined_unless_they_overlap()
        {
            var phrase = NotePhrase.FromMidi(File(1,
                Track((0, Name("Drums")), (0, On(9, 36)), (240, Off(9, 36))),
                Track((0, Name("Drums")), (1920, On(9, 38)), (240, Off(9, 38))),
                Track((0, Name("Drums")), (1920, On(9, 42)), (240, Off(9, 42))),
                Track((0, Name("Bass")), (0, On(0, 40)), (240, Off(0, 40)))));

            Assert.AreEqual(new[] { "Drums", "Drums (2)", "Bass" }, phrase.parts.Select(p => p.name));
            Assert.AreEqual(new[] { "1", "2", "3" }, phrase.parts.Select(p => p.instrument));
            Assert.AreEqual(new[] { (0.0, 36), (4.0, 38) }, phrase.parts[0].notes.Select(n => (n.start, n.midi)));
            Assert.AreEqual(8, phrase.lengthBeats);
            foreach (var drums in phrase.parts.Take(2)) drums.enabled = false;
            phrase.FitLength();
            Assert.AreEqual(4, phrase.lengthBeats);
        }

        [Test]
        public void A_drum_track_whose_first_region_holds_no_notes_is_still_a_kit()
        {
            var phrase = NotePhrase.FromMidi(File(1,
                Track((0, Name("Kit")), (0, new byte[] { 0xB9, 7, 100 })),
                Track((0, Name("Kit")), (1920, On(9, 36)), (240, Off(9, 36)))));

            var kit = phrase.parts.Single();
            Assert.AreEqual(new[] { 36 }, kit.sounds.Select(s => s.midi));
            Assert.AreEqual(7, kit.controls.Single().controller);
        }

        [Test]
        public void Drums_are_one_part_with_a_sound_for_each_key()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, Name("Beat")), (0, On(9, 36)), (0, On(9, 42)), (240, Off(9, 36)),
                (0, Off(9, 42)), (240, On(9, 36)), (240, Off(9, 36)))));

            var drums = phrase.parts.Single();
            Assert.AreEqual(new[] { (36, "Kick"), (42, "Hi-Hat Closed") }, drums.sounds.Select(s => (s.midi, s.name)));
            Assert.AreEqual("1", drums.InstrumentOf(42), "A sound with no instrument uses the part's");
            drums.SoundOf(42).instrument = "Hat";
            drums.SoundOf(42).pan = 0.5f;
            var line = new StringBuilder();
            drums.AppendScoreLine(line, drums.notes[1], 0, 1);
            Assert.AreEqual("i \"Hat\" 0 1 1 0.5 92.4986", line.ToString());
            drums.pan = -0.75f;
            Assert.AreEqual(new[] { -0.25f, -0.75f, -0.75f }, new[] { 42, 36, 60 }.Select(drums.PanOf));
        }

        [Test]
        public void Controllers_on_a_channel_with_no_notes_go_to_the_part_that_plays()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, Name("Bass")), (0, new byte[] { 0xB0, 74, 127 }),
                (0, On(8, 40)), (480, Off(8, 40)))));

            Assert.AreEqual(new[] { "Bass" }, phrase.parts.Select(p => p.name));
            Assert.AreEqual(74, phrase.parts[0].controls.Single().controller);
        }

        [Test]
        public void Empty_bars_at_the_start_are_taken_away_together_with_their_curves()
        {
            var phrase = NotePhrase.FromMidi(File(0, Track((0, new byte[] { 0xB0, 74, 127 }), (1918, On(0, 60)),
                (482, Off(0, 60)), (0, On(0, 62)), (480, Off(0, 62)), (480, new byte[] { 0xB0, 74, 0 }))));
            Assert.AreEqual(8, phrase.lengthBeats);

            Assert.AreEqual(1, phrase.TrimStart());

            Assert.AreEqual(4, phrase.lengthBeats);
            Assert.AreEqual(new[] { 0.0, 1.0 }, phrase.parts[0].notes.Select(n => n.start), "A note ahead of the bar line moves with its bar");
            Assert.AreEqual(new[] { (0.0, 1f), (3.0, 0f) }, phrase.parts[0].controls[0].points.Select(p => (p.beat, p.value)));
            Assert.AreEqual(0, phrase.TrimStart());
        }

        [Test]
        public void Controllers_become_curves()
        {
            var warnings = new List<string>();
            var phrase = NotePhrase.FromMidi(File(0, Track((0, On(0, 60)), (0, new byte[] { 0xB0, 74, 0 }),
                (480, new byte[] { 0xB0, 74, 127 }), (0, new byte[] { 0xB0, 64, 127 }), (480, Off(0, 60)))), warnings);

            var cutoff = phrase.parts[0].controls.Single(c => c.controller == 74);
            cutoff.min = 200;
            cutoff.max = 8000;
            Assert.IsTrue(cutoff.TryEvaluate(0.5, out var held));
            Assert.AreEqual(200, held);
            cutoff.interpolate = true;
            Assert.IsTrue(cutoff.TryEvaluate(0.5, out var between));
            Assert.AreEqual(4100, between, 0.1f);
        }

        [Test]
        public void Two_values_on_one_beat_keep_their_order()
        {
            var lane = new ControlLane();
            for (var i = 0; i < 60; i++) lane.points.Add(new ControlPoint { beat = 60 - i / 2, value = i });
            var phrase = new NotePhrase { parts = new List<NotePart> { new NotePart { controls = new List<ControlLane> { lane } } } };

            var points = phrase.Clone().parts[0].controls[0].points;
            Assert.IsTrue(points.Zip(points.Skip(1), (a, b) => a.beat < b.beat || a.beat == b.beat && a.value < b.value).All(x => x));
        }

        [Test]
        public void A_damaged_file_is_read_or_refused_and_nothing_else()
        {
            var whole = File(1, Track((0, Name("Lead")), (0, Meta(0x51, 7, 0xA1, 0x20)), (0, On(0, 60)), (480, Off(0, 60)), (0, new byte[] { 0xB0, 64, 127 })),
                Track((0, Name("Drums")), (0, On(9, 36)), (10, new byte[] { 0xF0, 2, 1, 0xF7 }), (240, Off(9, 36))));
            var random = new System.Random(7);
            for (var i = 0; i < 20000; i++)
            {
                var damaged = whole.Take(random.Next(3) == 0 ? random.Next(whole.Length) : whole.Length).ToArray();
                for (var n = random.Next(1, 5); n > 0 && damaged.Length > 0; n--) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                try { NotePhrase.FromMidi(damaged, new List<string>()); }
                catch (FormatException) { }
                catch (Exception e) { Assert.Fail($"{e.GetType().Name} with {BitConverter.ToString(damaged)}"); }
            }
        }

        [Test]
        public void Anything_else_is_refused()
        {
            Assert.Throws<FormatException>(() => NotePhrase.FromMidi(Encoding.ASCII.GetBytes("RIFF, not a MIDI file")));
            var endless = File(0, Track((0, On(0, 60)), (480, Off(0, 60))));
            endless[4] = 0x7F;
            endless[5] = endless[6] = endless[7] = 0xFF;
            Assert.Throws<FormatException>(() => NotePhrase.FromMidi(endless), "A header longer than the file");
            Assert.Throws<FormatException>(() => NotePhrase.FromMidi(new byte[3]));
        }
    }

    /// <summary>What a clip in Notes mode plays and what its saved state carries.</summary>
    public class NotesClipTests
    {
        private CsoundUnityNoteSequence _sequence;

        [SetUp]
        public void SetUp()
        {
            _sequence = ScriptableObject.CreateInstance<CsoundUnityNoteSequence>();
            _sequence.phrase.parts.Add(new NotePart { name = "Lead", instrument = "Synth", pan = -0.5f });
            _sequence.phrase.parts[0].Add(new PhraseNote(1, 2, 69, 0.5f));
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_sequence);

        private CsoundUnityScorePlayableBehaviour Clip(CsoundUnityNoteSequence sequence)
        {
            var clip = new CsoundUnityScorePlayableBehaviour { noteSequence = sequence };
            clip.scoreInfo.mode = CsoundUnityScorePlayableBehaviour.ScoreMode.Notes;
            return clip;
        }

        [Test]
        public void A_running_clip_edits_its_own_copy()
        {
            var running = Clip(_sequence);
            running.CopyNotesFrom(Clip(_sequence));
            running.AddNote(0, new PhraseNote(0, 1, 60));

            Assert.AreEqual(2, running.notes.parts[0].notes.Count);
            Assert.AreEqual(1, _sequence.phrase.parts[0].notes.Count);
        }

        [Test]
        public void A_saved_state_carries_the_notes_and_leaves_the_reference_alone()
        {
            var state = Clip(_sequence).ToStateJson();
            var other = ScriptableObject.CreateInstance<CsoundUnityNoteSequence>();
            try
            {
                var clip = Clip(other);
                Assert.IsTrue(clip.ApplyStateJson(state));
                Assert.AreSame(other, clip.noteSequence);
                Assert.AreEqual(69, clip.AuthoredNotes.parts[0].notes[0].midi);
            }
            finally { UnityEngine.Object.DestroyImmediate(other); }
        }

        [Test]
        public void Solo_and_mute_silence_a_drum_without_touching_the_asset()
        {
            var drums = new NotePart { name = "Drums", instrument = "Kit" };
            foreach (var midi in new[] { 36, 38 }) drums.Add(new PhraseNote(0, 1, midi));
            drums.MakeDrums();
            _sequence.phrase.parts.Add(drums);

            int[] Played()
            {
                var cursor = new NotePhraseCursor();
                var due = new List<NotePhraseCursor.Due>();
                cursor.Start(_sequence.CopyToPlay(), 0, 0);
                cursor.Take(0, 60, 2, 100, due);
                return due.Select(d => d.Note.midi).ToArray();
            }

            Assert.AreEqual(new[] { 36, 38, 69 }, Played().OrderBy(m => m));
            drums.SoundOf(36).enabled = false;
            Assert.AreEqual(new[] { 38, 69 }, Played().OrderBy(m => m));
            _sequence.solo.Add((1, 36));
            Assert.AreEqual(new[] { 36 }, Played(), "Solo is heard even when muted");
            Assert.IsTrue(_sequence.phrase.parts[0].enabled);
        }

        [TestCase(NotePFields.VelocityPanHz, "i \"Synth\" 0.05 1 0.5 -0.5 440")]
        [TestCase(NotePFields.VelocityPan, "i \"Synth\" 0.05 1 0.5 -0.5")]
        [TestCase(NotePFields.HzVelocity, "i \"Synth\" 0.05 1 440 0.5")]
        [TestCase(NotePFields.HzVelocityPan, "i \"Synth\" 0.05 1 440 0.5 -0.5")]
        [TestCase(NotePFields.MidiNoteVelocity, "i \"Synth\" 0.05 1 69 0.5")]
        public void The_score_line_follows_the_p_field_order(NotePFields order, string expected)
        {
            var part = _sequence.phrase.parts[0];
            part.pFields = order;
            var line = new StringBuilder();
            part.AppendScoreLine(line, part.notes[0], 0.05, 1);
            Assert.AreEqual(expected, line.ToString());
        }

        [Test]
        public void A_solo_ends_with_the_sound_it_was_on([Values] bool wholeKit)
        {
            var drums = new NotePart { name = "Drums", instrument = "Kit" };
            foreach (var midi in new[] { 36, 38 }) drums.Add(new PhraseNote(0, 1, midi));
            drums.MakeDrums();
            _sequence.phrase.parts.Add(drums);
            NoteEdits.ToggleSolo(_sequence, 1, 36);

            NoteEdits.Change(_sequence, "Take the sound away", p =>
            {
                if (wholeKit) p.parts[1].sounds.Clear();
                else p.parts[1].sounds.RemoveAll(s => s.midi == 36);
            });

            Assert.IsTrue(_sequence.CopyToPlay().parts.All(p => p.enabled));
            Assert.IsEmpty(_sequence.solo);
        }
    }

    /// <summary>What the import window and the piano roll do to a phrase, without opening them.</summary>
    public class NoteEditingTests
    {
        private static NotePart Part(params (double start, double length, int midi)[] notes)
            => new NotePart { name = "Part", notes = notes.Select(n => new PhraseNote(n.start, n.length, n.midi)).ToList() };

        private static readonly List<string> Csd = new List<string> { "Piano", "Pad", "Bass", "Kick", "Snare", "HatClosed", "Rim", "Tom", "Reverb" };

        [TestCase("Kick 2", "Kick")]
        [TestCase("Hi-Hat Closed", "HatClosed")]
        [TestCase("Side Stick", "Rim")]
        [TestCase("Floor Tom Low", "Tom")]
        [TestCase("Keyboard Player", "Piano")]
        [TestCase("Synth Bass", "Bass")]
        [TestCase("Strings", "Pad")]
        [TestCase("Tambourine", null)]
        public void An_instrument_is_found_by_the_words_of_a_name(string name, string expected)
            => Assert.AreEqual(expected, InstrumentNames.Find(name, Csd));

        [Test]
        public void Instruments_are_given_only_where_one_is_missing()
        {
            var drums = Part((0, 1, 36), (0, 1, 54));
            drums.MakeDrums();
            var phrase = new NotePhrase { parts = new List<NotePart> { Part((0, 1, 60)), drums } };
            phrase.parts[0].name = "Bass";
            phrase.parts[0].instrument = "Pad";

            Assert.AreEqual(1, InstrumentNames.Assign(phrase, Csd));
            Assert.AreEqual("Pad", phrase.parts[0].instrument);
            Assert.AreEqual("Kick", drums.InstrumentOf(36));
            Assert.AreEqual(new[] { "Tambourine" }, InstrumentNames.Missing(phrase, Csd));
            Assert.AreEqual(new[] { "1", "Lead", "Pad" }, InstrumentNames.Of("instr 1, Lead\nendin\n;instr 5\n instr Pad ; soft\nendin"));
        }

        [Test]
        public void Choices_are_kept_when_the_files_are_read_again()
        {
            NotePart Imported(string from)
            {
                var part = Part((0, 1, 36), (1, 1, 38));
                part.name = part.importedFrom = from;
                part.controls.Add(new ControlLane { controller = 74 });
                return part;
            }

            var before = new NotePhrase { parts = new List<NotePart> { Imported("a/Drums"), Imported("b/Bass") } };
            before.parts[0].MakeDrums();
            before.parts[0].name = "Kit";
            before.parts[0].SoundOf(38).instrument = "Snare";
            before.parts[1].controls[0].channel = "cutoff";
            before.parts[1].notes.RemoveAt(0);
            before.parts[1].edited = true;

            var again = new NotePhrase { parts = new List<NotePart> { Imported("a/Drums"), Imported("b/Bass") } };
            MidiImportWindow.KeepChoices(again, before);
            Assert.AreEqual("Kit", again.parts[0].name);
            Assert.AreEqual("Snare", again.parts[0].InstrumentOf(38));
            Assert.AreEqual("cutoff", again.parts[1].controls[0].channel);
            Assert.AreEqual(2, again.parts[1].notes.Count);

            MidiImportWindow.KeepEdited(again, before);
            Assert.AreEqual(1, again.parts[1].notes.Count, "Notes changed by hand come back");
            Assert.AreEqual(2, again.parts.Count);

            before.parts.Add(new NotePart { name = "Written here", edited = true });
            MidiImportWindow.KeepEdited(again, before);
            Assert.AreEqual("Written here", again.parts[2].name, "A part that was never in a file stays");
        }

        [TestCase("test", "test-pad", "test-piano", "test-bass")]
        [TestCase("Notes", "pad", "piano")]
        [TestCase("Song", "Song")]
        public void A_new_sequence_is_named_after_its_files(string expected, params string[] files)
            => Assert.AreEqual(expected, MidiImportWindow.CommonName(files));

        [Test]
        public void An_edit_keeps_the_notes_in_order_and_the_selection_with_them()
        {
            var part = Part((0, 1, 60), (1, 1, 62), (2, 1, 64));

            var selected = PianoRollEdits.Transform(part, new[] { 0 }, n => { n.start = 1.5; return n; });
            Assert.AreEqual(new[] { 62, 60, 64 }, part.notes.Select(n => n.midi));
            Assert.AreEqual(new[] { 1 }, selected);

            selected = PianoRollEdits.Transform(part, new[] { 0, 1 }, n => { n.midi += 12; return n; }, true);
            Assert.AreEqual(5, part.notes.Count);
            Assert.AreEqual(new[] { 74, 72 }, selected.OrderBy(i => i).Select(i => part.notes[i].midi));
            Assert.AreEqual(3, PianoRollEdits.Delete(part, selected).Count + part.notes.Count);
        }

        [Test]
        public void A_group_stops_at_the_edges_with_its_shape()
        {
            var notes = Part((1, 1, 60), (3, 1, 67)).notes;
            (double, int) Move(double beats, int rows) => PianoRollEdits.LimitMove(notes, m => 127 - m, 128, 4, beats, rows);

            Assert.AreEqual((-1.0, 0), Move(-5, 0));
            Assert.AreEqual((1 - PianoRollEdits.ShortestNote, 60), Move(5, 100));
            Assert.AreEqual((0.5, -60), Move(0.5, -100));
        }

        [Test]
        public void Lengths_velocities_and_the_grid()
        {
            var note = new PhraseNote(3.9, 0.5, 60);
            Assert.AreEqual(PianoRollEdits.ShortestNote, PianoRollEdits.Resize(note, -2).length);
            Assert.AreEqual(1 / 127f, PianoRollEdits.WithVelocity(note, -1).velocity);
            Assert.AreEqual(3.75, PianoRollEdits.Quantize(note, 0.25, 4).start, "It does not leave the phrase");
            Assert.AreEqual(4, PianoRollEdits.Quantize(note, 0.25, 8).start);
            Assert.AreEqual(1, PianoRollEdits.Span(Part((0, 0.5, 60), (0.5, 0.52, 62)).notes, 0.25));
        }

        [Test]
        public void A_wider_grid_still_lands_on_beats_and_bars()
        {
            double[] Steps(double step, double bar)
            {
                var all = new List<double>();
                for (; step <= bar * 2; step = PianoRollEdits.Coarser(step, bar)) all.Add(Math.Round(step, 6));
                return all.ToArray();
            }
            Assert.AreEqual(new[] { 0.125, 0.25, 0.5, 1, 2, 4, 8 }, Steps(0.125, 4));
            Assert.AreEqual(new[] { 0.166667, 0.333333, 1, 2, 4, 8 }, Steps(1 / 6.0, 4), "Triplets");
            Assert.AreEqual(new[] { 0.25, 0.5, 1, 3, 6 }, Steps(0.25, 3), "Three beats in a bar");
            Assert.AreEqual(new[] { 0.5, 1, 3.5, 7 }, Steps(0.5, 3.5), "Seven eighths");
        }

        [TestCase(1.02, 3.1, 1.0, "2 3")]
        [TestCase(1, 3.1, 1.0, "1 2 3")]
        [TestCase(5, 7.5, 4.0, "4")]
        [TestCase(3.5, 4.5, 0.25, "3.5 3.75 4 4.25 4.5")]
        [TestCase(7.9, 9, 0.5, "8")]
        [TestCase(8.3, 9, 0.5, "")]
        public void A_stroke_leaves_a_point_on_each_line_it_crosses_and_never_nothing(double from, double to, double cell, string beats)
        {
            const double pixel = 0.01;
            var drawn = Enumerable.Range(0, (int)Math.Round((to - from) / pixel) + 1)
                .Select(i => new ControlPoint { beat = from + i * pixel, value = (float)(from + i * pixel) }).ToList();

            var points = PianoRollEdits.Stroke(drawn, cell, 8);

            Assert.AreEqual(beats, string.Join(" ", points.Select(p => p.beat.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            if (points.Count < 2) return;
            foreach (var point in points) Assert.AreEqual(point.beat, point.value, pixel * 1.01, "The value the stroke has there");
        }

        [Test]
        public void A_stroke_takes_the_place_of_all_it_passes_over()
        {
            var lane = new ControlLane { points = Enumerable.Range(0, 32).Select(i => new ControlPoint { beat = i * 0.25, value = 1 }).ToList() };
            PianoRollEdits.Draw(lane, new[] { new ControlPoint { beat = 4, value = 0 } }, 7.4);

            Assert.AreEqual(new[] { 3.75, 4, 7.5, 7.75 }, lane.points.Skip(15).Select(p => p.beat));
            Assert.AreEqual(0, lane.points[16].value);
        }

        [Test]
        public void Drawing_replaces_a_stretch_of_the_curve()
        {
            ControlPoint At(double beat, float value) => new ControlPoint { beat = beat, value = value };
            var lane = new ControlLane { points = new List<ControlPoint> { At(0, 1), At(1.1, 1), At(1.9, 1), At(3, 1) } };
            PianoRollEdits.Draw(lane, new[] { At(2, 0.5f), At(1, 0) });
            Assert.AreEqual(new[] { (0.0, 1f), (1.0, 0f), (2.0, 0.5f), (3.0, 1f) }, lane.points.Select(p => (p.beat, p.value)));
        }

        [Test]
        public void During_play_edits_go_to_a_draft_that_is_saved_or_thrown_away()
        {
            var sequence = ScriptableObject.CreateInstance<CsoundUnityNoteSequence>();
            var other = ScriptableObject.CreateInstance<CsoundUnityNoteSequence>();
            try
            {
                foreach (var one in new[] { sequence, other })
                {
                    one.phrase.parts.Add(Part((0, 1, 60)));
                    // What the first edit during Play leaves behind.
                    one.draft = one.phrase.Clone();
                    NoteEdits.Change(one, "Start a draft", p => p.parts[0].name = "Draft");
                }
                Assert.AreEqual("Part", sequence.phrase.parts[0].name, "The asset stays as it is");
                Assert.AreEqual("Draft", sequence.Current.parts[0].name);

                var (mine, theirs) = (sequence.revision, other.revision);
                Undo.IncrementCurrentGroup();
                NoteEdits.Change(sequence, "Add", p => p.parts[0].Add(new PhraseNote(1, 1, 62)));
                Assert.Greater(sequence.revision, mine);
                Assert.AreEqual(theirs, other.revision, "A clip that plays another sequence has nothing new to take");
                Undo.PerformUndo();
                Assert.AreEqual(1, sequence.Current.parts[0].notes.Count);
                Undo.PerformRedo();
                Assert.AreEqual(2, sequence.Current.parts[0].notes.Count);

                Undo.IncrementCurrentGroup();
                NoteEdits.RestoreAsset(sequence);
                Assert.IsFalse(NoteEdits.HasDraft(sequence));
                Assert.AreEqual(1, sequence.Current.parts[0].notes.Count);
                Undo.PerformUndo();
                Assert.AreEqual(2, sequence.Current.parts[0].notes.Count, "Undo brings the draft back");

                Undo.IncrementCurrentGroup();
                NoteEdits.SaveDraft(sequence);
                Assert.IsFalse(NoteEdits.HasDraft(sequence));
                Assert.AreEqual(2, sequence.phrase.parts[0].notes.Count);
                Assert.IsTrue(NoteEdits.HasDraft(other), "The other draft is still there");
            }
            finally
            {
                foreach (var one in new[] { sequence, other })
                {
                    if (NoteEdits.HasDraft(one)) NoteEdits.RestoreAsset(one);
                    UnityEngine.Object.DestroyImmediate(one);
                }
            }
        }

        [Test]
        public void An_edit_outside_play_changes_the_asset_and_undo_takes_it_back()
        {
            var sequence = ScriptableObject.CreateInstance<CsoundUnityNoteSequence>();
            try
            {
                sequence.phrase.parts.Add(Part((0, 1, 60)));
                Undo.IncrementCurrentGroup();
                NoteEdits.Change(sequence, "Add", p => p.parts[0].Add(new PhraseNote(1, 1, 62)));
                Assert.IsFalse(NoteEdits.HasDraft(sequence));
                Assert.AreEqual(2, sequence.phrase.parts[0].notes.Count);
                Undo.PerformUndo();
                Assert.AreEqual(1, sequence.phrase.parts[0].notes.Count);
            }
            finally { UnityEngine.Object.DestroyImmediate(sequence); }
        }
    }
}

#endif
