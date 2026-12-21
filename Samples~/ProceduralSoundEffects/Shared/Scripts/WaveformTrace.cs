// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// A small oscilloscope over one Csound audio channel: it keeps a texture of the latest DSP block
    /// and draws it as a waveform. Read it from the main thread, at whatever rate the panel refreshes.
    /// </summary>
    public sealed class WaveformTrace : IDisposable
    {
        /// <summary>The texture height in pixels, and the height to draw it at in panel units.</summary>
        public const int Height = 40;

        private const int Width = 256;
        private const float Interval = 1f / 25f;
        private static readonly Color32 White = new Color32(255, 255, 255, 255);

        private readonly AudioChannelReader _reader;
        private readonly float[] _samples = new float[4096];
        private readonly Color32[] _pixels = new Color32[Width * Height];
        private readonly Texture2D _texture;
        private readonly float _gain;
        private float _nextUpdate;

        /// <summary>True once a block with some signal in it has been drawn.</summary>
        public bool HasTrace { get; private set; }

        /// <summary>Creates a trace over one channel, read with <c>CsoundUnity.GetAudioChannelReader</c>.</summary>
        /// <param name="reader">Reader for the audio channel to display.</param>
        /// <param name="gain">Vertical scale. Raise it for quiet or spiky signals.</param>
        public WaveformTrace(AudioChannelReader reader, float gain = 2.25f)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));
            _reader = reader;
            _gain = gain;
            _texture = ProceduralPanel.CreateTexture(Width, Height, FilterMode.Bilinear);
        }

        /// <summary>Forgets the last block, so nothing is drawn until a new one arrives.</summary>
        public void Clear()
        {
            HasTrace = false;
        }

        /// <summary>Reads the next block and redraws the texture, at most once per refresh interval.</summary>
        public void Update()
        {
            var now = Time.unscaledTime;
            if (now < _nextUpdate) return;
            _nextUpdate = now + Interval;

            var count = _reader.Read(_samples);
            if (count <= 0) return;

            var firstVisibleSample = 0;
            while (firstVisibleSample < count && Mathf.Abs(_samples[firstVisibleSample]) < 0.0001f) firstVisibleSample++;
            if (firstVisibleSample == count)
            {
                HasTrace = false;
                return;
            }

            Array.Clear(_pixels, 0, _pixels.Length);
            var previous = _samples[0];
            var nextSample = 1;
            var step = (count - 1f) / (Width - 1);
            for (var x = 0; x < Width; x++)
            {
                var position = x == Width - 1 ? count - 1 : Mathf.Min(x * step, count - 1);
                var index = (int)position;
                var sample = Mathf.Lerp(_samples[index], _samples[Mathf.Min(index + 1, count - 1)], position - index);
                var low = Mathf.Min(previous, sample);
                var high = Mathf.Max(previous, sample);
                // Include peaks between columns when the DSP block is wider than the texture.
                for (; nextSample <= index; nextSample++)
                {
                    low = Mathf.Min(low, _samples[nextSample]);
                    high = Mathf.Max(high, _samples[nextSample]);
                }
                var endRow = Row(high);
                for (var y = Row(low); y <= endRow; y++)
                {
                    _pixels[y * Width + x] = White;
                }
                previous = sample;
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
            HasTrace = true;
        }

        /// <summary>Draws the waveform. Check <see cref="HasTrace"/> first, and draw a flat line instead.</summary>
        public void Draw(Rect rect, Color colour)
        {
            ProceduralPanel.DrawTexture(rect, _texture, new Rect(0f, 0f, 1f, 1f), colour);
        }

        /// <summary>Destroys the texture. Call it from <c>OnDestroy</c>.</summary>
        public void Dispose()
        {
            UnityEngine.Object.Destroy(_texture);
        }

        private int Row(float sample)
        {
            if (float.IsNaN(sample)) sample = 0f;
            return Mathf.RoundToInt((0.5f + 0.5f * Mathf.Clamp(sample * _gain, -1f, 1f)) * (Height - 1));
        }
    }
}
