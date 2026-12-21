// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Interactive panel for the procedural Elemental Aura instrument (Fire, Ice, Water, Wind,
    /// Earth, Arcane). Shapes the live continuous aura, fires one-shot Surges and elemental Bursts
    /// (Fireball, Glacial Shatter, Wave Crash, Thunderclap, Quake, Void Implosion), and filters
    /// presets automatically by each preset's element channel.
    /// </summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class ElementalAura : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        private const float Margin = 24f;
        private const float MacrosTop = 160f;
        private const float MacroRowHeight = 42f;
        private const int MacroColumns = 3;
        private const int PresetColumns = 4;
        private const float PresetRowHeight = 32f;
        private const int MaxVisiblePresetRows = 4;

        private static readonly GUIContent Title = new GUIContent("Elemental Aura",
            "Modular procedural nature & magic synthesis (Shared/UDOs/ElementalAura.udo + Shared/UDOs/Elements/Air.udo): Fire, Ice, Water, Wind, Earth, Arcane.");
        private static readonly GUIContent Instructions =
            new GUIContent("Space: Surge   B/D: Burst   M: Mute   ←/→: Preset   F1: Guide   H: Hide");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");
        private static readonly GUIContent PresetsLabel = new GUIContent("Presets",
            "Filter and audition 30 presets across all 6 elements. Click the active preset again to restore its saved channel values.");
        private static readonly GUIContent MuteLabel = new GUIContent("Mute Aura (M)",
            "Silence the continuous elemental bed while keeping one-shot Surge and Burst active.");
        private static readonly GUIContent UnmuteLabel = new GUIContent("Unmute Aura (M)",
            "Resume the continuous elemental bed.");
        private static readonly GUIContent SurgeLabel = new GUIContent("Surge (Space)",
            "Play a short flare of the selected element.");

        private static readonly GUIContent[] BurstLabels =
        {
            new GUIContent("Fireball (B)", "A low hit and a rush of flame followed by falling embers."),
            new GUIContent("Glacial Shatter (B)", "An icy crack followed by creaks and smaller shards."),
            new GUIContent("Wave Crash (B)", "A wave breaks into foam and bubbles."),
            new GUIContent("Thunderclap (B)", "A pair of sharp cracks followed by rolling echoes."),
            new GUIContent("Earthquake (B)", "A low impact followed by tumbling rocks."),
            new GUIContent("Arcane Burst (B)", "Below 0.35 brightness you hear an implosion. At 0.35 and above you hear a rising chord.")
        };

        private static readonly string[] ElementNames =
        {
            "Fire", "Ice", "Water", "Wind", "Earth", "Arcane"
        };

        private static readonly (string Channel, string Format, string Tooltip)[] Sliders =
        {
            ("intensity", "0.00", "Raise the continuous sound and the rate of small events."),
            ("turbulence", "0.00", "Make the sound less steady, from flickering flames to gusts of wind."),
            ("detail", "0.00", "Add more small sounds, such as embers, bubbles or chimes."),
            ("pitch", "0.00'×'", "Shift the element higher or lower. A value of 1 keeps the original pitch."),
            ("brightness", "0.00", "Bring out higher tones. Arcane bursts change character at 0.35."),
            ("whistle", "0.00", "Bring out the characteristic tone, such as a wind whistle or an Arcane choir."),
            ("motion", "0.00", "Change how fast and how far the sound moves across the stereo field."),
            ("subWeight", "0.00", "Bring out the low rumble underneath the element."),
            ("surgeAir", "0.00", "Adjust the rush of air on surges and bursts that include it."),
            ("outputGain", "0.00", "Adjust the overall level before loud peaks are softened.")
        };
        private bool _showGuide;

        [SerializeField, Tooltip("Draws the preset buttons. Left empty, plain buttons are used.")]
        private PanelPresetButton _presetButton;

        [SerializeField, Tooltip("Optional preset list. Left empty, all ElementalAura presets in Resources/Presets are loaded.")]
        private CsoundUnityPreset[] _presets;

        private CsoundUnity _csound;
        private WaveformTrace _trace;

        private readonly List<PresetEntry> _allPresets = new List<PresetEntry>(24);
        private readonly List<PresetEntry> _filteredPresets = new List<PresetEntry>(24);
        private GUIContent[] _filterLabels = Array.Empty<GUIContent>();
        private int _activeFilter; // 0 = All, 1..6 = Element index + 1
        private CsoundUnityPreset _activePreset;
        private Vector2 _presetScroll;

        private readonly GUIContent[] _sliderLabels = new GUIContent[Sliders.Length];
        private readonly GUIContent[] _sliderValueLabels = new GUIContent[Sliders.Length];
        private readonly float[] _sliderDisplayedValues = new float[Sliders.Length];

        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _actionStyle;
        private GUIStyle _filterStyle;
        private GUIStyle _presetStyle;
        private bool _visible = true;
        private bool _auraMuted;
        private bool _appliedInitialPreset;

        private struct PresetEntry
        {
            public CsoundUnityPreset Preset;
            public GUIContent Label;
            public int ElementIndex; // 0..5
        }

        private bool Ready => _csound && _csound.IsInitialized && _csound.HasCompiled;

        private void Awake()
        {
            _csound = GetComponent<CsoundUnity>();
            _trace = new WaveformTrace(_csound.GetAudioChannelReader("main_out_0"));
            for (var i = 0; i < Sliders.Length; i++)
            {
                _sliderLabels[i] = new GUIContent();
                _sliderValueLabels[i] = new GUIContent();
                _sliderDisplayedValues[i] = float.NaN;
            }
            LoadPresets();
        }

        private void OnEnable()
        {
            _csound.OnCsoundInitialized += SyncAuraMute;
            SyncAuraMute();
        }

        private void SyncAuraMute()
        {
            if (Ready) _csound.SetChannel("auraMute", _auraMuted ? 1f : 0f);
        }

        private void ToggleAuraMute()
        {
            _auraMuted = !_auraMuted;
            SyncAuraMute();
        }

        private void Update()
        {
            if (Ready)
            {
                if (!_appliedInitialPreset && _allPresets.Count > 0)
                {
                    _appliedInitialPreset = true;
                    ApplyPreset(_allPresets[0].Preset);
                }
                if (_visible) _trace.Update();
            }
        }

        private void OnDisable()
        {
            _csound.OnCsoundInitialized -= SyncAuraMute;
            if (Ready) _csound.SetChannel("auraMute", 0f);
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
            if (ready && input.type == EventType.KeyUp && input.keyCode == KeyCode.M)
            {
                ToggleAuraMute();
                input.Use();
            }
            var step = PresetStep(input);
            if (ready && input.type == EventType.KeyDown)
            {
                if (input.keyCode == KeyCode.Space)
                {
                    if (input.shift) TriggerBurst();
                    else TriggerSurge();
                    input.Use();
                }
                else if (input.keyCode == KeyCode.B || input.keyCode == KeyCode.D)
                {
                    TriggerBurst();
                    input.Use();
                }
                else if (step != 0)
                {
                    StepPreset(step);
                    input.Use();
                }
            }

            if (!_visible) return;

            EnsureStyles();

            var sliderRows = (Sliders.Length + MacroColumns - 1) / MacroColumns;
            var filterTop = MacrosTop + sliderRows * MacroRowHeight + 8f;
            const float filterLabelHeight = 20f;
            const float filterBarHeight = 26f;
            var gridTop = filterTop + filterLabelHeight + filterBarHeight + 8f;
            var visibleRows = Mathf.Clamp((_filteredPresets.Count + PresetColumns - 1) / PresetColumns, 1, MaxVisiblePresetRows);
            var gridHeight = visibleRows * PresetRowHeight + 4f;
            var actionsTop = gridTop + gridHeight + 12f;
            const float actionsHeight = 40f;
            var height = actionsTop + actionsHeight + Margin;

            if (!PanelLayout.TryBegin(MinimumPanelWidth, height, 12f, out var layout, SampleRecording.BarHeight)) return;

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;

            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, height), Border);
            Fill(new Rect(1f, 1f, width - 2f, height - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), Accent);

            _recording.Draw(layout.Width, Title.text, _csound.CurrentPresetName);
            DrawPresetHeader(new Rect(Margin, 17f, contentWidth, 48f), Title, _titleStyle, _csound.CurrentPresetName);
            GUI.Label(new Rect(Margin, 71f, contentWidth - 104f, 24f), ready ? Instructions : Initialising, _hintStyle);
            DrawGuideToggle(new Rect(Margin + contentWidth - 96f, 70f, 96f, 24f), layout.Pointer, ref _showGuide);

            var traceBounds = new Rect(Margin, 105f, contentWidth, WaveformTrace.Height);
            Fill(traceBounds, Track);
            if (ready && _trace.HasTrace) _trace.Draw(traceBounds, Accent);
            else Fill(new Rect(traceBounds.x, traceBounds.center.y, traceBounds.width, 1f), Border);

            DrawSliders(contentWidth, ready);

            GUI.Label(new Rect(Margin, filterTop, contentWidth, filterLabelHeight), PresetsLabel, _hintStyle);
            var filterRect = new Rect(Margin, filterTop + filterLabelHeight + 2f, contentWidth, filterBarHeight);
            var nextFilter = FilterBar(filterRect, _filterLabels, _activeFilter, _filterStyle, layout.Pointer);
            if (nextFilter != _activeFilter)
            {
                _activeFilter = nextFilter;
                _presetScroll = Vector2.zero;
                RebuildFilteredList();
            }

            DrawPresets(new Rect(Margin, gridTop, contentWidth, gridHeight), layout.Pointer, ready);

            var currentElement = CurrentElementIndex();
            const float gap = 12f;
            var actionWidth = (contentWidth - 2f * gap) / 3f;
            var surgeRect = new Rect(Margin, actionsTop, actionWidth, actionsHeight);
            var burstRect = new Rect(surgeRect.xMax + gap, actionsTop, actionWidth, actionsHeight);
            var muteRect = new Rect(burstRect.xMax + gap, actionsTop, actionWidth, actionsHeight);
            if (Button(muteRect, _auraMuted ? UnmuteLabel : MuteLabel, _actionStyle, layout.Pointer, ready, false, _auraMuted))
            {
                ToggleAuraMute();
            }

            if (Button(surgeRect, SurgeLabel, _actionStyle, layout.Pointer, ready))
            {
                TriggerSurge();
            }
            if (Button(burstRect, BurstLabels[currentElement], _actionStyle, layout.Pointer, ready))
            {
                TriggerBurst();
            }

            DrawGuideOverlay(
                new Rect(0f, 0f, width, height),
                "Elemental Aura",
                "Each element has a continuous sound, a short surge and a larger burst.",
                "ElementalAura.csd adds small sounds such as sparks and drops to the continuous layer. For an Arcane burst, brightness below 0.35 produces an implosion. Higher settings produce a rising chord.",
                "Select Arcane and choose Void Rift. Press M to mute the continuous sound. Try Space for a surge and B for a burst. Switch to Healing Aura and try B again.",
                layout.Pointer, ref _showGuide);

            layout.End(height);
        }

        /// <summary>Fires a short elemental surge / flare using the active element.</summary>
        public void TriggerSurge(float strength = 0.90f)
        {
            if (!Ready) return;
            var el = CurrentElementIndex();
            _csound.SendScoreEvent(FormattableString.Invariant($"i 20 0 1 {el} {Mathf.Clamp(strength, 0.1f, 1.2f):0.###}"));
        }

        /// <summary>Fires a dramatic elemental burst (Fireball, Glacial Shatter, Wave Crash, Thunderclap, Quake, Void Implosion).</summary>
        public void TriggerBurst(float strength = 0.95f)
        {
            if (!Ready) return;
            var el = CurrentElementIndex();
            _csound.SendScoreEvent(FormattableString.Invariant($"i 21 0 1 {el} {Mathf.Clamp(strength, 0.15f, 1.2f):0.###}"));
        }

        /// <summary>Applies a preset and marks it active on the panel.</summary>
        public void ApplyPreset(CsoundUnityPreset preset)
        {
            if (!preset || !Ready) return;
            _csound.SendScoreEvent("i 97 0 0.001");
            ElementalAuraDefaults.Apply(_csound);
            _csound.SetPreset(preset);
            _activePreset = preset;
        }

        private void StepPreset(int step)
        {
            if (_filteredPresets.Count == 0) return;
            var current = _filteredPresets.FindIndex(entry => entry.Preset == _activePreset);
            var next = NextPresetIndex(current, _filteredPresets.Count, step);
            ApplyPreset(_filteredPresets[next].Preset);
            _presetScroll.y = RevealPresetRow(_presetScroll.y, next, PresetColumns, PresetRowHeight, MaxVisiblePresetRows);
        }

        private int CurrentElementIndex()
        {
            var ctrl = _csound ? _csound.GetChannelController("element") : null;
            return ctrl != null ? Mathf.Clamp(Mathf.RoundToInt(ctrl.value), 0, ElementNames.Length - 1) : 0;
        }

        private void LoadPresets()
        {
            _allPresets.Clear();
            var source = (_presets != null && _presets.Length > 0)
                ? _presets
                : Array.FindAll(
                    Resources.LoadAll<CsoundUnityPreset>("Presets"),
                    p => p && p.csoundFileName == _csound.csoundFileName);

            var counts = new int[ElementNames.Length];
            foreach (var preset in source)
            {
                if (!preset) continue;
                var el = ExtractElementIndex(preset);
                counts[el]++;
                _allPresets.Add(new PresetEntry
                {
                    Preset = preset,
                    Label = PresetLabel(preset.presetName),
                    ElementIndex = el
                });
            }

            // Sort by element order, then alphabetically within each element
            _allPresets.Sort((a, b) =>
            {
                var cmp = a.ElementIndex.CompareTo(b.ElementIndex);
                return cmp != 0 ? cmp : string.Compare(a.Preset.presetName, b.Preset.presetName, StringComparison.OrdinalIgnoreCase);
            });

            _filterLabels = new GUIContent[ElementNames.Length + 1];
            _filterLabels[0] = new GUIContent($"All ({_allPresets.Count})");
            for (var i = 0; i < ElementNames.Length; i++)
            {
                _filterLabels[i + 1] = new GUIContent($"{ElementNames[i]} ({counts[i]})");
            }

            RebuildFilteredList();
        }

        private void RebuildFilteredList()
        {
            _filteredPresets.Clear();
            for (var i = 0; i < _allPresets.Count; i++)
            {
                var entry = _allPresets[i];
                if (_activeFilter == 0 || entry.ElementIndex == _activeFilter - 1)
                {
                    _filteredPresets.Add(entry);
                }
            }
        }

        private static int ExtractElementIndex(CsoundUnityPreset preset)
        {
            if (preset.channels == null) return 0;
            for (var i = 0; i < preset.channels.Count; i++)
            {
                var ch = preset.channels[i];
                if (ch != null && ch.channel == "element")
                {
                    return Mathf.Clamp(Mathf.RoundToInt(ch.value), 0, ElementNames.Length - 1);
                }
            }
            return 0;
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 34, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _hintStyle = new GUIStyle(GUI.skin.label)
                { fontSize = 15, normal = { textColor = Muted } };
            _valueStyle = new GUIStyle(_hintStyle)
                { alignment = TextAnchor.MiddleRight, normal = { textColor = Text } };
            _actionStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _filterStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _presetStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 14, normal = { textColor = Text } };
        }

        private void DrawSliders(float width, bool ready)
        {
            if (!ready) return;

            const float gap = 14f;
            var column = (width + gap) / MacroColumns;
            for (var i = 0; i < Sliders.Length; i++)
            {
                var (channelName, format, tooltip) = Sliders[i];
                var channel = _csound.GetChannelController(channelName);
                if (channel == null) continue;

                var x = Margin + i % MacroColumns * column;
                var y = MacrosTop + i / MacroColumns * MacroRowHeight;
                var sliderWidth = column - gap;
                var value = (float)channel.CsoundValue;
                var label = _sliderLabels[i];
                var labelText = string.IsNullOrEmpty(channel.text) ? channel.channel : channel.text;
                if (label.text != labelText) label.text = labelText;
                if (label.tooltip != tooltip) label.tooltip = tooltip;

                if (_sliderDisplayedValues[i] != value)
                {
                    _sliderDisplayedValues[i] = value;
                    _sliderValueLabels[i].text = value.ToString(format);
                }

                GUI.Label(new Rect(x, y, sliderWidth, 19f), label, _hintStyle);
                GUI.Label(new Rect(x, y, sliderWidth, 19f), _sliderValueLabels[i], _valueStyle);
                var next = GUI.HorizontalSlider(new Rect(x, y + 21f, sliderWidth, 16f), value, channel.min, channel.max);
                if (next != value)
                {
                    _csound.SetChannel(channelName, Mathf.Clamp(next, channel.min, channel.max));
                }
            }
        }

        private void DrawPresets(Rect bounds, Vector2 pointer, bool ready)
        {
            if (_filteredPresets.Count == 0) return;

            var totalRows = (_filteredPresets.Count + PresetColumns - 1) / PresetColumns;
            var contentHeight = totalRows * PresetRowHeight;
            var needsScroll = contentHeight > bounds.height + 1f;
            const float scrollBarReserve = 18f;
            var viewWidth = needsScroll ? bounds.width - scrollBarReserve : bounds.width;

            var viewRect = new Rect(0f, 0f, viewWidth, contentHeight);
            if (needsScroll)
            {
                _presetScroll = GUI.BeginScrollView(bounds, _presetScroll, viewRect, false, true);
            }
            else
            {
                GUI.BeginGroup(bounds);
            }

            const float gap = 8f;
            var colWidth = (viewWidth + gap) / PresetColumns;
            var localPointer = new Vector2(pointer.x - bounds.x + (needsScroll ? _presetScroll.x : 0f),
                pointer.y - bounds.y + (needsScroll ? _presetScroll.y : 0f));

            for (var i = 0; i < _filteredPresets.Count; i++)
            {
                var entry = _filteredPresets[i];
                var x = (i % PresetColumns) * colWidth;
                var y = (i / PresetColumns) * PresetRowHeight;
                var rect = new Rect(x, y, colWidth - gap, 28f);
                var isSelected = entry.Preset == _activePreset;

                var clicked = _presetButton
                    ? _presetButton.Draw(rect, entry.Label, isSelected)
                    : Button(rect, entry.Label, _presetStyle, localPointer, ready, false, isSelected);
                if (clicked && ready)
                {
                    ApplyPreset(entry.Preset);
                }
            }

            if (needsScroll) GUI.EndScrollView();
            else GUI.EndGroup();
        }
    }
}
