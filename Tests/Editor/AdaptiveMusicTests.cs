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
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Timeline;
using Csound.Unity.Timelines;

namespace Csound.Unity.Tests
{
    /// <summary>The beats that go on across a loop, and the phrases that are placed on them.</summary>
    public class ContinuousBeatTests
    {
        private const double Frame = 1 / 60.0;

        [Test]
        public void It_goes_on_across_a_loop()
        {
            var clock = new CsoundUnitySharedBeatClock();
            double played = 0, last = 0;
            const double duration = 7.3;
            for (var i = 0; i < 2000; i++, played += Frame)
            {
                var frame = clock.Sample(played % duration, 120, 0, duration);
                Assert.GreaterOrEqual(frame.Continuous, last);
                Assert.AreEqual(played * 2, frame.Continuous, 1e-6);
                last = frame.Continuous;
            }
        }

        [Test]
        public void It_follows_the_tempo_across_a_loop()
        {
            var clock = new CsoundUnitySharedBeatClock();
            clock.Sample(0, 120, 0, 4);
            clock.Sample(3.9, 60, 0, 4);
            Assert.AreEqual(7.8 + 0.2, clock.Sample(0.1, 60, 0, 4).Continuous, 1e-9);
        }

        [Test]
        public void It_stands_still_when_the_playhead_is_moved_back()
        {
            var clock = new CsoundUnitySharedBeatClock();
            clock.Sample(0, 120, 0, 30);
            var before = clock.Sample(10, 120, 0, 30).Continuous;
            Assert.AreEqual(before, clock.Sample(4, 120, 0, 30).Continuous, 1e-9);
            Assert.AreEqual(before + 1, clock.Sample(4.5, 120, 0, 30).Continuous, 1e-9);
        }

        [Test]
        public void A_new_start_goes_on_from_the_last_beat()
        {
            var clock = new CsoundUnitySharedBeatClock();
            clock.Sample(0, 120);
            clock.Sample(10, 120);
            clock.Reset();
            Assert.AreEqual(20 + 0.02, clock.Sample(0.01, 120).Continuous, 1e-9);
        }

        [Test]
        public void A_fixed_arrangement_tempo_is_the_one_that_counts()
        {
            var clock = new CsoundUnitySharedBeatClock();
            clock.Sample(0, 240, 120, 4);
            clock.Sample(3.95, 240, 120, 4);
            Assert.AreEqual(8.1, clock.Sample(0.05, 240, 120, 4).Continuous, 1e-9);
        }

        [Test]
        public void A_phrase_crosses_the_loop_without_a_gap()
        {
            var clock = new CsoundUnitySharedBeatClock();
            var cursor = new NotePhraseCursor();
            cursor.Start(Beats(3), 0, 0);
            var due = new List<NotePhraseCursor.Due>();
            var onsets = new List<double>();
            for (double played = 0; played < 12; played += Frame)
            {
                var frame = clock.Sample(played % 2.5, 120, 0, 2.5);
                cursor.Take(frame.Continuous, 120, 0.1, double.PositiveInfinity, due);
                onsets.AddRange(due.Select(d => played + d.Delay));
            }
            Assert.AreEqual(25, onsets.Count);
            for (var i = 0; i < onsets.Count; i++) Assert.AreEqual(i * 0.5, onsets[i], 1e-6);
        }

        [Test]
        public void A_phrase_starts_on_the_beat_it_is_given()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Beats(4, 40), 0, 0);
            var played = Play(cursor, 0, 5);
            cursor.QueueAt(Beats(4, 50), 6, 6);
            played.AddRange(Play(cursor, 5, 9));
            CollectionAssert.AreEqual(new[] { 40, 41, 42, 43, 40, 41, 50, 51, 52 }, played.Take(9));
        }

        [Test]
        public void A_phrase_can_come_in_halfway()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Beats(4, 40), 0, 0);
            var played = Play(cursor, 0, 5);
            cursor.QueueAt(Beats(8, 50), 6, 0);
            played.AddRange(Play(cursor, 5, 9));
            CollectionAssert.AreEqual(new[] { 40, 41, 42, 43, 40, 41, 56, 57, 50 }, played.Take(9));
        }

        [Test]
        public void The_end_is_always_ahead()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(Beats(4), 10, 10);
            Assert.AreEqual(14, cursor.NextEnd, 1e-9);
            cursor.Take(12, 120, 0.1, double.PositiveInfinity, new List<NotePhraseCursor.Due>());
            Assert.AreEqual(14, cursor.NextEnd, 1e-9);
            cursor.Take(13.9, 120, 0.1, double.PositiveInfinity, new List<NotePhraseCursor.Due>());
            Assert.AreEqual(18, cursor.NextEnd, 1e-9);
        }

        [Test]
        public void Silence_until_the_first_phrase()
        {
            var cursor = new NotePhraseCursor();
            cursor.Start(null, 0, 0);
            Assert.IsEmpty(Play(cursor, 0, 2));
            cursor.QueueAt(Beats(4, 50), 3, 3);
            CollectionAssert.AreEqual(new[] { 50, 51 }, Play(cursor, 2, 4.5));
        }

        private static List<int> Play(NotePhraseCursor cursor, double from, double to)
        {
            var notes = new List<int>();
            var due = new List<NotePhraseCursor.Due>();
            for (var beat = from; beat < to; beat += Frame * 2)
            {
                cursor.Take(beat, 120, 0, double.PositiveInfinity, due);
                notes.AddRange(due.Select(d => d.Note.midi));
            }
            return notes;
        }

        /// <summary>One note on every beat, each a semitone above the one before.</summary>
        private static NotePhrase Beats(int beats, int first = 60)
        {
            var part = new NotePart { instrument = "1" };
            for (var i = 0; i < beats; i++) part.Add(new PhraseNote { start = i, length = 0.5f, midi = first + i, velocity = 1 });
            var phrase = new NotePhrase { lengthBeats = beats };
            phrase.parts.Clear();
            phrase.parts.Add(part);
            return phrase;
        }
    }

    /// <summary>Which section plays when, with nothing but beats.</summary>
    public class AdaptiveMusicLogicTests
    {
        private const double Margin = 0.25;
        private const double Step = 0.03;

        private readonly List<ScriptableObject> _made = new List<ScriptableObject>();
        private CsoundUnityAdaptiveMusic _music;
        private AdaptiveMusicLogic _logic;
        private TrackAsset _drums, _pad;
        private double _beat;
        private List<(double beat, string to)> _changes;

        [SetUp]
        public void MakeMusic()
        {
            _music = Make<CsoundUnityAdaptiveMusic>();
            _drums = Make<CsoundUnityScoreTrack>();
            _pad = Make<CsoundUnityScoreTrack>();
            _music.sections.Add(new AdaptiveSection { name = "Explore", phraseBars = 4 });
            _music.sections.Add(new AdaptiveSection { name = "Tension", phraseBars = 2 });
            _music.sections.Add(new AdaptiveSection { name = "Combat", phraseBars = 4 });
            _music.sections.Add(new AdaptiveSection { name = "Fill", phraseBars = 1 });
            _music.defaultRule.exitAt = NoteSwitchTime.EndOfPhrase;
            _logic = new AdaptiveMusicLogic { Music = _music };
            _changes = new List<(double, string)>();
            _beat = 0;
        }

        [TearDown]
        public void Destroy()
        {
            foreach (var made in _made) UnityEngine.Object.DestroyImmediate(made);
            _made.Clear();
        }

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        private AdaptiveSection Section(string name) => _music.Section(name);

        private AdaptiveRule Rule(string from, string to, NoteSwitchTime at)
        {
            var rule = new AdaptiveRule { from = from, to = to, exitAt = at };
            _music.rules.Add(rule);
            return rule;
        }

        private void Run(double to)
        {
            for (; _beat < to; _beat += Step)
            {
                _logic.DecideBars(_beat, Margin);
                while (_logic.Advance(_beat, Margin, out var change)) _changes.Add((change.Beat, change.To));
            }
        }

        private bool Ask(string name) => _logic.Request(name, _beat, Margin);

        private void Expect(params (double beat, string to)[] changes)
        {
            CollectionAssert.AreEqual(changes.Select(c => c.to), _changes.Select(c => c.to));
            for (var i = 0; i < changes.Length; i++) Assert.AreEqual(changes[i].beat, _changes[i].beat, 1e-3);
        }

        [TestCase(NoteSwitchTime.NextBeat, 6)]
        [TestCase(NoteSwitchTime.NextBar, 8)]
        [TestCase(NoteSwitchTime.EndOfPhrase, 16)]
        public void A_change_waits_for_its_moment(NoteSwitchTime at, double expected)
        {
            Rule("Explore", "Combat", at);
            _logic.Start("Explore", 0);
            Run(5.2);
            Assert.IsTrue(Ask("Combat"));
            Run(20);
            Expect((expected, "Combat"));
        }

        [Test]
        public void An_immediate_change_comes_after_the_notes_already_sent()
        {
            Rule("", "Combat", NoteSwitchTime.Immediate);
            _logic.Start("Explore", 0);
            Run(5.2);
            Ask("Combat");
            Assert.AreEqual(_beat + Margin, _logic.NextBeat, 1e-9);
        }

        [Test]
        public void A_request_too_close_to_the_bar_takes_the_next_one()
        {
            Rule("", "Combat", NoteSwitchTime.NextBar);
            _logic.Start("Explore", 0);
            Run(7.9);
            Ask("Combat");
            Run(14);
            Expect((12, "Combat"));
        }

        [Test]
        public void Bars_are_counted_from_where_the_section_started()
        {
            Rule("", "Tension", NoteSwitchTime.NextBeat);
            Rule("", "Combat", NoteSwitchTime.NextBar);
            _logic.Start("Explore", 0);
            Run(4.5);
            Ask("Tension");
            Run(6);
            Ask("Combat");
            Run(12);
            Expect((5, "Tension"), (9, "Combat"));
        }

        [Test]
        public void Coming_in_at_the_same_point_keeps_the_bars()
        {
            Rule("", "Tension", NoteSwitchTime.NextBeat).enterAt = NoteSwitchEntry.SamePoint;
            Rule("", "Combat", NoteSwitchTime.NextBar);
            _logic.Start("Explore", 0);
            Run(4.5);
            Ask("Tension");
            Assert.AreEqual(0, _logic.NextOrigin, 1e-9);
            Run(6);
            Ask("Combat");
            Run(12);
            Expect((5, "Tension"), (8, "Combat"));
        }

        [Test]
        public void The_last_request_wins()
        {
            _logic.Start("Explore", 0);
            Run(2);
            Ask("Tension");
            Ask("Combat");
            Run(18);
            Expect((16, "Combat"));
        }

        [Test]
        public void Asking_for_the_section_that_plays_cancels()
        {
            _logic.Start("Explore", 0);
            Run(2);
            Ask("Tension");
            Assert.IsTrue(Ask("Explore"));
            Assert.IsFalse(_logic.HasNext);
            Run(40);
            Expect();
        }

        [Test]
        public void An_unknown_section_changes_nothing()
        {
            _logic.Start("Explore", 0);
            Ask("Tension");
            Assert.IsFalse(Ask("Nowhere"));
            Assert.AreEqual("Tension", _logic.Next);
        }

        [Test]
        public void A_request_after_the_notes_have_left_follows_the_change()
        {
            Rule("", "Tension", NoteSwitchTime.NextBar);
            Rule("Tension", "Combat", NoteSwitchTime.NextBar);
            _logic.Start("Explore", 0);
            Run(2);
            Ask("Tension");
            Run(3.9);
            Ask("Combat");
            Assert.AreEqual("Tension", _logic.Next);
            Run(20);
            Expect((4, "Tension"), (8, "Combat"));
        }

        [Test]
        public void The_most_precise_rule_is_the_one_that_counts()
        {
            var away = Rule("Explore", "", NoteSwitchTime.NextBeat);
            var towards = Rule("", "Combat", NoteSwitchTime.NextBar);
            Assert.AreSame(towards, _music.RuleFor("Explore", "Combat"));
            Assert.AreSame(away, _music.RuleFor("Explore", "Tension"));
            Assert.AreSame(_music.defaultRule, _music.RuleFor("Tension", "Explore"));
            var exact = Rule("Explore", "Combat", NoteSwitchTime.Immediate);
            Assert.AreSame(exact, _music.RuleFor("Explore", "Combat"));
        }

        [Test]
        public void A_section_ends_on_its_own()
        {
            Section("Tension").playBars = 3;
            Section("Tension").next = "Explore";
            _logic.Start("Tension", 0);
            Run(20);
            Expect((12, "Explore"));
        }

        [Test]
        public void With_nothing_after_it_the_music_ends()
        {
            Section("Tension").playBars = 1;
            _logic.Start("Tension", 0);
            Run(8);
            Expect((4, null));
            Assert.IsNull(_logic.Active);
            Assert.IsNull(_logic.SectionAt(8));
            Assert.AreEqual("Tension", _logic.SectionAt(3.9));
        }

        [Test]
        public void A_request_is_not_held_past_the_end_of_a_section()
        {
            Section("Tension").playBars = 1;
            Section("Tension").next = "Explore";
            _logic.Start("Tension", 0);
            Run(1);
            Ask("Combat");
            Run(8);
            Expect((4, "Combat"));
        }

        [Test]
        public void Cancelling_a_request_keeps_the_end_of_the_section()
        {
            Section("Tension").playBars = 2;
            Section("Tension").next = "Explore";
            _logic.Start("Tension", 0);
            Run(1);
            Ask("Combat");
            Ask("Tension");
            Run(10);
            Expect((8, "Explore"));
        }

        [Test]
        public void A_bridge_plays_once_and_leads_on()
        {
            Rule("Explore", "Combat", NoteSwitchTime.NextBar).bridge = "Fill";
            _logic.Start("Explore", 0);
            Run(1);
            Ask("Combat");
            Assert.AreEqual("Combat", _logic.Destination);
            Run(6);
            Assert.AreEqual("Fill", _logic.Active);
            Assert.AreEqual("Combat", _logic.Destination);
            Run(20);
            Expect((4, "Fill"), (8, "Combat"));
        }

        [Test]
        public void A_bridge_can_be_sent_elsewhere()
        {
            Rule("Explore", "Combat", NoteSwitchTime.NextBar).bridge = "Fill";
            _logic.Start("Explore", 0);
            Run(1);
            Ask("Combat");
            Run(5);
            Ask("Tension");
            Run(20);
            Expect((4, "Fill"), (8, "Tension"));
        }

        [Test]
        public void Only_an_immediate_rule_cuts_a_bridge()
        {
            Rule("Explore", "Combat", NoteSwitchTime.NextBar).bridge = "Fill";
            Rule("", "Tension", NoteSwitchTime.Immediate);
            _logic.Start("Explore", 0);
            Run(1);
            Ask("Combat");
            Run(5);
            var asked = _beat;
            Ask("Tension");
            Run(20);
            Expect((4, "Fill"), (asked + Margin, "Tension"));
        }

        [Test]
        public void The_stinger_of_a_bridged_change_plays_once()
        {
            var rule = Rule("Explore", "Combat", NoteSwitchTime.NextBar);
            (rule.bridge, rule.stinger) = ("Fill", "Hit");
            _logic.Start("Explore", 0);
            Ask("Combat");
            Assert.AreEqual("Hit", _logic.NextStinger);
            Run(5);
            Assert.AreEqual("Fill", _logic.Active);
            Assert.IsNull(_logic.NextStinger);
        }

        [Test]
        public void The_end_waits_for_its_moment_and_can_be_called_off()
        {
            _logic.Start("Explore", 0);
            Run(1);
            _logic.RequestEnd(NoteSwitchTime.NextBar, _beat, Margin);
            Assert.IsTrue(_logic.HasNext);
            Ask("Explore");
            Run(5);
            Expect();
            _logic.RequestEnd(NoteSwitchTime.NextBar, _beat, Margin);
            Run(10);
            Expect((8, null));
        }

        [Test]
        public void A_section_can_change_name()
        {
            _logic.Start("Explore", 0);
            Ask("Combat");
            Section("Combat").name = "Battle";
            _logic.FollowNames();
            Run(20);
            Expect((16, "Battle"));
        }

        [Test]
        public void Sections_that_move_in_the_list_keep_their_name()
        {
            _logic.Start("Explore", 0);
            Ask("Combat");
            _music.sections.Reverse();
            _logic.FollowNames();
            Assert.AreEqual(("Explore", "Combat"), (_logic.Active, _logic.Next));
            _music.sections.RemoveAll(s => s.name == "Explore");
            _logic.FollowNames();
            Assert.AreEqual(("Explore", "Combat"), (_logic.Active, _logic.Next));
            Section("Combat").name = "Battle";
            _logic.FollowNames();
            Assert.AreEqual("Battle", _logic.Next);
        }

        [Test]
        public void Notes_past_a_change_belong_to_the_next_section()
        {
            Section("Explore").layers.Add(new AdaptiveLayer { track = _pad });
            Section("Combat").layers.Add(new AdaptiveLayer { track = _drums });
            _logic.Start("Explore", 0);
            Run(15.8);
            Assert.IsTrue(_logic.IsOpen(_pad, "1", 16.1));
            _beat = 15;
            Ask("Combat");
            Assert.IsTrue(_logic.IsOpen(_pad, "1", 15.9));
            Assert.IsFalse(_logic.IsOpen(_drums, "1", 15.9));
            Assert.IsFalse(_logic.IsOpen(_pad, "1", 16));
            Assert.IsTrue(_logic.IsOpen(_drums, "1", 16));
        }

        [Test]
        public void A_track_in_no_section_is_always_heard()
        {
            Section("Explore").layers.Add(new AdaptiveLayer { track = _pad });
            _logic.Start("Combat", 0);
            Assert.IsTrue(_logic.IsOpen(_drums, "1", 1));
            Assert.IsFalse(_logic.IsOpen(_pad, "1", 1));
        }

        [Test]
        public void A_layer_follows_its_parameter_on_the_bar()
        {
            Section("Explore").layers.Add(new AdaptiveLayer { track = _drums, parameter = "intensity", min = 0.5f, max = 1 });
            _logic.SetParameter("intensity", 0);
            _logic.Start("Explore", 0);
            Run(1);
            _logic.SetParameter("intensity", 1);
            Run(3);
            Assert.IsFalse(_logic.IsOpen(_drums, "1", _beat));
            Assert.IsFalse(_logic.IsOpen(_drums, "1", 3.9));
            Assert.IsTrue(_logic.IsOpen(_drums, "1", 4));
            Run(3.9);
            _logic.SetParameter("intensity", 0);
            Run(7);
            Assert.IsTrue(_logic.IsOpen(_drums, "1", _beat), "a bar whose notes have been sent keeps its value");
            Run(9);
            Assert.IsFalse(_logic.IsOpen(_drums, "1", _beat));
        }

        [Test]
        public void Only_the_listed_parts_follow_a_parameter_of_their_own()
        {
            var layer = new AdaptiveLayer { track = _drums };
            layer.parts.Add(new AdaptivePart { part = "Hats", parameter = "intensity", min = 0.5f, max = 1 });
            Section("Explore").layers.Add(layer);
            _logic.SetParameter("intensity", 0);
            _logic.Start("Explore", 0);
            Assert.IsTrue(_logic.IsOpen(_drums, "Kick", 1));
            Assert.IsFalse(_logic.IsOpen(_drums, "Hats", 1));
        }

        [Test]
        public void Only_a_change_that_was_asked_for_can_be_called_off()
        {
            Rule("", "Combat", NoteSwitchTime.NextBar);
            Section("Combat").playBars = 1;
            Section("Combat").next = "Explore";
            _logic.Start("Explore", 0);
            Assert.IsFalse(_logic.WasAsked);
            Ask("Combat");
            Assert.IsTrue(_logic.WasAsked);
            Ask("Explore");
            Assert.IsFalse(_logic.WasAsked || _logic.HasNext);
            Ask("Combat");
            Run(5);
            Assert.IsTrue(_logic.HasNext);
            Assert.IsFalse(_logic.WasAsked);
        }

        [Test]
        public void The_position_starts_over_with_the_section()
        {
            Rule("", "Combat", NoteSwitchTime.NextBar);
            _logic.Start("Explore", 0);
            Run(6.5);
            Assert.AreEqual(1, _logic.Position(_beat).bar);
            Ask("Combat");
            Run(9);
            Assert.AreEqual(0, _logic.Position(_beat).bar);
            Assert.AreEqual(_beat - 8, _logic.Position(_beat).beat, 1e-9);
        }

        [Test]
        public void The_phrase_of_a_section_is_its_longest_sequence()
        {
            var section = new AdaptiveSection { name = "Free" };
            _music.sections.Add(section);
            Assert.AreEqual(16, _music.PhraseBeats(section), 1e-9);
            var layer = new AdaptiveLayer { track = _pad };
            foreach (var beats in new[] { 8, 12 })
            {
                var sequence = Make<CsoundUnityNoteSequence>();
                sequence.phrase.lengthBeats = beats;
                layer.sequences.Add(sequence);
            }
            section.layers.Add(layer);
            Assert.AreEqual(12, _music.PhraseBeats(section), 1e-9);
        }
    }

    /// <summary>What the inspector does to the asset: renames, a draft in Play, and what it warns about.</summary>
    public class AdaptiveMusicEditorTests
    {
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private CsoundUnityAdaptiveMusic _music;
        private TrackAsset _drums;

        private T Make<T>() where T : ScriptableObject
        {
            var made = ScriptableObject.CreateInstance<T>();
            _made.Add(made);
            return made;
        }

        [SetUp]
        public void SetUp()
        {
            _music = Make<CsoundUnityAdaptiveMusic>();
            _music.timeline = Make<TimelineAsset>();
            _drums = _music.timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Drums");
            var clip = _drums.CreateClip<CsoundUnityScorePlayableClip>();
            var behaviour = ((CsoundUnityScorePlayableClip)clip.asset).template;
            behaviour.scoreInfo.mode = CsoundUnityScorePlayableBehaviour.ScoreMode.Notes;
            behaviour.followSharedTempo = true;
            foreach (var name in new[] { "Explore", "Combat", "Fill" })
            {
                var section = new AdaptiveSection { name = name };
                section.layers.Add(new AdaptiveLayer { track = _drums });
                _music.sections.Add(section);
            }
            _music.initialSection = "Explore";
            _music.parameters.Add(new AdaptiveParameter { name = "intensity" });
            _music.stingers.Add(new AdaptiveStinger { name = "Hit", instrument = "20" });
        }

        [TearDown]
        public void TearDown()
        {
            NoteEdits.RestoreAsset(_music);
            foreach (var made in _made) UnityEngine.Object.DestroyImmediate(made, true);
            _made.Clear();
        }

        private List<string> Issues() => AdaptiveMusicChecks.Of(_music, null).Select(i => i.Text).ToList();

        [Test]
        public void Renaming_a_section_follows_it_everywhere()
        {
            _music.sections[0].next = "Combat";
            _music.rules.Add(new AdaptiveRule { from = "Combat", to = "Explore", bridge = "Combat" });
            _music.defaultRule.bridge = "Combat";
            AdaptiveMusicView.RenameSection(_music, 1, "Battle");
            AdaptiveMusicView.RenameSection(_music, 0, "Roam");
            Assert.AreEqual("Roam", _music.initialSection);
            Assert.AreEqual("Battle", _music.sections[0].next);
            Assert.AreEqual(("Battle", "Roam", "Battle"), (_music.rules[0].from, _music.rules[0].to, _music.rules[0].bridge));
            Assert.AreEqual("Battle", _music.defaultRule.bridge);
        }

        [Test]
        public void Renaming_one_of_two_sections_with_a_name_leaves_the_references()
        {
            _music.sections[2].name = "Combat";
            _music.sections[0].next = "Combat";
            AdaptiveMusicView.RenameSection(_music, 2, "Fill");
            Assert.AreEqual("Combat", _music.sections[0].next);
        }

        [Test]
        public void Renaming_a_parameter_or_a_stinger_follows_it_everywhere()
        {
            var layer = _music.sections[0].layers[0];
            layer.parameter = "intensity";
            layer.parts.Add(new AdaptivePart { part = "Kick", parameter = "intensity" });
            _music.rules.Add(new AdaptiveRule { to = "Combat", stinger = "Hit" });
            AdaptiveMusicView.RenameParameter(_music, 0, "danger");
            AdaptiveMusicView.RenameStinger(_music, 0, "Bell");
            Assert.AreEqual(("danger", "danger", "Bell"), (layer.parameter, layer.parts[0].parameter, _music.rules[0].stinger));
        }

        [Test]
        public void A_music_that_is_complete_has_nothing_to_warn_about()
        {
            CollectionAssert.IsEmpty(Issues());
        }

        [Test]
        public void A_name_that_is_missing_is_warned_about()
        {
            _music.sections[0].layers[0].parameter = "danger";
            _music.rules.Add(new AdaptiveRule { to = "Boss" });
            Assert.IsTrue(Issues().Any(i => i.Contains("danger")), string.Join("; ", Issues()));
            Assert.IsTrue(Issues().Any(i => i.Contains("Boss")), string.Join("; ", Issues()));
        }

        [Test]
        public void Two_tracks_on_a_gain_channel_are_warned_about_and_one_in_two_sections_is_not()
        {
            foreach (var section in _music.sections) section.layers[0].gainChannel = "gain";
            CollectionAssert.IsEmpty(Issues());
            var pad = _music.timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Pad");
            pad.CreateClip<CsoundUnityScorePlayableClip>().duration = _music.timeline.duration;
            _music.sections[1].layers.Add(new AdaptiveLayer { track = pad, gainChannel = "gain" });
            Assert.IsTrue(Issues().Any(i => i.Contains("Drums and Pad share the gain channel \"gain\"")), string.Join("; ", Issues()));
        }

        [Test]
        public void A_preset_says_which_channels_it_leaves_alone()
        {
            var section = _music.sections[0];
            section.preset = Make<CsoundUnityPreset>();
            section.preset.channels = null;
            CollectionAssert.IsEmpty(CsoundUnityAdaptiveMusicPlayer.LeftOut(_music, section));
            section.preset.channels = new List<CsoundChannelController>
            {
                new CsoundChannelController { channel = "tone", type = "rslider" }, null,
                new CsoundChannelController { channel = "x", channelY = "heat", type = "xypad" }
            };
            CollectionAssert.IsEmpty(CsoundUnityAdaptiveMusicPlayer.LeftOut(_music, section));
            _music.parameters[0].channel = "heat";
            CollectionAssert.AreEqual(new[] { "x", "heat" }, CsoundUnityAdaptiveMusicPlayer.LeftOut(_music, section));
        }

        [Test]
        public void A_lost_track_is_removed_from_the_section_it_is_in([Values("", "Explore")] string name)
        {
            _music.sections[2].name = name;
            _music.sections[2].layers.Add(new AdaptiveLayer());
            AdaptiveMusicChecks.Of(_music, null).First(i => i.Text.Contains("no longer has")).Fix();
            Assert.AreEqual(1, _music.sections[2].layers.Count);
            Assert.AreEqual(1, _music.sections[0].layers.Count);
        }

        [Test]
        public void Every_fix_that_is_offered_clears_its_warning()
        {
            _music.sections[1].name = "Explore";
            _music.sections[0].layers[0].parameter = "danger";
            _music.rules.Add(new AdaptiveRule { to = "Boss" });
            _music.sections[0].playBars = 2;
            _music.sections[0].next = "Boss";
            var clip = (CsoundUnityScorePlayableClip)_drums.GetClips().First().asset;
            clip.template.followSharedTempo = false;
            for (var left = 20; left > 0; left--)
            {
                var issues = AdaptiveMusicChecks.Of(_music, null);
                var fixable = issues.FirstOrDefault(i => i.Fix != null);
                if (fixable.Fix == null) return;
                fixable.Fix();
                Assert.IsFalse(Issues().Contains(fixable.Text), $"{fixable.FixName} left: {fixable.Text}");
            }
            Assert.Fail(string.Join("; ", Issues()));
        }

        [Test]
        public void A_change_outside_play_goes_to_the_asset_and_can_be_undone()
        {
            NoteEdits.Change(_music, "Rename Section", m => AdaptiveMusicView.RenameSection(m, 0, "Roam"));
            Assert.IsFalse(NoteEdits.HasDraft(_music));
            Assert.AreEqual("Roam", _music.sections[0].name);
            UnityEditor.Undo.PerformUndo();
            Assert.AreEqual("Explore", _music.sections[0].name);
            Assert.AreEqual("Explore", _music.initialSection);
        }
    }
}

#endif
