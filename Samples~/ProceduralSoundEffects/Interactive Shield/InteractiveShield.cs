// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Interactive Shield controller combining four procedural CsoundUnity generators into one
    /// master coupling bus via <see cref="AudioInputRoute"/>:
    /// <list type="bullet">
    ///   <item><b>MaterialImpacts</b> — coherent two-body physical impacts across all 13 canonical materials.</item>
    ///   <item><b>BreakingObjects</b> — material-coherent &amp; composite fractures matching the intact shield.</item>
    ///   <item><b>EnergyCharge</b> — sculpted per-preset energy aura, impact sparks and discharge sweep.</item>
    ///   <item><b>ElementalAura</b> — continuous elemental/arcane aura with impact surges and bursts.</item>
    ///   <item><b>ShieldBus</b> — 8-to-2 routed bus performing impact↔energy cross-modulation,
    ///     loudness-calibrated mix, transient ducking, low-integrity stress and limiting.</item>
    /// </list>
    /// Shield archetypes are authored as <see cref="InteractiveShieldPreset"/> ScriptableObject assets
    /// under <c>Resources/ShieldPresets</c>.
    /// </summary>
#if UNITY_WEBGL && !UNITY_EDITOR
    [DefaultExecutionOrder(-200)]
#endif
    public sealed class InteractiveShield : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        private const float Margin = 20f;
        private const float FlashDuration = 0.35f;
        private const float MeterInterval = 1f / 25f;
        private const int PresetColumns = 4;
        private const float PresetRowHeight = 30f;
        private const int MaxVisiblePresetRows = 4;
        private const float FilterBarHeight = 24f;

        private static readonly Color HealthyColor = new Color32(104, 243, 244, 255);
        private static readonly Color CautionColor = new Color32(255, 204, 102, 255);
        private static readonly Color CriticalColor = new Color32(246, 98, 104, 255);
        private static readonly Color EnergyColor = new Color32(144, 255, 192, 255);
        private static readonly Color ElementalColor = new Color32(255, 168, 112, 255);
        private static readonly Color FlareFlashColor = new Color32(255, 236, 168, 255);

        private static readonly GUIContent Title = new GUIContent("Interactive Shield",
            "Combines Material Impacts, Breaking Objects, Energy Charge and Elemental Aura through ShieldBus via AudioInputRoute.");
        private static readonly GUIContent Instructions = new GUIContent(
            "Space: Hit   Shift+Space: Heavy   D: Discharge   Hold R: Recharge   Esc: Repair   F1: Guide   H: Hide");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound instances...");
        private static readonly GUIContent IntegrityTitle = new GUIContent("Shield Integrity",
            "The sound gets rougher as the shield weakens. At zero integrity the shield breaks.");
        private static readonly GUIContent EnergyTitle = new GUIContent("Energy Field",
            "Absorbs part of each blow. Hold R to recharge it.");
        private static readonly GUIContent AutoRegenLabel = new GUIContent("Auto-regen",
            "Automatically recharges the energy/elemental barrier after a short pause without incoming hits.");
        private static readonly GUIContent HitLabel = new GUIContent("Hit",
            "Press Space to hit the shield and hear how its field reacts.");
        private static readonly GUIContent HeavyHitLabel = new GUIContent("Heavy Hit",
            "Shift + Space hits harder and drains more energy and integrity.");
        private static readonly GUIContent DischargeLabel = new GUIContent("Discharge",
            "Press D to release the field while the shield is intact and at least 8% charged.");
        private static readonly GUIContent RechargeLabel = new GUIContent("Hold Recharge",
            "Hold button (or R) to manually wind up the shield's Energy / Elemental barrier.");
        private static readonly GUIContent RepairLabel = new GUIContent("Repair",
            "Restore shield integrity to 100% and reset starting energy (Esc / Backspace).");

        private static readonly GUIContent ForceLabel = new GUIContent("Hit force",
            "Strength of incoming blows (scales impact loudness, damage and break energy).");
        private static readonly GUIContent CouplingLabel = new GUIContent("Field coupling",
            "Raise this to hear the energy layer react more strongly to a hit.");
        private static readonly GUIContent ContinuousScaleLabel = new GUIContent("Continuous scale",
            "Change the hum and aura together. At 100% you hear the levels saved in the preset.");

        private static readonly string[] CategoryFilterNames =
        {
            "All", "Medieval", "Arcane", "Elemental", "Tactical", "Sci-Fi"
        };

        private static readonly GUIContent[] MeterLabels =
        {
            new GUIContent("Impacts"),
            new GUIContent("Break"),
            new GUIContent("Energy"),
            new GUIContent("Element"),
            new GUIContent("Bus Out"),
        };

        [Header("Routed CsoundUnity Instances")]
        [SerializeField, Tooltip("MaterialImpacts.csd generator (routed into ShieldBus spin 0-1).")]
        private CsoundUnity _impacts;

        [SerializeField, Tooltip("BreakingObjects.csd generator (routed into ShieldBus spin 2-3).")]
        private CsoundUnity _breaking;

        [SerializeField, Tooltip("EnergyCharge.csd generator (routed into ShieldBus spin 4-5).")]
        private CsoundUnity _energy;

        [SerializeField, Tooltip("ElementalAura.csd generator (routed into ShieldBus spin 6-7).")]
        private CsoundUnity _elemental;

        [SerializeField, Tooltip("ShieldBus.csd master bus receiving the four generators via AudioInputRoute.")]
        private CsoundUnity _bus;

        [Header("Presets & UI")]
        [SerializeField, Tooltip("Optional explicit preset assets. Left empty, loads all InteractiveShieldPreset assets from Resources/ShieldPresets.")]
        private InteractiveShieldPreset[] _presets;

        [SerializeField, Tooltip("Shared preset button prefab from ProceduralSoundEffects/Shared.")]
        private PanelPresetButton _presetButton;

        [SerializeField, Tooltip("Automatically recharge the shield field after a pause without hits.")]
        private bool _autoRegen = true;

        private InteractiveShieldPreset[] _loadedPresets = Array.Empty<InteractiveShieldPreset>();
        private WaveformTrace _trace;
        private readonly AudioChannelReader[] _meterReaders = new AudioChannelReader[5];
        private readonly float[] _meterLevels = new float[5];
        private readonly float[] _meterScratch = new float[4096];

        private GUIContent[] _presetLabels = Array.Empty<GUIContent>();
        private GUIContent[] _filterLabels = Array.Empty<GUIContent>();
        private readonly List<int> _filteredIndices = new List<int>(24);
        private int _activeFilter;
        private Vector2 _presetScroll;

        private readonly GUIContent _activeComboLabel = new GUIContent();
        private readonly GUIContent _stateBadge = new GUIContent();
        private readonly GUIContent _integrityReadout = new GUIContent();
        private readonly GUIContent _energyReadout = new GUIContent();
        private readonly GUIContent _forceValue = new GUIContent();
        private readonly GUIContent _couplingValue = new GUIContent();
        private readonly GUIContent _contScaleValue = new GUIContent();

        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _miniLabelStyle;
        private GUIStyle _comboStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _actionStyle;
        private GUIStyle _filterStyle;
        private GUIStyle _presetFallbackStyle;

        private int _selectedPreset;
        private bool _appliedInitialPreset;
        private float _defaultHitForce;
        private ShieldPlayer _player;
        private float _hitForce = 0.60f;
        private bool _rechargeHeldButton;
        private bool _rechargeHeldKey;
        private int _rechargeControlId;
        private bool _visible = true;
        private bool _showGuide;
        private float _nextMeterUpdate;
        private int _displayedIntegrityPct = -1;
        private int _displayedEnergyPct = -1;
        private float _displayedForce = float.NaN;
#if !UNITY_WEBGL || UNITY_EDITOR
        private float _displayedCoupling = float.NaN;
#endif
        private float _displayedContScale = float.NaN;
        private float _awakeTime;
        private bool _loggedNotReadyDiagnostic;
        private readonly GUIContent _notReadyLabel = new GUIContent("Initialising Csound instances...");
        private bool Ready => _player.IsReadyForPreset && _loadedPresets.Length > 0;

        private InteractiveShieldPreset ActivePreset =>
            _loadedPresets.Length > 0 ? _loadedPresets[Mathf.Clamp(_selectedPreset, 0, _loadedPresets.Length - 1)] : null;

        private static bool IsReady(CsoundUnity instance) =>
            instance && instance.IsInitialized && instance.HasCompiled;

        private string DescribeNotReady()
        {
            if (_loadedPresets.Length == 0) return "No InteractiveShieldPreset assets loaded (check _presets / Resources/ShieldPresets).";
            if (!IsReady(_impacts)) return "Waiting for Shield Impacts (MaterialImpacts.csd)...";
            if (!IsReady(_breaking)) return "Waiting for Shield Break (BreakingObjects.csd)...";
            if (!IsReady(_energy)) return "Waiting for Shield Energy (EnergyCharge.csd)...";
            if (_elemental && !IsReady(_elemental)) return "Waiting for Shield Elemental (ElementalAura.csd)...";
#if !UNITY_WEBGL || UNITY_EDITOR
            if (!IsReady(_bus)) return "Waiting for Shield Bus (ShieldBus.csd)...";
#endif
            return Initialising.text;
        }

        #region Unity Messages

#if UNITY_WEBGL && !UNITY_EDITOR
        private void Awake()
        {
            // The browser would treat the eight native input routes as a microphone.
            if (_bus) _bus.initializeOnAwake = false;
            var intensity = _elemental ? _elemental.GetChannelController("intensity") : null;
            if (intensity != null) intensity.value = 0f;
        }
#endif

        // Script reload can discard the runtime-only player or GUI caches without calling Awake again.
        private void OnEnable()
        {
            if (_player != null) return;
            _appliedInitialPreset = false;
            _awakeTime = Time.unscaledTime;
            _defaultHitForce = _hitForce;
            LoadShieldPresets();

            _player = new ShieldPlayer(_impacts, _breaking, _energy, _bus, _elemental);

            if (_bus) _trace = new WaveformTrace(_bus.GetAudioChannelReader("main_out_0"));
            _meterReaders[0] = _impacts ? _impacts.GetAudioChannelReader("main_out_0") : null;
            _meterReaders[1] = _breaking ? _breaking.GetAudioChannelReader("main_out_0") : null;
            _meterReaders[2] = _energy ? _energy.GetAudioChannelReader("main_out_0") : null;
            _meterReaders[3] = _elemental ? _elemental.GetAudioChannelReader("main_out_0") : null;
            _meterReaders[4] = _bus ? _bus.GetAudioChannelReader("main_out_0") : null;
        }

        private void Update()
        {
            if (!Ready)
            {
                _appliedInitialPreset = false;
                _trace?.Clear();
                if ((_impacts && _impacts.IsWaitingForUserGesture) || (_breaking && _breaking.IsWaitingForUserGesture) ||
                    (_energy && _energy.IsWaitingForUserGesture) || (_elemental && _elemental.IsWaitingForUserGesture))
                {
                    _notReadyLabel.text = "Click or tap to start audio";
                    _awakeTime = Time.unscaledTime;
                    return;
                }
                if (!_loggedNotReadyDiagnostic && Time.unscaledTime - _awakeTime > 2.5f)
                {
                    _loggedNotReadyDiagnostic = true;
                    var msg = DescribeNotReady();
                    _notReadyLabel.text = msg;
                    Debug.LogWarning($"[InteractiveShield] Still not ready after 2.5 s: {msg}", this);
                }
                return;
            }

            if (!_appliedInitialPreset)
            {
                _appliedInitialPreset = true;
                SelectPreset(_selectedPreset);
            }

            _player.AutoRegen = _autoRegen;
            _player.Tick(_rechargeHeldButton || _rechargeHeldKey);

            if (_visible)
            {
                _trace?.Update();
                UpdateMeters(Time.unscaledDeltaTime);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _rechargeHeldButton = false;
                _rechargeHeldKey = false;
            }
        }

        private void OnDisable()
        {
            _rechargeHeldButton = false;
            _rechargeHeldKey = false;
            _appliedInitialPreset = false;
            _trace?.Clear();
            _player?.Stop();
        }

        private void OnDestroy()
        {
            _trace?.Dispose();
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.H)
            {
                _visible = !_visible;
                if (!_visible)
                {
                    if (_rechargeHeldButton && GUIUtility.hotControl == _rechargeControlId) GUIUtility.hotControl = 0;
                    _rechargeHeldButton = false;
                }
                input.Use();
            }
            var ready = Ready;
            HandleKeyboard(input, ready);

            if (!_visible) return;

            EnsureStyles();

            const float traceTop = 88f;
            const float traceHeight = 32f;
            const float barsTop = traceTop + traceHeight + 10f;
            const float barsHeight = 44f;
            const float chainTop = barsTop + barsHeight + 8f;
            const float chainHeight = 24f;
            const float slidersTop = chainTop + chainHeight + 8f;
            const float sliderRowHeight = 40f;
            const float filterTop = slidersTop + 2f * sliderRowHeight + 6f;
            const float gridTop = filterTop + FilterBarHeight + 6f;
            var visibleRows = Mathf.Clamp((_filteredIndices.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisiblePresetRows);
            var gridHeight = visibleRows * PresetRowHeight + 4f;
            var comboTop = gridTop + gridHeight + 4f;
            const float comboHeight = 18f;
            var actionsTop = comboTop + comboHeight + 8f;
            const float actionHeight = 36f;
            var panelHeight = actionsTop + actionHeight + Margin;

            if (!PanelLayout.TryBegin(MinimumPanelWidth, panelHeight, 10f, out var layout, SampleRecording.BarHeight)) return;

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;

            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, panelHeight), Border);
            Fill(new Rect(1f, 1f, width - 2f, panelHeight - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), _player.IsBroken ? CriticalColor : (_player.HasElemental ? ElementalColor : Accent));

            var preset = _appliedInitialPreset ? ActivePreset : null;
            _recording.Draw(layout.Width, Title.text, preset?.presetName);
            DrawPresetHeader(new Rect(Margin, 12f, contentWidth - 160f, 40f), Title, _titleStyle, preset?.presetName);
            DrawStateBadge(Margin, 20f, contentWidth, ready);
            GUI.Label(new Rect(Margin, 58f, contentWidth - 104f, 22f), ready ? Instructions : _notReadyLabel, _hintStyle);
            DrawGuideToggle(new Rect(Margin + contentWidth - 96f, 56f, 96f, 23f), layout.Pointer, ref _showGuide);

            var traceBounds = new Rect(Margin, traceTop, contentWidth, traceHeight);
            Fill(traceBounds, Track);
#if UNITY_WEBGL && !UNITY_EDITOR
            GUI.Label(traceBounds, "WebGL · Direct mix without Shield Bus processing or meters", _hintStyle);
#else
            if (ready && _trace != null && _trace.HasTrace) _trace.Draw(traceBounds, _player.IsBroken ? CriticalColor : Accent);
            else Fill(new Rect(traceBounds.x, traceBounds.center.y, traceBounds.width, 1f), Border);

            DrawAudioChainStrip(contentWidth, chainTop);
#endif
            DrawStatusBars(contentWidth, barsTop);
            DrawSliders(contentWidth, slidersTop, ready);

            var nextFilter = FilterBar(new Rect(Margin, filterTop, contentWidth, FilterBarHeight),
                _filterLabels, _activeFilter, _filterStyle, layout.Pointer);
            if (nextFilter != _activeFilter)
            {
                _activeFilter = nextFilter;
                _presetScroll = Vector2.zero;
                RebuildFilteredList();
            }

            DrawPresets(new Rect(Margin, gridTop, contentWidth, gridHeight), layout.Pointer, ready);
            GUI.Label(new Rect(Margin, comboTop, contentWidth, comboHeight), _activeComboLabel, _comboStyle);

            DrawActions(contentWidth, actionsTop, actionHeight, layout.Pointer, ready);

            DrawGuideOverlay(
                new Rect(0f, 0f, width, panelHeight),
                "Interactive Shield",
                "The field absorbs part of each hit. The shield breaks when its integrity reaches zero.",
                "ShieldBus.csd mixes four generators through eight audio inputs. Hits make the field flare. The sound gets rougher as the shield weakens. Shields in any category can have an aura.",
                "Choose Tidal Ward and turn off Auto-regen. Press Space to hit or Shift + Space for a heavy blow. Hold R to recharge. Press D with at least 8% energy to discharge. Esc repairs a broken shield.",
                layout.Pointer, ref _showGuide);

            layout.End(panelHeight);
        }

        #endregion

        #region Public Shield API

        /// <summary>Applies a hit with force clamped to 0.1–1. A heavy hit deals more damage.</summary>
        public void Strike(float force, bool heavy = false) => _player?.Strike(force, heavy);

        /// <summary>Releases the field when the shield is intact and has at least 8% energy.</summary>
        public void Discharge() => _player?.Discharge();

        /// <summary>Restores full integrity and the starting energy of the active preset.</summary>
        public void Repair() => _player?.Repair();

        /// <summary>Selects by index in the full loaded list. Out-of-range indices clamp to the nearest end.</summary>
        public void SelectPreset(int index)
        {
            if (_loadedPresets.Length == 0) return;
            var next = Mathf.Clamp(index, 0, _loadedPresets.Length - 1);
            if (next == _selectedPreset) _hitForce = _defaultHitForce;
            _selectedPreset = next;
            var preset = ActivePreset;
            if (preset == null) return;

            _player.SelectPreset(preset);
            _autoRegen = _player.AutoRegen;
            var matName = preset.shieldBody ? preset.shieldBody.name.Replace('_', ' ') : "Steel Plate";
            if (preset.secondaryBody) matName += " + " + preset.secondaryBody.name.Replace('_', ' ');
            var enName = preset.energyPreset ? preset.energyPreset.presetName : "—";
            var elName = preset.elementalPreset ? preset.elementalPreset.presetName : "—";
            if (_player.HasElemental && !_player.HasEnergy)
                _activeComboLabel.text = $"{preset.presetName}  ·  Material: {matName}  ·  Aura: {elName}  ·  Charge {preset.chargeSeconds:0.0}s";
            else if (_player.HasElemental)
                _activeComboLabel.text = $"{preset.presetName}  ·  {matName} / {enName} / {elName}  ·  Charge {preset.chargeSeconds:0.0}s";
            else
                _activeComboLabel.text = $"{preset.presetName}  ·  Material: {matName}  ·  Energy: {enName}  ·  Charge {preset.chargeSeconds:0.0}s";
        }

        #endregion

        #region Preset Loading & Category Filters

        private void LoadShieldPresets()
        {
            var list = new List<InteractiveShieldPreset>(24);
            if (_presets != null && _presets.Length > 0)
            {
                for (var i = 0; i < _presets.Length; i++)
                {
                    if (_presets[i] != null) list.Add(_presets[i]);
                }
            }

            if (list.Count == 0)
            {
                var res = Resources.LoadAll<InteractiveShieldPreset>("ShieldPresets");
                if (res == null || res.Length == 0)
                    res = Resources.LoadAll<InteractiveShieldPreset>("Presets");
                if (res != null)
                {
                    for (var i = 0; i < res.Length; i++)
                    {
                        if (res[i] != null) list.Add(res[i]);
                    }
                }
            }

            list.Sort((a, b) =>
            {
                var cmp = a.sortOrder.CompareTo(b.sortOrder);
                return cmp != 0 ? cmp : string.Compare(a.presetName, b.presetName, StringComparison.OrdinalIgnoreCase);
            });

            _loadedPresets = list.ToArray();
            _presetLabels = Array.ConvertAll(_loadedPresets, p => PresetLabel(p.presetName, p.description));

            _selectedPreset = 0;
            for (var i = 0; i < _loadedPresets.Length; i++)
            {
                if (string.Equals(_loadedPresets[i].presetName, "Ironbound Oak", StringComparison.OrdinalIgnoreCase))
                {
                    _selectedPreset = i;
                    break;
                }
            }

            BuildCategoryFilters();
        }

        private void BuildCategoryFilters()
        {
            var counts = new int[CategoryFilterNames.Length];
            counts[0] = _loadedPresets.Length;
            for (var i = 0; i < _loadedPresets.Length; i++)
            {
                var c = (int)_loadedPresets[i].category;
                if (c > 0 && c < counts.Length) counts[c]++;
            }

            _filterLabels = new GUIContent[CategoryFilterNames.Length];
            for (var i = 0; i < CategoryFilterNames.Length; i++)
            {
                _filterLabels[i] = new GUIContent($"{CategoryFilterNames[i]} ({counts[i]})");
            }
            RebuildFilteredList();
        }

        private void RebuildFilteredList()
        {
            _filteredIndices.Clear();
            for (var i = 0; i < _loadedPresets.Length; i++)
            {
                if (_activeFilter == 0 || (int)_loadedPresets[i].category == _activeFilter)
                    _filteredIndices.Add(i);
            }
        }

        #endregion

        #region IMGUI Drawing

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 28, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _hintStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 14, normal = { textColor = Muted } };
            _valueStyle = new GUIStyle(_hintStyle)
                { alignment = TextAnchor.MiddleRight, normal = { textColor = Text } };
            _miniLabelStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 11, alignment = TextAnchor.MiddleLeft, normal = { textColor = Muted } };
            _comboStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 12, alignment = TextAnchor.MiddleLeft, normal = { textColor = Accent } };
            _badgeStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _actionStyle = new GUIStyle(GUI.skin.button)
                { fontSize = 14, fontStyle = FontStyle.Bold };
            _filterStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _presetFallbackStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 13, normal = { textColor = Text } };
        }

        private void DrawStateBadge(float x, float y, float width, bool ready)
        {
            if (!ready) return;

            string text;
            Color color;
            if (_player.IsBroken)
            {
                text = "SHATTERED";
                color = CriticalColor;
            }
            else if (_player.GateRemaining > 0.05f)
            {
                text = _player.HasElemental ? "BURST!" : "DISCHARGE!";
                color = FlareFlashColor;
            }
            else if (_player.Integrity < 0.30f)
            {
                text = "CRITICAL";
                color = CriticalColor;
            }
            else if (_player.Energy <= 0.01f)
            {
                text = "PHYSICAL ONLY";
                color = CautionColor;
            }
            else if (_rechargeHeldButton || _rechargeHeldKey)
            {
                text = "CHARGING";
                color = EnergyColor;
            }
            else
            {
                text = _player.HasElemental && !_player.HasEnergy ? "ARCANE / ELEMENTAL" : (_player.HasElemental ? "HYBRID AURA" : "FIELD ACTIVE");
                color = _player.HasElemental ? ElementalColor : HealthyColor;
            }

            _stateBadge.text = text;
            _badgeStyle.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, 24f), _stateBadge, _badgeStyle);
        }

        private void StepPreset(int step)
        {
            if (_filteredIndices.Count == 0) return;
            var next = NextPresetIndex(_filteredIndices.IndexOf(_selectedPreset), _filteredIndices.Count, step);
            SelectPreset(_filteredIndices[next]);
            _presetScroll.y = RevealPresetRow(_presetScroll.y, next, PresetColumns, PresetRowHeight, MaxVisiblePresetRows);
        }

        private void HandleKeyboard(Event input, bool ready)
        {
            if (!ready) return;

            var step = PresetStep(input);
            if (input.type == EventType.KeyDown && input.keyCode == KeyCode.R)
            {
                if (_player.IsBroken) Repair();
                else _rechargeHeldKey = true;
                input.Use();
            }
            else if (input.type == EventType.KeyUp && input.keyCode == KeyCode.R)
            {
                _rechargeHeldKey = false;
                input.Use();
            }
            else if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Space)
            {
                Strike(_hitForce, heavy: input.shift);
                input.Use();
            }
            else if (input.type == EventType.KeyDown && input.keyCode == KeyCode.D)
            {
                Discharge();
                input.Use();
            }
            else if (input.type == EventType.KeyDown &&
                     (input.keyCode == KeyCode.Backspace || input.keyCode == KeyCode.Escape))
            {
                Repair();
                input.Use();
            }
            else if (step != 0)
            {
                StepPreset(step);
                input.Use();
            }
        }

        private void DrawStatusBars(float contentWidth, float top)
        {
            const float gap = 16f;
            var half = (contentWidth - gap) * 0.5f;

            var intPct = Mathf.RoundToInt(_player.Integrity * 100f);
            if (_displayedIntegrityPct != intPct || (_player.IsBroken && _integrityReadout.text != "BROKEN"))
            {
                _displayedIntegrityPct = intPct;
                _integrityReadout.text = _player.IsBroken ? "BROKEN" : $"{intPct}%";
            }
            var intColor = _player.IsBroken || _player.Integrity < 0.28f
                ? CriticalColor
                : _player.Integrity < 0.60f ? CautionColor : HealthyColor;
            var breakFlash = Mathf.Clamp01(1f - (Time.unscaledTime - _player.LastBreakFlash) / FlashDuration);
            DrawMeterBar(Margin, top, half, IntegrityTitle, _integrityReadout, _player.Integrity,
                Color.Lerp(intColor, FlareFlashColor, breakFlash * 0.6f));

            var enPct = Mathf.RoundToInt(_player.Energy * 100f);
            if (_displayedEnergyPct != enPct)
            {
                _displayedEnergyPct = enPct;
                _energyReadout.text = $"{enPct}%";
            }
            var enFlash = Mathf.Clamp01(1f - (Time.unscaledTime - _player.LastEnergyFlash) / FlashDuration);
            var rightX = Margin + half + gap;
            DrawMeterBar(rightX, top, half, EnergyTitle, _energyReadout, _player.Energy,
                Color.Lerp(_player.HasElemental ? ElementalColor : EnergyColor, FlareFlashColor, enFlash));

            _autoRegen = GUI.Toggle(new Rect(rightX + 94f, top, 108f, 18f), _autoRegen, AutoRegenLabel);
        }

        private void DrawMeterBar(float x, float y, float width, GUIContent label, GUIContent readout,
            float normalized, Color fillColor)
        {
            GUI.Label(new Rect(x, y, width, 18f), label, _hintStyle);
            GUI.Label(new Rect(x, y, width, 18f), readout, _valueStyle);

            var bar = new Rect(x, y + 20f, width, 20f);
            Fill(bar, Border);
            Fill(new Rect(bar.x + 1f, bar.y + 1f, bar.width - 2f, bar.height - 2f), Track);
            var fillWidth = Mathf.Clamp01(normalized) * (bar.width - 4f);
            if (fillWidth > 0.5f)
            {
                Fill(new Rect(bar.x + 2f, bar.y + 2f, fillWidth, bar.height - 4f), fillColor);
            }
        }

        private void DrawAudioChainStrip(float contentWidth, float top)
        {
            var strip = new Rect(Margin, top, contentWidth, 24f);
            Fill(strip, Track);
            Fill(new Rect(strip.x, strip.y, strip.width, 1f), Border);
            Fill(new Rect(strip.x, strip.yMax - 1f, strip.width, 1f), Border);

            const float pad = 8f;
            const float gap = 8f;
            const float labelW = 48f;
            var slotW = (contentWidth - 2f * pad - 4f * gap) / 5f;
            for (var i = 0; i < 5; i++)
            {
                var sx = Margin + pad + i * (slotW + gap);
                GUI.Label(new Rect(sx, top + 2f, labelW, 20f), MeterLabels[i], _miniLabelStyle);
                var meterRect = new Rect(sx + labelW, top + 7f, slotW - labelW, 10f);
                Fill(meterRect, Panel);
                var lvl = Mathf.Clamp01(_meterLevels[i] * 1.4f);
                if (lvl > 0.01f)
                {
                    var col = i == 1 ? CriticalColor
                        : i == 2 ? (_player.GateRemaining > 0.05f ? FlareFlashColor : EnergyColor)
                        : i == 3 ? ElementalColor
                        : Accent;
                    Fill(new Rect(meterRect.x + 1f, meterRect.y + 1f, (meterRect.width - 2f) * lvl, meterRect.height - 2f), col);
                }
            }
        }

        private void DrawSliders(float contentWidth, float top, bool ready)
        {
            const float gap = 14f;
            var colW = (contentWidth - gap) * 0.5f;
            var rightX = Margin + colW + gap;

            if (_displayedForce != _hitForce)
            {
                _displayedForce = _hitForce;
                _forceValue.text = $"{Mathf.RoundToInt(_hitForce * 100f)}%";
            }
            _hitForce = DrawSliderCell(Margin, top, colW, ForceLabel, _forceValue, _hitForce, 0.15f, 1f);

            if (!ready) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            GUI.Label(new Rect(rightX, top, colW, 24f), "Field coupling requires Shield Bus", _hintStyle);
#else
            if (_displayedCoupling != _player.Coupling)
            {
                _displayedCoupling = _player.Coupling;
                _couplingValue.text = $"{Mathf.RoundToInt(_player.Coupling * 100f)}%";
            }
            var nextCoupling = DrawSliderCell(rightX, top, colW, CouplingLabel, _couplingValue, _player.Coupling, 0f, 1f);
            if (nextCoupling != _player.Coupling)
            {
                _player.SetMix(nextCoupling, _player.ContinuousScale);
            }

#endif
            var row1Y = top + 40f;
            if (_displayedContScale != _player.ContinuousScale)
            {
                _displayedContScale = _player.ContinuousScale;
                _contScaleValue.text = $"{Mathf.RoundToInt(_player.ContinuousScale * 100f)}%";
            }
            var nextScale = DrawSliderCell(Margin, row1Y, colW, ContinuousScaleLabel, _contScaleValue, _player.ContinuousScale, 0f, 2.5f);
            if (nextScale != _player.ContinuousScale)
            {
                _player.SetMix(_player.Coupling, nextScale);
            }

        }

        private float DrawSliderCell(float x, float y, float width, GUIContent label, GUIContent valueLabel,
            float value, float min, float max)
        {
            GUI.Label(new Rect(x, y, width, 18f), label, _hintStyle);
            GUI.Label(new Rect(x, y, width, 18f), valueLabel, _valueStyle);
            return GUI.HorizontalSlider(new Rect(x, y + 20f, width, 16f), value, min, max);
        }

        private void DrawPresets(Rect bounds, Vector2 pointer, bool ready)
        {
            if (_filteredIndices.Count == 0) return;

            var totalRows = (_filteredIndices.Count + PresetColumns - 1) / PresetColumns;
            var contentHeight = totalRows * PresetRowHeight;
            var needsScroll = contentHeight > bounds.height + 1f;
            var viewWidth = needsScroll ? bounds.width - 18f : bounds.width;

            if (needsScroll)
                _presetScroll = GUI.BeginScrollView(bounds, _presetScroll, new Rect(0f, 0f, viewWidth, contentHeight), false, true);
            else
                GUI.BeginGroup(bounds);

            const float gap = 6f;
            var col = (viewWidth + gap) / PresetColumns;
            var localPointer = new Vector2(pointer.x - bounds.x + (needsScroll ? _presetScroll.x : 0f),
                pointer.y - bounds.y + (needsScroll ? _presetScroll.y : 0f));

            for (var i = 0; i < _filteredIndices.Count; i++)
            {
                var presetIdx = _filteredIndices[i];
                var rect = new Rect((i % PresetColumns) * col, (i / PresetColumns) * PresetRowHeight, col - gap, 24f);
                var selected = presetIdx == _selectedPreset;

                var clicked = _presetButton
                    ? _presetButton.Draw(rect, _presetLabels[presetIdx], selected)
                    : Button(rect, _presetLabels[presetIdx], _presetFallbackStyle, localPointer, ready, false, selected);
                if (clicked && ready) SelectPreset(presetIdx);
            }

            if (needsScroll) GUI.EndScrollView();
            else GUI.EndGroup();
        }

        private void DrawActions(float contentWidth, float top, float height, Vector2 pointer, bool ready)
        {
            const float gap = 8f;
            var btnW = (contentWidth - 4f * gap) / 5f;
            var wasEnabled = GUI.enabled;

            GUI.enabled = wasEnabled && ready && !_player.IsBroken;
            if (GUI.Button(new Rect(Margin, top, btnW, height), HitLabel, _actionStyle))
                Strike(_hitForce, heavy: false);

            if (GUI.Button(new Rect(Margin + (btnW + gap), top, btnW, height), HeavyHitLabel, _actionStyle))
                Strike(_hitForce, heavy: true);

            GUI.enabled = wasEnabled && ready && !_player.IsBroken && _player.Energy >= 0.08f;
            var prevBg = GUI.backgroundColor;
            if (_player.GateRemaining > 0.05f) GUI.backgroundColor = FlareFlashColor;
            if (GUI.Button(new Rect(Margin + 2f * (btnW + gap), top, btnW, height), DischargeLabel, _actionStyle))
                Discharge();
            GUI.backgroundColor = prevBg;

            var rechargeRect = new Rect(Margin + 3f * (btnW + gap), top, btnW, height);
            HandleHoldButton(rechargeRect, pointer, ready && !_player.IsBroken);
            GUI.enabled = wasEnabled && ready && !_player.IsBroken;
            prevBg = GUI.backgroundColor;
            if (_rechargeHeldButton || _rechargeHeldKey) GUI.backgroundColor = EnergyColor;
            GUI.Button(rechargeRect, RechargeLabel, _actionStyle);
            GUI.backgroundColor = prevBg;

            GUI.enabled = wasEnabled && ready;
            prevBg = GUI.backgroundColor;
            if (_player.IsBroken) GUI.backgroundColor = CautionColor;
            if (GUI.Button(new Rect(Margin + 4f * (btnW + gap), top, btnW, height), RepairLabel, _actionStyle))
                Repair();
            GUI.backgroundColor = prevBg;

            GUI.enabled = wasEnabled;
        }

        private void HandleHoldButton(Rect rect, Vector2 pointer, bool enabled)
        {
            var e = Event.current;
            if (!enabled)
            {
                if (_rechargeHeldButton)
                {
                    _rechargeHeldButton = false;
                    if (GUIUtility.hotControl == _rechargeControlId) GUIUtility.hotControl = 0;
                }
                return;
            }

            var id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(pointer))
            {
                _rechargeControlId = id;
                _rechargeHeldButton = true;
                GUIUtility.hotControl = id;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _rechargeHeldButton && GUIUtility.hotControl == _rechargeControlId)
            {
                _rechargeHeldButton = false;
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }

        private void UpdateMeters(float dt)
        {
            var decay = dt * 3.5f;
            for (var i = 0; i < _meterLevels.Length; i++)
                _meterLevels[i] = Mathf.Max(0f, _meterLevels[i] - decay);

            var now = Time.unscaledTime;
            if (now < _nextMeterUpdate) return;
            _nextMeterUpdate = now + MeterInterval;

            for (var i = 0; i < _meterReaders.Length; i++)
            {
                var reader = _meterReaders[i];
                if (reader == null || !reader.HasNewBlock) continue;

                var count = reader.Read(_meterScratch);
                if (count <= 0) continue;

                var peak = 0f;
                for (var s = 0; s < count; s++)
                {
                    var v = Mathf.Abs(_meterScratch[s]);
                    if (v > peak) peak = v;
                }
                if (peak > _meterLevels[i]) _meterLevels[i] = peak;
            }
        }

        #endregion

        #region Helpers


        #endregion
    }
}
