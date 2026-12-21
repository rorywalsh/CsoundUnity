// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Controls the amount of stored energy and triggers the Csound discharge instrument.</summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class EnergyCharge : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        private const float ViewPadding = 12f;
        private const float PanelMargin = 36f;
        private const float ActionHeight = 49f;
        private const float ActionGap = 14f;
        private const float MinimumDuration = 0.1f;
        private const int PresetColumns = 4;
        private const float MacroRowTop = 396f;
        private const float MacroRowStride = 58f;
        private const int MacroColumns = 5;
        private const float PresetsLabelTop = MacroRowTop + MacroRowStride * 2f + 8f;
        private const float FilterBarTop = PresetsLabelTop + 28f;
        private const float FilterBarHeight = 25f;
        private const float PresetGridTop = FilterBarTop + FilterBarHeight + 8f;
        private const float PresetRowHeight = 34f;
        private const int MaxVisiblePresetRows = 4;
        private const float MinimumDischarge = 0.01f;
        private const float FlashDuration = 0.36f;
        private const int Segments = 16;
        private const int SegmentStride = 41;
        private const int SegmentWidth = 36;
        private const int SegmentHeight = 47;
        private const int MeterWidth = (Segments - 1) * SegmentStride + SegmentWidth;
        private static readonly Color Full = new Color32(186, 255, 160, 255);
        private static readonly Color DischargeFlash = new Color32(255, 211, 127, 255);

        // String overloads rebuild IMGUI's temporary text on each draw. Reuse the prepared content.
        private static readonly GUIContent TitleLabel = new GUIContent("Energy Charge",
            "Modular sci-fi, electric, mechanical & arcane charge/discharge synthesizer (Shared/UDOs/EnergyCharge.udo + Shared/UDOs/Elements/Air.udo).");
        private static readonly GUIContent InstructionsLabel = new GUIContent("Hold Space: Charge   D: Discharge   Esc: Cancel   ←/→: Preset   F1: Guide   H: Hide");
        private static readonly GUIContent ChargeButtonLabel = new GUIContent("Hold to charge",
            "Hold mouse button (or Space) to build stored energy from 0% to 100%. Release to hold the charge.");
        private static readonly GUIContent DischargeButtonLabel = new GUIContent("Discharge",
            "Press D to fire when at least 1% is stored. Release Space first to hold a partial charge.");
        private static readonly GUIContent CancelButtonLabel = new GUIContent("Cancel",
            "Safely bleed stored energy back to 0% over Cancel time without firing.");
        private static readonly GUIContent PresetsLabel = new GUIContent("Presets",
            "Filter presets by sound. Click the selected preset again to reset its macros.");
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

        [Tooltip("Draws the preset buttons. Left empty, plain buttons are used.")]
        [SerializeField] private PanelPresetButton _presetButton;

        private CsoundUnity _csound;
        private (CsoundUnityPreset Preset, GUIContent Label, float HumLevel, float SparkLevel, float AirOrFm, float Shimmer)[] _presets =
            Array.Empty<(CsoundUnityPreset, GUIContent, float, float, float, float)>();
        private readonly List<(CsoundUnityPreset Preset, GUIContent Label)> _filteredPresets =
            new List<(CsoundUnityPreset, GUIContent)>(32);
        private GUIContent[] _filterLabels = Array.Empty<GUIContent>();
        private int _activeFilter; // 0 = All, 1 = Clean, 2 = Air/FM, 3 = Shimmer, 4 = Hum, 5 = Sparks
        private Vector2 _presetScroll;
        private string _presetsFileName;
        private GUIStyle _filterStyle;

        // Per-preset suggested Charge / Cancel timings (seconds); users can still adjust sliders freely.
        private static readonly Dictionary<string, (float Charge, float Cancel)> PresetTimings =
            new Dictionary<string, (float, float)>(StringComparer.OrdinalIgnoreCase)
            {
                { "Arcane Spark",       (1.10f, 0.35f) },
                { "Crystal Choir",      (2.60f, 0.90f) },
                { "Sacred Bell",        (1.80f, 0.70f) },
                { "Electric Taser",     (0.70f, 0.25f) },
                { "Starfighter Canopy", (1.60f, 0.50f) },
                { "Battleship Reactor", (5.20f, 1.80f) },
                { "Whisper Ward",       (2.40f, 0.85f) },
                { "Unstable Filament",  (1.90f, 0.55f) },
                { "Capacitor Shot",     (1.15f, 0.35f) },
                { "Reactor Inertia",    (4.60f, 1.50f) },
                { "Pulse Drive",        (2.20f, 0.65f) },
                { "Shield Reserve",     (2.80f, 0.85f) },
                { "Plasma Railgun",       (1.70f, 0.50f) },
                { "Ion Turbine Spin-Up",  (2.40f, 0.85f) },
                { "Arcane Crystal Surge", (1.90f, 0.65f) },
                { "Void Singularity",     (2.60f, 0.95f) },
                { "Laser Target Lock",    (1.40f, 0.35f) },
                { "Tesla Overload",       (1.75f, 0.50f) },
                { "Heavy Mech Reactor",   (2.80f, 1.10f) },
                { "Chrono Pulse Staff",   (1.90f, 0.60f) },
                { "Repulsor Beam",        (1.60f, 0.45f) },
            };
        private Texture2D _meterTexture;
        private WaveformTrace _trace;
        private int _chargeControl;
        private bool _chargeKeyHeld;
        private bool _charging;
        private bool _draining;
        private float _charge;
        private (float Charge, float Cancel) _defaultTimings;
        private float _sentCharge = float.NaN;
        private float _sentCharging = float.NaN;
        private bool _notifyingMacroChange;
        private readonly (GUIContent Label, MacroControl Control)[] _macros =
        {
            // Row 1: Core Coil & Harmonic Texture
            (new GUIContent("Weight", "Lower the main tone and bring out the bass."), new MacroControl(
                ("chargePitch", -24f), ("chargeLevel", 0.18f), ("subLevel", 0.55f))),
            (new GUIContent("Sweep", "Control how far the pitch rises from empty to full."), new MacroControl(("chargeRise", 0.75f))),
            (new GUIContent("Heat", "Make the charging tone brighter and sharper. Try this near full charge."), new MacroControl(
                ("chargeDrive", 0.4f), ("coilResonance", 0.25f), ("coilPulseWidth", -12f))),
            (new GUIContent("Plasma FM", "Add a metallic buzz that grows as you approach full charge."), new MacroControl(
                ("fmDepth", 0.65f), ("coilSaturation", 1.1f))),
            (new GUIContent("Movement", "Add pitch wobble and a ripple while the charge is held."), new MacroControl(
                ("coilJitter", 45f), ("coilJitterRate", 3f), ("holdRipple", 0.36f),
                ("coil2Level", 0.25f), ("coil2Detune", 8f))),
            // Row 2: Detail layers and discharge
            (new GUIContent("Air / Jet", "Bring up the rushing air and spread it wider in stereo."), new MacroControl(
                ("airLevel", 0.75f), ("airTone", 0.35f), ("stereoWidth", 0.40f))),
            (new GUIContent("Pulse", "Add a beat that speeds up as energy builds."), new MacroControl(
                ("pulseDepth", 0.75f), ("pulseRate", 3.5f), ("pulseShape", 0.40f))),
            (new GUIContent("Shimmer", "Add high, bell-like notes that follow the charging tone."), new MacroControl(
                ("shimmerLevel", 0.75f), ("shimmerTone", 0.35f))),
            (new GUIContent("Electricity", "Add a low electrical hum and more frequent sparks."), new MacroControl(
                ("humLevel", 0.4f), ("sparkLevel", 0.5f), ("sparkRate", 30f), ("sparkTone", 0.35f))),
            (new GUIContent("Blast", "Make the next discharge longer and louder, with a stronger crack and bass hit. Also raises the full-charge cue."), new MacroControl(
                ("dischargeLevel", 0.2f), ("dischargeMs", 200f), ("dischargePitch", -7f),
                ("dischargeSnap", 0.35f), ("dischargeBoom", 0.65f), ("dischargeCrack", 0.65f),
                ("lockCueLevel", 0.55f)))
        };
        private bool _showGuide;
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
            _defaultTimings = (_chargeSeconds, _cancelSeconds);
            _csound = GetComponent<CsoundUnity>();
            _meterTexture = BuildMeterTexture();
            _trace = new WaveformTrace(_csound.GetAudioChannelReader("main_out_0"));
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
                _trace.Clear();
                return;
            }

            var delta = Time.unscaledDeltaTime;
            if (_charging) _charge = Mathf.MoveTowards(_charge, 1f, delta / Mathf.Max(MinimumDuration, _chargeSeconds));
            if (_draining)
            {
                _charge = Mathf.MoveTowards(_charge, 0f, delta / Mathf.Max(MinimumDuration, _cancelSeconds));
                _draining = _charge > 0f;
            }

            SendChargeChannels();
            if (_renderInterface) _trace.Update();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _chargeKeyHeld = false;
                _charging = false;
            }
        }

        private void OnDisable()
        {
            _chargeKeyHeld = false;
            _charging = false;
            _draining = false;
            _charge = 0f;
            _lastDischarge = float.NegativeInfinity;
            _trace.Clear();
            if (!_csound) return;
            _csound.OnCsoundInitialized -= OnCsoundInitialized;
            _csound.OnChannelsUpdated -= OnChannelsUpdated;
            if (_csound.IsInitialized && _csound.HasCompiled) SendChargeChannels();
            InvalidateSentChannels();
        }

        private void OnDestroy()
        {
            Destroy(_meterTexture);
            // Awake is deferred on a component that starts disabled, so the trace may not exist.
            _trace?.Dispose();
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
            var fileName = _csound.csoundFileName;
            if (string.IsNullOrEmpty(fileName) || _presetsFileName == fileName) return;
            _presetsFileName = fileName;
            var presets = Array.FindAll(Resources.LoadAll<CsoundUnityPreset>("Presets"),
                preset => preset.csoundFileName == fileName);
            Array.Sort(presets, (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.presetName, right.presetName));
            _presets = new (CsoundUnityPreset, GUIContent, float, float, float, float)[presets.Length];
            var cleanCount = 0;
            var airFmCount = 0;
            var shimmerCount = 0;
            var humCount = 0;
            var sparkCount = 0;
            for (var i = 0; i < presets.Length; i++)
            {
                var p = presets[i];
                var hum = ReadChannelValue(p, "humLevel");
                var spk = ReadChannelValue(p, "sparkLevel");
                var airOrFm = Mathf.Max(ReadChannelValue(p, "airLevel"), ReadChannelValue(p, "fmDepth"));
                var shm = ReadChannelValue(p, "shimmerLevel");
                _presets[i] = (p, PresetLabel(p.presetName), hum, spk, airOrFm, shm);
                if (hum < 0.08f && spk < 0.12f) cleanCount++;
                if (airOrFm >= 0.18f) airFmCount++;
                if (shm >= 0.18f) shimmerCount++;
                if (hum >= 0.08f) humCount++;
                if (spk >= 0.12f) sparkCount++;
            }

            _filterLabels = new[]
            {
                new GUIContent($"All ({presets.Length})"),
                new GUIContent($"Clean ({cleanCount})"),
                new GUIContent($"Air/FM ({airFmCount})"),
                new GUIContent($"Shimmer ({shimmerCount})"),
                new GUIContent($"Hum ({humCount})"),
                new GUIContent($"Sparks ({sparkCount})")
            };
            RebuildFilteredPresets();
        }

        private void RebuildFilteredPresets()
        {
            _filteredPresets.Clear();
            for (var i = 0; i < _presets.Length; i++)
            {
                var entry = _presets[i];
                var match = _activeFilter == 0
                    || (_activeFilter == 1 && entry.HumLevel < 0.08f && entry.SparkLevel < 0.12f)
                    || (_activeFilter == 2 && entry.AirOrFm >= 0.18f)
                    || (_activeFilter == 3 && entry.Shimmer >= 0.18f)
                    || (_activeFilter == 4 && entry.HumLevel >= 0.08f)
                    || (_activeFilter == 5 && entry.SparkLevel >= 0.12f);
                if (match) _filteredPresets.Add((entry.Preset, entry.Label));
            }
        }

        private static float ReadChannelValue(CsoundUnityPreset preset, string channelName)
        {
            if (preset == null || preset.channels == null) return 0f;
            for (var i = 0; i < preset.channels.Count; i++)
            {
                var ch = preset.channels[i];
                if (ch != null && ch.channel == channelName) return ch.value;
            }
            return 0f;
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
                if (!_renderInterface)
                {
                    if (!_chargeKeyHeld) _charging = false;
                    if (_chargeControl != 0 && GUIUtility.hotControl == _chargeControl) GUIUtility.hotControl = 0;
                }
                input.Use();
            }

            var ready = _csound.IsInitialized && _csound.HasCompiled;
            HandleKeyboard(input, ready);
            if (!_renderInterface) return;

            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Muted } };
                _readout = new GUIStyle(_title) { alignment = TextAnchor.MiddleRight, fontSize = 36, normal = { textColor = Accent } };
                _button = new GUIStyle(GUIStyle.none)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 19, fontStyle = FontStyle.Bold,
                    normal = { textColor = Text }, hover = { textColor = Text }, active = { textColor = Text }
                };
                _filterStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold,
                    normal = { textColor = Text }
                };
            }

            var visibleRows = _presets.Length > 0
                ? Mathf.Clamp((_filteredPresets.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisiblePresetRows)
                : 0;
            var actionsTop = visibleRows > 0
                ? PresetGridTop + visibleRows * PresetRowHeight + 4f + ActionGap
                : PresetsLabelTop + ActionGap;
            var panelHeight = actionsTop + ActionHeight + ViewPadding * 2f;
            // Expand the layout in landscape while keeping text and pointer coordinates uniformly scaled.
            if (!PanelLayout.TryBegin(MinimumPanelWidth, panelHeight, ViewPadding, out var layout, SampleRecording.BarHeight)) return;

            var panelWidth = layout.Width;
            var pointer = layout.Pointer;

            const float buttonGap = 12f;
            var buttonWidth = panelWidth - 2f * (PanelMargin + buttonGap);
            var chargeButton = new Rect(PanelMargin, actionsTop, buttonWidth * 0.48f, ActionHeight);
            var dischargeButton = new Rect(chargeButton.xMax + buttonGap, chargeButton.y, buttonWidth * 0.27f, chargeButton.height);
            var cancelButton = new Rect(dischargeButton.xMax + buttonGap, chargeButton.y, buttonWidth * 0.25f, chargeButton.height);
            HandleCharge(chargeButton, pointer, ready);
            var flash = Mathf.Clamp01(1f - (Time.unscaledTime - _lastDischarge) / FlashDuration);
            var colour = Color.Lerp(Color.Lerp(Accent, Full, _charge * _charge), DischargeFlash, flash);

            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, panelWidth, panelHeight), Border);
            Fill(new Rect(1f, 1f, panelWidth - 2f, panelHeight - 2f), Panel);
            Fill(new Rect(1f, 1f, panelWidth - 2f, 3f), colour);
            _recording.Draw(layout.Width, TitleLabel.text, _csound.CurrentPresetName);
            DrawPresetHeader(new Rect(34f, 21f, panelWidth - 2f * PanelMargin, 62f), TitleLabel, _title, _csound.CurrentPresetName);
            GUI.Label(new Rect(PanelMargin, 87f, panelWidth - 2f * PanelMargin - 104f, 26f), InstructionsLabel, _label);
            DrawGuideToggle(new Rect(panelWidth - PanelMargin - 96f, 86f, 96f, 24f), pointer, ref _showGuide);
            DrawMeter(panelWidth, ready, flash, colour);

            DrawTimings(panelWidth);
            DrawMacros(panelWidth, ready);
            DrawPresets(panelWidth, pointer, ready);

            Button(chargeButton, ChargeButtonLabel, _button, pointer, ready, true, _charging);
            if (Button(dischargeButton, DischargeButtonLabel, _button, pointer, ready && _charge >= MinimumDischarge))
            {
                Discharge();
            }
            if (Button(cancelButton, CancelButtonLabel, _button, pointer, ready && _charge > 0f && !_draining))
            {
                CancelCharge();
            }
            DrawGuideOverlay(
                new Rect(0f, 0f, panelWidth, panelHeight),
                "Energy Charge",
                "Build up energy, hold it and fire. The sound follows the amount stored.",
                "EnergyCharge.csd combines a pitched tone with air, pulses and sparks. Each slider changes several settings together. Try Heat during charging and Blast before firing.",
                "Hold Space briefly and release to store the charge. Press D to fire. Repeat at full charge and listen for the optional full-charge cue. Esc drains the charge without firing.",
                pointer, ref _showGuide);
            layout.End(panelHeight);
        }

        private void HandleKeyboard(Event input, bool ready)
        {
            if (input.keyCode == KeyCode.Space && input.type == EventType.KeyUp && _chargeKeyHeld)
            {
                _chargeKeyHeld = false;
                _charging = false;
                input.Use();
                return;
            }

            if (!ready || input.type != EventType.KeyDown) return;
            switch (input.keyCode)
            {
                case KeyCode.Space:
                    if (!_chargeKeyHeld && !_charging)
                    {
                        _chargeKeyHeld = true;
                        _charging = true;
                        _draining = false;
                    }
                    break;
                case KeyCode.D:
                    if (_charge >= MinimumDischarge) Discharge();
                    break;
                case KeyCode.Backspace:
                case KeyCode.Escape:
                    if (_charge > 0f || _charging) CancelCharge();
                    break;
                default:
                    var step = PresetStep(input);
                    if (step == 0) return;
                    StepPreset(step);
                    break;
            }
            input.Use();
        }

        private void CancelCharge()
        {
            _charging = false;
            _draining = _charge > 0f;
        }

        private void StepPreset(int step)
        {
            if (_filteredPresets.Count == 0) return;
            var current = _filteredPresets.FindIndex(entry => entry.Preset == _csound.CurrentPreset);
            var next = NextPresetIndex(current, _filteredPresets.Count, step);
            ApplyPreset(_filteredPresets[next].Preset);
            _presetScroll.y = RevealPresetRow(_presetScroll.y, next, PresetColumns, PresetRowHeight, MaxVisiblePresetRows);
        }

        private void ApplyPreset(CsoundUnityPreset preset)
        {
            _charge = 0f;
            _draining = false;
            _lastDischarge = float.NegativeInfinity;
            SendChargeChannels();
            _csound.SendScoreEvent("i 97 0 0.001");
            EnergyChargeDefaults.Apply(_csound);
            _csound.SetPreset(preset);
            var timing = PresetTimings.TryGetValue(preset.presetName, out var suggested) ? suggested : _defaultTimings;
            _chargeSeconds = timing.Charge;
            _cancelSeconds = timing.Cancel;
            _sentCharge = float.NaN;
            _sentCharging = float.NaN;
            SendChargeChannels();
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
            var position = GUI.HorizontalSlider(new Rect(x, 363f, width, 20f), duration,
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
            GUI.Label(new Rect(x, 331f, width, 26f), readout.Label, _label);
        }

        private void DrawMacros(float panelWidth, bool ready)
        {
            const float gap = 12f;
            var cols = Mathf.Min(MacroColumns, _macros.Length);
            var width = (panelWidth - 2f * PanelMargin - gap * (cols - 1)) / cols;
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            for (var i = 0; i < _macros.Length; i++)
            {
                var (label, macro) = _macros[i];
                var col = i % MacroColumns;
                var row = i / MacroColumns;
                var x = PanelMargin + (width + gap) * col;
                var y = MacroRowTop + MacroRowStride * row;
                GUI.Label(new Rect(x, y, width, 24f), label, _label);
                var position = GUI.HorizontalSlider(new Rect(x, y + 30f, width, 20f), macro.Position, -1f, 1f);
                if (ready && position != macro.Position &&
                    macro.Apply(_csound, position))
                {
                    _notifyingMacroChange = true;
                    try { _csound.NotifyChannelsUpdated(); }
                    finally { _notifyingMacroChange = false; }
                }
                var referenceX = Mathf.Lerp(x, x + width, (macro.ReferencePosition + 1f) * 0.5f);
                Fill(new Rect(referenceX - 1f, y + 49f, 2f, 5f), Muted);
            }
            GUI.enabled = wasEnabled;
        }

        private void DrawPresets(float panelWidth, Vector2 pointer, bool ready)
        {
            if (_presets.Length == 0) return;

            var contentWidth = panelWidth - 2f * PanelMargin;
            GUI.Label(new Rect(PanelMargin, PresetsLabelTop, contentWidth, 24f), PresetsLabel, _label);

            var nextFilter = FilterBar(new Rect(PanelMargin, FilterBarTop, contentWidth, FilterBarHeight),
                _filterLabels, _activeFilter, _filterStyle, pointer);
            if (nextFilter != _activeFilter)
            {
                _activeFilter = nextFilter;
                _presetScroll = Vector2.zero;
                RebuildFilteredPresets();
            }

            var visibleRows = Mathf.Clamp((_filteredPresets.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisiblePresetRows);
            var gridRect = new Rect(PanelMargin, PresetGridTop, contentWidth, visibleRows * PresetRowHeight + 4f);
            var totalRows = (_filteredPresets.Count + PresetColumns - 1) / PresetColumns;
            var contentHeight = totalRows * PresetRowHeight;
            var needsScroll = contentHeight > gridRect.height + 1f;
            var viewWidth = needsScroll ? gridRect.width - 18f : gridRect.width;

            var enabled = GUI.enabled;
            GUI.enabled = enabled && ready;

            if (needsScroll)
                _presetScroll = GUI.BeginScrollView(gridRect, _presetScroll, new Rect(0f, 0f, viewWidth, contentHeight), false, true);
            else
                GUI.BeginGroup(gridRect);

            const float gap = 8f;
            var columnWidth = (viewWidth + gap) / PresetColumns;
            for (var i = 0; i < _filteredPresets.Count; i++)
            {
                var (preset, label) = _filteredPresets[i];
                var rect = new Rect(i % PresetColumns * columnWidth, i / PresetColumns * PresetRowHeight,
                    columnWidth - gap, PresetRowHeight - 5f);
                var clicked = _presetButton
                    ? _presetButton.Draw(rect, label, _csound.CurrentPreset == preset)
                    : GUI.Button(rect, label);
                if (clicked)
                {
                    ApplyPreset(preset);
                }
            }

            if (needsScroll) GUI.EndScrollView();
            else GUI.EndGroup();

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
                    if (!ready || _chargeKeyHeld || input.button != 0 || !bounds.Contains(pointer)) return;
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

            if (!_trace.HasTrace)
            {
                Fill(new Rect(meterX, 279f, meterWidth, 1.8f), Border);
                return;
            }

            var intensity = Mathf.Max(_charge, flash * _dischargedCharge);
            _trace.Draw(new Rect(meterX, 279f - WaveformTrace.Height * 0.5f, meterWidth, WaveformTrace.Height),
                Color.Lerp(Border, colour, intensity));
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
    }
}
