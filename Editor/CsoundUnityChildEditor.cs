/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

This interface would not have been possible without Richard Henninger's .NET interface to the Csound API.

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
using UnityEditor;
using UnityEngine;

namespace Csound.Unity
{
    [CustomEditor(typeof(CsoundUnityChild))]
    [System.Serializable]
    public class CsoundUnityChildEditor : Editor
    {
        #region Fields

        SerializedProperty m_selectedAudioChannelIndexByChan;
        SerializedProperty m_csoundUnityGO;
        SerializedProperty m_channels;
        SerializedProperty m_availableAudioChannels;
        SerializedProperty m_bufferSize;
        SerializedProperty m_updateOutputBuffer;

        private static readonly EditorToggle ShowUnityAudioMeters = new EditorToggle("CsoundUnity.ShowUnityAudioMeters");
        private static readonly string[] s_channelLabels = { "CHANNEL 0", "CHANNEL 1" };
        private static GUIStyle s_errorLabelStyle;

        private readonly AudioMonitorGUI _audioMonitor = new AudioMonitorGUI();
        private double _nextLiveRepaint;
        private string[] _cachedChannelOptions = System.Array.Empty<string>();
        private int _cachedBufferSize = -1;
        private string _cachedBufferSizeLabel = "Buffer Size: 0";

        #endregion

        #region Unity messages

        private void OnEnable()
        {
            m_selectedAudioChannelIndexByChan = serializedObject.FindProperty("selectedAudioChannelIndexByChannel");
            m_csoundUnityGO = serializedObject.FindProperty("csoundUnityGameObject");
            m_channels = serializedObject.FindProperty("AudioChannelsSetting");
            m_availableAudioChannels = serializedObject.FindProperty("availableAudioChannels");
            m_bufferSize = serializedObject.FindProperty("bufferSize");
            m_updateOutputBuffer = serializedObject.FindProperty("updateOutputBuffer");
        }

        private void OnDisable()
        {
            _audioMonitor.Dispose();
        }

        #endregion

        #region Inspector GUI

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // Unity's built-in AudioFilterGUI requests another repaint while drawing its meters,
            // which can cause audio dropouts in Play Mode. Keep DrawDefaultInspector in Edit Mode
            // or when ShowUnityAudioMeters is enabled, and draw plain serialized properties otherwise.
            if (!Application.isPlaying || ShowUnityAudioMeters.Value)
            {
                try { DrawDefaultInspector(); }
                catch (System.NullReferenceException) { /* AudioFilterGUI can run without a current GUIView during layout. */ }
            }
            else
            {
                DrawPropertiesWithoutMeters();
            }

            if (m_csoundUnityGO.objectReferenceValue != null)
            {
                var csdORV = (GameObject)m_csoundUnityGO.objectReferenceValue;
                var csd = csdORV.GetComponent<CsoundUnity>();
                if (csd == null)
                {
                    EditorGUILayout.HelpBox($"'{csdORV.name}' does not have a CsoundUnity component.", MessageType.Warning);
                    serializedObject.ApplyModifiedProperties();
                    return;
                }

                // reset if the Csound available channels differ from the ones saved here
                if (!CheckListEquality(m_availableAudioChannels, csd.availableAudioChannels))
                {
                    Debug.Log("Csound Unity Child channel updated!");
                    m_selectedAudioChannelIndexByChan.ClearArray();
                    m_availableAudioChannels.ClearArray();
                    var count = csd.availableAudioChannels != null ? csd.availableAudioChannels.Count : 0;
                    m_availableAudioChannels.arraySize = count;
                    m_selectedAudioChannelIndexByChan.arraySize = count;
                    for (var i = 0; i < count; i++)
                    {
                        m_availableAudioChannels.GetArrayElementAtIndex(i).stringValue = csd.availableAudioChannels[i];
                        m_selectedAudioChannelIndexByChan.GetArrayElementAtIndex(i).intValue = 0;
                    }
                    Debug.Log($"{count} channels found in {csd.csoundFileName}!");
                }

                if (m_selectedAudioChannelIndexByChan.arraySize > 0 && m_availableAudioChannels.arraySize > 0)
                {
                    if (Application.isPlaying)
                    {
                        var bufSize = m_bufferSize.intValue;
                        if (bufSize != _cachedBufferSize)
                        {
                            _cachedBufferSize = bufSize;
                            _cachedBufferSizeLabel = "Buffer Size: " + bufSize;
                        }
                        EditorGUILayout.LabelField(_cachedBufferSizeLabel);
                    }

                    RefreshChannelOptions();

                    var channelCount = m_channels.intValue;
                    if (m_selectedAudioChannelIndexByChan.arraySize < channelCount)
                    {
                        var oldSize = m_selectedAudioChannelIndexByChan.arraySize;
                        m_selectedAudioChannelIndexByChan.arraySize = channelCount;
                        for (var i = oldSize; i < channelCount; i++)
                        {
                            m_selectedAudioChannelIndexByChan.GetArrayElementAtIndex(i).intValue = 0;
                        }
                    }

                    for (var c = 0; c < channelCount; c++)
                    {
                        var label = c < s_channelLabels.Length ? s_channelLabels[c] : $"CHANNEL {c}";
                        EditorGUILayout.LabelField(label);
                        m_selectedAudioChannelIndexByChan.GetArrayElementAtIndex(c).intValue =
                            EditorGUILayout.Popup(m_selectedAudioChannelIndexByChan.GetArrayElementAtIndex(c).intValue, _cachedChannelOptions);
                    }
                }
                else
                {
                    if (s_errorLabelStyle == null)
                    {
                        s_errorLabelStyle = new GUIStyle
                        {
                            fontStyle = FontStyle.Bold,
                            wordWrap = true,
                        };
                        s_errorLabelStyle.normal.textColor = Color.red;
                    }
                    EditorGUILayout.LabelField($"No audioChannels available, use the chnset opcode in {csd.csoundFileName}", s_errorLabelStyle);
                }
            }

            EditorGUILayout.Space();
            m_updateOutputBuffer.boolValue = EditorGUILayout.Toggle(new GUIContent("Update Output Buffer",
                "Publish every finished DSP block to OutputBuffer, where the main thread can " +
                "read it. The Audio Monitor needs this. It costs one copy per block, so leave " +
                "it off unless something is reading."),
                m_updateOutputBuffer.boolValue);

            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying && m_updateOutputBuffer.boolValue)
            {
                DrawAudioMonitor();
            }
        }

        public override bool RequiresConstantRepaint()
        {
            if (target == null || !Application.isPlaying || !_audioMonitor.RequiresConstantRepaint)
            {
                return false;
            }
            if (!(target is CsoundUnityChild child) || !child.updateOutputBuffer)
            {
                return false;
            }
            var now = EditorApplication.timeSinceStartup;
            if (now < _nextLiveRepaint)
            {
                return false;
            }
            _nextLiveRepaint = now + (1.0 / 30.0);
            return true;
        }

        #endregion

        #region Private helpers

        private void DrawPropertiesWithoutMeters()
        {
            var prop = serializedObject.GetIterator();
            var enterChildren = true;
            while (prop.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (prop.name == "m_Script")
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.PropertyField(prop, true);
                    }
                    continue;
                }
                EditorGUILayout.PropertyField(prop, true);
            }
        }

        private void RefreshChannelOptions()
        {
            var count = m_availableAudioChannels.arraySize;
            if (_cachedChannelOptions.Length != count)
            {
                _cachedChannelOptions = new string[count];
            }
            for (var o = 0; o < count; o++)
            {
                var name = m_availableAudioChannels.GetArrayElementAtIndex(o).stringValue;
                if (!string.Equals(_cachedChannelOptions[o], name, System.StringComparison.Ordinal))
                {
                    _cachedChannelOptions[o] = name;
                }
            }
        }

        /// <summary>
        /// Draws the monitor from <see cref="CsoundUnityChild.OutputBuffer"/>, which hands back a
        /// complete block already interleaved.
        /// <para>
        /// Not built here from <c>namedAudioChannelData</c>: that means reading, on the main thread,
        /// arrays the audio thread rewrites in place — a view half new and half old — and it draws
        /// nothing at all on the IAudioGenerator path, which never fills that list.
        /// </para>
        /// </summary>
        private void DrawAudioMonitor()
        {
            var child = (CsoundUnityChild)target;

            var block = child.OutputBuffer;
            if (block == null || block.Length == 0) return;

            EditorGUILayout.Space();
            _audioMonitor.Draw(block, child.OutputChannels);
        }

        // Assumes lists are ordered — only checks element-by-element equality.
        private bool CheckListEquality(SerializedProperty first, List<string> second)
        {
            if (first == null && second == null) return true;
            if (first == null || second == null) return false;
            if (first.arraySize != second.Count) return false;
            for (var i = 0; i < first.arraySize; i++)
            {
                if (!first.GetArrayElementAtIndex(i).stringValue.Equals(second[i])) return false;
            }
            return true;
        }

        #endregion
    }
}
