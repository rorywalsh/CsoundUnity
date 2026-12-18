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

#if UNITY_6000_0_OR_NEWER && (!UNITY_WEBGL || UNITY_EDITOR)

using System;
using System.Threading;

#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_VISIONOS
using MYFLT = System.Single;
#endif

namespace Csound.Unity
{
    /// <summary>
    /// Entry stored in <see cref="CsoundChildRegistry"/> for one <see cref="CsoundUnityChild"/>
    /// instance operating in the IAudioGenerator path.
    /// </summary>
    internal sealed class CsoundChildEntry
    {
        /// <summary>
        /// Names of the audio channels to output, indexed by Unity output channel
        /// (0 = left/mono, 1 = right).  Length matches the child's AudioChannelsSetting.
        /// </summary>
        internal string[] ChannelNames;

        /// <summary>
        /// The <b>parent</b> <see cref="CsoundUnity"/> this child reads from.
        /// <para>
        /// Deliberately the instance and not its <c>namedAudioChannelDataDict</c>: those are the
        /// parent's live working arrays, written sample by sample on the parent's own audio
        /// callback, which is not ordered against this child's. Reading them directly meant
        /// sometimes seeing a half-written block — and a parent that stopped updating them
        /// (muted, paused, finished) left the child looping its last block for ever instead of
        /// falling silent. Snapshots are pulled from the parent's publishers instead.
        /// </para>
        /// </summary>
        internal CsoundUnity Parent;

        /// <summary>
        /// The child itself, so <c>Process</c> can hand it each block it plays for
        /// <c>namedAudioChannelData</c> and <c>OutputBuffer</c>. Without this the component's
        /// observers only ever saw the OnAudioFilterRead path.
        /// </summary>
        internal CsoundUnityChild Child;

        /// <summary>Per-channel copies of the parent's published blocks, and the cursors into them.</summary>
        internal float[][] Snapshots;
        internal AudioChannelCursor[] Cursors;
        internal int[]     StaleCounts;

        /// <summary>0dbfs value used to normalise Csound output to Unity's ±1 range.</summary>
        internal double Zerodbfs;

        /// <summary>
        /// <c>true</c> once <see cref="Parent"/> is known and <see cref="ChannelNames"/>
        /// contains at least one entry.
        /// </summary>
        internal bool IsReady
        {
            get
            {
                var names = Volatile.Read(ref ChannelNames);
                return !ReferenceEquals(Parent, null) && names != null && names.Length > 0;
            }
        }
    }

    /// <summary>
    /// Shared static registry of <see cref="CsoundChildEntry"/> objects for the
    /// <see cref="CsoundUnityChild"/> IAudioGenerator path.
    ///
    /// <para>
    /// Mirrors the design of <see cref="CsoundBridgeRegistry"/>: each child stores
    /// only an integer ID in its unmanaged <see cref="CsoundChildRealtime"/> struct
    /// and looks up the managed entry at audio-thread time using a lock-free copy-on-write
    /// array swap.
    /// </para>
    /// </summary>
    internal static class CsoundChildRegistry
    {
        private static readonly object _writeLock = new object();
        private static CsoundChildEntry[] _entries = Array.Empty<CsoundChildEntry>();
        private static int _nextId;

        /// <summary>
        /// Clears the registry when Play mode starts so static slots do not accumulate
        /// across sessions when Domain Reload is disabled.
        /// </summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(
            UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewPlaySession()
        {
            lock (_writeLock)
            {
                Volatile.Write(ref _entries, Array.Empty<CsoundChildEntry>());
                _nextId = 0;
            }
        }

        #region Registration

        /// <summary>
        /// Registers a child entry and returns the stable integer ID to store in
        /// <see cref="CsoundChildRealtime.InstanceId"/> and
        /// <see cref="CsoundChildControl.InstanceId"/>.
        /// </summary>
        internal static int Register(CsoundChildEntry entry)
        {
            lock (_writeLock)
            {
                var id = _nextId++;
                var entries = _entries;
                if (id >= entries.Length)
                {
                    var newSize = entries.Length == 0 ? 8 : entries.Length * 2;
                    while (newSize <= id) newSize *= 2;
                    var grown = new CsoundChildEntry[newSize];
                    Array.Copy(entries, grown, entries.Length);
                    entries = grown;
                    Volatile.Write(ref _entries, entries);
                }
                Volatile.Write(ref entries[id], entry);
                return id;
            }
        }

        /// <summary>
        /// Nulls out the slot at <paramref name="id"/> so the audio thread returns
        /// silence after the child is destroyed.  IDs remain stable.
        /// </summary>
        internal static void Unregister(int id)
        {
            lock (_writeLock)
            {
                var entries = _entries;
                if (id >= 0 && id < entries.Length)
                    Volatile.Write(ref entries[id], null);
            }
        }

        #endregion
        #region Lookup

        /// <summary>Returns the entry at <paramref name="id"/>, or <c>null</c> if not found.</summary>
        internal static CsoundChildEntry GetEntry(int id)
        {
            var entries = Volatile.Read(ref _entries);
            return (uint)id < (uint)entries.Length ? Volatile.Read(ref entries[id]) : null;
        }

        #endregion
    }
}

#endif
