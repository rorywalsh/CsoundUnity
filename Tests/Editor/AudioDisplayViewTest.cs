using System.Reflection;
using Csound.Unity.Utilities.MonoBehaviours;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Csound.Unity.Tests
{
    public class AudioDisplayViewTest
    {
        private AudioDisplay _display;
        private LineRenderer _line;

        [SetUp]
        public void SetUp()
        {
            var go = new GameObject("AudioDisplay test");
            _display = go.AddComponent<AudioDisplay>();
            _line = go.GetComponent<LineRenderer>();
            InvokeLifecycle("Start");
        }

        // SendMessage dispatches through Unity's Play Mode behaviour checks.
        private void InvokeLifecycle(string name) =>
            typeof(AudioDisplay).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_display, null);

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_display.gameObject);

        private void Draw(AudioDisplayMode mode, bool fit = false)
        {
            using var settings = new SerializedObject(_display);
            settings.FindProperty("_mode").intValue = (int)mode;
            settings.FindProperty("_displaySize").vector2Value = new Vector2(20.3f, 8.08f);
            settings.FindProperty("_amplification").floatValue = 0.064f;
            settings.FindProperty("_fitWaveform").boolValue = fit;
            settings.ApplyModifiedPropertiesWithoutUndo();
            InvokeLifecycle("Update");
        }

        [Test]
        public void FitUsesSpectrumBoundsAndPreservesLegacyGain()
        {
            var samples = new[] { -1f, 0f, 1f };
            _display.SetSamples(samples);
            Draw(AudioDisplayMode.RawSamples);
            Assert.AreEqual(-4.04f * 0.064f, _line.GetPosition(0).y, 0.0001f);
            Draw(AudioDisplayMode.RawSamples, true);
            Assert.AreEqual(0f, _line.GetPosition(0).y, 0.0001f);
            Assert.AreEqual(4.04f, _line.GetPosition(1).y, 0.0001f);
            Assert.AreEqual(8.08f, _line.GetPosition(2).y, 0.0001f);
            Assert.AreSame(samples, _display.CurrentSamples);
            Draw(AudioDisplayMode.RawSamples);
            Assert.AreEqual(4.04f * 0.064f, _line.GetPosition(2).y, 0.0001f);
        }

        [Test]
        public void OverflowIsDrawnOnTheEdgeAndLeavesTheScaleAlone()
        {
            var samples = new[] { -2f, -1.5f, 0f, 1f, 2f };
            _display.SetSamples(samples);
            Draw(AudioDisplayMode.RawSamples, true);
            float[] expected = { 0f, 0f, 4.04f, 8.08f, 8.08f };
            for (int i = 0; i < samples.Length; i++)
                Assert.AreEqual(expected[i], _line.GetPosition(i).y, 0.0001f);
            CollectionAssert.AreEqual(new[] { -2f, -1.5f, 0f, 1f, 2f }, _display.CurrentSamples);

            // A block that overflowed does not change the height of the one after it: the same
            // sample is at the same height whatever came before.
            _display.SetSamples(new[] { -0.5f, 0.5f });
            Draw(AudioDisplayMode.RawSamples, true);
            Assert.AreEqual(6.06f, _line.GetPosition(1).y, 0.0001f);
        }


        [Test]
        public void LissajousClampsBothAxesToTheSameBox()
        {
            var go = new GameObject();
            go.SetActive(false);
            try
            {
                var source = go.AddComponent<CsoundUnity>();
                source.updateOutputBuffer = true;
                var publisher = (CsoundSharedBuffer)typeof(CsoundUnity)
                    .GetField("_outputBufferPublisher", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source);
                publisher.Publish(new[] { -2f, 1.5f, 1.5f, -1.5f, 2f, 0.5f }, 6, 2);
                _display.SetCsound(source);
                using var settings = new SerializedObject(_display);
                settings.FindProperty("_outputView").intValue = (int)AudioDisplay.OutputView.Lissajous;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Draw(AudioDisplayMode.CsoundUnityOutput, true);
                Assert.AreEqual(-10.15f, _line.GetPosition(0).x, 0.0001f);
                Assert.AreEqual(4.04f, _line.GetPosition(0).y, 0.0001f);
                Assert.AreEqual(10.15f, _line.GetPosition(1).x, 0.0001f);
                Assert.AreEqual(-4.04f, _line.GetPosition(1).y, 0.0001f);
                Assert.AreEqual(10.15f, _line.GetPosition(2).x, 0.0001f);
                Assert.AreEqual(2.02f, _line.GetPosition(2).y, 0.0001f);

                var centre = new Vector3(3, -2, 7);
                publisher.Publish(new[] { 0f, 0f, 1f, -1f }, 4, 2);
                settings.Update();
                settings.FindProperty("_offset").vector3Value = centre;
                foreach (bool fitted in new[] { true, false })
                {
                    settings.FindProperty("_fitWaveform").boolValue = fitted;
                    foreach (var size in new[] { new Vector2(4, 8), new Vector2(12, 2) })
                    {
                        settings.FindProperty("_displaySize").vector2Value = size;
                        settings.ApplyModifiedPropertiesWithoutUndo();
                        InvokeLifecycle("Update");
                        Assert.AreEqual(centre, _line.GetPosition(0));
                        Assert.AreEqual(centre + new Vector3(size.x, -size.y, 0) * 0.5f, _line.GetPosition(1));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void FrameDisplayFindsSilentLissajousInLocalAndWorldSpace()
        {
            var centre = new Vector3(1, 2, 3);
            _display.transform.position = new Vector3(10, -5, 2);
            _display.transform.localScale = new Vector3(2, 3, 1);
            _display.transform.rotation = Quaternion.Euler(0, 0, 90);
            using var settings = new SerializedObject(_display);
            settings.FindProperty("_mode").intValue = (int)AudioDisplayMode.CsoundUnityOutput;
            settings.FindProperty("_outputView").intValue = (int)AudioDisplay.OutputView.Lissajous;
            settings.FindProperty("_fitWaveform").boolValue = true;
            settings.FindProperty("_offset").vector3Value = centre;
            settings.FindProperty("_displaySize").vector2Value = new Vector2(4, 6);
            settings.ApplyModifiedPropertiesWithoutUndo();
            var editor = (AudioDisplayEditor)Editor.CreateEditor(_display);
            try
            {
                _line.useWorldSpace = false;
                var local = editor.GetDisplayBounds();
                Assert.Less(Vector3.Distance(_display.transform.TransformPoint(centre), local.center), 0.0001f);
                Assert.Less(Vector3.Distance(new Vector3(18, 8, 0), local.size), 0.0001f);
                _line.useWorldSpace = true;
                var world = editor.GetDisplayBounds();
                Assert.AreEqual(centre, world.center);
                Assert.AreEqual(new Vector3(4, 6, 0), world.size);
            }
            finally { Object.DestroyImmediate(editor); }
        }

        [Test]
        public void OscilloscopeLocksOnToAPeriodLongerThanTheBlock()
        {
            var go = new GameObject();
            go.SetActive(false);
            try
            {
                var source = go.AddComponent<CsoundUnity>();
                source.updateOutputBuffer = true;
                var publisher = (CsoundSharedBuffer)typeof(CsoundUnity)
                    .GetField("_outputBufferPublisher", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source);
                _display.SetCsound(source);
                using (var settings = new SerializedObject(_display))
                {
                    settings.FindProperty("_outputView").intValue = (int)AudioDisplay.OutputView.Oscilloscope;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }

                // One period is eight blocks long, so no single block holds a rising edge.
                const int period = 512, frames = 64;
                int sample = 0;
                for (int block = 0; block < 40; block++)
                {
                    var data = new float[frames * 2];
                    for (int frame = 0; frame < frames; frame++, sample++)
                    {
                        float v = Mathf.Sin(2f * Mathf.PI * sample / period);
                        data[frame * 2] = v;
                        data[frame * 2 + 1] = v;
                    }
                    publisher.Publish(data, data.Length, 2);
                    Draw(AudioDisplayMode.CsoundUnityOutput, true);
                }

                // The span asked for is drawn whatever the block is, because the history the
                // publisher keeps is longer than both, and it starts within one sample of the
                // crossing and climbs from there.
                Assert.AreEqual(512, _line.positionCount);
                Assert.AreEqual(4.04f, _line.GetPosition(0).y, 0.06f);
                Assert.Greater(_line.GetPosition(1).y, _line.GetPosition(0).y);
                Assert.Greater(_line.GetPosition(8).y, _line.GetPosition(1).y);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MonitorUsesNewestFramesAndIncludesUpperFrequencyBin()
        {
            var stereo = new float[768 * 2];
            for (int i = 0; i < 768; i++)
            {
                stereo[2 * i] = i;
                stereo[2 * i + 1] = -i;
            }
            var channels = new[] { new float[512], new float[512] };
            AudioMonitorGUI.FillFftCaches(stereo, channels, 512);
            for (int i = 0; i < 512; i++)
            {
                Assert.AreEqual(256 + i, channels[0][i]);
                Assert.AreEqual(-256 - i, channels[1][i]);
            }
            const float binHz = 48000f / 512;
            Assert.AreEqual(65, AudioMonitorGUI.VisibleBinCount(6000, binHz, 256));
            Assert.AreEqual(64, AudioMonitorGUI.VisibleBinCount(5999, binHz, 256));
            Assert.AreEqual(256, AudioMonitorGUI.VisibleBinCount(24000, binHz, 256));
        }

        private int PeakBin()
        {
            int peak = 0;
            for (int i = 1; i < _line.positionCount; i++)
                if (_line.GetPosition(i).y > _line.GetPosition(peak).y) peak = i;
            Assert.Greater(_line.GetPosition(peak).y, 0f);
            return peak;
        }

        [Test]
        public void SpectrumIsolatesSelectedOutputAndKeepsInterleavedData()
        {
            var go = new GameObject();
            go.SetActive(false);
            try
            {
                var source = go.AddComponent<CsoundUnity>();
                source.updateOutputBuffer = true;
                var publisher = (CsoundSharedBuffer)typeof(CsoundUnity)
                    .GetField("_outputBufferPublisher", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(source);
                var stereo = new float[512];
                for (int i = 0; i < 256; i++)
                {
                    stereo[2 * i] = Mathf.Sin(2f * Mathf.PI * 8 * i / 256);
                    stereo[2 * i + 1] = Mathf.Sin(2f * Mathf.PI * 32 * i / 256);
                }
                publisher.Publish(stereo, stereo.Length, 2);
                _display.SetCsound(source);
                float[] received = null;
                _display.OnDataUpdated += data => received = data;
                using var settings = new SerializedObject(_display);
                settings.FindProperty("_outputView").intValue = (int)AudioDisplay.OutputView.Spectrum;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Draw(AudioDisplayMode.CsoundUnityOutput);
                Assert.AreEqual(128, _line.positionCount);
                Assert.AreEqual(8, PeakBin());
                settings.Update();
                settings.FindProperty("_channelIndex").intValue = 1;
                settings.ApplyModifiedPropertiesWithoutUndo();
                InvokeLifecycle("Update");
                Assert.AreEqual(32, PeakBin());
                settings.FindProperty("_maxFrequency").floatValue = AudioSettings.outputSampleRate / 4f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                InvokeLifecycle("Update");
                Assert.AreEqual(65, _line.positionCount);
                Assert.AreEqual(32, PeakBin());
                CollectionAssert.AreEqual(stereo, received);
                Assert.AreSame(received, _display.CurrentSamples);
                source.updateOutputBuffer = false;
                InvokeLifecycle("Update");
                Assert.Zero(_line.positionCount);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NamedSpectrumUsesNewestContiguousSamplesWithoutOutputCapture()
        {
            var go = new GameObject();
            go.SetActive(false);
            var initialized = typeof(CsoundUnity).GetField("initialized", BindingFlags.Instance | BindingFlags.NonPublic);
            var source = go.AddComponent<CsoundUnity>();
            try
            {
                initialized.SetValue(source, true);
                _display.SetCsound(source);
                _display.SetChannel("bus");
                source.GetAudioChannelReader("bus");
                var samples = new double[300];
                for (int i = 172; i < samples.Length; i++)
                    samples[i] = Mathf.Sin(2f * Mathf.PI * 12 * i / 128);
                source.namedAudioChannelDataDict["bus"] = samples;
                typeof(CsoundUnity).GetMethod("PublishAudioChannels", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(source, new object[] { samples.Length, false });
                using var settings = new SerializedObject(_display);
                settings.FindProperty("_channelSpectrum").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
                Draw(AudioDisplayMode.CsoundUnityAudioChannel);
                Assert.AreEqual(128, _line.positionCount);
                settings.Update();
                settings.FindProperty("_fftSizeLimit").intValue = 128;
                settings.ApplyModifiedPropertiesWithoutUndo();
                InvokeLifecycle("Update");
                Assert.AreEqual(64, _line.positionCount);
                Assert.AreEqual(12, PeakBin());
                Assert.AreEqual(300, _display.CurrentSamples.Length);
                Assert.IsFalse(source.updateOutputBuffer);
                _display.SetChannel("missing");
                InvokeLifecycle("Update");
                Assert.Zero(_line.positionCount);
            }
            finally
            {
                initialized.SetValue(source, false);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MissingSourceClearsLineAndRawModeRestoresExplicitInput()
        {
            var samples = new[] { 0.2f, -0.5f };
            _display.SetSamples(samples);
            Draw(AudioDisplayMode.RawSamples);
            Assert.AreEqual(2, _line.positionCount);
            Draw(AudioDisplayMode.AudioSource);
            Assert.AreEqual(0, _line.positionCount);
            Assert.IsEmpty(_display.CurrentSamples);
            Draw(AudioDisplayMode.RawSamples);
            Assert.AreSame(samples, _display.CurrentSamples);
            Assert.AreEqual(2, _line.positionCount);
        }

        [Test]
        public void RawSpectrumDrawsFirstFrameAndClearsWhenInputIsRemoved()
        {
            _display.SetSamples(new float[512]);
            Draw(AudioDisplayMode.RawSamplesSpectrum);
            Assert.Greater(_line.positionCount, 0);
            Assert.Less(_line.positionCount, 512);
            _display.SetSamples(null);
            Draw(AudioDisplayMode.RawSamplesSpectrum);
            Assert.AreEqual(0, _line.positionCount);
            Assert.IsEmpty(_display.CurrentSamples);
        }
    }
}
