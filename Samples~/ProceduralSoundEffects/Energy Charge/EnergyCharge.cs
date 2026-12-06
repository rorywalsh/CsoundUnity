// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Csound.Unity.Samples.EnergyCharge
{
    /// <summary>Controls the amount of stored energy and triggers the Csound discharge instrument.</summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class EnergyCharge : MonoBehaviour
    {
        private const float MinimumPanelWidth = 740f;
        private const float ViewPadding = 12f;
        private const float PanelMargin = 36f;
        private const float TimingRowHeight = 56f;
        private const float ControlsHeight = 480f + TimingRowHeight;
        private const float MinimumDuration = 0.1f;
        private const int PresetColumns = 4;
        private const float PresetGridTop = 511f + TimingRowHeight;
        private const float PresetRowHeight = 34f;
        private const float MinimumDischarge = 0.01f;
        private const float FlashDuration = 0.36f;
        private const int Segments = 16;
        private const int SegmentStride = 41;
        private const int SegmentWidth = 36;
        private const int SegmentHeight = 47;
        private const int MeterWidth = (Segments - 1) * SegmentStride + SegmentWidth;
        private const int TraceWidth = 256;
        private const int TraceHeight = 40;
        private const float TraceInterval = 1f / 25f;
        private const float TraceGain = 2.25f;
        private static readonly Color Background = new Color32(9, 15, 27, 255);
        private static readonly Color Panel = new Color32(17, 26, 43, 255);
        private static readonly Color Track = new Color32(11, 20, 35, 255);
        private static readonly Color Border = new Color32(43, 62, 86, 255);
        private static readonly Color Text = new Color32(238, 246, 255, 255);
        private static readonly Color Muted = new Color32(159, 180, 203, 255);
        private static readonly Color Current = new Color32(104, 243, 244, 255);
        private static readonly Color Full = new Color32(186, 255, 160, 255);
        private static readonly Color DischargeFlash = new Color32(255, 211, 127, 255);

        // String overloads rebuild IMGUI's temporary text on each draw. Reuse the prepared content.
        private static readonly GUIContent TitleLabel = new GUIContent("Energy Charge");
        private static readonly GUIContent InstructionsLabel = new GUIContent("Hold to charge. Release to store. Discharge to fire or Cancel to drain.");
        private static readonly GUIContent ChargeButtonLabel = new GUIContent("Hold to charge");
        private static readonly GUIContent DischargeButtonLabel = new GUIContent("Discharge");
        private static readonly GUIContent CancelButtonLabel = new GUIContent("Cancel");
        private static readonly GUIContent PresetsLabel = new GUIContent("Presets");
        private static readonly GUIContent InitialisingLabel = new GUIContent("Initialising Csound");
        private static readonly GUIContent DrainingLabel = new GUIContent("Draining");
        private static readonly GUIContent FullLabel = new GUIContent("Full");
        private static readonly GUIContent ChargingLabel = new GUIContent("Charging");
        private static readonly GUIContent StoredLabel = new GUIContent("Stored");
        private static readonly GUIContent DischargingLabel = new GUIContent("Discharging");
        private static readonly GUIContent IdleLabel = new GUIContent("Idle");

        [SerializeField, Min(MinimumDuration), Tooltip("Seconds to reach full charge while the charge button is held.")]
        private float _chargeSeconds = 2.8f;
        [SerializeField, Min(MinimumDuration), Tooltip("Seconds to drain from full charge when cancelling.")]
        private float _cancelSeconds = 0.85f;
        [SerializeField, Tooltip("Draw the Game view controls. Press H in the Game view to toggle them while holding the current charge.")]
        private bool _renderInterface = true;

        [SerializeField] private EnergyChargePresetButton _presetButton;

        private CsoundUnity _csound;
        private (CsoundUnityPreset Preset, GUIContent Label)[] _presets = Array.Empty<(CsoundUnityPreset, GUIContent)>();
        private AudioChannelReader _traceReader;
        private Texture2D _meterTexture;
        private Texture2D _traceTexture;
        private readonly float[] _traceSamples = new float[4096];
        private readonly Color32[] _tracePixels = new Color32[TraceWidth * TraceHeight];
        private float _nextTraceUpdate;
        private bool _hasTrace;
        private int _chargeControl;
        private bool _charging;
        private bool _draining;
        private float _charge;
        private float _sentCharge = float.NaN;
        private float _sentCharging = float.NaN;
        private bool _notifyingMacroChange;
        private readonly (GUIContent Label, MacroControl Control)[] _macros =
        {
            (new GUIContent("Weight"), new MacroControl(
                ("chargePitch", -24f), ("chargeLevel", 0.18f))),
            (new GUIContent("Sweep"), new MacroControl(("chargeRise", 0.75f))),
            (new GUIContent("Heat"), new MacroControl(
                ("chargeDrive", 0.4f), ("coilResonance", 0.25f), ("coilPulseWidth", -12f))),
            (new GUIContent("Movement"), new MacroControl(
                ("coilJitter", 45f), ("coilJitterRate", 3f), ("holdRipple", 0.36f))),
            (new GUIContent("Complexity"), new MacroControl(
                ("coil2Level", 0.25f), ("coil2Detune", 8f))),
            (new GUIContent("Electricity"), new MacroControl(
                ("humLevel", 0.4f), ("sparkLevel", 0.5f), ("sparkRate", 30f), ("sparkTone", 0.35f))),
            (new GUIContent("Blast"), new MacroControl(
                ("dischargeLevel", 0.2f), ("dischargeMs", 200f), ("dischargePitch", -7f), ("dischargeSnap", 0.35f)))
        };
        private int _displayedPercent = -1;
        private readonly GUIContent _percentLabel = new GUIContent();
        private (float Seconds, GUIContent Label) _chargeDurationLabel = (float.NaN, new GUIContent());
        private (float Seconds, GUIContent Label) _cancelDurationLabel = (float.NaN, new GUIContent());
        private float _lastDischarge = float.NegativeInfinity;
        private float _dischargedCharge;
        private GUIStyle _title;
        private GUIStyle _label;
        private GUIStyle _readout;
        private GUIStyle _button;

        private void Awake()
        {
#if UNITY_ASSERTIONS
            // A second macro writing the same channel would look like an external edit.
            var targets = new HashSet<string>();
            foreach (var macro in _macros) macro.Control.AssertUniqueTargets(targets);
#endif
            _csound = GetComponent<CsoundUnity>();
            _traceReader = _csound.GetAudioChannelReader("main_out_0");
            _meterTexture = BuildMeterTexture();
            _traceTexture = CreateTexture(TraceWidth, TraceHeight, FilterMode.Bilinear);
        }

        private void OnEnable()
        {
            InvalidateSentChannels();
            _csound.OnCsoundInitialized += OnCsoundInitialized;
            FindPresets();
            _csound.OnChannelsUpdated += OnChannelsUpdated;
        }

        private void Update()
        {
            if (!_csound.IsInitialized || !_csound.HasCompiled)
            {
                _hasTrace = false;
                return;
            }

            if (!_renderInterface)
            {
                _charging = false;
                _draining = false;
            }
            else
            {
                var delta = Time.unscaledDeltaTime;
                if (_charging) _charge = Mathf.MoveTowards(_charge, 1f, delta / Mathf.Max(MinimumDuration, _chargeSeconds));
                if (_draining)
                {
                    _charge = Mathf.MoveTowards(_charge, 0f, delta / Mathf.Max(MinimumDuration, _cancelSeconds));
                    _draining = _charge > 0f;
                }
            }

            SendChargeChannels();
            if (_renderInterface) UpdateTrace();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) _charging = false;
        }

        private void OnDisable()
        {
            _charging = false;
            _draining = false;
            _charge = 0f;
            _lastDischarge = float.NegativeInfinity;
            _hasTrace = false;
            if (!_csound) return;
            _csound.OnCsoundInitialized -= OnCsoundInitialized;
            _csound.OnChannelsUpdated -= OnChannelsUpdated;
            if (_csound.IsInitialized && _csound.HasCompiled) SendChargeChannels();
            InvalidateSentChannels();
        }

        private void OnDestroy()
        {
            Destroy(_meterTexture);
            Destroy(_traceTexture);
        }

        private void InvalidateSentChannels()
        {
            _sentCharge = float.NaN;
            _sentCharging = float.NaN;
            ResetMacros();
        }

        private void OnCsoundInitialized()
        {
            InvalidateSentChannels();
            FindPresets();
        }

        private void FindPresets()
        {
            var presets = Array.FindAll(Resources.LoadAll<CsoundUnityPreset>("Presets"),
                preset => preset.csoundFileName == _csound.csoundFileName);
            Array.Sort(presets, (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.presetName, right.presetName));
            _presets = Array.ConvertAll(presets, preset => (preset, new GUIContent(preset.presetName)));
        }

        private void OnChannelsUpdated()
        {
            if (!_notifyingMacroChange) ResetMacros();
        }

        private void ResetMacros()
        {
            foreach (var macro in _macros) macro.Control.ResetFromChannels(_csound);
        }

        private void SendChargeChannels()
        {
            if (_sentCharge != _charge)
            {
                _csound.SetChannel("charge", _charge);
                _sentCharge = _charge;
            }

            var charging = _charging && _charge < 1f ? 1f : 0f;
            if (_sentCharging != charging)
            {
                _csound.SetChannel("charging", charging);
                _sentCharging = charging;
            }
        }

        private void Discharge()
        {
            _dischargedCharge = _charge;
            _lastDischarge = Time.unscaledTime;
            _charging = false;
            _draining = false;
            _csound.SendScoreEvent(FormattableString.Invariant($"i 2 0 0.1 {_dischargedCharge:F4}"));
            _charge = 0f;
            SendChargeChannels();
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.H)
            {
                _renderInterface = !_renderInterface;
                input.Use();
            }

            if (!_renderInterface)
            {
                if (_chargeControl != 0 && GUIUtility.hotControl == _chargeControl) GUIUtility.hotControl = 0;
                return;
            }

            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = Muted } };
                _readout = new GUIStyle(_title) { alignment = TextAnchor.MiddleRight, fontSize = 36, normal = { textColor = Current } };
                _button = new GUIStyle(GUIStyle.none)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 19, fontStyle = FontStyle.Bold,
                    normal = { textColor = Text }, hover = { textColor = Text }, active = { textColor = Text }
                };
            }

            var presetRows = (_presets.Length + PresetColumns - 1) / PresetColumns;
            var panelHeight = _presetButton && presetRows > 0
                ? PresetGridTop + presetRows * PresetRowHeight + 18f
                : ControlsHeight;
            var scale = Mathf.Min(Screen.width / (MinimumPanelWidth + 2f * ViewPadding),
                Screen.height / (panelHeight + 2f * ViewPadding));
            if (scale <= 0f) return;

            // Expand the layout in landscape while keeping text and pointer coordinates uniformly scaled.
            var panelWidth = Screen.width / scale - 2f * ViewPadding;
            var offset = new Vector2(ViewPadding * scale, (Screen.height - panelHeight * scale) * 0.5f);
            var pointer = (Event.current.mousePosition - offset) / scale;
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));

            var ready = _csound.IsInitialized && _csound.HasCompiled;
            const float buttonGap = 12f;
            var buttonWidth = panelWidth - 2f * (PanelMargin + buttonGap);
            var chargeButton = new Rect(PanelMargin, 331f, buttonWidth * 0.48f, 49f);
            var dischargeButton = new Rect(chargeButton.xMax + buttonGap, chargeButton.y, buttonWidth * 0.27f, chargeButton.height);
            var cancelButton = new Rect(dischargeButton.xMax + buttonGap, chargeButton.y, buttonWidth * 0.25f, chargeButton.height);
            HandleCharge(chargeButton, pointer, ready);
            var flash = Mathf.Clamp01(1f - (Time.unscaledTime - _lastDischarge) / FlashDuration);
            var colour = Color.Lerp(Color.Lerp(Current, Full, _charge * _charge), DischargeFlash, flash);

            Fill(new Rect(-offset.x / scale, -offset.y / scale, Screen.width / scale, Screen.height / scale), Background);
            Fill(new Rect(0f, 0f, panelWidth, panelHeight), Border);
            Fill(new Rect(1f, 1f, panelWidth - 2f, panelHeight - 2f), Panel);
            Fill(new Rect(1f, 1f, panelWidth - 2f, 3f), colour);
            GUI.Label(new Rect(34f, 21f, panelWidth - 2f * PanelMargin, 62f), TitleLabel, _title);
            GUI.Label(new Rect(PanelMargin, 87f, panelWidth - 2f * PanelMargin, 26f), InstructionsLabel, _label);
            DrawMeter(panelWidth, ready, flash, colour);

            DrawButton(chargeButton, ChargeButtonLabel, pointer, ready, true, _charging);
            if (DrawButton(dischargeButton, DischargeButtonLabel, pointer, ready && _charge >= MinimumDischarge))
            {
                Discharge();
            }
            if (DrawButton(cancelButton, CancelButtonLabel, pointer, ready && _charge > 0f && !_draining))
            {
                _charging = false;
                _draining = true;
            }
            DrawTimings(panelWidth);
            DrawMacros(panelWidth, ready);
            DrawPresets(panelWidth, ready);
            GUI.matrix = previousMatrix;
        }

        private void DrawTimings(float panelWidth)
        {
            const float gap = 24f;
            var width = (panelWidth - 2f * PanelMargin - gap) * 0.5f;
            DrawDurationSlider(PanelMargin, width, "Charge time", 10f, ref _chargeSeconds, ref _chargeDurationLabel);
            DrawDurationSlider(PanelMargin + width + gap, width, "Cancel time", 5f, ref _cancelSeconds, ref _cancelDurationLabel);
        }

        private void DrawDurationSlider(float x, float width, string label, float maximum,
            ref float seconds, ref (float Seconds, GUIContent Label) readout)
        {
            // Keep any longer duration already set in the Inspector available in the Game view.
            var duration = Mathf.Max(MinimumDuration, seconds);
            var position = GUI.HorizontalSlider(new Rect(x, 423f, width, 20f), duration,
                MinimumDuration, Mathf.Max(maximum, duration));
            if (position != duration)
            {
                duration = Mathf.Round(position * 20f) / 20f;
                seconds = duration;
            }

            if (readout.Seconds != duration)
            {
                readout.Seconds = duration;
                readout.Label.text = $"{label} · {duration:0.00} s";
            }
            GUI.Label(new Rect(x, 391f, width, 26f), readout.Label, _label);
        }

        private void DrawMacros(float panelWidth, bool ready)
        {
            const float gap = 10f;
            var width = (panelWidth - 2f * PanelMargin - gap * (_macros.Length - 1)) / _macros.Length;
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            for (var i = 0; i < _macros.Length; i++)
            {
                var (label, macro) = _macros[i];
                var x = PanelMargin + (width + gap) * i;
                GUI.Label(new Rect(x, 405f + TimingRowHeight, width, 26f), label, _label);
                var position = GUI.HorizontalSlider(new Rect(x, 439f + TimingRowHeight, width, 20f), macro.Position, -1f, 1f);
                if (ready && position != macro.Position &&
                    macro.Apply(_csound, position))
                {
                    _notifyingMacroChange = true;
                    try { _csound.NotifyChannelsUpdated(); }
                    finally { _notifyingMacroChange = false; }
                }
                var referenceX = Mathf.Lerp(x, x + width, (macro.ReferencePosition + 1f) * 0.5f);
                Fill(new Rect(referenceX - 1f, 458f + TimingRowHeight, 2f, 5f), Muted);
            }
            GUI.enabled = wasEnabled;
        }

        private void DrawPresets(float panelWidth, bool ready)
        {
            if (!_presetButton || _presets.Length == 0) return;

            const float gap = 8f;
            var contentWidth = panelWidth - 2f * PanelMargin;
            var columnWidth = (contentWidth + gap) / PresetColumns;
            GUI.Label(new Rect(PanelMargin, 479f + TimingRowHeight, contentWidth, 26f), PresetsLabel, _label);
            var enabled = GUI.enabled;
            GUI.enabled = enabled && ready;
            for (var i = 0; i < _presets.Length; i++)
            {
                var (preset, label) = _presets[i];
                var x = PanelMargin + i % PresetColumns * columnWidth;
                var y = PresetGridTop + i / PresetColumns * PresetRowHeight;
                var rect = new Rect(x, y, columnWidth - gap, PresetRowHeight - 5f);
                if (_presetButton.Draw(rect, label, _csound.CurrentPresetName == preset.presetName))
                    _csound.SetPreset(preset);
            }
            GUI.enabled = enabled;
        }

        private void HandleCharge(Rect bounds, Vector2 pointer, bool ready)
        {
            var control = GUIUtility.GetControlID(FocusType.Passive, bounds);
            _chargeControl = control;
            if ((!_charging || !ready) && GUIUtility.hotControl == control)
            {
                _charging = false;
                GUIUtility.hotControl = 0;
            }

            var input = Event.current;
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (!ready || input.button != 0 || !bounds.Contains(pointer)) return;
                    _charging = true;
                    _draining = false;
                    GUIUtility.hotControl = control;
                    input.Use();
                    break;
                case EventType.MouseUp:
                    if (input.button != 0 || GUIUtility.hotControl != control) return;
                    _charging = false;
                    GUIUtility.hotControl = 0;
                    input.Use();
                    break;
                case EventType.Ignore:
                    if (GUIUtility.hotControl != control) return;
                    _charging = false;
                    GUIUtility.hotControl = 0;
                    break;
            }
        }

        private void DrawMeter(float panelWidth, bool ready, float flash, Color colour)
        {
            if (Event.current.type != EventType.Repaint) return;
            var status = !ready ? InitialisingLabel : _draining ? DrainingLabel : _charge >= 1f ? FullLabel
                : _charging ? ChargingLabel : _charge > 0f ? StoredLabel : flash > 0f ? DischargingLabel : IdleLabel;
            GUI.Label(new Rect(36f, 146f, 328f, 32f), status, _label);
            var percent = Mathf.RoundToInt(_charge * 100f);
            if (_displayedPercent != percent)
            {
                _displayedPercent = percent;
                _percentLabel.text = $"{percent}%";
            }
            GUI.Label(new Rect(panelWidth - PanelMargin - 264f, 132f, 264f, 49f), _percentLabel, _readout);
            const float meterPadding = 8f;
            var trackWidth = panelWidth - 2f * PanelMargin;
            var meterX = PanelMargin + meterPadding;
            var meterWidth = trackWidth - 2f * meterPadding;
            Fill(new Rect(PanelMargin, 193f, trackWidth, 116f), Track);

            DrawTexture(new Rect(meterX, 201f, meterWidth, SegmentHeight), _meterTexture, new Rect(0f, 0f, 1f, 0.5f), Color.white);
            if (_charge > 0f)
            {
                var segments = _charge * Segments;
                var complete = Mathf.FloorToInt(segments);
                var fillWidth = Mathf.Min(MeterWidth, complete * SegmentStride + 1f + (segments - complete) * (SegmentWidth - 2));
                var fillFraction = fillWidth / MeterWidth;
                DrawTexture(new Rect(meterX, 201f, meterWidth * fillFraction, SegmentHeight), _meterTexture,
                    new Rect(0f, 0.5f, fillFraction, 0.5f), colour);
            }

            if (!_hasTrace)
            {
                Fill(new Rect(meterX, 279f, meterWidth, 1.8f), Border);
                return;
            }

            var intensity = Mathf.Max(_charge, flash * _dischargedCharge);
            DrawTexture(new Rect(meterX, 279f - TraceHeight * 0.5f, meterWidth, TraceHeight), _traceTexture,
                new Rect(0f, 0f, 1f, 1f), Color.Lerp(Border, colour, intensity));
        }

        private bool DrawButton(Rect bounds, GUIContent caption, Vector2 pointer, bool enabled, bool hold = false, bool pressed = false)
        {
            var hovered = enabled && bounds.Contains(pointer);
            Fill(bounds, pressed || hovered ? Current : Border);
            var background = !enabled ? Track : pressed ? new Color32(37, 92, 102, 255) : Panel;
            Fill(new Rect(bounds.x + 1f, bounds.y + 1f, bounds.width - 2f, bounds.height - 2f), background);
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && enabled;
            var clicked = false;
            if (hold) GUI.Label(bounds, caption, _button);
            else clicked = GUI.Button(bounds, caption, _button);
            GUI.enabled = wasEnabled;
            return clicked;
        }

        private static Texture2D BuildMeterTexture()
        {
            var pixels = new Color32[MeterWidth * SegmentHeight * 2];
            // The lower half is the empty meter. The upper half is the fill mask.
            for (var y = 0; y < SegmentHeight; y++)
            {
                for (var x = 0; x < MeterWidth; x++)
                {
                    var column = x % SegmentStride;
                    if (column >= SegmentWidth) continue;
                    var inner = column > 0 && column < SegmentWidth - 1 && y > 0 && y < SegmentHeight - 1;
                    pixels[y * MeterWidth + x] = inner ? Panel : Border;
                    if (inner) pixels[(y + SegmentHeight) * MeterWidth + x] = Color.white;
                }
            }

            var texture = CreateTexture(MeterWidth, SegmentHeight * 2, FilterMode.Point);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void UpdateTrace()
        {
            var now = Time.unscaledTime;
            if (now < _nextTraceUpdate) return;
            _nextTraceUpdate = now + TraceInterval;

            var count = _traceReader.Read(_traceSamples);
            if (count <= 0) return;

            var firstVisibleSample = 0;
            while (firstVisibleSample < count && Mathf.Abs(_traceSamples[firstVisibleSample]) < 0.0001f) firstVisibleSample++;
            if (firstVisibleSample == count)
            {
                _hasTrace = false;
                return;
            }

            Array.Clear(_tracePixels, 0, _tracePixels.Length);
            var previous = _traceSamples[0];
            var nextSample = 1;
            var step = (count - 1f) / (TraceWidth - 1);
            for (var x = 0; x < TraceWidth; x++)
            {
                var position = x == TraceWidth - 1 ? count - 1 : Mathf.Min(x * step, count - 1);
                var index = (int)position;
                var sample = Mathf.Lerp(_traceSamples[index], _traceSamples[Mathf.Min(index + 1, count - 1)], position - index);
                var low = Mathf.Min(previous, sample);
                var high = Mathf.Max(previous, sample);
                // Include peaks between columns when the DSP block is wider than the texture.
                for (; nextSample <= index; nextSample++)
                {
                    low = Mathf.Min(low, _traceSamples[nextSample]);
                    high = Mathf.Max(high, _traceSamples[nextSample]);
                }
                var endRow = TraceRow(high);
                for (var y = TraceRow(low); y <= endRow; y++)
                {
                    _tracePixels[y * TraceWidth + x] = Color.white;
                }
                previous = sample;
            }

            _traceTexture.SetPixels32(_tracePixels);
            _traceTexture.Apply(false);
            _hasTrace = true;
        }

        private static int TraceRow(float sample)
        {
            if (float.IsNaN(sample)) sample = 0f;
            return Mathf.RoundToInt((0.5f + 0.5f * Mathf.Clamp(sample * TraceGain, -1f, 1f)) * (TraceHeight - 1));
        }

        private static Texture2D CreateTexture(int width, int height, FilterMode filter)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        private static void DrawTexture(Rect rect, Texture2D texture, Rect coordinates, Color colour)
        {
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTextureWithTexCoords(rect, texture, coordinates, true);
            GUI.color = previous;
        }

        private static void Fill(Rect rect, Color colour)
        {
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
