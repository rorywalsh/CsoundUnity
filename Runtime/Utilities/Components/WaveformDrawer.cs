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

using UnityEngine;
using UnityEngine.UI;

namespace Csound.Unity.Utilities.MonoBehaviours
{
    /// <summary>
    /// Read samples from an AudioClip, draw its waveform in a RawImage, and use an Image as a progress bar.
    /// </summary>
    public class WaveformDrawer : MonoBehaviour
    {
        #region Serialized fields

        [Tooltip("The raw image where the waveform will be drawn")]
        [SerializeField] RawImage _targetImage;
        [Tooltip("The audioclip that will be used as a source")]
        [SerializeField] AudioClip _clip;
        [Tooltip("The progress bar that will be updated using a Csound Control Channel")]
        [SerializeField] Image _progressBar;
        [Tooltip("The width of the generated waveform image")]
        [SerializeField] int _waveformWidth = 512;
        [Tooltip("The height of the generated waveform image")]
        [SerializeField] int _waveformHeight = 128;
        [Tooltip("The color of the generated waveform image")]
        [SerializeField] Color _waveformColor = Color.white;
        [Tooltip("The name of the Csound control channel that updates the progress bar")]
        [SerializeField] string _progressBarChannel = "samplepos";
        [Tooltip("Specify the instance of Csound where the progress bar will be read" +
            "If empty, the CsoundUnity component will be searched in this GameObject")]
        [SerializeField] CsoundUnity _csound;

        #endregion Serialized fields

        #region Fields

        private RectTransform _progressBarRT;
        private float _targetImageWidth;
        private Texture2D _generatedTexture;
        private float _lastProgressX = float.NaN;

        #endregion Fields

        #region Unity messages

        void Start()
        {
            if (_targetImage != null && _clip != null)
            {
                _generatedTexture = DrawWaveformSpectrum(_clip, _waveformWidth, _waveformHeight, _waveformColor);
                _targetImage.texture = _generatedTexture;
                _targetImageWidth = _targetImage.GetComponent<RectTransform>().rect.width;
            }
            if (_progressBar != null)
                _progressBarRT = _progressBar.GetComponent<RectTransform>();

            if (!_csound)
            {
                _csound = GetComponent<CsoundUnity>();
                if (!_csound)
                {
                    Debug.LogWarning($"Csound.Unity.Utilities.LoadFiles.WaveformDrawer: Csound not found in GameObject {this.name}");
                    return;
                }
            }
        }

        void Update()
        {
            if (!_csound || !_csound.IsInitialized || !_progressBarRT) return;

            var x = (float)_csound.GetChannel(_progressBarChannel) * _targetImageWidth;
            if (float.IsNaN(_lastProgressX) || Mathf.Abs(x - _lastProgressX) > 1e-4f)
            {
                _lastProgressX = x;
                _progressBarRT.anchoredPosition = new Vector2(x, 0f);
            }
        }

        void OnDestroy()
        {
            if (_generatedTexture != null)
            {
                Destroy(_generatedTexture);
                _generatedTexture = null;
            }
        }

        #endregion Unity messages

        #region Public API

        /// <summary>Draws an AudioClip's waveform into a new texture, one peak per pixel column.</summary>
        /// <param name="audio">The clip to read.</param>
        /// <param name="width">Texture width in pixels, and the number of columns the clip is reduced to.</param>
        /// <param name="height">Texture height in pixels.</param>
        /// <param name="col">The colour to draw the waveform in.</param>
        /// <returns>An RGBA32 <see cref="Texture2D"/> of the requested size, or <c>null</c> if <paramref name="audio"/> is null or dimensions are invalid.</returns>
        public static Texture2D DrawWaveformSpectrum(AudioClip audio, int width, int height, Color col)
        {
            if (audio == null || width <= 0 || height <= 0) return null;

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var channels = Mathf.Max(1, audio.channels);
            var totalFrames = audio.samples;
            var samples = new float[totalFrames * channels];
            audio.GetData(samples, 0);

            var bgCol32   = (Color32)Color.black;
            var waveCol32 = (Color32)col;
            var pixels    = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = bgCol32;

            var halfH = height / 2;
            var scale = height * 0.75f;

            for (var x = 0; x < width; x++)
            {
                var frameStart = (int)((long)x * totalFrames / width);
                var frameEnd   = Mathf.Min(totalFrames, Mathf.Max(frameStart + 1, (int)((long)(x + 1) * totalFrames / width)));
                var sum        = 0f;
                var count      = 0;

                for (var f = frameStart; f < frameEnd; f++)
                {
                    var baseIdx = f * channels;
                    for (var ch = 0; ch < channels; ch++)
                    {
                        sum += Mathf.Abs(samples[baseIdx + ch]);
                        count++;
                    }
                }

                var avg = count > 0 ? sum / count : 0f;
                var barHalf = (int)(avg * scale);
                var yMin = Mathf.Max(0, halfH - barHalf);
                var yMax = Mathf.Min(height - 1, halfH + barHalf);

                for (var y = yMin; y <= yMax; y++)
                    pixels[y * width + x] = waveCol32;
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        #endregion Public API
    }
}
