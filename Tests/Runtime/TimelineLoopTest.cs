#if USE_TIMELINES

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Csound.Unity.Timelines;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.Timeline;

namespace Csound.Unity.Tests
{
    /// <summary>
    /// What a clip schedules each time a looping Timeline starts over. The clip covers the whole Timeline, or
    /// goes past its end, so the playhead never leaves it.
    /// </summary>
    public class TimelineLoopTest
    {
        private const double Length = 0.5;
        private const int NotesPerPass = 4;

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
</CsInstruments>
<CsScore>
f 0 z
</CsScore>
</CsoundSynthesizer>";

        private GameObject _host;
        private GameObject _owner;
        private TimelineAsset _timeline;
        private PlayableDirector _director;
        private readonly List<int> _passes = new List<int>();
        private readonly List<CsoundUnityTimelineClipEndReason> _ends = new List<CsoundUnityTimelineClipEndReason>();
        private int _notes;

        private IEnumerator Play(double clipLength, bool perStep, bool transport)
        {
            _passes.Clear();
            _ends.Clear();
            _notes = 0;

            _host = new GameObject("TimelineLoopTest");
            _host.SetActive(false);
            var csound = _host.AddComponent<CsoundUnity>();
            csound.LoadCsdFromString(Csd, startNow: false);
            _host.SetActive(true);
            for (var frame = 0; frame < 600 && !csound.IsInitialized; frame++) yield return null;
            Assert.IsTrue(csound.IsInitialized);

            _timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            _timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            _timeline.fixedDuration = Length;
            var track = _timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Track");
            var clip = track.CreateClip<CsoundUnityScorePlayableClip>();
            clip.start = 0;
            clip.duration = clipLength;
            var asset = (CsoundUnityScorePlayableClip)clip.asset;
            asset.emitNoteEvents = true;
            asset.template.bpm = 120;
            asset.template.followSharedTempo = transport;
            var info = asset.template.scoreInfo;
            info.mode = CsoundUnityScorePlayableBehaviour.ScoreMode.Pattern;
            info.patternPerStepBpm = perStep;
            info.patternSteps = NotesPerPass;
            info.patternLanes = new List<CsoundUnityScorePlayableBehaviour.PatternLane>
            {
                new CsoundUnityScorePlayableBehaviour.PatternLane
                {
                    instrN = "1", enabled = true, velocity = 1, pattern = Enumerable.Repeat(true, NotesPerPass).ToArray()
                }
            };

            _owner = new GameObject("Director");
            _owner.SetActive(false);
            _director = _owner.AddComponent<PlayableDirector>();
            _director.playOnAwake = false;
            _director.extrapolationMode = DirectorWrapMode.Loop;
            _director.playableAsset = _timeline;
            _director.SetGenericBinding(track, csound);
            var controller = _owner.AddComponent<CsoundUnityTimelineController>();
            controller.director = _director;
            controller.enablePlaybackEvents = true;
            controller.useMasterTempo = controller.useSharedBeatClock = controller.useMusicalTransport = transport;
            controller.NoteScheduled += _ => _notes++;
            controller.ClipEnded += e =>
            {
                _ends.Add(e.EndReason);
                _passes.Add(_notes);
                _notes = 0;
            };
            _owner.SetActive(true);
            _director.Play();
        }

        [TearDown]
        public void TearDown()
        {
            if (_owner != null) Object.DestroyImmediate(_owner);
            if (_host != null) Object.DestroyImmediate(_host);
            if (_timeline != null) Object.DestroyImmediate(_timeline);
        }

        [UnityTest]
        public IEnumerator Every_pass_schedules_the_whole_pattern([Values(Length, Length * 2)] double clipLength,
            [Values] bool perStep, [Values] bool transport)
        {
            yield return Play(clipLength, perStep, transport);

            var until = Time.realtimeSinceStartup + 10;
            while (_passes.Count < 3 && Time.realtimeSinceStartup < until) yield return null;

            Assert.AreEqual($"{NotesPerPass} {NotesPerPass} {NotesPerPass}", string.Join(" ", _passes));
            Assert.IsTrue(_ends.All(e => e == CsoundUnityTimelineClipEndReason.Loop), string.Join(", ", _ends));
        }

        [UnityTest]
        public IEnumerator A_seek_back_does_not_start_the_clip_over()
        {
            yield return Play(Length, false, false);
            while (_director.time < Length * 0.6) yield return null;

            var scheduled = _notes;
            _director.time = Length * 0.5;
            yield return null;
            yield return null;

            Assert.AreEqual(NotesPerPass, scheduled);
            Assert.AreEqual(scheduled, _passes.Sum() + _notes, "the pattern is not sent again");
        }
    }
}

#endif
