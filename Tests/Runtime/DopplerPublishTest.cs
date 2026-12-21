using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Csound.Unity.Utilities.MonoBehaviours;

#if !UNITY_WEBGL || UNITY_EDITOR
namespace Csound.Unity.Tests
{
    /// <summary>
    /// <see cref="CsoundUnityDoppler.Publish"/> on an emitter whose own Start has not run yet.
    /// A pool that leases an emitter writes the propagation delay before the score event, which can
    /// be the frame the component was added, so Publish has to stand on its own.
    /// </summary>
    public class DopplerPublishTest
    {
        private const string Csd = @"<CsoundSynthesizer>
<CsOptions>
-d
</CsOptions>
<CsInstruments>
sr=48000
ksmps=32
nchnls=2
0dbfs=1
instr 1
asignal init 0
chnset asignal, ""flight_1""
endin
</CsInstruments>
<CsScore>
f 0 z
i 1 0 -1
</CsScore>
</CsoundSynthesizer>";

        private GameObject _host;
        private GameObject _ears;
        private CsoundUnity _csound;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _ears = new GameObject("Listener", typeof(AudioListener));
            _ears.transform.position = Vector3.zero;

            _host = new GameObject("DopplerPublishTest");
            _host.SetActive(false);
            _csound = _host.AddComponent<CsoundUnity>();
            _csound.LoadCsdFromString(Csd, startNow: false);
            _host.SetActive(true);
            for (var frame = 0; frame < 600 && !_csound.IsInitialized; frame++) yield return null;
            Assert.IsTrue(_csound.IsInitialized, "Csound did not initialise.");
            Assert.IsTrue(_csound.HasCompiled, "The csd did not compile.");
            Assert.Greater(_csound.availableAudioChannels.Count, 0, "The csd published no audio channel.");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            if (_ears != null) Object.DestroyImmediate(_ears);
        }

        [UnityTest]
        public IEnumerator ExplicitVoiceWorksWithoutAChildOrParent()
        {
            var emitter = new GameObject("Detached emitter");
            try
            {
                emitter.transform.position = new Vector3(0f, 0f, 34f);
                var doppler = emitter.AddComponent<CsoundUnityDoppler>();
                doppler.Bind(_csound, "flight_1");
                doppler.Publish();
                Assert.AreEqual(0.1f, (float)_csound.GetChannel("flight_1delay"), 1e-3f);
                doppler.Bind(_csound, "flight_2");
                emitter.transform.position *= 2f;
                doppler.Publish();
                yield return null;
                doppler.Publish();
                Assert.AreEqual(0.2f, (float)_csound.GetChannel("flight_2delay"), 1e-3f);
                Assert.AreEqual(0.1f, (float)_csound.GetChannel("flight_1delay"), 1e-3f);
                Object.DestroyImmediate(_ears);
                doppler.Publish();
                Assert.IsFalse(doppler.IsInitialized);
            }
            finally
            {
                Object.DestroyImmediate(emitter);
            }
        }

        /// <summary>The delay reaches the channel on the frame the emitter is built, before any Update.</summary>
        [UnityTest]
        public IEnumerator PublishesBeforeItsOwnStartHasRun()
        {
            var emitter = new GameObject("Flight Emitter 1");
            emitter.transform.SetParent(_host.transform, false);
            emitter.transform.position = new Vector3(0f, 0f, 34f);

            var child = emitter.AddComponent<CsoundUnityChild>();
            child.Init(_csound, CsoundUnityChild.AudioChannels.MONO);
            child.SetAudioChannel(0, _csound.availableAudioChannels.IndexOf("flight_1"));

            var doppler = emitter.AddComponent<CsoundUnityDoppler>();

            // No frame in between: AddComponent has run Awake, never Start, so nothing the
            // coroutine resolves is in place.
            doppler.Publish();

            var delay = (float)_csound.GetChannel("flight_1delay");
            Assert.AreEqual(34f / 340f, delay, 1e-3f,
                "Publish left the propagation delay unwritten before its own Start had run.");

            Object.DestroyImmediate(emitter);
            yield return null;
        }

        /// <summary>A leased emitter publishes from where it is now, with no speed from the jump.</summary>
        [UnityTest]
        public IEnumerator PublishesAgainWhenTheEmitterIsReused()
        {
            var emitter = new GameObject("Flight Emitter 1");
            emitter.transform.SetParent(_host.transform, false);
            var child = emitter.AddComponent<CsoundUnityChild>();
            child.Init(_csound, CsoundUnityChild.AudioChannels.MONO);
            child.SetAudioChannel(0, _csound.availableAudioChannels.IndexOf("flight_1"));
            var doppler = emitter.AddComponent<CsoundUnityDoppler>();

            emitter.transform.position = new Vector3(0f, 0f, 34f);
            doppler.Publish();
            yield return null;

            emitter.transform.position = new Vector3(0f, 0f, 170f);
            doppler.Publish();

            Assert.AreEqual(170f / 340f, (float)_csound.GetChannel("flight_1delay"), 1e-3f,
                "The reused emitter kept the delay of its previous owner.");
            Assert.AreEqual(0f, (float)_csound.GetChannel("flight_1closing"), 1e-3f,
                "The jump to a new owner was published as motion through the air.");
            Assert.AreEqual(1f, (float)_csound.GetChannel("flight_1dopplerRatio"), 1e-3f,
                "The jump to a new owner shifted the pitch.");

            Object.DestroyImmediate(emitter);
        }
    }
}
#endif
