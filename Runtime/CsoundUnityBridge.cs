/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

This interface would not have been possible without Richard Henninger's .NET interface to the Csound API.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), 
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF 
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR 
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH 
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using UnityEngine;
using System;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using System.Collections.Generic;
#if !UNITY_WEBGL || UNITY_EDITOR
using CsoundLib = Csound.Unity.CsoundCSharp.Csound;
#endif
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_VISIONOS
using MYFLT = System.Single;
#endif

namespace Csound.Unity
{
    /// <summary>
    /// The managed wrapper around one native Csound instance: it creates Csound, compiles the csd,
    /// and exposes the calls CsoundUnity needs — channels, score events, the spin and spout buffers,
    /// function tables and teardown. One bridge belongs to one <see cref="CsoundUnity"/>.
    /// </summary>
    public partial class CsoundUnityBridge
    {
        #region Fields

        /// <summary>
        /// Returns <c>true</c> while this instance holds a successfully compiled orchestra.
        /// </summary>
        public bool CompiledOk => compiledOk;

        /// <summary>
        /// The raw Csound instance handle used for all native P/Invoke calls.
        /// </summary>
        public IntPtr csound;
        bool compiledOk = false;
        Action onCsoundCreated;

        private uint _nchnlsCached = 0;
        private uint _nchnlsInputCached = 0;
        private uint _ksmpsCache = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
        private MYFLT _srCached;
        private MYFLT _krCached;
        private MYFLT _zerodbfsCached;
        private int _versionCached;
#endif

#if !UNITY_WEBGL || UNITY_EDITOR
        // Cached values set after csoundStart — valid for the lifetime of the Csound session.
        // Avoids repeated P/Invoke calls in the per-sample hot path (ProcessBlock).
        private IntPtr _spoutPtr = IntPtr.Zero;
        private IntPtr _spinPtr = IntPtr.Zero;
        private int _myfltSize = 0;
        private float _hostSampleRate;
        private int _hostKsmps;
        private readonly object _resetGate = new object();
        private bool _timerPeriodSet;
        internal volatile int ResetGeneration;
        // Reusable single-element buffer — avoids new MYFLT[1] allocation on every sample read/write.
        // Only ever accessed from the audio thread (ProcessBlock via GetSpoutSample/SetSpinSample/AddSpinSample).
        private readonly MYFLT[] _oneValueBuffer = new MYFLT[1];
        // Pre-allocated zeroed buffer for ClearSpin — avoids new MYFLT[size] allocation every ksmps.
        // Resized only when ksmps*nchnlsInput changes (essentially never at runtime).

        /// <summary>
        /// Mirrors the owning <c>CsoundUnity.mute</c> flag so that the audio paths which read
        /// spout without going through <c>ProcessBlock</c> — IAudioGenerator and RootOutput —
        /// can honour it. <c>ProcessBlock</c> checks <c>mute</c> directly and does not use this.
        /// <para>Written from the audio thread once per ksmps and read on the same thread.</para>
        /// </summary>
        public volatile bool Muted;

        /// <summary>
        /// Mirrors the owning <c>CsoundUnity.pauseProcessing</c> flag, for the same reason as
        /// <see cref="Muted"/>. When set, those paths skip <c>PerformKsmps</c> entirely and
        /// output silence.
        /// <para>
        /// They must nonetheless keep invoking the spin-fill callback that refreshes this flag:
        /// it is the only thing that can clear it again, so skipping it would make the pause
        /// impossible to lift.
        /// </para>
        /// </summary>
        public volatile bool Paused;

        /// <summary>
        /// Gain the audio paths that read spout directly should apply to their output: 0 while
        /// muted or paused, 1 otherwise. Exists so the two of them — IAudioGenerator and
        /// RootOutput — cannot drift apart on what "silent" means.
        /// </summary>
        public float OutputGain => (Muted || Paused) ? 0f : 1f;

        /// <summary>
        /// Length of the startup fade in output frames, 0 when off. Pushed by CsoundUnity from
        /// its <c>fadeInSeconds</c>; lives here for the same reason <see cref="OutputGain"/> does,
        /// so the paths that read spout directly — IAudioGenerator and RootOutput — cannot end up
        /// fading differently from each other or from OnAudioFilterRead.
        /// </summary>
        public volatile int StartupFadeFrames;

        /// <summary>
        /// Sample value at which an audio path silences a sample and reports a runaway. Pushed by
        /// CsoundUnity from its <c>loudWarningThreshold</c>, and <c>PositiveInfinity</c> when that
        /// check is off, which still catches a sample that is not a number. Here for the same reason
        /// <see cref="StartupFadeFrames"/> is: so the paths that read spout directly guard the output
        /// the way OnAudioFilterRead does.
        /// </summary>
        public volatile float LoudThreshold = float.PositiveInfinity;

        /// <summary>
        /// How far the AudioSource is spatialized, 0 to 1, pushed by CsoundUnity every frame. The
        /// IAudioGenerator path needs it because Unity sums a generator's channels for a spatialized
        /// source, so a mono bed written into every channel has to be divided by what that costs.
        /// </summary>
        public volatile float SpatialBlend;

        /// <summary>
        /// The largest sample an audio path had to silence in its last block, 0 when nothing tripped
        /// and infinity when what tripped it was not a number. Written on the audio thread and
        /// cleared by its reader, so the warning is printed on the thread that is allowed to print.
        /// </summary>
        public volatile float LoudPeak;

        /// <summary>
        /// MIDI: thread-safe queue of raw MIDI messages enqueued from any thread,
        /// drained on the audio thread by the MidiReadCallback every ksmps.
        /// </summary>
        private readonly ConcurrentQueue<Csound.Unity.MIDI.Internal.MidiMessage> _midiQueue
            = new ConcurrentQueue<Csound.Unity.MIDI.Internal.MidiMessage>();

        /// <summary>
        /// Queue per Csound instance, keyed by the instance handle, for the IL2CPP-compatible static
        /// callbacks below. Each bridge routes incoming MIDI to its own queue, and audio-thread reads
        /// stay lock-free without allocating.
        /// </summary>
        private static readonly ConcurrentDictionary<IntPtr, ConcurrentQueue<Csound.Unity.MIDI.Internal.MidiMessage>> s_midiQueues
            = new ConcurrentDictionary<IntPtr, ConcurrentQueue<Csound.Unity.MIDI.Internal.MidiMessage>>();

        /// <summary>Kept alive as fields to prevent GC collection of the unmanaged callback delegates.</summary>
        private CsoundLib.NativeMethods.MidiInOpenCallbackProxy  _midiInOpenCallback;
        private CsoundLib.NativeMethods.MidiReadCallbackProxy    _midiReadCallback;
        private CsoundLib.NativeMethods.MidiInCloseCallbackProxy _midiInCloseCallback;
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint uPeriod);
#endif

        #endregion Fields

#if !UNITY_WEBGL || UNITY_EDITOR
        #region Initialization

        /// <summary>
        /// Whether a setting is meant for the platform this is running on.
        /// </summary>
        private static bool AppliesToCurrentPlatform(EnvironmentSettings env)
        {
            switch (Application.platform)
            {
                case RuntimePlatform.OSXEditor:
                case RuntimePlatform.OSXPlayer:
                    return env.platform.Equals(SupportedPlatform.MacOS);
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return env.platform.Equals(SupportedPlatform.Windows);
                case RuntimePlatform.Android:
                    return env.platform.Equals(SupportedPlatform.Android);
                case RuntimePlatform.IPhonePlayer:
                    return env.platform.Equals(SupportedPlatform.iOS);
#if UNITY_VISIONOS
                // Inside the guard: the enum member exists only in an editor that knows visionOS,
                // and that is the editor where the define is set.
                case RuntimePlatform.VisionOS:
                    return env.platform.Equals(SupportedPlatform.visionOS);
#endif
                default:
                    return false;
            }
        }

        /// <summary>
        /// The plugin opcode folder the user asked for in the environment settings, or <c>null</c>
        /// when there is none for this platform. Csound takes the folder from the argument of
        /// csoundCreate, which wins over OPCODE7DIR64, so a setting that is only exported as an
        /// environment variable would be ignored.
        /// </summary>
        /// <param name="environmentSettings">The instance's environment settings.</param>
        /// <returns>The folder, or <c>null</c> when none is set for this platform.</returns>
        protected static string UserOpcodeDir(List<EnvironmentSettings> environmentSettings)
        {
            if (environmentSettings == null) return null;

            foreach (var env in environmentSettings)
            {
                if (env == null) continue;
                if (env.type != CsoundUnity.EnvType.OPCODE7DIR64 && env.type != CsoundUnity.EnvType.OPCODE7DIR) continue;
                if (!AppliesToCurrentPlatform(env)) continue;

                var path = env.GetPath();
                if (!string.IsNullOrWhiteSpace(path)) return path;
            }

            return null;
        }

        private void SetEnvironmentSettings(List<EnvironmentSettings> environmentSettings)
        {
            if (environmentSettings == null || environmentSettings.Count == 0) return;
            foreach (var env in environmentSettings)
            {
                if (env == null) continue;
                var path = env.GetPath();
                if (string.IsNullOrWhiteSpace(path)) continue;

                switch (Application.platform)
                {
                    case RuntimePlatform.OSXEditor:
                    case RuntimePlatform.OSXPlayer:
                        if (env.platform.Equals(SupportedPlatform.MacOS))
                        {
                            Debug.Log($"Setting {env.GetTypeString()} for MacOS to: {path}");
                            CsoundLib.NativeMethods.csoundSetGlobalEnv(env.GetTypeString(), path);
                        }
                        break;
                    case RuntimePlatform.WindowsPlayer:
                    case RuntimePlatform.WindowsEditor:
                        if (env.platform.Equals(SupportedPlatform.Windows))
                        {
                            Debug.Log($"Setting {env.GetTypeString()} for Windows to: {path}");
                            CsoundLib.NativeMethods.csoundSetGlobalEnv(env.GetTypeString(), path);
                        }
                        break;
                    case RuntimePlatform.Android:
                        if (env.platform.Equals(SupportedPlatform.Android))
                        {
                            Debug.Log($"Setting {env.GetTypeString()} for Android to: {path}");
                            CsoundLib.NativeMethods.csoundSetGlobalEnv(env.GetTypeString(), path);
                            if (env.baseFolder.Equals(EnvironmentPathOrigin.Plugins))
                            {
                                if (onCsoundCreated == null || onCsoundCreated.GetInvocationList().Length == 0)
                                {
                                    onCsoundCreated += () =>
                                    {
#if !UNITY_IOS || UNITY_VISIONOS // this is needed to avoid references to this method on iOS, where it's not supported
                                        Debug.Log("Csound Force Loading Plugins!");
                                        var loaded = CsoundLib.NativeMethods.csoundLoadPlugins(csound, path);
                                        Debug.Log($"PLUGINS LOADED? {loaded}");
#endif
                                    };
                                }
                            }
                        }
                        break;
                    case RuntimePlatform.IPhonePlayer:
                        if (env.platform.Equals(SupportedPlatform.iOS))
                        {
                            Debug.Log($"Setting {env.GetTypeString()} for iOS to: {path}");
                            CsoundLib.NativeMethods.csoundSetGlobalEnv(env.GetTypeString(), path);
                        }
                        break;
#if UNITY_VISIONOS
                    case RuntimePlatform.VisionOS:
                        if (env.platform.Equals(SupportedPlatform.visionOS))
                        {
                            Debug.Log($"Setting {env.GetTypeString()} for visionOS to: {path}");
                            CsoundLib.NativeMethods.csoundSetGlobalEnv(env.GetTypeString(), path);
                        }
                        break;
#endif
                    default:
                        break;
                }
            }
        }

        /// <summary>
        /// Creates a Csound instance with the setup every path in the package needs: a message
        /// buffer, Csound's own audio I/O disabled, and the host's rates. The caller compiles the
        /// csd and calls csoundStart.
        /// </summary>
        /// <param name="sampleRate">Sample rate in Hz, which overrides the csd's <c>sr</c>.</param>
        /// <param name="ksmps">Samples per control period. 0 leaves the csd's own value.</param>
        /// <param name="opcodeDir">Directory to load plugin opcodes from, or null for the default.</param>
        /// <returns>The Csound handle, or <see cref="IntPtr.Zero"/> when creation failed.</returns>
        protected static IntPtr CreateCsound(float sampleRate, int ksmps = 0, string opcodeDir = null)
        {
            // No signal handler, and no atexit: Csound's global cleanup runs from exit(), after
            // Unity has torn down Mono, and reaches the MIDI close callback, which is a managed
            // delegate. Instances are destroyed explicitly instead, in Destroy().
            CsoundLib.NativeMethods.csoundInitialize(
                CsoundLib.NativeMethods.CSOUNDINIT_NO_SIGNAL_HANDLER |
                CsoundLib.NativeMethods.CSOUNDINIT_NO_ATEXIT);

            // IntPtr.Zero, not null: `handle == null` lifts to a nullable comparison against a
            // non-nullable IntPtr and is ALWAYS false, so a failed create would walk straight into
            // csoundCreateMessageBuffer with a null handle.
            var handle = CsoundLib.NativeMethods.csoundCreate(IntPtr.Zero, opcodeDir);
            if (handle == IntPtr.Zero)
            {
                Debug.LogError("Couldn't create Csound!");
                return IntPtr.Zero;
            }

            ConfigureHost(handle, sampleRate, ksmps);

            return handle;
        }

        private static void ConfigureHost(IntPtr handle, float sampleRate, int ksmps)
        {
            CsoundLib.NativeMethods.csoundCreateMessageBuffer(handle, 0);

            // The host moves the audio through spin and spout, so Csound opens no device of its own.
            // The -n below asks for the same thing, but Csound applies the csd's own CsOptions after
            // the options set here, so a csd carrying -odac gets a device anyway. This call is not an
            // option and the csd cannot override it.
            try { CsoundLib.NativeMethods.csoundSetHostAudioIO(handle); }
            catch (EntryPointNotFoundException) { }

            CsoundLib.NativeMethods.csoundSetOption(handle, "-n");
            CsoundLib.NativeMethods.csoundSetOption(handle, "-d");
            CsoundLib.NativeMethods.csoundSetOption(handle, $"--sample-rate={sampleRate}");
            if (ksmps > 0)
            {
                CsoundLib.NativeMethods.csoundSetOption(handle, $"--ksmps={ksmps}");
            }
        }

        #endregion Initialization

        #region Constructors

        /// <summary>
        /// Default parameterless constructor. Creates an uninitialised bridge instance.
        /// </summary>
        public CsoundUnityBridge() : this(AudioSettings.outputSampleRate, 0) { }

        /// <summary>Records the host settings for a derived bridge that creates its own instance.</summary>
        /// <param name="sampleRate">The host sample rate in Hz, captured by the caller.</param>
        /// <param name="ksmps">Host block size, or zero to use the orchestra's own ksmps.</param>
        protected CsoundUnityBridge(float sampleRate, int ksmps)
        {
            _hostSampleRate = sampleRate;
            _hostKsmps = ksmps;
        }

        /// <summary>
        /// The CsoundUnityBridge constructor sets up the Csound Global Environment Variables set by the user.
        /// Then it creates an instance of Csound and compiles the full csdFile passed as a string.
        /// Then it starts Csound.
        /// </summary>
        /// <param name="csdFile">The Csound (.csd) file content as a string</param>
        /// <param name="environmentSettings">A list of the Csound Environments settings defined by the user</param>
        /// <param name="audioRate">Sample rate in Hz, which overrides the csd's <c>sr</c>.</param>
        /// <param name="controlRate">Control rate in Hz, which overrides the csd's <c>kr</c>.</param>
        /// <param name="ksmps">Samples per control period. 0 leaves the csd's own value.</param>
        public CsoundUnityBridge(string csdFile, List<EnvironmentSettings> environmentSettings, float audioRate, float controlRate, int ksmps = 0)
        {
            // Ensure we never pass a null pointer to the native csoundCompileCSD —
            // MarshalAs(LPStr) turns C# null into a native NULL which crashes Csound 7.
            // An empty string is safe: Csound returns an error code without crashing,
            // and the bridge is still valid for API calls (GetEnv, GetKsmps, etc.).
            if (csdFile == null) csdFile = string.Empty;

            SetEnvironmentSettings(environmentSettings);

            // Use the ksmps parsed directly from the CSD when available; fall back to
            // deriving it from controlRate only if ksmps was not supplied (legacy path).
            if (ksmps <= 0)
            {
                ksmps = Mathf.RoundToInt(audioRate / (float)controlRate);
            }

            // Csound looks for plugin opcodes where its own installer puts them, and loads whatever
            // it finds: on a machine with a system wide Csound of another version those plugins go
            // into this library and crash it. So the search is pointed at the current folder, which
            // holds none, unless the user named a folder of their own — that one is passed here
            // rather than left to OPCODE7DIR64, because this argument wins over the variable.
            // Mobile has no system wide install to protect against.
            var opcodeDir = UserOpcodeDir(environmentSettings)
                            ?? (Application.isEditor || !Application.isMobilePlatform ? "." : null);
            _hostSampleRate = audioRate;
            _hostKsmps = ksmps;
            csound = CreateCsound(audioRate, ksmps, opcodeDir);
            if (csound == IntPtr.Zero)
            {
                return;
            }

#if UNITY_IOS || UNITY_VISIONOS
            Debug.Log($"Initialising sample rate and control rate using Audio Project Settings value: {AudioSettings.outputSampleRate}Hz, some values maybe incompatible with older hardware.");
#endif

            // Crash in Unity >= 2021.3.28: do not call SetParams here.

            onCsoundCreated?.Invoke();
            onCsoundCreated = null;

            SetupMidiCallbacks();

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            timeBeginPeriod(1);
            _timerPeriodSet = true;
#endif

            int ret = CsoundLib.NativeMethods.csoundCompileCSD(csound, csdFile, mode: 1, async: 0);
            int startResult = CsoundLib.NativeMethods.csoundStart(csound);
            compiledOk = ret == 0;

            // Reported, but kept out of compiledOk: Csound still performs after a failed start,
            // since the host drives csoundPerformKsmps and reads spout itself.
            if (startResult != 0)
            {
                // Drained here rather than left to the logging coroutine: by the time that prints,
                // the reason is far from the error and the error reads as if it said nothing.
                var sb = new System.Text.StringBuilder($"csoundStart failed with {startResult}:");
                var count = GetCsoundMessageCount();
                for (var i = 0; i < count; i++)
                {
                    sb.AppendLine().Append(GetCsoundMessage().TrimEnd());
                }
                Debug.LogError(sb.ToString());
            }

            // Cache values that are constant for this Csound session.
            // nchnls/ksmps/myfltSize are valid right after csoundStart (derived from the compiled CSD).
            // _spoutPtr / _spinPtr are fetched lazily in the hot path because
            // csoundGetSpout/csoundGetSpin may return NULL before the first csoundPerformKsmps.
            _myfltSize = Marshal.SizeOf(typeof(MYFLT));
            _nchnlsCached = CsoundLib.NativeMethods.csoundGetChannels(csound, 0);
            _nchnlsInputCached = CsoundLib.NativeMethods.csoundGetChannels(csound, 1);
            _ksmpsCache = CsoundLib.NativeMethods.csoundGetKsmps(csound);
            // _spoutPtr and _spinPtr are populated lazily on the first non-null return (see GetSpoutSample/SetSpinSample).

            Debug.Log($"Csound created and started.\n" +
                $"AudioSettings.outputSampleRate: {AudioSettings.outputSampleRate}\n" +
                $"GetSr: {GetSr()}\n" +
                $"GetKr: {GetKr()}\n" +
                $"Get0dbfs: {Get0dbfs()}\n" +
                $"GetKsmps: {GetKsmps()}");
        }

        #endregion Constructors

        #region MIDI

        /// <summary>
        /// Registers the host MIDI I/O callbacks with Csound.
        /// Must be called after csoundCreate and before csoundCompileCSD.
        /// This prevents Csound from loading an rtmidi module (which is not included
        /// in the CsoundUnity build) and routes all MIDI through the _midiQueue instead.
        /// The CSD still needs a MIDI device option (e.g. <c><CsOptions> -M0 </CsOptions></c>)
        /// to activate Csound's MIDI subsystem.
        /// </summary>
        private void SetupMidiCallbacks()
        {
            // csoundSetHostMIDIIO was removed in Csound 7 (Windows) but still exists on macOS.
            try { CsoundLib.NativeMethods.csoundSetHostMIDIIO(csound); }
            catch (EntryPointNotFoundException) { }

            // Registered under this instance's handle, so the static callbacks below drain the right
            // queue when more than one instance is alive.
            s_midiQueues[csound] = _midiQueue;

            _midiInOpenCallback  = MidiInOpenCallback;
            _midiReadCallback    = MidiReadCallback;
            _midiInCloseCallback = MidiInCloseCallback;

            CsoundLib.NativeMethods.csoundSetExternalMidiInOpenCallback(csound,  _midiInOpenCallback);
            CsoundLib.NativeMethods.csoundSetExternalMidiReadCallback(csound,    _midiReadCallback);
            CsoundLib.NativeMethods.csoundSetExternalMidiInCloseCallback(csound, _midiInCloseCallback);
        }

        /// <summary>
        /// Static callbacks required by IL2CPP: instance methods and lambdas that
        /// capture instance state cannot be marshalled to native code under IL2CPP.
        /// The [MonoPInvokeCallback] attribute makes these safe for AOT compilation.
        /// </summary>
        [AOT.MonoPInvokeCallback(typeof(CsoundLib.NativeMethods.MidiInOpenCallbackProxy))]
        private static int MidiInOpenCallback(IntPtr cs, ref IntPtr userData, IntPtr devName)
        {
            Debug.Log($"[CsoundUnity] MIDI subsystem ready (CsOptions device specifier: '{CharPtr2String(devName)}'). Actual device routing is handled by CsoundUnityMidiInput.");
            return 0;
        }

        /// <summary>
        /// Hands Csound the queued MIDI bytes that fit in its buffer.
        /// </summary>
        /// <remarks>
        /// A message is written whole or not at all. Csound reads what arrives as a byte stream, so
        /// half a message is a status byte followed by somebody else's data, and the tail cannot be
        /// sent later because the queue entry is already gone. One that does not fit waits for the
        /// next callback instead.
        /// <para>
        /// The peek before the dequeue is sound because this is the only consumer: Csound calls it
        /// from the one performance thread of the instance the queue belongs to.
        /// </para>
        /// </remarks>
        [AOT.MonoPInvokeCallback(typeof(CsoundLib.NativeMethods.MidiReadCallbackProxy))]
        private static int MidiReadCallback(IntPtr csound, IntPtr userData, IntPtr buf, int nBytes)
        {
            var written = 0;
            if (!s_midiQueues.TryGetValue(csound, out var queue) || queue == null)
            {
                return 0;
            }

            while (queue.TryPeek(out var next))
            {
                var msgLen = next.ByteLength;
                if (msgLen <= 0)
                {
                    queue.TryDequeue(out _);
                    continue;
                }

                if (written + msgLen > nBytes)
                {
                    // Bigger than the whole buffer, so no later callback can take it either:
                    // dropping it is the only way the queue moves at all.
                    if (written == 0 && msgLen > nBytes)
                    {
                        queue.TryDequeue(out _);
                        continue;
                    }
                    break;
                }

                if (!queue.TryDequeue(out var msg))
                {
                    break;
                }
                if (msg.SysEx != null)
                {
                    var sysex = msg.SysEx;
                    for (int i = 0; i < sysex.Length; i++, written++)
                    {
                        Marshal.WriteByte(buf, written, sysex[i]);
                    }
                }
                else
                {
                    if (msg.Length >= 1)
                    {
                        Marshal.WriteByte(buf, written++, msg.B0);
                    }
                    if (msg.Length >= 2)
                    {
                        Marshal.WriteByte(buf, written++, msg.B1);
                    }
                    if (msg.Length >= 3)
                    {
                        Marshal.WriteByte(buf, written++, msg.B2);
                    }
                }
            }
            return written;
        }

        [AOT.MonoPInvokeCallback(typeof(CsoundLib.NativeMethods.MidiInCloseCallbackProxy))]
        private static int MidiInCloseCallback(IntPtr csound, IntPtr userData)
        {
            return 0;
        }

        /// <summary>
        /// Enqueues a raw MIDI message to be delivered to Csound on the next ksmps cycle.
        /// Can be called from any thread.
        /// </summary>
        /// <param name="data">MIDI bytes (status [, data1 [, data2]] or SysEx).</param>
        public void EnqueueMidiMessage(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return;
            }
            _midiQueue.Enqueue(new Csound.Unity.MIDI.Internal.MidiMessage(data));
        }

        /// <summary>
        /// Enqueues a 1-byte MIDI message without heap allocation. Can be called from any thread.
        /// </summary>
        /// <param name="status">MIDI status byte.</param>
        public void EnqueueMidiMessage(byte status)
        {
            _midiQueue.Enqueue(new Csound.Unity.MIDI.Internal.MidiMessage(status));
        }

        /// <summary>
        /// Enqueues a 2-byte MIDI message without heap allocation. Can be called from any thread.
        /// </summary>
        /// <param name="status">MIDI status byte.</param>
        /// <param name="data1">First MIDI data byte.</param>
        public void EnqueueMidiMessage(byte status, byte data1)
        {
            _midiQueue.Enqueue(new Csound.Unity.MIDI.Internal.MidiMessage(status, data1));
        }

        /// <summary>
        /// Enqueues a 3-byte MIDI message without heap allocation. Can be called from any thread.
        /// </summary>
        /// <param name="status">MIDI status byte.</param>
        /// <param name="data1">First MIDI data byte.</param>
        /// <param name="data2">Second MIDI data byte.</param>
        public void EnqueueMidiMessage(byte status, byte data1, byte data2)
        {
            _midiQueue.Enqueue(new Csound.Unity.MIDI.Internal.MidiMessage(status, data1, data2));
        }

        internal void EnqueueMidiMessage(Csound.Unity.MIDI.Internal.MidiMessage message)
        {
            if (message.ByteLength <= 0)
            {
                return;
            }
            _midiQueue.Enqueue(message);
        }

        #endregion MIDI

#endif

    /// <summary>
    /// Which <c>\@csound/browser</c> variation to create: 0 single threaded, 1 worker with a SharedArrayBuffer,
    /// 2 worker with a MessagePort. Anything higher clamps to the last. Read only in a WebGL player,
    /// and declared outside the guard so that code setting it compiles on every platform.
    ///
    /// <para>They differ in how the host reaches Csound, not only in how audio is carried: in the
    /// worker variations a channel write is a request posted to the worker, in the single threaded
    /// one it is a direct call. Set before the first instance is created.</para>
    /// </summary>
    public static int WebGLVariation = 3;

#if UNITY_WEBGL && !UNITY_EDITOR

    private static HashSet<int> _instances = new HashSet<int>();
    private static int _lastInstanceId = -1;

    private static int UniqueId => ++_lastInstanceId;

    internal static int LastInstanceId => _lastInstanceId;

    // this will be set by CsoundUnity after the initialization
    private int _assignedInstanceId;

    internal static event Action<int> OnCsoundWebGLInitialized; 
    private static event Action<int> OnWebGLBridgeInitialized;

    // WebGL approach
    // TODO we may want to specify the csound variation to load for webgl
    // The sad story: we cannot pass the csound webgl object to C#, we can only use basic types. 
    // the situation: every time a new Csound object is created in javascript, it will be in memory but we don't know where
    // furthermore, the creation is an async operation
    // the goal: we need to store the created instance somehow in CsoundUnityBridge so that the current API doesn't break
    // and we are able to use it on that instance
    // the hurdle: the CsoundUnityBridge initialization callback OnCsoundInitialized(int instanceId) is static
    // the simple solution: use an int that gets increased in C# as our id generator (see CsoundUnityBridge.UniqueId),
    // pass it as a parameter to native webgl csoundInitialize method, see the CsoundUnityBridge(string csdFile, List<string> assetsToLoad) constructor
    // the javascript side will take care of duplicated ids
    // we receive a callback from javascript when a csound instance is created, with an optional int as the instance id 
    // the callback is received by CsoundUnityBridge.OnCsoundInitialized that triggers the static Action<int> CsoundUnityBridge.OnWebGLBridgeInitialized
    // in the same CsoundUnityBridge constructor we subscribe to this static action with a non-static method OnInitialized(int instanceId)
    // when this is triggered we store the received id in _assignedInstanceId of this CsoundUnityBridge instance
    /// <summary>
    /// CsoundUnityBridge constructor for the WebGL platform
    /// </summary>
    /// <param name="csdFile">the string with the csd file content</param>
    /// <param name="assetsToLoad">the lists of the paths of the assets to load on WebGL</param>
    public CsoundUnityBridge(string csdFile, List<string> assetsToLoad, string initialChannels = "")
    {
        CsoundUnityBridge.OnWebGLBridgeInitialized += OnInitialized;
        var assetsPaths = assetsToLoad != null ? string.Join("\n", assetsToLoad) : string.Empty;
        this._assignedInstanceId = UniqueId;
        CsoundWebGL.NativeMethods.csoundInitialize(this._assignedInstanceId, WebGLVariation, csdFile, assetsPaths,
            initialChannels ?? string.Empty,
            Marshal.GetFunctionPointerForDelegate((CsoundWebGL.CsoundInitializeCallback)OnCsoundInitialized)
                .ToInt32());
    }

    [AOT.MonoPInvokeCallback(typeof(CsoundWebGL.CsoundInitializeCallback))]
    private static void OnCsoundInitialized(int instanceId)
    {
        if (!_instances.Add(instanceId))
        {
            Debug.LogError("Csound initialization error! There are two Csound instances with the same id!");
            return;
        }
        OnWebGLBridgeInitialized?.Invoke(instanceId);
        Debug.Log("CsoundUnityBridge.OnCsoundInitialized for instance: " + instanceId);
    }

    private void OnInitialized(int instanceId)
    {
        if (this._assignedInstanceId != instanceId) return;
        Debug.Log($"CsoundUnityBridge.OnInitialized for instance: {instanceId}, ");
        // stop listening to initialization callbacks
        CsoundUnityBridge.OnWebGLBridgeInitialized -= OnInitialized;
        _srCached = CsoundWebGL.NativeMethods.csoundGetSr(instanceId);
        _krCached = CsoundWebGL.NativeMethods.csoundGetKr(instanceId);
        _ksmpsCache = CsoundWebGL.NativeMethods.csoundGetKsmps(instanceId);
        _nchnlsCached = CsoundWebGL.NativeMethods.csoundGetNchnls(instanceId);
        _nchnlsInputCached = CsoundWebGL.NativeMethods.csoundGetNchnlsInput(instanceId);
        _zerodbfsCached = CsoundWebGL.NativeMethods.csoundGet0dbfs(instanceId);
        _versionCached = CsoundWebGL.NativeMethods.csoundGetVersion(instanceId);
        compiledOk = true;
        OnCsoundWebGLInitialized?.Invoke(instanceId);
    }

#endif

        #region Instantiation

#if !UNITY_IOS || UNITY_VISIONOS
        /// <summary>
        /// Loads all Csound plugins found in the specified directory.
        /// Not available on iOS; use the conditional compilation guard before calling.
        /// </summary>
        /// <param name="dir">Path to the directory containing Csound plugin libraries.</param>
        /// <returns>Zero on success, or a non-zero error code on failure.</returns>
        public int LoadPlugins(string dir)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundLoadPlugins(csound, dir);
#else
        return 0;
#endif
        }
#endif

        /// <summary>
        /// Returns the Csound library version as an integer (e.g. 6180 for version 6.18.0).
        /// On WebGL, available after initialization completes.
        /// </summary>
        /// <returns>Csound version number.</returns>
        public int GetVersion()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundGetVersion();
#else
            return _versionCached;
#endif
        }

        #endregion Instantiation

        #region Audio-thread handshake

        /// <summary>
        /// Number of audio-thread callers currently inside this bridge. Entered through
        /// <see cref="TryEnterAudio"/>, left through <see cref="ExitAudio"/>.
        /// </summary>
        private int _inAudio;

        /// <summary>
        /// Set by the destroy before it frees anything. Once true no new audio-thread caller is let
        /// in, which is what makes waiting for <see cref="_inAudio"/> to reach zero terminate.
        /// </summary>
        private volatile bool _closing;
        private volatile bool _suspended;
        private volatile bool _awaitingStart;

        /// <summary>
        /// Claims this bridge for the duration of one audio callback. Returns <c>false</c> when the
        /// instance is being destroyed, reset or awaiting start, and the caller must produce silence without
        /// touching the bridge at all.
        /// <para>
        /// Every audio-thread entry point pairs this with <see cref="ExitAudio"/> in a
        /// <c>finally</c>: <c>CsoundUnity.OnAudioFilterRead</c>, <c>CsoundRealtime.Process</c>
        /// and <c>CsoundRootRealtime.EndProcessing</c>. It is claimed once per DSP block, not per
        /// sample, so the cost is volatile flag reads and two interlocked operations per block.
        /// </para>
        /// <para>
        /// The flag is checked twice on purpose. The first check is the cheap common case. The second
        /// closes the window where the destroy set <c>_closing</c> between that check and the
        /// increment: without it the destroy could see a count of zero, start freeing, and only then
        /// have this caller appear.
        /// </para>
        /// </summary>
        internal bool TryEnterAudio()
        {
            if (_closing || _suspended || _awaitingStart || _initializingChannelData) return false;
            System.Threading.Interlocked.Increment(ref _inAudio);
            if (_closing || _suspended || _awaitingStart || _initializingChannelData)
            {
                System.Threading.Interlocked.Decrement(ref _inAudio);
                return false;
            }
            _claimingThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
            return true;
        }

        /// <summary>
        /// Managed id of the thread currently holding the claim, or 0. Only ever one audio thread
        /// claims a given bridge, so one slot is enough, and it exists for one reason: to tell a
        /// destroy that it was asked for from inside the very callback it would have to wait for.
        /// <para>
        /// One slot, not a set: were two threads ever inside at once, the second id would overwrite the
        /// first and the refusal would quietly stop working for that thread. NativeAudioOutput is
        /// specified to drive <c>PerformKsmps</c> from a thread of its own, so it needs a set here.
        /// </para>
        /// </summary>
        private volatile int _claimingThreadId;

        /// <summary>
        /// True when the calling thread is the one currently inside this bridge — i.e. a destroy
        /// reached from within an audio callback on this same instance.
        /// </summary>
        private bool IsClaimedByCurrentThread
            => _claimingThreadId != 0 &&
               _claimingThreadId == System.Threading.Thread.CurrentThread.ManagedThreadId;

        /// <summary>
        /// Releases the claim taken by <see cref="TryEnterAudio"/>. Clears the claim id only if it is
        /// this thread's, so a second caller cannot erase the id of a thread that is still inside.
        /// </summary>
        internal void ExitAudio()
        {
            if (_claimingThreadId == System.Threading.Thread.CurrentThread.ManagedThreadId)
                _claimingThreadId = 0;
            System.Threading.Interlocked.Decrement(ref _inAudio);
        }

        /// <summary>
        /// Closes the bridge to new audio-thread callers and waits for the ones already inside to
        /// leave, so that nothing is freed underneath them.
        /// <para>
        /// This is the whole reason the handshake exists. The audio thread was measured to be alive
        /// throughout Unity's shutdown sequence — a DSP block arrives inside the shutdown window in
        /// every run, and in a different sub-window each time, so there is no point at which freeing
        /// is inherently safe.
        /// </para>
        /// <para>
        /// Timed with <c>System.Diagnostics.Stopwatch</c>, not <c>Time.realtimeSinceStartup</c>:
        /// during the destruction phase Unity's clocks are already rewound (measured — frameCount
        /// reads 0 and realtimeSinceStartup goes backwards), so they cannot time anything.
        /// </para>
        /// <para>
        /// Destroy frees on crossing the cap and logs that it did; reset refuses and keeps the instance.
        /// The realistic way to get a
        /// stuck count is an audio thread stopped between <see cref="TryEnterAudio"/> and
        /// <see cref="ExitAudio"/>: the count never returns to zero although nobody is inside, and
        /// refusing to free there would leak the instance every time it happened. A callback genuinely
        /// wedged inside Csound for 200 ms is a separate bug, and an audible one.
        /// </para>
        /// </summary>
        /// <param name="timeoutMs">Upper bound on the wait. One DSP block is ~6 ms.</param>
        /// <param name="suspend">Use the temporary reset gate rather than the permanent destruction gate.</param>
        /// <returns><c>true</c> if the bridge emptied, <c>false</c> if the cap was reached.</returns>
        private bool CloseToAudioThread(int timeoutMs = 200, bool suspend = false)
        {
            if (suspend) _suspended = true;
            else _closing = true;
            System.Threading.Thread.MemoryBarrier();

            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (System.Threading.Volatile.Read(ref _inAudio) > 0 && sw.ElapsedMilliseconds < timeoutMs)
            {
                // Yield rather than spin bare. This is the main thread, so giving up the timeslice
                // costs nothing here — while a bare spin burns a core for the whole wait, and on a
                // two-core device (armeabi-v7a is in the test matrix) it can delay the very audio
                // callback it is waiting for, turning a ~6 ms wait into the full timeout.
                System.Threading.Thread.Yield();
            }

            return System.Threading.Volatile.Read(ref _inAudio) == 0;
        }

        #endregion Audio-thread handshake

        #region Lifecycle

        /// <summary>
        /// Frees the native Csound instance and its message buffer. Idempotent.
        /// <para>
        /// Safe to call from any thread but the audio one, at any time: before anything is freed,
        /// <see cref="CloseToAudioThread"/> shuts the bridge to new audio-thread callers and waits for
        /// the ones already inside. That wait is capped — see its doc for what crossing the cap means.
        /// A call from the audio thread itself is refused below, with an error. A subclass that drives Csound from a thread of its own has to join it
        /// before calling this — see <c>CsoundWorker</c>.
        /// </para>
        /// <para>
        /// The handle and the cached pointers are cleared before anything is freed, so that a caller
        /// that got in anyway hits the <c>== IntPtr.Zero</c> checks in the hot path rather than reading
        /// released memory. Keep both: the handshake stops new callers, the nulls cover the one already
        /// inside.
        /// </para>
        /// </summary>
        /// <returns>
        /// <c>true</c> when the instance is gone — freed here, or already freed by an earlier call.
        /// <c>false</c> when called from an audio callback or an array-channel operation did not finish
        /// within the teardown wait. Keep the bridge reference and retry from the main thread: the
        /// native instance is retained rather than freed beneath an active caller.
        /// </returns>
        public virtual bool Destroy()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero) return true;   // already destroyed — freeing twice is a crash

            // Refuse a destroy asked for from inside an audio callback on this same instance. The
            // wait below could never succeed — the only occupant is the thread doing the waiting — so
            // it would burn the full timeout inside the audio callback and then free the instance
            // while that callback is still unwinding through it. OnCsoundPerformKsmps is a public
            // event that fires on the audio thread, so a handler calling Stop/Restart reaches here.
            if (IsClaimedByCurrentThread)
            {
                Debug.LogError("[CsoundUnity] Csound destroy was requested from inside an audio " +
                               "callback on this same instance, and has been refused: freeing now " +
                               "would pull the instance out from under the callback that asked. " +
                               "OnCsoundPerformKsmps fires on the audio thread — marshal Stop, " +
                               "Restart and Destroy to the main thread.");
                return false;
            }

            // Shut the door and wait for whoever is inside to leave.
            if (!CloseToAudioThread())
                Debug.LogWarning("[CsoundUnity] Csound destroy: an audio callback did not leave the " +
                                 "bridge within 200 ms — freeing anyway.");

            if (!System.Threading.Monitor.TryEnter(_channelDataGate, 200))
            {
                // The instance is retained, so reopen the audio door instead of leaving it
                // permanently muted with _closing == true.
                _closing = false;
                Debug.LogWarning("[CsoundUnity] Csound destroy deferred: a channel data operation is still active.");
                return false;
            }
            try
            {
                handle = csound;
                if (handle == IntPtr.Zero) return true;
                // For the caller that got in against expectation: it reads a null pointer and produces
                // silence rather than freed memory. MemoryBarrier keeps the compiler and the CPU from
                // moving these stores after the calls below.
                // Before the handle is cleared, because the handle is the key: left in, the entry would
                // keep this instance's queue alive for a Csound that no longer exists, and a later
                // instance handed the same address by the allocator would inherit it.
                s_midiQueues.TryRemove(handle, out _);

                csound    = IntPtr.Zero;
                _spoutPtr = IntPtr.Zero;
                _spinPtr  = IntPtr.Zero;

                // The cached scalars go too, and they are the highest-leverage line here. Both
                // CsoundRealtime.Process and CsoundRootRealtime.EndProcessing already bail on
                // `ksmps <= 0` before touching anything else — but GetKsmps returns _ksmpsCache when it
                // is non-zero, so leaving it set meant that bail could never fire and execution walked
                // on into Get0dbfs with a null handle. Clearing it turns the guard those two paths
                // already have into a working one.
                _ksmpsCache        = 0;
                _nchnlsCached      = 0;
                _nchnlsInputCached = 0;
                System.Threading.Thread.MemoryBarrier();

                // Send "e" (end-score) before destroying so Csound stops all indefinitely-running
                // instruments (i x 0 -1 pattern) before csoundDestroy is called.
                // Without this, csoundDestroy can block waiting for score cleanup in Csound 7.
                CsoundLib.NativeMethods.csoundEventString(handle, "e", 0);
                CsoundLib.NativeMethods.csoundDestroyMessageBuffer(handle);
                CsoundLib.NativeMethods.csoundDestroy(handle);
                ClearStringArrayBuffers();
                DiscardQueuedTableCopies();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                if (_timerPeriodSet)
                {
                    timeEndPeriod(1);
                    _timerPeriodSet = false;
                }
#endif
            }
            finally { System.Threading.Monitor.Exit(_channelDataGate); }
#else
            CsoundUnityBridge.OnWebGLBridgeInitialized -= OnInitialized;
            compiledOk = false;
            _ksmpsCache = _nchnlsCached = _nchnlsInputCached = 0;
            _srCached = _krCached = _zerodbfsCached = 0;
            _versionCached = 0;
            if (_assignedInstanceId >= 0)
            {
                CsoundWebGL.NativeMethods.csoundStop(_assignedInstanceId, 0);
                _instances.Remove(_assignedInstanceId);
                _assignedInstanceId = -1;
            }
#endif
            return true;
        }

        /// <summary>
        /// Returns the Csound instance to its pre-compilation state, keeping it alive and reusable:
        /// the orchestra and control channels are gone afterwards. Compile again before performing,
        /// and set the channel values again. Keeps the host sample rate, ksmps, audio IO and message buffer.
        /// </summary>
        /// <remarks>
        /// Audio callbacks are suspended during reset and remain silent while waiting for a new
        /// orchestra. Call <see cref="CompileOrc"/> to compile it, then <see cref="Start"/> to start
        /// performance explicitly. Compilation alone does not resume audio. Expect a gap in audio.
        /// A subclass that drives Csound from a thread of its own has to stop that thread first:
        /// the audio-thread handshake does not see it, the way <c>Destroy</c> joins before freeing.
        /// </remarks>
        /// <returns>True when reset succeeded; false if the instance is unavailable, the call comes
        /// from its audio callback, or the callback could not be suspended within 200 ms.
        /// A refused reset preserves engine state, but waiting for a callback can silence audio
        /// for up to 200 ms. Unavailable on WebGL.</returns>
        public virtual bool Reset()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (IsClaimedByCurrentThread)
            {
                Debug.LogError("[CsoundUnity] Reset refused inside this instance's audio callback. Call it from the control thread.");
                return false;
            }
            lock (_resetGate)
            {
                if (_closing || _suspended || csound == IntPtr.Zero) return false;
                try
                {
                    // A claimed callback may need the channel gate before it can leave.
                    // Drain it before acquiring that gate so both threads can make progress.
                    if (!CloseToAudioThread(suspend: true))
                    {
                        Debug.LogError("[CsoundUnity] Reset refused: the audio callback did not leave within 200 ms.");
                        return false;
                    }
                    lock (_channelDataGate)
                    {
                        if (_closing || csound == IntPtr.Zero) return false;
                        _awaitingStart = true;
                        compiledOk = false;
                        _spoutPtr = _spinPtr = IntPtr.Zero;
                        _ksmpsCache = _nchnlsCached = _nchnlsInputCached = 0;
                        CsoundLib.NativeMethods.csoundReset(csound);
                        ClearStringArrayBuffers();
                        DiscardQueuedTableCopies();
                        var messages = new System.Text.StringBuilder();
                        var messageCount = GetCsoundMessageCount();
                        for (var i = 0; i < messageCount; i++) messages.Append(GetCsoundMessage());
                        if (messages.Length > 0)
                        {
                            Debug.Log("[CsoundUnity] Reset messages:\n" + messages);
                        }
                        CsoundLib.NativeMethods.csoundDestroyMessageBuffer(csound);
                        ConfigureHost(csound, _hostSampleRate, _hostKsmps);
                        Debug.Log("[CsoundUnity] Reset completed. The engine is silent. Use " +
                                  "CompileOrc to compile a new orchestra, then CsoundStart on the component (Start on the bridge) to resume performance.");
                        return true;
                    }
                }
                finally { _suspended = false; }
            }
#else
            return false;
#endif
        }

        /// <summary>
        /// Returns <c>true</c> if the CSD compiled without errors; equivalent to reading <see cref="CompiledOk"/>.
        /// </summary>
        /// <returns><c>true</c> when compilation succeeded.</returns>
        public bool CompiledWithoutError()
        {
            return compiledOk;
        }

        #endregion Lifecycle

        #region Performance

        /// <summary>
        /// Compiles the given Csound orchestra string at runtime, adding new instruments and UDOs to the running instance.
        /// </summary>
        /// <param name="orchStr">A valid Csound orchestra string to compile.</param>
        /// <remarks>After reset, compilation leaves audio suspended until an explicit <see cref="Start"/>.
        /// On a running engine, updates the orchestra without stopping its performance.</remarks>
        /// <returns>Zero on success, or a non-zero error code on failure.</returns>
        public int CompileOrc(string orchStr)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            lock (_channelDataGate)
            {
                if (_closing || _suspended || csound == IntPtr.Zero) return -1;
                var result = CsoundLib.NativeMethods.csoundCompileOrc(csound, orchStr, 0);
                if (result == 0) compiledOk = true;
                return result;
            }
#else
        return CsoundWebGL.NativeMethods.csoundCompileOrc(_assignedInstanceId, orchStr);
#endif
        }

        /// <summary>
        /// Starts a compiled orchestra after reset and enables audio callbacks. Call
        /// <see cref="CompileOrc"/> first. A running instance is left running without starting it twice.
        /// </summary>
        /// <returns>Zero on success or when already running; nonzero when starting fails or the
        /// instance is unavailable, suspended, uncompiled, or this call is from its audio callback.
        /// Unavailable on WebGL.</returns>
        public int Start() => StartWithSetup(null);

        // The owning component refreshes its audio buffers while the reset gate is still closed.
        internal int StartWithSetup(Action prepareAudio)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (IsClaimedByCurrentThread) return -1;
            lock (_channelDataGate)
            {
                if (_closing || _suspended || csound == IntPtr.Zero || !compiledOk) return -1;
                if (!_awaitingStart) return 0;
                var result = CsoundLib.NativeMethods.csoundStart(csound);
                if (result != 0) return result;
                _ksmpsCache = CsoundLib.NativeMethods.csoundGetKsmps(csound);
                _nchnlsCached = CsoundLib.NativeMethods.csoundGetChannels(csound, 0);
                _nchnlsInputCached = CsoundLib.NativeMethods.csoundGetChannels(csound, 1);
                prepareAudio?.Invoke();
                ResetGeneration++;
                _awaitingStart = false;
                return 0;
            }
#else
            return -1;
#endif
        }

        /// <summary>
        /// Returned by <see cref="PerformKsmps"/> when the instance has already been destroyed.
        /// Distinct from 0 (running) and from every positive value (score ended), so that a caller
        /// testing <c>&gt; 0</c> cannot mistake a freed instance for a finished score.
        /// </summary>
        public const int DestroyedSentinel = int.MinValue;

        /// <summary>
        /// Advances Csound by one ksmps block, filling the spout buffer, and caches the spout/spin
        /// pointers on the first successful call.
        /// </summary>
        /// <returns>
        /// Zero while the performance is ongoing, a positive value when the score has ended, or
        /// <see cref="DestroyedSentinel"/> when this bridge has already been freed. Test for score end
        /// with <c>&gt; 0</c>, never <c>!= 0</c> — the latter reads a freed instance as a finished
        /// score, which latches <c>performanceFinished</c> and, with domain reload disabled, carries
        /// into the next Play session.
        /// <para>
        /// <c>&gt; 0</c> loses nothing: csound.h documents <c>csoundPerformKsmps</c> as returning
        /// "false during performance, and true when performance is finished" and defines no negative
        /// error return, so there is no error code for this to swallow. <c>CsoundWorker</c> exits its
        /// loop on any nonzero value, including the destroyed-instance sentinel.
        /// </para>
        /// </returns>
        public int PerformKsmps()
        {
            // Every native call in this method goes through this one read, so a destroy landing
            // mid-method cannot swap the handle out from under them. The pointer refetch below
            // deliberately re-reads the field instead — it needs current liveness, not this snapshot.
            var handle = csound;
            if (handle == IntPtr.Zero) return DestroyedSentinel;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return 0;
            PerformQueuedTableCopy(handle);
            int result = CsoundLib.NativeMethods.csoundPerformKsmps(handle);
            // csoundGetSpout/csoundGetSpin return NULL before the first PerformKsmps.
            // Cache the pointers here (once, on the first call) so GetSpoutSample/SetSpinSample
            // never need to call P/Invoke in the per-sample hot path.
            //
            // Only while the instance is still alive. The destroy nulls both pointers on purpose, so
            // that the `== IntPtr.Zero` checks in the per-sample getters catch an in-flight reader —
            // and these two lines are the one place that could undo that by writing a pointer back
            // in after the free. Re-checking the live handle keeps them from doing so, and from
            // calling csoundGetSpout with a null handle.
            if (csound != IntPtr.Zero)
            {
                if (_spoutPtr == IntPtr.Zero)
                    _spoutPtr = CsoundLib.NativeMethods.csoundGetSpout(handle);
                if (_spinPtr == IntPtr.Zero)
                    _spinPtr = CsoundLib.NativeMethods.csoundGetSpin(handle);
            }
            return result;
#else
        return 0;
#endif
        }

        #endregion Performance

        #region Attributes

        /// <summary>
        /// Returns the 0 dBFS value (full-scale amplitude) for this Csound instance, as set by the <c>0dbfs</c> header statement.
        /// </summary>
        /// <returns>
        /// The 0 dBFS amplitude value, or <c>0</c> if this bridge has already been freed. Callers
        /// divide by this, so guard the divisor: <c>1 / 0</c> is Infinity, not silence.
        /// </returns>
        public MYFLT Get0dbfs()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Both Unity 6 paths call this once per DSP block right after resolving the bridge, so
            // without the guard a destroy that has nulled the handle hands Csound NULL to dereference.
            if (csound == IntPtr.Zero) return 0;
            return CsoundLib.NativeMethods.csoundGet0dBFS(csound);
#else
            return _zerodbfsCached;
#endif
        }

        /// <summary>
        /// Returns the current performance position in samples from the start of the performance.
        /// </summary>
        /// <returns>Number of samples elapsed since the performance began.</returns>
        public long GetCurrentTimeSamples()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero) return 0;
            return CsoundLib.NativeMethods.csoundGetCurrentTimeSamples(handle);
#else
        return 0;
#endif
        }

        #endregion Attributes

        #region Score

        /// <summary>
        /// Sends a score event string to Csound (e.g. <c>"i 1 0 1 0.5 440"</c>) for immediate processing.
        /// </summary>
        /// <param name="scoreEvent">A valid Csound score event string.</param>
        public void SendScoreEvent(string scoreEvent)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero || _closing || string.IsNullOrEmpty(scoreEvent)) return;
            CsoundLib.NativeMethods.csoundEventString(handle, scoreEvent, 0);
#else
        CsoundWebGL.NativeMethods.csoundInputMessage(_assignedInstanceId, scoreEvent);
#endif
        }

        /// <summary>
        /// Rewinds the score to the beginning, allowing the performance to repeat from time zero.
        /// </summary>
        public void RewindScore()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero || _closing) return;
            CsoundLib.NativeMethods.csoundRewindScore(handle);
#endif
        }

        /// <summary>
        /// Sets the score time offset in seconds, causing performance to start from the given point in the score.
        /// </summary>
        /// <param name="value">Score offset in seconds.</param>
        public void CsoundSetScoreOffsetSeconds(MYFLT value)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            CsoundLib.NativeMethods.csoundSetScoreOffsetSeconds(csound, value);
#endif
        }

        #endregion Score

        #region Channels

        /// <summary>
        /// Sets the value of a named Csound control channel.
        /// </summary>
        /// <param name="channel">The name of the control channel.</param>
        /// <param name="value">The value to write to the channel.</param>
        public void SetChannel(string channel, MYFLT value)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            CsoundLib.NativeMethods.csoundSetControlChannel(csound, channel, value);
#else
        CsoundWebGL.NativeMethods.csoundSetChannel(_assignedInstanceId, channel, value);
#endif
        }


        /// <summary>
        /// Sets the value of a named Csound string channel.
        /// </summary>
        /// <param name="channel">The name of the string channel.</param>
        /// <param name="value">The string value to write to the channel.</param>
        public void SetStringChannel(string channel, string value)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            CsoundLib.NativeMethods.csoundSetStringChannel(csound, channel, value);
#else
        CsoundWebGL.NativeMethods.csoundSetStringChannel(_assignedInstanceId, channel, value);
#endif
        }

        /// <summary>
        /// Writes a ksmps-length audio buffer into the named Csound audio channel.
        /// Only the first <c>ksmps</c> samples are used; excess samples are ignored.
        /// A shorter array is padded with silence; an empty array clears the channel.
        /// </summary>
        /// <param name="name">The name of the audio channel.</param>
        /// <param name="audio">Non-null array of audio samples to write.</param>
        /// <exception cref="ArgumentNullException"><paramref name="audio"/> is null.</exception>
        public void SetAudioChannel(string name, MYFLT[] audio)
        {
            if (audio == null) throw new ArgumentNullException(nameof(audio));
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (_closing || handle == IntPtr.Zero) return;
            var bufsiz = (int)GetKsmps();
            if (bufsiz <= 0) return;

            if (audio.Length >= bufsiz)
            {
                unsafe
                {
                    fixed (MYFLT* samples = audio)
                        CsoundLib.NativeMethods.csoundSetAudioChannel(handle, name, (IntPtr)samples);
                }
                return;
            }

            if (bufsiz <= 512)
            {
                unsafe
                {
                    MYFLT* samples = stackalloc MYFLT[bufsiz];
                    for (var i = 0; i < audio.Length; i++) samples[i] = audio[i];
                    for (var i = audio.Length; i < bufsiz; i++) samples[i] = 0;
                    CsoundLib.NativeMethods.csoundSetAudioChannel(handle, name, (IntPtr)samples);
                }
                return;
            }

            var buffer = Marshal.AllocHGlobal(sizeof(MYFLT) * bufsiz);
            try
            {
                Marshal.Copy(audio, 0, buffer, audio.Length);
                unsafe
                {
                    var samples = (MYFLT*)buffer.ToPointer();
                    for (var i = audio.Length; i < bufsiz; i++) samples[i] = 0;
                }
                CsoundLib.NativeMethods.csoundSetAudioChannel(handle, name, buffer);
            }
            finally { Marshal.FreeHGlobal(buffer); }
#endif
        }

        /// <summary>
        /// Reads the named Csound audio channel into a newly allocated array of length <c>ksmps</c>.
        /// Use the zero-allocation overload on hot audio-thread paths to avoid GC pressure.
        /// </summary>
        /// <param name="name">The name of the audio channel.</param>
        /// <returns>A new <see cref="MYFLT"/> array containing the channel's current audio data.</returns>
        public MYFLT[] GetAudioChannel(string name)
        {
            var bufsiz = GetKsmps();
            var dest = new MYFLT[(int)bufsiz];
            GetAudioChannel(name, dest);
            return dest;
        }

        /// <summary>
        /// Zero-allocation overload: reads the named audio channel directly into
        /// <paramref name="dest"/> without any managed or native heap allocation.
        /// Use this on hot audio-thread paths to avoid GC pressure.
        /// </summary>
        /// <param name="name">The name of the audio channel.</param>
        /// <param name="dest">Buffer with room for at least ksmps samples. Null or empty arrays are ignored.</param>
        /// <exception cref="ArgumentException">A non-empty destination is shorter than ksmps.</exception>
        public void GetAudioChannel(string name, MYFLT[] dest)
        {
            if (dest == null || dest.Length == 0) return;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (dest.Length < GetKsmps())
            {
                throw new ArgumentException("The destination must hold at least ksmps samples.", nameof(dest));
            }
            unsafe
            {
                fixed (MYFLT* samples = dest)
                    CsoundLib.NativeMethods.csoundGetAudioChannel(csound, name, (IntPtr)samples);
            }
#endif
        }

        /// <summary>
        /// Reads the current value of the named Csound string channel.
        /// </summary>
        /// <param name="name">The name of the string channel.</param>
        /// <returns>The channel's current string value, or an empty string on WebGL, if the channel
        /// or instance is unavailable, or if another operation holds the bridge's channel gate.
        /// A failed read and a valid empty value have the same result.</returns>
        public string GetStringChannel(string name)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (string.IsNullOrEmpty(name) || !TryEnterChannelData(out var gateTaken))
                return string.Empty;

            try
            {
                var handle = csound;
                // With no direction flags GetChannelPtr looks up an existing channel without
                // creating one. Channel data storage survives until reset or destroy.
                if (_closing || handle == IntPtr.Zero ||
                    CsoundLib.NativeMethods.csoundGetChannelPtr(handle, out var stringData, name,
                        (int)ChannelType.String) != 0 || stringData == IntPtr.Zero)
                    return string.Empty;

                CsoundLib.NativeMethods.csoundLockChannel(handle, name);
                try
                {
                    // STRINGDAT in Csound 7 starts with the data pointer. Read it under the same
                    // channel lock used by the native setter so reallocation cannot race the copy.
                    return CharPtr2String(Marshal.ReadIntPtr(stringData));
                }
                finally { CsoundLib.NativeMethods.csoundUnlockChannel(handle, name); }
            }
            finally { if (gateTaken) System.Threading.Monitor.Exit(_channelDataGate); }
#else
            return string.Empty;
#endif
        }

        #endregion Channels

        #region Tables

        /// <summary>
        /// Returns the length of a function table (not including the guard point), or -1 if the table does not exist.
        /// </summary>
        /// <param name="table">The function table number.</param>
        /// <returns>The table length, or -1 if the table does not exist.</returns>
        public int TableLength(int table)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundTableLength(csound, table);
#else
        return 0;
#endif
        }

        /// <summary>
        /// Returns the value of a slot in a function table. The table number and index are assumed to be valid.
        /// </summary>
        /// <param name="table">The function table number.</param>
        /// <param name="index">Zero-based index of the slot to read.</param>
        /// <returns>The value at the specified slot, or 0 if the table or index is out of range.</returns>
        public MYFLT GetTable(int table, int index)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (_closing || handle == IntPtr.Zero) return 0;
            var len = CsoundLib.NativeMethods.csoundGetTable(handle, out IntPtr tablePtr, table);
            // index < 0 included: without it the read below accesses one element in front of the
            // table's samples, which is not ours to read and is not the 0 this method documents.
            if (len < 0 || index < 0 || index >= len || tablePtr == IntPtr.Zero) return 0;
            unsafe
            {
                return ((MYFLT*)tablePtr.ToPointer())[index];
            }
#else
        return 0;
#endif
        }

        /// <summary>
        /// Sets the value of a slot in a function table. The table number and index are assumed to be valid.
        /// </summary>
        /// <param name="table">The function table number.</param>
        /// <param name="index">Zero-based index of the slot to write.</param>
        /// <param name="value">The value to store at the specified slot.</param>
        public void SetTable(int table, int index, MYFLT value)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (_closing || handle == IntPtr.Zero) return;
            var len = CsoundLib.NativeMethods.csoundGetTable(handle, out IntPtr tablePtr, table);
            if (len < 0 || index < 0 || index >= len || tablePtr == IntPtr.Zero) return;
            unsafe
            {
                ((MYFLT*)tablePtr.ToPointer())[index] = value;
            }
#endif
        }

        /// <summary>
        /// Copies the contents of a function table into a supplied array.
        /// The table number is assumed to be valid, and the destination will be resized to fit all table contents.
        /// </summary>
        /// <param name="table">The function table number.</param>
        /// <param name="dest">Output array populated with the table's values, or <c>null</c> if the table is empty or does not exist.</param>
        public void TableCopyOut(int table, out MYFLT[] dest)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero || _closing)
            {
                dest = null;
                return;
            }
            var len = CsoundLib.NativeMethods.csoundTableLength(handle, table);
            if (len < 1)
            {
                dest = null;
                return;
            }

            dest = new MYFLT[len];
            unsafe
            {
                fixed (MYFLT* p = dest)
                    CsoundLib.NativeMethods.csoundTableCopyOut(handle, table, (IntPtr)p, 0);
            }
#else
        dest = new MYFLT[0]; // TODO
#endif
        }

        /// <summary>
        /// Copies the contents of an array into a given function table.
        /// The table number is assumed to be valid, and the table must have sufficient space to receive all array contents.
        /// </summary>
        /// <param name="table">The function table number.</param>
        /// <param name="source">Array of values to copy into the table.</param>
        public void TableCopyIn(int table, MYFLT[] source)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var handle = csound;
            if (handle == IntPtr.Zero || _closing || source == null || source.Length == 0) return;

            var len = CsoundLib.NativeMethods.csoundGetTable(handle, out var tablePtr, table);
            if (len < source.Length || tablePtr == IntPtr.Zero) return;

            // Csound copies len + 1 samples. Include the guard point in the preserved suffix.
            var buffer = new MYFLT[checked(len + 1)];
            Marshal.Copy(IntPtr.Add(tablePtr, source.Length * sizeof(MYFLT)), buffer,
                source.Length, buffer.Length - source.Length);
            Array.Copy(source, buffer, source.Length);
            unsafe
            {
                fixed (MYFLT* samples = buffer)
                    CsoundLib.NativeMethods.csoundTableCopyIn(handle, table, (IntPtr)samples, 0);
            }
#endif
        }

        /// <summary>
        /// Stores values of function table <paramref name="numTable"/> in <paramref name="tableValues"/>, and returns the table length (not including the guard point).
        /// If the table does not exist, <paramref name="tableValues"/> is set to <c>null</c> and -1 is returned.
        /// </summary>
        /// <param name="tableValues">Output array populated with the table's values.</param>
        /// <param name="numTable">The function table number to read.</param>
        /// <returns>The length of the table, or -1 if the table does not exist.</returns>
        public int GetTable(out MYFLT[] tableValues, int numTable)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var len = CsoundLib.NativeMethods.csoundTableLength(csound, numTable);
            if (len < 1)
            {
                tableValues = null;
                return -1;
            }

            var res = CsoundLib.NativeMethods.csoundGetTable(csound, out IntPtr tablePtr, numTable);
            if (res < 0 || tablePtr == IntPtr.Zero)
            {
                tableValues = null;
                return -1;
            }

            // The shorter of the two lengths: csoundTableLength and csoundGetTable should agree, and
            // copying `len` on the word of the other call is an over-read whenever they do not.
            var count = Math.Min(len, res);
            tableValues = new MYFLT[count];
            if (count > 0) Marshal.Copy(tablePtr, tableValues, 0, count);
            return count;
#else
        tableValues = new MYFLT[0]; // TODO
        return 0;
#endif
        }

        /// <summary>
        /// Stores the arguments used to generate function table <paramref name="index"/> in <paramref name="args"/>, and returns the number of arguments used.
        /// If the table does not exist, <paramref name="args"/> is set to <c>null</c> and -1 is returned.
        /// </summary>
        /// <remarks>The argument list starts with the GEN number followed by its parameters; e.g. <c>f 1 0 1024 10 1 0.5</c> yields <c>{10.0, 1.0, 0.5}</c>.</remarks>
        /// <param name="args">Output array populated with the GEN generator arguments.</param>
        /// <param name="index">The function table number.</param>
        /// <returns>The number of arguments, or -1 if the table does not exist.</returns>
        public int GetTableArgs(out MYFLT[] args, int index)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            var len = CsoundLib.NativeMethods.csoundGetTableArgs(csound, out IntPtr addr, index);

            // Checked before allocating: with len == -1 the old order reached `new MYFLT[-1]` and
            // threw, so the -1 this method documents could never be returned.
            if (len < 0 || addr == IntPtr.Zero)
            {
                args = null;
                return -1;
            }

            args = new MYFLT[len];
            if (len > 0) Marshal.Copy(addr, args, 0, len);

            // addr is NOT freed: csoundGetTableArgs hands back a pointer into Csound's own argument
            // array, which Csound owns and reuses. FreeHGlobal on it corrupted the heap.
            return len;
#else
        args = new MYFLT[0]; // TODO
        return 0;
#endif
        }

        #endregion Tables

        // Every accessor in this region re-checks `csound` before it refetches a cached pointer:
        // Destroy nulls the handle and both pointers, and that check is how an audio-thread caller
        // already inside finds out, instead of handing Csound a null handle.
        #region Audio I/O

        /// <summary>
        /// Returns the audio sample rate (<c>sr</c>) of the current Csound instance.
        /// </summary>
        /// <returns>Sample rate in Hz.</returns>
        public MYFLT GetSr()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundGetSr(csound);
#else
            return _srCached;
#endif
        }

        /// <summary>
        /// Returns the control rate (<c>kr</c>) of the current Csound instance.
        /// </summary>
        /// <returns>Control rate in Hz.</returns>
        public MYFLT GetKr()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundGetKr(csound);
#else
            return _krCached;
#endif
        }

        /// <summary>
        /// Returns the number of samples per control period (<c>ksmps</c>).
        /// Returns the cached value when available (set after <c>csoundStart</c>) to avoid a P/Invoke on the hot path.
        /// </summary>
        /// <returns>Samples per control block.</returns>
        public uint GetKsmps()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Return cached value when available (set after csoundStart). The cache is cleared by
            // the destroy, so falling through here after it means the handle is gone — answer 0
            // rather than hand a null handle to Csound.
            if (_ksmpsCache != 0) return _ksmpsCache;
            if (csound == IntPtr.Zero) return 0;
            return CsoundLib.NativeMethods.csoundGetKsmps(csound);
#else
            return _ksmpsCache;
#endif
        }

        /// <summary>
        /// Get a sample from Csound's audio output buffer.
        /// Hot path — uses cached spout pointer and channel count; zero allocation.
        /// The pointer is fetched lazily because csoundGetSpout may return NULL before
        /// the first csoundPerformKsmps.
        /// </summary>
        /// <param name="frame">Frame inside the current block, 0 to ksmps - 1.</param>
        /// <param name="channel">Output channel, 0-based.</param>
        /// <returns>The sample in Csound units, or 0 while no output buffer is available yet.</returns>
        public MYFLT GetSpoutSample(int frame, int channel)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return 0;
            var ptr = _spoutPtr;
            if (ptr == IntPtr.Zero)
            {
                var handle = csound;
                if (handle == IntPtr.Zero) return 0;
                ptr = CsoundLib.NativeMethods.csoundGetSpout(handle);
                if (ptr == IntPtr.Zero) return 0;
                _spoutPtr = ptr;
            }
            unsafe { return ((MYFLT*)ptr)[frame * (int)_nchnlsCached + channel]; }
#else
            return 0;
#endif
        }

        /// <summary>
        /// Add a value to a sample in Csound's audio input buffer.
        /// Hot path — uses cached spin pointer and channel count; zero allocation.
        /// </summary>
        /// <param name="frame">Frame inside the current block, 0 to ksmps - 1.</param>
        /// <param name="channel">Input channel, 0-based.</param>
        /// <param name="sample">The value to add to what is already there, in Csound units.</param>
        public void AddSpinSample(int frame, int channel, MYFLT sample)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return;
            var ptr = _spinPtr;
            if (ptr == IntPtr.Zero)
            {
                var handle = csound;
                if (handle == IntPtr.Zero) return;
                ptr = CsoundLib.NativeMethods.csoundGetSpin(handle);
                if (ptr == IntPtr.Zero) return;
                _spinPtr = ptr;
            }
            unsafe { ((MYFLT*)ptr)[frame * (int)_nchnlsInputCached + channel] += sample; }
#endif
        }

        /// <summary>
        /// Set a sample in Csound's audio input buffer.
        /// Hot path — uses cached spin pointer and channel count; zero allocation.
        /// </summary>
        /// <param name="frame">Frame inside the current block, 0 to ksmps - 1.</param>
        /// <param name="channel">Input channel, 0-based.</param>
        /// <param name="sample">The value to write, in Csound units.</param>
        public void SetSpinSample(int frame, int channel, MYFLT sample)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return;
            var ptr = _spinPtr;
            if (ptr == IntPtr.Zero)
            {
                var handle = csound;
                if (handle == IntPtr.Zero) return;
                ptr = CsoundLib.NativeMethods.csoundGetSpin(handle);
                if (ptr == IntPtr.Zero) return;
                _spinPtr = ptr;
            }
            unsafe { ((MYFLT*)ptr)[frame * (int)_nchnlsInputCached + channel] = sample; }
#endif
        }

        /// <summary>
        /// Clears the input buffer (spin).
        /// </summary>
        public void ClearSpin()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return;
            if (_spinPtr == IntPtr.Zero)
            {
                if (csound == IntPtr.Zero) return;
                _spinPtr = CsoundLib.NativeMethods.csoundGetSpin(csound);
                if (_spinPtr == IntPtr.Zero) return;
            }
            int size = (int)_ksmpsCache * (int)_nchnlsInputCached;
            if (size <= 0) return;
            unsafe
            {
                var spin = (MYFLT*)_spinPtr;
                for (var i = 0; i < size; i++) spin[i] = 0;
            }
#endif
        }

        /// <summary>
        /// Returns the Csound audio input working buffer (spin) as a MYFLT array.
        /// Enables external software to write audio into Csound before calling csoundPerformKsmps.
        /// </summary>
        /// <returns>a MYFLT array representing the Csound audio input buffer</returns>
        public MYFLT[] GetSpin()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return null;
            if (_spinPtr == IntPtr.Zero)
            {
                if (csound == IntPtr.Zero) return null;
                _spinPtr = CsoundLib.NativeMethods.csoundGetSpin(csound);
                if (_spinPtr == IntPtr.Zero) return null;
            }
            var size = (int)_ksmpsCache * (int)_nchnlsInputCached;
            var spin = new MYFLT[size];
            Marshal.Copy(_spinPtr, spin, 0, size);
            return spin;
#else
        return null;
#endif
        }

        /// <summary>
        /// Returns the Csound audio output working buffer (spout) as a MYFLT array.
        /// Enables external software to read audio from Csound after calling csoundPerformKsmps.
        /// </summary>
        /// <returns>a MYFLT array representing the Csound audio output buffer</returns>
        public MYFLT[] GetSpout()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (_awaitingStart) return null;
            if (_spoutPtr == IntPtr.Zero)
            {
                if (csound == IntPtr.Zero) return null;
                _spoutPtr = CsoundLib.NativeMethods.csoundGetSpout(csound);
                if (_spoutPtr == IntPtr.Zero) return null;
            }
            var size = (int)_ksmpsCache * (int)_nchnlsCached;
            var spout = new MYFLT[size];
            Marshal.Copy(_spoutPtr, spout, 0, size);
            return spout;
#else
        return null;
#endif
        }

        /// <summary>
        /// Returns the current value of the named Csound control channel.
        /// On WebGL returns the last-known cached value (0 until the first async read completes)
        /// and automatically schedules a non-blocking refresh via the callback-based overload.
        /// </summary>
        /// <param name="channel">The name of the control channel.</param>
        /// <returns>The channel's current floating-point value.</returns>
        public MYFLT GetChannel(string channel)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundGetControlChannel(csound, channel, out _);
#else
            // Return the last-known cached value and trigger an async refresh if one is not already
            // in flight. This avoids the per-frame error log and keeps the value up-to-date.
            // Nothing is asked before the instance exists on the JavaScript side. It is registered
            // when start() resolves, which is several frames in and can wait for the page's first
            // gesture, and there is nothing there to answer a request sent earlier.
            if (_instances.Contains(_assignedInstanceId) && !_pendingChannelFetches.Contains(channel))
            {
                _pendingChannelFetches.Add(channel);
                GetChannel(channel, _ => _pendingChannelFetches.Remove(channel));
            }
            _webglChannelCache.TryGetValue(channel, out var v);
            return v;
#endif
        }

        /// <summary>
        /// Get number of input channels
        /// </summary>
        /// <returns>The csd's <c>nchnls_i</c>, or 0 once the instance is gone.</returns>
        public uint GetNchnlsInput()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Return cached value when available (set after csoundStart). The cache is cleared by
            // the destroy, so falling through here after it means the handle is gone — answer 0
            // rather than hand a null handle to Csound.
            if (_nchnlsInputCached != 0) return _nchnlsInputCached;
            if (csound == IntPtr.Zero) return 0;
            return CsoundLib.NativeMethods.csoundGetChannels(csound, 1);
#else
            return _nchnlsInputCached;
#endif
        }

        /// <summary>
        /// Get number of output channels
        /// </summary>
        /// <returns>The csd's <c>nchnls</c>, or 0 once the instance is gone.</returns>
        public uint GetNchnls()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            // Return cached value when available (set after csoundStart). The cache is cleared by
            // the destroy, so falling through here after it means the handle is gone — answer 0
            // rather than hand a null handle to Csound.
            if (_nchnlsCached != 0) return _nchnlsCached;
            if (csound == IntPtr.Zero) return 0;
            return CsoundLib.NativeMethods.csoundGetChannels(csound, 0);
#else
            return _nchnlsCached;
#endif
        }

        #endregion Audio I/O

#if !UNITY_WEBGL || UNITY_EDITOR

        #region Messages

        /// <summary>
        /// Returns the number of pending messages in Csound's message buffer.
        /// </summary>
        /// <returns>Number of unread messages.</returns>
        public int GetCsoundMessageCount()
        {
            return CsoundLib.NativeMethods.csoundGetMessageCnt(csound);
        }

        /// <summary>
        /// Retrieves and removes the first pending message from Csound's message buffer.
        /// </summary>
        /// <returns>The message text, or an empty string if the buffer is empty.</returns>
        public string GetCsoundMessage()
        {
            string message = GetMessageText(CsoundLib.NativeMethods.csoundGetFirstMessage(csound));
            CsoundLib.NativeMethods.csoundPopFirstMessage(csound);
            return message;
        }

        /// <summary>
        /// Converts a native char pointer returned by Csound into a managed <see cref="string"/>.
        /// </summary>
        /// <param name="message">An unmanaged pointer to a null-terminated ASCII string.</param>
        /// <returns>The corresponding managed string, or an empty string for a null pointer.</returns>
        public static string GetMessageText(IntPtr message)
        {
            return CharPtr2String(message);
        }

        #endregion Messages
#endif

        #region Channel List

        /// <summary>
        /// Provides a dictionary of all currently defined channels resulting from compilation of an orchestra
        /// containing channel definitions.
        /// Entries, keyed by name, are polymorphically assigned to their correct data type: control, audio, string, pvc.
        /// Used internally to initialize channel contents.
        /// </summary>
        /// <returns>a dictionary of all currently defined channels keyed by their name to its ChannelInfo</returns>
        public IDictionary<string, ChannelInfo> GetChannelList() => GetChannelList(csound);

        /// <summary>
        /// Lists the channels allocated on a raw Csound handle. <see cref="CsoundWorker.ScanCsdForChannels"/>
        /// calls it for the temporary instance it manages, and <see cref="GetChannelList()"/> for this one.
        /// </summary>
        /// <param name="csoundHandle">The raw Csound instance pointer.</param>
        /// <returns>A sorted dictionary of all currently defined channels keyed by name.</returns>
        internal static IDictionary<string, ChannelInfo> GetChannelList(IntPtr csoundHandle)
        {
            var channels = new SortedDictionary<string, ChannelInfo>();
#if !UNITY_WEBGL || UNITY_EDITOR
            var size = CsoundLib.NativeMethods.csoundListChannels(csoundHandle, out IntPtr ppChannels);
            if (size > 0 && ppChannels != IntPtr.Zero)
            {
                var proxySize = Marshal.SizeOf(typeof(ChannelInfoProxy));
                for (int i = 0; i < size; i++)
                {
                    var proxy    = Marshal.PtrToStructure(ppChannels + (i * proxySize), typeof(ChannelInfoProxy)) as ChannelInfoProxy;
                    var chanName = CharPtr2String(proxy.name);
                    var info     = new ChannelInfo(chanName, (ChannelType)(proxy.type & 15), (ChannelDirection)(proxy.type >> 4));
                    var hintProxy = proxy.hints;
                    info.Hints = new ChannelHints((ChannelBehavior)hintProxy.behav, hintProxy.dflt, hintProxy.min, hintProxy.max)
                    {
                        x          = hintProxy.x,
                        y          = hintProxy.y,
                        height     = hintProxy.height,
                        width      = hintProxy.width,
                        attributes = CharPtr2String(hintProxy.attributes)
                    };
                    channels.Add(chanName, info);
                }
                CsoundLib.NativeMethods.csoundDeleteChannelList(csoundHandle, ppChannels);
            }
#endif
            return channels;
        }

        /// <summary>
        /// Holds the output type string, input type string, and flags for a Csound opcode.
        /// </summary>
        public class OpcodeArgumentTypes
        {
            /// <summary>Output type signature string for the opcode (e.g. <c>"k"</c> for a k-rate output).</summary>
            public string outypes;
            /// <summary>Input type signature string for the opcode.</summary>
            public string intypes;
            /// <summary>Opcode flags bitmask.</summary>
            public int flags;
        }

        /// <summary>
        /// Private proxy class used during marshalling of actual ChannelInfo
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private class ChannelInfoProxy
        {
            public IntPtr name;
            public int type;
            public ChannelHintsProxy hints;
        }

        /// <summary>
        /// Private proxy class used during marshalling of Channel Hints for Krate channels.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct ChannelHintsProxy
        {
            public ChannelHintsProxy(ChannelHints hints)
            {
                behav = (int)hints.behav;
                dflt = hints.dflt; min = hints.min; max = hints.max;
                x = hints.x; y = hints.y; height = hints.height; width = hints.width;
                attributes = IntPtr.Zero;
            }

            public int behav;
            public MYFLT dflt;
            public MYFLT min;
            public MYFLT max;
            public int x;
            public int y;
            public int width;
            public int height;
            public IntPtr attributes;
        }

        /// <summary>
        /// Describes a single Csound software-bus channel: its name, data type, direction, and optional control hints.
        /// </summary>
        public class ChannelInfo
        {
            /// <summary>
            /// Initialises a new <see cref="ChannelInfo"/> with the given name, type, and direction.
            /// </summary>
            /// <param name="_name">The channel name as defined in the Csound orchestra.</param>
            /// <param name="_type">The data type of the channel.</param>
            /// <param name="_direction">Whether the channel is input, output, or both.</param>
            public ChannelInfo(string _name, ChannelType _type, ChannelDirection _direction)
            {
                Name = _name;
                Type = _type;
                Direction = _direction;
            }
            /// <summary>The channel name as defined in the Csound orchestra.</summary>
            public string Name;
            /// <summary>The data type of the channel (control, audio, string, etc.).</summary>
            public ChannelType Type;
            /// <summary>Indicates whether the channel is readable, writable, or both.</summary>
            public ChannelDirection Direction;
            /// <summary>Optional parameter hints for control channels (range, default, behavior).</summary>
            public ChannelHints Hints;
        };

        /// <summary>
        /// This structure holds the parameter hints for control channels.
        /// </summary>
        public class ChannelHints
        {
            /// <summary>
            /// Creates an empty hint by calling main constructor with all zeros
            /// </summary>
            public ChannelHints() : this(ChannelBehavior.None, 0, 0, 0)
            {
            }

            /// <summary>
            /// Creates a channel hint initialized with the most common control channel values.
            /// </summary>
            /// <param name="ibehav">The interpolation behavior (None, Integer, Linear, or Exponential).</param>
            /// <param name="idflt">The default value for the channel.</param>
            /// <param name="imin">The minimum value for the channel.</param>
            /// <param name="imax">The maximum value for the channel.</param>
            public ChannelHints(ChannelBehavior ibehav, MYFLT idflt, MYFLT imin, MYFLT imax)
            {
                behav = ibehav;
                dflt = idflt;
                min = imin;
                max = imax;
                x = 0;
                y = 0;
                width = 0;
                height = 0;
                attributes = null;
            }

            /// <summary>The interpolation behavior of the channel (None, Integer, Linear, or Exponential).</summary>
            public ChannelBehavior behav;
            /// <summary>Default value for the channel.</summary>
            public MYFLT dflt;
            /// <summary>Minimum value for the channel.</summary>
            public MYFLT min;
            /// <summary>Maximum value for the channel.</summary>
            public MYFLT max;
            /// <summary>Suggested horizontal position hint for a GUI widget.</summary>
            public int x;
            /// <summary>Suggested vertical position hint for a GUI widget.</summary>
            public int y;
            /// <summary>Suggested width hint for a GUI widget.</summary>
            public int width;
            /// <summary>Suggested height hint for a GUI widget.</summary>
            public int height;
            /// <summary>Optional additional attributes string associated with the channel.</summary>
            public string attributes;
        }

        /// <summary>
        /// Defines the interpolation behavior of a Csound control channel.
        /// </summary>
        public enum ChannelBehavior
        {
            /// <summary>No specific interpolation behavior.</summary>
            None = 0,
            /// <summary>The channel value is an integer.</summary>
            Integer = 1,
            /// <summary>The channel value is interpolated linearly between min and max.</summary>
            Linear = 2,
            /// <summary>The channel value is interpolated exponentially between min and max.</summary>
            Exponential = 3
        }

        /// <summary>
        /// Identifies the data type carried by a Csound software-bus channel.
        /// </summary>
        public enum ChannelType
        {
            /// <summary>No type; used only as an error return value.</summary>
            None = 0,
            /// <summary>k-rate (control) channel carrying a single floating-point value.</summary>
            Control = 1,
            /// <summary>a-rate (audio) channel carrying a ksmps-length sample buffer.</summary>
            Audio = 2,
            /// <summary>String channel.</summary>
            String = 3,
            /// <summary>Phase vocoder streaming (pvs) channel.</summary>
            Pvs = 4,
            /// <summary>Generic variable channel.</summary>
            Var = 5,
            /// <summary>Array channel; element type and shape are separate metadata.</summary>
            Array = 6,
        }

        /// <summary>
        /// Flags indicating whether a Csound channel is readable (input), writable (output), or both.
        /// </summary>
        [Flags]
        public enum ChannelDirection
        {
            /// <summary>The channel is written by the host and read by Csound.</summary>
            Input = 1,
            /// <summary>The channel is written by Csound and read by the host.</summary>
            Output = 2
        }

        #endregion Channel List

        #region Environment

        /// <summary>
        /// Gets a string value from csound's environment values.
        /// Meaningful values include the contents of Windows' OS environment values 
        /// such as SFDIR or SADIR for path name defaults.
        /// </summary>
        /// <param name="key">the name of the Environment Variable to get</param>
        /// <returns>the corresponding value or an empty string if no such key exists</returns>
        public string GetEnv(string key)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CharPtr2String(CsoundLib.NativeMethods.csoundGetEnv(csound, key));
#else
        return "";
#endif
        }

        /// <summary>
        /// Set the global value of environment variable 'name' to 'value', or delete variable if 'value' is NULL. 
        /// It is not safe to call this function while any Csound instances are active. 
        /// See https://csound.com/docs/manual/CommandEnvironment.html for a list of the variables that can be used.
        /// </summary>
        /// <param name="name">The name of the environment variable to set</param>
        /// <param name="value">The value to set, ie a path</param>
        /// <returns>Returns zero on success.</returns>
        public int SetGlobalEnv(string name, string value)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            return CsoundLib.NativeMethods.csoundSetGlobalEnv(name, value);
#else
        return 0;
#endif
        }

        #endregion Environment

        #region Helpers

        /// <summary>
        /// Converts a null-terminated UTF-8 C string represented by <paramref name="pString"/>
        /// into a managed string without freeing the native buffer.
        /// </summary>
        internal static unsafe string CharPtr2String(IntPtr pString)
        {
            if (pString == IntPtr.Zero)
            {
                return string.Empty;
            }
            var bytes = (byte*)pString;
            var length = 0;
            while (bytes[length] != 0)
            {
                length++;
            }
            return length == 0 ? string.Empty : System.Text.Encoding.UTF8.GetString(bytes, length);
        }

        #endregion Helpers

        #region WEBGL

#if UNITY_WEBGL && !UNITY_EDITOR

    /// <summary>
    /// A class to hold a string Channel and an int ID, to be used as key for GetChannel callbacks
    /// </summary>
    private sealed class CallbackId: Tuple<string, int>
    {
        public CallbackId(string channel, int id) : base(channel, id) { }
        public string Channel => Item1;
        public int Id => Item2;
    }

    private Dictionary<CallbackId, Action<MYFLT>> _userCallbacksByChannel = new Dictionary<CallbackId, Action<MYFLT>>();
    private static Dictionary<CallbackId, Action<int, string, MYFLT>> _getChannelCallbacks = new Dictionary<CallbackId, Action<int, string, MYFLT>>();
    private Dictionary<string, MYFLT> _webglChannelCache = new Dictionary<string, MYFLT>();
    private HashSet<string> _pendingChannelFetches = new HashSet<string>();

    /// <summary>
    /// Asks JavaScript for a channel's value and hands it to <paramref name="callback"/>. The
    /// value is <c>NaN</c> when the read could not happen, so that every request is answered.
    /// </summary>
    internal void GetChannel(string channel, Action<MYFLT> callback)
    {
        var callbackId = new CallbackId(channel, this._assignedInstanceId);
        _userCallbacksByChannel[callbackId] = callback;
        _getChannelCallbacks[callbackId] = OnGetChannelCompleted;
        CsoundWebGL.NativeMethods.csoundGetChannel(this._assignedInstanceId, channel, Marshal
            .GetFunctionPointerForDelegate((CsoundWebGL.CsoundGetChannelCallback)OnCsoundGetChannel)
            .ToInt32());
    }

    [AOT.MonoPInvokeCallback(typeof(CsoundWebGL.CsoundGetChannelCallback))]
    private static void OnCsoundGetChannel(int instanceId, string channel, MYFLT value)
    {
        var callbackId = new CallbackId(channel, instanceId);
        if (_getChannelCallbacks.TryGetValue(callbackId, out var completed))
            completed?.Invoke(instanceId, channel, value);
    }

    private void OnGetChannelCompleted(int instanceId, string channel, MYFLT value)
    {
        if (this._assignedInstanceId != instanceId) return;
        var callbackId = new CallbackId(channel, this._assignedInstanceId);
        _getChannelCallbacks[callbackId] = null;
        _getChannelCallbacks.Remove(callbackId);

        // The request is released whatever the answer, so the next one goes out; the cache keeps
        // the last value that was really read.
        if (!double.IsNaN(value))
            _webglChannelCache[channel] = value;

        _userCallbacksByChannel[callbackId]?.Invoke(value);
    }

#endif

        #endregion WEBGL
    }
}
