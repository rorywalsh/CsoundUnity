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
using System.Reflection;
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

        [Test]
        public void CsdParse_form_size_does_not_collide_with_fontSize()
        {
            const string csd = @"<Cabbage>
form caption(""Synth"") fontSize(14) size(640, 480)
</Cabbage>";

            var channels = CsoundUnity.ParseCsdString(csd);
            Assert.IsNotNull(channels);
            Assert.AreEqual(1, channels.Count);
            Assert.AreEqual("form", channels[0].type);
            Assert.AreEqual(640, channels[0].width);
            Assert.AreEqual(480, channels[0].height);
        }

        [Test]
        public void CsdParse_malformed_attributes_and_non_numeric_values_do_not_throw()
        {
            const string csd = @"<Cabbage>
form caption(""Broken"") size(400, 300
rslider bounds(0, 0, 50, 50) channel(""badRange"") range(0, notnum, 0.5) value(abc)
rslider bounds(0, 0, 50, 50) channel(""unclosed"") range(0, 1, 0.5
xypad bounds(0, 0, 100, 100) channel(""x"", ""y"") rangeX(0, bad, 0.5) rangeY(0, 1, 0.5
hrange bounds(0, 0, 100, 20) channel(""lo"", ""hi"") range(0, 10, bad:5
encoder bounds(0, 0, 50, 50) channel(""enc"") increment(1 value(2
</Cabbage>";

            List<CsoundChannelController> channels = null;
            Assert.DoesNotThrow(() => channels = CsoundUnity.ParseCsdString(csd));
            Assert.IsNotNull(channels);
            Assert.AreEqual(6, channels.Count);
        }

        [Test]
        public void CsdParse_attribute_inside_quotes_does_not_hijack_real_attribute()
        {
            const string csd = @"<Cabbage>
hslider bounds(10, 20, 80, 30) channel(""cutoff"") text(""Use range(10, 20) here"") range(100, 5000, 1200)
</Cabbage>";

            var channels = CsoundUnity.ParseCsdString(csd);
            Assert.IsNotNull(channels);
            Assert.AreEqual(1, channels.Count);
            Assert.AreEqual(100f, channels[0].min, 1e-5f);
            Assert.AreEqual(5000f, channels[0].max, 1e-5f);
            Assert.AreEqual(1200f, channels[0].value, 1e-5f);
        }

        [Test]
        public void CsdParse_audio_channels_strip_inline_comments_and_handle_crlf()
        {
            const string csd = "<CsInstruments>\r\n" +
                               "instr 1\r\n" +
                               "  aOut oscili 1, 440\r\n" +
                               "  chnset aOut, \"left\" ; main left output\r\n" +
                               "  chnset aOut, \"right\" // main right output\r\n" +
                               "  ; chnset aOut, \"commentedOut\"\r\n" +
                               "  my_chnset aOut, \"notAnOpcode\"\r\n" +
                               "endin\r\n" +
                               "</CsInstruments>\r\n";

            var found = CsoundUnity.ParseCsdStringForAudioChannels(csd);
            CollectionAssert.AreEqual(new[] { "left", "right" }, found);
        }

        [Test]
        public void SavePresetAsJSON_handles_trailing_directory_separator()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"csoundunity_preset_dir_{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            try
            {
                var controllers = new List<CsoundChannelController>
                {
                    new CsoundChannelController { type = "hslider", channel = "gain", min = 0f, max = 1f, value = 0.75f }
                };

                var dirWithSlash = dir + Path.DirectorySeparatorChar;
                CsoundUnity.SavePresetAsJSON(controllers, "test.csd", "myPreset", dirWithSlash, overwriteIfExisting: true);

                var expectedFile = Path.Combine(dir, "myPreset.json");
                Assert.IsTrue(File.Exists(expectedFile), $"Expected JSON preset at {expectedFile}");
                var json = File.ReadAllText(expectedFile);
                StringAssert.Contains("\"channel\": \"gain\"", json);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void BlendPresets_cached_lookup_and_nearest_corner_discrete_blend()
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps = 32
nchnls = 1
0dbfs = 1
instr 1
  kcut chnget ""cutoff""
  kbyp chnget ""bypass""
endin
</CsInstruments>
<CsScore>
i 1 0 3600
</CsScore>
</CsoundSynthesizer>";

            var go = new GameObject("BlendPresetsTest");
            CsoundUnity cu = null;
            CsoundUnityBridge bridge = null;
            CsoundUnityPreset pA = null, pB = null, pC = null, pD = null;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            try
            {
                bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
                Assert.IsTrue(bridge.CompiledOk);

                cu = go.AddComponent<CsoundUnity>();
                cu.channels.Clear();
                cu.channels.Add(new CsoundChannelController { type = "hslider", channel = "cutoff", min = 0f, max = 100f, value = 0f });
                cu.channels.Add(new CsoundChannelController { type = "checkbox", channel = "bypass", min = 0f, max = 1f, value = 0f });

                typeof(CsoundUnity).GetField("csound", flags).SetValue(cu, bridge);
                typeof(CsoundUnity).GetField("initialized", flags).SetValue(cu, true);

                CsoundUnityPreset MakeCorner(string name, float cutoff, float bypass) =>
                    CsoundUnity.CreatePreset(name, "synth.csd", new List<CsoundChannelController>
                    {
                        new CsoundChannelController { type = "hslider", channel = "cutoff", min = 0f, max = 100f, value = cutoff },
                        new CsoundChannelController { type = "checkbox", channel = "bypass", min = 0f, max = 1f, value = bypass }
                    });

                pA = MakeCorner("A", 0f, 0f);
                pB = MakeCorner("B", 100f, 1f);
                pC = MakeCorner("C", 40f, 0f);
                pD = MakeCorner("D", 80f, 1f);

                // Center (0.5, 0.5): average of (0, 100, 40, 80) = 55; tie goes to A (bypass = 0)
                cu.BlendPresets(pA, pB, pC, pD, new Vector2(0.5f, 0.5f), CsoundUnity.DiscreteBlendMode.NearestCorner);
                Assert.AreEqual(55f, cu.GetChannelController("cutoff").value, 1e-4f);
                Assert.AreEqual(0f, cu.GetChannelController("bypass").value, 1e-4f);
                Assert.AreEqual(55.0, bridge.GetChannel("cutoff"), 1e-4);
                Assert.AreEqual(0.0, bridge.GetChannel("bypass"), 1e-4);

                // Near B (0.9, 0.1): nearest corner is B (bypass = 1)
                cu.BlendPresets(pA, pB, pC, pD, new Vector2(0.9f, 0.1f), CsoundUnity.DiscreteBlendMode.NearestCorner);
                // wA=0.09, wB=0.81, wC=0.01, wD=0.09 -> 0*0.09 + 100*0.81 + 40*0.01 + 80*0.09 = 88.6
                Assert.AreEqual(88.6f, cu.GetChannelController("cutoff").value, 1e-4f);
                Assert.AreEqual(1f, cu.GetChannelController("bypass").value, 1e-4f);
                Assert.AreEqual(88.6, bridge.GetChannel("cutoff"), 1e-4);
                Assert.AreEqual(1.0, bridge.GetChannel("bypass"), 1e-4);
            }
            finally
            {
                if (cu != null)
                {
                    typeof(CsoundUnity).GetField("csound", flags).SetValue(cu, null);
                    typeof(CsoundUnity).GetField("initialized", flags).SetValue(cu, false);
                }
                UnityEngine.Object.DestroyImmediate(go);
                if (bridge != null)
                {
                    bridge.Destroy();
                }
                if (pA != null) UnityEngine.Object.DestroyImmediate(pA);
                if (pB != null) UnityEngine.Object.DestroyImmediate(pB);
                if (pC != null) UnityEngine.Object.DestroyImmediate(pC);
                if (pD != null) UnityEngine.Object.DestroyImmediate(pD);
            }
        }

        [Test]
        public void Interop_UTF8_strings_roundtrip_across_channels_orc_and_env()
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
; UTF-8 comment: cafe naive 日本語
ksmps = 32
nchnls = 1
0dbfs = 1
chn_S ""utf8_msg"", 3
instr 1
endin
</CsInstruments>
<CsScore>
i 1 0 3600
</CsScore>
</CsoundSynthesizer>";

            // Set global env before creating the Csound instance: csoundCreate copies the
            // global environment table into the new instance.
            const string envKey = "CSOUNDUNITY_UTF8_TEST";
            const string envVal = "percorso_caffè_日本語";
            Assert.AreEqual(0, Csound.Unity.CsoundCSharp.Csound.NativeMethods.csoundSetGlobalEnv(envKey, envVal));

            CsoundUnityBridge bridge = null;
            try
            {
                bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
                Assert.IsTrue(bridge.CompiledOk);

                Assert.AreEqual(envVal, bridge.GetEnv(envKey));

                const string expected = "café naïve 日本語 🎵";
                bridge.SetStringChannel("utf8_msg", expected);
                Assert.AreEqual(expected, bridge.GetStringChannel("utf8_msg"));

                // CompileOrc with UTF-8 comment and string literal
                int rc = bridge.CompileOrc("; orchestre café\ninstr 2\n  Sval = \"città\"\nendin\n");
                Assert.AreEqual(0, rc);
            }
            finally
            {
                if (bridge != null)
                {
                    bridge.Destroy();
                }
                Csound.Unity.CsoundCSharp.Csound.NativeMethods.csoundSetGlobalEnv(envKey, null);
            }
        }

        [Test]
        public void MidiPacketSplitter_value_type_overload_matches_byte_array_overload()
        {
            // NoteOn (3 bytes) + RunningStatus NoteOn (2 data bytes) + RealTime Clock (1 byte)
            // + ProgramChange (2 bytes) + 5-byte SysEx
            var packet = new byte[]
            {
                0x90, 0x3C, 0x64,
                0x40, 0x50,
                0xF8,
                0xC1, 0x07,
                0xF0, 0x7E, 0x01, 0x02, 0xF7
            };

            byte rsArrays = 0;
            var arrayMsgs = new List<byte[]>();
            Csound.Unity.MIDI.Internal.MidiPacketSplitter.Split(packet, packet.Length, ref rsArrays, arrayMsgs);

            byte rsValues = 0;
            var valueMsgs = new List<Csound.Unity.MIDI.Internal.MidiMessage>();
            Csound.Unity.MIDI.Internal.MidiPacketSplitter.Split(packet, packet.Length, ref rsValues, valueMsgs);

            Assert.AreEqual(rsArrays, rsValues);
            Assert.AreEqual(arrayMsgs.Count, valueMsgs.Count);
            Assert.AreEqual(5, valueMsgs.Count);

            for (int i = 0; i < arrayMsgs.Count; i++)
            {
                var expected = arrayMsgs[i];
                var actual = valueMsgs[i];
                Assert.AreEqual(expected.Length, actual.ByteLength);
                if (expected.Length <= 3)
                {
                    Assert.IsNull(actual.SysEx, $"Short message {i} must not allocate SysEx array");
                    if (expected.Length >= 1)
                    {
                        Assert.AreEqual(expected[0], actual.B0);
                    }
                    if (expected.Length >= 2)
                    {
                        Assert.AreEqual(expected[1], actual.B1);
                    }
                    if (expected.Length >= 3)
                    {
                        Assert.AreEqual(expected[2], actual.B2);
                    }
                }
                else
                {
                    CollectionAssert.AreEqual(expected, actual.SysEx);
                }
            }
        }

        private static short ReadBigEndianInt16(byte[] b, int offset) =>
            (short)((b[offset] << 8) | b[offset + 1]);

        private static int ReadBigEndianInt32(byte[] b, int offset) =>
            (b[offset] << 24) | (b[offset + 1] << 16) | (b[offset + 2] << 8) | b[offset + 3];
    }
}
