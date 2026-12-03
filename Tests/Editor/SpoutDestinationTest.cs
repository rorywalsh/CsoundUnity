using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Csound.Unity.Tests
{
    public class SpoutDestinationTest
    {
        private const int Frames = 128;
        private const string Csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps=32
nchnls=1
0dbfs=1
instr 1
aSig poscil 0.25, 440
out aSig
endin
</CsInstruments>
<CsScore>
i1 0 1
</CsScore>
</CsoundSynthesizer>";

        private sealed class ReplacingInput : INativeAudioInputProvider
        {
            private readonly CsoundUnity _component;
            internal int Calls;

            internal ReplacingInput(CsoundUnity component) => _component = component;

            public void FillSpinBuffer(int ksmpsLen, uint nchnlsInput)
            {
                Calls++;
                var previous = _component.namedAudioChannelDataDict["main_out_0"];
                _component.namedAudioChannelDataDict["main_out_0"] = (double[])previous.Clone();
            }
        }

        [Test]
        public void Input_callback_can_replace_the_main_output_buffer_without_a_ksmps_subscriber()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var obj = new GameObject();
            obj.SetActive(false);
            var component = obj.AddComponent<CsoundUnity>();
            CsoundUnityBridge bridge = null;
            void Set(string name, object value) => typeof(CsoundUnity).GetField(name, flags).SetValue(component, value);
            try
            {
                bridge = new CsoundUnityBridge(Csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
                Assert.That(bridge.CompiledOk, Is.True);
                Set("csound", bridge);
                Set("initialized", true);
                Set("compiledOk", true);
                Set("bufferSize", Frames);
                Set("_activeAndEnabled", true);
                typeof(CsoundUnity).GetMethod("InitSpoutChannels", flags).Invoke(component, null);

                var input = new ReplacingInput(component);
                component.nativeAudioInputProvider = input;
                var render = (Action<float[], int>)Delegate.CreateDelegate(typeof(Action<float[], int>),
                    component, typeof(CsoundUnity).GetMethod("OnAudioFilterRead", flags));
                var reader = component.GetAudioChannelReader("main_out_0");
                var samples = new float[Frames];
                var snapshot = new float[Frames];
                float peak = 0;
                for (int block = 0; block < 3; block++)
                {
                    for (int i = 0; i < Frames; i++) samples[i] = 1;
                    render(samples, 1);
                    Assert.That(reader.Read(snapshot), Is.EqualTo(Frames));
                    Assert.That(snapshot, Is.EqualTo(samples));
                    foreach (var sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                }
                Assert.That(input.Calls, Is.GreaterThan(1));
                Assert.That(peak, Is.GreaterThan(0.1f));
            }
            finally
            {
                component.nativeAudioInputProvider = null;
                Set("csound", null);
                Set("initialized", false);
                bridge?.Destroy();
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }
    }
}
