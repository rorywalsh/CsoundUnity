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

namespace Csound.Unity
{
    /// <summary>
    /// Shared static registry of Csound bridges for the IAudioGenerator path.
    ///
    /// <para>
    /// <see cref="CsoundUnity"/> registers its bridge here, on the
    /// <see cref="AudioPath.IAudioGenerator"/> and <see cref="AudioPath.RootOutput"/> paths, so that
    /// the fully <b>unmanaged</b> <see cref="CsoundRealtime"/> and <see cref="CsoundRootRealtime"/>
    /// structs can resolve it by integer index on the audio thread, without holding any managed
    /// references themselves.
    /// </para>
    ///
    /// <para>
    /// Slots are never removed from the backing array — they are nulled on unregister — so IDs stay
    /// stable for as long as the Play session lasts. Array growth uses copy-on-write reference swaps
    /// under <see cref="_writeLock"/> so audio-thread lookups remain completely lock-free even when
    /// new instances initialize mid-session. <see cref="ResetForNewPlaySession"/> clears the array
    /// on each Play start when domain reload is disabled.
    /// </para>
    /// </summary>
    internal static class CsoundBridgeRegistry
    {
        private sealed class Slot
        {
            public volatile CsoundUnityBridge Bridge;
            public volatile Action<int> SpinFillCallback;
            public volatile OutputSegmentCallback OutputCallback;
            public volatile Action PerformanceFinishedCallback;
        }

        private static readonly object _writeLock = new object();
        private static Slot[] _slots = Array.Empty<Slot>();
        private static int _nextId;

        /// <summary>
        /// Empties the registry when Play mode starts.
        /// <para>
        /// Needed because this table is static and IDs only ever grow: with Domain Reload
        /// disabled Unity keeps static state between Play mode sessions, so without this the table
        /// carries every slot from every previous session, each holding a bridge whose native Csound
        /// instance has already been freed. They grow for as long as the Editor stays open.
        /// Resetting on entering Play mode with <c>SubsystemRegistration</c> is what Unity's own
        /// documentation prescribes for exactly this case.
        /// </para>
        /// </summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(
            UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewPlaySession()
        {
            lock (_writeLock)
            {
                Volatile.Write(ref _slots, Array.Empty<Slot>());
                _nextId = 0;
            }
        }

        #region Registration

        /// <summary>
        /// Registers a bridge and returns the stable integer ID that
        /// <see cref="CsoundRealtime.InstanceId"/> and <see cref="CsoundControl.InstanceId"/> store.
        /// Thread-safe against concurrent audio-thread reads from already-running instances.
        /// </summary>
        internal static int Register(CsoundUnityBridge bridge)
        {
            lock (_writeLock)
            {
                var id = _nextId++;
                var slots = _slots;
                if (id >= slots.Length)
                {
                    var newSize = slots.Length == 0 ? 8 : slots.Length * 2;
                    while (newSize <= id) newSize *= 2;
                    var grown = new Slot[newSize];
                    Array.Copy(slots, grown, slots.Length);
                    slots = grown;
                    Volatile.Write(ref _slots, slots);
                }
                Volatile.Write(ref slots[id], new Slot { Bridge = bridge });
                return id;
            }
        }

        /// <summary>
        /// Nulls out the slot at <paramref name="id"/> so that any in-flight audio-thread
        /// call to <see cref="GetBridge"/> returns <c>null</c> (→ silence) after teardown.
        /// Does <b>not</b> shrink the array; IDs remain stable.
        /// </summary>
        internal static void Unregister(int id)
        {
            lock (_writeLock)
            {
                var slots = _slots;
                if (id >= 0 && id < slots.Length)
                {
                    var slot = slots[id];
                    if (slot != null)
                    {
                        slot.Bridge = null;
                        slot.SpinFillCallback = null;
                        slot.OutputCallback = null;
                        slot.PerformanceFinishedCallback = null;
                    }
                    Volatile.Write(ref slots[id], null);
                }
            }
        }

        #endregion
        #region Pre-ksmps spin-fill callbacks (called on the audio thread)

        /// <summary>
        /// Registers an action to be called <b>before</b> each <c>PerformKsmps</c>
        /// for instance <paramref name="id"/>.  The int argument is the buffer-frame
        /// offset at which the new ksmps block begins.
        /// </summary>
        internal static void RegisterSpinFillCallback(int id, Action<int> callback)
        {
            var slot = GetSlot(id);
            if (slot != null) slot.SpinFillCallback = callback;
        }

        /// <summary>
        /// Invoked by <see cref="CsoundRealtime"/> on the audio thread immediately
        /// before each <c>PerformKsmps</c>.
        /// </summary>
        internal static void InvokeSpinFillCallback(int id, int bufferFrameOffset)
        {
            GetSlot(id)?.SpinFillCallback?.Invoke(bufferFrameOffset);
        }

        #endregion
        #region Output segments

        internal delegate void OutputSegmentCallback(int frameOffset, int periodOffset, int count,
            int blockFrames, bool newPeriod);

        internal static void RegisterOutputCallback(int id, OutputSegmentCallback callback)
        {
            var slot = GetSlot(id);
            if (slot != null) slot.OutputCallback = callback;
        }

        internal static OutputSegmentCallback GetOutputCallback(int id)
            => GetSlot(id)?.OutputCallback;

        #endregion
        #region Performance-finished callbacks (called on the audio thread once)

        internal static void RegisterPerformanceFinishedCallback(int id, Action callback)
        {
            var slot = GetSlot(id);
            if (slot != null) slot.PerformanceFinishedCallback = callback;
        }

        internal static void InvokePerformanceFinishedCallback(int id)
        {
            GetSlot(id)?.PerformanceFinishedCallback?.Invoke();
        }

        #endregion
        #region Lookups (called from audio thread / control thread)

        private static Slot GetSlot(int id)
        {
            var slots = Volatile.Read(ref _slots);
            return (uint)id < (uint)slots.Length ? Volatile.Read(ref slots[id]) : null;
        }

        /// <summary>Returns the bridge at <paramref name="id"/>, or <c>null</c> if not found.</summary>
        internal static CsoundUnityBridge GetBridge(int id)
            => GetSlot(id)?.Bridge;

        #endregion
    }
}

#endif
