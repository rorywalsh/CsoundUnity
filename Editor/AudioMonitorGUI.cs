/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute,
sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial
portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT
NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using System;
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// Reusable IMGUI audio monitor drawn inside a Unity custom editor.
    /// Supports waveform, frequency spectrum (dB scale), Lissajous, spectrogram, and oscilloscope.
    /// </summary>
    internal class AudioMonitorGUI
    {
        #region Toggles

        /// <summary>One monitor's toggle, under this class's own EditorPrefs prefix.</summary>
        private static EditorToggle Monitor(string name) => new EditorToggle("CsoundUnity.AudioMonitor." + name);

        private static readonly EditorToggle _waveform     = Monitor(nameof(ShowWaveform));
        private static readonly EditorToggle _spectrum     = Monitor(nameof(ShowSpectrum));
        private static readonly EditorToggle _lissajous    = Monitor(nameof(ShowLissajous));
        private static readonly EditorToggle _spectrogram  = Monitor(nameof(ShowSpectrogram));
        private static readonly EditorToggle _oscilloscope = Monitor(nameof(ShowOscilloscope));

        public bool ShowWaveform     { get => _waveform.Value;     set => _waveform.Value = value; }
        public bool ShowSpectrum     { get => _spectrum.Value;     set => _spectrum.Value = value; }
        public bool ShowLissajous    { get => _lissajous.Value;    set => _lissajous.Value = value; }
        public bool ShowSpectrogram  { get => _spectrogram.Value;  set => _spectrogram.Value = value; }
        public bool ShowOscilloscope { get => _oscilloscope.Value; set => _oscilloscope.Value = value; }

        #endregion

        #region Per-display controls

        private float _waveformZoom       = 1f;
        // Spectrum: vertical slider controls dB floor (positive value: 80 → shows −80 dB to 0 dB)
        private float _spectrumDbRange    = 80f;
        private float _lissajousZoom      = 1f;
        private float _oscZoom            = 1f;
        private int _oscTrace;
        private string[] _traceNames;
        private int   _oscChannel         = 0;
        // Spectrogram: same semantics as _spectrumDbRange; higher = more sensitive (shows quieter sounds)
        private float _spectrogramDbRange = 120f;
        // Shared max-Hz display limit (0 = auto/Nyquist); affects spectrum X and spectrogram Y
        private float _displayMaxHz       = 0f;

        #endregion

        #region FFT caches

        private float[][] _fftCaches;
        private float[][] _sharedSpectra;
        private Vector3[] _lissPoints;
        private Vector3[] _oscPoints;
        private string[]  _cachedChannelNames;
        private float     _cachedFreqValue = -1f;
        private string    _cachedFreqLabel = string.Empty;
        private int       _cachedDbFloor = -1;
        private string    _cachedDbFloorLabel = string.Empty;

        private static readonly float[]  s_fixedHues           = { 120f, 210f, 0f, 45f, 270f, 180f };
        private static readonly float[]  s_spectrumNiceHz      = { 50f, 100f, 200f, 500f, 1000f, 2000f, 5000f, 10000f, 20000f };
        private static readonly string[] s_spectrumNiceLabels  = { "50", "100", "200", "500", "1k", "2k", "5k", "10k", "20k" };
        private static readonly float[]  s_spectrogramNiceHz   = { 100f, 200f, 500f, 1000f, 2000f, 5000f, 10000f, 20000f };
        private static readonly string[] s_spectrogramNiceLabels = { "100", "200", "500", "1k", "2k", "5k", "10k", "20k" };
        private static readonly string[] s_dbGridLabels        = { "-20", "-40", "-60", "-80", "-100", "-120", "-140" };
        private static readonly string[] s_channelShortLabels  =
        {
            "Ch 1", "Ch 2", "Ch 3", "Ch 4", "Ch 5", "Ch 6", "Ch 7", "Ch 8",
            "Ch 9", "Ch 10", "Ch 11", "Ch 12", "Ch 13", "Ch 14", "Ch 15", "Ch 16"
        };

        private static string ChannelShortLabel(int c, int nCh)
        {
            if (nCh <= 2)
            {
                return nCh == 1 ? "Mono" : (c == 0 ? "L" : "R");
            }
            return c < s_channelShortLabels.Length ? s_channelShortLabels[c] : $"Ch {c + 1}";
        }

        private static GUIStyle s_chLabelStyle;
        private static GUIStyle s_dbRangeStyle;
        private static GUIStyle s_timeStyle;
        private static GUIStyle s_dbGridStyle;
        private static GUIStyle s_specFreqStyle;
        private static GUIStyle s_sgFreqStyle;

        private static GUIStyle ChannelLabelStyle(Color col)
        {
            s_chLabelStyle ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 11 };
            s_chLabelStyle.normal.textColor = col;
            return s_chLabelStyle;
        }

        private static GUIStyle DbRangeStyle() =>
            s_dbRangeStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                normal    = { textColor = new Color(0.55f, 0.55f, 0.55f) },
                alignment = TextAnchor.UpperRight,
                fontSize  = 9,
            };

        private static GUIStyle TimeStyle() =>
            s_timeStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                normal    = { textColor = new Color(0.5f, 0.5f, 0.5f) },
                alignment = TextAnchor.MiddleCenter,
                fontSize  = 9,
            };

        private static GUIStyle DbGridStyle() =>
            s_dbGridStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                normal   = { textColor = new Color(0.42f, 0.42f, 0.42f) },
                fontSize = 9,
            };

        private static GUIStyle SpectrumFreqStyle() =>
            s_specFreqStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                normal    = { textColor = new Color(0.6f, 0.6f, 0.6f) },
                alignment = TextAnchor.UpperCenter,
                fontSize  = 9,
            };

        private static GUIStyle SpectrogramFreqStyle() =>
            s_sgFreqStyle ??= new GUIStyle(EditorStyles.miniLabel)
            {
                normal    = { textColor = new Color(0.60f, 0.60f, 0.60f) },
                alignment = TextAnchor.MiddleRight,
                fontSize  = 9,
            };

        #endregion

        #region Spectrogram state

        private Texture2D[] _spectrogramTextures;
        private Color32[][] _spectrogramPix;
        private int         _spectrogramBinCount;  // triggers texture rebuild
        private int         _cachedMaxBin;          // triggers bin-map rebuild
        private int[]       _sgBinForRow;           // row → FFT bin (log-spaced)
        private int         _spectrogramFrameCounter;

        private const int SpectrogramWidth      = 256;
        private const int SpectrogramTexHeight  = 64;   // fixed; looks smoother than numBins rows
        private const int SpectrogramUpdateRate = 2;

        #endregion

        #region Colours

        static readonly Color BgCol      = new Color(0.10f, 0.10f, 0.10f);
        static readonly Color DividerCol = new Color(0.30f, 0.30f, 0.30f);
        static readonly Color ColL = new Color(0.20f, 0.85f, 0.20f);
        static readonly Color ColR = new Color(0.10f, 0.60f, 1.00f);

        /// <summary>
        /// Returns a distinct color for channel <paramref name="ch"/> out of <paramref name="nCh"/> total.
        /// Stereo (nCh &lt;= 2) uses the classic green/blue pair (ColL / ColR).
        /// For nCh &gt; 2 (up to 6) a fixed palette is used; beyond 6 channels hues are evenly spaced via HSV.
        /// </summary>
        private static Color ChannelColor(int ch, int nCh)
        {
            if (nCh <= 2)
                return ch == 0 ? ColL : ColR;

            if (nCh <= 6)
            {
                // Fixed palette: green, blue, red, orange, purple, cyan
                float hue = s_fixedHues[ch % s_fixedHues.Length] / 360f;
                return Color.HSVToRGB(hue, 0.80f, 0.90f);
            }

            // Generic: evenly spaced hues
            return Color.HSVToRGB((ch * (360f / nCh)) / 360f, 0.80f, 0.90f);
        }

        #endregion

        #region Lissajous channel selection

        private int _lissXCh = 0;
        private int _lissYCh = 1;

        #endregion

        #region Oscilloscope state

        private float[][] _oscBuffer;
        private int       _oscWritePos;
        private const int OscBufSize     = 4096;
        private static readonly EditorInt _oscFrames = new EditorInt("CsoundUnity.AudioMonitor.OscFrames", 512);
        internal static readonly int[] ScopeFrameSizes = { 128, 256, 512, 1024, 2048 };
        private static readonly string[] ScopeFrameLabels = Array.ConvertAll(ScopeFrameSizes, n => n.ToString());

        private int _oscVersion = int.MinValue, _oscFilled;

        #endregion

        #region Public API

        public bool RequiresConstantRepaint =>
            ShowWaveform || ShowSpectrum || ShowLissajous || ShowSpectrogram || ShowOscilloscope;

        internal static readonly EditorToggle ShowUnityAudioMeters = new EditorToggle("CsoundUnity.ShowUnityAudioMeters");
        private static readonly GUIContent Capture = new GUIContent("Update Output Buffer",
            "Publish a copy of each audio block for this component. View choices are shared editor preferences.");
        private static readonly GUIContent Wave = new GUIContent("Waveform", "One row per output channel.");
        private static readonly GUIContent Spectrum = new GUIContent("Spectrum", "Frequency content in dB.");
        private static readonly GUIContent History = new GUIContent("Spectrogram", "Frequency history on a logarithmic scale.");
        private static readonly GUIContent XY = new GUIContent("Lissajous", "Compare two channels for phase and stereo width.");
        private static readonly GUIContent Scope = new GUIContent("Oscilloscope", "Align traces to a rising zero crossing.");

        public bool DrawControls(SerializedProperty capture, bool child)
        {
            EditorGUILayout.LabelField("Audio Monitor", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(child ? "Child output after gain and fade" : "Csound output before Unity routing", EditorStyles.miniLabel);
            EditorGUILayout.PropertyField(capture, Capture);
            ShowLissajous = EditorGUILayout.Toggle(XY, ShowLissajous);
            ShowOscilloscope = EditorGUILayout.Toggle(Scope, ShowOscilloscope);
            ShowWaveform = EditorGUILayout.Toggle(Wave, ShowWaveform);
            ShowSpectrum = EditorGUILayout.Toggle(Spectrum, ShowSpectrum);
            ShowSpectrogram = EditorGUILayout.Toggle(History, ShowSpectrogram);

            if (!RequiresConstantRepaint) return false;
            if (!capture.boolValue)
                EditorGUILayout.HelpBox("Enable Update Output Buffer above to see the selected views.", MessageType.Info);
            else if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Enter Play mode to see the monitors.", MessageType.None);
            else return true;
            return false;
        }

        public void Draw(float[] buffer, int numChannels, int version)
        {
            if (buffer == null || buffer.Length == 0)
            {
                _oscBuffer = null;
                EditorGUILayout.HelpBox("Waiting for audio...", MessageType.Info);
                return;
            }

            // Shared frequency context
            int   nCh         = Mathf.Max(1, numChannels);
            int   framesInBuf = buffer.Length / nCh;
            if (framesInBuf < 2) return;
            int   fftSize     = Mathf.ClosestPowerOfTwo(framesInBuf);
            if (fftSize > framesInBuf) fftSize >>= 1;
            if (fftSize < 2) fftSize = 2;
            int   numBins  = fftSize / 2;
            float sr       = AudioSettings.outputSampleRate;
            float binHz    = sr / (float)fftSize;   // Hz per FFT bin
            float nyquist  = sr / 2f;

            if (_displayMaxHz <= 0f || _displayMaxHz > nyquist) _displayMaxHz = nyquist;
            int displayBins = VisibleBinCount(_displayMaxHz, binHz, numBins);

            const float rowH = 80f;
            bool isRepaint = Event.current.type == EventType.Repaint;
            // Half the block stays out of the trace, because the trigger needs signal before the
            // span it draws and one repaint is all a block is sure to last.
            int oscDisplay = Mathf.Min(Mathf.Clamp(_oscFrames.Value, 16, OscBufSize / 2),
                                       Mathf.Max(1, framesInBuf / 2));

            // Fill oscilloscope circular buffer once per visual frame only when Oscilloscope is enabled.
            if (isRepaint && ShowOscilloscope && version != _oscVersion)
            {
                EnsureOscBuffer(nCh);
                // A repaint sees the newest block, not every block: joining two that do not follow
                // one another would draw a jump nothing ever played, so the history starts again.
                if (version != _oscVersion + 1)
                {
                    _oscWritePos = 0;
                    _oscFilled = 0;
                }
                _oscVersion = version;
                for (int f = 0; f < framesInBuf; f++)
                {
                    for (int c = 0; c < nCh; c++)
                        _oscBuffer[c][_oscWritePos] = buffer[f * nCh + c];
                    _oscWritePos = (_oscWritePos + 1) % OscBufSize;
                }
                _oscFilled = Mathf.Min(OscBufSize, _oscFilled + framesInBuf);
            }

            // Lissajous and Oscilloscope — each in its own column (square → zoom slider → selectors).
            // Trace selection is independent of the trigger channel.
            if (ShowLissajous || ShowOscilloscope)
            {
                float size = EditorGUIUtility.currentViewWidth < 400f ? 108f : 120f;
                const float trigW   = 80f;
                var         crossCol = new Color(0.25f, 0.25f, 0.25f);

                _oscTrace = Mathf.Clamp(_oscTrace, 0, nCh);
                _lissXCh = nCh == 2 ? 0 : Mathf.Clamp(_lissXCh, 0, nCh - 1);
                _lissYCh = nCh == 2 ? 1 : Mathf.Clamp(_lissYCh,    0, nCh - 1);
                _oscChannel = Mathf.Clamp(_oscChannel,  0, nCh - 1);

                var chNames = ((ShowOscilloscope || ShowLissajous) && nCh > 1) ? GetChannelNames(nCh) : null;

                Rect lissRect = default, oscRect = default;

                EditorGUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();

                bool stack = ShowLissajous && ShowOscilloscope && EditorGUIUtility.currentViewWidth < 365f;
                if (ShowLissajous)
                {
                    EditorGUILayout.BeginVertical(GUILayout.Width(size));
                    EditorGUILayout.LabelField("Lissajous", EditorStyles.boldLabel, GUILayout.Width(size));
                    lissRect       = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
                    _lissajousZoom = GUILayout.HorizontalSlider(_lissajousZoom, 1f, 20f, GUILayout.Height(16f));
                    if (nCh == 1) EditorGUILayout.LabelField("Mono (X = Y)", EditorStyles.miniLabel, GUILayout.Width(size));
                    if (nCh == 2) EditorGUILayout.LabelField("X = L, Y = R", EditorStyles.miniLabel, GUILayout.Width(size));
                    if (nCh > 2)
                    {
                        EditorGUILayout.LabelField("X", EditorStyles.miniLabel, GUILayout.Width(size));
                        _lissXCh = EditorGUILayout.Popup(_lissXCh, chNames, GUILayout.Width(size));
                        EditorGUILayout.LabelField("Y", EditorStyles.miniLabel, GUILayout.Width(size));
                        _lissYCh = EditorGUILayout.Popup(_lissYCh, chNames, GUILayout.Width(size));
                    }
                    EditorGUILayout.EndVertical();
                }

                if (stack)
                {
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                }
                else if (ShowLissajous && ShowOscilloscope) GUILayout.Space(10f);

                // Oscilloscope column: [square + zoom] | [trig ch to the right]
                if (ShowOscilloscope)
                {
                    EditorGUILayout.BeginHorizontal();

                    EditorGUILayout.BeginVertical(GUILayout.Width(size));
                    EditorGUILayout.LabelField("Oscilloscope", EditorStyles.boldLabel, GUILayout.Width(size));
                    oscRect  = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
                    _oscZoom = GUILayout.HorizontalSlider(_oscZoom, 1f, 20f, GUILayout.Height(16f));
                    EditorGUILayout.EndVertical();

                    if (chNames != null)
                    {
                        GUILayout.Space(6f);
                        EditorGUILayout.BeginVertical(GUILayout.Width(trigW));
                        EditorGUILayout.LabelField("Trace", EditorStyles.miniLabel, GUILayout.Width(trigW));
                        _oscTrace = EditorGUILayout.Popup(_oscTrace, _traceNames, GUILayout.Width(trigW));
                        EditorGUILayout.LabelField("Trigger", EditorStyles.miniLabel, GUILayout.Width(trigW));
                        _oscChannel = EditorGUILayout.Popup(_oscChannel, chNames, GUILayout.Width(trigW));
                        EditorGUILayout.LabelField("Frames", EditorStyles.miniLabel, GUILayout.Width(trigW));
                        _oscFrames.Value = EditorGUILayout.IntPopup(_oscFrames.Value, ScopeFrameLabels, ScopeFrameSizes, GUILayout.Width(trigW));
                        EditorGUILayout.EndVertical();
                    }

                    EditorGUILayout.EndHorizontal();
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();

                if (ShowLissajous && isRepaint)
                {
                    EditorGUI.DrawRect(lissRect, BgCol);
                    var cx    = lissRect.x + lissRect.width  * 0.5f;
                    var cy    = lissRect.y + lissRect.height * 0.5f;
                    EditorGUI.DrawRect(new Rect(lissRect.x, cy, lissRect.width, 1), crossCol);
                    EditorGUI.DrawRect(new Rect(cx, lissRect.y, 1, lissRect.height), crossCol);
                    var halfW = lissRect.width  * 0.5f;
                    var halfH = lissRect.height * 0.5f;
                    if (framesInBuf > 1)
                    {
                        if (_lissPoints == null || _lissPoints.Length != framesInBuf)
                        {
                            _lissPoints = new Vector3[framesInBuf];
                        }
                        for (int f = 0; f < framesInBuf; f++)
                        {
                            int baseIdx = f * nCh;
                            float xVal = buffer[baseIdx + _lissXCh];
                            float yVal = buffer[baseIdx + _lissYCh];
                            _lissPoints[f] = new Vector3(
                                Mathf.Clamp(cx + xVal * halfW * _lissajousZoom, lissRect.xMin, lissRect.xMax),
                                Mathf.Clamp(cy - yVal * halfH * _lissajousZoom, lissRect.yMin, lissRect.yMax));
                        }
                        Handles.BeginGUI();
                        Handles.color = new Color(1f, 0.75f, 0.1f);
                        Handles.DrawPolyLine(_lissPoints);
                        Handles.EndGUI();
                    }
                }

                if (ShowOscilloscope && isRepaint)
                {
                    EditorGUI.DrawRect(oscRect, BgCol);
                    var cx = oscRect.x + oscRect.width  * 0.5f;
                    var cy = oscRect.y + oscRect.height * 0.5f;
                    EditorGUI.DrawRect(new Rect(oscRect.x, cy, oscRect.width, 1), crossCol);
                    EditorGUI.DrawRect(new Rect(cx, oscRect.y, 1, oscRect.height), crossCol);

                    // Find trigger: most recent rising zero-crossing in the search window
                    var triggerPos = (_oscWritePos - oscDisplay + OscBufSize) % OscBufSize;
                    var maxSearch  = _oscFilled - oscDisplay;
                    for (int k = 1; k < maxSearch; k++)
                    {
                        var i0 = (_oscWritePos - oscDisplay - k - 1 + 2 * OscBufSize) % OscBufSize;
                        var i1 = (_oscWritePos - oscDisplay - k     + 2 * OscBufSize) % OscBufSize;
                        if (_oscBuffer[_oscChannel][i0] < 0f && _oscBuffer[_oscChannel][i1] >= 0f)
                        {
                            triggerPos = i1;
                            break;
                        }
                    }

                    if (_oscPoints == null || _oscPoints.Length != oscDisplay)
                    {
                        _oscPoints = new Vector3[oscDisplay];
                    }

                    var segW = oscRect.width / oscDisplay;
                    var halfOscH = oscRect.height * 0.5f;
                    Handles.BeginGUI();
                    for (int c = 0; c < nCh; c++)
                    {
                        if (_oscTrace != 0 && c != _oscTrace - 1) continue;
                        Handles.color = ChannelColor(c, nCh);
                        var chBuf = _oscBuffer[c];
                        for (int i = 0; i < oscDisplay; i++)
                        {
                            var idx = (triggerPos + i) % OscBufSize;
                            float s = Mathf.Clamp(chBuf[idx] * _oscZoom, -1f, 1f);
                            _oscPoints[i] = new Vector3(oscRect.x + i * segW, cy - s * halfOscH);
                        }
                        Handles.DrawPolyLine(_oscPoints);
                    }
                    Handles.EndGUI();
                }
            }

            // Waveform
            if (ShowWaveform)
            {
                EditorGUILayout.LabelField("Waveform", EditorStyles.boldLabel);
                float totalWaveH = rowH * nCh;

                EditorGUILayout.BeginHorizontal();
                var rect = GUILayoutUtility.GetRect(0, totalWaveH, GUILayout.ExpandWidth(true));
                _waveformZoom = GUILayout.VerticalSlider(
                    _waveformZoom, 20f, 1f,
                    GUILayout.Width(16f), GUILayout.Height(totalWaveH));
                EditorGUILayout.EndHorizontal();

                if (isRepaint)
                {
                    EditorGUI.DrawRect(rect, BgCol);
                    int cols = Mathf.Clamp(Mathf.FloorToInt(rect.width), 1, framesInBuf);
                    float colW = rect.width / cols;
                    float drawW = Mathf.Max(1f, colW);
                    float halfRowH = rowH * 0.5f;

                    for (int c = 0; c < nCh; c++)
                    {
                        var   chCol  = ChannelColor(c, nCh);
                        float rowTop = rect.y + c * rowH;
                        float midY   = rowTop + halfRowH;

                        EditorGUI.DrawRect(new Rect(rect.x, midY, rect.width, 1), DividerCol);

                        for (int col = 0; col < cols; col++)
                        {
                            int startF = (int)((long)col * framesInBuf / cols);
                            int endF   = (int)((long)(col + 1) * framesInBuf / cols);
                            if (endF <= startF) endF = startF + 1;

                            float minS = 0f;
                            float maxS = 0f;
                            for (int f = startF; f < endF; f++)
                            {
                                float s = buffer[f * nCh + c] * _waveformZoom;
                                if (s < minS) minS = s;
                                if (s > maxS) maxS = s;
                            }
                            minS = Mathf.Clamp(minS, -1f, 1f);
                            maxS = Mathf.Clamp(maxS, -1f, 1f);

                            float topY = midY - maxS * halfRowH;
                            float botY = midY - minS * halfRowH;
                            float barH = Mathf.Max(1f, botY - topY);
                            EditorGUI.DrawRect(new Rect(rect.x + col * colW, topY, drawW, barH), chCol);
                        }

                        string chLabel = ChannelShortLabel(c, nCh);
                        GUI.Label(new Rect(rect.x + 4, rowTop + 2, 32, 16), chLabel, ChannelLabelStyle(chCol));
                    }

                    // Bottom divider after last channel
                    EditorGUI.DrawRect(new Rect(rect.x, rect.y + totalWaveH, rect.width, 1), DividerCol);
                }
            }

            if (ShowSpectrum || ShowSpectrogram)
            {
                if (ShowWaveform || ShowLissajous || ShowOscilloscope)
                {
                    GUILayout.Space(8f);
                    var divider = EditorGUILayout.GetControlRect(false, 1f);
                    if (isRepaint) EditorGUI.DrawRect(divider, DividerCol);
                    GUILayout.Space(4f);
                }

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Max frequency", GUILayout.Width(96));
                float newMaxHz = GUILayout.HorizontalSlider(_displayMaxHz, binHz, nyquist, GUILayout.ExpandWidth(true));
                if (!Mathf.Approximately(newMaxHz, _displayMaxHz))
                {
                    _displayMaxHz = newMaxHz;
                    displayBins   = VisibleBinCount(_displayMaxHz, binHz, numBins);
                }
                if (!Mathf.Approximately(_displayMaxHz, _cachedFreqValue))
                {
                    _cachedFreqValue = _displayMaxHz;
                    _cachedFreqLabel = _displayMaxHz >= 1000f
                        ? $"{_displayMaxHz / 1000f:0.#} kHz"
                        : $"{_displayMaxHz:0} Hz";
                }
                EditorGUILayout.LabelField(_cachedFreqLabel, GUILayout.Width(52));
                EditorGUILayout.EndHorizontal();
            }

            // Compute shared FFT once per Repaint when either Spectrum or Spectrogram is enabled.
            float[][] sharedSpectra = null;
            if (isRepaint && (ShowSpectrum || ShowSpectrogram))
            {
                EnsureFftCaches(fftSize, nCh);
                FillFftCaches(buffer, _fftCaches, fftSize);
                if (_sharedSpectra == null || _sharedSpectra.Length != nCh)
                {
                    _sharedSpectra = new float[nCh][];
                }
                for (int c = 0; c < nCh; c++)
                {
                    var spec = FFTUtils.CalculateSpectrum(_fftCaches[c]);
                    if (_sharedSpectra[c] == null || _sharedSpectra[c].Length != spec.Length)
                    {
                        _sharedSpectra[c] = new float[spec.Length];
                    }
                    Array.Copy(spec, _sharedSpectra[c], spec.Length);
                }
                sharedSpectra = _sharedSpectra;
            }

            // Spectrum
            if (ShowSpectrum)
            {
                EditorGUILayout.LabelField("Spectrum", EditorStyles.boldLabel);
                const float labelH = 18f;
                float totalSpecH   = rowH * nCh;

                EditorGUILayout.BeginHorizontal();
                var rect = GUILayoutUtility.GetRect(0, totalSpecH + labelH, GUILayout.ExpandWidth(true));
                _spectrumDbRange = GUILayout.VerticalSlider(
                    _spectrumDbRange, 140f, 20f,
                    GUILayout.Width(16f), GUILayout.Height(totalSpecH + labelH));
                EditorGUILayout.EndHorizontal();

                var displayRect = new Rect(rect.x, rect.y, rect.width, totalSpecH);
                var labelRow    = new Rect(rect.x, rect.y + totalSpecH, rect.width, labelH);

                var raw0 = sharedSpectra != null ? sharedSpectra[0] : null;
                if (isRepaint && raw0 != null && raw0.Length > 0)
                {
                    int bins = Mathf.Min(displayBins, raw0.Length);
                    EditorGUI.DrawRect(displayRect, BgCol);

                    float barW = displayRect.width / bins;

                    // dB grid lines and bars for each channel
                    for (int c = 0; c < nCh; c++)
                    {
                        DrawDbGrid(displayRect, c * rowH, rowH, _spectrumDbRange);
                    }

                    for (int c = 0; c < nCh; c++)
                    {
                        var   chCol = ChannelColor(c, nCh);
                        float botY  = displayRect.y + (c + 1) * rowH;
                        var   raw   = sharedSpectra[c];
                        if (raw == null) continue;

                        for (int i = 0; i < bins && i < raw.Length; i++)
                        {
                            float bh = DbToHeight(raw[i], _spectrumDbRange, rowH);
                            EditorGUI.DrawRect(
                                new Rect(displayRect.x + i * barW, botY - bh, Mathf.Max(1f, barW), bh), chCol);
                        }

                        // Divider below this row
                        EditorGUI.DrawRect(
                            new Rect(displayRect.x, displayRect.y + (c + 1) * rowH, displayRect.width, 1), DividerCol);

                        // Channel label (top-left of each row)
                        string chLabel = ChannelShortLabel(c, nCh);
                        GUI.Label(new Rect(displayRect.x + 4, displayRect.y + c * rowH + 2, 32, 16), chLabel, ChannelLabelStyle(chCol));

                        // dB range labels (top-right and floor-right of each row)
                        var dbStyle  = DbRangeStyle();
                        float dbW    = displayRect.width - 2f;
                        float rowTop = displayRect.y + c * rowH;
                        int dbFloorInt = (int)_spectrumDbRange;
                        if (dbFloorInt != _cachedDbFloor)
                        {
                            _cachedDbFloor = dbFloorInt;
                            _cachedDbFloorLabel = $"\u2212{dbFloorInt} dB";
                        }
                        GUI.Label(new Rect(displayRect.x, rowTop + 1,          dbW, 11), "0 dB",              dbStyle);
                        GUI.Label(new Rect(displayRect.x, rowTop + rowH - 11,  dbW, 11), _cachedDbFloorLabel, dbStyle);
                    }

                    // Frequency labels below the display
                    DrawSpectrumFreqLabels(labelRow, bins, binHz);
                }
            }

            // Spectrogram
            if (ShowSpectrogram)
            {
                EditorGUILayout.LabelField("Spectrogram", EditorStyles.boldLabel);
                const float sgH    = 80f;
                const float labelH = 18f;
                float totalSgH     = sgH * nCh;

                EditorGUILayout.BeginHorizontal();
                var sgRect = GUILayoutUtility.GetRect(0, totalSgH + labelH, GUILayout.ExpandWidth(true));
                _spectrogramDbRange = GUILayout.VerticalSlider(
                    _spectrogramDbRange, 140f, 20f,
                    GUILayout.Width(16f), GUILayout.Height(totalSgH + labelH));
                EditorGUILayout.EndHorizontal();

                var displayRect = new Rect(sgRect.x, sgRect.y, sgRect.width, totalSgH);
                var labelRow    = new Rect(sgRect.x, sgRect.y + totalSgH, sgRect.width, labelH);

                var raw0 = sharedSpectra != null ? sharedSpectra[0] : null;
                if (isRepaint && raw0 != null && raw0.Length > 0)
                {
                    int actualBins = raw0.Length;
                    int maxBin     = Mathf.Clamp(displayBins, 1, actualBins);

                    // Rebuild textures when bin count or channel count changes
                    if (_spectrogramTextures == null || _spectrogramTextures.Length != nCh || _spectrogramBinCount != actualBins)
                    {
                        _spectrogramBinCount = actualBins;
                        if (_spectrogramTextures != null)
                        {
                            foreach (var tex in _spectrogramTextures)
                                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                        }
                        _spectrogramTextures = new Texture2D[nCh];
                        _spectrogramPix      = new Color32[nCh][];
                        for (int c = 0; c < nCh; c++)
                        {
                            _spectrogramTextures[c] = new Texture2D(SpectrogramWidth, SpectrogramTexHeight, TextureFormat.RGB24, false)
                                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                            _spectrogramPix[c] = new Color32[SpectrogramWidth * SpectrogramTexHeight];
                            _spectrogramTextures[c].SetPixels32(_spectrogramPix[c]);
                            _spectrogramTextures[c].Apply();
                        }
                        _sgBinForRow = null; // force bin-map rebuild
                    }

                    // Rebuild log-frequency bin map when maxBin (Hz zoom) changes
                    if (_sgBinForRow == null || _cachedMaxBin != maxBin)
                    {
                        _cachedMaxBin = maxBin;
                        _sgBinForRow  = BuildLogBinMap(actualBins, maxBin, SpectrogramTexHeight);
                        // Clear all textures so old data (different scale) is not shown
                        for (int c = 0; c < nCh; c++)
                        {
                            Array.Clear(_spectrogramPix[c], 0, _spectrogramPix[c].Length);
                            _spectrogramTextures[c].SetPixels32(_spectrogramPix[c]);
                            _spectrogramTextures[c].Apply();
                        }
                    }

                    _spectrogramFrameCounter++;
                    if (_spectrogramFrameCounter >= SpectrogramUpdateRate)
                    {
                        _spectrogramFrameCounter = 0;
                        ScrollAndWriteSpectrogram(sharedSpectra, actualBins);
                    }

                    EditorGUI.DrawRect(displayRect, BgCol);

                    for (int c = 0; c < nCh; c++)
                    {
                        float rowTop = displayRect.y + c * sgH;
                        GUI.DrawTexture(new Rect(displayRect.x, rowTop, displayRect.width, sgH),
                            _spectrogramTextures[c], ScaleMode.StretchToFill, false);

                        if (c < nCh - 1)
                            EditorGUI.DrawRect(new Rect(displayRect.x, rowTop + sgH, displayRect.width, 1), DividerCol);

                        // Channel label (top-left of each row)
                        string chLabel = ChannelShortLabel(c, nCh);
                        GUI.Label(new Rect(displayRect.x + 4, rowTop + 2, 32, 16), chLabel, ChannelLabelStyle(ChannelColor(c, nCh)));
                    }

                    // Frequency labels on right side of each channel row
                    DrawSpectrogramFreqLabels(displayRect, sgH, maxBin, binHz, nCh);

                    // Bottom label: time direction
                    GUI.Label(labelRow, "History  \u2190", TimeStyle());
                    GUI.Label(new Rect(labelRow.xMax - 36, labelRow.y, 36, labelRow.height), "Now", TimeStyle());
                }
            }

        }

        /// <summary>Release spectrogram textures. Call from the editor's OnDisable.</summary>
        public void Dispose()
        {
            if (_spectrogramTextures != null)
            {
                foreach (var tex in _spectrogramTextures)
                    if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                _spectrogramTextures = null;
            }
            _spectrogramPix = null;
        }

        #endregion

        #region Internal helpers

        internal static string OutputLabel(int index, int count) =>
            count == 1 ? "0 - Mono" : count == 2 ? (index == 0 ? "0 - L" : "1 - R") : $"{index} - Ch {index + 1}";

        private string[] GetChannelNames(int nCh)
        {
            if (_cachedChannelNames != null && _cachedChannelNames.Length == nCh)
            {
                return _cachedChannelNames;
            }
            var names = new string[nCh];
            for (var i = 0; i < nCh; i++)
            {
                names[i] = OutputLabel(i, nCh);
            }
            _traceNames = new string[nCh + 1];
            _traceNames[0] = "All";
            Array.Copy(names, 0, _traceNames, 1, nCh);
            _cachedChannelNames = names;
            return names;
        }

        private void EnsureOscBuffer(int nCh)
        {
            if (_oscBuffer != null && _oscBuffer.Length == nCh && _oscBuffer[0].Length == OscBufSize) return;
            _oscBuffer = new float[nCh][];
            for (var c = 0; c < nCh; c++) _oscBuffer[c] = new float[OscBufSize];
            _oscWritePos = 0;
        }

        private void EnsureFftCaches(int size, int nCh)
        {
            if (_fftCaches == null || _fftCaches.Length != nCh || _fftCaches[0] == null || _fftCaches[0].Length != size)
            {
                _fftCaches = new float[nCh][];
                for (int c = 0; c < nCh; c++)
                    _fftCaches[c] = new float[size];
            }
        }

        // Include DC and the bin at the upper limit, as in AudioDisplay.
        internal static int VisibleBinCount(float maxHz, float binHz, int bins)
            => bins < 2 || binHz <= 0f || maxHz <= 0f ? bins :
                Mathf.Clamp(1 + Mathf.FloorToInt(maxHz / binHz), 2, bins);

        internal static void FillFftCaches(float[] buffer, float[][] channels, int fftSize)
        {
            int stride = channels.Length;
            int start = (buffer.Length / stride - fftSize) * stride;
            for (int c = 0; c < stride; c++)
                for (int i = 0; i < fftSize; i++)
                    channels[c][i] = buffer[start + i * stride + c];
        }

        /// <summary>
        /// Scrolls all spectrogram textures one pixel to the left and writes the new rightmost column
        /// from <paramref name="colData"/> (one float[] per channel, indexed by FFT bin).
        /// </summary>
        private void ScrollAndWriteSpectrogram(float[][] colData, int numBins)
        {
            int nCh = colData.Length;

            // Shift all rows left by one pixel for every channel
            for (int c = 0; c < nCh; c++)
            {
                var pix = _spectrogramPix[c];
                for (int row = 0; row < SpectrogramTexHeight; row++)
                {
                    int rowBase = row * SpectrogramWidth;
                    Array.Copy(pix, rowBase + 1, pix, rowBase, SpectrogramWidth - 1);
                }
            }

            int newCol = SpectrogramWidth - 1;
            for (int row = 0; row < SpectrogramTexHeight; row++)
            {
                int bin = _sgBinForRow[row];
                for (int c = 0; c < nCh; c++)
                {
                    float m = (colData[c] != null && bin < colData[c].Length) ? colData[c][bin] : 0f;
                    _spectrogramPix[c][row * SpectrogramWidth + newCol] = HeatColor(DbToNorm(m, _spectrogramDbRange));
                }
            }

            for (int c = 0; c < nCh; c++)
            {
                _spectrogramTextures[c].SetPixels32(_spectrogramPix[c]);
                _spectrogramTextures[c].Apply();
            }
        }

        /// <summary>
        /// Builds a lookup table mapping each texture row (0 = bottom / low freq,
        /// SpectrogramTexHeight-1 = top / high freq) to a FFT bin index using a log-frequency scale.
        /// </summary>
        private static int[] BuildLogBinMap(int numBins, int maxBin, int texHeight)
        {
            var map = new int[texHeight];
            for (int r = 0; r < texHeight; r++)
            {
                float t   = (float)r / (texHeight - 1);           // 0 = bottom, 1 = top
                // Exponential: bin grows from 0 at bottom to maxBin-1 at top
                int   bin = Mathf.RoundToInt(Mathf.Pow(Mathf.Max(2f, maxBin), t) - 1);
                map[r] = Mathf.Clamp(bin, 0, numBins - 1);
            }
            return map;
        }

        #region Drawing helpers

        /// <summary>
        /// Draws horizontal dB grid lines inside one channel row of the spectrum.
        /// <paramref name="rowOffset"/> is the Y offset of this row within <paramref name="rect"/>.
        /// </summary>
        private static void DrawDbGrid(Rect rect, float rowOffset, float rowH, float dbRange)
        {
            var gridCol = new Color(0.22f, 0.22f, 0.22f);
            var style   = DbGridStyle();

            int labelIdx = 0;
            for (float db = -20f; db > -dbRange + 1f; db -= 20f, labelIdx++)
            {
                float t = (db + dbRange) / dbRange;                          // 0=floor, 1=0dB
                float y = rect.y + rowOffset + rowH * (1f - t);
                EditorGUI.DrawRect(new Rect(rect.x, y, rect.width, 1f), gridCol);
                if (y - rect.y - rowOffset < 26f) continue;
                string lbl = labelIdx < s_dbGridLabels.Length ? s_dbGridLabels[labelIdx] : $"{(int)db}";
                GUI.Label(new Rect(rect.x + 2f, y - 10f, 38f, 11f), lbl, style);
            }
        }

        /// <summary>Draws Hz tick marks and labels below the spectrum display.</summary>
        private static void DrawSpectrumFreqLabels(Rect labelRect, int displayBins, float binHz)
        {
            if (displayBins <= 0 || binHz <= 0f) return;

            var style   = SpectrumFreqStyle();
            var tickCol = new Color(0.40f, 0.40f, 0.40f);
            float maxHz = displayBins * binHz;

            float nextLabel = labelRect.x;
            for (int i = 0; i < s_spectrumNiceHz.Length; i++)
            {
                float f = s_spectrumNiceHz[i];
                if (f < binHz) continue;
                if (f > maxHz) break;
                float x = labelRect.x + (f / binHz / displayBins) * labelRect.width;
                EditorGUI.DrawRect(new Rect(x, labelRect.y, 1f, 4f), tickCol);
                float left = Mathf.Clamp(x - 15f, labelRect.x, labelRect.xMax - 30f);
                if (left < nextLabel) continue;
                nextLabel = left + 31f;
                GUI.Label(new Rect(left, labelRect.y + 3f, 30f, 14f), s_spectrumNiceLabels[i], style);
            }
        }

        /// <summary>
        /// Draws Hz labels on the right edge of each spectrogram channel row,
        /// positioned according to the same log-frequency mapping used by the texture.
        /// </summary>
        private static void DrawSpectrogramFreqLabels(Rect displayRect, float chRowH, int maxBin, float binHz, int nCh)
        {
            if (maxBin <= 0 || binHz <= 0f) return;

            float maxHz = maxBin * binHz;
            float minHz = binHz;   // skip DC (bin 0)
            if (maxHz <= minHz) return;

            var style   = SpectrogramFreqStyle();
            var tickCol = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            float logSpan = Mathf.Log(maxHz / minHz);

            for (int ch = 0; ch < nCh; ch++)
            {
                float rowTop = displayRect.y + ch * chRowH;

                float previousY = rowTop + chRowH + 7f;
                for (int i = 0; i < s_spectrogramNiceHz.Length; i++)
                {
                    float f = s_spectrogramNiceHz[i];
                    if (f < minHz || f > maxHz) continue;

                    // Log-map frequency to texture row [0, SpectrogramTexHeight-1]
                    float t      = Mathf.Log(f / minHz) / logSpan;       // 0=bottom, 1=top
                    float texRow = t * (SpectrogramTexHeight - 1);
                    // Texture row 0 = bottom of GUI rect (y = rowTop + chRowH)
                    float guiY   = rowTop + chRowH - (texRow / SpectrogramTexHeight) * chRowH;

                    // Tick on right edge
                    float tickX = displayRect.x + displayRect.width - 6f;
                    EditorGUI.DrawRect(new Rect(tickX, guiY, 6f, 1f), tickCol);

                    if (guiY < rowTop + 6f || previousY - guiY < 14f) continue;
                    previousY = guiY;
                    GUI.Label(new Rect(tickX - 34f, guiY - 6f, 32f, 13f), s_spectrogramNiceLabels[i], style);
                }
            }
        }

        #endregion

        #region Math helpers

        /// <summary>Converts a linear FFT magnitude to a normalised [0,1] bar height using dB scale.</summary>
        private static float DbToHeight(float magnitude, float dbRange, float rowH)
            => DbToNorm(magnitude, dbRange) * rowH;

        /// <summary>Maps a linear magnitude to [0,1] within the given dB window.</summary>
        private static float DbToNorm(float magnitude, float dbRange)
        {
            float db = magnitude > 1e-10f ? 20f * Mathf.Log10(magnitude) : -200f;
            return Mathf.Clamp01((db + dbRange) / dbRange);
        }

        /// <summary>
        /// Heat-map colour: black → blue → cyan → green → yellow → orange-red.
        /// A power curve is applied so that moderate amplitudes stay in the cool (blue/cyan)
        /// range and only loud signals reach yellow/orange.
        /// </summary>
        private static Color32 HeatColor(float t)
        {
            t = Mathf.Pow(Mathf.Clamp01(t), 0.5f);  // sqrt: spreads colour across dynamic range
            float r, g, b;
            if (t < 0.25f)
            {
                float f = t * 4f;
                r = 0f; g = 0f; b = f;
            }
            else if (t < 0.5f)
            {
                float f = (t - 0.25f) * 4f;
                r = 0f; g = f; b = 1f;
            }
            else if (t < 0.75f)
            {
                float f = (t - 0.5f) * 4f;
                r = f; g = 1f; b = 1f - f;
            }
            else
            {
                float f = (t - 0.75f) * 4f;
                r = 1f; g = 1f - f * 0.5f; b = 0f;
            }
            return new Color32((byte)(r * 255), (byte)(g * 255), (byte)(b * 255), 255);
        }

        #endregion

        #endregion
    }
}
