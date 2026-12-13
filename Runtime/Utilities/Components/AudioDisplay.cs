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
using UnityEngine;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("com.csound.unity.editor")]
#endif

namespace Csound.Unity.Utilities.MonoBehaviours
{
    /// <summary>
    /// Defines the audio source used by <see cref="AudioDisplay"/> to retrieve signal data.
    /// Modes ending in "Spectrum" perform FFT and display the frequency spectrum.
    /// CsoundUnityOutput offers several projections of the same interleaved block.
    /// </summary>
    public enum AudioDisplayMode
    {
        /// <summary>
        /// Reads spectrum data from the scene's AudioListener using Unity's native FFT.
        /// Shows the frequency spectrum of the entire scene's mixed audio output.
        /// No additional setup required.
        /// </summary>
        AudioListener,

        /// <summary>
        /// Reads spectrum data from an AudioSource using Unity's native FFT.
        /// Works correctly only when the AudioSource is playing a real AudioClip.
        /// <para><b>Limitation:</b> does NOT reflect audio injected via <c>OnAudioFilterRead</c> —
        /// GetSpectrumData reads the clip's source signal, not the post-filter output.
        /// Use <see cref="RawSamplesSpectrum"/> if audio is injected via OnAudioFilterRead.</para>
        /// Assign the AudioSource in the inspector, or leave empty to use the one on this GameObject.
        /// </summary>
        AudioSource,

        /// <summary>
        /// Reads the complete interleaved Csound output with <see cref="CsoundUnity.OutputBlock"/>.
        /// Enable <see cref="CsoundUnity.updateOutputBuffer"/> on the assigned instance.
        /// </summary>
        CsoundUnityOutput,

        /// <summary>
        /// Displays the latest mono DSP block from a published orchestra channel or
        /// <c>main_out_N</c>. Main outputs are normalized by 0dbfs. Orchestra channels
        /// retain their original scale.
        /// </summary>
        CsoundUnityAudioChannel,

        /// <summary>
        /// Displays samples provided externally via <see cref="AudioDisplay.SetSamples"/> as a
        /// <b>waveform</b> (no FFT). Call <c>SetSamples</c> every frame with fresh data.
        /// </summary>
        RawSamples,

        /// <summary>
        /// Computes the <b>frequency spectrum</b> via FFT on samples provided externally via
        /// <see cref="AudioDisplay.SetSamples"/>, then displays the result.
        /// <para>This is the correct mode when audio is injected via <c>OnAudioFilterRead</c>:
        /// split L/R channels in OnAudioFilterRead, call SetSamples each frame, and the display
        /// will show the per-instrument spectrum efficiently.</para>
        /// Input length must be a power of 2. FFT update rate is configurable via
        /// <see cref="AudioDisplay._fftUpdateRate"/> to trade refresh rate for performance.
        /// </summary>
        RawSamplesSpectrum,
    }

    /// <summary>
    /// Per-bin weighting curve applied in spectrum modes only.
    /// </summary>
    public enum SpectrumWeighting
    {
        /// <summary>No per-bin weighting — the FFT magnitude is used as-is.</summary>
        Flat,
        /// <summary>Multiply each bin by <c>(1 + i²)</c> — emphasises high-frequency bins
        /// to compensate for their naturally lower energy in FFT spectra.</summary>
        Quadratic,
    }

    /// <summary>
    /// Visualises audio data as a waveform or frequency spectrum using a <see cref="LineRenderer"/>.
    /// <para>
    /// Set <see cref="AudioDisplayMode"/> in the inspector to choose both the audio source and
    /// the display type (waveform vs. spectrum). The component works standalone — just drop it
    /// on a GameObject that already has a LineRenderer — or integrated with CsoundUnity for
    /// per-instrument visualisation.
    /// </para>
    /// <para><b>Typical usage with OnAudioFilterRead (e.g. per-instrument display):</b><br/>
    /// 1. Set mode to <see cref="AudioDisplayMode.RawSamplesSpectrum"/>.<br/>
    /// 2. In <c>OnAudioFilterRead</c>, split the stereo buffer into L/R float arrays.<br/>
    /// 3. Each frame, call <see cref="SetSamples"/> with the L (or R) array.<br/>
    /// The component handles FFT, rate-limiting, and drawing automatically.
    /// </para>
    /// <para><b>Performance notes:</b><br/>
    /// FFT is computed at most once every <c>_fftUpdateRate</c> frames (default 4).
    /// All internal buffers are statically or per-instance allocated — no per-frame GC.
    /// The <see cref="FFTUtils"/> scratch buffers are static (shared across instances) but the
    /// result is immediately copied into a per-instance buffer, so multiple simultaneous
    /// displays are fully independent.
    /// </para>
    /// <para><b>Extending the display:</b><br/>
    /// Subscribe to <see cref="OnDataUpdated"/> to receive the current sample array every frame
    /// after the LineRenderer has been updated — useful for forwarding data to a shader,
    /// a secondary visualiser, or any external consumer.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class AudioDisplay : MonoBehaviour
    {
        /// <summary>Projection of the interleaved Csound output onto the line.</summary>
        public enum OutputView
        {
            /// <summary>One channel across the entire block.</summary>
            Waveform,
            /// <summary>One trace aligned to a rising zero crossing on the trigger channel.</summary>
            Oscilloscope,
            /// <summary>Two channels plotted against each other, one point per frame.</summary>
            Lissajous,
            /// <summary>All samples in memory order, including adjacent channels.</summary>
            RawInterleaved,
            /// <summary>Magnitude spectrum of one selected output channel.</summary>
            Spectrum
        }

        #region Serialized fields

        [Tooltip("Selects the audio source and whether to display waveform or frequency spectrum. " +
            "See AudioDisplayMode for details on each option.")]
        [SerializeField] AudioDisplayMode _mode = AudioDisplayMode.AudioListener;

        [Tooltip("AudioSource to analyse (AudioSource mode only). " +
            "Leave empty to use the AudioSource on this GameObject.")]
        [SerializeField] AudioSource _source;

        [Tooltip("CsoundUnity instance to read from (CsoundUnityOutput and CsoundUnityAudioChannel modes).")]
        [SerializeField] CsoundUnity _csoundUnity;

        [Tooltip("How the interleaved block is projected onto the line (CsoundUnityOutput mode).")]
        [SerializeField] OutputView _outputView;

        [Tooltip("Zero-based Csound output channel to draw, and the X axis of a Lissajous.")]
        [SerializeField, Min(0)] int _channelIndex;

        [Tooltip("Zero-based output channel the oscilloscope triggers on, at a rising zero crossing.")]
        [SerializeField, Min(0)] int _triggerChannel;

        [Tooltip("Frames the oscilloscope draws. A longer trace shows more of a low tone and leaves "
               + "less history to find the edge in.")]
        [SerializeField] int _scopeFrames = 512;

        [Tooltip("Zero-based output channel on the Y axis of a Lissajous.")]
        [SerializeField, Min(0)] int _yChannel = 1;

        [Tooltip("Published audio channel or zero-based Csound output such as main_out_0. " +
            "This mode works with Update Output Buffer off.")]
        [SerializeField] string _csoundAudioChannel = "main_out_0";

        [Tooltip("Display area in local units (width × height). The line fits inside this box. " +
            "Waveform modes use the full height bipolarly (centred on Y=0); spectrum modes use it unipolarly (Y >= 0).")]
        [SerializeField] Vector2 _displaySize = new Vector2(10f, 5f);

        [Tooltip("Line Renderer coordinates of the Lissajous centre, spectrum bottom left or waveform left edge.")]
        [SerializeField] Vector3 _offset = Vector3.zero;

        [Tooltip("Pre-clamp visual gain. Increase to make small signals more visible. Values above\n"
            + "1/gain are drawn on the edge of the display area.")]
        [SerializeField] float _amplification = 1f;

        [Tooltip("Use the same vertical area as the spectrum and an independent signal gain. Offset Y becomes the bottom edge.")]
        [SerializeField] bool _fitWaveform;

        [Tooltip("Visual gain for Lissajous and fitted waveforms.")]
        [SerializeField] float _waveformGain = 1f;

        [Tooltip("Per-bin weighting for spectrum modes. " +
            "Flat = FFT magnitude as-is. " +
            "Quadratic = (1 + i²) emphasis on high bins (matches the legacy spectrum look). " +
            "Ignored for waveform modes.")]
        [SerializeField] SpectrumWeighting _spectrumWeighting = SpectrumWeighting.Flat;

        [Tooltip("Response curve exponent (gamma). 1 = linear (default). " +
            "Lower values (e.g. 0.3) compress the dynamic range — useful when low " +
            "frequencies dominate and you need to amplify high bins without the lows " +
            "clamping at the top. Higher values expand the range. Applied to spectrum modes only.")]
        [Range(0.1f, 4f)]
        [SerializeField] float _responseExponent = 1f;

        [Tooltip("LineRenderer width applied to the entire line.")]
        [SerializeField] float _lineWidth = 0.05f;

        [SerializeField] bool _channelSpectrum;

        [Tooltip("Auto uses the largest power of two in one complete DSP block. Smaller sizes use the newest frames.")]
        [SerializeField] int _fftSizeLimit;

        [Tooltip("Upper frequency in Hz for Csound spectra. Zero shows the full range up to Nyquist.")]
        [SerializeField, Min(0)] float _maxFrequency;

        [Tooltip("FFT update interval in frames for Csound and Raw Samples spectra. " +
            "1 = recompute every frame. 4 = recompute every 4 frames (~15 Hz at 60 fps). " +
            "Higher values improve performance at the cost of spectrum refresh rate.")]
        [SerializeField, Min(1)] int _fftUpdateRate = 4;

        #endregion Serialized fields

        #region Private fields

        LineRenderer _lr;
        readonly float[] _unitySpectrum = new float[1024];
        float[] _samples = Array.Empty<float>();
        int _stride = 1;
        int _firstSample;
        int _pointCount;
        Vector3[] _positions = new Vector3[1024];
        CsoundUnity _readerSource;
        AudioChannelReader _channelReader;
        readonly OutputBlockCache _channelCache = new OutputBlockCache();
        float[] _fftInputCache;
        float[] _monoWindow;
        AudioDisplayMode _fftMode;
        CsoundUnity _fftSource;
        int _fftChannel;
        string _fftChannelName;
        float[] _fftResultCache;  // per-instance copy of the spectrum — avoids sharing FFTUtils' static buffer
        float[] _scopeTrace, _scopeTrigger, _scopeWindow;
        int _scopeWrite, _scopeFilled, _scopeVersion = int.MinValue, _scopeChannels;
        int _scopeTraceChannel = -1, _scopeTriggerChannel = -1;
        CsoundUnity _scopeSource;
        bool _scopeActive;

        /// <summary>History the oscilloscope searches for a rising edge, in frames.</summary>
        const int ScopeRingFrames = 4096;


        int _fftFrameCounter;
        bool _hasDrawnFft;
        float _lastAppliedLineWidth = -1f;
        Vector2 _lastDisplaySize;
        Vector3 _lastOffset;
        float _lastAmplification;
        float _lastResponseExponent;
        SpectrumWeighting _lastSpectrumWeighting;

        #endregion Private fields

        #region Public API

        /// <summary>
        /// Fired every frame after the display data has been updated.
        /// CsoundUnityOutput supplies the complete interleaved block for every view.
        /// Subscribe to this to forward data to a shader, external visualizer, etc.
        /// <para>Note: the array is reused internally — copy it if you need to store it.</para>
        /// </summary>
        public event Action<float[]> OnDataUpdated;

        /// <summary>
        /// Csound views retain time-domain samples even when drawing a spectrum. Other spectrum modes return magnitudes.
        /// CsoundUnityOutput retains every interleaved channel. Copy before modifying or retaining.
        /// </summary>
        public float[] CurrentSamples => _samples;

        /// <summary>
        /// Assigns the CsoundUnity instance to read audio data from.
        /// </summary>
        /// <param name="csoundUnity">The instance to read the audio channel from.</param>
        public void SetCsound(CsoundUnity csoundUnity) => _csoundUnity = csoundUnity;

        /// <summary>
        /// Sets the Csound audio channel name to read from (CsoundUnityAudioChannel mode).
        /// </summary>
        /// <param name="csoundAudioChannel">Published channel name, including main_out_0, main_out_1, etc.</param>
        public void SetChannel(string csoundAudioChannel) => _csoundAudioChannel = csoundAudioChannel;

        /// <summary>
        /// Provides the sample data to display (RawSamples and RawSamplesSpectrum modes).
        /// Call this every frame with fresh audio data. Input length must be a power of 2
        /// when using RawSamplesSpectrum.
        /// </summary>
        /// <param name="samples">The samples to draw, replacing whatever is shown.</param>
        public void SetSamples(float[] samples)
        {
            _samples = samples;
            _fftInputCache = samples;
        }

        #endregion Public API

        #region Unity messages

        void Start()
        {
            _lr = GetComponent<LineRenderer>();
            _lr.positionCount = 0;
            ApplyLineWidth();

            if (_source || _mode != AudioDisplayMode.AudioSource) return;
            _source = GetComponent<AudioSource>();
            if (!_source)
                Debug.LogError($"[AudioDisplay] '{name}': no AudioSource found. " +
                               $"Assign one in the inspector or add an AudioSource component to this GameObject. " +
                               $"Alternatively, switch mode to AudioListener.");
        }

        void ApplyLineWidth()
        {
            if (_lr == null) return;
            _lr.startWidth = _lineWidth;
            _lr.endWidth   = _lineWidth;
            _lastAppliedLineWidth = _lineWidth;
        }

        bool PrepareChannel()
        {
            if (!_csoundUnity || !_csoundUnity.IsInitialized || string.IsNullOrWhiteSpace(_csoundAudioChannel))
            {
                return false;
            }

            if (_readerSource != _csoundUnity || _channelReader == null || _channelReader.ChannelName != _csoundAudioChannel)
            {
                _readerSource = _csoundUnity;
                _channelReader = _readerSource.GetAudioChannelReader(_csoundAudioChannel);
            }

            var block = _channelReader.ReadForDisplay(_channelCache);
            if (!block.IsValid) return false;
            _samples = block.Samples;
            return true;
        }

        bool PrepareOutput()
        {
            var block = _csoundUnity ? _csoundUnity.OutputBlock : default;
            if (!block.IsValid) return false;
            _samples = block.Samples;
            if (_outputView == OutputView.RawInterleaved) return true;
            if ((uint)_channelIndex >= (uint)block.Channels) return false;
            if (_outputView == OutputView.Lissajous && (uint)_yChannel >= (uint)block.Channels) return false;

            _stride = block.Channels;
            _firstSample = _channelIndex;
            _pointCount = block.Frames;
            if (_outputView == OutputView.Oscilloscope)
            {
                if ((uint)_triggerChannel >= (uint)block.Channels) return false;
                return PrepareScope(block);
            }
            return true;
        }

        /// <summary>
        /// Appends the block to the scope history, then draws a fixed span starting at the newest
        /// rising zero crossing the history holds, or at its newest frames when it holds none.
        /// </summary>
        /// <remarks>
        /// A period longer than the search window has no rising edge inside it, and the trace then
        /// free runs. The window is the run of blocks that reached this component one after
        /// another, so it grows when frames come faster than the audio produces blocks, and holds
        /// one block when they do not.
        /// </remarks>
        bool PrepareScope(AudioOutputBlock block)
        {
            int ring = ScopeRingFrames;
            // Half the block stays out of the trace, because the trigger needs signal before the
            // span it draws and one block is all a frame is sure to be handed.
            int display = Math.Min(Mathf.Clamp(_scopeFrames, 16, ring / 2), Math.Max(1, block.Frames / 2));
            if (_scopeSource != _csoundUnity || _scopeTraceChannel != _channelIndex
                || _scopeTriggerChannel != _triggerChannel || _scopeChannels != block.Channels
                || _scopeTrace == null || _scopeTrace.Length != ring)
            {
                _scopeSource = _csoundUnity;
                _scopeTraceChannel = _channelIndex;
                _scopeTriggerChannel = _triggerChannel;
                _scopeChannels = block.Channels;
                if (_scopeTrace == null || _scopeTrace.Length != ring)
                {
                    _scopeTrace = new float[ring];
                    _scopeTrigger = new float[ring];
                }
                _scopeWrite = 0;
                _scopeFilled = 0;
                _scopeVersion = int.MinValue;
            }

            // OutputBlock hands back the newest block there is, so a frame slower than the audio
            // never sees the ones in between. Only blocks that follow one another are one run of
            // signal, and a run is what the trigger may search: joining two that do not meet would
            // draw a jump nothing ever played.
            int version = _csoundUnity.OutputVersion;
            if (version != _scopeVersion)
            {
                if (version != _scopeVersion + 1)
                {
                    _scopeWrite = 0;
                    _scopeFilled = 0;
                }
                _scopeVersion = version;
                int first = Math.Max(0, block.Frames - ring);
                for (int frame = first; frame < block.Frames; frame++)
                {
                    int sample = frame * block.Channels;
                    _scopeTrace[_scopeWrite] = block.Samples[sample + _channelIndex];
                    _scopeTrigger[_scopeWrite] = block.Samples[sample + _triggerChannel];
                    _scopeWrite = (_scopeWrite + 1) % ring;
                }
                _scopeFilled = Math.Min(ring, _scopeFilled + block.Frames - first);
            }
            if (_scopeFilled < display) return false;

            int start = (_scopeWrite - display + ring) % ring;
            for (int k = 1; k < _scopeFilled - display; k++)
            {
                int rising = (_scopeWrite - display - k + 2 * ring) % ring;
                int before = (rising - 1 + ring) % ring;
                if (_scopeTrigger[before] < 0f && _scopeTrigger[rising] >= 0f)
                {
                    start = rising;
                    break;
                }
            }

            if (_scopeWindow == null || _scopeWindow.Length != display) _scopeWindow = new float[display];
            int head = Math.Min(display, ring - start);
            Array.Copy(_scopeTrace, start, _scopeWindow, 0, head);
            if (head < display) Array.Copy(_scopeTrace, 0, _scopeWindow, head, display - head);
            _firstSample = 0;
            _stride = 1;
            _pointCount = display;
            _scopeActive = true;
            return true;
        }

        void ClearDisplay()
        {
            _hasDrawnFft = false;
            _scopeFilled = 0;
            _samples = Array.Empty<float>();
            _lr.positionCount = 0;
        }

        bool RefreshSpectrum(bool csoundSpectrum)
        {
            int frames = _pointCount > 0 ? _pointCount : _samples.Length;
            int size = _fftInputCache?.Length ?? 0;
            if (csoundSpectrum)
            {
                int limit = _fftSizeLimit > 0 ? Math.Min(frames, _fftSizeLimit) : frames;
                size = Mathf.NextPowerOfTwo(limit);
                if (size > limit) size >>= 1;
            }

            // A new source or channel must never show the previous trace during throttling.
            if (_hasDrawnFft && _fftMode == _mode && _fftResultCache.Length == size / 2 &&
                (!csoundSpectrum || (_fftSource == _csoundUnity && _fftChannel == _channelIndex &&
                                     _fftChannelName == _csoundAudioChannel)) &&
                ++_fftFrameCounter < _fftUpdateRate) return false;

            _fftFrameCounter = 0;
            _fftMode = _mode;
            _fftSource = _csoundUnity;
            _fftChannel = _channelIndex;
            _fftChannelName = _csoundAudioChannel;
            var input = _fftInputCache;
            if (csoundSpectrum)
            {
                // Update may skip audio callbacks. Keep the Hann window within one contiguous block.
                if (_monoWindow == null || _monoWindow.Length != size) _monoWindow = new float[size];
                int start = _firstSample + (frames - size) * _stride;
                for (int i = 0; i < size; i++) _monoWindow[i] = _samples[start + i * _stride];
                input = _monoWindow;
            }
            var spectrum = FFTUtils.CalculateSpectrum(input);
            if (_fftResultCache == null || _fftResultCache.Length != spectrum.Length)
                _fftResultCache = new float[spectrum.Length];
            Array.Copy(spectrum, _fftResultCache, spectrum.Length);
            return true;
        }

        bool IsLissajous => _mode == AudioDisplayMode.CsoundUnityOutput && _outputView == OutputView.Lissajous;

        bool IsCsoundSpectrum => (_mode == AudioDisplayMode.CsoundUnityOutput && _outputView == OutputView.Spectrum)
                              || (_mode == AudioDisplayMode.CsoundUnityAudioChannel && _channelSpectrum);

        bool IsSpectrum => IsCsoundSpectrum || _mode == AudioDisplayMode.AudioListener
                        || _mode == AudioDisplayMode.AudioSource || _mode == AudioDisplayMode.RawSamplesSpectrum;

#if UNITY_EDITOR
        internal Rect DisplayRect
        {
            get
            {
                var min = (Vector2)_offset;
                if (IsLissajous) min -= _displaySize * 0.5f;
                else if (!IsSpectrum && !_fitWaveform) min.y -= _displaySize.y * 0.5f;
                return new Rect(min, _displaySize);
            }
        }

        internal float DisplayDepth => _offset.z;
#endif

        void Update()
        {
            bool csoundSpectrum = IsCsoundSpectrum;
            bool fft = csoundSpectrum || _mode == AudioDisplayMode.RawSamplesSpectrum;
            if (!fft) _hasDrawnFft = false;
            _stride = 1;
            _firstSample = 0;
            _pointCount = 0;
            _scopeActive = false;
            var dataChanged = true;

            switch (_mode)
            {
                case AudioDisplayMode.AudioListener:
                    _samples = _unitySpectrum;
                    AudioListener.GetSpectrumData(_samples, 0, FFTWindow.BlackmanHarris);
                    break;

                case AudioDisplayMode.AudioSource:
                    if (!_source) { ClearDisplay(); return; }
                    _samples = _unitySpectrum;
                    _source.GetSpectrumData(_samples, 0, FFTWindow.BlackmanHarris);
                    break;

                case AudioDisplayMode.CsoundUnityOutput:
                case AudioDisplayMode.CsoundUnityAudioChannel:
                    bool ready = _mode == AudioDisplayMode.CsoundUnityOutput ? PrepareOutput() : PrepareChannel();
                    if (!ready)
                    {
                        ClearDisplay();
                        return;
                    }
                    break;

                case AudioDisplayMode.RawSamples:
                    _samples = _fftInputCache;
                    break;

                case AudioDisplayMode.RawSamplesSpectrum:
                    if (_fftInputCache == null || _fftInputCache.Length < 2 || !Mathf.IsPowerOfTwo(_fftInputCache.Length))
                    {
                        _hasDrawnFft = false;
                        _fftResultCache = null;
                        ClearDisplay();
                        return;
                    }
                    break;
            }

            if (fft)
            {
                if (csoundSpectrum && ((_pointCount > 0 ? _pointCount : _samples.Length) < 4 ||
                                       (_fftSizeLimit > 0 && _fftSizeLimit < 4)))
                {
                    ClearDisplay();
                    return;
                }
                dataChanged = RefreshSpectrum(csoundSpectrum);
                if (csoundSpectrum)
                {
                    _firstSample = 0;
                    _stride = 1;
                    _pointCount = _fftResultCache.Length;
                    if (_maxFrequency > 0)
                    {
                        float rate = AudioSettings.outputSampleRate;
                        if (rate > 0 && _maxFrequency < rate * 0.5f)
                            _pointCount = Mathf.Clamp(1 + Mathf.FloorToInt(_maxFrequency * (2 * _pointCount) / rate), 2, _pointCount);
                    }
                }
                else _samples = _fftResultCache;
            }

            if (_samples == null || _samples.Length == 0) { ClearDisplay(); return; }

            // Allow live edit of line width from the inspector.
            if (_lastAppliedLineWidth != _lineWidth) ApplyLineWidth();

            var count = _pointCount > 0 ? _pointCount : _samples.Length;
            bool xy = IsLissajous;
            bool isSpectrum = IsSpectrum;
            bool fit = !isSpectrum && !xy && _fitWaveform;
            float gain = xy || fit ? _waveformGain : _amplification;
            var origin = _offset;
            if (fit) origin.y += _displaySize.y * 0.5f;
            var styleChanged = _displaySize != _lastDisplaySize
                            || origin != _lastOffset
                            || gain != _lastAmplification
                            || _responseExponent != _lastResponseExponent
                            || _spectrumWeighting != _lastSpectrumWeighting
                            || _lr.positionCount != count;

            if (dataChanged || !_hasDrawnFft || styleChanged)
            {
                if (_lr.positionCount != count)
                    _lr.positionCount = count;

                if (_positions == null || _positions.Length != count)
                    _positions = new Vector3[count];

                // Spectrum modes: Y in [0, displaySize.y]. Waveform modes: Y in [-displaySize.y/2, +displaySize.y/2].
                bool quadraticTilt = isSpectrum && _spectrumWeighting == SpectrumWeighting.Quadratic;
                // Apply gamma compression only to spectrum modes (would distort waveform shape).
                bool applyGamma = isSpectrum && Mathf.Abs(_responseExponent - 1f) > 1e-4f;

                var trace = csoundSpectrum ? _fftResultCache : _scopeActive ? _scopeWindow : _samples;
                float xStep   = count > 1 ? _displaySize.x / (count - 1) : 0f;
                float halfH   = isSpectrum ? _displaySize.y : _displaySize.y * 0.5f;
                float clampLo = isSpectrum ? 0f : -1f;

                // The scale is the gain the user set and nothing else, so a given height always
                // means the same level. What exceeds the box is drawn on its edge.
                for (var i = 0; i < count; i++)
                {
                    float boost = quadraticTilt ? 1f + (float)i * i : 1f;
                    int index = _firstSample + i * _stride;
                    float x = i * xStep;
                    if (xy)
                    {
                        x = Mathf.Clamp(_samples[index] * gain, -1f, 1f) * _displaySize.x * 0.5f;
                        index = i * _stride + _yChannel;
                    }
                    float v = trace[index] * gain * boost;
                    if (isSpectrum) v = Mathf.Max(0f, v);
                    if (applyGamma) v = Mathf.Pow(v, _responseExponent);
                    float y = Mathf.Clamp(v, clampLo, 1f) * halfH;
                    _positions[i] = new Vector3(origin.x + x, origin.y + y, origin.z);
                }

                _lr.SetPositions(_positions);

                _lastDisplaySize       = _displaySize;
                _lastOffset            = origin;
                _lastAmplification     = gain;
                _lastResponseExponent  = _responseExponent;
                _lastSpectrumWeighting = _spectrumWeighting;
                _hasDrawnFft = fft;
            }

            OnDataUpdated?.Invoke(_samples);
        }

        #endregion Unity messages
    }
}
