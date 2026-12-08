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

#if USE_TIMELINES

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.UI;
using Csound.Unity.Utilities;

namespace Csound.Unity.Timelines
{

/// <summary>
/// Shared foundation for <see cref="StepUIBuilder"/> and <see cref="PatternUIBuilder"/>.
/// Owns the clip-navigation chip strip, the BPM display, and all UI-helper primitives that
/// are byte-for-byte identical in both concrete builders.
///
/// Subclasses implement the abstract interface to supply mode-specific behaviour:
/// which clips to show, how long a natural cycle is, and how to wire/clear listeners.
/// </summary>
public abstract class SequencerUIBase : MonoBehaviour
{
    #region Inspector

    /// <summary>
    /// The controller whose score behaviours the panel reads and writes. Found in the scene when left empty.
    /// </summary>
    [Tooltip("CsoundUnityTimelineController to read behaviours from. Auto-found if null.")]
    public CsoundUnityTimelineController controller;

    /// <summary>
    /// Where the generated panel is parented. A full screen Canvas is created when left empty.
    /// </summary>
    [Tooltip("Parent RectTransform for the generated panel. A Canvas is auto-created if null.")]
    public RectTransform container;

    /// <summary>
    /// Lowest value of the BPM slider.
    /// </summary>
    [Header("BPM")]
    [Tooltip("Lowest value of the BPM slider.")]
    public float bpmMin = 40f;
    /// <summary>
    /// Highest value of the BPM slider.
    /// </summary>
    [Tooltip("Highest value of the BPM slider.")]
    public float bpmMax = 300f;

    /// <summary>
    /// Colour of a step that is on.
    /// </summary>
    [Header("Colors")]
    [Tooltip("Colour of a step that is on.")]
    public Color activeColor   = new Color(0.20f, 0.70f, 0.20f);
    /// <summary>
    /// Colour of a step that is off.
    /// </summary>
    [Tooltip("Colour of a step that is off.")]
    public Color inactiveColor = new Color(0.15f, 0.15f, 0.15f);
    /// <summary>
    /// Background colour of the panel.
    /// </summary>
    [Tooltip("Background of the generated panel.")]
    public Color panelColor    = new Color(0.10f, 0.10f, 0.10f, 0.92f);
    /// <summary>
    /// Background colour of the header row and of the lane labels.
    /// </summary>
    [Tooltip("Background of the header row and of the lane labels.")]
    public Color headerBgColor = new Color(0.18f, 0.18f, 0.18f, 1.00f);
    /// <summary>
    /// Background colour of the per step popup.
    /// </summary>
    [Tooltip("Background of the per step popup.")]
    public Color popupBgColor  = new Color(0.14f, 0.14f, 0.14f, 0.98f);

    #endregion

    #region Serialized refs

    /// <summary>The root the builder generated, kept so it can be torn down and built again.</summary>
    [HideInInspector][SerializeField] protected GameObject _generatedRoot;
    /// <summary>The slider that sets the clip's tempo.</summary>
    [HideInInspector][SerializeField] protected Slider     _bpmSlider;
    /// <summary>The label that reads the tempo back.</summary>
    [HideInInspector][SerializeField] protected Text       _bpmLabel;
    /// <summary>The button that randomizes the pattern.</summary>
    [HideInInspector][SerializeField] protected Button     _randomizeButton;
    /// <summary>The section holding the randomize controls, shown only while they are on.</summary>
    [HideInInspector][SerializeField] protected GameObject _rndSection;
    /// <summary>The button that shows and hides that section.</summary>
    [HideInInspector][SerializeField] protected Button     _rndToggleButton;
    /// <summary>The dropdown that picks a preset.</summary>
    [HideInInspector][SerializeField] protected Dropdown   _presetDropdown;
    /// <summary>The button that clears the pattern.</summary>
    [HideInInspector][SerializeField] protected Button     _resetButton;
    /// <summary>The button that puts back the state a graph rebuild would have lost.</summary>
    [HideInInspector][SerializeField] protected Button     _restoreButton;
    /// <summary>The per step popup.</summary>
    [HideInInspector][SerializeField] protected GameObject _popup;
    /// <summary>The full screen catcher that closes the popup when clicked outside it.</summary>
    [HideInInspector][SerializeField] protected GameObject _overlay;
    /// <summary>The popup's close button.</summary>
    [HideInInspector][SerializeField] protected Button     _closeBtn;
    /// <summary>The popup's title, which names the step it is editing.</summary>
    [HideInInspector][SerializeField] protected Text       _popupTitle;
    /// <summary>The popup's switch for whether the step sounds.</summary>
    [HideInInspector][SerializeField] protected Toggle     _popupEnabledToggle;
    /// <summary>The popup's velocity slider.</summary>
    [HideInInspector][SerializeField] protected Slider     _popupVelSlider;
    /// <summary>The label that reads that velocity back.</summary>
    [HideInInspector][SerializeField] protected Text       _popupVelLabel;
    /// <summary>The popup's duration slider.</summary>
    [HideInInspector][SerializeField] protected Slider     _popupDurSlider;
    /// <summary>The label that reads that duration back.</summary>
    [HideInInspector][SerializeField] protected Text       _popupDurLabel;
    /// <summary>The row the clip chips are laid out in.</summary>
    [HideInInspector][SerializeField] protected RectTransform _chipRowRT;
    /// <summary>The border of each clip chip, which marks the selected one.</summary>
    [HideInInspector][SerializeField] protected Image[]       _chipBorders;
    /// <summary>The fill of each clip chip, which marks the one playing.</summary>
    [HideInInspector][SerializeField] protected Image[]       _chipFills;

    #endregion

    #region Runtime state

    /// <summary>The behaviour the panel is showing.</summary>
    protected CsoundUnityScorePlayableBehaviour _behaviour;
    /// <summary>Every behaviour the controller collected, in the order the graph holds them.</summary>
    protected List<CsoundUnityScorePlayableBehaviour> _allBehaviours;
    /// <summary>The index of the shown behaviour in that list, or -1 for none.</summary>
    protected int _clipIndex           = -1;
    /// <summary>The chip the user picked, which keeps the panel from following the playhead. -1 for none.</summary>
    protected int _manuallySelectedIdx = -1;
    /// <summary>
    /// Which clip the chip selection belongs to. The index alone does not survive a graph rebuild: the
    /// clips can be reordered, added to or removed, and the same position is then another clip.
    /// </summary>
    protected int _selectedClipAssetId  = 0;
    /// <summary>The last index seen playing, to notice when it changes. -1 for none.</summary>
    protected int _lastPlayingIdx      = -1;
    /// <summary>The lane the popup is editing, or -1 while it is closed.</summary>
    protected int _popupLane           = -1;
    /// <summary>The step the popup is editing, or -1 while it is closed.</summary>
    protected int _popupStep           = -1;

    private float _lastDisplayedBpm = float.NaN;
    private bool  _lastSharedTempo;
    private bool  _lastCanEditTempo;

    #endregion

    #region Abstract interface

    /// <summary>The <see cref="CsoundUnityScorePlayableBehaviour.ScoreMode"/> this builder filters on.</summary>
    protected abstract CsoundUnityScorePlayableBehaviour.ScoreMode ChipMode { get; }

    /// <summary>Duration in seconds of one natural (un-stretched) loop cycle for <paramref name="b"/>.</summary>
    /// <param name="b">The behaviour to read.</param>
    /// <returns>The cycle length in seconds.</returns>
    protected abstract float GetNaturalCycleSeconds(CsoundUnityScorePlayableBehaviour b);

    /// <summary>Returns the most appropriate behaviour to display from the controller's collected set.</summary>
    /// <returns>The behaviour to show, or null when the controller has none for this mode.</returns>
    protected abstract CsoundUnityScorePlayableBehaviour FindBehaviour();

    /// <summary>Rebuild or regenerate the UI if needed, then wire listeners for <paramref name="b"/>.</summary>
    /// <param name="b">The behaviour to read.</param>
    protected abstract void ApplyBehaviour(CsoundUnityScorePlayableBehaviour b);

    /// <summary>Wire all UI event listeners to <paramref name="b"/>.</summary>
    /// <param name="b">The behaviour to read.</param>
    protected abstract void WireListeners(CsoundUnityScorePlayableBehaviour b);

    /// <summary>Remove all dynamic event listeners before a behaviour swap.</summary>
    protected abstract void ClearListeners();

    #endregion

    #region Unity lifecycle

    /// <summary>Finds the controller if the scene did not set one, and listens for the behaviours it collects.</summary>
    protected virtual void Start()
    {
        if (controller == null)
            controller = SceneObjectUtils.FindAny<CsoundUnityTimelineController>();
        if (controller == null)
        {
            Debug.LogError($"[{GetType().Name}] No CsoundUnityTimelineController found.");
            return;
        }
        controller.OnBehavioursCollected.AddListener(OnBehavioursReady);
        controller.OnStateApplied.AddListener(OnBehavioursReady);
        var b = FindBehaviour();
        if (b != null) ApplyBehaviour(b);
    }

    /// <summary>Stops listening to the controller.</summary>
    protected virtual void OnDestroy()
    {
        if (controller != null)
        {
            controller.OnBehavioursCollected.RemoveListener(OnBehavioursReady);
            controller.OnStateApplied.RemoveListener(OnBehavioursReady);
        }
    }

    /// <summary>Refreshes the tempo control, the clip chips and the restore button.</summary>
    protected virtual void Update()
    {
        RefreshTempoControl(_behaviour);
        RefreshChips();
        RefreshRestoreButton();
    }

    /// <summary>Bind the BPM slider to the selected clip's local or shared tempo source.</summary>
    /// <param name="behaviour">The behaviour the controls follow.</param>
    protected void BindTempoControl(CsoundUnityScorePlayableBehaviour behaviour)
    {
        _lastDisplayedBpm = float.NaN;
        RefreshTempoControl(behaviour);
        if (_bpmSlider != null) _bpmSlider.onValueChanged.AddListener(behaviour.SetTempoControlBpm);
    }

    /// <summary>Refresh the BPM label, slider and read-only state from the selected tempo source.</summary>
    /// <param name="behaviour">The behaviour the controls follow.</param>
    protected void RefreshTempoControl(CsoundUnityScorePlayableBehaviour behaviour)
    {
        if (behaviour == null) return;

        var bpm     = behaviour.TempoControlBpm;
        var shared  = behaviour.IsFollowingSharedTempo;
        var canEdit = behaviour.CanEditTempo;

        if (!float.IsNaN(_lastDisplayedBpm)
            && Mathf.Approximately(bpm, _lastDisplayedBpm)
            && shared == _lastSharedTempo
            && canEdit == _lastCanEditTempo)
            return;

        _lastDisplayedBpm = bpm;
        _lastSharedTempo  = shared;
        _lastCanEditTempo = canEdit;

        if (_bpmSlider != null)
        {
            _bpmSlider.SetValueWithoutNotify(bpm);
            _bpmSlider.interactable = canEdit;
        }
        if (_bpmLabel != null)
            _bpmLabel.text = $"{(shared ? "Master BPM" : "BPM")}  {bpm:F0}";
    }

    /// <summary>
    /// Shows the Restore button only while there is something to restore, so the row stays as it was on the
    /// screens where every pixel of it is already spoken for.
    /// </summary>
    private void RefreshRestoreButton()
    {
        if (_restoreButton == null) return;

        var available = controller != null && controller.HasAutosave;
        if (_restoreButton.gameObject.activeSelf != available)
            _restoreButton.gameObject.SetActive(available);
    }

    #endregion

    #region Behaviour management

    /// <summary>
    /// Called by <see cref="CsoundUnityTimelineController"/> each time it collects behaviours, and each time a
    /// snapshot has been written onto them. The panel is rebuilt from whatever the timeline holds now, which
    /// is what keeps what is heard and what is shown the same thing.
    /// </summary>
    protected void OnBehavioursReady()
    {
        // The clip to show is decided before the widgets are built, not after: the clips of one timeline
        // need not have the same number of lanes or steps, and a panel built for the clip that happens to
        // be playing would be the wrong size for the one the chips have selected.
        var selected = _selectedClipAssetId;
        var b = FindByClipAssetId(selected) ?? FindBehaviour();
        if (b == null)
        {
            // The behaviours this panel was driving are gone and nothing took their place. Holding on to
            // them would have the panel write into objects the graph no longer runs.
            Detach();
            Debug.LogWarning($"[{GetType().Name}] No {ChipMode} behaviour found in timeline.");
            return;
        }

        // ApplyBehaviour rebuilds the widgets when the lanes or the steps have changed, and that clears the
        // selection along with them, so the clip to go back to is held in a local and not in a field.
        ApplyBehaviour(b);
        _selectedClipAssetId = selected;
        RestoreSelectedClip();
    }

    /// <summary>
    /// The collected behaviour of this panel's mode whose clip asset is <paramref name="clipAssetId"/>, or
    /// null when that clip is not in the timeline any more.
    /// </summary>
    /// <param name="clipAssetId">The instance id of the clip asset.</param>
    /// <returns>The behaviour of that clip, or null when it is no longer in the graph.</returns>
    protected CsoundUnityScorePlayableBehaviour FindByClipAssetId(int clipAssetId)
    {
        if (clipAssetId == 0 || controller == null) return null;

        foreach (var b in controller.ScoreBehaviours)
        {
            if (b == null || b.scoreInfo == null || b.scoreInfo.mode != ChipMode) continue;
            if (b.clipAssetId == clipAssetId) return b;
        }

        return null;
    }

    /// <summary>
    /// Points the panel back at the clip the chips had selected, by identity. Clears the selection when that
    /// clip is not in the timeline any more, which puts the panel back to following whichever clip plays.
    /// </summary>
    protected void RestoreSelectedClip()
    {
        if (_selectedClipAssetId == 0 || _allBehaviours == null) return;

        for (int i = 0; i < _allBehaviours.Count; i++)
        {
            if (_allBehaviours[i] == null || _allBehaviours[i].clipAssetId != _selectedClipAssetId) continue;
            _manuallySelectedIdx = i;
            SelectClip(i);
            return;
        }

        _manuallySelectedIdx = -1;
        _selectedClipAssetId = 0;
        _lastPlayingIdx      = -1;
    }

    /// <summary>
    /// Puts back the state the last graph rebuild would have thrown away. The panel repaints on its own,
    /// because the controller raises its applied event.
    /// </summary>
    public void RestoreAutosave()
    {
        if (controller == null) return;
        controller.RestoreAutosave();
    }

    /// <summary>Stops driving the behaviours this panel was holding, leaving the widgets as they are.</summary>
    protected void Detach()
    {
        ClearListeners();
        _behaviour      = null;
        _allBehaviours  = null;
        _clipIndex      = -1;
        _lastPlayingIdx = -1;
    }

    /// <summary>Switches the displayed clip to <paramref name="idx"/> in <see cref="_allBehaviours"/>.</summary>
    /// <param name="idx">The index to show.</param>
    protected void SelectClip(int idx)
    {
        if (_allBehaviours == null || idx < 0 || idx >= _allBehaviours.Count) return;

        // Showing another clip can mean rebuilding the widgets and not only pointing the listeners at it,
        // because the clip chosen may have a different number of lanes or steps. ApplyBehaviour rebuilds
        // only when it has to, and a rebuild clears the selection, so it is carried across untouched.
        //
        // Untouched is the point: this is also the path that follows whichever clip is playing, and that
        // is not a selection. Writing the shown clip here would make the panel look manually locked to
        // it after the next collect, and the following would stop.
        var b        = _allBehaviours[idx];
        var selected = _selectedClipAssetId;
        ApplyBehaviour(b);
        _selectedClipAssetId = selected;
        _clipIndex           = _allBehaviours != null ? Mathf.Max(0, _allBehaviours.IndexOf(b)) : idx;
    }

    #endregion

    #region Chip navigation

    /// <summary>
    /// Reads clips directly from the TimelineAsset (no PlayableGraph needed) to pre-populate
    /// chips in edit mode. At runtime this is overwritten by <see cref="WireListeners"/>.
    /// </summary>
    protected void TryPreBuildChips()
    {
        PlayableDirector dir;
        if (controller != null) dir = controller.director;
        else dir = SceneObjectUtils.FindAny<PlayableDirector>();
        if (!(dir != null && dir.playableAsset is TimelineAsset timeline)) return;

        var templates = new List<CsoundUnityScorePlayableBehaviour>();
        foreach (var track in timeline.GetOutputTracks())
            foreach (var clip in track.GetClips())
            {
                if (!(clip.asset is CsoundUnityScorePlayableClip sc)) continue;
                var tmpl = sc.template;
                if (tmpl != null && tmpl.scoreInfo.mode == ChipMode)
                {
                    tmpl.clipDurationSeconds = clip.duration;
                    templates.Add(tmpl);
                }
            }

        if (templates.Count == 0) return;
        _allBehaviours = templates;
        _clipIndex     = 0;
        BuildChips();
    }

    /// <summary>Creates or recreates the chip button strip from the current <see cref="_allBehaviours"/> list.</summary>
    protected void BuildChips()
    {
        if (_chipRowRT == null || _allBehaviours == null) return;

        for (int i = _chipRowRT.childCount - 1; i >= 0; i--)
            DestroyGO(_chipRowRT.GetChild(i).gameObject);

        int count    = _allBehaviours.Count;
        _chipBorders = new Image[count];
        _chipFills   = new Image[count];

        for (int i = 0; i < count; i++)
        {
            int idx = i;
            var b   = _allBehaviours[i];

            float naturalSec = GetNaturalCycleSeconds(b);
            float loopFactor = (b.clipDurationSeconds > 0.0 && naturalSec > 0f)
                               ? Mathf.Max(0.5f, (float)(b.clipDurationSeconds / naturalSec))
                               : 1f;

            var chipGO = new GameObject($"Chip_{i}");
            chipGO.transform.SetParent(_chipRowRT, false);
            chipGO.AddComponent<RectTransform>();
            var borderImg = chipGO.AddComponent<Image>();
            _chipBorders[i] = borderImg;
            AddLE(chipGO, minW: 32f, flexW: loopFactor);

            var btn = chipGO.AddComponent<Button>();
            btn.targetGraphic = borderImg;
            btn.transition    = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (_manuallySelectedIdx == idx)
                {
                    _manuallySelectedIdx = -1;
                    _selectedClipAssetId = 0;
                    _lastPlayingIdx      = -1;
                }
                else
                {
                    _manuallySelectedIdx = idx;
                    _selectedClipAssetId = _allBehaviours != null && idx < _allBehaviours.Count
                                         ? _allBehaviours[idx].clipAssetId : 0;
                    SelectClip(idx);
                }
            });

            var fillGO = new GameObject("Fill");
            fillGO.transform.SetParent(chipGO.transform, false);
            var fillRT    = fillGO.AddComponent<RectTransform>();
            fillRT.anchorMin = Vector2.zero; fillRT.anchorMax = Vector2.one;
            fillRT.offsetMin = new Vector2(2f, 2f); fillRT.offsetMax = new Vector2(-2f, -2f);
            var fillImg = fillGO.AddComponent<Image>();
            _chipFills[i] = fillImg;

            string chipLabel = loopFactor > 1.1f
                ? $"C{i + 1}\n×{LoopCountLabel(loopFactor)}"
                : $"C{i + 1}";
            var lbl = CreateUIText(fillGO.transform, chipLabel, 8, TextAnchor.MiddleCenter);
            lbl.raycastTarget = false;
            var lblRT = lbl.rectTransform;
            lblRT.anchorMin = Vector2.zero; lblRT.anchorMax = Vector2.one;
            lblRT.offsetMin = lblRT.offsetMax = Vector2.zero;
        }

        RefreshChips();
    }

    /// <summary>
    /// Updates chip colors every frame: selected chip gets white border; playing chip gets green fill.
    /// Auto-follows the playing clip unless the user has manually locked to one.
    /// </summary>
    protected void RefreshChips()
    {
        if (_chipBorders == null || _chipFills == null || _allBehaviours == null) return;

        int playingIdx = -1;
        for (int i = 0; i < _allBehaviours.Count; i++)
            if (_allBehaviours[i].IsCurrentlyActive) { playingIdx = i; break; }

        if (_manuallySelectedIdx < 0 && playingIdx >= 0 && playingIdx != _lastPlayingIdx)
        {
            _lastPlayingIdx = playingIdx;
            SelectClip(playingIdx);
            return; // SelectClip → WireListeners → BuildChips → RefreshChips (lastPlayingIdx now up to date)
        }
        _lastPlayingIdx = playingIdx;

        var playingColor   = new Color(0.20f, 0.55f, 0.28f);
        var idleColor      = new Color(0.18f, 0.18f, 0.18f);
        var selectedBorder = Color.white;
        var unselBorder    = new Color(0.22f, 0.22f, 0.22f);

        for (int i = 0; i < _chipBorders.Length && i < _allBehaviours.Count; i++)
        {
            if (_chipBorders[i] != null)
            {
                var borderColor = i == _clipIndex ? selectedBorder : unselBorder;
                if (_chipBorders[i].color != borderColor)
                    _chipBorders[i].color = borderColor;
            }
            if (_chipFills[i] != null)
            {
                var fillColor = i == playingIdx ? playingColor : idleColor;
                if (_chipFills[i].color != fillColor)
                    _chipFills[i].color = fillColor;
            }
        }
    }

    /// <summary>Formats a loop count as a compact string (e.g. 2 → "2", 1.5 → "1.5").</summary>
    /// <param name="loopFactor">How many cycles the clip runs.</param>
    /// <returns>The count as a compact string.</returns>
    protected static string LoopCountLabel(float loopFactor)
    {
        int rounded = Mathf.RoundToInt(loopFactor);
        return Mathf.Approximately(loopFactor, rounded) ? rounded.ToString() : $"{loopFactor:F1}";
    }

    #endregion

    /// <summary>Hides the popup and overlay, resets popup state.</summary>
    protected void ClosePopup()
    {
        _popupLane = _popupStep = -1;
        if (_popup   != null) _popup.SetActive(false);
        if (_overlay != null) _overlay.SetActive(false);
    }

    /// <summary>
    /// Positions the popup above <paramref name="cellRT"/>, clamped to the canvas bounds.
    /// Width and height are read from the popup's own RectTransform.sizeDelta.
    /// </summary>
    /// <param name="cellRT">The cell the popup opens from.</param>
    protected void PositionPopup(RectTransform cellRT)
    {
        var popupRT  = _popup.GetComponent<RectTransform>();
        var canvasRT = popupRT.parent as RectTransform;
        float pw = popupRT.sizeDelta.x;
        float ph = popupRT.sizeDelta.y;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRT,
            RectTransformUtility.WorldToScreenPoint(null, cellRT.position),
            null, out Vector2 localPos);

        float x = localPos.x;
        float y = localPos.y + cellRT.rect.height * 0.5f + 4f;
        if (canvasRT != null)
        {
            float hw = canvasRT.rect.width  * 0.5f;
            float hh = canvasRT.rect.height * 0.5f;
            x = Mathf.Clamp(x, -hw, hw - pw);
            y = Mathf.Clamp(y, -hh, hh - ph);
        }
        popupRT.anchoredPosition = new Vector2(x, y);
    }


    /// <summary>
    /// Destroys the generated hierarchy and nulls all shared serialized refs.
    /// Subclasses override this, call <c>base.ClearUI()</c>, then null their own fields.
    /// </summary>
    [ContextMenu("Clear UI")]
    public virtual void ClearUI()
    {
        ClearListeners();
        ClosePopup();

        // When container is null, CreateSequencerPanel created a dedicated root Canvas holding
        // _generatedRoot, _popup, and _overlay. Remove that Canvas too so regenerating UI doesn't
        // leak empty Canvas GameObjects in the scene.
        GameObject orphanCanvas = null;
        if (container == null && _generatedRoot != null)
        {
            var parent = _generatedRoot.transform.parent;
            if (parent != null && parent.GetComponent<Canvas>() != null)
            {
                var onlyOurs = true;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var child = parent.GetChild(i).gameObject;
                    if (child != _generatedRoot && child != _popup && child != _overlay)
                    {
                        onlyOurs = false;
                        break;
                    }
                }
                if (onlyOurs) orphanCanvas = parent.gameObject;
            }
        }

        if (_popup         != null) { DestroyGO(_popup);         _popup         = null; }
        if (_overlay       != null) { DestroyGO(_overlay);       _overlay       = null; }
        if (_generatedRoot != null) { DestroyGO(_generatedRoot); _generatedRoot = null; }
        if (orphanCanvas   != null) { DestroyGO(orphanCanvas); }
        _lastDisplayedBpm = float.NaN;

        _bpmSlider       = null; _bpmLabel          = null;
        _randomizeButton = null; _rndSection        = null; _rndToggleButton    = null;
        _presetDropdown  = null; _resetButton       = null;
        _restoreButton   = null;
        _closeBtn        = null; _popupTitle        = null; _popupEnabledToggle = null;
        _popupVelSlider  = null; _popupVelLabel     = null;
        _popupDurSlider  = null; _popupDurLabel     = null;
        _chipRowRT       = null; _chipBorders       = null; _chipFills          = null;
        _allBehaviours   = null; _behaviour         = null;
        _selectedClipAssetId = 0;
    }

    #region Color helpers

    /// <summary>
    /// Maps a normalized velocity (0–1) to a hue-shifted color:
    /// violet → blue → green → orange → red.
    /// </summary>
    /// <param name="vel">The velocity, 0 to 1.</param>
    /// <returns>The colour for a cell at that velocity.</returns>
    protected static Color VelocityColor(float vel)
    {
        vel = Mathf.Clamp01(vel);
        if      (vel < 0.25f) return Color.Lerp(new Color(0.52f, 0.08f, 0.78f), new Color(0.15f, 0.32f, 0.95f), vel / 0.25f);
        else if (vel < 0.50f) return Color.Lerp(new Color(0.15f, 0.32f, 0.95f), new Color(0.08f, 0.85f, 0.22f), (vel - 0.25f) / 0.25f);
        else if (vel < 0.75f) return Color.Lerp(new Color(0.08f, 0.85f, 0.22f), new Color(0.95f, 0.60f, 0.00f), (vel - 0.50f) / 0.25f);
        else                  return Color.Lerp(new Color(0.95f, 0.60f, 0.00f), new Color(0.90f, 0.10f, 0.05f), (vel - 0.75f) / 0.25f);
    }

    /// <summary>Off-beat cell color; downbeats receive a slightly brighter shade.</summary>
    /// <param name="onBeat">True for a downbeat, which is drawn brighter.</param>
    /// <returns>The colour for a cell that is off.</returns>
    protected static Color OffColor(bool onBeat) =>
        onBeat ? new Color(0.28f, 0.28f, 0.28f) : new Color(0.12f, 0.12f, 0.12f);

    #endregion

    #region UI helpers

    // Shared construction only: callers retain their style, serialized fields and event wiring.
    /// <summary>Builds the panel every sequencer UI starts from, and the root its popup goes under.</summary>
    /// <param name="container">The rect to build inside, or null to make a canvas.</param>
    /// <param name="rootName">The name of the root object.</param>
    /// <param name="panelName">The name of the panel itself.</param>
    /// <param name="panelColor">The panel background colour.</param>
    /// <param name="width">The panel width, in pixels.</param>
    /// <param name="popupRoot">Receives the transform the popup goes under.</param>
    /// <returns>The panel that was created.</returns>
    protected static GameObject CreateSequencerPanel(RectTransform container, string rootName,
        string panelName, Color panelColor, float width, out Transform popupRoot)
    {
        Transform uiRoot;
        if (container != null)
        {
            var rootCanvas = container.GetComponentInParent<Canvas>();
            popupRoot = rootCanvas != null ? rootCanvas.transform : container;
            uiRoot    = container;
        }
        else
        {
            var cgo = new GameObject(rootName);
            var cv  = cgo.AddComponent<Canvas>();
            cv.renderMode   = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 10;
            var sc = cgo.AddComponent<CanvasScaler>();
            sc.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            cgo.AddComponent<GraphicRaycaster>();
            uiRoot = popupRoot = cgo.transform;
        }

        var panel   = CreatePanel(uiRoot, panelColor, panelName);
        var panelRT = panel.GetComponent<RectTransform>();
        if (container != null)
        {
            panelRT.anchorMin = Vector2.zero;
            panelRT.anchorMax = Vector2.one;
            panelRT.offsetMin = panelRT.offsetMax = Vector2.zero;
        }
        else
        {
            panelRT.anchorMin = panelRT.anchorMax = panelRT.pivot = Vector2.zero;
            panelRT.sizeDelta        = new Vector2(width, 0f);
            panelRT.anchoredPosition = new Vector2(16f, 16f);
            var csf = panel.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding               = new RectOffset(8, 8, 8, 8);
        vlg.spacing               = 4f;
        vlg.childForceExpandWidth  = true;
        vlg.childForceExpandHeight = false;
        vlg.childControlWidth      = true;
        vlg.childControlHeight     = true;

        return panel;
    }

    /// <summary>Builds the row the clip chips sit in.</summary>
    /// <param name="panel">The panel to add the row to.</param>
    /// <param name="chipRow">Receives the rect the chips are laid out in.</param>
    /// <returns>The row that was created.</returns>
    protected static GameObject CreateClipNavigation(Transform panel, out RectTransform chipRow)
    {
        // Clip navigation row
        var navRow = new GameObject("ClipNavRow");
        navRow.transform.SetParent(panel, false);
        navRow.AddComponent<RectTransform>();
        AddLE(navRow, minH: 20f);
        var navHLG = navRow.AddComponent<HorizontalLayoutGroup>();
        navHLG.padding               = new RectOffset(4, 4, 2, 2);
        navHLG.spacing               = 4f;
        navHLG.childForceExpandWidth  = false;
        navHLG.childForceExpandHeight = true;
        navHLG.childControlWidth      = true;
        navHLG.childControlHeight     = true;

        var chipContainer = new GameObject("ChipContainer");
        chipContainer.transform.SetParent(navRow.transform, false);
        chipRow = chipContainer.AddComponent<RectTransform>();
        var chipHLG = chipContainer.AddComponent<HorizontalLayoutGroup>();
        chipHLG.spacing               = 3f;
        chipHLG.childForceExpandWidth  = true;
        chipHLG.childForceExpandHeight = true;
        chipHLG.childControlWidth      = true;
        chipHLG.childControlHeight     = true;
        AddLE(chipContainer, flexW: 1f);

        return navRow;
    }

    /// <summary>Builds the tempo row: the slider and the label that reads it back.</summary>
    /// <param name="panel">The panel to add the row to.</param>
    /// <param name="headerBgColor">The row background colour.</param>
    /// <param name="initialBpm">The tempo the slider starts at.</param>
    /// <param name="label">Receives the label that reads the tempo back.</param>
    /// <returns>The slider that was created.</returns>
    protected static Slider CreateBpmSlider(Transform panel, Color headerBgColor, float initialBpm, out Text label)
    {
        // BPM row
        var bpmRow = CreatePanel(panel, headerBgColor, "BpmRow");
        AddLE(bpmRow, minH: 20f);
        var bpmHLG = bpmRow.AddComponent<HorizontalLayoutGroup>();
        bpmHLG.padding               = new RectOffset(8, 8, 3, 3);
        bpmHLG.spacing               = 6f;
        bpmHLG.childForceExpandWidth  = false;
        bpmHLG.childForceExpandHeight = false;
        bpmHLG.childControlWidth      = true;
        bpmHLG.childControlHeight     = true;
        bpmHLG.childAlignment         = TextAnchor.MiddleLeft;

        label = CreateUIText(bpmRow.transform, $"BPM  {initialBpm:F0}", 11, TextAnchor.MiddleLeft, "BpmLabel");
        AddLE(label.gameObject, minW: 64f, prefW: 64f);

        var bpmSliderGO = new GameObject("BpmSlider");
        bpmSliderGO.transform.SetParent(bpmRow.transform, false);
        var slider = bpmSliderGO.AddComponent<Slider>();
        var bpmLE = bpmSliderGO.AddComponent<LayoutElement>();
        bpmLE.flexibleWidth = 1f; bpmLE.preferredHeight = bpmLE.minHeight = 12f;
        return slider;
    }

    /// <summary>Builds the row of step numbers above the lanes.</summary>
    /// <param name="panel">The panel to add the row to.</param>
    /// <param name="steps">How many numbers to lay out.</param>
    /// <param name="headerWidth">The width of the label column to the left.</param>
    /// <param name="stepButtonSize">The width of one step, in pixels.</param>
    protected static void CreateStepHeader(Transform panel, int steps, float headerWidth, float stepButtonSize)
    {
        // Step number header
        var stepHeader = new GameObject("StepHeader");
        stepHeader.transform.SetParent(panel, false);
        stepHeader.AddComponent<RectTransform>();
        AddLE(stepHeader, minH: 16f);
        var shHLG = stepHeader.AddComponent<HorizontalLayoutGroup>();
        shHLG.spacing = 4f;
        shHLG.childForceExpandWidth  = false;
        shHLG.childForceExpandHeight = true;
        shHLG.childControlWidth      = true;
        shHLG.childControlHeight     = true;
        var shSpacer = new GameObject("HeaderSpacer");
        shSpacer.transform.SetParent(stepHeader.transform, false);
        shSpacer.AddComponent<RectTransform>();
        AddLE(shSpacer, minW: headerWidth - 4f, prefW: headerWidth - 4f);
        for (int si = 0; si < steps; si++)
        {
            var n = CreateUIText(stepHeader.transform, (si + 1).ToString(), 9, TextAnchor.MiddleCenter, $"Num{si + 1}");
            n.color = new Color(0.5f, 0.5f, 0.5f);
            AddLE(n.gameObject, minW: 20f, prefW: stepButtonSize - 4f, flexW: 1f);
        }

    }

    /// <summary>Builds a dropdown with its list and its label, already wired to the given callback.</summary>
    /// <param name="parent">The transform to parent it to.</param>
    /// <param name="checkmarkColor">The colour of the mark on the selected row.</param>
    /// <param name="options">The rows, in order.</param>
    /// <param name="initial">The row selected to begin with.</param>
    /// <param name="onChange">Called with the chosen index.</param>
    /// <param name="name">The name of the new object.</param>
    /// <param name="fontSize">The label size, in points.</param>
    /// <returns>The dropdown that was created.</returns>
    protected static Dropdown CreateDropdownControl(Transform parent, Color checkmarkColor, List<string> options, int initial, Action<int> onChange, string name = "Dropdown", int fontSize = 12)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var bgImg = go.AddComponent<Image>(); bgImg.color = new Color(0.24f, 0.24f, 0.24f);
        var dd = go.AddComponent<Dropdown>(); dd.targetGraphic = bgImg;

        var capGO = new GameObject("Label"); capGO.transform.SetParent(go.transform, false);
        var capRT = capGO.AddComponent<RectTransform>();
        capRT.anchorMin = Vector2.zero; capRT.anchorMax = Vector2.one;
        capRT.offsetMin = new Vector2(6f, 2f); capRT.offsetMax = new Vector2(-18f, -2f);
        var capTxt = capGO.AddComponent<Text>();
        capTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        capTxt.fontSize = fontSize; capTxt.alignment = TextAnchor.MiddleCenter; capTxt.color = Color.white;
        capTxt.resizeTextForBestFit = true; capTxt.resizeTextMinSize = 6; capTxt.resizeTextMaxSize = fontSize;

        var arrowGO = new GameObject("Arrow"); arrowGO.transform.SetParent(go.transform, false);
        var aRT = arrowGO.AddComponent<RectTransform>();
        aRT.anchorMin = aRT.anchorMax = aRT.pivot = new Vector2(1f, 0.5f);
        aRT.anchoredPosition = new Vector2(-4f, 0f); aRT.sizeDelta = new Vector2(16f, 16f);
        var aT = arrowGO.AddComponent<Text>();
        aT.text = "▾"; aT.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        aT.fontSize = 12; aT.alignment = TextAnchor.MiddleCenter;
        aT.color = new Color(0.75f, 0.75f, 0.75f); aT.raycastTarget = false;

        var tplGO = new GameObject("Template"); tplGO.transform.SetParent(go.transform, false);
        tplGO.SetActive(false);
        var tRT = tplGO.AddComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0f, 0f); tRT.anchorMax = new Vector2(1f, 0f);
        tRT.pivot = new Vector2(0.5f, 1f); tRT.anchoredPosition = Vector2.zero;
        tRT.sizeDelta = new Vector2(0f, Mathf.Min(options.Count * 24f + 4f, 200f));
        tplGO.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f);
        var scroll = tplGO.AddComponent<ScrollRect>(); scroll.horizontal = false;


        var vpGO = new GameObject("Viewport"); vpGO.transform.SetParent(tplGO.transform, false);
        var vpRT = vpGO.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero; vpRT.anchorMax = Vector2.one; vpRT.offsetMin = vpRT.offsetMax = Vector2.zero;
        vpGO.AddComponent<RectMask2D>();

        var contentGO = new GameObject("Content"); contentGO.transform.SetParent(vpGO.transform, false);
        var contentRT = contentGO.AddComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0f, 1f); contentRT.anchorMax = new Vector2(1f, 1f);
        contentRT.pivot = new Vector2(0.5f, 1f); contentRT.anchoredPosition = contentRT.sizeDelta = Vector2.zero;
        var csf = contentGO.AddComponent<ContentSizeFitter>(); csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var vlg = contentGO.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;

        var itemGO = new GameObject("Item"); itemGO.transform.SetParent(contentGO.transform, false);
        var itemRT = itemGO.AddComponent<RectTransform>();
        itemRT.anchorMin = new Vector2(0f, 0.5f); itemRT.anchorMax = new Vector2(1f, 0.5f); itemRT.sizeDelta = new Vector2(0f, 24f);
        var itemBg = itemGO.AddComponent<Image>(); itemBg.color = new Color(0.2f, 0.2f, 0.2f);
        var itemTgl = itemGO.AddComponent<Toggle>();
        itemGO.AddComponent<LayoutElement>().minHeight = 24f;

        var ckGO = new GameObject("Checkmark"); ckGO.transform.SetParent(itemGO.transform, false);
        var ckRT = ckGO.AddComponent<RectTransform>();
        ckRT.anchorMin = ckRT.anchorMax = new Vector2(0f, 0.5f); ckRT.anchoredPosition = new Vector2(10f, 0f); ckRT.sizeDelta = new Vector2(10f, 10f);
        var ckImg = ckGO.AddComponent<Image>(); ckImg.color = checkmarkColor;

        var ilGO = new GameObject("Item Label"); ilGO.transform.SetParent(itemGO.transform, false);
        var ilRT = ilGO.AddComponent<RectTransform>();
        ilRT.anchorMin = Vector2.zero; ilRT.anchorMax = Vector2.one; ilRT.offsetMin = new Vector2(22f, 2f); ilRT.offsetMax = new Vector2(-4f, -2f);
        var ilTxt = ilGO.AddComponent<Text>();
        ilTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); ilTxt.fontSize = 12; ilTxt.alignment = TextAnchor.MiddleLeft; ilTxt.color = Color.white;
        ilTxt.resizeTextForBestFit = true; ilTxt.resizeTextMinSize = 6; ilTxt.resizeTextMaxSize = 12;

        itemTgl.targetGraphic = itemBg; itemTgl.graphic = ckImg;
        scroll.content = contentRT; scroll.viewport = vpRT;
        dd.template = tRT; dd.captionText = capTxt; dd.itemText = ilTxt;
        dd.AddOptions(options); dd.SetValueWithoutNotify(initial); dd.RefreshShownValue();
        if (onChange != null) dd.onValueChanged.AddListener(idx => onChange(idx));
        return dd;
    }

    /// <summary>Gives an existing slider its background, its fill and its handle.</summary>
    /// <param name="slider">The slider to build into.</param>
    /// <param name="fillColor">The colour of the filled part.</param>
    /// <param name="backgroundColor">The colour of the track.</param>
    /// <param name="backgroundName">The name of the background object.</param>
    /// <param name="fillAreaName">The name of the fill area object.</param>
    /// <param name="handleAreaName">The name of the handle area object.</param>
    /// <param name="handleWidth">The width of the handle, in pixels.</param>
    protected static void BuildSliderControl(Slider slider, Color fillColor, Color backgroundColor,
        string backgroundName, string fillAreaName, string handleAreaName, float handleWidth)
    {
        var bgGO = new GameObject(backgroundName); bgGO.transform.SetParent(slider.transform, false);
        var bgRT = bgGO.AddComponent<RectTransform>(); bgRT.anchorMin = Vector2.zero; bgRT.anchorMax = Vector2.one; bgRT.offsetMin = bgRT.offsetMax = Vector2.zero;
        bgGO.AddComponent<Image>().color = backgroundColor;

        var fillArea = new GameObject(fillAreaName); fillArea.transform.SetParent(slider.transform, false);
        var faRT = fillArea.AddComponent<RectTransform>(); faRT.anchorMin = Vector2.zero; faRT.anchorMax = Vector2.one; faRT.offsetMin = faRT.offsetMax = Vector2.zero;
        var fillGO = new GameObject("Fill"); fillGO.transform.SetParent(fillArea.transform, false);
        var fRT = fillGO.AddComponent<RectTransform>(); fRT.anchorMin = Vector2.zero; fRT.anchorMax = Vector2.one; fRT.offsetMin = fRT.offsetMax = Vector2.zero;
        fillGO.AddComponent<Image>().color = fillColor;

        var handleArea = new GameObject(handleAreaName); handleArea.transform.SetParent(slider.transform, false);
        var haRT = handleArea.AddComponent<RectTransform>(); haRT.anchorMin = Vector2.zero; haRT.anchorMax = Vector2.one; haRT.offsetMin = haRT.offsetMax = Vector2.zero;
        var handleGO = new GameObject("Handle"); handleGO.transform.SetParent(handleArea.transform, false);
        var hRT = handleGO.AddComponent<RectTransform>(); hRT.sizeDelta = new Vector2(handleWidth, 0f);
        var hImg = handleGO.AddComponent<Image>(); hImg.color = Color.white;

        slider.fillRect = fRT; slider.handleRect = hRT; slider.targetGraphic = hImg;
        slider.direction = Slider.Direction.LeftToRight;
    }

    /// <summary>Adds a <see cref="LayoutElement"/> to <paramref name="go"/> with the specified optional constraints.</summary>
    /// <param name="go">The object to act on.</param>
    /// <param name="minW">The minimum width, or -1 to leave it unset.</param>
    /// <param name="minH">The minimum height, or -1 to leave it unset.</param>
    /// <param name="prefW">The preferred width, or -1 to leave it unset.</param>
    /// <param name="flexW">The flexible width, or -1 to leave it unset.</param>
    /// <param name="flexH">The flexible height, or -1 to leave it unset.</param>
    /// <returns>The layout element that was added.</returns>
    protected static LayoutElement AddLE(GameObject go,
        float minW = -1f, float minH = -1f, float prefW = -1f, float flexW = -1f, float flexH = -1f)
    {
        var le = go.AddComponent<LayoutElement>();
        if (minW  >= 0) le.minWidth       = minW;
        if (minH  >= 0) le.minHeight      = minH;
        if (prefW >= 0) le.preferredWidth = prefW;
        if (flexW >= 0) le.flexibleWidth  = flexW;
        if (flexH >= 0) le.flexibleHeight = flexH;
        return le;
    }

    /// <inheritdoc cref="AddLE(GameObject,float,float,float,float,float)"/>
    /// <param name="c">The component whose object to act on.</param>
    /// <param name="minW">The minimum width, or -1 to leave it unset.</param>
    /// <param name="minH">The minimum height, or -1 to leave it unset.</param>
    /// <param name="prefW">The preferred width, or -1 to leave it unset.</param>
    /// <param name="flexW">The flexible width, or -1 to leave it unset.</param>
    /// <param name="flexH">The flexible height, or -1 to leave it unset.</param>
    /// <returns>The layout element that was added.</returns>
    protected static LayoutElement AddLE(Component c,
        float minW = -1f, float minH = -1f, float prefW = -1f, float flexW = -1f, float flexH = -1f)
        => AddLE(c.gameObject, minW, minH, prefW, flexW, flexH);

    /// <summary>Destroys <paramref name="go"/> immediately in edit mode, deferred in play mode.</summary>
    /// <param name="go">The object to act on.</param>
    protected static void DestroyGO(GameObject go)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) DestroyImmediate(go);
        else
#endif
            Destroy(go);
    }

    /// <summary>Stretches <paramref name="go"/>'s RectTransform to fill its parent (anchors 0→1, offsets zero).</summary>
    /// <param name="go">The object to act on.</param>
    protected static void StretchFill(GameObject go)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Creates an Image-backed panel parented to <paramref name="parent"/>.</summary>
    /// <param name="parent">The transform to parent it to.</param>
    /// <param name="color">The colour of its image.</param>
    /// <param name="name">The name of the new object.</param>
    /// <returns>The panel that was created.</returns>
    protected static GameObject CreatePanel(Transform parent, Color color, string name = "Panel")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        go.AddComponent<Image>().color = color;
        return go;
    }

    /// <summary>Creates a <see cref="Text"/> with auto-fit and the built-in legacy font.</summary>
    /// <param name="parent">The transform to parent it to.</param>
    /// <param name="text">The text to show.</param>
    /// <param name="fontSize">The size, in points.</param>
    /// <param name="anchor">How the text sits in its rect.</param>
    /// <param name="name">The name of the new object.</param>
    /// <returns>The text component that was created.</returns>
    protected static Text CreateUIText(Transform parent, string text, int fontSize,
                                       TextAnchor anchor, string name = "Text")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var t = go.AddComponent<Text>();
        t.text                 = text;
        t.fontSize             = fontSize;
        t.alignment            = anchor;
        t.color                = Color.white;
        t.font                 = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize    = 6;
        t.resizeTextMaxSize    = fontSize;
        return t;
    }

    /// <summary>Creates an Image+Button GO with a centered text label, parented to <paramref name="parent"/>.</summary>
    /// <param name="parent">The transform to parent it to.</param>
    /// <param name="label">The text on the button.</param>
    /// <param name="fontSize">The label size, in points.</param>
    /// <param name="onClick">Called when it is pressed.</param>
    /// <param name="name">The name of the new object.</param>
    /// <returns>The button object that was created.</returns>
    protected static GameObject CreateButton(Transform parent, string label, int fontSize,
                                             Action onClick, string name = "Btn")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var img = go.AddComponent<Image>(); img.color = new Color(0.25f, 0.25f, 0.25f);
        var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(() => onClick());
        var txt = CreateUIText(go.transform, label, fontSize, TextAnchor.MiddleCenter, "Label");
        var txtRT = txt.GetComponent<RectTransform>();
        txtRT.anchorMin = Vector2.zero; txtRT.anchorMax = Vector2.one;
        txtRT.offsetMin = txtRT.offsetMax = Vector2.zero;
        txt.raycastTarget = false;
        return go;
    }

    /// <summary>Creates a checkmark-style Toggle (20×20 bg, 12×12 checkmark) parented to <paramref name="parent"/>.</summary>
    /// <param name="parent">The transform to parent it to.</param>
    /// <param name="initial">Whether it starts ticked.</param>
    /// <param name="onChange">Called with the new state.</param>
    /// <param name="name">The name of the new object.</param>
    /// <returns>The toggle that was created.</returns>
    protected Toggle CreateCheckToggle(Transform parent, bool initial, Action<bool> onChange, string name = "Toggle")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var toggle = go.AddComponent<Toggle>();

        var bgGO = new GameObject("Bg"); bgGO.transform.SetParent(go.transform, false);
        var bgRT = bgGO.AddComponent<RectTransform>();
        bgRT.anchorMin = bgRT.anchorMax = new Vector2(0.5f, 0.5f); bgRT.sizeDelta = new Vector2(20f, 20f);
        var bgImg = bgGO.AddComponent<Image>(); bgImg.color = new Color(0.28f, 0.28f, 0.28f);

        var ckGO = new GameObject("Check"); ckGO.transform.SetParent(bgGO.transform, false);
        var ckRT = ckGO.AddComponent<RectTransform>();
        ckRT.anchorMin = ckRT.anchorMax = new Vector2(0.5f, 0.5f); ckRT.sizeDelta = new Vector2(12f, 12f);
        var ckImg = ckGO.AddComponent<Image>(); ckImg.color = activeColor;

        toggle.targetGraphic = bgImg;
        toggle.graphic       = ckImg;
        toggle.isOn          = initial;
        if (onChange != null) toggle.onValueChanged.AddListener(v => onChange(v));
        return toggle;
    }

    #endregion

    #region Rect helpers

    /// <summary>Positions <paramref name="go"/> relative to the top-left corner of its parent.</summary>
    /// <param name="go">The object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="y">The offset along y, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectTL(GameObject go, float x, float y, float w, float h)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot     = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta        = new Vector2(w, h);
    }
    /// <inheritdoc cref="SetRectTL(GameObject,float,float,float,float)"/>
    /// <param name="c">The component whose object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="y">The offset along y, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectTL(Component c, float x, float y, float w, float h)
        => SetRectTL(c.gameObject, x, y, w, h);

    /// <summary>Positions <paramref name="go"/> relative to the bottom-left corner of its parent.</summary>
    /// <param name="go">The object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="y">The offset along y, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectBL(GameObject go, float x, float y, float w, float h)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta        = new Vector2(w, h);
    }
    /// <inheritdoc cref="SetRectBL(GameObject,float,float,float,float)"/>
    /// <param name="c">The component whose object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="y">The offset along y, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectBL(Component c, float x, float y, float w, float h)
        => SetRectBL(c.gameObject, x, y, w, h);

    /// <summary>
    /// Anchors <paramref name="go"/> to the LEFT edge of the parent, stretching vertically.
    /// <paramref name="x"/> is the horizontal offset; <paramref name="w"/> is the width.
    /// </summary>
    /// <param name="go">The object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    protected static void SetRectStretchH(GameObject go, float x, float w)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0f, 0f);
        rt.anchorMax        = new Vector2(0f, 1f);
        rt.pivot            = new Vector2(0f, 0.5f);
        rt.sizeDelta        = new Vector2(w, 0f);
        rt.anchoredPosition = new Vector2(x, 0f);
    }
    /// <inheritdoc cref="SetRectStretchH(GameObject,float,float)"/>
    /// <param name="c">The component whose object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    protected static void SetRectStretchH(Component c, float x, float w)
        => SetRectStretchH(c.gameObject, x, w);

    /// <summary>
    /// Anchors <paramref name="go"/> to the LEFT edge, centered vertically.
    /// <paramref name="x"/> is the horizontal offset; <paramref name="w"/>/<paramref name="h"/> the size.
    /// </summary>
    /// <param name="go">The object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectCenterY(GameObject go, float x, float w, float h)
    {
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin        = new Vector2(0f, 0.5f);
        rt.anchorMax        = new Vector2(0f, 0.5f);
        rt.pivot            = new Vector2(0f, 0.5f);
        rt.sizeDelta        = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, 0f);
    }
    /// <inheritdoc cref="SetRectCenterY(GameObject,float,float,float)"/>
    /// <param name="c">The component whose object to act on.</param>
    /// <param name="x">The offset along x, in pixels.</param>
    /// <param name="w">The width, in pixels.</param>
    /// <param name="h">The height, in pixels.</param>
    protected static void SetRectCenterY(Component c, float x, float w, float h)
        => SetRectCenterY(c.gameObject, x, w, h);
    #endregion
}

} // namespace Csound.Unity.Timelines

#endif
