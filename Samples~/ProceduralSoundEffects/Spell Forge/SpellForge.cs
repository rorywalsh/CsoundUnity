// SPDX-License-Identifier: MIT

using System;
using System.Linq;
using Phase = Csound.Unity.Samples.ProceduralSoundEffects.SpellPlayer.Phase;
using UnityEngine;
using UnityEngine.Serialization;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Runs the 2D spell workbench. A cast combines a charge, launch, target response and elemental accent.</summary>
    public sealed class SpellForge : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        private enum Element { Fire, Ice, Water, Wind, Earth, Arcane }
        private enum Material { Metal, Wood, Stone, Glass, Leather, Plastic, Ceramic, Composite }

        private sealed class ChoiceGroup
        {
            public GUIContent[] Labels;
            public int[] Indices;
        }

        [Serializable]
        private struct Spell
        {
            public string name;
            public Element element;
            public CsoundUnityPreset aura;
            public CsoundUnityPreset charge;
            public float chargeSeconds;
            public float swingSeconds;
            public float burstDelay;
            [Tooltip("Optional silent contact profile. Only mass, hardness and grain shape the target hit.")]
            public ImpactBodyAsset strikerOverride;
            [Tooltip("Effective contact size for an override. Zero uses the original size.")]
            public float strikerSizeScale;
        }

        [Serializable]
        private struct Target
        {
            public string name;
            public Material material;
            public ImpactBodyAsset body;
            public ImpactBodyAsset secondaryBody;
            public float sizeScale;
        }

        private SpellPlayer _player;
        private Phase _phase => _player.CurrentPhase;
        private float _charge => _player.Charge;
        private float _power => _player.Power;

        private const float Margin = 24f;
        private const float PanelHeight = 513f;
        private const float CriticalCharge = SpellPlayer.CriticalCharge;

        private static readonly GUIContent Title = new GUIContent("Spell Forge",
            "Five procedural CsoundUnity engines playing side by side: ElementalAura, EnergyCharge, MaterialImpacts, BreakingObjects, and the cast effects in SpellForgeFx.csd.");
        private static readonly GUIContent Instructions = new GUIContent(
            "Hold/Release Space: Charge/Cast   D: Cast   Esc: Cancel   ←/→: Spell   M: Aura   F1: Guide   H: Hide");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");
        private static readonly GUIContent SpellLabel = new GUIContent("Spell",
            "Choose the element and the spell to cast.");
        private static readonly GUIContent TargetLabel = new GUIContent("Target",
            "Choose what the next spell will hit. Press D to hear it. The idle aura stays the same.");
        private static readonly GUIContent CriticalLabel = new GUIContent("85% · Detonation",
            "Release at 85% or more to hear the target break and the element burst.");
        private static readonly GUIContent RoomLabel = new GUIContent("Preview room",
            "Dry bypasses the workbench filter. Room settings belong to this scene and stay out of the spell.");
        private static readonly GUIContent ChargeLabel = new GUIContent("Hold to Charge / Release to Cast",
            "Hold Space to build power. Release to launch.");
        private static readonly GUIContent CastLabel = new GUIContent("Cast",
            "Immediately launch the current spell (D).");
        private static readonly GUIContent CancelLabel = new GUIContent("Cancel",
            "Abort the active charge without launching (Esc / Backspace).");
        private static readonly GUIContent MuteLabel = new GUIContent("Mute Aura",
            "Mute the continuous sound with M. The launch, hit and detonation stay audible.");
        private static readonly GUIContent UnmuteLabel = new GUIContent("Unmute Aura",
            "Restore the continuous ElementalAura enchantment bed (M).");
        private static readonly GUIContent[] RoomLabels =
        {
            new GUIContent("Dry", "Hear the five generators without the workbench reverb."),
            new GUIContent("Dungeon", "Tight stone reflections, a short decay held close."),
            new GUIContent("Arena", "Open courtyard ambience, bright and nearly dry."),
            new GUIContent("Cavern", "A dark cave, a long tail and plenty of it.")
        };
        private static readonly GUIContent[] PhaseLabels =
        {
            new GUIContent("Idle Enchantment", "Continuous ElementalAura bed active. Hold Space to start charging."),
            new GUIContent("Charging", "EnergyCharge wind-up active. Reach 85%+ for critical fracture + detonation."),
            new GUIContent("In flight", "Stereo launch sweep active in SpellForgeFx while travelling Target Distance / Spell Speed."),
            new GUIContent("Impact", "The target rings first. A light hit adds an elemental flare. A critical hit leads into the fracture and burst."),
            new GUIContent("Detonation", "Critical elemental Burst (instr 21) + the accent in SpellForgeFx.")
        };

        [Header("CsoundUnity Engines")]
        [Tooltip("MaterialImpacts.csd generator: the physical contact layer.")]
        [SerializeField] private CsoundUnity _impacts;
        [Tooltip("BreakingObjects.csd generator: the fracture layer.")]
        [SerializeField] private CsoundUnity _breaking;
        [Tooltip("EnergyCharge.csd generator: the charge and its discharge.")]
        [SerializeField] private CsoundUnity _energy;
        [Tooltip("ElementalAura.csd generator: the elemental bed, its surges and bursts.")]
        [SerializeField] private CsoundUnity _elemental;
        [Tooltip("SpellForgeFx.csd generator: the cast sweep and the critical detonation accent.")]
        [FormerlySerializedAs("_bus")]
        [SerializeField] private CsoundUnity _fx;

        [Tooltip("Optional preview filter owned by this workbench. Leave empty to use the scene mix as is.")]
        [SerializeField] private AudioReverbFilter _previewReverb;

        private readonly struct RoomPreset
        {
            public readonly float Room, RoomHF, DecayTime, DecayHFRatio, ReflectionsLevel, ReverbLevel, HFReference;

            public RoomPreset(float room, float roomHF, float decayTime, float decayHFRatio,
                              float reflectionsLevel, float reverbLevel, float hfReference)
            {
                Room = room;
                RoomHF = roomHF;
                DecayTime = decayTime;
                DecayHFRatio = decayHFRatio;
                ReflectionsLevel = reflectionsLevel;
                ReverbLevel = reverbLevel;
                HFReference = hfReference;
            }
        }

        private static readonly RoomPreset[] Rooms =
        {
            new RoomPreset(-1100f, -700f, 1.4f, 0.65f, -1250f, -900f, 5000f),
            new RoomPreset(-1600f, -300f, 0.8f, 0.80f, -1400f, -1500f, 6500f),
            new RoomPreset(-600f, -1200f, 3.2f, 0.55f, -1100f, -400f, 3800f)
        };

        [Header("Spell & Target Catalog")]
        [Tooltip("Optional shared SpellDefinition ScriptableObjects merged into the 2D catalog (reusable identically in Spell Forge 3D).")]
        [SerializeField] private SpellDefinition[] _spellDefinitions;
        [Tooltip("30 authored spells pairing ElementalAura + EnergyCharge presets.")]
        [SerializeField] private Spell[] _spells;
        [Tooltip("40 authored targets backed by shared ImpactBodyAsset physical profiles.")]
        [SerializeField] private Target[] _targets;
        private bool _showGuide;

        private ChoiceGroup[] _spellGroups;
        private ChoiceGroup[] _targetGroups;
        private GUIContent[] _elementLabels;
        private GUIContent[] _materialLabels;
        private static readonly GUIContent TraceLabel = new GUIContent("Impacts",
            "The trace follows the impacts engine. The other four engines reach the listener on their own AudioSources.");

        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _optionStyle;
        private GUIStyle _traceStyle;
        private WaveformTrace _trace;
        private int _elementIndex;
        private int _spellSlot;
        private int _materialIndex;
        private int _targetSlot;
        private int SpellIndex => _spellGroups[_elementIndex].Indices[_spellSlot];
        private int TargetIndex => _targetGroups[_materialIndex].Indices[_targetSlot];
        private int _roomIndex;
        private int _targetDistance = 12;
        private int _spellSpeed = 24;
        private string _distanceLabel = "Target distance · 12 m";
        private string _speedLabel = "Spell speed · 24 m/s";
        private string _flightLabel = "Flight · 0.50 s";
        private float FlightSeconds => (float)_targetDistance / _spellSpeed;
        private bool _ready;
        private bool _visible = true;
        private bool _auraMuted;
        private bool _spaceHeld;
        private int _chargeControl;
        private int _auraDb = -9;
        private string _auraLabel = "Aura · -9 dB";

        // Script reload can discard the runtime-only player or GUI caches without calling Awake again.
        private void OnEnable()
        {
            if (_player != null) return;
            _ready = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            _previewReverb = null;
            RoomLabel.text = "Preview room (native only)";
#endif
            MergeSpellDefinitions();
            if (!_fx || !_impacts || !_breaking || !_energy || !_elemental ||
                _spells == null || _spells.Length == 0 || _targets == null || _targets.Length == 0)
            {
                Debug.LogError("Spell Forge requires its five generators, spells and targets.", this);
                enabled = false;
                return;
            }

            _player = new SpellPlayer(_impacts, _breaking, _energy, _elemental, _fx);
            _trace = new WaveformTrace(_impacts.GetAudioChannelReader("main_out_0"));
            (_elementLabels, _spellGroups) = BuildGroups(_spells, spell => spell.element, spell => spell.name);
            (_materialLabels, _targetGroups) = BuildGroups(_targets, target => target.material, target => target.name);
        }

        private void MergeSpellDefinitions()
        {
            var definitions = _spellDefinitions != null && _spellDefinitions.Length > 0
                ? _spellDefinitions
                : SpellDefinition.LoadShared();
            if (definitions.Length == 0) return;
            var merged = new System.Collections.Generic.List<Spell>(_spells ?? Array.Empty<Spell>());
            foreach (var def in definitions)
            {
                if (def == null) continue;
                if (!def.auraPreset || !def.chargePreset)
                {
                    Debug.LogWarning($"Spell Forge skipped {def.name}. Assign both an aura preset and a charge preset.", def);
                    continue;
                }
                var entry = new Spell
                {
                    name = string.IsNullOrWhiteSpace(def.spellName) ? def.name : def.spellName,
                    element = (Element)Mathf.Clamp((int)def.element, 0, 5),
                    aura = def.auraPreset,
                    charge = def.chargePreset,
                    chargeSeconds = def.windupSeconds,
                    swingSeconds = def.swingSeconds,
                    burstDelay = def.burstDelay,
                    strikerOverride = def.strikerOverride,
                    strikerSizeScale = def.strikerSizeScale > 0.01f ? def.strikerSizeScale : 1f
                };
                var existing = merged.FindIndex(s => string.Equals(s.name, entry.name, StringComparison.OrdinalIgnoreCase));
                if (existing >= 0) merged[existing] = entry;
                else merged.Add(entry);
            }
            _spells = merged.ToArray();
        }

        private static (GUIContent[] Labels, ChoiceGroup[] Groups) BuildGroups<T, TCategory>(
            T[] entries, Func<T, TCategory> category, Func<T, string> name) where TCategory : Enum
        {
            var groups = entries.Select((entry, index) => (entry, index))
                .GroupBy(item => category(item.entry)).OrderBy(group => group.Key).ToArray();
            return (groups.Select(group => new GUIContent(group.Key.ToString())).ToArray(),
                groups.Select(group => new ChoiceGroup
                {
                    Labels = group.Select(item => new GUIContent(name(item.entry))).ToArray(),
                    Indices = group.Select(item => item.index).ToArray()
                }).ToArray());
        }

        private void ApplyRoom()
        {
            if (!_previewReverb) return;
            _previewReverb.enabled = false;
            if (_roomIndex == 0) return;
            var preset = Rooms[_roomIndex - 1];
            _previewReverb.reverbPreset = AudioReverbPreset.User;
            _previewReverb.dryLevel = 0f;
            _previewReverb.room = preset.Room;
            _previewReverb.roomHF = preset.RoomHF;
            _previewReverb.decayTime = preset.DecayTime;
            _previewReverb.decayHFRatio = preset.DecayHFRatio;
            _previewReverb.reflectionsLevel = preset.ReflectionsLevel;
            _previewReverb.reverbLevel = preset.ReverbLevel;
            _previewReverb.hfReference = preset.HFReference;
            _previewReverb.roomLF = -300f;
            _previewReverb.lfReference = 250f;
            _previewReverb.diffusion = 85f;
            _previewReverb.density = 80f;
            _previewReverb.reflectionsDelay = 0.018f;
            _previewReverb.reverbDelay = 0.032f;
            _previewReverb.enabled = true;
        }

        private void Update()
        {
            if (!_player.IsReady)
            {
                _ready = false;
                _spaceHeld = false;
                _player.Tick();
                _trace.Clear();
                return;
            }

            if (!_ready)
            {
                _ready = true;
                ApplySpell();
                ApplyTarget();
                ApplyRoom();
            }

            _player.Tick();
            if (_visible) _trace.Update();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                _spaceHeld = false;
                if (_phase == Phase.Charging) CancelCharge();
            }
        }

        private void OnDisable()
        {
            _spaceHeld = false;
            if (_ready) CancelCharge();
            if (_previewReverb) _previewReverb.enabled = false;
            _ready = false;
        }

        private void OnDestroy() => _trace?.Dispose();

        private void ApplySpell()
        {
            var spell = _spells[SpellIndex];
            _player.SetSpell((SpellElement)spell.element, spell.aura, spell.charge, spell.chargeSeconds,
                spell.swingSeconds, spell.burstDelay, spell.strikerOverride, spell.strikerSizeScale);
            ApplyAuraLevel();
        }

        private void ApplyTarget()
        {
            var target = _targets[TargetIndex];
            _player.SetTarget(target.body, target.secondaryBody, target.sizeScale);
        }

        private void BeginCharge() => _player.BeginCharge();
        private void CancelCharge() => _player.CancelCharge();
        private void Cast() => _player.Cast(FlightSeconds);

        private void ApplyAuraLevel()
        {
            _player.SetAuraLevel(_auraMuted ? -60f : _auraDb);
        }

        private void ToggleAura()
        {
            _auraMuted = !_auraMuted;
            ApplyAuraLevel();
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.H)
            {
                _visible = !_visible;
                if (!_visible)
                {
                    if (!_spaceHeld && _phase == Phase.Charging) CancelCharge();
                    if (_chargeControl != 0 && GUIUtility.hotControl == _chargeControl) GUIUtility.hotControl = 0;
                }
                input.Use();
            }
            if (_ready) HandleKeyboard(input);
            if (!_visible || !PanelLayout.TryBegin(MinimumPanelWidth, PanelHeight, 12f, out var layout, SampleRecording.BarHeight)) return;

            EnsureStyles();
            var width = layout.Width - Margin * 2f;
            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, layout.Width, PanelHeight), Panel);
            Fill(new Rect(0f, 0f, layout.Width, 3f), Accent);
            _recording.Draw(layout.Width, Title.text, _ready ? _spells[SpellIndex].name : null);
            DrawPresetHeader(new Rect(Margin, 13f, width, 42f), Title, _titleStyle,
                _ready ? _spells[SpellIndex].name : null, _ready ? _targets[TargetIndex].name : null);
            GUI.Label(new Rect(Margin, 57f, width - 104f, 21f), _ready ? Instructions : Initialising, _labelStyle);
            DrawGuideToggle(new Rect(Margin + width - 96f, 55f, 96f, 23f), layout.Pointer, ref _showGuide);
            var wave = new Rect(Margin, 89f, width, WaveformTrace.Height);
            Fill(wave, Track);
            if (_trace.HasTrace) _trace.Draw(wave, Accent);
            GUI.Label(new Rect(wave.x + 6f, wave.y + 1f, width - 12f, 16f), TraceLabel, _traceStyle);
            GUI.Label(new Rect(Margin, 134f, width, 22f), PhaseLabels[(int)_phase], _labelStyle);

            var meter = new Rect(Margin, 160f, width, 7f);
            Fill(meter, Track);
            var level = _phase == Phase.Charging ? _charge : _phase == Phase.Idle ? 0f : _power;
            Fill(new Rect(meter.x, meter.y, meter.width * level, meter.height), Accent);
            var threshold = meter.x + width * CriticalCharge;
            Fill(new Rect(threshold, meter.y - 2f, 1f, meter.height + 4f), Text);
            GUI.Label(new Rect(threshold - 100f, 134f, 150f, 22f), CriticalLabel, _labelStyle);

            DrawChoices(layout, width);
            DrawFlightControls(width);
            DrawActions(width, layout.Pointer);
            DrawGuideOverlay(
                new Rect(0f, 0f, layout.Width, PanelHeight),
                "Spell Forge",
                "The idle sound comes from the caster. Changing the target affects the next impact.",
                "The spell supplies the element and the target supplies the ringing sound. Striker Override changes the contact without adding a sound. Choose Dry to hear the spell without room reverb.",
                "Choose Ember Lance and press M to mute its aura. Press D to cast at the Anvil. Wait for idle, then repeat on Oak Door and Crystal Shell. Hold Space to 85% or more and release for a detonation.",
                layout.Pointer, ref _showGuide);
            layout.End(PanelHeight);
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Muted } };
            _traceStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, normal = { textColor = Muted } };
            _optionStyle = new GUIStyle(GUIStyle.none)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold,
                normal = { textColor = Text }, hover = { textColor = Text }
            };
        }

        private void DrawChoices(PanelLayout layout, float width)
        {
            var canSelect = _ready && _phase == Phase.Idle;
            var enabled = GUI.enabled;
            GUI.enabled = enabled && canSelect;
            var element = DrawChoice(181f, width, SpellLabel, _elementLabels, _elementIndex, layout.Pointer);
            var spell = DrawOptions(231f, width, _spellGroups[element].Labels,
                element == _elementIndex ? _spellSlot : 0, layout.Pointer);
            if (canSelect && (element != _elementIndex || spell != _spellSlot))
            {
                _elementIndex = element;
                _spellSlot = spell;
                ApplySpell();
            }

            var material = DrawChoice(262f, width, TargetLabel, _materialLabels, _materialIndex, layout.Pointer);
            var target = DrawOptions(312f, width, _targetGroups[material].Labels,
                material == _materialIndex ? _targetSlot : 0, layout.Pointer);
            if (canSelect && (material != _materialIndex || target != _targetSlot))
            {
                _materialIndex = material;
                _targetSlot = target;
                ApplyTarget();
            }

            var previewWidth = width * 0.64f;
            GUI.enabled = enabled && _ready && _previewReverb != null;
            var room = DrawChoice(343f, previewWidth, RoomLabel, RoomLabels, _roomIndex, layout.Pointer);
            if (GUI.enabled && room != _roomIndex)
            {
                _roomIndex = room;
                ApplyRoom();
            }
            GUI.enabled = enabled && _ready;
            var x = Margin + previewWidth + 16f;
            var sliderWidth = width - previewWidth - 16f;
            GUI.Label(new Rect(x, 343f, sliderWidth, 19f), _auraMuted ? "Aura · Muted" : _auraLabel, _labelStyle);
            var db = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(x, 367f, sliderWidth, 18f), _auraDb, -30f, 0f));
            if (db != _auraDb)
            {
                _auraDb = db;
                _auraLabel = $"Aura · {db} dB";
                _auraMuted = false;
                ApplyAuraLevel();
            }
            GUI.enabled = enabled;
        }

        private int DrawChoice(float top, float width, GUIContent name, GUIContent[] options, int index, Vector2 pointer)
        {
            GUI.Label(new Rect(Margin, top, width, 19f), name, _labelStyle);
            return DrawOptions(top + 19f, width, options, index, pointer);
        }

        private int DrawOptions(float top, float width, GUIContent[] options, int index, Vector2 pointer) =>
            FilterBar(new Rect(Margin, top, width, 26f), options, index, _optionStyle, pointer);

        private void DrawFlightControls(float width)
        {
            const float gap = 16f;
            const float readoutWidth = 100f;
            var sliderWidth = (width - readoutWidth - 2f * gap) * 0.5f;
            var speedX = Margin + sliderWidth + gap;
            var distance = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(Margin, 427f, sliderWidth, 18f), _targetDistance, 1f, 30f));
            var speed = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(speedX, 427f, sliderWidth, 18f), _spellSpeed, 5f, 60f));
            if (distance != _targetDistance || speed != _spellSpeed)
            {
                _targetDistance = distance;
                _spellSpeed = speed;
                _distanceLabel = $"Target distance · {distance} m";
                _speedLabel = $"Spell speed · {speed} m/s";
                _flightLabel = $"Flight · {FlightSeconds:0.00} s";
            }
            GUI.Label(new Rect(Margin, 402f, sliderWidth, 22f), _distanceLabel, _labelStyle);
            GUI.Label(new Rect(speedX, 402f, sliderWidth, 22f), _speedLabel, _labelStyle);
            GUI.Label(new Rect(speedX + sliderWidth + gap, 402f, readoutWidth, 22f), _flightLabel, _labelStyle);
        }

        private void DrawActions(float width, Vector2 pointer)
        {
            const float top = 457f;
            const float height = 37f;
            const float gap = 8f;
            var unit = (width - 3f * gap) / 5f;
            var chargeButton = new Rect(Margin, top, unit * 2f, height);
            HandleChargeButton(chargeButton, pointer);
            Button(chargeButton, ChargeLabel, _optionStyle, pointer, _ready && _phase == Phase.Idle, true, _phase == Phase.Charging);

            var castButton = new Rect(chargeButton.xMax + gap, top, unit, height);
            if (Button(castButton, CastLabel, _optionStyle, pointer, _ready && _phase == Phase.Idle)) Cast();

            var cancelButton = new Rect(castButton.xMax + gap, top, unit, height);
            if (Button(cancelButton, CancelLabel, _optionStyle, pointer, _ready && _phase == Phase.Charging)) CancelCharge();

            var muteButton = new Rect(cancelButton.xMax + gap, top, unit, height);
            if (Button(muteButton, _auraMuted ? UnmuteLabel : MuteLabel, _optionStyle, pointer, _ready)) ToggleAura();
        }

        private void HandleChargeButton(Rect bounds, Vector2 pointer)
        {
            var control = GUIUtility.GetControlID(FocusType.Passive, bounds);
            _chargeControl = control;
            if (GUIUtility.hotControl == control && _phase != Phase.Charging) GUIUtility.hotControl = 0;

            var input = Event.current;
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (!_ready || _phase != Phase.Idle || _spaceHeld || input.button != 0 || !bounds.Contains(pointer)) return;
                    GUIUtility.hotControl = control;
                    BeginCharge();
                    input.Use();
                    break;
                case EventType.MouseUp:
                    if (input.button != 0 || GUIUtility.hotControl != control) return;
                    GUIUtility.hotControl = 0;
                    Cast();
                    input.Use();
                    break;
                case EventType.Ignore:
                    if (GUIUtility.hotControl != control) return;
                    GUIUtility.hotControl = 0;
                    CancelCharge();
                    break;
            }
        }

        private void HandleKeyboard(Event input)
        {
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.Space && _spaceHeld)
            {
                _spaceHeld = false;
                if (_phase == Phase.Charging) Cast();
                input.Use();
                return;
            }
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.M)
            {
                ToggleAura();
                input.Use();
                return;
            }
            if (input.type != EventType.KeyDown) return;

            switch (input.keyCode)
            {
                case KeyCode.Space:
                    if (!_spaceHeld && _phase == Phase.Idle)
                    {
                        _spaceHeld = true;
                        BeginCharge();
                    }
                    break;
                case KeyCode.D:
                    Cast();
                    break;
                case KeyCode.Backspace:
                case KeyCode.Escape:
                    if (_phase == Phase.Charging) CancelCharge();
                    break;
                default:
                    var step = PresetStep(input);
                    if (step == 0 || _phase != Phase.Idle) return;
                    _spellSlot = NextPresetIndex(_spellSlot, _spellGroups[_elementIndex].Indices.Length, step);
                    ApplySpell();
                    break;
            }
            input.Use();
        }
    }
}
