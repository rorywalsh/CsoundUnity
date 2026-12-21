// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Interactive UI showcase for <c>MaterialImpacts.csd</c>, on the shared
    /// <see cref="ProceduralPanel"/>, <see cref="WaveformTrace"/> and <see cref="SampleRecording"/> UX.
    /// <para>
    /// Lets the user pair any Body A (striker) and Body B (target) across all 13 physical
    /// materials (auto-loaded from <c>Resources/ImpactBodies</c>, with built-in preset fallback),
    /// adjust collision geometry (<c>force</c>, <c>slip</c>, <c>area</c>, <c>posA</c>, <c>posB</c>,
    /// <c>outputGain</c>), isolate Body A / Body B via <c>listen</c>, and audition single or
    /// multi-hit bursts with live waveform feedback.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class MaterialImpactsDemo : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();
        [Tooltip("Draws the preset buttons. Left empty, plain buttons are used.")]
        [SerializeField] private PanelPresetButton _presetButton;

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
            "Material Impacts",
            "Two-body physical collisions across 13 materials in one shared Csound 7 instance (Shared/UDOs/Impacts.udo).");
        private static readonly GUIContent Instructions = new GUIContent(
            "Space: Hit   ←/→: Body preset   Tab: Switch A/B   F1: Guide   H: Hide");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");
        private static readonly GUIContent HitLabel = new GUIContent("Hit",
            "Strike Body A against Body B once (Space). Press rapidly to hear live modal re-excitation (sovraeccitazione) in instr 50.");

        private static readonly string[] FilterNames =
        {
            "All", "Metal", "Wood", "Glass", "Stone", "Plastic", "Leather",
            "Ceramic", "Rubber", "Granular", "Cardboard", "Fabric", "Ice", "Water"
        };

        // The order is the panel's reading order, two per row, so each A control sits beside its B twin.
        private const int MacroForce = 0;
        private const int MacroSlip = 1;
        private const int MacroArea = 2;
        private const int MacroVariation = 3;
        private const int MacroPosA = 4;
        private const int MacroPosB = 5;
        private const int MacroSizeA = 6;
        private const int MacroSizeB = 7;
        private const int MacroRingA = 8;
        private const int MacroRingB = 9;

        private static readonly (GUIContent Label, string Channel, string Format, float Min, float Max, float Default)[] Macros =
        {
            (new GUIContent("Force", "Impact velocity / strike intensity."), "force", "0.00", 0.05f, 1f, 0.78f),
            (new GUIContent("Slip / Slide", "Tangential scrape vs square normal impact."), "slip", "0.00", 0f, 1f, 0.10f),
            (new GUIContent("Contact Area", "Point tip vs broad flat contact footprint."), "area", "0.00", 0f, 1f, 0.22f),
            (new GUIContent("Variation", "At 0 the strike settings stay fixed. Raise this to vary force, slip and strike position between hits."), "", "0.00'×'", 0f, 2f, 1f),
            (new GUIContent("Strike Pos A", "Where the striker is hit: 0 = clamped corner/edge, 1 = resonant face center."), "posA", "0.00", 0f, 1f, 0.55f),
            (new GUIContent("Strike Pos B", "Where the target is hit: 0 = clamped corner/edge, 1 = resonant face center."), "posB", "0.00", 0f, 1f, 0.70f),
            (new GUIContent("Size Scale A", "Live size multiplier on Body A (<1 = smaller/higher pitch, >1 = larger/deeper)."), "", "0.00'×'", 0.35f, 2.5f, 1f),
            (new GUIContent("Size Scale B", "Live size multiplier on Body B (<1 = smaller/higher pitch, >1 = larger/deeper)."), "", "0.00'×'", 0.35f, 2.5f, 1f),
            (new GUIContent("Ring A", "Live decay multiplier on Body A (<1 = damped by a hand, >1 = free to ring)."), "", "0.00'×'", 0.15f, 2.5f, 1f),
            (new GUIContent("Ring B", "Live decay multiplier on Body B (<1 = damped by a hand, >1 = free to ring)."), "", "0.00'×'", 0.15f, 2.5f, 1f),
        };

        private int _bodyEditVersion;
        private CsoundUnity _csound;
        private WaveformTrace _trace;
        private readonly List<ImpactBodyEntry> _allBodies = new List<ImpactBodyEntry>(64);
        private readonly List<int> _filteredIndices = new List<int>(64);
        private readonly ImpactPlayer _player = new ImpactPlayer();

        private GUIContent[] _filterLabels = Array.Empty<GUIContent>();
        private (float Value, GUIContent Label)[] _macroValues;
        private float[] _macroState;
        private int _activeFilter;
        private int _selectedA;
        private int _selectedB;
        private bool _editingBodyB = true;
        private int _listenMode; // 0 = Both, 1 = Body A, 2 = Body B
        private Vector2 _scroll;
        private bool _syncedOnce;
        private Coroutine _sequenceRoutine;

        private int _hitCount = 8;
        private float _seriesSeconds = 3.5f;
        private string _countLabel = "Hits: 8";
        private string _durationLabel = "Duration: 3.5 s";
        private bool _visible = true;
        private bool _showGuide;

        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _macroValueStyle;
        private GUIStyle _hitStyle;
        private GUIStyle _smallBtnStyle;
        private GUIStyle _filterStyle;
        private GUIStyle _presetStyle;

        private bool Ready => _csound != null && _csound.IsInitialized && _csound.HasCompiled;

        // Script reload can discard the runtime-only player or GUI caches without calling Awake again.
        private void OnEnable()
        {
            if (_trace != null && _macroValues != null) return;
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

            LoadBodies();
        }

        private void LoadBodies()
        {
            _bodyEditVersion = ImpactBodyAsset.EditVersion;
            ImpactBodyEntry.Load(_allBodies, _extraBodies, PrettyName,
                "Select this body to hear the pair. Press Space to repeat.");
            UpdateFilterLabels();
            // Friendly default pair: Wood Block (or Basketball) striking Steel Bucket (or Oak Floor).
            _selectedA = FindPreferredIndex("Wood Block", "Rubber Basketball", 0);
            _selectedB = FindPreferredIndex("Metal Steel Bucket", "Wood Oak Floor", Mathf.Min(1, _allBodies.Count - 1));

            RebuildFiltered();
        }

        private void UpdateFilterLabels()
        {
            var counts = new int[FilterNames.Length];
            counts[0] = _allBodies.Count;
            for (var i = 0; i < _allBodies.Count; i++)
            {
                var mat = _allBodies[i].MaterialIndex;
                if (mat >= 0 && mat + 1 < counts.Length) counts[mat + 1]++;
            }

            _filterLabels = new GUIContent[FilterNames.Length];
            for (var f = 0; f < FilterNames.Length; f++)
            {
                _filterLabels[f] = new GUIContent($"{FilterNames[f]} ({counts[f]})");
            }
        }

        private int FindPreferredIndex(string firstChoice, string secondChoice, int fallback)
        {
            for (var i = 0; i < _allBodies.Count; i++)
                if (string.Equals(_allBodies[i].Name, firstChoice, StringComparison.OrdinalIgnoreCase)) return i;
            for (var i = 0; i < _allBodies.Count; i++)
                if (string.Equals(_allBodies[i].Name, secondChoice, StringComparison.OrdinalIgnoreCase)) return i;
            return Mathf.Clamp(fallback, 0, Mathf.Max(0, _allBodies.Count - 1));
        }

        private void RebuildFiltered()
        {
            _filteredIndices.Clear();
            for (var i = 0; i < _allBodies.Count; i++)
            {
                if (_activeFilter == 0 || _allBodies[i].MaterialIndex == _activeFilter - 1)
                    _filteredIndices.Add(i);
            }
        }

        private void Update()
        {
            if (!Ready) return;

            var version = ImpactBodyAsset.EditVersion;
            if (_bodyEditVersion != version)
            {
                _bodyEditVersion = version;
                var selected = _allBodies[_editingBodyB ? _selectedB : _selectedA];
                var followFilter = _activeFilter == selected.MaterialIndex + 1;
                if (ImpactBodyEntry.RefreshCategories(_allBodies))
                {
                    UpdateFilterLabels();
                    if (followFilter) _activeFilter = selected.MaterialIndex + 1;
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
            CancelSequence();
            _trace?.Clear();
        }
        private void OnDestroy() => _trace?.Dispose();

        private void CancelSequence()
        {
            if (_sequenceRoutine != null)
            {
                StopCoroutine(_sequenceRoutine);
                _sequenceRoutine = null;
            }
        }

        private void PushBodyChannels()
        {
            _player.SetBody(_csound, ScaledBodyA(), false);
            _player.SetBody(_csound, ScaledBodyB(), true);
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
            _csound.SetChannel("listen", _listenMode);
        }

        private ImpactBodyData ScaledBodyA()
        {
            return _allBodies[_selectedA].Resolve().Scaled(_macroState[MacroSizeA], _macroState[MacroRingA]);
        }

        private ImpactBodyData ScaledBodyB()
        {
            return _allBodies[_selectedB].Resolve().Scaled(_macroState[MacroSizeB], _macroState[MacroRingB]);
        }

        private void SelectBody(int bodyIndex)
        {
            if (bodyIndex < 0 || bodyIndex >= _allBodies.Count) return;
            CancelSequence();
            if (_editingBodyB)
            {
                _selectedB = bodyIndex;
                _player.SetBody(_csound, ScaledBodyB(), true);
            }
            else
            {
                _selectedA = bodyIndex;
                _player.SetBody(_csound, ScaledBodyA(), false);
            }
            Hit();
        }

        private void StepActiveBody(int delta)
        {
            if (_filteredIndices.Count == 0) return;
            var current = _editingBodyB ? _selectedB : _selectedA;
            var pos = _filteredIndices.IndexOf(current);
            var next = NextPresetIndex(pos, _filteredIndices.Count, delta);
            SelectBody(_filteredIndices[next]);
            _scroll.y = RevealPresetRow(_scroll.y, next, PresetColumns, RowHeight, MaxVisibleRows);
        }

        private void SwapBodies()
        {
            CancelSequence();
            (_selectedA, _selectedB) = (_selectedB, _selectedA);
            PushAllChannelsToCsound();
            Hit();
        }

        /// <summary>Plays one collision with the selected bodies and current slider settings.</summary>
        public void Hit()
        {
            if (!Ready || _allBodies.Count == 0) return;
            CancelSequence();
            var hit = _player.VariedGesture(_macroState[MacroForce], _macroState[MacroSlip], _macroState[MacroPosA],
                _macroState[MacroPosB], _macroState[MacroVariation]);
            _player.Hit(_csound, ScaledBodyA(), ScaledBodyB(), hit.Force, hit.Slip, _macroState[MacroArea], hit.PosA, hit.PosB);
        }

        private void MultipleHits()
        {
            if (!Ready || _allBodies.Count == 0) return;
            CancelSequence();
            _sequenceRoutine = StartCoroutine(RunMultipleHits());
        }

        private IEnumerator RunMultipleHits()
        {
            // Freeze all sequence parameters and body snapshots at start so moving sliders
            // mid-sequence never alters remaining intervals, hit count, or body scaling.
            var count = _hitCount;
            var duration = _seriesSeconds;
            var bodyA = ScaledBodyA();
            var bodyB = ScaledBodyB();
            var baseForce = _macroState[MacroForce];
            var baseSlip = _macroState[MacroSlip];
            var baseArea = _macroState[MacroArea];
            var basePosA = _macroState[MacroPosA];
            var basePosB = _macroState[MacroPosB];
            var baseVariation = _macroState[MacroVariation];
            var interval = duration / Mathf.Max(1, count - 1);
            var startTime = PooledEmitter.Now;

            for (var i = 0; i < count; i++)
            {
                var offset = i * interval;
                if (i > 0 && i < count - 1) offset += interval * _player.RandRange(-0.35f, 0.35f);
                var targetTime = startTime + Math.Max(0.0, offset);
                // Queue just ahead of playback so the panel can still cancel later hits.
                while (PooledEmitter.Now < targetTime - 0.025)
                    yield return null;
                if (!Ready) yield break;

                var delay = (float)Math.Max(0.0, targetTime - PooledEmitter.Now);
                var hit = _player.VariedGesture(baseForce, baseSlip, basePosA, basePosB, baseVariation);
                _player.Hit(_csound, bodyA, bodyB, hit.Force, hit.Slip, baseArea, hit.PosA, hit.PosB, delay);
            }
            _sequenceRoutine = null;
        }

        private void AuditionStrengths()
        {
            if (!Ready || _allBodies.Count == 0) return;
            CancelSequence();
            _sequenceRoutine = StartCoroutine(RunThreeStep(
                (0.22f, _macroState[MacroPosB]),
                (0.56f, _macroState[MacroPosB]),
                (0.95f, _macroState[MacroPosB])));
        }

        private void AuditionPositions()
        {
            if (!Ready || _allBodies.Count == 0) return;
            CancelSequence();
            _sequenceRoutine = StartCoroutine(RunThreeStep(
                (_macroState[MacroForce], 0.00f),
                (_macroState[MacroForce], 0.50f),
                (_macroState[MacroForce], 1.00f)));
        }

        private IEnumerator RunThreeStep((float Force, float PosB) s0, (float Force, float PosB) s1, (float Force, float PosB) s2)
        {
            var bodyA = ScaledBodyA();
            var bodyB = ScaledBodyB();
            var frozenSlip = _macroState[MacroSlip];
            var frozenArea = _macroState[MacroArea];
            var frozenPosA = _macroState[MacroPosA];
            var steps = new[] { s0, s1, s2 };
            var startTime = PooledEmitter.Now;

            for (var i = 0; i < steps.Length; i++)
            {
                var targetTime = startTime + i * 1.10;
                while (PooledEmitter.Now < targetTime - 0.025)
                    yield return null;
                if (!Ready) yield break;
                var delay = (float)Math.Max(0.0, targetTime - PooledEmitter.Now);
                _player.Hit(_csound, bodyA, bodyB, steps[i].Force, frozenSlip, frozenArea, frozenPosA, steps[i].PosB, delay);
            }
            _sequenceRoutine = null;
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
                    Hit();
                    input.Use();
                }
                else if (input.keyCode == KeyCode.Tab)
                {
                    _editingBodyB = !_editingBodyB;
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

            var macroRows = (Macros.Length + MacroColumns - 1) / MacroColumns;
            var pairBarTop = MacrosTop + macroRows * MacroRowHeight + 4f;
            var filterTop = pairBarTop + PairBarHeight + PairBarGap;
            var gridTop = filterTop + FilterRowHeight * 2f + FilterRowGap + 10f;
            var visibleRows = Mathf.Clamp((_filteredIndices.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisibleRows);
            var gridHeight = visibleRows * RowHeight + 4f;
            var hitTop = gridTop + gridHeight + 10f;
            const float hitHeight = 40f;
            const float extraBtnHeight = 30f;
            var height = hitTop + 46f + hitHeight + 8f + extraBtnHeight + Margin;

            if (!PanelLayout.TryBegin(MinimumPanelWidth, height, 12f, out var layout, SampleRecording.BarHeight)) return;

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;
            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, height), Border);
            Fill(new Rect(1f, 1f, width - 2f, height - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), Accent);

            var pairTitle = _allBodies.Count > 0
                ? $"{_allBodies[_selectedA].Name}  ×  {_allBodies[_selectedB].Name}"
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
            DrawPairAndListenBar(new Rect(Margin, pairBarTop, contentWidth, PairBarHeight), layout.Pointer, ready);

            var nextFilter = FilterBar(new Rect(Margin, filterTop, contentWidth, FilterRowHeight),
                _filterLabels, 0, 7, _activeFilter, _filterStyle, layout.Pointer);
            nextFilter = FilterBar(new Rect(Margin, filterTop + FilterRowHeight + FilterRowGap, contentWidth, FilterRowHeight),
                _filterLabels, 7, 7, nextFilter, _filterStyle, layout.Pointer);
            if (nextFilter != _activeFilter)
            {
                _activeFilter = nextFilter;
                _scroll = Vector2.zero;
                RebuildFiltered();
            }

            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            DrawBodyGrid(new Rect(Margin, gridTop, contentWidth, gridHeight), layout.Pointer, ready);

            const float gap = 12f;
            var halfWidth = (contentWidth - gap) * 0.5f;
            var right = Margin + halfWidth + gap;
            GUI.Label(new Rect(Margin, hitTop, halfWidth, 20f), _countLabel, _hintStyle);
            GUI.Label(new Rect(right, hitTop, halfWidth, 20f), _durationLabel, _hintStyle);
            var count = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(Margin, hitTop + 23f, halfWidth, 18f), _hitCount, 2, 24));
            var seconds = 0.1f * Mathf.Round(GUI.HorizontalSlider(new Rect(right, hitTop + 23f, halfWidth, 18f), _seriesSeconds, 0.5f, 10f) * 10f);
            if (count != _hitCount)
            {
                _hitCount = count;
                _countLabel = $"Hits: {count}";
            }
            if (!Mathf.Approximately(seconds, _seriesSeconds))
            {
                _seriesSeconds = seconds;
                _durationLabel = $"Duration: {seconds:0.0} s";
            }

            var btnTop = hitTop + 46f;
            if (GUI.Button(new Rect(Margin, btnTop, halfWidth, hitHeight), HitLabel, _hitStyle))
                Hit();
            if (GUI.Button(new Rect(right, btnTop, halfWidth, hitHeight), new GUIContent("Multiple Hits",
                "Fires an uneven organic burst of hits across the chosen Duration to audition polyphony and live modal re-excitation."), _hitStyle))
                MultipleHits();

            var extraTop = btnTop + hitHeight + 8f;
            var thirdWidth = (contentWidth - 2f * gap) / 3f;
            if (GUI.Button(new Rect(Margin, extraTop, thirdWidth, extraBtnHeight), new GUIContent("3 Strengths",
                "Plays Soft -> Medium -> Hard hits so you can hear Hertzian contact bandwidth expand with impact speed."), _smallBtnStyle))
                AuditionStrengths();
            if (GUI.Button(new Rect(Margin + thirdWidth + gap, extraTop, thirdWidth, extraBtnHeight), new GUIContent("3 Positions (Corner → Center)",
                "Strikes Body B at Corner (0.0), Mid (0.5), and Center (1.0) to hear nodal mode weighting shift naturally."), _smallBtnStyle))
                AuditionPositions();
            if (GUI.Button(new Rect(Margin + 2f * (thirdWidth + gap), extraTop, thirdWidth, extraBtnHeight), new GUIContent("Swap A ↔ B",
                "Swaps Body A (striker) and Body B (target) so you can compare both roles."), _smallBtnStyle))
                SwapBodies();

            GUI.enabled = wasEnabled;
            DrawGuideOverlay(
                new Rect(0f, 0f, width, height),
                "Material Impacts",
                "Choose two bodies. Each rings in response to the same contact.",
                "MaterialImpacts.csd uses the mass and hardness of both bodies to shape the hit. Listen changes what you hear. A muted body still affects the contact.",
                "Select Body B and choose a glass object. Press Space to repeat the hit. Switch to wood, then choose B only and compare again. Tab switches which body you edit.",
                layout.Pointer, ref _showGuide);
            layout.End(height);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 36, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Muted } };
            _macroValueStyle = new GUIStyle(_hintStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = Text } };
            _hitStyle = new GUIStyle(GUI.skin.button) { fontSize = 19, fontStyle = FontStyle.Bold };
            _smallBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
            _filterStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _presetStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 12, normal = { textColor = Text } };
        }

        private void DrawMacros(float width, bool ready)
        {
            if (!ready) return;

            const float gap = 12f;
            var column = (width + gap) / MacroColumns;
            for (var i = 0; i < Macros.Length; i++)
            {
                var (label, channelName, format, min, max, _) = Macros[i];
                var x = Margin + (i % MacroColumns) * column;
                var y = MacrosTop + (i / MacroColumns) * MacroRowHeight;
                var sliderWidth = column - gap;

                var value = _macroState[i];
                if (_macroValues[i].Value != value)
                {
                    _macroValues[i].Value = value;
                    _macroValues[i].Label.text = value.ToString(format, CultureInfo.InvariantCulture);
                }

                GUI.Label(new Rect(x, y, sliderWidth, 20f), label, _hintStyle);
                GUI.Label(new Rect(x, y, sliderWidth, 20f), _macroValues[i].Label, _macroValueStyle);
                var next = GUI.HorizontalSlider(new Rect(x, y + 22f, sliderWidth, 18f), value, min, max);
                if (!Mathf.Approximately(next, value))
                {
                    _macroState[i] = Mathf.Clamp(next, min, max);
                    if (!string.IsNullOrEmpty(channelName))
                    {
                        _csound.SetChannel(channelName, _macroState[i]);
                    }
                    else if (_allBodies.Count > 0 && i != MacroVariation)
                    {
                        if (i == MacroSizeA || i == MacroRingA)
                            _player.SetBody(_csound, ScaledBodyA(), false);
                        else
                            _player.SetBody(_csound, ScaledBodyB(), true);
                    }
                }
            }
        }

        private void DrawPairAndListenBar(Rect bounds, Vector2 pointer, bool ready)
        {
            if (_allBodies.Count == 0) return;

            const float gap = 8f;
            var listenW = 195f;
            var bodyW = (bounds.width - listenW - 2f * gap) * 0.5f;

            var rectA = new Rect(bounds.x, bounds.y, bodyW, bounds.height);
            var rectB = new Rect(rectA.xMax + gap, bounds.y, bodyW, bounds.height);
            var rectListen = new Rect(rectB.xMax + gap, bounds.y, listenW, bounds.height);

            var labelA = new GUIContent("Body A: " + _allBodies[_selectedA].Name, "Choose the first body in the collision.");
            var labelB = new GUIContent("Body B: " + _allBodies[_selectedB].Name, "Choose the second body in the collision.");

            if (Button(rectA, labelA, _filterStyle, pointer, ready, false, !_editingBodyB))
                _editingBodyB = false;
            if (Button(rectB, labelB, _filterStyle, pointer, ready, false, _editingBodyB))
                _editingBodyB = true;

            var listenText = _listenMode == 0 ? "Listen: Both"
                : _listenMode == 1 ? "Listen: A only" : "Listen: B only";
            if (Button(rectListen, new GUIContent(listenText), _filterStyle, pointer, ready, false, _listenMode != 0))
            {
                _listenMode = (_listenMode + 1) % 3;
                if (ready) _csound.SetChannel("listen", _listenMode);
            }
        }

        private void DrawBodyGrid(Rect bounds, Vector2 pointer, bool ready)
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
            var columnWidth = (viewWidth + gap) / PresetColumns;
            var localPointer = new Vector2(
                pointer.x - bounds.x + (needsScroll ? _scroll.x : 0f),
                pointer.y - bounds.y + (needsScroll ? _scroll.y : 0f));

            var activeIndex = _editingBodyB ? _selectedB : _selectedA;

            for (var i = 0; i < _filteredIndices.Count; i++)
            {
                var bodyIdx = _filteredIndices[i];
                var entry = _allBodies[bodyIdx];
                var rect = new Rect((i % PresetColumns) * columnWidth, (i / PresetColumns) * RowHeight,
                    columnWidth - gap, RowHeight - 5f);
                var isSelected = bodyIdx == activeIndex;
                var clicked = _presetButton
                    ? _presetButton.Draw(rect, entry.Label, isSelected)
                    : Button(rect, entry.Label, _presetStyle, localPointer, ready, false, isSelected);
                if (clicked) SelectBody(bodyIdx);
            }

            if (needsScroll) GUI.EndScrollView();
            else GUI.EndGroup();
        }

        private static string PrettyName(string assetName)
        {
            if (string.IsNullOrEmpty(assetName)) return string.Empty;
            var parts = assetName.Split('_');
            if (parts.Length >= 2)
                return parts[0] + " " + SplitCamelCase(parts[1]);
            return SplitCamelCase(assetName);
        }

        private static string SplitCamelCase(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var sb = new StringBuilder(text.Length + 6);
            sb.Append(text[0]);
            for (var i = 1; i < text.Length; i++)
            {
                var c = text[i];
                if (char.IsUpper(c) && !char.IsUpper(text[i - 1]) && text[i - 1] != ' ')
                    sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
