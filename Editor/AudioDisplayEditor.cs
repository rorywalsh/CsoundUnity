/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

using System.Collections.Generic;
using Csound.Unity.Utilities.MonoBehaviours;
using UnityEditor;
using UnityEngine;

namespace Csound.Unity
{
    [CustomEditor(typeof(AudioDisplay)), CanEditMultipleObjects]
    internal sealed class AudioDisplayEditor : Editor
    {
        private static readonly GUIContent[] Sources =
        {
            new GUIContent("Unity Audio Listener"), new GUIContent("Unity Audio Source"),
            new GUIContent("Csound Output"), new GUIContent("Csound Audio Channel"),
            new GUIContent("Raw Samples (SetSamples)")
        };
        private static readonly GUIContent[] RawViews = { new GUIContent("Waveform"), new GUIContent("Spectrum") };
        private static readonly int[] FftSizes = { 0, 64, 128, 256, 512, 1024, 2048, 4096, 8192 };
        private static readonly GUIContent[] FftLabels = System.Array.ConvertAll(FftSizes, n => new GUIContent(n == 0 ? "Auto" : n.ToString()));
        private static readonly GUIContent[] ScopeLabels =
            System.Array.ConvertAll(AudioMonitorGUI.ScopeFrameSizes, n => new GUIContent(n.ToString()));
        private static readonly GUIContent RawViewLabel =
            new GUIContent("View", "Waveform plots the samples themselves, Spectrum their magnitudes.");
        private static readonly GUIContent GainLabel = new GUIContent("Display gain", "Visual gain only. Peaks outside the display are drawn at the edges. The scale stays fixed.");
        private GUIContent[] _outputs;
        private SerializedObject _sourceSettings;

        private void OnDisable() => _sourceSettings?.Dispose();

        private int OutputCount(SerializedProperty property)
        {
            if (property.hasMultipleDifferentValues) return 0;
            var source = property.objectReferenceValue as CsoundUnity;
            if (!source) return 0;
            if (source.IsInitialized) return (int)source.GetNchnls();
            if (_sourceSettings == null || _sourceSettings.targetObject != source)
            {
                _sourceSettings?.Dispose();
                _sourceSettings = new SerializedObject(source);
            }
            _sourceSettings.UpdateIfRequiredOrScript();
            return _sourceSettings.FindProperty("_nchnls")?.intValue ?? 0;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var mode = serializedObject.FindProperty("_mode");
            const int raw = (int)AudioDisplayMode.RawSamples;
            // Keep the two serialized raw modes behind one source and an independent view.
            var sourceRect = EditorGUILayout.GetControlRect();
            var sourceLabel = EditorGUI.BeginProperty(sourceRect, new GUIContent("Source", mode.tooltip), mode);
            EditorGUI.BeginChangeCheck();
            int choice = EditorGUI.Popup(sourceRect, sourceLabel, Mathf.Min(mode.intValue, raw), Sources);
            if (EditorGUI.EndChangeCheck()) mode.intValue = choice;
            EditorGUI.EndProperty();
            if (mode.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Choose a shared source to edit source-specific settings.", MessageType.Info);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_displaySize"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_offset"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_lineWidth"));
                serializedObject.ApplyModifiedProperties();
                return;
            }
            if (choice == raw)
            {
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUILayout.Popup(RawViewLabel, mode.intValue - raw, RawViews);
                if (EditorGUI.EndChangeCheck()) mode.intValue = raw + selected;
            }

            var source = (AudioDisplayMode)mode.intValue;
            bool spectrum = source == AudioDisplayMode.AudioListener || source == AudioDisplayMode.AudioSource ||
                            source == AudioDisplayMode.RawSamplesSpectrum;
            bool mixedView = false;
            bool xy = false;
            if (source == AudioDisplayMode.CsoundUnityOutput)
            {
                DrawOutput();
                var view = serializedObject.FindProperty("_outputView");
                mixedView = view.hasMultipleDifferentValues;
                xy = !mixedView && view.intValue == (int)AudioDisplay.OutputView.Lissajous;
                spectrum = !mixedView && view.intValue == (int)AudioDisplay.OutputView.Spectrum;
            }
            else if (source == AudioDisplayMode.CsoundUnityAudioChannel)
            {
                DrawCsound();
                var view = serializedObject.FindProperty("_channelSpectrum");
                var rect = EditorGUILayout.GetControlRect();
                var label = EditorGUI.BeginProperty(rect, new GUIContent("View", view.tooltip), view);
                EditorGUI.BeginChangeCheck();
                int selected = EditorGUI.Popup(rect, label, view.boolValue ? 1 : 0, RawViews);
                if (EditorGUI.EndChangeCheck()) view.boolValue = selected == 1;
                EditorGUI.EndProperty();
                mixedView = view.hasMultipleDifferentValues;
                spectrum = !mixedView && view.boolValue;
                var channel = serializedObject.FindProperty("_csoundAudioChannel");
                EditorGUILayout.PropertyField(channel, new GUIContent("Channel", channel.tooltip));
                if (string.IsNullOrWhiteSpace(channel.stringValue))
                    EditorGUILayout.HelpBox("Enter a published channel name or main_out_0 for the first output.", MessageType.Warning);
                else
                    EditorGUILayout.HelpBox("Mono signal. Update Output Buffer is optional.", MessageType.Info);
            }
            else if (source == AudioDisplayMode.AudioSource)
            {
                EditorGUILayout.LabelField("View", "Spectrum");
                var audio = serializedObject.FindProperty("_source");
                EditorGUILayout.PropertyField(audio, new GUIContent("Audio Source", audio.tooltip));
                if (!serializedObject.isEditingMultipleObjects && !audio.objectReferenceValue && (Application.isPlaying || !((AudioDisplay)target).GetComponent<AudioSource>()))
                    EditorGUILayout.HelpBox("Assign an AudioSource to analyse.", MessageType.Warning);
                EditorGUILayout.HelpBox("Reads the clip before audio filters. For generated audio choose Csound Output.", MessageType.Info);
            }
            else if (source == AudioDisplayMode.AudioListener)
                EditorGUILayout.LabelField("View", "Spectrum (channel 0)");

            bool csoundSpectrum = spectrum && (source == AudioDisplayMode.CsoundUnityOutput || source == AudioDisplayMode.CsoundUnityAudioChannel);
            if (csoundSpectrum)
            {
                var size = serializedObject.FindProperty("_fftSizeLimit");
                EditorGUILayout.IntPopup(size, FftLabels, FftSizes, new GUIContent("FFT Size Limit", size.tooltip));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_maxFrequency"), new GUIContent("Max Frequency (Hz)", "0 = full range up to Nyquist."));
            }

            var fit = serializedObject.FindProperty("_fitWaveform");
            if (!spectrum && !xy && !mixedView)
                EditorGUILayout.PropertyField(fit, new GUIContent("Fit View", fit.tooltip));
            bool fitted = !spectrum && !xy && fit.boolValue;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_displaySize"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_offset"));
            if (!mixedView && (xy || spectrum || !fit.hasMultipleDifferentValues))
            {
                if (!serializedObject.isEditingMultipleObjects)
                {
                    var line = ((AudioDisplay)target).GetComponent<LineRenderer>();
                    string space = line && line.useWorldSpace ? "World" : "Local";
                    string anchor = xy ? "centre" : spectrum || fitted ? "bottom left" : "left centre";
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label($"{space} space · {anchor}", EditorStyles.miniLabel);
                        if (GUILayout.Button("Frame Display", EditorStyles.miniButton, GUILayout.Width(100)))
                        {
                            var scene = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
                            scene.Focus();
                            scene.Frame(GetDisplayBounds(), false);
                        }
                    }
                }
                EditorGUILayout.PropertyField(serializedObject.FindProperty(xy || fitted ? "_waveformGain" : "_amplification"), GainLabel);
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_lineWidth"));
            if (spectrum)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_spectrumWeighting"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_responseExponent"));
                if (csoundSpectrum || source == AudioDisplayMode.RawSamplesSpectrum)
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("_fftUpdateRate"));
            }
            serializedObject.ApplyModifiedProperties();
        }

        private readonly Vector3[] _corners = new Vector3[4];

        // Frame the configured area even before the LineRenderer has received any samples.
        internal Bounds GetDisplayBounds()
        {
            var display = (AudioDisplay)target;
            var line = display.GetComponent<LineRenderer>();
            var matrix = line && line.useWorldSpace ? Matrix4x4.identity : display.transform.localToWorldMatrix;
            var rect = display.DisplayRect;
            var x = matrix.MultiplyVector(Vector3.right * rect.width);
            var y = matrix.MultiplyVector(Vector3.up * rect.height);
            _corners[0] = matrix.MultiplyPoint3x4(new Vector3(rect.x, rect.y, display.DisplayDepth));
            _corners[1] = _corners[0] + x;
            _corners[2] = _corners[1] + y;
            _corners[3] = _corners[0] + y;
            var bounds = new Bounds(_corners[0], Vector3.zero);
            for (int i = 1; i < 4; i++) bounds.Encapsulate(_corners[i]);
            return bounds;
        }

        private void OnSceneGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            GetDisplayBounds();
            using (new Handles.DrawingScope(new Color(0.2f, 0.9f, 1f, 0.65f)))
            {
                Handles.DrawSolidRectangleWithOutline(_corners, Color.clear, Handles.color);
                Handles.DrawDottedLine((_corners[0] + _corners[1]) * 0.5f, (_corners[2] + _corners[3]) * 0.5f, 4f);
                Handles.DrawDottedLine((_corners[0] + _corners[3]) * 0.5f, (_corners[1] + _corners[2]) * 0.5f, 4f);
            }
        }

        private readonly List<CsoundUnity> _captureSources = new List<CsoundUnity>();

        private SerializedProperty DrawCsound()
        {
            var property = serializedObject.FindProperty("_csoundUnity");
            EditorGUILayout.PropertyField(property, new GUIContent("CsoundUnity", property.tooltip));
            _captureSources.Clear();
            bool missing = false;
            if (property.hasMultipleDifferentValues)
            {
                foreach (var display in targets)
                {
                    using var settings = new SerializedObject(display);
                    var source = settings.FindProperty("_csoundUnity").objectReferenceValue as CsoundUnity;
                    if (!source) missing = true;
                    else if (!source.updateOutputBuffer && !_captureSources.Contains(source)) _captureSources.Add(source);
                }
            }
            else
            {
                var source = property.objectReferenceValue as CsoundUnity;
                if (!source) missing = true;
                else if (!source.updateOutputBuffer) _captureSources.Add(source);
            }
            if (missing) EditorGUILayout.HelpBox("Assign a CsoundUnity component to each display.", MessageType.Warning);
            return property;
        }

        private void DrawOutput()
        {
            var csound = DrawCsound();
            if (_captureSources.Count > 0)
            {
                EditorGUILayout.HelpBox("Output capture is off on one or more assigned components.", MessageType.Warning);
                if (GUILayout.Button("Enable Update Output Buffer"))
                {
                    using var settings = new SerializedObject(_captureSources.ToArray());
                    settings.FindProperty("updateOutputBuffer").boolValue = true;
                    settings.ApplyModifiedProperties();
                }
            }
            var view = serializedObject.FindProperty("_outputView");
            EditorGUILayout.PropertyField(view, new GUIContent("View", view.tooltip));
            if (view.hasMultipleDifferentValues) return;
            var selected = (AudioDisplay.OutputView)view.intValue;
            if (selected == AudioDisplay.OutputView.RawInterleaved)
            {
                EditorGUILayout.HelpBox("On multichannel output, adjacent points come from different channels. " +
                    "Choose Waveform for one signal or Lissajous to compare two.", MessageType.Warning);
                return;
            }

            var channels = OutputCount(csound);
            if (channels == 1 && selected == AudioDisplay.OutputView.Lissajous)
                EditorGUILayout.HelpBox("Mono output. Choosing channel 0 for both axes draws a diagonal.", MessageType.Info);
            DrawChannel("_channelIndex", selected == AudioDisplay.OutputView.Lissajous ? "X Channel" : selected == AudioDisplay.OutputView.Spectrum ? "Channel" : "Trace", channels);
            if (selected == AudioDisplay.OutputView.Lissajous) DrawChannel("_yChannel", "Y Channel", channels);
            if (selected == AudioDisplay.OutputView.Oscilloscope)
            {
                DrawChannel("_triggerChannel", "Trigger", channels);
                var span = serializedObject.FindProperty("_scopeFrames");
                EditorGUILayout.IntPopup(span, ScopeLabels, AudioMonitorGUI.ScopeFrameSizes, new GUIContent("Frames", span.tooltip));
            }
        }

        private void DrawChannel(string field, string label, int channels)
        {
            var index = serializedObject.FindProperty(field);
            if (channels <= 0)
            {
                EditorGUILayout.PropertyField(index, new GUIContent(label, "Zero-based output index. Channel count unavailable."));
                return;
            }
            if (_outputs == null || _outputs.Length != channels)
            {
                _outputs = new GUIContent[channels];
                for (int i = 0; i < channels; i++)
                    _outputs[i] = new GUIContent(AudioMonitorGUI.OutputLabel(i, channels));
            }
            bool valid = (uint)index.intValue < (uint)channels;
            var rect = EditorGUILayout.GetControlRect();
            var content = EditorGUI.BeginProperty(rect, new GUIContent(label, index.tooltip), index);
            EditorGUI.BeginChangeCheck();
            int choice = EditorGUI.Popup(rect, content, valid ? index.intValue : -1, _outputs);
            if (EditorGUI.EndChangeCheck()) index.intValue = choice;
            EditorGUI.EndProperty();
            if (!valid)
                EditorGUILayout.HelpBox($"{label} index {index.intValue} is unavailable. Select an output above.", MessageType.Warning);
        }
    }
}
