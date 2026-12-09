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
using System.Runtime.InteropServices;
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_VISIONOS
using MYFLT = System.Single;
#endif

namespace Csound.Unity.CsoundCSharp
{
    // This simple wrapper is based on Richard Henninger's Csound6Net .NET wrapper. If you wish to
    // use the Csound API in a model that is idiomatic to .net please use his wrapper instead.
    // http://csound6net.codeplex.com  // this site is not reachable anymore

    // This lightweight wrapper was created to provide an interface to the Unity game engine
    /// <summary>
    /// The P/Invoke layer: the Csound 7 C API as it is reached from C#. The platform's library name
    /// and the callback delegates live here; <see cref="Csound.NativeMethods"/> holds the entry
    /// points themselves. Code outside the package should use <see cref="!:Csound.Unity.CsoundUnity">CsoundUnity</see>
    /// rather than calling these.
    /// </summary>
    public partial class Csound
    {

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        internal const string _dllVersion = "csound64.dll";
#elif UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        internal const string _dllVersion = "CsoundLib64.bundle";
#elif UNITY_ANDROID
        internal const string _dllVersion = "csoundandroid";
#elif UNITY_IOS || UNITY_VISIONOS
        internal const string _dllVersion = "__Internal";
#endif

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void MessageCallbackProxy(IntPtr csound, Int32 attr, IntPtr format, IntPtr valist);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void MessageStrCallbackProxy(IntPtr csound, Int32 attr, IntPtr message);

        // Csound API 7.0
        /// <summary>
        /// The imported Csound 7 entry points, one static extern per C function.
        /// </summary>
        public class NativeMethods
        {
            private const int Utf8StackLimit = 512;

            // Encodes a managed string into a null-terminated UTF-8 byte sequence.
            // Short strings stay on the caller's stack buffer to avoid heap allocations on hot paths;
            // long strings fall back to a temporary byte[] pinned by the caller.
            private static unsafe int TryEncodeUtf8(string value, byte* stackBuf, int stackCap, out byte[] heapBuf)
            {
                heapBuf = null;
                if (value == null)
                {
                    return -1;
                }

                int maxBytes = System.Text.Encoding.UTF8.GetMaxByteCount(value.Length);
                if (maxBytes < stackCap)
                {
                    int written = 0;
                    if (value.Length > 0)
                    {
                        fixed (char* chars = value)
                        {
                            written = System.Text.Encoding.UTF8.GetBytes(chars, value.Length, stackBuf, stackCap - 1);
                        }
                    }
                    stackBuf[written] = 0;
                    return written;
                }

                int exactBytes = System.Text.Encoding.UTF8.GetByteCount(value);
                heapBuf = new byte[exactBytes + 1];
                if (exactBytes > 0)
                {
                    System.Text.Encoding.UTF8.GetBytes(value, 0, value.Length, heapBuf, 0);
                }
                heapBuf[exactBytes] = 0;
                return exactBytes;
            }

            #region Instantiation

            /// <summary>
            /// csoundInitialize flag: Csound installs no signal handler of its own.
            /// </summary>
            internal const int CSOUNDINIT_NO_SIGNAL_HANDLER = 1;

            /// <summary>
            /// csoundInitialize flag: Csound registers no atexit cleanup of its own.
            /// </summary>
            internal const int CSOUNDINIT_NO_ATEXIT = 2;

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundInitialize([In] int flags);

            // opcodedir: directory for opcodes/plugins; pass null to use the default
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundCreate")]
            private static extern IntPtr csoundCreateRaw(IntPtr hostdata, [In] IntPtr opcodedir);

            internal static unsafe IntPtr csoundCreate(IntPtr hostdata, string opcodedir)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(opcodedir, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundCreateRaw(hostdata, IntPtr.Zero);
                }
                if (heapBuf == null)
                {
                    return csoundCreateRaw(hostdata, (IntPtr)stackBuf);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundCreateRaw(hostdata, (IntPtr)heapPtr);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundDestroy([In] IntPtr csound);

            #endregion Instantiation


            #region Performance

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundCompile")]
            private static extern Int32 csoundCompileRaw([In] IntPtr csound, [In] Int32 argc, [In] IntPtr[] argv);

            internal static Int32 csoundCompile(IntPtr csound, Int32 argc, string[] argv)
            {
                if (argv == null || argc <= 0)
                {
                    return csoundCompileRaw(csound, 0, null);
                }
                int count = Math.Min(argc, argv.Length);
                var ptrs = new IntPtr[count];
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        var arg = argv[i];
                        if (arg == null)
                        {
                            ptrs[i] = IntPtr.Zero;
                            continue;
                        }
                        var bytes = System.Text.Encoding.UTF8.GetBytes(arg);
                        var mem = Marshal.AllocHGlobal(bytes.Length + 1);
                        if (bytes.Length > 0)
                        {
                            Marshal.Copy(bytes, 0, mem, bytes.Length);
                        }
                        Marshal.WriteByte(mem, bytes.Length, 0);
                        ptrs[i] = mem;
                    }
                    return csoundCompileRaw(csound, count, ptrs);
                }
                finally
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (ptrs[i] != IntPtr.Zero)
                        {
                            Marshal.FreeHGlobal(ptrs[i]);
                        }
                    }
                }
            }

            // async=0 for synchronous, async=1 for asynchronous
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundCompileOrc")]
            private static extern Int32 csoundCompileOrcRaw([In] IntPtr csound, [In] IntPtr orchStr, [In] Int32 async);

            internal static unsafe Int32 csoundCompileOrc(IntPtr csound, string orchStr, Int32 async)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(orchStr, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundCompileOrcRaw(csound, IntPtr.Zero, async);
                }
                if (heapBuf == null)
                {
                    return csoundCompileOrcRaw(csound, (IntPtr)stackBuf, async);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundCompileOrcRaw(csound, (IntPtr)heapPtr, async);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundEvalCode")]
            private static extern MYFLT csoundEvalCodeRaw([In] IntPtr csound, [In] IntPtr orchStr);

            internal static unsafe MYFLT csoundEvalCode(IntPtr csound, string orchStr)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(orchStr, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundEvalCodeRaw(csound, IntPtr.Zero);
                }
                if (heapBuf == null)
                {
                    return csoundEvalCodeRaw(csound, (IntPtr)stackBuf);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundEvalCodeRaw(csound, (IntPtr)heapPtr);
                }
            }

            // mode=0: compile from file, mode=1: compile from string
            // Csound 7: async=0 for synchronous compilation, async=1 to enqueue it.
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundCompileCSD")]
            private static extern Int32 csoundCompileCSDRaw([In] IntPtr csound, [In] IntPtr csd, [In] Int32 mode, [In] Int32 async);

            internal static unsafe Int32 csoundCompileCSD(IntPtr csound, string csd, Int32 mode, Int32 async)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(csd, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundCompileCSDRaw(csound, IntPtr.Zero, mode, async);
                }
                if (heapBuf == null)
                {
                    return csoundCompileCSDRaw(csound, (IntPtr)stackBuf, mode, async);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundCompileCSDRaw(csound, (IntPtr)heapPtr, mode, async);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundStart([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundPerformKsmps([In] IntPtr csound);

            // PUBLIC int csoundRunUtility (CSOUND *, const char *name, int argc, char **argv)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundReset([In] IntPtr csound);

            #endregion Performance


            #region Attributes

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetVersion();

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern MYFLT csoundGetSr([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern MYFLT csoundGetKr([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern UInt32 csoundGetKsmps([In] IntPtr csound);

            // New in Csound 7: k-cycle counter
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern UInt64 csoundGetKcounter([In] IntPtr csound);

            // Replaces csoundGetNchnls / csoundGetNchnlsInput from Csound 6
            // isInput=0 → output channels, isInput=1 → input channels
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern UInt32 csoundGetChannels([In] IntPtr csound, [In] Int32 isInput);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern MYFLT csoundGet0dBFS([In] IntPtr csound);

            // PUBLIC MYFLT csoundGetA4 (CSOUND *)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int64 csoundGetCurrentTimeSamples([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetSizeOfMYFLT();

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetHostData([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetHostData([In] IntPtr csound, IntPtr hostData);

            // New in Csound 7: error count
            // PUBLIC int csoundErrCnt (CSOUND *)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundSetOption")]
            private static extern Int32 csoundSetOptionRaw([In] IntPtr csound, [In] IntPtr option);

            internal static unsafe Int32 csoundSetOption(IntPtr csound, string option)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(option, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundSetOptionRaw(csound, IntPtr.Zero);
                }
                if (heapBuf == null)
                {
                    return csoundSetOptionRaw(csound, (IntPtr)stackBuf);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundSetOptionRaw(csound, (IntPtr)heapPtr);
                }
            }

            // csoundGetParams in Csound 7 returns const OPARMS* (opaque struct, not CSOUND_PARAMS)
            // PUBLIC const OPARMS *csoundGetParams (CSOUND *csound)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetDebug([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetDebug([In] IntPtr csound, [In] Int32 debug);

            // PUBLIC MYFLT csoundSystemSr (CSOUND *csound, MYFLT val)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundGetModule([In] IntPtr csound, int number, ref IntPtr name, ref IntPtr type);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetAudioDevList([In] IntPtr csound, [Out] IntPtr list, [In] Int32 isOutput);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetMIDIDevList([In] IntPtr csound, [Out] IntPtr list, [In] Int32 isOutput);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetMessageLevel([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetMessageLevel([In] IntPtr csound, [In] Int32 messageLevel);

            #endregion Attributes


            #region Audio I/O

            // Returns pointer to Csound's audio input buffer (spin)
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetSpin([In] IntPtr csound);

            // Returns pointer to Csound's audio output buffer (spout)
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetSpout([In] IntPtr csound);

            /// <summary>
            /// Disables Csound's own audio I/O: the host reads and writes spin and spout instead,
            /// and Csound opens no audio device, not even when a csd asks for one with -odac.
            /// Call it before csoundCompileCSD. Named csoundSetHostImplementedAudioIO in Csound 6.
            /// </summary>
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetHostAudioIO([In] IntPtr csound);

            // Note: csoundClearSpin, csoundAddSpinSample, csoundSetSpinSample,
            // csoundGetSpoutSample, csoundSetRTAudioModule, csoundGetInputBufferSize,
            // csoundGetOutputBufferSize were removed in Csound 7.
            // Use csoundGetSpin/csoundGetSpout + direct pointer access.

            // PUBLIC void csoundSetPlayopenCallback(...)
            // PUBLIC void csoundSetRtplayCallback(...)
            // PUBLIC void csoundSetRecopenCallback(...)
            // PUBLIC void csoundSetRtrecordCallback(...)
            // PUBLIC void csoundSetRtcloseCallback(...)
            // PUBLIC void csoundSetAudioDeviceListCallback(...)

            #endregion Audio I/O


            #region MIDI

            /// <summary>
            /// Called by Csound to open MIDI input. Return 0 on success.
            /// int (*MidiInOpenCallback)(CSOUND *, void **userData, const char *devName)
            /// </summary>
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            internal delegate int MidiInOpenCallbackProxy(IntPtr csound, ref IntPtr userData, IntPtr devName);

            /// <summary>
            /// Called every ksmps by Csound to read MIDI bytes from the host.
            /// Write up to nBytes bytes into buf and return the number of bytes written.
            /// int (*MidiReadCallback)(CSOUND *, void *userData, unsigned char *buf, int nBytes)
            /// </summary>
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            internal delegate int MidiReadCallbackProxy(IntPtr csound, IntPtr userData, IntPtr buf, int nBytes);

            /// <summary>
            /// Called by Csound when MIDI input is closed. Return 0 on success.
            /// int (*MidiInCloseCallback)(CSOUND *, void *userData)
            /// </summary>
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
            internal delegate int MidiInCloseCallbackProxy(IntPtr csound, IntPtr userData);

            /// <summary>
            /// Tells Csound that the host will provide MIDI I/O via the external callbacks below.
            /// Must be called before csoundCompileCSD.
            /// </summary>
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetHostMIDIIO([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetExternalMidiInOpenCallback([In] IntPtr csound, MidiInOpenCallbackProxy callback);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetExternalMidiReadCallback([In] IntPtr csound, MidiReadCallbackProxy callback);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetExternalMidiInCloseCallback([In] IntPtr csound, MidiInCloseCallbackProxy callback);

            #endregion MIDI


            #region Opcodes

#if !UNITY_IOS || UNITY_VISIONOS
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundLoadPlugins")]
            private static extern Int32 csoundLoadPluginsRaw([In] IntPtr csound, [In] IntPtr dir);

            internal static unsafe Int32 csoundLoadPlugins(IntPtr csound, string dir)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(dir, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundLoadPluginsRaw(csound, IntPtr.Zero);
                }
                if (heapBuf == null)
                {
                    return csoundLoadPluginsRaw(csound, (IntPtr)stackBuf);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundLoadPluginsRaw(csound, (IntPtr)heapPtr);
                }
            }
#endif

            // PUBLIC int csoundAppendOpcode (CSOUND *, const char *opname, ...)
            // PUBLIC int csoundAppendOpcodes (CSOUND *, const OENTRY *oplist, int len)

            // Note: csoundGetNamedGens, csoundNewOpcodeList, csoundDisposeOpcodeList,
            // csoundSetOpcodedir were removed in Csound 7.
            // opcodedir is now passed directly to csoundCreate.

            #endregion Opcodes


            #region Score Handling

            // Score time is always double in Csound 7
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern double csoundGetScoreTime([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundIsScorePending([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetScorePending([In] IntPtr csound, [In] Int32 pending);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern MYFLT csoundGetScoreOffsetSeconds([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetScoreOffsetSeconds([In] IntPtr csound, [In] MYFLT time);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundRewindScore([In] IntPtr csound);

            // PUBLIC int csoundScoreSort (CSOUND *, FILE *inFile, FILE *outFile)
            // PUBLIC int csoundScoreExtract (CSOUND *, FILE *inFile, FILE *outFile, FILE *extractFile)

            // Note: csoundReadScore removed in Csound 7 — use csoundEventString instead.

            #endregion Score Handling


            #region Messages and Text

            // PUBLIC void csoundMessage (CSOUND *, const char *format, ...)
            // PUBLIC void csoundMessageS (CSOUND *, int attr, const char *format, ...)
            // PUBLIC void csoundMessageV (CSOUND *, int attr, const char *format, va_list args)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetDefaultMessageCallback(MessageCallbackProxy processMessage);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetMessageCallback([In] IntPtr csound, MessageCallbackProxy processMessage);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetMessageStringCallback([In] IntPtr csound, MessageStrCallbackProxy processMessage);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundCreateMessageBuffer([In] IntPtr csound, [In] int toStdOut);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetFirstMessage([In] IntPtr csound);

            // PUBLIC int csoundGetFirstMessageAttr (CSOUND *csound)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundPopFirstMessage([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundGetMessageCnt([In] IntPtr csound);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundDestroyMessageBuffer([In] IntPtr csound);

            #endregion Messages and Text


            #region Channels, Control and Events

            // type parameter: channel type flags (CSOUND_CONTROL_CHANNEL etc.)
            internal static unsafe int csoundGetChannelPtr(IntPtr csound, out IntPtr pChannel, string name, Int32 type)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundGetChannelPtrUtf8(csound, out pChannel, IntPtr.Zero, type);
                }
                if (heapBuf == null)
                {
                    return csoundGetChannelPtrUtf8(csound, out pChannel, (IntPtr)stackBuf, type);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundGetChannelPtrUtf8(csound, out pChannel, (IntPtr)heapPtr, type);
                }
            }

            // PUBLIC const char *csoundGetChannelVarTypeName (CSOUND *csound, const char *name)
            // PUBLIC const CS_TYPE *csoundGetChannelVarType (CSOUND *csound, const char *name)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundListChannels([In] IntPtr csound, [Out] out IntPtr ppChannels);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundDeleteChannelList([In] IntPtr csound, [In] IntPtr ppChannels);

            // PUBLIC int csoundSetControlChannelHints (CSOUND *, const char *name, controlChannelHints_t hints)
            // PUBLIC int csoundGetControlChannelHints (CSOUND *, const char *name, controlChannelHints_t *hints)

            // PUBLIC void csoundLockChannel (CSOUND *csound, const char *channel)
            // PUBLIC void csoundUnlockChannel (CSOUND *csound, const char *channel)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundGetControlChannel")]
            private static extern MYFLT csoundGetControlChannelRaw([In] IntPtr csound, [In] IntPtr name, out Int32 err);

            internal static unsafe MYFLT csoundGetControlChannel(IntPtr csound, string name, out Int32 err)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundGetControlChannelRaw(csound, IntPtr.Zero, out err);
                }
                if (heapBuf == null)
                {
                    return csoundGetControlChannelRaw(csound, (IntPtr)stackBuf, out err);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundGetControlChannelRaw(csound, (IntPtr)heapPtr, out err);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundSetControlChannel")]
            private static extern void csoundSetControlChannelRaw([In] IntPtr csound, [In] IntPtr name, [In] MYFLT val);

            internal static unsafe void csoundSetControlChannel(IntPtr csound, string name, MYFLT val)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundSetControlChannelRaw(csound, IntPtr.Zero, val);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundSetControlChannelRaw(csound, (IntPtr)stackBuf, val);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundSetControlChannelRaw(csound, (IntPtr)heapPtr, val);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundGetAudioChannel")]
            private static extern void csoundGetAudioChannelRaw([In] IntPtr csound, [In] IntPtr name, IntPtr samples);

            internal static unsafe void csoundGetAudioChannel(IntPtr csound, string name, IntPtr samples)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundGetAudioChannelRaw(csound, IntPtr.Zero, samples);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundGetAudioChannelRaw(csound, (IntPtr)stackBuf, samples);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundGetAudioChannelRaw(csound, (IntPtr)heapPtr, samples);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundSetAudioChannel")]
            private static extern void csoundSetAudioChannelRaw([In] IntPtr csound, [In] IntPtr name, IntPtr samples);

            internal static unsafe void csoundSetAudioChannel(IntPtr csound, string name, IntPtr samples)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundSetAudioChannelRaw(csound, IntPtr.Zero, samples);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundSetAudioChannelRaw(csound, (IntPtr)stackBuf, samples);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundSetAudioChannelRaw(csound, (IntPtr)heapPtr, samples);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundGetStringChannel")]
            private static extern void csoundGetStringChannelRaw([In] IntPtr csound, [In] IntPtr name, IntPtr str);

            internal static unsafe void csoundGetStringChannel(IntPtr csound, string name, IntPtr str)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundGetStringChannelRaw(csound, IntPtr.Zero, str);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundGetStringChannelRaw(csound, (IntPtr)stackBuf, str);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundGetStringChannelRaw(csound, (IntPtr)heapPtr, str);
                }
            }

            internal static unsafe void csoundLockChannel(IntPtr csound, string name)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundLockChannel(csound, IntPtr.Zero);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundLockChannel(csound, (IntPtr)stackBuf);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundLockChannel(csound, (IntPtr)heapPtr);
                }
            }

            internal static unsafe void csoundUnlockChannel(IntPtr csound, string name)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(name, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundUnlockChannel(csound, IntPtr.Zero);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundUnlockChannel(csound, (IntPtr)stackBuf);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundUnlockChannel(csound, (IntPtr)heapPtr);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundSetStringChannel")]
            private static extern void csoundSetStringChannelRaw([In] IntPtr csound, [In] IntPtr name, [In] IntPtr value);

            internal static unsafe void csoundSetStringChannel(IntPtr csound, string name, string value)
            {
                byte* nameStack = stackalloc byte[Utf8StackLimit];
                byte* valStack = stackalloc byte[Utf8StackLimit];
                int nameLen = TryEncodeUtf8(name, nameStack, Utf8StackLimit, out var nameHeap);
                int valLen = TryEncodeUtf8(value, valStack, Utf8StackLimit, out var valHeap);

                fixed (byte* nameHeapPtr = nameHeap)
                fixed (byte* valHeapPtr = valHeap)
                {
                    IntPtr namePtr = nameLen < 0 ? IntPtr.Zero : (nameHeap == null ? (IntPtr)nameStack : (IntPtr)nameHeapPtr);
                    IntPtr valPtr = valLen < 0 ? IntPtr.Zero : (valHeap == null ? (IntPtr)valStack : (IntPtr)valHeapPtr);
                    csoundSetStringChannelRaw(csound, namePtr, valPtr);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundGetChannelPtr")]
            internal static extern int csoundGetChannelPtrUtf8(IntPtr csound, out IntPtr channel, IntPtr name, int type);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundInitArrayChannel")]
            private static extern IntPtr csoundInitArrayChannelRaw(IntPtr csound, IntPtr name,
                IntPtr type, int dimensions, [In] int[] sizes);

            internal static unsafe IntPtr csoundInitArrayChannel(IntPtr csound, IntPtr name,
                string type, int dimensions, int[] sizes)
            {
                byte* stackBuf = stackalloc byte[32];
                int len = TryEncodeUtf8(type, stackBuf, 32, out var heapBuf);
                if (len < 0)
                {
                    return csoundInitArrayChannelRaw(csound, name, IntPtr.Zero, dimensions, sizes);
                }
                if (heapBuf == null)
                {
                    return csoundInitArrayChannelRaw(csound, name, (IntPtr)stackBuf, dimensions, sizes);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundInitArrayChannelRaw(csound, name, (IntPtr)heapPtr, dimensions, sizes);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundArrayDataType(IntPtr array);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundArrayDataDimensions(IntPtr array);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundArrayDataSizes(IntPtr array);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundSetArrayData(IntPtr array, IntPtr data);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetArrayData(IntPtr array);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundLockChannel(IntPtr csound, IntPtr name);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundUnlockChannel(IntPtr csound, IntPtr name);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetStringData(IntPtr csound, IntPtr data);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSetStringData(IntPtr csound, IntPtr data, IntPtr utf8);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundInitPvsChannel(IntPtr csound, IntPtr name, int size, int overlap, int windowSize, int windowType, int format);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundPvsDataFFTSize(IntPtr pvs);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundPvsDataOverlap(IntPtr pvs);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundPvsDataWindowSize(IntPtr pvs);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int csoundPvsDataFormat(IntPtr pvs);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern uint csoundPvsDataFramecount(IntPtr pvs);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern IntPtr csoundGetPvsData(IntPtr pvs);

            // PUBLIC int csoundGetChannelDatasize (CSOUND *csound, const char *name)

            // PUBLIC void csoundSetInputChannelCallback (CSOUND *csound, channelCallback_t inputChannelCalback)
            // PUBLIC void csoundSetOutputChannelCallback (CSOUND *csound, channelCallback_t outputChannelCalback)

            // New in Csound 7: score event with parameters array
            // PUBLIC void csoundEvent (CSOUND *, int type, const MYFLT *params, int nparams, int async)

            // Replaces csoundInputMessage from Csound 6. async=0 synchronous, async=1 asynchronous
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundEventString")]
            private static extern void csoundEventStringRaw([In] IntPtr csound, [In] IntPtr message, [In] Int32 async);

            internal static unsafe void csoundEventString(IntPtr csound, string message, Int32 async)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(message, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    csoundEventStringRaw(csound, IntPtr.Zero, async);
                    return;
                }
                if (heapBuf == null)
                {
                    csoundEventStringRaw(csound, (IntPtr)stackBuf, async);
                    return;
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    csoundEventStringRaw(csound, (IntPtr)heapPtr, async);
                }
            }

            // New in Csound 7: get instrument number by name
            // PUBLIC int csoundGetInstrNumber (CSOUND *, const char *name)

            // PUBLIC void csoundKeyPress (CSOUND *, char c)
            // PUBLIC int csoundRegisterKeyboardCallback (CSOUND *, int(*func)(void *userData, void *p, unsigned int type), void *userData, unsigned int type)
            // PUBLIC void csoundRemoveKeyboardCallback (CSOUND *csound, int(*func)(void *, void *, unsigned int))

            #endregion Channels, Control and Events


            #region Tables

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundTableLength([In] IntPtr csound, [In] Int32 table);

            // csoundTableGet and csoundTableSet removed in Csound 7.
            // Use csoundGetTable to get a pointer and read/write elements directly.

            // async=0 synchronous, async=1 asynchronous
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundTableCopyOut([In] IntPtr csound, [In] Int32 table, IntPtr dest, [In] Int32 async);

            // async=0 synchronous, async=1 asynchronous
            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundTableCopyIn([In] IntPtr csound, [In] Int32 table, IntPtr source, [In] Int32 async);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetTable([In] IntPtr csound, out IntPtr tablePtr, [In] Int32 index);

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern Int32 csoundGetTableArgs([In] IntPtr csound, out IntPtr argsPtr, [In] Int32 index);

            // Note: csoundIsNamedGEN, csoundGetNamedGEN, csoundGetNamedGens removed in Csound 7.

            #endregion Tables


            #region Threading and concurrency

            // PUBLIC void * csoundCreateThread (uintptr_t(*threadRoutine)(void *), void *userdata)
            // PUBLIC void * csoundGetCurrentThreadId (void)
            // PUBLIC uintptr_t csoundJoinThread (void *thread)
            // PUBLIC void * csoundCreateThreadLock (void)
            // PUBLIC int csoundWaitThreadLock (void *lock, size_t milliseconds)
            // PUBLIC void csoundWaitThreadLockNoTimeout (void *lock)
            // PUBLIC void csoundNotifyThreadLock (void *lock)
            // PUBLIC void csoundDestroyThreadLock (void *lock)
            // PUBLIC void * csoundCreateMutex (int isRecursive)
            // PUBLIC void csoundLockMutex (void *mutex_)
            // PUBLIC int csoundLockMutexNoWait (void *mutex_)
            // PUBLIC void csoundUnlockMutex (void *mutex_)
            // PUBLIC void csoundDestroyMutex (void *mutex_)
            // PUBLIC void * csoundCreateBarrier (unsigned int max)
            // PUBLIC int csoundDestroyBarrier (void *barrier)
            // PUBLIC int csoundWaitBarrier (void *barrier)
            // PUBLIC void * csoundCreateCondVar ()
            // PUBLIC void csoundCondWait (void *condVar, void *mutex)
            // PUBLIC void csoundCondSignal (void *condVar)

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void csoundSleep(uint milliseconds);

            // PUBLIC int csoundSpinLockInit (spin_lock_t *spinlock)
            // PUBLIC void csoundSpinLock (spin_lock_t *spinlock)
            // PUBLIC int csoundSpinTryLock (spin_lock_t *spinlock)
            // PUBLIC void csoundSpinUnLock (spin_lock_t *spinlock)

            #endregion Threading and concurrency


            #region Miscellaneous

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundGetEnv")]
            private static extern IntPtr csoundGetEnvRaw([In] IntPtr csound, [In] IntPtr key);

            internal static unsafe IntPtr csoundGetEnv(IntPtr csound, string key)
            {
                byte* stackBuf = stackalloc byte[Utf8StackLimit];
                int len = TryEncodeUtf8(key, stackBuf, Utf8StackLimit, out var heapBuf);
                if (len < 0)
                {
                    return csoundGetEnvRaw(csound, IntPtr.Zero);
                }
                if (heapBuf == null)
                {
                    return csoundGetEnvRaw(csound, (IntPtr)stackBuf);
                }
                fixed (byte* heapPtr = heapBuf)
                {
                    return csoundGetEnvRaw(csound, (IntPtr)heapPtr);
                }
            }

            [DllImport(_dllVersion, CallingConvention = CallingConvention.Cdecl, EntryPoint = "csoundSetGlobalEnv")]
            private static extern Int32 csoundSetGlobalEnvRaw([In] IntPtr name, [In] IntPtr value);

            internal static unsafe Int32 csoundSetGlobalEnv(string name, string value)
            {
                byte* nameStack = stackalloc byte[Utf8StackLimit];
                byte* valStack = stackalloc byte[Utf8StackLimit];
                int nameLen = TryEncodeUtf8(name, nameStack, Utf8StackLimit, out var nameHeap);
                int valLen = TryEncodeUtf8(value, valStack, Utf8StackLimit, out var valHeap);

                fixed (byte* nameHeapPtr = nameHeap)
                fixed (byte* valHeapPtr = valHeap)
                {
                    IntPtr namePtr = nameLen < 0 ? IntPtr.Zero : (nameHeap == null ? (IntPtr)nameStack : (IntPtr)nameHeapPtr);
                    IntPtr valPtr = valLen < 0 ? IntPtr.Zero : (valHeap == null ? (IntPtr)valStack : (IntPtr)valHeapPtr);
                    return csoundSetGlobalEnvRaw(namePtr, valPtr);
                }
            }

            // PUBLIC int csoundCreateGlobalVariable (CSOUND *, const char *name, size_t nbytes)
            // PUBLIC void * csoundQueryGlobalVariable (CSOUND *, const char *name)
            // PUBLIC void * csoundQueryGlobalVariableNoCheck (CSOUND *, const char *name)
            // PUBLIC int csoundDestroyGlobalVariable (CSOUND *, const char *name)

            // Note: csoundRunCommand, csoundGetRandomSeedFromTime, csoundListUtilities,
            // csoundDeleteUtilityList, csoundSetLanguage removed in Csound 7.

            // PUBLIC int csoundRand31 (int *seedVal)
            // PUBLIC void csoundSeedRandMT (CsoundRandMTState *p, const uint32_t *initKey, uint32_t keyLength)
            // PUBLIC uint32_t csoundRandMT (CsoundRandMTState *p)

            // PUBLIC void * csoundCreateCircularBuffer (CSOUND *csound, int numelem, int elemsize)
            // PUBLIC int csoundReadCircularBuffer (CSOUND *csound, void *circular_buffer, void *out, int items)
            // PUBLIC int csoundPeekCircularBuffer (CSOUND *csound, void *circular_buffer, void *out, int items)
            // PUBLIC int csoundWriteCircularBuffer (CSOUND *csound, void *p, const void *inp, int items)
            // PUBLIC void csoundFlushCircularBuffer (CSOUND *csound, void *p)
            // PUBLIC void csoundDestroyCircularBuffer (CSOUND *csound, void *circularbuffer)

            // PUBLIC int csoundOpenLibrary (void **library, const char *libraryPath)
            // PUBLIC int csoundCloseLibrary (void *library)
            // PUBLIC void * csoundGetLibrarySymbol (void *library, const char *symbolName)

            #endregion Miscellaneous
        }
    }
}
#endif
