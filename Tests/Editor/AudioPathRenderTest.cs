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
                            filter(samples, 2);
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

                    Assert.That(component.OutputBuffer, Is.EqualTo(samples));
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

        private static T Bind<T>(CsoundUnity component, string method) where T : Delegate
            => (T)Delegate.CreateDelegate(typeof(T), component, typeof(CsoundUnity).GetMethod(method, Fields));
    }
}
#endif
