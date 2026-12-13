#if UNITY_6000_0_OR_NEWER
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Audio;

namespace Csound.Unity.Tests
{
    public class AudioPathRenderTest
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        [Test]
        public void Output_cache_tracks_format_even_when_sample_count_does_not_change()
        {
            var publisher = new CsoundSharedBuffer();
            var cache = new OutputBlockCache();
            var samples = new float[] { 1, 2, 3, 4 };
            Assert.That(cache.Get(publisher, true).IsValid, Is.False);
            publisher.Publish(samples, 4, 2);
            var stereo = cache.Get(publisher, true);
            Assert.That(stereo.Frames, Is.EqualTo(2));
            publisher.Publish(samples, 4, 4);
            var quad = cache.Get(publisher, true);
            Assert.That(quad.Frames, Is.EqualTo(1));
            Assert.That(quad.Channels, Is.EqualTo(4));
            Assert.That(quad.Samples, Is.SameAs(stereo.Samples));
            publisher.Clear();
            Assert.That(cache.Get(publisher, true).IsValid, Is.False);
        }

        [Test]
        public void OutputChannels_describes_the_last_read_not_the_latest_publication()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            try
            {
                var component = obj.AddComponent<CsoundUnity>();
                component.updateOutputBuffer = true;
                var publisher = (CsoundSharedBuffer)typeof(CsoundUnity)
                    .GetField("_outputBufferPublisher", Fields).GetValue(component);
                publisher.Publish(new float[] { 1, 2 }, 2, 2);
                Assert.That(component.OutputBlock.Channels, Is.EqualTo(2));

                var quad = new float[] { 3, 4, 5, 6 };
                publisher.Publish(quad, 4, 4);
                Assert.That(component.OutputChannels, Is.EqualTo(2));
                var samples = component.OutputBuffer;
                Assert.That(component.OutputChannels, Is.EqualTo(4));
                Assert.That(samples, Is.EqualTo(quad));

                // A callback between getters must not advance the cache or overwrite samples.
                publisher.Publish(new float[] { 7, 8, 9, 10 }, 4, 2);
                Assert.That(component.OutputChannels, Is.EqualTo(4));
                Assert.That(samples, Is.EqualTo(quad));
                Assert.That(component.OutputBlock.Channels, Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void Disabling_source_clears_display_and_route_until_next_publication()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            var source = obj.AddComponent<CsoundUnity>();
            var destination = new GameObject();
            destination.SetActive(false);
            var sink = destination.AddComponent<CsoundUnity>();
            try
            {
                Set(source, "initialized", true);
                var reader = source.GetAudioChannelReader("bus");
                var cache = new OutputBlockCache();
                var publish = Bind<Action<int, bool>>(source, "PublishAudioChannels");
                var mix = Bind<Action<int, AudioInputRoute[]>>(sink, "PrecomputeRouteMix");
                var routes = new[] { new AudioInputRoute { source = source, sourceChannelName = "bus" } };
                var data = new double[] { 0.5, 0.5 };
                source.namedAudioChannelDataDict["bus"] = data;
                publish(data.Length, false);
                mix(0, routes);
                var output = (float[])typeof(CsoundUnity).GetField("_routePreMixBuffer", Fields).GetValue(sink);
                Assert.Greater(output[1], 0f);
                Assert.IsTrue(reader.ReadForDisplay(cache).IsValid);

                Bind<Action>(source, "OnDisable")();
                mix(0, routes);
                Assert.Zero(output[1]);
                Assert.IsFalse(reader.ReadForDisplay(cache).IsValid);

                Bind<Action>(source, "OnEnable")();
                Assert.IsFalse(reader.ReadForDisplay(cache).IsValid);
                data[1] = -0.25;
                publish(data.Length, false);
                mix(0, routes);
                Assert.Less(output[1], 0f);
                Assert.AreEqual(-0.25f, reader.ReadForDisplay(cache).Samples[1]);
            }
            finally
            {
                Set(source, "initialized", false);
                UnityEngine.Object.DestroyImmediate(destination);
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void Display_reader_switches_channels_at_equal_versions_and_clears_removed_channels()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            try
            {
                var component = obj.AddComponent<CsoundUnity>();
                var cache = new OutputBlockCache();
                var main = component.GetAudioChannelReader("main_out_0");
                var named = component.GetAudioChannelReader("bus");
                component.namedAudioChannelDataDict["main_out_0"] = new double[] { 0.5, -0.5 };
                component.namedAudioChannelDataDict["bus"] = new double[] { 10, 20 };
                var publish = Bind<Action<int, bool>>(component, "PublishAudioChannels");
                publish(2, false);

                Assert.That(component.updateOutputBuffer, Is.False);
                Assert.That(main.ReadForDisplay(cache).Samples, Is.EqualTo(new[] { 0.5f, -0.5f }));
                Assert.That(named.ReadForDisplay(cache).Samples, Is.EqualTo(new[] { 10f, 20f }));
                publish(1, false);
                Assert.That(named.ReadForDisplay(cache).Samples, Is.EqualTo(new[] { 10f }));
                component.RemoveAudioChannel("bus");
                Bind<Action>(component, "UpdateAvailableAudioChannels")();
                Assert.That(named.ReadForDisplay(cache).IsValid, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        [Test]
        public void The_first_reader_receives_the_next_completed_channel_block()
        {
            var obj = new GameObject();
            obj.SetActive(false);
            var component = obj.AddComponent<CsoundUnity>();
            try
            {
                var publish = Bind<Action<int, bool>>(component, "PublishAudioChannels");
                var live = new double[] { 0.125, -0.5 };
                component.namedAudioChannelDataDict["main_out_0"] = live;
                publish(live.Length, false);

                var reader = component.GetAudioChannelReader("main_out_0");
                var copy = new float[live.Length];
                Assert.That(reader.Read(copy), Is.Zero);

                live[0] = 0.25;
                publish(live.Length, false);
                Assert.That(reader.Read(copy), Is.EqualTo(live.Length));
                Assert.That(copy, Is.EqualTo(new[] { 0.25f, -0.5f }));
                Assert.That(component.namedAudioChannelDataDict["main_out_0"], Is.SameAs(live));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        [TestCase(AudioPath.OnAudioFilterRead, 256, 32)]
        [TestCase(AudioPath.OnAudioFilterRead, 256, 48)]
        [TestCase(AudioPath.IAudioGenerator, 256, 32)]
        [TestCase(AudioPath.IAudioGenerator, 256, 48)]
        [TestCase(AudioPath.RootOutput, 256, 48)]
        [TestCase(AudioPath.RootOutput, 32, 96)]
        public void Published_channels_and_monitor_match_each_rendered_block(AudioPath path, int frames, int period)
        {
            var package = PackageInfo.FindForAssembly(typeof(CsoundUnity).Assembly);
            var file = Path.Combine(package.resolvedPath, "Samples~/Diagnostics/Channel Mapping/MappingTone2.csd");
            var csd = File.ReadAllText(file).Replace("outs a0, a1", "chnset a1, \"right\"\n  outs a0, a1");
            var obj = new GameObject();
            obj.SetActive(false);
            var component = obj.AddComponent<CsoundUnity>();
            CsoundUnityBridge bridge = null;
            int id = -1;
            try
            {
                bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 48000f / period, period);
                Assert.That(bridge.CompiledOk, Is.True);
                Assert.That(bridge.GetKsmps(), Is.EqualTo(period));
                Set(component, "csound", bridge);
                Set(component, "bufferSize", frames);
                Set(component, "_ksmps", (uint)period);
                Set(component, "_audioPath", path);
                Set(component, "initialized", true);
                Set(component, "compiledOk", true);
                Set(component, "_activeAndEnabled", true);
                Bind<Action>(component, "InitSpoutChannels")();
                component.updateOutputBuffer = true;
                component.AddAudioChannel("right");

                var filter = Bind<Action<float[], int>>(component, "OnAudioFilterRead");
                id = CsoundBridgeRegistry.Register(bridge);
                CsoundBridgeRegistry.RegisterOutputCallback(id, Bind<CsoundBridgeRegistry.OutputSegmentCallback>(component, "CaptureOutputSegment"));
                CsoundBridgeRegistry.RegisterSpinFillCallback(id, Bind<Action<int>>(component, "OnSpinFillCallback"));
                var generator = new CsoundRealtime { InstanceId = id };
                var root = new CsoundRootRealtime { InstanceId = id };
                var left = component.GetAudioChannelReader("main_out_0");
                var right = component.GetAudioChannelReader("right");
                var samples = new float[frames * 2];
                var copy = new float[frames];
                int events = 0;
                float peak = 0;
                component.OnCsoundPerformKsmps += () =>
                {
                    events++;
                    if (events == 4 && path == AudioPath.OnAudioFilterRead)
                    {
                        var previous = component.namedAudioChannelDataDict["main_out_0"];
                        component.namedAudioChannelDataDict["main_out_0"] = (double[])previous.Clone();
                    }
                };

                for (int block = 0; block < 12; block++)
                {
                    for (int i = 0; i < samples.Length; i++) samples[i] = 1f;
                    var buffer = new ChannelBuffer(samples, 2);
                    switch (path)
                    {
                        case AudioPath.OnAudioFilterRead:
                            filter(samples, 2);
                            break;
                        case AudioPath.IAudioGenerator:
                            generator.Process(default, default, buffer, default);
                            break;
                        case AudioPath.RootOutput:
                            root.EndProcessing(default, default, buffer);
                            break;
                    }

                    Assert.That(events, Is.EqualTo(((block + 1) * frames - 1) / period));
                    Assert.That(left.Read(copy), Is.EqualTo(frames));
                    for (int f = 0; f < frames; f++)
                        Assert.That(copy[f], Is.EqualTo(samples[2 * f]), $"left block {block}, frame {f}");

                    // Dynamic named channels become available at the first k-boundary.
                    if (events > 0)
                    {
                        Assert.That(right.Read(copy), Is.EqualTo(frames));
                        for (int f = 0; f < frames; f++)
                            Assert.That(copy[f], Is.EqualTo(samples[2 * f + 1]), $"named block {block}, frame {f}");
                    }

                    var output = component.OutputBlock;
                    Assert.That(output.IsValid, Is.True);
                    Assert.That(output.Channels, Is.EqualTo(2));
                    Assert.That(output.Frames, Is.EqualTo(frames));
                    Assert.That(output.Samples, Is.EqualTo(samples));
                    Assert.That(component.OutputBuffer, Is.SameAs(output.Samples));
                    if (path == AudioPath.IAudioGenerator)
                    {
                        filter(new float[frames], 1);
                        Assert.That(component.OutputBlock.Samples, Is.EqualTo(samples));
                    }
                    foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                Assert.That(peak, Is.GreaterThan(0.1f));
            }
            finally
            {
                if (id >= 0) CsoundBridgeRegistry.Unregister(id);
                Set(component, "csound", null);
                Set(component, "initialized", false);
                bridge?.Destroy();
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Set(CsoundUnity component, string field, object value)
            => typeof(CsoundUnity).GetField(field, Fields).SetValue(component, value);

        [Test]
        public void History_runs_on_across_the_blocks_a_reader_never_saw()
        {
            var publisher = new CsoundSharedBuffer();
            publisher.RequestHistory(1024);

            // A ramp of one per frame, published in blocks and read by nobody in between: what
            // comes back has to be the signal, not the blocks that happened to be looked at.
            var sample = 0f;
            for (var block = 0; block < 8; block++)
            {
                var data = new float[64];
                for (var frame = 0; frame < data.Length; frame++) data[frame] = sample++;
                publisher.Publish(data, data.Length);
            }

            var taken = new float[512];
            Assert.That(publisher.ReadHistory(taken, 512, out var channels), Is.EqualTo(512));
            Assert.That(channels, Is.EqualTo(1));
            Assert.That(taken[511], Is.EqualTo(511f));
            for (var i = 1; i < taken.Length; i++) Assert.That(taken[i] - taken[i - 1], Is.EqualTo(1f));
        }

        [Test]
        public void History_keeps_the_newest_frames_and_nothing_older()
        {
            var publisher = new CsoundSharedBuffer();
            publisher.RequestHistory(128);

            var sample = 0f;
            for (var block = 0; block < 10; block++)
            {
                var data = new float[64];
                for (var frame = 0; frame < data.Length; frame++) data[frame] = sample++;
                publisher.Publish(data, data.Length);
            }

            // Ten blocks went through a ring that holds two.
            var taken = new float[128];
            Assert.That(publisher.ReadHistory(taken, 256, out _), Is.EqualTo(128));
            Assert.That(taken[0], Is.EqualTo(512f));
            Assert.That(taken[127], Is.EqualTo(639f));
        }

        [Test]
        public void History_is_kept_only_once_a_consumer_asks_for_it()
        {
            var publisher = new CsoundSharedBuffer();
            var data = new float[64];
            publisher.Publish(data, data.Length);
            Assert.That(publisher.HistoryAvailable, Is.EqualTo(0));
            Assert.That(publisher.ReadHistory(new float[64], 64, out _), Is.EqualTo(0));

            publisher.RequestHistory(256);
            Assert.That(publisher.HistoryAvailable, Is.EqualTo(0));
            publisher.Publish(data, data.Length);
            Assert.That(publisher.HistoryAvailable, Is.EqualTo(64));
        }

        [Test]
        public void History_follows_the_channel_count_of_what_is_published()
        {
            var publisher = new CsoundSharedBuffer();
            publisher.RequestHistory(64);
            publisher.Publish(new float[] { 1, 2, 3, 4 }, 4, 2);
            Assert.That(publisher.ReadHistory(new float[4], 2, out var stereo), Is.EqualTo(2));
            Assert.That(stereo, Is.EqualTo(2));

            // A format change starts the history again rather than mixing two layouts.
            publisher.Publish(new float[] { 1, 2, 3, 4 }, 4, 4);
            Assert.That(publisher.HistoryAvailable, Is.EqualTo(1));
            Assert.That(publisher.ReadHistory(new float[4], 1, out var quad), Is.EqualTo(1));
            Assert.That(quad, Is.EqualTo(4));
        }

        private static T Bind<T>(CsoundUnity component, string method) where T : Delegate
            => (T)Delegate.CreateDelegate(typeof(T), component, typeof(CsoundUnity).GetMethod(method, Fields));
    }
}
#endif
