// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.SignalScanner
{
    /// <summary>Maps receiver tuning and antenna orientation to radio reception channels in Csound.</summary>
    [RequireComponent(typeof(CsoundUnity), typeof(AudioSource))]
    public class SignalScanner : MonoBehaviour
    {
        #region Fields
        private const float MinFrequency = 88f;
        private const float MaxFrequency = 108f;
        private const float LockThreshold = 0.8f;
        private static readonly Color Panel = new Color32(16, 29, 34, 255);
        private static readonly Color Grid = new Color32(58, 84, 89, 255);
        private static readonly Color Signal = new Color32(100, 235, 186, 255);

        [SerializeField, Range(MinFrequency, MaxFrequency), Tooltip("Carrier frequency that produces the strongest reception, in MHz.")]
        private float _stationFrequency = 97.4f;
        [SerializeField, Range(0f, 360f), Tooltip("Antenna bearing that produces the strongest reception, in degrees clockwise from north.")]
        private float _stationBearing = 55f;
        [SerializeField, Tooltip("Csound channel presets offered as radio profiles in the Game view.")]
        private CsoundUnityPreset[] _radioPresets = System.Array.Empty<CsoundUnityPreset>();

        private CsoundUnity _csound;
        private AudioSource _transmission;
        private float _frequency = 94f;
        private float _bearing;
        private bool _canPlay;
        private GUIStyle _title;
        private GUIStyle _label;
        #endregion

        #region Unity Messages
        private void Awake()
        {
            _csound = GetComponent<CsoundUnity>();
            _transmission = GetComponent<AudioSource>();
#if UNITY_WEBGL && !UNITY_EDITOR
            _canPlay = false;
#else
            _canPlay = _transmission.clip != null && _csound.processClipAudio;
#endif
        }

        private void Update()
        {
            if (!_canPlay || !_csound.IsInitialized) return;

            _csound.SetChannel("tuning", Tuning);
            _csound.SetChannel("alignment", Alignment);
            if (!_transmission.isPlaying) _transmission.Play();
        }

        private void OnDisable()
        {
            if (_transmission) _transmission.Stop();
        }

        private void OnGUI()
        {
            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 31, fontStyle = FontStyle.Bold };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 17 };
            }

            var previousMatrix = GUI.matrix;
            const float height = 485f;
            var scale = Mathf.Min(Screen.width / 760f, Screen.height / 525f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 720 * scale) / 2f,
                (Screen.height - height * scale) / 2f), Quaternion.identity, Vector3.one * scale);

            Fill(new Rect(0, 0, 720, height), Panel);
            GUI.Label(new Rect(28, 22, 660, 44), "Signal Scanner", _title);
            if (_canPlay)
            {
                DrawReceiver();
                if (_radioPresets.Length > 0) DrawPresets();
            }
            else
                GUI.Label(new Rect(28, 80, 650, 32),
                    "The receiver needs an AudioClip and Process Audio Clip on a native build.", _label);

            GUI.matrix = previousMatrix;
        }
        #endregion

        #region Private Helpers
        private float Tuning => Mathf.Exp(-Mathf.Pow((_frequency - _stationFrequency) / 1.15f, 2f));

        private float Alignment => Mathf.Pow(0.5f + 0.5f *
            Mathf.Cos((_bearing - _stationBearing) * Mathf.Deg2Rad), 3f);

        private void DrawReceiver()
        {
            GUI.Label(new Rect(28, 73, 664, 32), "Find the transmission. Tune the receiver, then turn the antenna.", _label);

            var centre = new Vector2(157, 265);
            DrawCompass(centre);

            GUI.Label(new Rect(320, 133, 345, 30), $"Frequency    {_frequency:F1} MHz", _label);
            _frequency = GUI.HorizontalSlider(new Rect(326, 174, 350, 24), _frequency, MinFrequency, MaxFrequency);
            GUI.Label(new Rect(320, 215, 345, 30), $"Antenna    {_bearing:000}°", _label);
            _bearing = GUI.HorizontalSlider(new Rect(326, 256, 350, 24), _bearing, 0f, 360f);

            var reception = Tuning * Alignment;
            var locked = reception >= LockThreshold;
            GUI.Label(new Rect(320, 303, 345, 30), locked ? "Signal locked" : "Signal strength", _label);
            Fill(new Rect(326, 344, 350, 12), Grid);
            Fill(new Rect(326, 344, 350 * reception, 12), Signal);
        }

        private void DrawCompass(Vector2 centre)
        {
            for (var angle = 0; angle < 360; angle += 15)
            {
                var radius = angle % 90 == 0 ? 99f : 105f;
                DrawLine(centre + Direction(angle) * radius, centre + Direction(angle) * 112f, 2f, Grid);
            }

            var north = centre + Direction(0f) * 134f;
            GUI.Label(new Rect(north.x - 8, north.y - 12, 24, 28), "N", _label);
            DrawLine(centre, centre + Direction(_bearing) * 93f, 5f, Signal);
            Fill(new Rect(centre.x - 4, centre.y - 4, 8, 8), Signal);
        }

        private void DrawPresets()
        {
            var previousEnabled = GUI.enabled;
            var previousColor = GUI.backgroundColor;
            GUI.enabled = previousEnabled && _csound.IsInitialized;
            var selected = _csound.CurrentPreset;
            var width = (684f - 10f * (_radioPresets.Length - 1)) / _radioPresets.Length;
            for (var index = 0; index < _radioPresets.Length; index++)
            {
                var preset = _radioPresets[index];
                if (!preset) continue;

                GUI.backgroundColor = preset == selected || (selected == null && index == 0) ? Signal : previousColor;
                var bounds = new Rect(18f + index * (width + 10f), 411f, width, 35f);
                if (GUI.Button(bounds, preset.presetName))
                    _csound.SetPreset(preset);
            }
            GUI.backgroundColor = previousColor;
            GUI.enabled = previousEnabled;
        }

        private static Vector2 Direction(float degrees)
        {
            var angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        private static void DrawLine(Vector2 from, Vector2 to, float width, Color color)
        {
            var delta = to - from;
            var previousMatrix = GUI.matrix;
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = previousMatrix * Matrix4x4.TRS(new Vector3(from.x, from.y, 0f), rotation, Vector3.one);
            Fill(new Rect(0f, -width / 2f, delta.magnitude, width), color);
            GUI.matrix = previousMatrix;
        }

        private static void Fill(Rect area, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;

            var previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }
        #endregion
    }
}
