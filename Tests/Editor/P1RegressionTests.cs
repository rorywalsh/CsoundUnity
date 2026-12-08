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

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Csound.Unity.Utilities;
using Csound.Unity.Utilities.MonoBehaviours;
using NUnit.Framework;
using UnityEngine;
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#else
using MYFLT = System.Single;
#endif

namespace Csound.Unity.Tests
{
    /// <summary>
    /// Regression tests for P1 hot-path audio, bridge interop, audio file writer, and utility fixes.
    /// </summary>
    public class P1RegressionTests
    {
        [Test]
        public void BlendOutputPrecomputed_matches_BlendOutput()
        {
            float[] blends = { 0f, 0.25f, 0.5f, 0.75f, 1f };
            int[] channelCounts = { 0, 1, 2, 6, 8 };

            foreach (var blend in blends)
            {
                foreach (var channels in channelCounts)
                {
                    var invNorm = AudioPathShared.BlendInvNorm(blend, channels);
                    var expected = AudioPathShared.BlendOutput(0.4f, -0.7f, blend, channels);
                    var actual = AudioPathShared.BlendOutputPrecomputed(0.4f, -0.7f, blend, invNorm);
                    Assert.AreEqual(expected, actual, 1e-6f,
                        $"Mismatch for blend={blend}, channels={channels}");
                }
            }
        }

        [Test]
        public void Bridge_SetAudioChannel_and_Table_direct_access_preserve_contracts()
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps = 32
nchnls = 1
0dbfs = 1
chn_a ""in_a"", 3
gitab ftgen 1, 0, 8, -2, 10, 20, 30, 40, 50, 60, 70, 80
instr 1
endin
</CsInstruments>
<CsScore>
i 1 0 3600
</CsScore>
</CsSynthesizer>";

            var bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
            try
            {
                Assert.IsTrue(bridge.CompiledOk);

                // Direct GetTable / SetTable pointer access + bounds guards
                Assert.AreEqual((MYFLT)10, bridge.GetTable(1, 0), 1e-6);
                Assert.AreEqual((MYFLT)80, bridge.GetTable(1, 7), 1e-6);
                Assert.AreEqual((MYFLT)0, bridge.GetTable(1, -1), 1e-6);
                Assert.AreEqual((MYFLT)0, bridge.GetTable(1, 8), 1e-6);

                bridge.SetTable(1, 3, (MYFLT)123.5);
                Assert.AreEqual((MYFLT)123.5, bridge.GetTable(1, 3), 1e-6);
                Assert.DoesNotThrow(() => bridge.SetTable(1, -1, 1));
                Assert.DoesNotThrow(() => bridge.SetTable(1, 99, 1));

                // Direct-pin SetAudioChannel: exact, oversized, short (zero-padded), empty (cleared), null (throws)
                Assert.Throws<ArgumentNullException>(() => bridge.SetAudioChannel("in_a", null));

                var exact = new MYFLT[32];
                for (int i = 0; i < 32; i++) exact[i] = (i + 1) * 0.01;
                bridge.SetAudioChannel("in_a", exact);
                var readBack = bridge.GetAudioChannel("in_a");
                for (int i = 0; i < 32; i++) Assert.AreEqual(exact[i], readBack[i], 1e-6);

                var shortBuf = new MYFLT[] { 0.5, -0.5, 0.25 };
                bridge.SetAudioChannel("in_a", shortBuf);
                readBack = bridge.GetAudioChannel("in_a");
                Assert.AreEqual(0.5, readBack[0], 1e-6);
                Assert.AreEqual(-0.5, readBack[1], 1e-6);
                Assert.AreEqual(0.25, readBack[2], 1e-6);
                for (int i = 3; i < 32; i++) Assert.AreEqual(0.0, readBack[i], 1e-6);

                bridge.SetAudioChannel("in_a", Array.Empty<MYFLT>());
                readBack = bridge.GetAudioChannel("in_a");
                for (int i = 0; i < 32; i++) Assert.AreEqual(0.0, readBack[i], 1e-6);

                var oversized = new MYFLT[64];
                for (int i = 0; i < 64; i++) oversized[i] = 0.25;
                bridge.SetAudioChannel("in_a", oversized);
                readBack = bridge.GetAudioChannel("in_a");
                for (int i = 0; i < 32; i++) Assert.AreEqual(0.25, readBack[i], 1e-6);
            }
            finally
            {
                bridge.Destroy();
            }
        }

        [TestCase(8,  1, 5)]   // odd byte count -> verifies pad byte
        [TestCase(16, 2, 10)]
        [TestCase(24, 1, 5)]   // 15 bytes -> odd byte count -> verifies pad byte
        [TestCase(32, 2, 12)]
        public void WriteAudioFileUtils_WriteWav_chunked_and_sampleCount_overload(int bitsPerSample, int channels, int sampleCount)
        {
            var path = Path.Combine(Path.GetTempPath(), $"csoundunity_test_{bitsPerSample}_{Guid.NewGuid():N}.wav");
            try
            {
                // Oversized backing array to test partial sampleCount write without cloning
                var buffer = new float[sampleCount + 17];
                for (int i = 0; i < sampleCount; i++)
                    buffer[i] = Mathf.Sin(i * 0.3f) * 0.8f;
                for (int i = sampleCount; i < buffer.Length; i++)
                    buffer[i] = 1f; // sentinel tail that must NOT be written

                Assert.IsTrue(WriteAudioFileUtils.WriteWav(buffer, sampleCount, path, channels, 48000, bitsPerSample));
                var bytes = File.ReadAllBytes(path);

                var bytesPerSample = bitsPerSample / 8;
                var expectedDataBytes = sampleCount * bytesPerSample;
                var expectedPad = (expectedDataBytes & 1) != 0 ? 1 : 0;

                Assert.AreEqual(44 + expectedDataBytes + expectedPad, bytes.Length);
                Assert.AreEqual("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
                Assert.AreEqual(bytes.Length - 8, BitConverter.ToInt32(bytes, 4));
                Assert.AreEqual("WAVE", Encoding.ASCII.GetString(bytes, 8, 4));
                Assert.AreEqual((short)(bitsPerSample == 32 ? 3 : 1), BitConverter.ToInt16(bytes, 20));
                Assert.AreEqual((short)channels, BitConverter.ToInt16(bytes, 22));
                Assert.AreEqual(48000, BitConverter.ToInt32(bytes, 24));
                Assert.AreEqual("data", Encoding.ASCII.GetString(bytes, 36, 4));
                Assert.AreEqual(expectedDataBytes, BitConverter.ToInt32(bytes, 40));

                if (bitsPerSample == 32)
                {
                    var firstSample = BitConverter.ToSingle(bytes, 44);
                    Assert.AreEqual(buffer[0], firstSample, 1e-6f);
                }
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [TestCase(8,  1, 5)]   // odd byte count -> verifies pad byte
        [TestCase(16, 2, 10)]
        [TestCase(24, 1, 5)]   // 15 bytes -> odd byte count -> verifies pad byte
        [TestCase(32, 2, 12)]
        public void WriteAudioFileUtils_WriteAif_chunked_blockSize_zero_and_odd_pad(int bitsPerSample, int channels, int sampleCount)
        {
            var path = Path.Combine(Path.GetTempPath(), $"csoundunity_test_{bitsPerSample}_{Guid.NewGuid():N}.aiff");
            try
            {
                var buffer = new float[sampleCount + 11];
                for (int i = 0; i < sampleCount; i++)
                    buffer[i] = Mathf.Cos(i * 0.25f) * 0.75f;

                Assert.IsTrue(WriteAudioFileUtils.WriteAif(buffer, sampleCount, path, channels, 48000, bitsPerSample));
                var bytes = File.ReadAllBytes(path);

                var bytesPerSample = bitsPerSample / 8;
                var expectedDataBytes = sampleCount * bytesPerSample;
                var expectedPad = (expectedDataBytes & 1) != 0 ? 1 : 0;

                // Header = 12 (FORM) + 26 (COMM) + 16 (SSND header) = 54 bytes
                Assert.AreEqual(54 + expectedDataBytes + expectedPad, bytes.Length);
                Assert.AreEqual("FORM", Encoding.ASCII.GetString(bytes, 0, 4));
                Assert.AreEqual(bytes.Length - 8, ReadBigEndianInt32(bytes, 4));
                Assert.AreEqual("AIFF", Encoding.ASCII.GetString(bytes, 8, 4));
                Assert.AreEqual("COMM", Encoding.ASCII.GetString(bytes, 12, 4));
                Assert.AreEqual(channels, ReadBigEndianInt16(bytes, 20));
                Assert.AreEqual(sampleCount / channels, ReadBigEndianInt32(bytes, 22));
                Assert.AreEqual(bitsPerSample, ReadBigEndianInt16(bytes, 26));
                Assert.AreEqual("SSND", Encoding.ASCII.GetString(bytes, 38, 4));
                Assert.AreEqual(expectedDataBytes + 8, ReadBigEndianInt32(bytes, 42));
                Assert.AreEqual(0, ReadBigEndianInt32(bytes, 46), "SSND offset must be 0");
                Assert.AreEqual(0, ReadBigEndianInt32(bytes, 50), "SSND blockSize must be 0 per AIFF spec");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void WaveformDrawer_DrawWaveformSpectrum_draws_second_half_of_stereo_clip()
        {
            const int frames = 1024;
            const int channels = 2;
            var clip = AudioClip.Create("StereoTest", frames, channels, 48000, false);
            Texture2D tex = null;
            try
            {
                // First half silent, second half full scale on both channels across the full stereo clip.
                var data = new float[frames * channels];
                for (int f = frames / 2; f < frames; f++)
                {
                    data[f * channels]     = 1f;
                    data[f * channels + 1] = 1f;
                }
                clip.SetData(data, 0);

                tex = WaveformDrawer.DrawWaveformSpectrum(clip, 64, 32, Color.white);
                Assert.IsNotNull(tex);

                // Left quarter (silent) should stay black off the centre line
                var silentPixel = tex.GetPixel(8, 24);
                Assert.Less(silentPixel.r, 0.1f, "Silent first half should be black away from centre line");

                // Right quarter (loud) should be drawn in white off the centre line
                var loudPixel = tex.GetPixel(56, 24);
                Assert.Greater(loudPixel.r, 0.9f, "Loud second half of stereo clip must be drawn");
            }
            finally
            {
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        private static short ReadBigEndianInt16(byte[] b, int offset) =>
            (short)((b[offset] << 8) | b[offset + 1]);

        private static int ReadBigEndianInt32(byte[] b, int offset) =>
            (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
    }
}
