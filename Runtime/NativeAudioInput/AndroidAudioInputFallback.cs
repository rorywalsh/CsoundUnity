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
using System.Threading;
using UnityEngine;

namespace Csound.Unity.NativeAudioInput
{
    /// <summary>
    /// Fallback audio input for Android devices that cannot use AAudio (API &lt; 26).
    /// Uses Unity's <see cref="Microphone"/> API, which works on all Android versions
    /// but has higher latency than AAudio.
    /// <para>
    /// Unity's <see cref="Microphone.GetPosition"/> and <see cref="AudioClip.GetData"/> are
    /// main-thread-only APIs, so <see cref="PumpFromMainThread"/> drains captured samples on
    /// <c>Update</c> into a lock-free SPSC ring buffer that <see cref="ReadFrames"/> consumes
    /// safely on the audio thread.
    /// </para>
    /// </summary>
    internal class AndroidAudioInputFallback : IDisposable
    {
        private AudioClip _clip;
        private int       _clipReadPosition;
        private int       _clipChannels = 1;
        private int       _sampleRate;
        private float[]   _stagingBuffer;
        private string    _deviceName;

        private const int ClipDurationSeconds = 2; // ring clip duration
        private const int RingCapacity        = 16384; // power of two (~340 ms at 48 kHz)
        private const int RingMask            = RingCapacity - 1;

        private readonly float[] _ring = new float[RingCapacity];
        private int _ringWrite;
        private int _ringRead;

        /// <summary>Device name shown in the status UI.</summary>
        public string DeviceName => _deviceName ?? "Default Microphone (Fallback)";

        /// <summary>
        /// Opens the microphone using Unity's Microphone API.
        /// Must be called from the main thread.
        /// </summary>
        /// <param name="deviceName">
        /// Microphone device name from <see cref="Microphone.devices"/>,
        /// or null for the default device.
        /// </param>
        /// <param name="channelCount">Requested channels (clamped to 1 on most Android mics).</param>
        /// <param name="sampleRate">Target sample rate (passed to Microphone.Start).</param>
        /// <returns>True on success.</returns>
        public bool Open(string deviceName, int channelCount, int sampleRate)
        {
            Close();

            _deviceName = deviceName;
            _sampleRate = sampleRate;

            _clip = Microphone.Start(deviceName, true, ClipDurationSeconds, sampleRate);
            if (_clip == null)
            {
                Debug.LogError("[NativeAudioInput] Fallback: Microphone.Start() returned null.");
                return false;
            }

            _clipChannels = Mathf.Max(1, _clip.channels);
            _clipReadPosition = Microphone.GetPosition(deviceName);
            Volatile.Write(ref _ringWrite, 0);
            Volatile.Write(ref _ringRead, 0);
            Debug.Log($"[NativeAudioInput] Fallback microphone started: '{DeviceName}', " +
                      $"{_sampleRate} Hz ({_clipChannels}ch).");
            return true;
        }

        /// <summary>
        /// Copies newly recorded samples from Unity's <see cref="AudioClip"/> into the lock-free
        /// ring buffer. Call from Unity's main thread (<c>Update</c>).
        /// </summary>
        public void PumpFromMainThread()
        {
            if (_clip == null) return;

            int clipSamples = _clip.samples;
            if (clipSamples <= 0) return;

            int writePos = Microphone.GetPosition(_deviceName);
            if (writePos < 0) return;

            int available = (writePos - _clipReadPosition + clipSamples) % clipSamples;
            if (available <= 0) return;

            int maxCopy = Math.Min(available, RingCapacity - 1);
            int neededSamples = maxCopy * _clipChannels;
            if (_stagingBuffer == null || _stagingBuffer.Length < neededSamples)
                _stagingBuffer = new float[neededSamples];

            // AudioClip.GetData wraps around the end of the clip automatically.
            _clip.GetData(_stagingBuffer, _clipReadPosition);
            _clipReadPosition = (_clipReadPosition + maxCopy) % clipSamples;

            int ringWrite = _ringWrite;
            int ringRead  = Volatile.Read(ref _ringRead);
            int free      = (RingCapacity - 1) - (ringWrite - ringRead);
            if (free < maxCopy)
            {
                // Drop oldest unread frames so the audio thread stays close to live input.
                int skip = maxCopy - free;
                Volatile.Write(ref _ringRead, ringRead + skip);
            }

            for (int f = 0; f < maxCopy; f++)
            {
                _ring[ringWrite & RingMask] = _stagingBuffer[f * _clipChannels];
                ringWrite++;
            }

            Volatile.Write(ref _ringWrite, ringWrite);
        }

        /// <summary>
        /// Reads up to <paramref name="frameCount"/> frames from the lock-free ring buffer into
        /// <paramref name="dest"/>, spreading mono samples across <paramref name="destChannelCount"/>.
        /// Safe to call from the audio thread: never calls Unity main-thread APIs and never allocates.
        /// </summary>
        public int ReadFrames(float[] dest, int frameCount, int destChannelCount)
        {
            if (dest == null || frameCount <= 0 || destChannelCount <= 0) return 0;

            int ringWrite = Volatile.Read(ref _ringWrite);
            int ringRead  = Volatile.Read(ref _ringRead);
            int available = ringWrite - ringRead;
            if (available < 0) available = 0;

            int toRead = available < frameCount ? available : frameCount;
            if (toRead <= 0)
            {
                Array.Clear(dest, 0, frameCount * destChannelCount);
                return 0;
            }

            for (int f = 0; f < toRead; f++)
            {
                float s = _ring[ringRead & RingMask];
                ringRead++;
                int baseIdx = f * destChannelCount;
                for (int ch = 0; ch < destChannelCount; ch++)
                    dest[baseIdx + ch] = s;
            }

            Volatile.Write(ref _ringRead, ringRead);

            if (toRead < frameCount)
                Array.Clear(dest, toRead * destChannelCount, (frameCount - toRead) * destChannelCount);

            return toRead;
        }

        public void Close()
        {
            if (_clip != null)
            {
                Microphone.End(_deviceName);
                _clip = null;
            }
            _clipReadPosition = 0;
            _stagingBuffer    = null;
            Volatile.Write(ref _ringWrite, 0);
            Volatile.Write(ref _ringRead, 0);
        }

        public void Dispose() => Close();
    }
}

#endif // !UNITY_WEBGL || UNITY_EDITOR
