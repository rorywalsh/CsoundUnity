using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using UnityEngine.Audio;
#endif

namespace Csound.Unity.Tests
{
    public class DynamicAudioChannelTest
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int Frames = 128;
        private GameObject _host;
        private CsoundUnity _parent;
        private Action _drain;
        private Action<int, bool> _publish;
#if UNITY_6000_0_OR_NEWER
        private readonly List<int> _ids = new List<int>();
#endif

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("Channel test");
            _host.SetActive(false);
            _parent = _host.AddComponent<CsoundUnity>();
            Set(_parent, "bufferSize", Frames);
            _drain = Bind<Action>(_parent, "UpdateAvailableAudioChannels");
            _publish = Bind<Action<int, bool>>(_parent, "PublishAudioChannels");
        }

        [TearDown]
        public void TearDown()
        {
#if UNITY_6000_0_OR_NEWER
            foreach (var id in _ids) CsoundChildRegistry.Unregister(id);
            _ids.Clear();
#endif
            UnityEngine.Object.DestroyImmediate(_host);
        }

        [TestCase(false)]
#if UNITY_6000_0_OR_NEWER
        [TestCase(true)]
#endif
        public void Children_keep_their_signals_when_an_earlier_channel_is_removed(bool generator)
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps=32
nchnls=1
0dbfs=1
instr 1
a1 init 0.125
a2 init -0.25
a3 init 0.5
chnset a1, ""dyn_1""
chnset a2, ""dyn_2""
chnset a3, ""dyn_3""
endin
</CsInstruments>
<CsScore>
i1 0 1
</CsScore>
</CsoundSynthesizer>";
            var bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
            try
            {
                Assert.IsTrue(bridge.CompiledOk);
                Set(_parent, "csound", bridge);
                Set(_parent, "initialized", true);
                Set(_parent, "compiledOk", true);
                var render = Bind<Action<float[], int>>(_parent, "OnAudioFilterRead");
                var block = new float[Frames];
                var first = Child(generator);
                var second = Child(generator);
                var third = Child(generator);
                _parent.AddAudioChannel("dyn_1");
                first.SetAudioChannel(0, "dyn_1");
                _parent.AddAudioChannel("dyn_2");
                second.SetAudioChannel(0, _parent.availableAudioChannels.IndexOf("dyn_2"));
                third.SetAudioChannel(0, "dyn_3");
                _parent.AddAudioChannel("dyn_3");
                var stereo = Child(generator, CsoundUnityChild.AudioChannels.STEREO);
                stereo.SetAudioChannel(0, "dyn_1");
                stereo.SetAudioChannel(1, "dyn_2");

                render(block, 1);
                Assert.That(Render(first)[Frames - 1], Is.EqualTo(0.125f));
                render(block, 1);
                AssertSignal(first, 0.125f);
                AssertSignal(second, -0.25f);
                AssertSignal(third, 0.5f);
                AssertStereo(stereo, 0.125f, -0.25f);

                _parent.RemoveAudioChannel("dyn_1");
                _parent.AddAudioChannel("dyn_4");
                Bind<Action>(second, "OnParentCsoundInitialized")();
                Assert.AreEqual(-1, first.selectedAudioChannelIndexByChannel[0]);
                Assert.AreEqual(0, second.selectedAudioChannelIndexByChannel[0]);
                Assert.AreEqual(1, third.selectedAudioChannelIndexByChannel[0]);
                render(block, 1);
                AssertSignal(first, 0);
                AssertSignal(second, -0.25f);
                AssertSignal(third, 0.5f);
                AssertStereo(stereo, 0, -0.25f);

                // Both publishers have the same version. The next read must switch immediately.
                second.SetAudioChannel(0, 1);
                AssertSignal(second, 0.5f);
                _parent.AddAudioChannel("dyn_1");
                render(block, 1);
                AssertSignal(first, 0.125f);
                AssertSignal(second, 0.5f);
                AssertSignal(third, 0.5f);
                AssertStereo(stereo, 0.125f, -0.25f);
            }
            finally
            {
                Set(_parent, "initialized", false);
                Set(_parent, "csound", null);
                bridge.Destroy();
            }
        }

        [Test]
        public void A_reader_survives_removal_and_republication_between_reads()
        {
            var reader = _parent.GetAudioChannelReader("voice");
            var data = new float[Frames];
            _parent.AddAudioChannel("voice");
            _drain();
            _parent.namedAudioChannelDataDict["voice"][0] = 0.25;
            _publish(Frames, false);
            Assert.AreEqual(Frames, reader.Read(data));
            Assert.IsFalse(reader.HasNewBlock);
            _parent.RemoveAudioChannel("voice");
            _parent.AddAudioChannel("voice");
            _drain();
            _parent.namedAudioChannelDataDict["voice"][0] = -0.5;
            _publish(Frames, false);
            Assert.IsTrue(reader.HasNewBlock);
            Assert.AreEqual(Frames, reader.Read(data));
            Assert.AreEqual(-0.5f, data[0]);
            Assert.AreEqual(0, reader.Read(data));
        }

        [Test]
        public void A_route_reads_the_first_block_of_a_recreated_channel()
        {
            var destination = new GameObject();
            destination.transform.SetParent(_host.transform);
            var sink = destination.AddComponent<CsoundUnity>();
            var mix = Bind<Action<int, AudioInputRoute[]>>(sink, "PrecomputeRouteMix");
            var routes = new[] { new AudioInputRoute { source = _parent, sourceChannelName = "voice" } };
            Set(_parent, "initialized", true);
            try
            {
                _parent.RequestAudioChannelSnapshots();
                _parent.AddAudioChannel("voice");
                _drain();
                _parent.namedAudioChannelDataDict["voice"][1] = 0.25;
                _publish(Frames, false);
                mix(0, routes);
                Assert.Greater(Get<float[]>(sink, "_routePreMixBuffer")[1], 0f);

                // Recreate the channel before the destination has observed its removal.
                _parent.RemoveAudioChannel("voice");
                _parent.AddAudioChannel("voice");
                _drain();
                _parent.namedAudioChannelDataDict["voice"][1] = -0.5;
                _publish(Frames, false);
                mix(0, routes);
                Assert.Less(Get<float[]>(sink, "_routePreMixBuffer")[1], 0f);
            }
            finally
            {
                Set(_parent, "initialized", false);
            }
        }

        [Test]
        public void Churn_keeps_enumerators_valid_and_storage_bounded()
        {
            _parent.GetAudioChannelReader("fixed");
            _parent.AddAudioChannel("fixed");
            _drain();
            for (int i = 0; i < 100; i++)
            {
                string name = "voice_" + i;
                _parent.AddAudioChannel(name);
                _parent.AddAudioChannel(name);
                var names = _parent.availableAudioChannels;
                Assert.AreEqual(2, names.Count);
                var iterator = names.GetEnumerator();
                Assert.IsTrue(iterator.MoveNext());
                var publish = Task.Run(() => { _drain(); _publish(Frames, false); });
                foreach (string channel in names) Assert.IsNotEmpty(channel);
                publish.GetAwaiter().GetResult();
                Assert.IsNotNull(_parent.GetPublishedAudioChannel(name));

                _parent.RemoveAudioChannel(name);
                _parent.RemoveAudioChannel(name);
                Task.Run(_drain).GetAwaiter().GetResult();
                Assert.IsTrue(iterator.MoveNext());
                Assert.AreEqual(name, iterator.Current);
                Assert.AreEqual(1, _parent.availableAudioChannels.Count);
            }
            Assert.AreEqual(1, _parent.namedAudioChannelDataDict.Count);
            Assert.AreEqual(1, Get<ConcurrentDictionary<string, CsoundSharedBuffer>>(_parent, "_publishedAudioChannels").Count);
            Assert.LessOrEqual(Get<Array>(_parent, "_resolvedAudioChannels").Length, 8);
        }

        private CsoundUnityChild Child(bool generator, CsoundUnityChild.AudioChannels layout = CsoundUnityChild.AudioChannels.MONO)
        {
            var obj = new GameObject();
            obj.transform.SetParent(_host.transform);
            var child = obj.AddComponent<CsoundUnityChild>();
#if UNITY_6000_0_OR_NEWER
            if (generator)
            {
                var id = CsoundChildRegistry.Register(new CsoundChildEntry { Parent = _parent, Child = child });
                _ids.Add(id);
                Set(child, "_audioPath", AudioPath.IAudioGenerator);
                Set(child, "_childInstanceId", id);
            }
#endif
            child.Init(_parent, layout);
            return child;
        }

        private static float[] Render(CsoundUnityChild child)
        {
            int channels = (int)child.AudioChannelsSetting;
            var block = new float[Frames * channels];
#if UNITY_6000_0_OR_NEWER
            var id = Get<int>(child, "_childInstanceId");
            if (id >= 0)
            {
                var generator = new CsoundChildRealtime { InstanceId = id };
                generator.Process(default, default, new ChannelBuffer(block, channels), default);
                return block;
            }
#endif
            for (int i = 0; i < block.Length; i++) block[i] = 1;
            Bind<Action<float[], int>>(child, "OnAudioFilterRead")(block, channels);
            return block;
        }

        private static void AssertSignal(CsoundUnityChild child, float expected)
            => Assert.That(Render(child), Is.All.EqualTo(expected));

        private static void AssertStereo(CsoundUnityChild child, float left, float right)
        {
            var block = Render(child);
            for (int i = 0; i < block.Length; i += 2)
            {
                Assert.AreEqual(left, block[i]);
                Assert.AreEqual(right, block[i + 1]);
            }
            Assert.AreEqual(left, child.namedAudioChannelData[0][0]);
            Assert.AreEqual(right, child.namedAudioChannelData[1][0]);
        }

        private static void Set(object obj, string field, object value)
            => obj.GetType().GetField(field, Flags).SetValue(obj, value);

        private static T Get<T>(object obj, string field)
            => (T)obj.GetType().GetField(field, Flags).GetValue(obj);

        private static T Bind<T>(object obj, string method) where T : Delegate
            => (T)Delegate.CreateDelegate(typeof(T), obj, obj.GetType().GetMethod(method, Flags));
    }
}
