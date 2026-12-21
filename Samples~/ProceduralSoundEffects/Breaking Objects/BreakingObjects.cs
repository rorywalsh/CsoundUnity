// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Interactive UI showcase for <c>BreakingObjects.csd</c> (built on <c>Shared/UDOs/Fractures.udo</c>
    /// and <c>Shared/UDOs/Impacts.udo</c>).
    /// <para>
    /// The Object picker filters the shared profiles by breakability. The Surface picker
    /// keeps every profile because even an unbreakable body can receive a hit.
    /// Both the intact hit and the falling pieces use the selected surface.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class BreakingObjects : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        [SerializeField, Tooltip("Draws the preset buttons. Left empty, plain buttons are used.")]
        private PanelPresetButton _presetButton;

        [SerializeField, Tooltip("Optional explicit ImpactBodyAsset list; assets in Resources/ImpactBodies are loaded automatically.")]
        private ImpactBodyAsset[] _extraBodies;

        private const float Margin = 24f;
        private const float MacrosTop = 160f;
        private const float MacroRowHeight = 44f;
        private const int MacroColumns = 2;
        private const float PairBarGap = 8f;
        private const float PairBarHeight = 30f;
        private const float FilterRowHeight = 25f;
        private const float FilterRowGap = 5f;
        private const float RowHeight = 34f;
        private const int PresetColumns = 4;
        private const int MaxVisibleRows = 4;

        private static readonly GUIContent Title = new GUIContent(
            "Breaking Objects",
            "Choose what breaks and what it hits. Compare the first knock with the sound of the pieces landing.");
        private static readonly GUIContent Instructions = new GUIContent(
            "Space: Break   I: Hit   C: Sequence   L: Listen   Tab: Object/Surface   F1: Guide   H: Hide");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");
        private static readonly GUIContent BreakLabel = new GUIContent("Break",
            "Break the object against the selected surface and hear where the pieces land (Space).");

        private static readonly string[] FilterNames =
        {
            "All", "Metal", "Wood", "Glass", "Stone", "Plastic", "Leather",
            "Ceramic", "Rubber", "Granular", "Cardboard", "Fabric", "Ice", "Water"
        };

        // Canonical filter indices (0 = All, mat+1) shown when picking a breakable Object
        // (excludes Rubber=8, Granular=9, Water=13; all filters stay available for Surface).
        private static readonly int[] ObjectFilterIds = { 0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12 };

        private static readonly (GUIContent Label, string Channel, string Format, float Min, float Max, float Default)[] Macros =
        {
            (new GUIContent("Force", "Higher force gives a stronger hit and scatters the pieces faster."), "force", "0.00", 0.10f, 1f, 0.90f),
            (new GUIContent("Frangibility", "Higher values produce more fragments. On metal, try 0.5 for a bend and 1.2 for a break."), "frangibility", "0.00'×'", 0.20f, 2.20f, 1.00f),
            (new GUIContent("Drop Height", "Raise the drop height to hear a longer gap before the pieces land."), "height", "0.00' m'", 0.15f, 2.50f, 0.75f),
            (new GUIContent("Size Scale", "Larger objects sound deeper. This only changes the object that breaks."), "", "0.00'×'", 0.40f, 2.20f, 1.00f),
            (new GUIContent("Output Gain", "Master audition gain in dB."), "outputGain", "+0.0;-0.0;0.0' dB'", -18f, 6f, 0f),
        };

        private static readonly (GUIContent Label, string Channel, string Format, float Min, float Max, float Default)[] WoodMacros =
        {
            (new GUIContent("Skreeek", "How loudly the wood creaks before it splits."), "woodCreak", "0.00'×'", 0.25f, 2.20f, 1.00f),
            (new GUIContent("Noise/Bright", "Turn up for a brighter, rougher tear."), "woodNoise", "0.00'×'", 0.15f, 2.00f, 1.00f),
            (new GUIContent("Skreeek Len", "Turn up to stretch a short snap into a long rip."), "woodLen", "0.00'×'", 0.35f, 2.20f, 1.00f),
            (new GUIContent("Cricks Count", "How many small cracks you hear as the wood splits."), "woodCricks", "0.00'×'", 0.25f, 2.40f, 1.00f),
            (new GUIContent("Cricks Vol", "How loud the individual cracks are."), "woodCrickVol", "0.00'×'", 0.15f, 1.80f, 1.00f),
        };

        private const float WoodPanelHeight = 86f;

        private int _bodyEditVersion;
        private CsoundUnity _csound;
        private WaveformTrace _trace;
        private readonly List<ImpactBodyEntry> _allBodies = new List<ImpactBodyEntry>(80);
        private readonly List<int> _filteredIndices = new List<int>(80);
        private readonly ImpactPlayer _player = new ImpactPlayer();
        private readonly System.Random _random = new System.Random();

        private GUIContent[] _surfaceFilterLabels = Array.Empty<GUIContent>();
        private GUIContent[] _objectFilterLabels = Array.Empty<GUIContent>();
        private (float Value, GUIContent Label)[] _macroValues;
        private float[] _macroState;
        private (float Value, GUIContent Label)[] _woodValues;
        private float[] _woodState;
        private int _activeFilter;
        private int _selectedObj;
        private int _selectedSurface;
        private bool _editingSurface;
        private int _listenMode; // 0 = Both, 1 = Object only, 2 = Surface only
        private Vector2 _scroll;
        private bool _syncedOnce;

        private int _breakCount = 3;
        private float _seriesSeconds = 2.5f;
        private string _countLabel = "Breaks: 3";
        private string _durationLabel = "Duration: 2.5 s";
        private bool _visible = true;
        private bool _showGuide;

        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _macroValueStyle;
        private GUIStyle _breakStyle;
        private GUIStyle _smallBtnStyle;
        private GUIStyle _filterStyle;
        private GUIStyle _presetStyle;

        private bool Ready => _csound != null && _csound.IsInitialized && _csound.HasCompiled;

        #region Unity Messages

        // Script reload can discard the runtime-only player or GUI caches without calling Awake again.
        private void OnEnable()
        {
            if (_trace != null && _macroValues != null && _woodValues != null) return;
            _trace?.Dispose();
            _syncedOnce = false;
            _csound = GetComponent<CsoundUnity>();
            _trace = new WaveformTrace(_csound.GetAudioChannelReader("main_out_0"));

            _macroValues = new (float Value, GUIContent Label)[Macros.Length];
            var restoreMacros = _macroState != null && _macroState.Length == Macros.Length;
            if (!restoreMacros) _macroState = new float[Macros.Length];
            for (var i = 0; i < Macros.Length; i++)
            {
                if (!restoreMacros) _macroState[i] = Macros[i].Default;
                _macroValues[i] = (float.NaN, new GUIContent());
            }

            _woodValues = new (float Value, GUIContent Label)[WoodMacros.Length];
            var restoreWoodMacros = _woodState != null && _woodState.Length == WoodMacros.Length;
            if (!restoreWoodMacros) _woodState = new float[WoodMacros.Length];
            for (var i = 0; i < WoodMacros.Length; i++)
            {
                if (!restoreWoodMacros) _woodState[i] = WoodMacros[i].Default;
                _woodValues[i] = (float.NaN, new GUIContent());
            }

            LoadBodies();
        }

        private void Update()
        {
            if (!Ready) return;
            var version = ImpactBodyAsset.EditVersion;
            if (_bodyEditVersion != version)
            {
                _bodyEditVersion = version;
                var selected = _allBodies[_editingSurface ? _selectedSurface : _selectedObj];
                var followFilter = _activeFilter == selected.MaterialIndex + 1;
                if (ImpactBodyEntry.RefreshCategories(_allBodies))
                {
                    UpdateFilterLabels();
                    EnsureBreakableSelection();
                    if (followFilter)
                    {
                        _activeFilter = _allBodies[_editingSurface ? _selectedSurface : _selectedObj].MaterialIndex + 1;
                        if (!_editingSurface && Array.IndexOf(ObjectFilterIds, _activeFilter) < 0)
                            _activeFilter = 0;
                    }
                    RebuildFiltered();
                }
                if (_syncedOnce) PushBodyChannels();
            }

            if (!_syncedOnce)
            {
                _syncedOnce = true;
                PushAllChannelsToCsound();
            }
            if (_visible) _trace.Update();
        }

        private void OnDisable()
        {
            _trace?.Clear();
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
                input.Use();
            }

            var ready = Ready;
            var step = PresetStep(input);
            if (ready && input.type == EventType.KeyDown)
            {
                if (input.keyCode == KeyCode.Space)
                {
                    Break();
                    input.Use();
                }
                else if (input.keyCode == KeyCode.I)
                {
                    TestImpact();
                    input.Use();
                }
                else if (input.keyCode == KeyCode.C)
                {
                    ImpactToBreak();
                    input.Use();
                }
                else if (input.keyCode == KeyCode.Tab)
                {
                    SetEditingSurface(!_editingSurface);
                    input.Use();
                }
                else if (input.keyCode == KeyCode.L)
                {
                    CycleListenMode();
                    input.Use();
                }
                else if (step != 0)
                {
                    StepActiveBody(step);
                    input.Use();
                }
            }

            if (!_visible) return;

            EnsureStyles();

            var isWoodObject = _allBodies.Count > 0 && _allBodies[_selectedObj].MaterialIndex == (int)ImpactPairMaterial.Wood;
            var macroRows = (Macros.Length + MacroColumns - 1) / MacroColumns;
            var woodTop = MacrosTop + macroRows * MacroRowHeight + 2f;
            var pairBarTop = woodTop + (isWoodObject ? WoodPanelHeight + 6f : 2f);
            var filterTop = pairBarTop + PairBarHeight + PairBarGap;
            var gridTop = filterTop + FilterRowHeight * 2f + FilterRowGap + 10f;
            var visibleRows = Mathf.Clamp((_filteredIndices.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisibleRows);
            var gridHeight = visibleRows * RowHeight + 4f;
            var actionTop = gridTop + gridHeight + 10f;
            const float breakHeight = 40f;
            const float extraBtnHeight = 30f;
            var height = actionTop + 46f + breakHeight + 8f + extraBtnHeight + Margin;

            if (!PanelLayout.TryBegin(MinimumPanelWidth, height, 12f, out var layout, SampleRecording.BarHeight)) return;

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;
            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, height), Border);
            Fill(new Rect(1f, 1f, width - 2f, height - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), Accent);

            var pairTitle = _allBodies.Count > 0
                ? $"{_allBodies[_selectedObj].Name}  on  {_allBodies[_selectedSurface].Name}"
                : string.Empty;

            _recording.Draw(layout.Width, Title.text, pairTitle);
            DrawPresetHeader(new Rect(Margin, 17f, contentWidth, 51f), Title, _titleStyle, pairTitle);
            GUI.Label(new Rect(Margin, 73f, contentWidth - 104f, 25f), ready ? Instructions : Initialising, _hintStyle);
            DrawGuideToggle(new Rect(Margin + contentWidth - 96f, 72f, 96f, 24f), layout.Pointer, ref _showGuide);

            var traceBounds = new Rect(Margin, 107f, contentWidth, WaveformTrace.Height);
            Fill(traceBounds, Track);
            if (ready && _trace.HasTrace) _trace.Draw(traceBounds, Accent);
            else Fill(new Rect(traceBounds.x, traceBounds.center.y, traceBounds.width, 1f), Border);

            DrawMacros(contentWidth, ready);
            if (isWoodObject)
                DrawWoodMacros(new Rect(Margin, woodTop, contentWidth, WoodPanelHeight), layout.Pointer, ready);
            DrawPairBar(new Rect(Margin, pairBarTop, contentWidth, PairBarHeight), layout.Pointer, ready);

            var nextFilter = _activeFilter;
            if (_editingSurface)
            {
                nextFilter = FilterBar(new Rect(Margin, filterTop, contentWidth, FilterRowHeight),
                    _surfaceFilterLabels, 0, 7, nextFilter, _filterStyle, layout.Pointer);
                nextFilter = FilterBar(new Rect(Margin, filterTop + FilterRowHeight + FilterRowGap, contentWidth, FilterRowHeight),
                    _surfaceFilterLabels, 7, 7, nextFilter, _filterStyle, layout.Pointer);
            }
            else
            {
                // Object has fewer category buttons. Map the visible index back to the shared material list.
                var curObjPill = Array.IndexOf(ObjectFilterIds, _activeFilter);
                if (curObjPill < 0) curObjPill = 0;
                var nextObjPill = FilterBar(new Rect(Margin, filterTop, contentWidth, FilterRowHeight),
                    _objectFilterLabels, 0, 6, curObjPill, _filterStyle, layout.Pointer);
                nextObjPill = FilterBar(new Rect(Margin, filterTop + FilterRowHeight + FilterRowGap, contentWidth, FilterRowHeight),
                    _objectFilterLabels, 6, ObjectFilterIds.Length - 6, nextObjPill, _filterStyle, layout.Pointer);
                nextFilter = ObjectFilterIds[Mathf.Clamp(nextObjPill, 0, ObjectFilterIds.Length - 1)];
            }
            if (nextFilter != _activeFilter)
            {
                _activeFilter = nextFilter;
                _scroll = Vector2.zero;
                RebuildFiltered();
            }

            DrawPresets(new Rect(Margin, gridTop, contentWidth, gridHeight), layout.Pointer, ready);

            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            const float gap = 12f;
            var halfWidth = (contentWidth - gap) * 0.5f;
            var right = Margin + halfWidth + gap;

            GUI.Label(new Rect(Margin, actionTop, halfWidth, 20f), _countLabel, _hintStyle);
            GUI.Label(new Rect(right, actionTop, halfWidth, 20f), _durationLabel, _hintStyle);
            var count = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(Margin, actionTop + 22f, halfWidth, 18f), _breakCount, 2, 10));
            var seconds = 0.1f * Mathf.Round(GUI.HorizontalSlider(new Rect(right, actionTop + 22f, halfWidth, 18f), _seriesSeconds, 0.5f, 12f) * 10f);
            if (count != _breakCount)
            {
                _breakCount = count;
                _countLabel = $"Breaks: {count}";
            }
            if (!Mathf.Approximately(seconds, _seriesSeconds))
            {
                _seriesSeconds = seconds;
                _durationLabel = $"Duration: {seconds:0.0} s";
            }

            var buttonTop = actionTop + 46f;
            if (GUI.Button(new Rect(Margin, buttonTop, halfWidth, breakHeight), BreakLabel, _breakStyle))
                Break();
            if (GUI.Button(new Rect(right, buttonTop, halfWidth, breakHeight), new GUIContent("Multiple Breaks",
                "Spread the selected number of breaks over the chosen duration."), _breakStyle))
                ScheduleBreaks(_breakCount, _seriesSeconds);

            var extraTop = buttonTop + breakHeight + 8f;
            if (GUI.Button(new Rect(Margin, extraTop, halfWidth, extraBtnHeight), new GUIContent("Test Impact (Intact)",
                "Hear the object hit the surface without breaking (I)."), _smallBtnStyle))
                TestImpact();
            if (GUI.Button(new Rect(right, extraTop, halfWidth, extraBtnHeight), new GUIContent("Impact → Break (3 steps)",
                "Hear two knocks and then the break, with the same object and surface (C)."), _smallBtnStyle))
                ImpactToBreak();

            GUI.enabled = wasEnabled;
            DrawGuideOverlay(
                new Rect(0f, 0f, width, height),
                "Breaking Objects",
                "Object is what breaks. Surface is what it hits and where the pieces land. Unbreakable profiles appear only under Surface.",
                "Surface hardness affects every bounce, even when you mute the surface.\n" +
                "<b>Try it in 3D</b> — Exit Play Mode and open <b>MaterialImpacts3D.unity</b>.\n" +
                "Enter Play Mode and press <b>3</b> to drop the bottle. Press <b>3</b> again to repeat or <b>R</b> to reset all props. " +
                "<b>Physics Props → Glass Bottle</b> already has ImpactSurface and BreakableSurface. " +
                "Raise <b>Break Speed Threshold</b> on BreakableSurface to make the bottle harder to break.",
                "• Pick a <b>Wine Glass</b>. Press <b>Tab</b> to choose a surface.\n" +
                "• Press <b>C</b> for two hits and a break. Compare <b>Marble Tile</b> with <b>Heavy Carpet</b>.\n" +
                "• Press <b>L</b> to isolate each sound. Try a wood object for extra creak controls.",
                layout.Pointer, ref _showGuide);
            layout.End(height);
        }

        #endregion

        #region Public Methods

        /// <summary>Breaks the selected object against the current surface.</summary>
        public void Break()
        {
            if (!Ready || _allBodies.Count == 0) return;
            ScheduleBreak(0f, _macroState[0], _macroState[1], _macroState[2], 0.50f);
        }

        /// <summary>Plays an intact hit using the selected object and surface.</summary>
        public void TestImpact()
        {
            if (!Ready || _allBodies.Count == 0) return;
            ScheduleImpact(0f, Mathf.Clamp(_macroState[0] * 0.65f, 0.15f, 0.80f));
        }

        /// <summary>Schedules a soft hit, a stronger hit and a fracture on the same surface.</summary>
        public void ImpactToBreak()
        {
            if (!Ready || _allBodies.Count == 0) return;
            var f = _macroState[0];
            ScheduleImpact(0.00f, Mathf.Clamp(f * 0.38f, 0.14f, 0.55f));
            ScheduleImpact(0.68f, Mathf.Clamp(f * 0.70f, 0.25f, 0.80f));
            ScheduleBreak(1.40f, f, _macroState[1], _macroState[2], 0.50f);
        }

        #endregion

        #region Private Methods

        private void ScheduleBreaks(int count, float duration)
        {
            if (!Ready || _allBodies.Count == 0) return;
            var interval = count > 1 ? duration / (count - 1) : 0f;
            for (var i = 0; i < count; i++)
            {
                var delay = interval * i;
                if (i > 0 && i < count - 1)
                    delay += interval * RandRange(-0.35f, 0.35f);
                var f = Mathf.Clamp(_macroState[0] * RandRange(0.72f, 1.05f), 0.25f, 1f);
                var frang = Mathf.Clamp(_macroState[1] * RandRange(0.85f, 1.15f), 0.20f, 2.4f);
                var pan = RandRange(0.22f, 0.78f);
                ScheduleBreak(delay, f, frang, _macroState[2], pan);
            }
        }

        private void ScheduleBreak(float delay, float force, float frangibility, float heightMeters, float pan)
        {
            var obj = _allBodies[_selectedObj].Resolve().Scaled(_macroState[3]);
            var surface = _allBodies[_selectedSurface].Resolve();

            if (!_allBodies[_selectedObj].IsBreakable) return;
            _player.Fracture(_csound, obj, surface, force, frangibility, heightMeters, pan, delay);
        }

        private void ScheduleImpact(float delay, float force)
        {
            var obj = _allBodies[_selectedObj].Resolve().Scaled(_macroState[3]);
            var surface = _allBodies[_selectedSurface].Resolve();

            _player.HitBeforeBreak(_csound, obj, surface, force, delay);
        }

        private void LoadBodies()
        {
            _bodyEditVersion = ImpactBodyAsset.EditVersion;
            ImpactBodyEntry.Load(_allBodies, _extraBodies, PrettyName);
            UpdateFilterLabels();
            _selectedObj = FindDefaultBody("Glass Bottle", ImpactPairMaterial.Glass, 0);
            EnsureBreakableSelection();
            _selectedSurface = FindDefaultBody("Stone Slab", ImpactPairMaterial.Stone, Mathf.Min(1, _allBodies.Count - 1));
            RebuildFiltered();
        }

        private void UpdateFilterLabels()
        {
            var surfaceCounts = new int[FilterNames.Length];
            var objCounts = new int[FilterNames.Length];
            surfaceCounts[0] = _allBodies.Count;
            for (var i = 0; i < _allBodies.Count; i++)
            {
                var matSlot = _allBodies[i].MaterialIndex + 1;
                if (matSlot >= 1 && matSlot < surfaceCounts.Length) surfaceCounts[matSlot]++;
                if (_allBodies[i].IsBreakable)
                {
                    objCounts[0]++;
                    if (matSlot >= 1 && matSlot < objCounts.Length) objCounts[matSlot]++;
                }
            }

            _surfaceFilterLabels = new GUIContent[FilterNames.Length];
            for (var f = 0; f < FilterNames.Length; f++)
                _surfaceFilterLabels[f] = new GUIContent($"{FilterNames[f]} ({surfaceCounts[f]})");

            _objectFilterLabels = new GUIContent[ObjectFilterIds.Length];
            for (var k = 0; k < ObjectFilterIds.Length; k++)
            {
                var f = ObjectFilterIds[k];
                _objectFilterLabels[k] = new GUIContent($"{FilterNames[f]} ({objCounts[f]})");
            }
        }

        private void EnsureBreakableSelection()
        {
            if (_allBodies[_selectedObj].IsBreakable) return;
            var replacement = _allBodies.FindIndex(entry => entry.IsBreakable);
            if (replacement >= 0) _selectedObj = replacement;
        }

        private int FindDefaultBody(string preferredName, ImpactPairMaterial fallbackMat, int fallbackIdx)
        {
            for (var i = 0; i < _allBodies.Count; i++)
            {
                if (_allBodies[i].Name.IndexOf(preferredName, StringComparison.OrdinalIgnoreCase) >= 0)
                    return i;
            }
            for (var i = 0; i < _allBodies.Count; i++)
            {
                if (_allBodies[i].MaterialIndex == (int)fallbackMat)
                    return i;
            }
            return Mathf.Clamp(fallbackIdx, 0, Mathf.Max(0, _allBodies.Count - 1));
        }

        private void SetEditingSurface(bool editingSurface)
        {
            if (_editingSurface == editingSurface) return;
            _editingSurface = editingSurface;
            if (!_editingSurface && Array.IndexOf(ObjectFilterIds, _activeFilter) < 0)
                _activeFilter = 0;
            _scroll = Vector2.zero;
            RebuildFiltered();
        }

        private void RebuildFiltered()
        {
            _filteredIndices.Clear();
            for (var i = 0; i < _allBodies.Count; i++)
            {
                if (!_editingSurface && !_allBodies[i].IsBreakable) continue;
                if (_activeFilter == 0 || _allBodies[i].MaterialIndex == _activeFilter - 1)
                    _filteredIndices.Add(i);
            }
        }

        private void PushBodyChannels()
        {
            _player.SetBody(_csound, _allBodies[_selectedObj].Resolve().Scaled(_macroState[3]), false);
            _player.SetBody(_csound, _allBodies[_selectedSurface].Resolve(), true);
        }

        private void PushAllChannelsToCsound()
        {
            if (!Ready || _allBodies.Count == 0) return;
            PushBodyChannels();
            for (var i = 0; i < Macros.Length; i++)
            {
                if (!string.IsNullOrEmpty(Macros[i].Channel))
                    _csound.SetChannel(Macros[i].Channel, _macroState[i]);
            }
            for (var i = 0; i < WoodMacros.Length; i++)
                _csound.SetChannel(WoodMacros[i].Channel, _woodState[i]);
            _csound.SetChannel("listen", _listenMode);
        }

        private void CycleListenMode()
        {
            _listenMode = (_listenMode + 1) % 3;
            if (Ready) _csound.SetChannel("listen", _listenMode);
        }

        private void SelectBody(int bodyIndex)
        {
            if (bodyIndex < 0 || bodyIndex >= _allBodies.Count) return;
            if (!_editingSurface && !_allBodies[bodyIndex].IsBreakable) return;
            if (_editingSurface)
            {
                _selectedSurface = bodyIndex;
                _player.SetBody(_csound, _allBodies[_selectedSurface].Resolve(), true);
                TestImpact();
            }
            else
            {
                _selectedObj = bodyIndex;
                _player.SetBody(_csound, _allBodies[_selectedObj].Resolve().Scaled(_macroState[3]), false);
                Break();
            }
        }

        private void StepActiveBody(int delta)
        {
            if (_filteredIndices.Count == 0) return;
            var current = _editingSurface ? _selectedSurface : _selectedObj;
            var pos = _filteredIndices.IndexOf(current);
            var next = NextPresetIndex(pos, _filteredIndices.Count, delta);
            SelectBody(_filteredIndices[next]);
            _scroll.y = RevealPresetRow(_scroll.y, next, PresetColumns, RowHeight, MaxVisibleRows);
        }

        private float RandRange(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 36, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Muted } };
            _macroValueStyle = new GUIStyle(_hintStyle)
                { alignment = TextAnchor.MiddleRight, normal = { textColor = Text } };
            _breakStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold };
            _smallBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
            _presetStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 13, normal = { textColor = Text } };
            _filterStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
        }

        private void DrawMacros(float width, bool ready)
        {
            const float gap = 12f;
            var column = (width + gap) / MacroColumns;

            for (var i = 0; i < Macros.Length; i++)
            {
                var spec = Macros[i];
                var x = Margin + i % MacroColumns * column;
                var y = MacrosTop + i / MacroColumns * MacroRowHeight;
                var sliderWidth = column - gap;
                var value = _macroState[i];

                if (_macroValues[i].Value != value)
                {
                    _macroValues[i] = (value, new GUIContent(value.ToString(spec.Format, CultureInfo.InvariantCulture)));
                }

                GUI.Label(new Rect(x, y, sliderWidth, 20f), spec.Label, _hintStyle);
                GUI.Label(new Rect(x, y, sliderWidth, 20f), _macroValues[i].Label, _macroValueStyle);

                var next = GUI.HorizontalSlider(new Rect(x, y + 22f, sliderWidth, 18f), value, spec.Min, spec.Max);
                if (!Mathf.Approximately(next, value))
                {
                    _macroState[i] = next;
                    if (ready)
                    {
                        if (!string.IsNullOrEmpty(spec.Channel))
                            _csound.SetChannel(spec.Channel, next);
                        else if (i == 3 && _allBodies.Count > 0)
                            _player.SetBody(_csound, _allBodies[_selectedObj].Resolve().Scaled(next), false);
                    }
                }
            }
        }

        private void DrawWoodMacros(Rect bounds, Vector2 pointer, bool ready)
        {
            Fill(bounds, Border);
            Fill(new Rect(bounds.x + 1f, bounds.y + 1f, bounds.width - 2f, bounds.height - 2f), Track);

            const float padX = 10f;
            const float padY = 5f;
            const float gap = 12f;
            const int cols = 3;
            var innerW = bounds.width - 2f * padX;
            var colW = (innerW + gap) / cols;
            var rowH = 38f;

            for (var i = 0; i < WoodMacros.Length; i++)
            {
                var spec = WoodMacros[i];
                var x = bounds.x + padX + (i % cols) * colW;
                var y = bounds.y + padY + (i / cols) * rowH;
                var sliderW = colW - gap;
                var value = _woodState[i];

                if (_woodValues[i].Value != value)
                    _woodValues[i] = (value, new GUIContent(value.ToString(spec.Format, CultureInfo.InvariantCulture)));

                GUI.Label(new Rect(x, y, sliderW, 18f), spec.Label, _hintStyle);
                GUI.Label(new Rect(x, y, sliderW, 18f), _woodValues[i].Label, _macroValueStyle);

                var next = GUI.HorizontalSlider(new Rect(x, y + 19f, sliderW, 16f), value, spec.Min, spec.Max);
                if (!Mathf.Approximately(next, value))
                {
                    _woodState[i] = next;
                    if (ready) _csound.SetChannel(spec.Channel, next);
                }
            }

            // 6th slot (row 2, col 3): quick reset button back to 1.0x nominal wood skreeek.
            var rx = bounds.x + padX + 2 * colW;
            var ry = bounds.y + padY + rowH + 6f;
            var rw = colW - gap;
            if (Button(new Rect(rx, ry, rw, 26f), new GUIContent("Reset Skreeek (1.0×)"), _filterStyle, pointer, ready, false, false))
            {
                for (var i = 0; i < WoodMacros.Length; i++)
                {
                    _woodState[i] = WoodMacros[i].Default;
                    _woodValues[i] = (float.NaN, new GUIContent());
                    if (ready) _csound.SetChannel(WoodMacros[i].Channel, _woodState[i]);
                }
            }
        }

        private void DrawPairBar(Rect bounds, Vector2 pointer, bool ready)
        {
            const float gap = 8f;
            const float listenWidth = 167f;
            var slotWidth = (bounds.width - listenWidth - 2f * gap) * 0.5f;
            var objRect = new Rect(bounds.x, bounds.y, slotWidth, bounds.height);
            var surfaceRect = new Rect(objRect.xMax + gap, bounds.y, slotWidth, bounds.height);
            var listenRect = new Rect(surfaceRect.xMax + gap, bounds.y, listenWidth, bounds.height);

            var objName = _allBodies.Count > 0 ? _allBodies[_selectedObj].Name : "None";
            var surfaceName = _allBodies.Count > 0 ? _allBodies[_selectedSurface].Name : "None";

            if (Button(objRect, new GUIContent($"Object · {objName}",
                "What breaks. Only breakable profiles appear here. Select one to hear it break."), _presetStyle, pointer, ready, false, !_editingSurface))
                SetEditingSurface(false);
            if (Button(surfaceRect, new GUIContent($"Surface · {surfaceName}",
                "What the object hits and where the pieces land. All profiles are available, including unbreakable ones."), _presetStyle, pointer, ready, false, _editingSurface))
                SetEditingSurface(true);

            var listenLabel = _listenMode == 0 ? "Listen: Both"
                : _listenMode == 1 ? "Listen: Object only" : "Listen: Surface only";
            if (Button(listenRect, new GUIContent(listenLabel,
                "Hear both sounds or isolate one (L). Surface hardness still affects the bounces."), _filterStyle, pointer, ready, false, _listenMode != 0))
                CycleListenMode();
        }

        private void DrawPresets(Rect bounds, Vector2 pointer, bool ready)
        {
            if (_filteredIndices.Count == 0) return;

            var totalRows = (_filteredIndices.Count + PresetColumns - 1) / PresetColumns;
            var contentHeight = totalRows * RowHeight;
            var needsScroll = contentHeight > bounds.height + 1f;
            var viewWidth = needsScroll ? bounds.width - 18f : bounds.width;

            if (needsScroll)
                _scroll = GUI.BeginScrollView(bounds, _scroll, new Rect(0f, 0f, viewWidth, contentHeight), false, true);
            else
                GUI.BeginGroup(bounds);

            const float gap = 8f;
            var colWidth = (viewWidth + gap) / PresetColumns;
            var localPointer = new Vector2(
                pointer.x - bounds.x + (needsScroll ? _scroll.x : 0f),
                pointer.y - bounds.y + (needsScroll ? _scroll.y : 0f));

            var activeIdx = _editingSurface ? _selectedSurface : _selectedObj;

            for (var i = 0; i < _filteredIndices.Count; i++)
            {
                var bodyIdx = _filteredIndices[i];
                var entry = _allBodies[bodyIdx];
                var rect = new Rect(i % PresetColumns * colWidth, i / PresetColumns * RowHeight, colWidth - gap, 30f);
                var isSelected = bodyIdx == activeIdx;
                entry.Label.tooltip = _editingSurface
                    ? "Select this surface to hear an intact hit. Press Space to break the object on it."
                    : "Select this object to hear it break on the current surface.";
                var clicked = _presetButton
                    ? _presetButton.Draw(rect, entry.Label, isSelected)
                    : Button(rect, entry.Label, _presetStyle, localPointer, ready, false, isSelected);
                if (clicked && ready)
                    SelectBody(bodyIdx);
            }

            if (needsScroll) GUI.EndScrollView();
            else GUI.EndGroup();
        }

        private static string PrettyName(string assetName)
        {
            var idx = assetName.IndexOf('_');
            var raw = idx >= 0 && idx < assetName.Length - 1 ? assetName.Substring(idx + 1) : assetName;
            return SplitCamelCase(raw);
        }

        private static string SplitCamelCase(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new StringBuilder(input.Length + 6);
            sb.Append(input[0]);
            for (var i = 1; i < input.Length; i++)
            {
                var c = input[i];
                var prev = input[i - 1];
                if (char.IsUpper(c) && !char.IsUpper(prev) && prev != ' ')
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        #endregion
    }
}
