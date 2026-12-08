// SPDX-License-Identifier: MIT

using System;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class MaterialsDemo : MonoBehaviour
    {
        private const float Margin = 24f;
        private const float MacrosTop = 160f;
        private const float MacroRowHeight = 46f;
        private const float PresetsTop = 266f;
        private const float RowHeight = 36f;
        private const int PresetColumns = 4;
        private const int MacroColumns = 2;

        private static readonly GUIContent Title = new GUIContent("Material Impacts",
            "Strike several bodies in one Csound instance. Their resonances overlap independently.");
        private static readonly GUIContent Instructions = new GUIContent("Choose an object, then press Hit or Space.");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");
        private static readonly GUIContent HitLabel = new GUIContent("Hit");

        private static readonly (GUIContent Label, string Channel, string Format, float DisplayScale)[] Macros =
        {
            (new GUIContent("Object size", "Larger objects lower the strike pitch."), "objectSize", "0.00'×'", 1f),
            (new GUIContent("Thickness", "Changes the weight and pitch of the contact."), "thickness", "0.00'×'", 1f),
            (new GUIContent("Ring time", "Nominal decay of the object's low modes after the next strike."), "ringTime", "0.00' s'", 1f),
            (new GUIContent("Strike angle", "From a square hit to a glancing blow."), "strikeAngle", "0'°'", 80f),
        };

        [SerializeField] private PanelPresetButton _presetButton;
        [SerializeField, Tooltip("Each preset has its own object identity and can ring alongside the others.")]
        private CsoundUnityPreset[] _objects;

        private CsoundUnity _csound;
        private WaveformTrace _trace;
        private GUIContent[] _objectLabels;
        private (float Value, GUIContent Label)[] _macroValues;
        private GUIStyle _titleStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _macroValueStyle;
        private GUIStyle _hitStyle;
        private int _selected;
        private bool _visible = true;

        private bool Ready => _csound && _csound.IsInitialized && _csound.HasCompiled;

        private void Awake()
        {
            _csound = GetComponent<CsoundUnity>();
            _trace = new WaveformTrace(_csound.GetAudioChannelReader("main_out_0"));
            _objectLabels = Array.ConvertAll(_objects ?? Array.Empty<CsoundUnityPreset>(),
                preset => new GUIContent(preset ? preset.presetName : string.Empty));
            _macroValues = new (float Value, GUIContent Label)[Macros.Length];
            for (var i = 0; i < _macroValues.Length; i++)
            {
                _macroValues[i] = (float.NaN, new GUIContent());
            }
            if (_objects != null)
            {
                _selected = Mathf.Max(0, Array.IndexOf(_objects, _csound.CurrentPreset));
            }
        }

        private void Update()
        {
            if (_visible && Ready) _trace.Update();
        }

        private void OnDisable()
        {
            _trace?.Clear();
        }

        private void OnDestroy()
        {
            _trace?.Dispose();
        }

        public void Strike(float force, float position)
        {
            if (!Ready) return;

            // Snapshot the controls into the event so changing presets leaves queued hits intact.
            var objectId = _selected + 2;
            _csound.SendScoreEvent(FormattableString.Invariant(
                $"i 8 0 0.02 {objectId} {Control("material")} {Control("baseFreq")} {Control("brightness")} {Mathf.Clamp01(force)} {Mathf.Clamp01(position)} {Control("hardness")} {Control("outputGain")} {Control("objectSize")} {Control("thickness")} {Control("ringTime")} {Control("strikeAngle")}"));
        }

        // Unity and Cabbage use different bases for the same combobox.
        public void SetMaterial(int materialIndex)
        {
            if (!Ready) return;
            var channel = _csound.GetChannelController("material");
            if (channel == null || channel.options == null || channel.options.Length == 0) return;
            _csound.SetChannel(channel.channel,
                channel.ToCsoundValue(Mathf.Clamp(materialIndex, 0, channel.options.Length - 1)));
        }

        private float Control(string channel)
        {
            return (float)(_csound.GetChannelController(channel)?.CsoundValue ?? 0);
        }

        private void Select(int index)
        {
            _selected = index;
            _csound.SetPreset(_objects[index]);
        }

        private void Hit()
        {
            Strike(Control("force"), Control("strikePos"));
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.H)
            {
                _visible = !_visible;
                input.Use();
            }
            if (!_visible) return;

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                    { fontSize = 36, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
                _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Muted } };
                _macroValueStyle = new GUIStyle(_hintStyle) { alignment = TextAnchor.MiddleRight, normal = { textColor = Text } };
                _hitStyle = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            }

            var rows = (_objectLabels.Length + PresetColumns - 1) / PresetColumns;
            var hitTop = PresetsTop + rows * RowHeight + 10f;
            const float hitHeight = 42f;
            var height = hitTop + hitHeight + Margin;
            if (!PanelLayout.TryBegin(680f, height, 12f, out var layout)) return;

            var ready = Ready;
            if (ready && input.type == EventType.KeyUp && input.keyCode == KeyCode.Space)
            {
                Hit();
                input.Use();
            }

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;
            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, height), Border);
            Fill(new Rect(1f, 1f, width - 2f, height - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), Accent);
            GUI.Label(new Rect(Margin, 17f, contentWidth, 51f), Title, _titleStyle);
            GUI.Label(new Rect(Margin, 73f, contentWidth, 25f), ready ? Instructions : Initialising, _hintStyle);

            var traceBounds = new Rect(Margin, 107f, contentWidth, WaveformTrace.Height);
            Fill(traceBounds, Track);
            if (ready && _trace.HasTrace) _trace.Draw(traceBounds, Accent);
            else Fill(new Rect(traceBounds.x, traceBounds.center.y, traceBounds.width, 1f), Border);

            DrawMacros(contentWidth, ready);
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            DrawPresets(contentWidth);
            const float hitWidth = 212f;
            var hitRect = new Rect((width - hitWidth) * 0.5f, hitTop, hitWidth, hitHeight);
            if (GUI.Button(hitRect, HitLabel, _hitStyle))
            {
                Hit();
            }
            GUI.enabled = wasEnabled;
            layout.End();
        }

        private void DrawMacros(float width, bool ready)
        {
            if (!ready) return;

            const float gap = 12f;
            var column = (width + gap) / MacroColumns;
            for (var i = 0; i < Macros.Length; i++)
            {
                var (label, channelName, format, displayScale) = Macros[i];
                var channel = _csound.GetChannelController(channelName);
                if (channel == null) continue;

                var x = Margin + i % MacroColumns * column;
                var y = MacrosTop + i / MacroColumns * MacroRowHeight;
                var sliderWidth = column - gap;
                var value = (float)channel.CsoundValue;
                if (_macroValues[i].Value != value)
                {
                    _macroValues[i].Value = value;
                    _macroValues[i].Label.text = (value * displayScale).ToString(format);
                }
                GUI.Label(new Rect(x, y, sliderWidth, 20f), label, _hintStyle);
                GUI.Label(new Rect(x, y, sliderWidth, 20f), _macroValues[i].Label, _macroValueStyle);
                var next = GUI.HorizontalSlider(new Rect(x, y + 23f, sliderWidth, 18f), value, channel.min, channel.max);
                if (next != value)
                {
                    next = Mathf.Round(next * 100f) * 0.01f;
                    _csound.SetChannel(channelName, Mathf.Clamp(next, channel.min, channel.max));
                }
            }
        }

        private void DrawPresets(float width)
        {
            if (!_presetButton) return;

            const float gap = 8f;
            var column = (width + gap) / PresetColumns;
            for (var i = 0; i < _objectLabels.Length; i++)
            {
                if (!_objects[i]) continue;
                var x = Margin + i % PresetColumns * column;
                var y = PresetsTop + i / PresetColumns * RowHeight;
                var cardWidth = column - gap;
                var selected = i == _selected;
                if (_presetButton.Draw(new Rect(x, y, cardWidth, 28f), _objectLabels[i], selected))
                {
                    Select(i);
                }
            }
        }
    }
}
