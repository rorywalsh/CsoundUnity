#if USE_TIMELINES
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Csound.Unity.Timelines;
using Csound.Unity.Utilities;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.Timeline;
using Score = Csound.Unity.Timelines.CsoundUnityScorePlayableBehaviour;

namespace Csound.Unity.Tests
{
    /// <summary>
    /// Adaptive music over a looping Timeline of two bars at 240 BPM: a track of sequences and a track of drums. Every
    /// note is placed on the beats counted from the start, loops included.
    /// </summary>
    public class AdaptiveMusicPlayerTest
    {
        private const float Bpm = 240;
        private const double Loop = 2;
        private const double Late = 0.05;

        private const string Csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps=32
nchnls=2
0dbfs=1
instr 1
endin
instr 2
endin
instr 20
 chnset p4, ""hit""
endin
</CsInstruments>
<CsScore>
f 0 z
</CsScore>
</CsoundSynthesizer>";

        private readonly List<Object> _made = new List<Object>();
        private readonly List<(double beat, string part)> _heard = new List<(double, string)>();
        private readonly List<string> _sections = new List<string>();
        private CsoundUnity _csound;
        private PlayableDirector _director;
        private CsoundUnityAdaptiveMusic _music;
        private CsoundUnityAdaptiveMusicPlayer _player;
        private TrackAsset _notes, _drums;
        private double _lastTime;
        private int _loops;
        private bool _started;

        private T Keep<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }

        /// <summary>A sequence with one note on every beat, on one part or more.</summary>
        private CsoundUnityNoteSequence Sequence(string name, int beats, params string[] parts)
        {
            var sequence = Keep(ScriptableObject.CreateInstance<CsoundUnityNoteSequence>());
            sequence.name = name;
            sequence.phrase = new NotePhrase { lengthBeats = beats };
            foreach (var part in parts)
            {
                var made = new NotePart { name = part, instrument = "1" };
                for (var beat = 0; beat < beats; beat++) made.Add(new PhraseNote(beat, 0.25, 60));
                sequence.phrase.parts.Add(made);
            }
            return sequence;
        }

        private static CsoundUnityScorePlayableClip Clip(TrackAsset track, Score.ScoreMode mode)
        {
            var clip = track.CreateClip<CsoundUnityScorePlayableClip>();
            clip.start = 0;
            clip.duration = Loop;
            var asset = (CsoundUnityScorePlayableClip)clip.asset;
            asset.emitNoteEvents = true;
            asset.template.bpm = Bpm;
            asset.template.followSharedTempo = true;
            asset.template.scoreInfo.mode = mode;
            return asset;
        }

        private void Build()
        {
            var timeline = Keep(ScriptableObject.CreateInstance<TimelineAsset>());
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = Loop;
            _notes = timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Notes");
            _drums = timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Drums");
            Clip(_notes, Score.ScoreMode.Notes);
            var info = Clip(_drums, Score.ScoreMode.Pattern).template.scoreInfo;
            info.patternPerStepBpm = true;
            info.patternSteps = 4;
            info.patternDivision = RhythmicDivision.Quarter;
            info.patternLanes = new List<Score.PatternLane>
            {
                new Score.PatternLane { label = "Kick", instrN = "2", enabled = true, velocity = 1, pattern = new[] { true, true, true, true } }
            };

            _music = Keep(ScriptableObject.CreateInstance<CsoundUnityAdaptiveMusic>());
            _music.timeline = timeline;
            _music.defaultRule.exitAt = NoteSwitchTime.NextBar;

            var host = Keep(new GameObject("Csound"));
            host.SetActive(false);
            _csound = host.AddComponent<CsoundUnity>();
            _csound.LoadCsdFromString(Csd, startNow: false);
            host.SetActive(true);

            var owner = Keep(new GameObject("Player"));
            owner.SetActive(false);
            _director = owner.AddComponent<PlayableDirector>();
            _director.playOnAwake = true;
            _director.extrapolationMode = DirectorWrapMode.Loop;
            _director.playableAsset = timeline;
            _director.SetGenericBinding(_notes, _csound);
            _director.SetGenericBinding(_drums, _csound);
            var controller = owner.AddComponent<CsoundUnityTimelineController>();
            controller.director = _director;
            controller.enablePlaybackEvents = true;
            controller.useMasterTempo = controller.useSharedBeatClock = true;
            controller.masterBpm = Bpm;
            controller.NoteScheduled += Hear;
            _player = owner.AddComponent<CsoundUnityAdaptiveMusicPlayer>();
            _player.music = _music;
            _player.csound = _csound;
            _player.OnSectionChanged.AddListener(_sections.Add);
        }

        private void Hear(CsoundUnityTimelineNoteEvent note)
        {
            Follow();
            _heard.Add(((_loops * Loop + note.DirectorTime + note.OnsetSeconds) * Bpm / 60, note.LaneName));
        }

        private void Follow()
        {
            if (_director.time < _lastTime) _loops++;
            _lastTime = _director.time;
        }

        private double Beat => (_loops * Loop + _lastTime) * Bpm / 60;

        private IEnumerator Until(double beat)
        {
            var timeout = Time.realtimeSinceStartup + 15;
            while ((!_started || Beat < beat) && Time.realtimeSinceStartup < timeout)
            {
                yield return null;
                _started |= _player.ActiveSection != null;
                if (_started) Follow();
                else (_loops, _lastTime) = (0, 0);
            }
            Assert.Less(Time.realtimeSinceStartup, timeout, "the music did not get there");
        }

        private AdaptiveSection Section(string name, params AdaptiveLayer[] layers)
        {
            var section = new AdaptiveSection { name = name, layers = layers.ToList() };
            _music.sections.Add(section);
            return section;
        }

        private AdaptiveLayer Layer(TrackAsset track, params CsoundUnityNoteSequence[] sequences)
            => new AdaptiveLayer { track = track, sequences = sequences.ToList() };

        /// <summary>The part is heard on every beat of a range, once each, and nowhere else.</summary>
        private void AssertHeard(string part, int from, int to)
        {
            var beats = _heard.Where(n => n.part == part).Select(n => n.beat).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(from, to - from).Select(b => (double)b),
                beats.Select(b => System.Math.Round(b)).TakeWhile(b => b < to), $"{part}: {string.Join(" ", beats.Select(b => b.ToString("F2")))}");
            Assert.IsTrue(beats.All(b => System.Math.Abs(b - System.Math.Round(b)) < Late), $"{part}: {string.Join(" ", beats.Select(b => b.ToString("F2")))}");
        }

        [SetUp]
        public void SetUp()
        {
            _heard.Clear();
            _sections.Clear();
            (_loops, _lastTime, _started) = (0, 0, false);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = _made.Count - 1; i >= 0; i--)
            {
                if (_made[i] != null) Object.DestroyImmediate(_made[i]);
            }
            _made.Clear();
        }

        [UnityTest]
        public IEnumerator A_change_falls_on_one_bar_for_every_track_and_crosses_the_loop()
        {
            Build();
            Section("Calm", Layer(_notes, Sequence("Calm", 6, "calm")));
            Section("Full", Layer(_notes, Sequence("Full", 4, "full")), Layer(_drums));
            _player.gameObject.SetActive(true);

            yield return Until(9);
            Assert.IsTrue(_player.RequestSection("Full"));
            Assert.AreEqual("Full", _player.PendingSection);
            yield return Until(21);
            Assert.IsTrue(_player.RequestSection("Calm"));
            yield return Until(29);

            Assert.IsFalse(_heard.Any(n => n.part == "calm" && n.beat > 11.5 && n.beat < 23.5), "calm is silent while full plays");
            _heard.RemoveAll(n => n.part == "calm" && n.beat > 23.5);
            AssertHeard("calm", 0, 12);
            AssertHeard("full", 12, 24);
            AssertHeard("Kick", 12, 24);
            CollectionAssert.AreEqual(new[] { "Calm", "Full", "Calm" }, _sections);
        }

        [UnityTest]
        public IEnumerator Variants_take_turns_and_a_section_ends_on_its_own()
        {
            Build();
            var intro = Section("Intro", Layer(_notes, Sequence("A", 4, "a"), Sequence("B", 4, "b")));
            (intro.playBars, intro.next) = (3, "Loop");
            Section("Loop", Layer(_notes, Sequence("C", 8, "c")));
            _player.gameObject.SetActive(true);
            yield return Until(17);

            var played = string.Concat(_heard.Where(n => n.beat < 15.5 && n.part != "Kick").OrderBy(n => n.beat).Select(n => n.part));
            Assert.AreEqual("aaaabbbbaaaacccc", played);
        }

        [UnityTest]
        public IEnumerator Parameters_open_parts_and_move_channels()
        {
            Build();
            _music.parameters.Add(new AdaptiveParameter { name = "intensity", channel = "heat", smoothing = 0.05f });
            var layer = Layer(_notes, Sequence("Song", 4, "bass", "lead"));
            layer.parts.Add(new AdaptivePart { part = "lead", parameter = "intensity", min = 0.5f, max = 1, gainChannel = "leadGain" });
            Section("Song", layer);
            _music.layerFade = 0.1f;
            _player.gameObject.SetActive(true);

            yield return Until(5);
            Assert.AreEqual(0, _csound.GetChannel("leadGain"), 1e-6);
            Assert.IsTrue(_player.SetParameter("intensity", 2));
            Assert.AreEqual(1, _player.GetParameter("intensity"));
            yield return Until(11);
            Assert.AreEqual(1, _csound.GetChannel("heat"), 1e-3);
            Assert.AreEqual(1, _csound.GetChannel("leadGain"), 1e-6);
            _player.SetParameter("intensity", 0);
            yield return Until(15);
            Assert.AreEqual(0, _csound.GetChannel("leadGain"), 1e-6);

            AssertHeard("bass", 0, 15);
            AssertHeard("lead", 8, 12);
        }

        [UnityTest]
        public IEnumerator A_preset_leaves_alone_what_the_music_moves()
        {
            Build();
            _music.parameters.Add(new AdaptiveParameter { name = "intensity", channel = "heat", defaultValue = 0.4f });
            var full = Layer(_notes, Sequence("Full", 4, "full"));
            full.gainChannel = "fullGain";
            Section("Calm", Layer(_notes, Sequence("Calm", 4, "calm")));
            var section = Section("Full", full);
            section.preset = Keep(CsoundUnity.CreatePreset("Full", _csound.csoundFileName, new List<CsoundChannelController>
            {
                new CsoundChannelController { channel = "heat", type = "rslider", value = 0.9f, max = 1 },
                new CsoundChannelController { channel = "fullGain", type = "rslider", value = 0.2f, max = 1 },
                new CsoundChannelController { channel = "tone", type = "rslider", value = 0.7f, max = 1 }
            }));
            _player.gameObject.SetActive(true);

            yield return Until(1);
            Assert.AreEqual(0, _csound.GetChannel("fullGain"), 1e-6);
            _player.RequestSection("Full");
            yield return Until(5);
            Assert.AreEqual(0.7, _csound.GetChannel("tone"), 1e-4);
            Assert.AreEqual(0.4, _csound.GetChannel("heat"), 1e-4);
            Assert.AreEqual(1, _csound.GetChannel("fullGain"), 1e-6);
        }

        [UnityTest]
        public IEnumerator A_stinger_plays_with_the_change_and_the_end_fades()
        {
            Build();
            var pad = Layer(_notes, Sequence("Pad", 4, "pad"));
            pad.gainChannel = "padGain";
            Section("Calm", pad);
            Section("Full", pad, Layer(_drums));
            _music.stingers.Add(new AdaptiveStinger { name = "Hit", instrument = "20", pFields = "7", cooldown = 60 });
            _music.rules.Add(new AdaptiveRule { to = "Full", exitAt = NoteSwitchTime.NextBar, stinger = "Hit" });
            var stingers = new List<string>();
            _player.OnStinger.AddListener(stingers.Add);
            _player.gameObject.SetActive(true);

            yield return Until(1);
            _player.RequestSection("Full");
            yield return Until(3);
            Assert.AreEqual(0, _csound.GetChannel("hit"), 1e-6);
            yield return Until(5);
            Assert.AreEqual(7, _csound.GetChannel("hit"), 1e-6);
            Assert.IsFalse(_player.PlayStinger("Hit"), "it has just played");
            CollectionAssert.AreEqual(new[] { "Hit" }, stingers);

            _player.Stop(NoteSwitchTime.NextBar, 0.5f);
            yield return Until(9);
            var halfway = _csound.GetChannel("padGain");
            Assert.That(halfway, Is.GreaterThan(0.1).And.LessThan(0.95));
            var timeout = Time.realtimeSinceStartup + 5;
            while (_player.IsPlaying && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.AreNotEqual(PlayState.Playing, _director.state);
            Assert.AreEqual(0, _csound.GetChannel("padGain"), 1e-6);
            AssertHeard("Kick", 4, 8);
            Assert.IsTrue(_heard.Any(n => n.part == "pad" && n.beat > 8.5), "the layer that fades goes on playing");
            Assert.AreEqual(string.Empty, _sections.Last());
        }

        [UnityTest]
        public IEnumerator A_track_that_comes_in_keeps_the_variant_it_drew()
        {
            Build();
            Section("Calm", Layer(_drums));
            var layer = Layer(_notes, Enumerable.Range(0, 12).Select(i => Sequence($"V{i}", 4, $"v{i}")).ToArray());
            layer.variants = AdaptiveVariants.Random;
            Section("Full", layer);
            _player.gameObject.SetActive(true);

            yield return Until(1);
            _player.RequestSection("Full");
            yield return Until(9);
            var first = _heard.Where(n => n.part.StartsWith("v") && n.beat < 7.5).Select(n => n.part).ToArray();
            Assert.AreEqual(4, first.Length, string.Join(" ", first));
            Assert.AreEqual(1, first.Distinct().Count(), string.Join(" ", first));
        }

        [UnityTest]
        public IEnumerator A_section_can_be_renamed_as_it_plays_more_than_once()
        {
            Build();
            Section("Calm", Layer(_notes, Sequence("Calm", 4, "calm")));
            var full = Section("Full", Layer(_notes, Sequence("Full", 4, "full")));
            _player.gameObject.SetActive(true);
            yield return Until(1);
            _player.RequestSection("Full");
            yield return Until(5);
            foreach (var name in new[] { "Battle", "Fight", "Full" })
            {
                full.name = name;
                yield return null;
                yield return null;
                Assert.AreEqual(name, _player.ActiveSection);
                Assert.IsNull(_player.PendingSection);
            }
            yield return Until(9);
            AssertHeard("full", 4, 9);
            CollectionAssert.AreEqual(new[] { "Calm", "Full" }, _sections);
        }

        [UnityTest]
        public IEnumerator A_preset_gets_there_whatever_the_music_does_next([Values] bool playerGoes)
        {
            Build();
            var other = Keep(new GameObject("Other"));
            other.SetActive(false);
            var drums = other.AddComponent<CsoundUnity>();
            drums.LoadCsdFromString(Csd, startNow: false);
            typeof(CsoundUnity).GetField("_csoundFileName", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(drums, "Drums.csd");
            other.SetActive(true);
            _director.SetGenericBinding(_drums, drums);

            // The parameter is in both presets, and is left out of them.
            _music.parameters.Add(new AdaptiveParameter { name = "intensity", channel = "heat" });
            AdaptiveSection WithPreset(string name, TrackAsset track, CsoundUnity instance)
            {
                var section = Section(name, Layer(track));
                section.presetSeconds = 1.5f;
                section.preset = Keep(CsoundUnity.CreatePreset(name, instance.csoundFileName, new List<CsoundChannelController>
                {
                    new CsoundChannelController { channel = "heat", type = "rslider", value = 0.9f, max = 1 },
                    new CsoundChannelController { channel = "switch", type = "checkbox", value = 1, max = 1 }
                }));
                return section;
            }
            Section("Calm", Layer(_drums));
            WithPreset("Synth", _drums, _csound);
            WithPreset("Drums", _drums, drums);
            _player.gameObject.SetActive(true);

            yield return Until(1);
            _player.RequestSection("Synth");
            yield return Until(5);
            Assert.AreEqual(0, _csound.GetChannel("switch"), 1e-6, "a checkbox is set at the end");
            if (playerGoes) Object.Destroy(_player);
            else _player.RequestSection("Drums");
            yield return new WaitForSecondsRealtime(3);
            Assert.AreEqual(1, _csound.GetChannel("switch"), 1e-6);
            Assert.AreEqual(playerGoes ? 0 : 1, drums.GetChannel("switch"), 1e-6);
            Assert.AreEqual("Synth", _csound.CurrentPreset.presetName);
        }

        [UnityTest]
        public IEnumerator A_stinger_rests_from_when_it_is_heard()
        {
            Build();
            Section("Calm", Layer(_notes, Sequence("Calm", 8, "calm")));
            _music.stingers.Add(new AdaptiveStinger { name = "Hit", instrument = "20", playAt = NoteSwitchTime.EndOfPhrase, cooldown = 1.25f });
            _player.gameObject.SetActive(true);

            yield return Until(1);
            Assert.IsTrue(_player.PlayStinger("Hit"));
            yield return Until(7);
            Assert.IsFalse(_player.PlayStinger("Hit"), "it is waiting");
            yield return Until(9);
            Assert.IsFalse(_player.PlayStinger("Hit"), "it has just played");
            yield return Until(14);
            Assert.IsTrue(_player.PlayStinger("Hit"));
        }

        [UnityTest]
        public IEnumerator A_part_or_a_sound_with_a_gain_goes_on_through_the_final_fade()
        {
            Build();
            var song = Sequence("Song", 4, "bass", "lead", "kit");
            for (var i = 1; i < 3; i++) song.phrase.parts[i].sounds.Add(new DrumSound { midi = 60, name = i == 1 ? "Stab" : "Boom" });
            var layer = Layer(_notes, song);
            layer.parts.Add(new AdaptivePart { part = "lead", gainChannel = "leadGain" });
            layer.parts.Add(new AdaptivePart { part = "Boom", gainChannel = "boomGain" });
            Section("Song", layer);
            _player.gameObject.SetActive(true);

            yield return Until(1);
            _player.Stop(NoteSwitchTime.NextBar, 1);
            var timeout = Time.realtimeSinceStartup + 10;
            while (_player.IsPlaying && Time.realtimeSinceStartup < timeout)
            {
                Follow();
                yield return null;
            }
            AssertHeard("bass", 0, 4);
            Assert.AreEqual(4, _heard.Count(n => n.part == "bass"));
            AssertHeard("lead", 0, 8);
            AssertHeard("kit", 0, 8);
        }
    }
}

#endif
