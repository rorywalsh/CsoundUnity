// SPDX-License-Identifier: MIT

using System;
using UnityEngine;
using static Csound.Unity.Samples.ProceduralSoundEffects.ProceduralPanel;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Sends distance to ProximityDetector.csd to change the click rate. The preset sets the tone.</summary>
    [RequireComponent(typeof(CsoundUnity))]
    public sealed class ProximityDetector : MonoBehaviour
    {
        [Tooltip("Optional WAV recorder bar drawn above the panel.")]
        [SerializeField] private SampleRecording _recording = new SampleRecording();

        private const float Margin = 28f;
        private const float GridTop = 248f;
        private const float RowHeight = 34f;
        private const int Columns = 3;

        private static readonly GUIContent Title = new GUIContent("Proximity Detector");
        private static readonly GUIContent Instructions = new GUIContent("Drag towards Near to approach the target.");
        private static readonly GUIContent Far = new GUIContent("Far");
        private static readonly GUIContent Near = new GUIContent("Near");
        private static readonly GUIContent PresetsLabel = new GUIContent("Presets");
        private static readonly GUIContent Initialising = new GUIContent("Initialising Csound");

        [Tooltip("Draws the preset buttons. Left empty, plain buttons are used.")]
        [SerializeField] private PanelPresetButton _presetButton;

        private CsoundUnity _csound;
        private WaveformTrace _trace;
        private (CsoundUnityPreset Preset, GUIContent Label)[] _presets = Array.Empty<(CsoundUnityPreset, GUIContent)>();
        private string _presetsFileName;
        private float _distance = 1f;
        private float _sentDistance = float.NaN;
        private bool _renderInterface = true;
        private int _distanceControl;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _rightLabelStyle;

        private bool Ready => _csound.IsInitialized && _csound.HasCompiled;

        private void Awake()
        {
            _csound = GetComponent<CsoundUnity>();
            _trace = new WaveformTrace(_csound.GetAudioChannelReader("main_out_0"));
        }

        private void OnEnable()
        {
            _sentDistance = float.NaN;
            _csound.OnCsoundInitialized += OnCsoundInitialized;
            LoadPresets();
        }

        private void OnCsoundInitialized()
        {
            _sentDistance = float.NaN;
            LoadPresets();
        }

        private void LoadPresets()
        {
            var fileName = _csound.csoundFileName;
            if (string.IsNullOrEmpty(fileName) || _presetsFileName == fileName) return;
            _presetsFileName = fileName;
            var presets = Array.FindAll(Resources.LoadAll<CsoundUnityPreset>("Presets"),
                preset => preset.csoundFileName == fileName);
            Array.Sort(presets, (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.presetName, right.presetName));
            _presets = Array.ConvertAll(presets, preset => (preset, new GUIContent(preset.presetName)));
        }

        private void Update()
        {
            if (!Ready) return;

            if (_distance != _sentDistance)
            {
                _csound.SetChannel("distance", _distance);
                _sentDistance = _distance;
            }

            if (_renderInterface) _trace.Update();
        }

        private void OnDisable()
        {
            if (_csound)
            {
                _csound.OnCsoundInitialized -= OnCsoundInitialized;
                if (Ready) _csound.SetChannel("distance", 1f);
            }
            _trace.Clear();
        }

        private void OnDestroy()
        {
            _trace?.Dispose();
        }

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyUp && input.keyCode == KeyCode.H && !input.alt && !input.control && !input.command)
            {
                _renderInterface = !_renderInterface;
                if (!_renderInterface && _distanceControl == GUIUtility.hotControl)
                    GUIUtility.hotControl = 0;
                input.Use();
            }
            if (!_renderInterface) return;

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                    { fontSize = 36, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
                _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, normal = { textColor = Muted } };
                _rightLabelStyle = new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleRight };
            }

            var rows = (_presets.Length + Columns - 1) / Columns;
            var height = rows == 0 ? 216f : GridTop + rows * RowHeight + 12f;
            if (!PanelLayout.TryBegin(520f, height, 12f, out var layout, SampleRecording.BarHeight)) return;

            var width = layout.Width;
            var contentWidth = width - 2f * Margin;
            layout.FillScreen(Background);
            Fill(new Rect(0f, 0f, width, height), Border);
            Fill(new Rect(1f, 1f, width - 2f, height - 2f), Panel);
            Fill(new Rect(1f, 1f, width - 2f, 3f), Accent);
            _recording.Draw(layout.Width, Title.text, _csound.CurrentPresetName);
            DrawPresetHeader(new Rect(Margin, 17f, contentWidth, 51f), Title, _titleStyle, _csound.CurrentPresetName);
            var ready = Ready;
            GUI.Label(new Rect(Margin, 73f, contentWidth, 25f), ready ? Instructions : Initialising, _labelStyle);

            var traceBounds = new Rect(Margin, 107f, contentWidth, WaveformTrace.Height);
            Fill(traceBounds, Track);
            if (ready && _trace.HasTrace) _trace.Draw(traceBounds, Accent);
            else Fill(new Rect(traceBounds.x, traceBounds.center.y, traceBounds.width, 1f), Border);

            DrawDistance(contentWidth, ready, layout.Pointer);
            if (rows > 0) DrawPresets(contentWidth, ready);
            layout.End();
        }

        private void DrawDistance(float width, bool ready, Vector2 pointer)
        {
            var slider = new Rect(Margin, 155f, width, 29f);
            var input = Event.current;
            _distanceControl = GUIUtility.GetControlID(FocusType.Passive);
            var control = _distanceControl;
            switch (input.GetTypeForControl(control))
            {
                case EventType.MouseDown when ready && input.button == 0 && slider.Contains(pointer):
                    GUIUtility.hotControl = control;
                    goto case EventType.MouseDrag;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) break;
                    _distance = 1f - Mathf.InverseLerp(slider.x, slider.xMax, pointer.x);
                    input.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == control:
                    GUIUtility.hotControl = 0;
                    input.Use();
                    break;
            }

            var x = Mathf.Lerp(slider.x, slider.xMax, 1f - _distance);
            Fill(new Rect(slider.x, slider.center.y - 2f, slider.width, 4f), Border);
            Fill(new Rect(slider.x, slider.center.y - 2f, x - slider.x, 4f), Accent);
            Fill(new Rect(x - 5f, slider.center.y - 10f, 10f, 20f), ready ? Accent : Muted);
            var labels = new Rect(Margin, slider.yMax, width, 24f);
            GUI.Label(labels, Far, _labelStyle);
            GUI.Label(labels, Near, _rightLabelStyle);
        }

        private void DrawPresets(float width, bool ready)
        {
            GUI.Label(new Rect(Margin, 219f, width, 24f), PresetsLabel, _labelStyle);
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && ready;
            const float gap = 8f;
            var columnWidth = (width + gap) / Columns;
            for (var i = 0; i < _presets.Length; i++)
            {
                var (preset, label) = _presets[i];
                var bounds = new Rect(Margin + i % Columns * columnWidth, GridTop + i / Columns * RowHeight,
                    columnWidth - gap, RowHeight - 5f);
                var clicked = _presetButton
                    ? _presetButton.Draw(bounds, label, _csound.CurrentPresetName == preset.presetName)
                    : GUI.Button(bounds, label);
                if (clicked)
                    _csound.SetPreset(preset);
            }
            GUI.enabled = wasEnabled;
        }
    }
}
