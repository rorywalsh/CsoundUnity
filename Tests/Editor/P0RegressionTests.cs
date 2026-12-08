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
using System.Threading;
using NUnit.Framework;
using UnityEditor;
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#else
using MYFLT = System.Single;
#endif

namespace Csound.Unity.Tests
{
    /// <summary>
    /// Regression tests for P0 build, interop, and concurrency fixes.
    /// </summary>
    public class P0RegressionTests
    {
        [Test]
        public void ApplePluginSelection_ignores_non_apple_targets_and_file_paths()
        {
            var tempFile = Path.GetTempFileName();
            try
            {
                Assert.DoesNotThrow(() =>
                    CsoundUnityApplePluginSelection.RemoveReferencesToLibrariesLeftOut(
                        BuildTarget.StandaloneWindows64, tempFile));
                Assert.DoesNotThrow(() =>
                    CsoundUnityApplePluginSelection.RemoveReferencesToLibrariesLeftOut(
                        BuildTarget.Android, tempFile));
                Assert.DoesNotThrow(() =>
                    CsoundUnityApplePluginSelection.RemoveReferencesToLibrariesLeftOut(
                        BuildTarget.StandaloneLinux64, tempFile));
                Assert.DoesNotThrow(() =>
                    CsoundUnityApplePluginSelection.RemoveReferencesToLibrariesLeftOut(
                        BuildTarget.iOS, Path.Combine(Path.GetTempPath(), "csoundunity-nonexistent-" + Guid.NewGuid().ToString("N"))));
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Test]
        public void GetChannelList_does_not_overwrite_hint_attributes_with_channel_name()
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps = 32
nchnls = 1
0dbfs = 1
chn_k ""cutoff"", 3
instr 1
endin
</CsInstruments>
<CsScore>
i 1 0 3600
</CsScore>
</CsoundSynthesizer>";

            var bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
            try
            {
                Assert.IsTrue(bridge.CompiledOk);
                var list = bridge.GetChannelList();
                Assert.IsTrue(list.TryGetValue("cutoff", out var info), "Expected declared channel 'cutoff'");
                Assert.AreNotEqual("cutoff", info.Hints.attributes,
                    "Hints.attributes must come from hintProxy.attributes, not proxy.name");
            }
            finally
            {
                bridge.Destroy();
            }
        }

        [Test]
        public void TableCopyOut_direct_pin_copies_all_table_samples()
        {
            const string csd = @"<CsoundSynthesizer>
<CsOptions>
-n -d
</CsOptions>
<CsInstruments>
ksmps = 32
nchnls = 1
0dbfs = 1
gitab ftgen 1, 0, 8, -2, 1, 2, 3, 4, 5, 6, 7, 8
instr 1
endin
</CsInstruments>
<CsScore>
i 1 0 3600
</CsScore>
</CsoundSynthesizer>";

            var bridge = new CsoundUnityBridge(csd, new List<EnvironmentSettings>(), 48000, 1500, 32);
            try
            {
                Assert.IsTrue(bridge.CompiledOk);
                bridge.TableCopyOut(1, out var dest);
                Assert.IsNotNull(dest);
                Assert.AreEqual(8, dest.Length);
                for (int i = 0; i < 8; i++)
                    Assert.AreEqual((MYFLT)(i + 1), dest[i], 1e-6);
            }
            finally
            {
                bridge.Destroy();
            }
        }

#if UNITY_6000_0_OR_NEWER && (!UNITY_WEBGL || UNITY_EDITOR)
        [Test]
        public void BridgeRegistry_handles_concurrent_growth_and_unregister()
        {
            const int count = 40; // crosses multiple copy-on-write growth thresholds (8 -> 16 -> 32 -> 64)
            var ids = new int[count];
            var done = new ManualResetEventSlim(false);
            Exception readerError = null;

            var reader = new Thread(() =>
            {
                try
                {
                    while (!done.IsSet)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            var id = Volatile.Read(ref ids[i]);
                            if (id < 0) continue;
                            CsoundBridgeRegistry.GetBridge(id);
                            CsoundBridgeRegistry.InvokeSpinFillCallback(id, 0);
                            CsoundBridgeRegistry.GetOutputCallback(id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    readerError = ex;
                }
            });

            for (int i = 0; i < count; i++) ids[i] = -1;
            reader.Start();
            try
            {
                int spinHits = 0;
                for (int i = 0; i < count; i++)
                {
                    var id = CsoundBridgeRegistry.Register(null);
                    CsoundBridgeRegistry.RegisterSpinFillCallback(id, _ => Interlocked.Increment(ref spinHits));
                    Volatile.Write(ref ids[i], id);
                }

                CsoundBridgeRegistry.InvokeSpinFillCallback(ids[0], 0);
                Assert.Greater(Volatile.Read(ref spinHits), 0);

                for (int i = 0; i < count; i++)
                {
                    CsoundBridgeRegistry.Unregister(ids[i]);
                    Assert.IsNull(CsoundBridgeRegistry.GetBridge(ids[i]));
                    Assert.IsNull(CsoundBridgeRegistry.GetOutputCallback(ids[i]));
                }
            }
            finally
            {
                done.Set();
                Assert.IsTrue(reader.Join(2000));
            }

            Assert.IsNull(readerError, $"Concurrent reader threw: {readerError}");
        }

        [Test]
        public void ChildRegistry_handles_concurrent_growth_and_unregister()
        {
            const int count = 40;
            var ids = new int[count];
            var done = new ManualResetEventSlim(false);
            Exception readerError = null;

            var reader = new Thread(() =>
            {
                try
                {
                    while (!done.IsSet)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            var id = Volatile.Read(ref ids[i]);
                            if (id < 0) continue;
                            var entry = CsoundChildRegistry.GetEntry(id);
                            if (entry != null) _ = entry.IsReady;
                        }
                    }
                }
                catch (Exception ex)
                {
                    readerError = ex;
                }
            });

            for (int i = 0; i < count; i++) ids[i] = -1;
            reader.Start();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    var entry = new CsoundChildEntry { ChannelNames = new[] { "ch0" } };
                    var id = CsoundChildRegistry.Register(entry);
                    Volatile.Write(ref ids[i], id);
                    Assert.AreSame(entry, CsoundChildRegistry.GetEntry(id));
                    Assert.IsFalse(entry.IsReady, "IsReady must be false when Parent is null");
                }

                for (int i = 0; i < count; i++)
                {
                    CsoundChildRegistry.Unregister(ids[i]);
                    Assert.IsNull(CsoundChildRegistry.GetEntry(ids[i]));
                }
            }
            finally
            {
                done.Set();
                Assert.IsTrue(reader.Join(2000));
            }

            Assert.IsNull(readerError, $"Concurrent reader threw: {readerError}");
        }
#endif
    }
}
