/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute,
sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or
substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

/*
 * StepUIBuilder — step-sequencer UI for Step-mode clips.
 *
 * Two-phase design:
 *   1. Edit time  — click "Generate UI" in the Inspector to build the hierarchy.
 *   2. Play time  — SequencerUIBase.Start() finds the Step behaviour and wires listeners.
 *
 * Inherits clip navigation, chip strip, BPM display, and all UI helpers from SequencerUIBase.
 */

#if USE_TIMELINES

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Csound.Unity.Utilities;

namespace Csound.Unity.Timelines
{

/// <summary>
/// Generates and manages the runtime UI for
/// <see cref="CsoundUnityScorePlayableBehaviour.ScoreMode.Step"/> clips.
/// Inherits clip navigation, chip strip, and UI primitives from <see cref="SequencerUIBase"/>.
/// </summary>
public class StepUIBuilder : SequencerUIBase
{
    #region Inner types

    /// <summary>
    /// The widgets of one cell in a step lane: the coloured square and the note name drawn on it.
    /// </summary>
    [Serializable]
    public class StepCellUI
    {
        /// <summary>
        /// The coloured square, tinted with <see cref="SequencerUIBase.activeColor"/> or <see cref="SequencerUIBase.inactiveColor"/>.
        /// </summary>
        public Image background;
        /// <summary>
        /// The note name shown inside the cell.
        /// </summary>
        public Text  pitchLabel;
    }

    /// <summary>
    /// The widgets of one step lane: its mute toggle and the row of cells.
    /// </summary>
    [Serializable]
    public class StepLaneUI
    {
        /// <summary>
        /// Turns the whole lane on and off.
        /// </summary>
        public Toggle     enableToggle;
        /// <summary>
        /// One entry per step, in playing order.
        /// </summary>
        public StepCellUI[] cells;
    }

    #endregion

    #region Fields

    /// <summary>
    /// Side of a step cell, in pixels.
    /// </summary>
    [Header("Layout")]
    [Tooltip("Side of a step cell, in pixels.")]
    public float stepButtonSize = 48f;
    /// <summary>
    /// Height of a lane row, in pixels.
    /// </summary>
    [Tooltip("Height of a lane row, in pixels.")]
    public float rowHeight      = 56f;
    /// <summary>
    /// Width of the lane label column, in pixels.
    /// </summary>
    [Tooltip("Width of the lane label column, in pixels.")]
    public float headerWidth    = 200f;

    [Header("Randomize defaults")]
    [Tooltip("Scale the randomiser picks notes from.")]
    [SerializeField] private int   _rndScaleIndex = 0;
    [Tooltip("Root note of that scale, 0 = C.")]
    [SerializeField] private int   _rndRootNote   = 0;
    [Tooltip("Lowest octave the randomiser uses.")]
    [SerializeField] private int   _rndOctMin     = 3;
    [Tooltip("Highest octave the randomiser uses.")]
    [SerializeField] private int   _rndOctMax     = 5;
    [Tooltip("Share of steps the randomiser turns on, 0 to 1.")]
    [SerializeField] private float _rndFill       = 0.6f;
    [Tooltip("Lowest velocity the randomiser writes.")]
    [SerializeField] private float _rndVelMin     = 0.6f;
    [Tooltip("Highest velocity the randomiser writes.")]
    [SerializeField] private float _rndVelMax     = 1.0f;
    [Tooltip("Randomise only the pitches, leaving which steps are on as they are.")]
    [SerializeField] private bool  _rndPitchOnly  = false;


    [HideInInspector][SerializeField] private StepLaneUI[] _laneUIs;
    [HideInInspector][SerializeField] private Slider       _midiSlider;
    [HideInInspector][SerializeField] private Text         _midiNoteLabel;

    [HideInInspector][SerializeField] private Dropdown _rndScaleDropdown;
    [HideInInspector][SerializeField] private Dropdown _rndRootDropdown;
    [HideInInspector][SerializeField] private Text     _rndOctMinLabel;
    [HideInInspector][SerializeField] private Button   _rndOctMinDecBtn;
    [HideInInspector][SerializeField] private Button   _rndOctMinIncBtn;
    [HideInInspector][SerializeField] private Text     _rndOctMaxLabel;
    [HideInInspector][SerializeField] private Button   _rndOctMaxDecBtn;
    [HideInInspector][SerializeField] private Button   _rndOctMaxIncBtn;
    [HideInInspector][SerializeField] private Toggle   _rndPitchOnlyToggle;
    [HideInInspector][SerializeField] private Slider   _rndFillSlider;
    [HideInInspector][SerializeField] private Slider   _rndVelMinSlider;
    [HideInInspector][SerializeField] private Slider   _rndVelMaxSlider;


    private List<CsoundUnityScorePlayableBehaviour.SequencerStep[]> _originalSteps;

    #endregion

    #region Abstract overrides

    /// <inheritdoc/>
    protected override CsoundUnityScorePlayableBehaviour.ScoreMode ChipMode
        => CsoundUnityScorePlayableBehaviour.ScoreMode.Step;

    /// <inheritdoc/>
    /// <param name="b">The behaviour to read.</param>
    /// <returns>The cycle length in seconds.</returns>
    protected override float GetNaturalCycleSeconds(CsoundUnityScorePlayableBehaviour b)
        => b.scoreInfo.stepCount
           * MusicUtils.DivisionToSeconds(Mathf.Max(1f, b.EffectiveBpm), b.scoreInfo.stepDivision);

    /// <inheritdoc/>
    /// <returns>The behaviour to show, or null when the controller has none in this mode.</returns>
    protected override CsoundUnityScorePlayableBehaviour FindBehaviour()
    {
        var all = controller.ScoreBehaviours
            .Where(b => b.scoreInfo.mode == CsoundUnityScorePlayableBehaviour.ScoreMode.Step)
            .ToList();
        return all.FirstOrDefault(b => b.IsCurrentlyActive) ?? all.FirstOrDefault();
    }

    /// <inheritdoc/>
    /// <param name="b">The behaviour the panel follows.</param>
    protected override void ApplyBehaviour(CsoundUnityScorePlayableBehaviour b)
    {
        var laneCount = b.scoreInfo.stepLanes?.Count ?? 0;
        // A panel built by an earlier version has the row but not the Restore button in it.
        bool missingRestore = _generatedRoot != null && _restoreButton == null;
        bool missingNavRow = _generatedRoot != null && _generatedRoot.transform.Find("ClipNavRow") == null;
        int uiSteps = (_laneUIs != null && _laneUIs.Length > 0 && _laneUIs[0].cells != null)
            ? _laneUIs[0].cells.Length : -1;
        bool stepCountChanged = uiSteps != -1 && uiSteps != b.scoreInfo.stepCount;
        if (_laneUIs == null || _laneUIs.Length != laneCount || _chipBorders == null || missingNavRow || stepCountChanged || missingRestore)
        {
            ClearListeners();
            GenerateUI(b.scoreInfo, b.TempoControlBpm);
        }
        WireListeners(b);
    }

    /// <inheritdoc/>
    protected override void ClearListeners()
    {
        if (_bpmSlider          != null) _bpmSlider.onValueChanged.RemoveAllListeners();
        if (_randomizeButton    != null) _randomizeButton.onClick.RemoveAllListeners();
        if (_closeBtn           != null) _closeBtn.onClick.RemoveAllListeners();
        if (_overlay            != null) _overlay.GetComponent<Button>()?.onClick.RemoveAllListeners();
        if (_popupEnabledToggle != null) _popupEnabledToggle.onValueChanged.RemoveAllListeners();
        if (_midiSlider         != null) _midiSlider.onValueChanged.RemoveAllListeners();
        if (_popupVelSlider     != null) _popupVelSlider.onValueChanged.RemoveAllListeners();
        if (_popupDurSlider     != null) _popupDurSlider.onValueChanged.RemoveAllListeners();
        if (_presetDropdown     != null) _presetDropdown.onValueChanged.RemoveAllListeners();
        if (_resetButton        != null) _resetButton.onClick.RemoveAllListeners();
        if (_restoreButton      != null) _restoreButton.onClick.RemoveAllListeners();
        if (_rndToggleButton    != null) _rndToggleButton.onClick.RemoveAllListeners();

        if (_rndScaleDropdown   != null) _rndScaleDropdown.onValueChanged.RemoveAllListeners();
        if (_rndRootDropdown    != null) _rndRootDropdown.onValueChanged.RemoveAllListeners();
        if (_rndOctMinDecBtn    != null) _rndOctMinDecBtn.onClick.RemoveAllListeners();
        if (_rndOctMinIncBtn    != null) _rndOctMinIncBtn.onClick.RemoveAllListeners();
        if (_rndOctMaxDecBtn    != null) _rndOctMaxDecBtn.onClick.RemoveAllListeners();
        if (_rndOctMaxIncBtn    != null) _rndOctMaxIncBtn.onClick.RemoveAllListeners();
        if (_rndPitchOnlyToggle != null) _rndPitchOnlyToggle.onValueChanged.RemoveAllListeners();
        if (_rndFillSlider      != null) _rndFillSlider.onValueChanged.RemoveAllListeners();
        if (_rndVelMinSlider    != null) _rndVelMinSlider.onValueChanged.RemoveAllListeners();
        if (_rndVelMaxSlider    != null) _rndVelMaxSlider.onValueChanged.RemoveAllListeners();

        if (_laneUIs == null) return;
        foreach (var ui in _laneUIs)
        {
            if (ui.enableToggle != null) ui.enableToggle.onValueChanged.RemoveAllListeners();
            if (ui.cells == null) continue;
            foreach (var cell in ui.cells)
            {
                if (cell?.background == null) continue;
                var btn = cell.background.GetComponent<Button>();
                if (btn != null) btn.onClick.RemoveAllListeners();
            }
        }
    }

    /// <inheritdoc/>
    /// <param name="b">The behaviour the controls write to.</param>
    protected override void WireListeners(CsoundUnityScorePlayableBehaviour b)
    {
        _behaviour = b;
        ClearListeners();

        if (_closeBtn != null) _closeBtn.onClick.AddListener(ClosePopup);
        if (_overlay  != null) _overlay.GetComponent<Button>()?.onClick.AddListener(ClosePopup);

        BindTempoControl(b);

        if (_presetDropdown != null)
            _presetDropdown.onValueChanged.AddListener(idx =>
            {
                if (idx <= 0) return;
                ApplyPreset(idx, b);
                _presetDropdown.SetValueWithoutNotify(0);
                _presetDropdown.RefreshShownValue();
                RefreshAll();
            });

        if (_randomizeButton != null)
            _randomizeButton.onClick.AddListener(() =>
            {
                controller.RandomizeSteps(b, _rndScaleIndex, _rndRootNote,
                    _rndOctMin, _rndOctMax, _rndFill, _rndVelMin, _rndVelMax, _rndPitchOnly);
                RefreshAll();
            });

        WireRandomizeControls();

        _allBehaviours = controller.ScoreBehaviours
            .Where(x => x.scoreInfo.mode == CsoundUnityScorePlayableBehaviour.ScoreMode.Step)
            .ToList();
        _clipIndex = Mathf.Max(0, _allBehaviours.IndexOf(b));
        BuildChips();

        if (_resetButton     != null) _resetButton.onClick.AddListener(ResetToOriginal);
        if (_restoreButton   != null) _restoreButton.onClick.AddListener(RestoreAutosave);
        if (_rndToggleButton != null) _rndToggleButton.onClick.AddListener(() =>
            _rndSection?.SetActive(!_rndSection.activeSelf));

        _originalSteps = b.scoreInfo.stepLanes
            .Select(l => l.steps != null
                ? (CsoundUnityScorePlayableBehaviour.SequencerStep[])l.steps.Clone()
                : new CsoundUnityScorePlayableBehaviour.SequencerStep[0])
            .ToList();

        var lanes = b.scoreInfo.stepLanes;
        for (int li = 0; li < _laneUIs.Length && li < lanes.Count; li++)
        {
            int capturedLi = li;
            var ui = _laneUIs[li];
            if (ui.enableToggle != null)
            {
                ui.enableToggle.SetIsOnWithoutNotify(lanes[li].enabled);
                ui.enableToggle.onValueChanged.AddListener(isOn =>
                    b.scoreInfo.stepLanes[capturedLi].enabled = isOn);
            }
        }

        for (int li = 0; li < _laneUIs.Length; li++)
        {
            var laneUI = _laneUIs[li];
            if (laneUI?.cells == null) continue;
            for (int si = 0; si < laneUI.cells.Length; si++)
            {
                int capturedLi = li, capturedSi = si;
                var cell = laneUI.cells[si];
                if (cell?.background == null) continue;
                var btn = cell.background.GetComponent<Button>();
                if (btn == null) continue;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() =>
                {
                    if (_behaviour == null) return;
                    var lane = _behaviour.scoreInfo.stepLanes[capturedLi];
                    var steps = lane.steps;
                    if (steps == null || capturedSi >= steps.Length) return;
                    if (!steps[capturedSi].enabled)
                    {
                        steps[capturedSi].enabled = true;
                        RefreshCell(capturedLi, capturedSi);
                        OpenPopup(capturedLi, capturedSi, cell.background.rectTransform);
                    }
                    else if (_popupLane != capturedLi || _popupStep != capturedSi)
                    {
                        OpenPopup(capturedLi, capturedSi, cell.background.rectTransform);
                    }
                    else
                    {
                        steps[capturedSi].enabled = false;
                        RefreshCell(capturedLi, capturedSi);
                        ClosePopup();
                    }
                });
            }
        }

        if (_popupEnabledToggle != null)
            _popupEnabledToggle.onValueChanged.AddListener(isOn =>
            {
                if (_popupLane < 0) return;
                b.scoreInfo.stepLanes[_popupLane].steps[_popupStep].enabled = isOn;
                RefreshCell(_popupLane, _popupStep);
            });

        if (_midiSlider != null)
            _midiSlider.onValueChanged.AddListener(v =>
            {
                if (_popupLane < 0 || _behaviour == null) return;
                int   midi = Mathf.RoundToInt(v);
                float hz   = MusicUtils.MidiToHz(midi);
                _behaviour.scoreInfo.stepLanes[_popupLane].steps[_popupStep].pitch = hz;
                if (_midiNoteLabel != null) _midiNoteLabel.text = MusicUtils.HzToNoteName(hz);
                RefreshCell(_popupLane, _popupStep);
            });

        if (_popupVelSlider != null)
            _popupVelSlider.onValueChanged.AddListener(v =>
            {
                if (_popupLane < 0) return;
                b.scoreInfo.stepLanes[_popupLane].steps[_popupStep].velocity = Mathf.Clamp01(v);
                if (_popupVelLabel != null) _popupVelLabel.text = v.ToString("F2");
            });

        if (_popupDurSlider != null)
            _popupDurSlider.onValueChanged.AddListener(v =>
            {
                if (_popupLane < 0) return;
                b.scoreInfo.stepLanes[_popupLane].steps[_popupStep].duration = Mathf.Max(0f, v);
                if (_popupDurLabel != null) _popupDurLabel.text = $"{v:F2}s";
            });

        RefreshAll();
    }

    #endregion

    #region UI Generation

    /// <summary>
    /// Creates the full UI hierarchy. Called from the Editor "Generate UI" button or
    /// automatically at runtime if the UI hasn't been generated yet.
    /// </summary>
    /// <param name="scoreInfo">The clip settings the panel is built for.</param>
    /// <param name="initialBpm">The tempo the slider starts at.</param>
    public void GenerateUI(CsoundUnityScorePlayableBehaviour.ScoreInfo scoreInfo, float initialBpm = 120f)
    {
        ClearUI();

        var lanes = scoreInfo.stepLanes;
        if (lanes == null || lanes.Count == 0) return;
        int steps = scoreInfo.stepCount;
        foreach (var l in lanes)
            if (l.steps != null && l.steps.Length > 0 && l.steps.Length < steps)
                steps = l.steps.Length;

        var panel = CreateSequencerPanel(container, "StepUI", "StepPanel", panelColor,
            headerWidth + steps * stepButtonSize + 16f, out var popupRoot);

#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEditor.Undo.RegisterCreatedObjectUndo(panel, "Generate Step UI");
#endif
        _generatedRoot = panel;

        float rowH = rowHeight - 4f;

        var navRow = CreateClipNavigation(panel.transform, out _chipRowRT);

        var resetBtnGO = CreateButton(navRow.transform, "Reset", 9, null, "ResetBtn");
        AddLE(resetBtnGO, minW: 40f, prefW: 40f);
        _resetButton = resetBtnGO.GetComponent<Button>();

        var restoreBtnGO = CreateButton(navRow.transform, "Restore", 9, null, "RestoreBtn");
        AddLE(restoreBtnGO, minW: 52f, prefW: 52f);
        _restoreButton = restoreBtnGO.GetComponent<Button>();
        restoreBtnGO.SetActive(false);

        _chipBorders = _chipFills = null;

        _bpmSlider = CreateBpmSlider(panel.transform, headerBgColor, initialBpm, out _bpmLabel);
        BuildSliderVisuals(_bpmSlider, activeColor);
        _bpmSlider.minValue = bpmMin; _bpmSlider.maxValue = bpmMax; _bpmSlider.value = initialBpm;

        _rndSection = BuildRandomizeSection(panel.transform);

        CreateStepHeader(panel.transform, steps, headerWidth, stepButtonSize);

        _laneUIs = new StepLaneUI[lanes.Count];

        for (int li = 0; li < lanes.Count; li++)
        {
            var lane       = lanes[li];

            var laneRow = CreatePanel(panel.transform, headerBgColor, $"Lane_{li}");
            AddLE(laneRow, minH: rowH, flexH: 1f);
            var laneHLG = laneRow.AddComponent<HorizontalLayoutGroup>();
            laneHLG.spacing = 4f;
            laneHLG.childForceExpandWidth  = false;
            laneHLG.childForceExpandHeight = true;
            laneHLG.childControlWidth      = true;
            laneHLG.childControlHeight     = true;

            var rh = CreatePanel(laneRow.transform,
                new Color(headerBgColor.r + 0.02f, headerBgColor.g + 0.02f, headerBgColor.b + 0.02f),
                $"LaneHeader_{li}");
            AddLE(rh, minW: headerWidth - 4f, prefW: headerWidth - 4f);

            var enableToggle = CreateCheckToggle(rh.transform, lane.enabled, null, $"EnableToggle_{li}");
            SetRectCenterY(enableToggle.gameObject, 4f, 24f, 24f);

            var nameLabel = CreateUIText(rh.transform, lane.label, 12, TextAnchor.MiddleLeft, "NameLabel");
            SetRectCenterY(nameLabel.gameObject, 32f, 80f, 20f);

            var instrLabel = CreateUIText(rh.transform, lane.instrN, 10, TextAnchor.MiddleLeft, "InstrLabel");
            instrLabel.color = new Color(0.55f, 0.55f, 0.55f);
            SetRectCenterY(instrLabel.gameObject, 120f, 40f, 18f);

            var defLabel = CreateUIText(rh.transform, MusicUtils.HzToNoteName(lane.defaultPitch), 9, TextAnchor.MiddleLeft, "DefLabel");
            defLabel.color = new Color(0.4f, 0.6f, 0.4f);
            SetRectCenterY(defLabel.gameObject, 160f, 36f, 16f);

            var cells = new StepCellUI[steps];
            for (int si = 0; si < steps; si++)
            {
                bool enabled = si < lane.steps.Length && lane.steps[si].enabled;
                Color initColor = enabled
                    ? VelocityColor(lane.steps[si].velocity > 0f ? lane.steps[si].velocity : lane.defaultVelocity)
                    : OffColor(si % 4 == 0);

                var cellBg  = CreatePanel(laneRow.transform, initColor, $"Cell_{li}_{si}");
                AddLE(cellBg, minW: 20f, prefW: stepButtonSize - 4f, flexW: 1f);
                var bgImg = cellBg.GetComponent<Image>();

                var pitchTxt = CreateUIText(cellBg.transform, StepPitchLabel(lane, si), 9, TextAnchor.MiddleCenter, $"Pitch_{li}_{si}");
                pitchTxt.raycastTarget = false;
                StretchFill(pitchTxt.gameObject);

                var btn = cellBg.AddComponent<Button>();
                btn.targetGraphic = bgImg;

                cells[si] = new StepCellUI { background = bgImg, pitchLabel = pitchTxt };
            }

            _laneUIs[li] = new StepLaneUI { enableToggle = enableToggle, cells = cells };
        }

        BuildPopup(popupRoot);
        TryPreBuildChips();
    }

    private GameObject BuildRandomizeSection(Transform parent)
    {
        const float rowH = 20f;
        var dim = new Color(0.6f, 0.6f, 0.6f);

        var bg = CreatePanel(parent, new Color(0.12f, 0.12f, 0.12f), "RandomizeBg");
        AddLE(bg, minH: rowH * 3 + 12f);
        var bgVLG = bg.AddComponent<VerticalLayoutGroup>();
        bgVLG.padding               = new RectOffset(4, 4, 2, 2);
        bgVLG.spacing               = 4f;
        bgVLG.childForceExpandWidth  = true;
        bgVLG.childForceExpandHeight = false;
        bgVLG.childControlWidth      = true;
        bgVLG.childControlHeight     = true;

        HorizontalLayoutGroup MakeRow(string name)
        {
            var row = new GameObject(name);
            row.transform.SetParent(bg.transform, false);
            row.AddComponent<RectTransform>();
            AddLE(row, minH: rowH);
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing               = 5f;
            hlg.childForceExpandWidth  = false;
            hlg.childForceExpandHeight = true;
            hlg.childControlWidth      = true;
            hlg.childControlHeight     = true;
            return hlg;
        }

        Text RndLabel(Transform t, string text)
        {
            var lbl = CreateUIText(t, text, 10, TextAnchor.MiddleLeft);
            lbl.color = dim;
            AddLE(lbl.gameObject, prefW: lbl.text.Length * 7f);
            return lbl;
        }

        // Row 0 — preset selector
        var presetRow = MakeRow("PresetRow").transform;
        _presetDropdown = CreateDropdown(presetRow,
            new List<string>(SequencerPresetCatalog.StepNames),
            0, null, "StepPresetDropdown", 10);
        _presetDropdown.GetComponent<Image>().color = new Color(0.18f, 0.26f, 0.18f);
        AddLE(_presetDropdown.gameObject, flexW: 1f, minH: 14f);

        // Row 1 — scale / root / octave
        var row1 = MakeRow("RndRow1").transform;

        RndLabel(row1, "Scale");
        _rndScaleDropdown = CreateDropdown(row1, new List<string>(CsoundUnityTimelineController.RandomizeScaleNames),
            _rndScaleIndex, null, "ScaleDropdown");
        AddLE(_rndScaleDropdown.gameObject, minW: 90f, prefW: 90f);

        RndLabel(row1, "Root");
        _rndRootDropdown = CreateDropdown(row1, new List<string>(CsoundUnityTimelineController.RandomizeRootNames),
            _rndRootNote, null, "RootDropdown");
        AddLE(_rndRootDropdown.gameObject, minW: 52f, prefW: 52f);

        var octGrp = new GameObject("OctGroup");
        octGrp.transform.SetParent(row1, false);
        octGrp.AddComponent<RectTransform>();
        var octHLG = octGrp.AddComponent<HorizontalLayoutGroup>();
        octHLG.spacing               = 3f;
        octHLG.childForceExpandWidth  = false;
        octHLG.childForceExpandHeight = true;
        octHLG.childControlWidth      = true;
        octHLG.childControlHeight     = true;

        var octLblT = CreateUIText(octGrp.transform, "Oct", 10, TextAnchor.MiddleLeft);
        octLblT.color = dim; AddLE(octLblT.gameObject, minW: 22f, prefW: 22f);

        var octMinValGO = CreateButton(octGrp.transform, _rndOctMin.ToString(), 11, null, "OctMinVal");
        AddLE(octMinValGO, minW: 22f, prefW: 22f);
        _rndOctMinLabel = octMinValGO.GetComponentInChildren<Text>();

        var omDec = CreateButton(octGrp.transform, "−", 10, null, "OctMinDec");
        AddLE(omDec, minW: 18f, prefW: 18f);
        _rndOctMinDecBtn = omDec.GetComponent<Button>();

        var omInc = CreateButton(octGrp.transform, "+", 10, null, "OctMinInc");
        AddLE(omInc, minW: 18f, prefW: 18f);
        _rndOctMinIncBtn = omInc.GetComponent<Button>();

        var dashT = CreateUIText(octGrp.transform, "–", 10, TextAnchor.MiddleCenter);
        dashT.color = dim; AddLE(dashT.gameObject, minW: 8f, prefW: 8f);

        var octMaxValGO = CreateButton(octGrp.transform, _rndOctMax.ToString(), 11, null, "OctMaxVal");
        AddLE(octMaxValGO, minW: 22f, prefW: 22f);
        _rndOctMaxLabel = octMaxValGO.GetComponentInChildren<Text>();

        var oxDec = CreateButton(octGrp.transform, "−", 10, null, "OctMaxDec");
        AddLE(oxDec, minW: 18f, prefW: 18f);
        _rndOctMaxDecBtn = oxDec.GetComponent<Button>();

        var oxInc = CreateButton(octGrp.transform, "+", 10, null, "OctMaxInc");
        AddLE(oxInc, minW: 18f, prefW: 18f);
        _rndOctMaxIncBtn = oxInc.GetComponent<Button>();

        var sp1 = new GameObject("Sp"); sp1.transform.SetParent(row1, false);
        sp1.AddComponent<RectTransform>(); AddLE(sp1, flexW: 1f);

        // Row 2 — pitches-only toggle / fill / velocity
        var row2 = MakeRow("RndRow2").transform;

        var poGrp = new GameObject("PitchOnlyGrp");
        poGrp.transform.SetParent(row2, false);
        poGrp.AddComponent<RectTransform>();
        var poHLG = poGrp.AddComponent<HorizontalLayoutGroup>();
        poHLG.spacing               = 4f;
        poHLG.childForceExpandWidth  = false;
        poHLG.childForceExpandHeight = true;
        poHLG.childControlWidth      = true;
        poHLG.childControlHeight     = true;
        AddLE(poGrp, minW: 108f, prefW: 108f);

        _rndPitchOnlyToggle = CreateCheckToggle(poGrp.transform, _rndPitchOnly, null, "PitchOnlyToggle");
        AddLE(_rndPitchOnlyToggle.gameObject, minW: 20f, prefW: 20f);
        var poLbl = CreateUIText(poGrp.transform, "Pitches only", 10, TextAnchor.MiddleLeft);
        poLbl.color = dim; AddLE(poLbl.gameObject, minW: 80f, prefW: 80f);

        RndLabel(row2, "Fill");

        var fillSliderGO = new GameObject("FillSlider"); fillSliderGO.transform.SetParent(row2, false);
        _rndFillSlider   = fillSliderGO.AddComponent<Slider>();
        AddLE(fillSliderGO, minW: 50f, flexW: 2f);
        BuildSliderVisuals(_rndFillSlider, new Color(0.5f, 0.5f, 0.7f));
        _rndFillSlider.minValue = 0f; _rndFillSlider.maxValue = 1f; _rndFillSlider.value = _rndFill;

        RndLabel(row2, "Vel");

        var velMinGO     = new GameObject("VelMinSlider"); velMinGO.transform.SetParent(row2, false);
        _rndVelMinSlider = velMinGO.AddComponent<Slider>();
        AddLE(velMinGO, minW: 40f, flexW: 1f);
        BuildSliderVisuals(_rndVelMinSlider, new Color(0.4f, 0.6f, 0.4f));
        _rndVelMinSlider.minValue = 0f; _rndVelMinSlider.maxValue = 1f; _rndVelMinSlider.value = _rndVelMin;

        var dashT2 = CreateUIText(row2, "–", 10, TextAnchor.MiddleCenter);
        dashT2.color = dim; AddLE(dashT2.gameObject, minW: 8f, prefW: 8f);

        var velMaxGO     = new GameObject("VelMaxSlider"); velMaxGO.transform.SetParent(row2, false);
        _rndVelMaxSlider = velMaxGO.AddComponent<Slider>();
        AddLE(velMaxGO, minW: 40f, flexW: 1f);
        BuildSliderVisuals(_rndVelMaxSlider, new Color(0.4f, 0.6f, 0.4f));
        _rndVelMaxSlider.minValue = 0f; _rndVelMaxSlider.maxValue = 1f; _rndVelMaxSlider.value = _rndVelMax;

        var rndBtnGO = CreateButton(row2, "Randomize!", 11, null, "RandomizeBtn");
        AddLE(rndBtnGO, minW: 80f, prefW: 80f);
        rndBtnGO.GetComponentInChildren<Text>().color = new Color(0.9f, 0.85f, 0.3f);
        _randomizeButton = rndBtnGO.GetComponent<Button>();

        return bg;
    }

    /// <summary>
    /// Binds (or re-binds) all Randomizer controls at runtime so UI hierarchies pre-generated in
    /// Edit Mode keep working in Play Mode after Unity discards non-persistent event listeners.
    /// </summary>
    private void WireRandomizeControls()
    {
        // Backwards compatibility for hierarchies generated before these refs were serialized.
        if (_rndSection != null)
        {
            var t = _rndSection.transform;
            if (_rndScaleDropdown == null || _rndRootDropdown == null)
            {
                var row1 = t.Find("RndRow1");
                if (row1 != null)
                {
                    var dds = row1.GetComponentsInChildren<Dropdown>(true);
                    if (_rndScaleDropdown == null && dds.Length > 0) _rndScaleDropdown = dds[0];
                    if (_rndRootDropdown  == null && dds.Length > 1) _rndRootDropdown  = dds[1];
                }
            }
            if (_rndOctMinLabel     == null) _rndOctMinLabel     = t.Find("RndRow1/OctGroup/OctMinVal")?.GetComponentInChildren<Text>();
            if (_rndOctMinDecBtn    == null) _rndOctMinDecBtn    = t.Find("RndRow1/OctGroup/OctMinDec")?.GetComponent<Button>();
            if (_rndOctMinIncBtn    == null) _rndOctMinIncBtn    = t.Find("RndRow1/OctGroup/OctMinInc")?.GetComponent<Button>();
            if (_rndOctMaxLabel     == null) _rndOctMaxLabel     = t.Find("RndRow1/OctGroup/OctMaxVal")?.GetComponentInChildren<Text>();
            if (_rndOctMaxDecBtn    == null) _rndOctMaxDecBtn    = t.Find("RndRow1/OctGroup/OctMaxDec")?.GetComponent<Button>();
            if (_rndOctMaxIncBtn    == null) _rndOctMaxIncBtn    = t.Find("RndRow1/OctGroup/OctMaxInc")?.GetComponent<Button>();
            if (_rndPitchOnlyToggle == null) _rndPitchOnlyToggle = t.Find("RndRow2/PitchOnlyGrp")?.GetComponentInChildren<Toggle>(true);
            if (_rndFillSlider      == null) _rndFillSlider      = t.Find("RndRow2/FillSlider")?.GetComponent<Slider>();
            if (_rndVelMinSlider    == null) _rndVelMinSlider    = t.Find("RndRow2/VelMinSlider")?.GetComponent<Slider>();
            if (_rndVelMaxSlider    == null) _rndVelMaxSlider    = t.Find("RndRow2/VelMaxSlider")?.GetComponent<Slider>();
        }

        if (_rndScaleDropdown != null)
        {
            _rndScaleDropdown.SetValueWithoutNotify(_rndScaleIndex);
            _rndScaleDropdown.onValueChanged.AddListener(idx => _rndScaleIndex = idx);
        }
        if (_rndRootDropdown != null)
        {
            _rndRootDropdown.SetValueWithoutNotify(_rndRootNote);
            _rndRootDropdown.onValueChanged.AddListener(idx => _rndRootNote = idx);
        }
        if (_rndOctMinLabel != null) _rndOctMinLabel.text = _rndOctMin.ToString();
        if (_rndOctMaxLabel != null) _rndOctMaxLabel.text = _rndOctMax.ToString();

        if (_rndOctMinDecBtn != null)
            _rndOctMinDecBtn.onClick.AddListener(() =>
            {
                _rndOctMin = Mathf.Clamp(_rndOctMin - 1, 0, 8);
                _rndOctMax = Mathf.Max(_rndOctMin, _rndOctMax);
                if (_rndOctMinLabel != null) _rndOctMinLabel.text = _rndOctMin.ToString();
                if (_rndOctMaxLabel != null) _rndOctMaxLabel.text = _rndOctMax.ToString();
            });
        if (_rndOctMinIncBtn != null)
            _rndOctMinIncBtn.onClick.AddListener(() =>
            {
                _rndOctMin = Mathf.Clamp(_rndOctMin + 1, 0, 8);
                _rndOctMax = Mathf.Max(_rndOctMin, _rndOctMax);
                if (_rndOctMinLabel != null) _rndOctMinLabel.text = _rndOctMin.ToString();
                if (_rndOctMaxLabel != null) _rndOctMaxLabel.text = _rndOctMax.ToString();
            });
        if (_rndOctMaxDecBtn != null)
            _rndOctMaxDecBtn.onClick.AddListener(() =>
            {
                _rndOctMax = Mathf.Clamp(Mathf.Max(_rndOctMax - 1, _rndOctMin), 0, 8);
                if (_rndOctMaxLabel != null) _rndOctMaxLabel.text = _rndOctMax.ToString();
            });
        if (_rndOctMaxIncBtn != null)
            _rndOctMaxIncBtn.onClick.AddListener(() =>
            {
                _rndOctMax = Mathf.Clamp(_rndOctMax + 1, 0, 8);
                if (_rndOctMaxLabel != null) _rndOctMaxLabel.text = _rndOctMax.ToString();
            });

        if (_rndPitchOnlyToggle != null)
        {
            _rndPitchOnlyToggle.SetIsOnWithoutNotify(_rndPitchOnly);
            _rndPitchOnlyToggle.onValueChanged.AddListener(isOn => _rndPitchOnly = isOn);
        }
        if (_rndFillSlider != null)
        {
            _rndFillSlider.SetValueWithoutNotify(_rndFill);
            _rndFillSlider.onValueChanged.AddListener(v => _rndFill = v);
        }
        if (_rndVelMinSlider != null)
        {
            _rndVelMinSlider.SetValueWithoutNotify(_rndVelMin);
            _rndVelMinSlider.onValueChanged.AddListener(v =>
            {
                _rndVelMin = v;
                if (_rndVelMax < v && _rndVelMaxSlider != null)
                {
                    _rndVelMax = v;
                    _rndVelMaxSlider.SetValueWithoutNotify(v);
                }
            });
        }
        if (_rndVelMaxSlider != null)
        {
            _rndVelMaxSlider.SetValueWithoutNotify(_rndVelMax);
            _rndVelMaxSlider.onValueChanged.AddListener(v => _rndVelMax = Mathf.Max(v, _rndVelMin));
        }
    }

    private void BuildPopup(Transform canvasRoot)
    {
        const float pw = 260f, ph = 210f;

        var overlayGO = new GameObject("PopupOverlay");
        overlayGO.transform.SetParent(canvasRoot, false);
        var overlayRT = overlayGO.AddComponent<RectTransform>();
        overlayRT.anchorMin = Vector2.zero; overlayRT.anchorMax = Vector2.one;
        overlayRT.offsetMin = overlayRT.offsetMax = Vector2.zero;
        var overlayImg = overlayGO.AddComponent<Image>(); overlayImg.color = Color.clear;
        var overlayBtn = overlayGO.AddComponent<Button>(); overlayBtn.transition = Selectable.Transition.None;
        overlayBtn.onClick.AddListener(ClosePopup);
        _overlay = overlayGO;
        overlayGO.transform.SetAsFirstSibling();

        var popupGO = CreatePanel(canvasRoot, popupBgColor, "StepPopup");
        var popupRT = popupGO.GetComponent<RectTransform>();
        popupRT.anchorMin = popupRT.anchorMax = new Vector2(0.5f, 0.5f);
        popupRT.pivot     = Vector2.zero;
        popupRT.sizeDelta = new Vector2(pw, ph);
        _popup = popupGO;

        var border = CreatePanel(popupGO.transform, new Color(0.35f, 0.35f, 0.35f), "Border");
        var borderRT = border.GetComponent<RectTransform>();
        borderRT.anchorMin = Vector2.zero; borderRT.anchorMax = Vector2.one;
        borderRT.offsetMin = new Vector2(-1f, -1f); borderRT.offsetMax = new Vector2(1f, 1f);
        border.transform.SetAsFirstSibling();

        _popupTitle = CreateUIText(popupGO.transform, "Step", 13, TextAnchor.MiddleLeft, "Title");
        _popupTitle.fontStyle = FontStyle.Bold;
        SetRectTL(_popupTitle.gameObject, 10f, -6f, pw - 46f, 28f);

        var closeBtnGO = CreateButton(popupGO.transform, "×", 18, null);
        _closeBtn = closeBtnGO.GetComponent<Button>();
        SetRectTL(closeBtnGO, pw - 36f, -4f, 28f, 28f);

        var onLbl = CreateUIText(popupGO.transform, "On", 12, TextAnchor.MiddleLeft);
        onLbl.color = new Color(0.7f, 0.7f, 0.7f);
        SetRectTL(onLbl.gameObject, 10f, -42f, 30f, 24f);
        _popupEnabledToggle = CreateCheckToggle(popupGO.transform, false, null, "EnabledToggle");
        SetRectTL(_popupEnabledToggle.gameObject, 42f, -44f, 24f, 24f);

        var noteLbl = CreateUIText(popupGO.transform, "Note", 12, TextAnchor.MiddleLeft);
        noteLbl.color = new Color(0.7f, 0.7f, 0.7f);
        SetRectTL(noteLbl.gameObject, 10f, -78f, 40f, 28f);
        _midiNoteLabel = CreateUIText(popupGO.transform, "C4", 11, TextAnchor.MiddleCenter, "MidiNoteLabel");
        _midiNoteLabel.color = new Color(0.4f, 0.9f, 0.5f);
        SetRectTL(_midiNoteLabel.gameObject, 54f, -78f, 36f, 28f);
        var midiSliderGO = new GameObject("MidiSlider"); midiSliderGO.transform.SetParent(popupGO.transform, false);
        _midiSlider = midiSliderGO.AddComponent<Slider>();
        SetRectTL(midiSliderGO, 94f, -82f, pw - 104f, 20f);
        BuildSliderVisuals(_midiSlider, new Color(0.4f, 0.6f, 0.9f));
        _midiSlider.minValue = 0f; _midiSlider.maxValue = 127f; _midiSlider.wholeNumbers = true;

        var velLbl = CreateUIText(popupGO.transform, "Vel", 12, TextAnchor.MiddleLeft);
        velLbl.color = new Color(0.7f, 0.7f, 0.7f);
        SetRectTL(velLbl.gameObject, 10f, -118f, 34f, 24f);
        var velSliderGO = new GameObject("VelSlider"); velSliderGO.transform.SetParent(popupGO.transform, false);
        _popupVelSlider = velSliderGO.AddComponent<Slider>();
        SetRectTL(velSliderGO, 50f, -120f, pw - 110f, 20f);
        BuildSliderVisuals(_popupVelSlider, activeColor);
        _popupVelSlider.minValue = 0f; _popupVelSlider.maxValue = 1f;
        _popupVelLabel = CreateUIText(popupGO.transform, "0.80", 11, TextAnchor.MiddleLeft, "VelLabel");
        SetRectTL(_popupVelLabel.gameObject, pw - 54f, -118f, 46f, 24f);

        var durLbl = CreateUIText(popupGO.transform, "Dur", 12, TextAnchor.MiddleLeft);
        durLbl.color = new Color(0.7f, 0.7f, 0.7f);
        SetRectTL(durLbl.gameObject, 10f, -152f, 34f, 24f);
        var durSliderGO = new GameObject("DurSlider"); durSliderGO.transform.SetParent(popupGO.transform, false);
        _popupDurSlider = durSliderGO.AddComponent<Slider>();
        SetRectTL(durSliderGO, 50f, -154f, pw - 110f, 20f);
        BuildSliderVisuals(_popupDurSlider, new Color(0.3f, 0.5f, 0.8f));
        _popupDurSlider.minValue = 0f; _popupDurSlider.maxValue = 2f;
        _popupDurLabel = CreateUIText(popupGO.transform, "0.25s", 11, TextAnchor.MiddleLeft, "DurLabel");
        SetRectTL(_popupDurLabel.gameObject, pw - 54f, -152f, 46f, 24f);

        var hint = CreateUIText(popupGO.transform, "Vel / Dur = 0 → use lane default", 9, TextAnchor.MiddleCenter);
        hint.color = new Color(0.42f, 0.42f, 0.42f);
        SetRectTL(hint.gameObject, 0f, -184f, pw, 18f);

        _overlay.SetActive(false);
        _popup.SetActive(false);
    }

    /// <inheritdoc/>
    public override void ClearUI()
    {
        base.ClearUI();
        _laneUIs            = null;
        _midiSlider         = null;
        _midiNoteLabel      = null;
        _rndScaleDropdown   = null;
        _rndRootDropdown    = null;
        _rndOctMinLabel     = null;
        _rndOctMinDecBtn    = null;
        _rndOctMinIncBtn    = null;
        _rndOctMaxLabel     = null;
        _rndOctMaxDecBtn    = null;
        _rndOctMaxIncBtn    = null;
        _rndPitchOnlyToggle = null;
        _rndFillSlider      = null;
        _rndVelMinSlider    = null;
        _rndVelMaxSlider    = null;
    }

    #endregion

    private void ResetToOriginal()
    {
        if (_behaviour == null || _originalSteps == null) return;
        var lanes = _behaviour.scoreInfo.stepLanes;
        for (int li = 0; li < _originalSteps.Count && li < lanes.Count; li++)
            _originalSteps[li].CopyTo(lanes[li].steps, 0);
        RefreshAll();
    }

    #region Popup

    private void OpenPopup(int lane, int step, RectTransform buttonRT)
    {
        if (_behaviour == null || _popup == null) return;
        var lanes = _behaviour.scoreInfo.stepLanes;
        if (lane >= lanes.Count) return;
        var l = lanes[lane];
        if (l.steps == null || step >= l.steps.Length) return;

        // Lock auto-follow to the current clip while the popup is open
        if (_manuallySelectedIdx < 0) _manuallySelectedIdx = _clipIndex;

        _popupLane = lane;
        _popupStep = step;

        if (_popupTitle         != null) _popupTitle.text = $"{l.label}  ·  Step {step + 1}";
        if (_popupEnabledToggle != null) _popupEnabledToggle.SetIsOnWithoutNotify(l.steps[step].enabled);

        float hz   = l.steps[step].pitch > 0f ? l.steps[step].pitch : l.defaultPitch;
        int   midi = MusicUtils.HzToMidi(hz);
        if (_midiSlider    != null) _midiSlider.SetValueWithoutNotify(midi);
        if (_midiNoteLabel != null) _midiNoteLabel.text = MusicUtils.HzToNoteName(hz);

        float vel = l.steps[step].velocity;
        if (_popupVelSlider != null) _popupVelSlider.SetValueWithoutNotify(vel);
        if (_popupVelLabel  != null) _popupVelLabel.text = vel.ToString("F2");

        float dur = l.steps[step].duration;
        if (_popupDurSlider != null) _popupDurSlider.SetValueWithoutNotify(dur);
        if (_popupDurLabel  != null) _popupDurLabel.text = $"{dur:F2}s";

        PositionPopup(buttonRT);
        _overlay.SetActive(true);
        _popup.SetActive(true);
        _popup.transform.SetAsLastSibling();
    }

    #endregion

    #region Refresh

    /// <summary>Refreshes all step cell colors and the BPM slider from the current behaviour.</summary>
    public void RefreshAll()
    {
        if (_behaviour == null || _laneUIs == null) return;
        var lanes = _behaviour.scoreInfo.stepLanes;
        for (int li = 0; li < _laneUIs.Length && li < lanes.Count; li++)
            for (int si = 0; si < _laneUIs[li].cells.Length; si++)
                RefreshCell(li, si);
        RefreshTempoControl(_behaviour);
    }

    private void RefreshCell(int lane, int step)
    {
        if (_behaviour == null || _laneUIs == null) return;
        if (lane >= _laneUIs.Length || step >= _laneUIs[lane].cells.Length) return;
        var cell = _laneUIs[lane].cells[step];
        if (cell == null) return;

        var lanes = _behaviour.scoreInfo.stepLanes;
        if (lane >= lanes.Count) return;
        var l = lanes[lane];

        bool en = step < l.steps.Length && l.steps[step].enabled;
        if (cell.background != null)
            cell.background.color = en
                ? VelocityColor(l.steps[step].velocity > 0f ? l.steps[step].velocity : l.defaultVelocity)
                : OffColor(step % 4 == 0);
        if (cell.pitchLabel != null) cell.pitchLabel.text = StepPitchLabel(l, step);
    }

    private static string StepPitchLabel(CsoundUnityScorePlayableBehaviour.StepLane lane, int step)
    {
        if (step >= lane.steps.Length || !lane.steps[step].enabled) return "";
        float hz = lane.steps[step].pitch;
        return hz > 0f ? MusicUtils.HzToNoteName(hz) : MusicUtils.HzToNoteName(lane.defaultPitch);
    }

    #endregion

    #region Preset application

    private static void ApplyPreset(int idx, CsoundUnityScorePlayableBehaviour b)
    {
        if (idx <= 0 || idx >= SequencerPresetCatalog.StepNames.Count) return;
        var pLanes = SequencerPresetCatalog.GetStepPreset(idx).lanes;
        var lanes  = b.scoreInfo.stepLanes;
        for (int li = 0; li < pLanes.Length && li < lanes.Count; li++)
        {
            var pl    = pLanes[li];
            var lane  = lanes[li];
            int count = Mathf.Min(pl.steps.Length, lane.steps.Length);
            for (int si = 0; si < count; si++)
            {
                var ps = pl.steps[si];
                lane.steps[si].enabled  = ps.on;
                lane.steps[si].pitch    = ps.on ? MusicUtils.MidiToHz(ps.midi) : 0f;
                lane.steps[si].velocity = ps.vel;
                lane.steps[si].duration = ps.dur;
            }
        }
    }

    #endregion

    #region UI helpers

    private Dropdown CreateDropdown(Transform parent, List<string> options, int initial, Action<int> onChange, string name = "Dropdown", int fontSize = 12)
        => CreateDropdownControl(parent, activeColor, options, initial, onChange, name, fontSize);

    private static void BuildSliderVisuals(Slider slider, Color fillColor)
        => BuildSliderControl(slider, fillColor, new Color(0.22f, 0.22f, 0.22f), "Bg", "FillArea", "HandleArea", 12f);

    #endregion
}

} // namespace Csound.Unity.Timelines

#endif
