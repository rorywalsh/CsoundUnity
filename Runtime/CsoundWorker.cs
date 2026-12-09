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

#if !UNITY_WEBGL || UNITY_EDITOR

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using UnityEngine;
using System.Threading;

using static Csound.Unity.CsoundCSharp.Csound;
using System.IO;

#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_VISIONOS
using MYFLT = System.Single;
#endif

namespace Csound.Unity
{
    /// <summary>
    /// A Csound instance on a thread of its own, started with <c>-n -d</c> so it touches no audio
    /// device. Used for work that must not run on the audio thread: rendering a csd to a file, and
    /// scanning a csd for the channels its orchestra allocates.
    /// </summary>
    public class CsoundWorker : CsoundUnityBridge
    {
        #region Fields

        Thread performance;

        private static string _csdEmptyTemplate =
            "<CsoundSynthesizer>\n" +
            "<CsInstruments>\n" +
            "0dbfs = 1\n" +
            "ksmps = 1\n\n" +
            "instr 9999\n" +
            "endin\n" +
            "</CsInstruments>\n" +
            "<CsScore>\n" +
            "f0 z\n" +
            "i9999 0 z\n" +
            "</CsScore>\n" +
            "</CsoundSynthesizer>";

        private static string _saveFileInstrTemplate =
            "instr {0}\n" +
            "\tians  ftaudio {0}, \"{1}\", {2}\n" +
            "\t\tturnoff\n" +
            "endin\n" +
            "schedule({0}, 0, 1)";

        private Dictionary<int, string> _createdInstruments = new Dictionary<int, string>();
        private HashSet<int> _createdTables = new HashSet<int>();
        private volatile bool _running = false;

        /// <summary>True once the instance has been created and its csd compiled.</summary>
        public bool IsInitialized { get; set; }

        /// <summary>True once <see cref="Dispose"/> has run, so it does not run twice.</summary>
        protected bool m_disposed = false;
        private IDictionary<string, GCHandle> m_callbacks = new Dictionary<string, GCHandle>();

        int nOperation = 1;

        #endregion Fields

        #region Constructors

        /// <summary>Creates and starts an offline worker. Call from Unity's main thread.</summary>
        public CsoundWorker() : this(AudioSettings.outputSampleRate) { }

        // The caller captures Unity's rate once. The worker leaves ksmps to its orchestra.
        private CsoundWorker(float sampleRate) : base(sampleRate, 0)
        {
            Debug.Log("CsoundWorker construction");
            IsInitialized = false;

            csound = CreateCsound(sampleRate);
            if (csound == IntPtr.Zero)
            {
                return;
            }

            SetMessageCallback(s_rawMessageCallback);

            var ret = NativeMethods.csoundCompileCSD(csound, _csdEmptyTemplate, mode: 1, async: 0);
            var startResult = NativeMethods.csoundStart(csound);
            var compiledOk = ret == 0;

            if (startResult != 0)
            {
                Debug.LogError($"CsoundWorker: csoundStart failed with {startResult}");
            }

            Debug.Log($"CsoundWorker created and started. CsoundCompile: {compiledOk}\n" +
                $"AudioSettings.outputSampleRate: {sampleRate}\n" +
                $"GetSr: {GetSr()}\n" +
                $"GetKr: {GetKr()}\n" +
                $"Get0dbfs: {Get0dbfs()}\n" +
                $"GetKsmps: {GetKsmps()}");

            performance = new Thread(PerformanceThread);
            _running = true;
            performance.Start();

            IsInitialized = true;
        }

        #endregion Constructors

        #region Lifecycle

        /// <summary>Refuses reset because the worker owns a performance thread outside the audio handshake.</summary>
        /// <remarks>Call <see cref="Destroy"/> and create a new worker for another orchestra.</remarks>
        /// <returns>Always false. The worker is neither reset nor stopped.</returns>
        public override bool Reset()
        {
            Debug.LogWarning("[CsoundWorker] Reset is not supported while the worker owns its performance thread. Call Destroy() and create a new worker.");
            return false;
        }

        /// <summary>
        /// Joins the performance thread, then frees the instance.
        /// <para>
        /// The order is the point: <c>csoundDestroy</c> takes an internal Csound lock that
        /// <c>csoundPerformKsmps</c> holds, so freeing while the thread is still inside it deadlocks.
        /// <see cref="Dispose"/> does not return until the thread has exited.
        /// </para>
        /// </summary>
        /// <returns>Whatever the base teardown returns: true when the instance was freed.</returns>
        public override bool Destroy()
        {
            _running = false;
            Debug.Log("CsoundWorker: joining the performance thread, then destroying");
            Dispose();
            return base.Destroy();
        }

        /// <summary>
        /// Stops the performance loop and waits for the thread to exit, then frees the callback
        /// handles. Does nothing on a second call.
        /// </summary>
        protected virtual void Dispose()
        {
            if (m_disposed) return;

            Debug.Log("Disposing");

            // Join the performance thread BEFORE freeing callback GCHandles so native Csound
            // cannot invoke a freed callback while still inside csoundPerformKsmps.
            if (performance != null)
            {
                Debug.Log("Joining CsoundWorker thread");
                if (!performance.Join(millisecondsTimeout: 3000))
                    Debug.LogWarning("[CsoundWorker] Performance thread did not exit within 3 s — proceeding with destroy anyway.");
                performance = null;
            }

            if (m_callbacks != null)
            {
                foreach (GCHandle gch in m_callbacks.Values) gch.Free();
                m_callbacks.Clear();
                m_callbacks = null;
            }

            m_disposed = true;
            Debug.Log("CsoundWorker Disposed");
        }

        #endregion Lifecycle

        #region Public API

        /// <summary>Creates a worker with an empty csd, ready to compile orchestra code into.</summary>
        /// <returns>The new worker.</returns>
        public static CsoundWorker Create()
        {
            return new CsoundWorker();
        }

        /// <summary>
        /// Scans a CSD string in a temporary, isolated Csound instance (−n −d, no audio I/O).
        /// After compiling the CSD and running one <c>PerformKsmps</c>, all channels allocated
        /// by the orchestra are queried and returned via <paramref name="onComplete"/>.
        /// <para>
        /// The callback is invoked on the background scan thread.  To update Unity or Editor
        /// state, marshal back to the main thread (e.g. via <c>EditorApplication.update</c>).
        /// </para>
        /// </summary>
        /// <param name="csdString">Full CSD content as a string.</param>
        /// <param name="onComplete">
        /// Invoked with a dictionary mapping channel name → <see cref="CsoundUnityBridge.ChannelInfo"/>.
        /// </param>
        /// <param name="environmentSettings">
        /// The instance's environment settings, read for a user-set opcode directory. Without one
        /// the scan loads no plugin opcodes, so a CSD that needs them fails to compile here while
        /// it would run at playback.
        /// </param>
        public static void ScanCsdForChannels(
            string csdString,
            Action<IDictionary<string, CsoundUnityBridge.ChannelInfo>> onComplete,
            List<EnvironmentSettings> environmentSettings = null)
        {
            // One scan at a time, project wide, so Csound compilation on separate scan threads
            // cannot overlap. The editor crash log of 9 Oct 2026 contains three concurrent scans;
            // the gate serializes them without claiming to establish the cause of that crash.
            // A request arriving while one runs replaces the one waiting rather than queueing behind
            // it: several saves in a row only need the last csd to be scanned.
            // Both read here because here is the main thread, and both travel with the request: a
            // scan started from the thread of the one before it cannot ask Unity for them.
            //
            // The opcode folder is the one the real instance will use: with a different one the
            // inspector would not see the channels of a csd that compiles at run time, or would load
            // plugins the instance never loads.
            var opcodeDir  = UserOpcodeDir(environmentSettings) ?? ".";
            var sampleRate = AudioSettings.outputSampleRate;

            lock (ScanGate)
            {
                if (_scanRunning)
                {
                    _pendingCsd        = csdString;
                    _pendingOnComplete = onComplete;
                    _pendingOpcodeDir  = opcodeDir;
                    _pendingSampleRate = sampleRate;
                    Debug.Log($"[CsoundWorker Scan] #{_scanCount} is running; this request waits and goes next.");
                    return;
                }

                _scanRunning = true;
            }

            StartScanThread(csdString, onComplete, opcodeDir, sampleRate);
        }

        /// <summary>The lock and the state behind the one-scan-at-a-time rule above.</summary>
        private static readonly object ScanGate = new object();

        private static bool _scanRunning;
        private static string _pendingCsd;
        private static Action<IDictionary<string, CsoundUnityBridge.ChannelInfo>> _pendingOnComplete;
        private static string _pendingOpcodeDir;
        private static int _pendingSampleRate;

        /// <summary>Numbers the scans in the log, so an overlap is visible rather than guessed at.</summary>
        private static int _scanCount;

        /// <summary>
        /// Runs one scan, then starts whichever request arrived while it was running. Separate from
        /// <see cref="ScanCsdForChannels"/> because that one is the gate and this one is the work.
        /// </summary>
        private static void StartScanThread(
            string csdString,
            Action<IDictionary<string, CsoundUnityBridge.ChannelInfo>> onComplete,
            string opcodeDir,
            int sampleRate)
        {
            var scanId = System.Threading.Interlocked.Increment(ref _scanCount);

            // Logged before the thread starts, not from inside it: the point of these lines is the
            // order they come in, and a thread logs when it is scheduled, which can be after the next
            // request has already been queued.
            Debug.Log($"[CsoundWorker Scan #{scanId}] Starting channel scan …");

            var thread = new Thread(() =>
            {
#if !UNITY_WEBGL || UNITY_EDITOR

                var cs = IntPtr.Zero;
                try
                {
                    cs = CreateCsound(sampleRate, 0, opcodeDir);
                    if (cs == IntPtr.Zero)
                    {
                        onComplete?.Invoke(new SortedDictionary<string, CsoundUnityBridge.ChannelInfo>());
                        return;
                    }

                    // Strip <CsOptions> so Csound doesn't try to open MIDI or audio devices
                    // during the scan. All needed options are already set via csoundSetOption.
                    // Without this, a CSD with -M0 causes a SIGSEGV because Csound attempts
                    // to load the rtmidi module (absent in CsoundUnity builds).
                    var scanCsd = Regex.Replace(
                        csdString,
                        @"<CsOptions>.*?</CsOptions>",
                        "<CsOptions>\n</CsOptions>",
                        RegexOptions.Singleline);

                    var ret = NativeMethods.csoundCompileCSD(cs, scanCsd, mode: 1, async: 0);

                    // Drain compile-time messages regardless of success/failure
                    FlushScanMessageBuffer(cs, scanId);

                    if (ret == 0)
                    {
                        NativeMethods.csoundStart(cs);
                        NativeMethods.csoundPerformKsmps(cs);
                        FlushScanMessageBuffer(cs, scanId);
                    }
                    else
                    {
                        Debug.LogWarning($"[CsoundWorker Scan #{scanId}] CSD compile returned {ret}. Channel list may be incomplete.");
                    }

                    var channels = CsoundUnityBridge.GetChannelList(cs);
                    Debug.Log($"[CsoundWorker Scan #{scanId}] Done. Found {channels.Count} channel(s).");
                    foreach (var kv in channels)
                        Debug.Log($"[CsoundWorker Scan #{scanId}]   {kv.Key}  type={kv.Value.Type}  dir={kv.Value.Direction}");

                    onComplete?.Invoke(channels);
                }
                catch (Exception ex)
                {
                    // Catches managed exceptions (marshalling errors, threading issues, etc.).
                    // Native crashes inside the Csound library cannot be caught here and will
                    // still terminate the process — that would require an out-of-process scan.
                    Debug.LogError($"[CsoundWorker Scan #{scanId}] Exception during channel scan — the CSD may contain code that crashes Csound.\n{ex}");
                    onComplete?.Invoke(new SortedDictionary<string, CsoundUnityBridge.ChannelInfo>());
                }
                finally
                {
                    // Always clean up the temporary Csound instance, even after an exception.
                    if (cs != IntPtr.Zero)
                    {
                        try { NativeMethods.csoundDestroyMessageBuffer(cs); } catch { }
                        try { NativeMethods.csoundDestroy(cs); } catch { }
                    }

                    Debug.Log($"[CsoundWorker Scan #{scanId}] Finished.");
                    RunNextScan();
                }
#endif
            });
            thread.IsBackground = true;
            thread.Name = "CsoundWorkerScan";
            thread.Start();
        }

        /// <summary>
        /// Called as a scan ends, on its own thread: starts the request that arrived while it was
        /// running, or opens the gate. A scan that dies in native code never reaches this, and then
        /// nothing reaches the gate either — but that crash has already taken the editor with it.
        /// </summary>
        private static void RunNextScan()
        {
            string csd, opcodeDir;
            Action<IDictionary<string, CsoundUnityBridge.ChannelInfo>> onComplete;
            int sampleRate;

            lock (ScanGate)
            {
                if (_pendingCsd == null)
                {
                    _scanRunning = false;
                    return;
                }

                csd        = _pendingCsd;
                onComplete = _pendingOnComplete;
                opcodeDir  = _pendingOpcodeDir;
                sampleRate = _pendingSampleRate;

                _pendingCsd        = null;
                _pendingOnComplete = null;
                _pendingOpcodeDir  = null;
            }

            StartScanThread(csd, onComplete, opcodeDir, sampleRate);
        }

        /// <summary>
        /// Creates a table with the supplied samples.
        /// Can be called during performance.
        /// </summary>
        /// <param name="tableNumber">The table number</param>
        /// <param name="samples"></param>
        /// <returns></returns>
        public int CreateTable(int tableNumber, MYFLT[] samples)
        {
            if (samples.Length < 1) return -1;
            if (_createdTables.Contains(tableNumber))
            {
                TableCopyIn(tableNumber, samples);
                return 0;
            }

            var resTable = CreateTableInstrument(tableNumber, samples.Length);
            if (resTable != 0)
                return -1;

            _createdTables.Add(tableNumber);
            TableCopyIn(tableNumber, samples);

            return resTable;
        }

        /// <summary>
        /// Creates an empty table, to be filled with samples later.
        /// Please note that trying to read the samples from an empty table will produce a crash.
        /// Can be called during performance.
        /// </summary>
        /// <param name="tableNumber">The number of the newly created table</param>
        /// <param name="tableLength">The length of the table in samples</param>
        /// <returns>0 If the table could be created</returns>
        public int CreateTableInstrument(int tableNumber, int tableLength)
        {
            var createTableInstrument = string.Format(@"gisampletable{0} ftgen {0}, 0, {1}, -7, 0, 0", tableNumber, -tableLength);
            Debug.Log($"orc to create table {tableNumber}, length: {tableLength}: \n" + createTableInstrument);
            return CompileOrc(createTableInstrument);
        }

        /// <summary>
        /// Writes samples to an audio file, by loading them into a function table and running an
        /// instrument that calls <c>ftaudio</c>. The extension of
        /// <paramref name="destination"/> picks the format.
        /// </summary>
        /// <param name="destination">Full path of the file to write, extension included.</param>
        /// <param name="samples">The samples to write, in Unity's ±1 range.</param>
        /// <param name="bitsPerSample">Bit depth of the written file.</param>
        /// <returns>True when Csound accepted the instrument that writes the file.</returns>
        public bool SaveAudioFile(string destination, float[] samples, int bitsPerSample = 16)
        {
            var fileType = 10;
            var format = fileType + 4; // WAV 16 BIT, see https://csound.com/docs/manual/ftaudio.html

            var extension = Path.GetExtension(destination);
            switch (extension.ToLower())
            {
                case ".aif":
                case ".aiff":
                    fileType = 20;
                    break;
                case ".wav":
                default:
                    fileType = 10;
                    break;
            }

            switch (bitsPerSample)
            {
                case 16:
                    format = fileType + 4;
                    break;
                case 32:
                    format = fileType + 5;
                    break;
                default:
                    format = fileType + 4;
                    break;
            }

            CreateTable(nOperation, Utilities.AudioSamplesUtils.ConvertToMYFLT(samples));
            if (_createdInstruments.ContainsKey(nOperation))
                return ScheduleInstrument(nOperation, 0, 1) == 0;

            var instr = string.Format(_saveFileInstrTemplate, nOperation, destination, format);
            Debug.Log($"SaveAudioFile instr:\n{instr}");
            var res = CompileOrc(instr);

            if (res == 0)
            {
                // avoid duplication of instruments with the same number
                _createdInstruments.Add(nOperation, "SaveFile");
                nOperation++;
            }
            return res == 0;
        }

        /// <summary>Schedules one instrument instance on this worker's instance.</summary>
        /// <param name="instrNumber">The instrument number.</param>
        /// <param name="start">Start time in seconds, from now.</param>
        /// <param name="duration">Duration in seconds. A negative value holds the note on.</param>
        /// <param name="pfields">Extra p-fields, from p4 on.</param>
        /// <returns>0 when Csound accepted the event.</returns>
        public int ScheduleInstrument(int instrNumber, float start, float duration, params string[] pfields)
        {
            var pp = pfields != null && pfields.Length > 0 ? string.Join(", ", pfields) : string.Empty;
            var msg = !string.IsNullOrWhiteSpace(pp) ? $"schedule {instrNumber}, {start}, {duration}, {pp}" :
                $"schedule {instrNumber}, {start}, {duration}";
            Debug.Log($"scheduling instrument, msg: {msg}");
            return CompileOrc(msg);
        }

        #endregion Public API

        #region Private Helpers

        /// <summary>
        /// Drains the message buffer of a raw Csound handle and logs each message to the console.
        /// Used exclusively by <see cref="ScanCsdForChannels"/>.
        /// </summary>
        private static void FlushScanMessageBuffer(IntPtr cs, int scanId)
        {
            while (NativeMethods.csoundGetMessageCnt(cs) > 0)
            {
                var msgPtr = NativeMethods.csoundGetFirstMessage(cs);
                var msg = CsoundUnityBridge.CharPtr2String(msgPtr);
                if (!string.IsNullOrEmpty(msg))
                    Debug.Log($"[CsoundWorker Scan #{scanId}] {msg.TrimEnd()}");
                NativeMethods.csoundPopFirstMessage(cs);
            }
        }

        /// <summary>
        /// The worker's loop: calls <c>csoundPerformKsmps</c> until the score ends, an error comes
        /// back, or the worker is destroyed. This is the body of the dedicated thread.
        /// </summary>
        public void PerformanceThread()
        {
            while (_running)
            {
                try
                {
                    var result = PerformKsmps();
                    if (result != 0) break; // non-zero means end of score or error
                }
                catch (ThreadAbortException)
                {
                    Debug.Log("Thread aborted");
                    break;
                }
            }
        }

        /// <summary>Frees a <see cref="GCHandle"/> that was pinned for a native callback.</summary>
        /// <param name="pgcData">The handle as an <see cref="IntPtr"/>. Null and zero are ignored.</param>
        protected void ReleaseProtectedPointer(IntPtr pgcData)
        {
            if ((pgcData != null) && (pgcData != IntPtr.Zero))
            {
                var gcData = GCHandle.FromIntPtr(pgcData);
                gcData.Free();
            }
        }

        private static readonly MessageStrCallbackProxy s_rawMessageCallback = RawMessageCallback;

        [AOT.MonoPInvokeCallback(typeof(MessageStrCallbackProxy))]
        private static void RawMessageCallback(IntPtr csound, Int32 attr, IntPtr message)
        {
            Debug.Log($"[CSOUNDWORKER] {CharPtr2String(message)} {attr}");
        }

        private void PrintMessages()
        {
            var msg = "[CSOUNDWORKER] ";
            while (GetCsoundMessageCount() > 0)
            {
                msg += GetCsoundMessage();
            }
            Debug.Log(msg);
        }

        internal GCHandle SetMessageCallback(MessageStrCallbackProxy callback)
        {
            var gch = FreezeCallbackInHeap(callback);
            NativeMethods.csoundSetMessageStringCallback(csound, callback);
            return gch;
        }

        internal GCHandle FreezeCallbackInHeap(Delegate callback)
        {
            var name = callback.Method.Name;
            if (!m_callbacks.ContainsKey(name)) m_callbacks.Add(name, GCHandle.Alloc(callback));
            return m_callbacks[name];
        }

        #endregion Private Helpers
    }
}

#endif // !UNITY_WEBGL || UNITY_EDITOR
