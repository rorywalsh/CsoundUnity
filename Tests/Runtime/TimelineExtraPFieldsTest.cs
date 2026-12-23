#if USE_TIMELINES

using System.Collections;
using System.Collections.Generic;
using Csound.Unity.Timelines;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.Timeline;
using ScoreMode = Csound.Unity.Timelines.CsoundUnityScorePlayableBehaviour.ScoreMode;

namespace Csound.Unity.Tests
{
    /// <summary>The extra p-fields of a clip, as the instrument receives them in each mode that generates its events.</summary>
    public class TimelineExtraPFieldsTest
    {
        private const string Csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps=32
nchnls=2
0dbfs=1
instr 1
Stone strget p7
chnset p4, ""pitch""
chnset p5, ""level""
chnset p6, ""empty""
chnset Stone, ""tone""
chnset p8, ""last""
endin
</CsInstruments>
<CsScore>
f 0 z
</CsScore>
</CsoundSynthesizer>";

        private GameObject _host;
        private GameObject _owner;
        private TimelineAsset _timeline;

        [TearDown]
        public void TearDown()
        {
            if (_owner != null) Object.DestroyImmediate(_owner);
            if (_host != null) Object.DestroyImmediate(_host);
            if (_timeline != null) Object.DestroyImmediate(_timeline);
        }

        [UnityTest]
        public IEnumerator They_reach_the_instrument_in_order(
            [Values(ScoreMode.Swarm, ScoreMode.Arpeggio, ScoreMode.Euclidean, ScoreMode.Stochastic, ScoreMode.Chord)] ScoreMode mode,
            [Values] bool perNote)
        {
            _host = new GameObject("TimelineExtraPFieldsTest");
            _host.SetActive(false);
            var csound = _host.AddComponent<CsoundUnity>();
            csound.LoadCsdFromString(Csd, startNow: false);
            _host.SetActive(true);
            for (var frame = 0; frame < 600 && !csound.IsInitialized; frame++) yield return null;
            Assert.IsTrue(csound.IsInitialized);
            csound.SetChannel("empty", 1);

            _timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            var track = _timeline.CreateTrack<CsoundUnityScoreTrack>(null, "Track");
            var clip = track.CreateClip<CsoundUnityScorePlayableClip>();
            clip.start = 0;
            clip.duration = 5;
            var template = ((CsoundUnityScorePlayableClip)clip.asset).template;
            template.pitchBase = 440;
            template.stochasticHitProbability = 1;
            var info = template.scoreInfo;
            info.mode = mode;
            info.arpPerNoteBpm = info.euclideanPerNoteBpm = info.chordRepeat = perNote;
            info.parameters = new List<string> { "0.75", "", "\"glass bell\"", "-0.5" };

            _owner = new GameObject("Director");
            var director = _owner.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.playableAsset = _timeline;
            director.SetGenericBinding(track, csound);
            director.Play();

            var until = Time.realtimeSinceStartup + 5;
            while (csound.GetChannel("last") == 0 && Time.realtimeSinceStartup < until) yield return null;

            Assert.Greater(csound.GetChannel("pitch"), 0, "p4 stays the pitch");
            Assert.AreEqual(0.75, csound.GetChannel("level"), 1e-6, "p5");
            Assert.AreEqual(0, csound.GetChannel("empty"), 1e-6, "p6, empty, holds its place");
            Assert.AreEqual("glass bell", csound.GetStringChannel("tone"), "p7");
            Assert.AreEqual(-0.5, csound.GetChannel("last"), 1e-6, "p8");
        }
    }
}

#endif
