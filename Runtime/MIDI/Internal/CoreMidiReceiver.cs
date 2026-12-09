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


#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX || UNITY_IOS || UNITY_VISIONOS

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace Csound.Unity.MIDI.Internal
{
    /// <summary>
    /// Internal CoreMIDI input implementation for Apple platforms.
    /// Used by <see cref="Csound.Unity.CsoundUnityMidiInput"/> on macOS, iOS and visionOS.
    /// Enumerates connected MIDI sources and forwards raw MIDI bytes to the provided
    /// callback via the CoreMIDI framework (no third-party libraries required).
    /// <para>
    /// The CoreMIDI read callback fires on a background MIDI thread; the callback
    /// is expected to be thread-safe (<see cref="Csound.Unity.CsoundUnityBridge.EnqueueMidiMessage"/>
    /// uses a <see cref="System.Collections.Concurrent.ConcurrentQueue{T}"/> so no additional locking is needed).
    /// </para>
    /// <para>
    /// Start() must be called when Unity's main run loop is fully active (i.e. not
    /// during OnEnable initialisation). CsoundUnityMidiInput defers the call by one
    /// frame via a coroutine, which is sufficient on macOS 14+ Sonoma.
    /// </para>
    /// <para>
    /// Note (iOS / visionOS): CoreMIDI and CoreFoundation must be linked in the Xcode
    /// project. Add them under Build Phases → Link Binary With Libraries, or via a
    /// Unity post-build script.
    /// </para>
    /// </summary>
    internal class CoreMidiReceiver : IMidiReceiver
    {
        // In an iOS or visionOS player CoreMIDI is linked into the binary. The editor and macOS
        // load the framework by path, including while the build target is an Apple device one.
#if (UNITY_IOS || UNITY_VISIONOS) && !UNITY_EDITOR
        private const string CM = "__Internal";
        private const string CF = "__Internal";
#else
        private const string CM = "/System/Library/Frameworks/CoreMIDI.framework/CoreMIDI";
        private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
#endif

        #region CoreFoundation

        [DllImport(CF)]
        private static extern IntPtr CFStringCreateWithCString(IntPtr allocator, string cStr, uint encoding);

        [DllImport(CF)]
        private static extern void CFRelease(IntPtr cf);

        #endregion
        #region CoreMIDI

        [DllImport(CM)]
        private static extern int MIDIClientDispose(IntPtr client);

        [DllImport(CM)]
        private static extern int MIDIInputPortCreate(IntPtr client, IntPtr portName, MIDIReadProc readProc, IntPtr refCon, out IntPtr port);

        [DllImport(CM)]
        private static extern int MIDIPortDispose(IntPtr port);

        [DllImport(CM)]
        private static extern int MIDIGetNumberOfSources();

        [DllImport(CM)]
        private static extern IntPtr MIDIGetSource(int sourceIndex);

        [DllImport(CM)]
        private static extern int MIDIPortConnectSource(IntPtr port, IntPtr source, IntPtr connRefCon);

        [DllImport(CM)]
        private static extern int MIDIPortDisconnectSource(IntPtr port, IntPtr source);

        /// <summary>
        /// Returns a CFStringRef for the named property of a MIDI object.
        /// kMIDIPropertyName is the CFString "name" — we create it ourselves.
        /// </summary>
        [DllImport(CM)]
        private static extern int MIDIObjectGetStringProperty(IntPtr obj, IntPtr propertyID, out IntPtr str);

        [DllImport(CF)]
        private static extern bool CFStringGetCString(IntPtr theString, System.Text.StringBuilder buffer, int bufferSize, uint encoding);

        /// <summary>Called by CoreMIDI on its own thread when MIDI data arrives.</summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void MIDIReadProc(IntPtr pktList, IntPtr readProcRefCon, IntPtr srcConnRefCon);

        /// <summary>
        /// Notification callback for MIDIClientCreate (device added/removed, setup changed).
        /// Must be non-null: passing NULL causes CoreMIDI to attempt run-loop source
        /// registration even for a null proc, which can fail with paramErr (-50).
        /// CoreMIDI delivers it on the run loop of the thread that created the client, which is
        /// Unity's main thread, so the handler may touch managed state and log from it.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void MIDINotifyProc(IntPtr message, IntPtr refCon);

        [DllImport(CM)]
        private static extern int MIDIClientCreate(IntPtr name, MIDINotifyProc notifyProc, IntPtr notifyRefCon, out IntPtr client);

        #endregion
        #region State

        private IntPtr _midiClient = IntPtr.Zero;
        private IntPtr _inputPort  = IntPtr.Zero;
        private static readonly ConcurrentDictionary<IntPtr, CoreMidiReceiver> s_activeReceivers =
            new ConcurrentDictionary<IntPtr, CoreMidiReceiver>();
        private static long s_nextToken;
        private static readonly bool s_padPacketsToFourBytes =
            RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

        private MIDIReadProc   _readProc;   // field keeps delegate alive (prevents GC)
        private MIDINotifyProc _notifyProc; // field keeps delegate alive (prevents GC)
        private IntPtr         _token;      // key in s_activeReceivers; safe if a callback races Stop()

        /// <summary>kMIDIMsgSetupChanged: an endpoint appeared, went away or was renamed.</summary>
        private const int SetupChanged = 1;

        /// <summary>
        /// The sources this port is connected to, and the ones a filter turned down. A setup
        /// change then only acts on what changed, and says nothing about the rest.
        /// </summary>
        private readonly HashSet<IntPtr> _connected = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> _declined  = new HashSet<IntPtr>();

        private readonly Action<MidiMessage> _onMessage;
        private readonly string[]            _includeOnly;
        private readonly string[]            _excludeContaining;

        #endregion
        #region Public API

        /// <summary>
        /// Creates a CoreMIDI input receiver with optional substring device filters.
        /// </summary>
        /// <param name="onMessage">
        /// Called on CoreMIDI's background thread with each incoming MIDI message.
        /// Must be thread-safe.
        /// </param>
        /// <param name="includeOnly">
        /// If non-empty, ONLY sources whose name contains at least one of these
        /// substrings (case-insensitive) will be connected. Takes priority over
        /// <paramref name="excludeContaining"/>. Leave null or empty to allow all.
        /// Example: "Port 1" to connect only to the first port of a multi-port keyboard.
        /// </param>
        /// <param name="excludeContaining">
        /// Sources whose name contains any of these substrings (case-insensitive)
        /// will be skipped. Ignored when <paramref name="includeOnly"/> is active.
        /// Common values: "IAC", "Bus", "Loopback".
        /// </param>
        public CoreMidiReceiver(Action<MidiMessage> onMessage, string[] includeOnly = null, string[] excludeContaining = null)
        {
            _onMessage         = onMessage;
            _includeOnly       = includeOnly;
            _excludeContaining = excludeContaining;
        }

        /// <summary>
        /// Initialises the CoreMIDI client, creates an input port, and connects to all
        /// matching MIDI sources. Must be called from Unity's main thread when the run
        /// loop is fully active — use the one-frame coroutine delay in
        /// <see cref="Csound.Unity.CsoundUnityMidiInput"/> rather than calling from OnEnable directly.
        /// </summary>
        public void Start()
        {
            _token      = new IntPtr(Interlocked.Increment(ref s_nextToken));
            s_activeReceivers[_token] = this;
            _notifyProc = OnMidiNotifyStatic;
            _readProc   = OnMidiReadStatic;

            // Pre-warm: querying MIDIGetNumberOfSources() before MIDIClientCreate
            // contacts the CoreMIDI server, ensuring it is running and ready.
            var prewarm = MIDIGetNumberOfSources();
            Debug.Log($"[CoreMIDI] Pre-warm source count: {prewarm}");

            var clientName = CFStringCreateWithCString(IntPtr.Zero, "CsoundUnity", 0x08000100);
            var err = MIDIClientCreate(clientName, _notifyProc, _token, out _midiClient);
            CFRelease(clientName);

            if (err != 0)
            {
                Debug.LogError($"[CoreMIDI] MIDIClientCreate failed: {err}");
                s_activeReceivers.TryRemove(_token, out _);
                _token = IntPtr.Zero;
                return;
            }

            var portName = CFStringCreateWithCString(IntPtr.Zero, "CsoundUnity Input", 0x08000100);
            err = MIDIInputPortCreate(_midiClient, portName, _readProc, _token, out _inputPort);
            CFRelease(portName);

            if (err != 0)
            {
                Debug.LogError($"[CoreMIDI] MIDIInputPortCreate failed: {err}");
                MIDIClientDispose(_midiClient);
                _midiClient = IntPtr.Zero;
                s_activeReceivers.TryRemove(_token, out _);
                _token = IntPtr.Zero;
                return;
            }

            Debug.Log($"[CoreMIDI] {MIDIGetNumberOfSources()} MIDI source(s) found");
            ConnectMatchingSources();
        }

        /// <summary>
        /// Connects every source that passes the filters and is not connected already, and forgets
        /// the ones that are gone. Runs when the port opens and on every CoreMIDI setup change, so
        /// a keyboard plugged in while the scene plays is reached too.
        /// </summary>
        private void ConnectMatchingSources()
        {
            if (_inputPort == IntPtr.Zero) return;

            var numSources = MIDIGetNumberOfSources();
            var present = new HashSet<IntPtr>();

            for (var i = 0; i < numSources; i++)
            {
                var source = MIDIGetSource(i);
                present.Add(source);
                if (_connected.Contains(source) || _declined.Contains(source)) continue;

                var sourceName = GetSourceName(source);

                // Include is the whole decision while it holds anything: a source that matches it
                // is connected, and Exclude has a say only when Include is empty.
                if (IncludeIsActive)
                {
                    if (!ShouldInclude(sourceName))
                    {
                        _declined.Add(source);
                        Debug.Log($"[CoreMIDI] Skipping source {i}: \"{sourceName}\" (not in include filter)");
                        continue;
                    }
                }
                else if (ShouldExclude(sourceName))
                {
                    _declined.Add(source);
                    Debug.Log($"[CoreMIDI] Skipping source {i}: \"{sourceName}\" (matches exclude filter)");
                    continue;
                }

                var err = MIDIPortConnectSource(_inputPort, source, IntPtr.Zero);
                if (err == 0)
                {
                    _connected.Add(source);
                    Debug.Log($"[CoreMIDI] Connected to source {i}: \"{sourceName}\"");
                }
                else
                {
                    Debug.LogWarning($"[CoreMIDI] Could not connect to source {i} \"{sourceName}\": {err}");
                }
            }

            _connected.RemoveWhere(source => !present.Contains(source));
            _declined.RemoveWhere(source => !present.Contains(source));
        }

        public void Stop()
        {
            if (_token != IntPtr.Zero)
            {
                s_activeReceivers.TryRemove(_token, out _);
                _token = IntPtr.Zero;
            }

            if (_inputPort != IntPtr.Zero)
            {
                foreach (var source in _connected) MIDIPortDisconnectSource(_inputPort, source);
                _connected.Clear();
                _declined.Clear();

                MIDIPortDispose(_inputPort);
                _inputPort = IntPtr.Zero;
            }

            if (_midiClient != IntPtr.Zero)
            {
                MIDIClientDispose(_midiClient);
                _midiClient = IntPtr.Zero;
            }
        }

        #endregion
        #region Private helpers

        /// <summary>
        /// Reads the "name" property of a MIDIObjectRef via MIDIObjectGetStringProperty.
        /// kMIDIPropertyName == CFString "name" — we construct it here to avoid
        /// loading the symbol address from the framework.
        /// </summary>
        private static string GetSourceName(IntPtr source)
        {
            var nameProp = CFStringCreateWithCString(IntPtr.Zero, "name", 0x08000100);
            var err = MIDIObjectGetStringProperty(source, nameProp, out var nameStr);
            CFRelease(nameProp);

            if (err != 0 || nameStr == IntPtr.Zero)
                return "(unknown)";

            var sb = new System.Text.StringBuilder(256);
            CFStringGetCString(nameStr, sb, 256, 0x08000100); // kCFStringEncodingUTF8
            CFRelease(nameStr);
            return sb.ToString();
        }

        /// <summary><c>true</c> when the include filter holds at least one name to match.</summary>
        private bool IncludeIsActive => _includeOnly != null && _includeOnly.Length > 0;

        private bool ShouldInclude(string name)
        {
            if (_includeOnly == null || _includeOnly.Length == 0)
                return true;
            foreach (var filter in _includeOnly)
                if (!string.IsNullOrEmpty(filter) &&
                    name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private bool ShouldExclude(string name)
        {
            if (_excludeContaining == null || _excludeContaining.Length == 0)
                return false;
            foreach (var filter in _excludeContaining)
                if (!string.IsNullOrEmpty(filter) &&
                    name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        #endregion
        #region Callbacks

        /// <summary>Static — required for AOT safety on iOS.</summary>
        [AOT.MonoPInvokeCallback(typeof(MIDIReadProc))]
        private static void OnMidiReadStatic(IntPtr pktList, IntPtr readProcRefCon, IntPtr srcConnRefCon)
        {
            if (pktList == IntPtr.Zero || readProcRefCon == IntPtr.Zero) return;

            try
            {
                if (s_activeReceivers.TryGetValue(readProcRefCon, out var receiver))
                    receiver.ParsePacketList(pktList);
            }
            catch (Exception ex)
            {
                // The stack unwinds into CoreMIDI from here, so nothing may leave this method.
                Debug.LogError($"[CoreMIDI] MIDI read callback threw: {ex}");
            }
        }

        /// <summary>
        /// Reconnects on a setup change. MIDINotification is a messageID and a size, so the id is
        /// the first four bytes of the message.
        /// </summary>
        [AOT.MonoPInvokeCallback(typeof(MIDINotifyProc))]
        private static void OnMidiNotifyStatic(IntPtr message, IntPtr refCon)
        {
            if (message == IntPtr.Zero || refCon == IntPtr.Zero) return;

            try
            {
                if (Marshal.ReadInt32(message) != SetupChanged) return;
                if (s_activeReceivers.TryGetValue(refCon, out var receiver))
                    receiver.ConnectMatchingSources();
            }
            catch (Exception ex)
            {
                // The stack unwinds into CoreMIDI from here, so nothing may leave this method.
                Debug.LogError($"[CoreMIDI] The setup change was not handled: {ex}");
            }
        }

        #endregion
        #region Packet parsing

        /// <summary>Reused across callbacks: this runs on CoreMIDI's own thread.</summary>
        private byte[] _packet;
        private readonly List<MidiMessage> _messages = new List<MidiMessage>(8);

        /// <summary>
        /// The status a data byte with none of its own belongs to. Kept across packets, because a
        /// sender may leave the status off a message that repeats the previous one.
        /// </summary>
        private byte _runningStatus;

        /// <summary>
        /// MIDIPacketList layout (pragma pack 4):
        ///   UInt32 numPackets        offset 0 (4 bytes)
        ///   MIDIPacket[0]:
        ///     UInt64 timeStamp       offset 4 (8 bytes, packed to 4-byte boundary)
        ///     UInt16 length          offset 12 (2 bytes)
        ///     Byte   data[length]    offset 14
        ///   next packet: (14 + length + 3) &amp; ~3  (arm64), 14 + length (x86_64)
        /// </summary>
        private void ParsePacketList(IntPtr pktList)
        {
            var offset = 0;
            var numPackets = Marshal.ReadInt32(pktList, offset);
            offset += 4;

            for (var p = 0; p < numPackets; p++)
            {
                offset += 8; // skip timeStamp

                var length = (ushort)Marshal.ReadInt16(pktList, offset);
                offset += 2;

                if (length > 0)
                {
                    if (_packet == null || _packet.Length < length) _packet = new byte[length];
                    Marshal.Copy(IntPtr.Add(pktList, offset), _packet, 0, length);

                    // A packet is a run of events sharing one timestamp, so it can hold several
                    // messages. Reading it as one threw the rest away, and a discarded note off
                    // leaves its note sounding.
                    _messages.Clear();
                    MidiPacketSplitter.Split(_packet, length, ref _runningStatus, _messages);
                    for (var m = 0; m < _messages.Count; m++)
                        _onMessage?.Invoke(_messages[m]);
                }

                offset += length;
                if (s_padPacketsToFourBytes)
                    offset = (offset + 3) & ~3; // ARM64 aligns each MIDIPacket to 4 bytes; x86_64 is packed
            }
        }

        #endregion
    }
}

#endif
