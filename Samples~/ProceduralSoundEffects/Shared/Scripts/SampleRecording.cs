// SPDX-License-Identifier: MIT

using System;
using System.IO;
using Csound.Unity.Utilities.MonoBehaviours;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Recording bar for the sample panels. The assigned AudioOutputRecorder writes the WAV file.</summary>
    [Serializable]
    public sealed class SampleRecording
    {
        /// <summary>Space to reserve above the panel for the recording controls.</summary>
        public const float BarHeight = 42f;

        [Tooltip("Recorder that writes the WAV. Left empty, the bar is not drawn.")]
        [SerializeField] private AudioOutputRecorder _recorder;
#if !UNITY_WEBGL || UNITY_EDITOR
        private double _started;
        private int _lastSecond = -1;
        private string _status;
        private string _previousPath;
        private bool _awaitingFile;
#endif

        /// <summary>Draws the bar above the panel origin. The sample and optional preset name form the file name.</summary>
        public void Draw(float width, string sample, string preset)
        {
            if (!_recorder) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            GUI.Label(new Rect(8f, -BarHeight + 4f, width - 16f, 32f),
                "WebGL · Browser audio bypasses the Unity recorder.");
#else
            var active = _recorder.IsRecording;
            if (active)
            {
                var elapsed = Mathf.Clamp((int)(AudioSettings.dspTime - _started), 0, _recorder.recordSeconds);
                if (elapsed != _lastSecond)
                {
                    _lastSecond = elapsed;
                    _status = $"REC {elapsed / 60:00}:{elapsed % 60:00} / {_recorder.recordSeconds / 60:00}:{_recorder.recordSeconds % 60:00}";
                }
            }
            else if (_awaitingFile)
            {
                _awaitingFile = false;
                _status = _previousPath != _recorder.LastFilePath
                    ? _recorder.LastFilePath
                    : "Take was not saved. See Console.";
            }

            var y = -BarHeight + 4f;
            if (GUI.Button(new Rect(8f, y, 122f, 32f), active ? "Stop & Save" : "Record"))
            {
                if (active) _recorder.StopRecording();
                else
                {
                    var name = string.IsNullOrEmpty(preset) ? sample : sample + "_" + preset;
                    foreach (var character in Path.GetInvalidFileNameChars())
                        name = name.Replace(character, '_');
                    // Preset names may contain separators that are legal on the current platform.
                    foreach (var character in "<>:\"/\\|?*")
                        name = name.Replace(character, '_');
                    _recorder.fileName = $"{name}_{DateTime.Now:yyyyMMdd_HHmmss_fffffff}";
                    _previousPath = _recorder.LastFilePath;
                    _awaitingFile = true;
                    _lastSecond = -1;
                    _started = AudioSettings.dspTime;
                    _recorder.StartRecording();
                }
            }
            var saved = !active && !_awaitingFile && !string.IsNullOrEmpty(_status) && _status == _recorder.LastFilePath;
            if (saved && GUI.Button(new Rect(width - 86f, y, 78f, 32f), "Copy path"))
                GUIUtility.systemCopyBuffer = _recorder.LastFilePath;
            if (!string.IsNullOrEmpty(_status))
                GUI.Label(new Rect(138f, y, width - (saved ? 232f : 146f), 37f), _status);
#endif
        }
    }
}
