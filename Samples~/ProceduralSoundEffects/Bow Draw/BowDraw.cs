// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.BowDraw
{
    /// <summary>Tracks bow draw gestures and sends tension, movement and release events to Csound.</summary>
    [RequireComponent(typeof(CsoundUnity))]
    public class BowDraw : MonoBehaviour
    {
        private const float PullTravel = 125f;
        private const float ArrowLength = 195f;
        private const float FlightEdge = 683f;
        private static readonly Color Panel = new Color32(28, 27, 35, 255);
        private static readonly Color Track = new Color32(65, 60, 75, 255);
        private static readonly Color Cord = new Color32(255, 195, 119, 255);
        private static readonly Color Stave = new Color32(180, 118, 79, 255);
        private static readonly Vector2 Nock = new Vector2(395f, 226f);
        private static readonly GUIContent TitleLabel = new GUIContent("Bow Draw & Release");
        private static readonly GUIContent InstructionsLabel = new GUIContent("Drag the arrow left to draw the bow. Let go to shoot.");

        private CsoundUnity _csound;
        private GUIStyle _title;
        private GUIStyle _label;
        private bool _dragging;
        private float _grabX;
        private float _pull;
        private float _lastPull;
        private float _sentTension = float.NaN;
        private float _sentMovement = float.NaN;
        private float _releasedPull;
        private float _releaseTime = float.NegativeInfinity;
        private int _displayedDrawPercent = -1;
        private readonly GUIContent _drawLabel = new GUIContent();

        private bool Ready => _csound && _csound.IsInitialized && _csound.HasCompiled;

        private void Awake() => _csound = GetComponent<CsoundUnity>();

        private void Update()
        {
            var motion = Mathf.Abs(_pull - _lastPull) / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            _lastPull = _pull;
            if (!Ready) return;

            if (_sentTension != _pull)
            {
                _csound.SetChannel("tension", _pull);
                _sentTension = _pull;
            }

            var movement = _dragging ? Mathf.Clamp01(motion * 0.4f) : 0f;
            if (_sentMovement != movement)
            {
                _csound.SetChannel("movement", movement);
                _sentMovement = movement;
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelPull();
        }

        private void OnDisable()
        {
            CancelPull();
            _sentTension = float.NaN;
            _sentMovement = float.NaN;
            if (!Ready) return;

            _csound.SetChannel("tension", 0f);
            _csound.SetChannel("movement", 0f);
        }

        private void OnGUI()
        {
            if (_title == null)
            {
                _title = new GUIStyle(GUI.skin.label) { fontSize = 31, fontStyle = FontStyle.Bold };
                _label = new GUIStyle(GUI.skin.label) { fontSize = 17 };
            }

            var scale = Mathf.Min(Screen.width / 760f, Screen.height / 450f);
            var origin = new Vector2((Screen.width - 720 * scale) / 2f, (Screen.height - 410 * scale) / 2f);
            var mouse = (Event.current.mousePosition - origin) / scale;
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, Vector3.one * scale);

            HandlePull(mouse);
            Fill(new Rect(0, 0, 720, 410), Panel);
            GUI.Label(new Rect(28, 22, 660, 45), TitleLabel, _title);
            GUI.Label(new Rect(28, 76, 660, 28), InstructionsLabel, _label);
            DrawBow();
            var drawPercent = Mathf.RoundToInt(_pull * 100f);
            if (_displayedDrawPercent != drawPercent)
            {
                _displayedDrawPercent = drawPercent;
                _drawLabel.text = $"Draw    {drawPercent}%";
            }
            GUI.Label(new Rect(84, 337, 500, 28), _drawLabel, _label);
            Fill(new Rect(88, 371, 544, 9), Track);
            Fill(new Rect(88, 371, 544 * _pull, 9), Cord);

            GUI.matrix = previousMatrix;
        }

        private void HandlePull(Vector2 mouse)
        {
            var control = GUIUtility.GetControlID(FocusType.Passive);
            var current = Event.current;
            if (!_dragging && GUIUtility.hotControl == control)
                GUIUtility.hotControl = 0;

            switch (current.GetTypeForControl(control))
            {
                case EventType.MouseDown:
                    if (current.button != 0 || !new Rect(Nock.x - 26f, Nock.y - 22f, ArrowLength + 42f, 44f).Contains(mouse)) return;
                    _dragging = true;
                    _grabX = mouse.x;
                    GUIUtility.hotControl = control;
                    current.Use();
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != control) return;
                    _pull = Mathf.Clamp01((_grabX - mouse.x) / PullTravel);
                    current.Use();
                    break;
                case EventType.MouseUp:
                    if (current.button != 0 || GUIUtility.hotControl != control) return;
                    if (_pull >= 0.025f)
                    {
                        _releasedPull = _pull;
                        _releaseTime = Time.unscaledTime;
                        var flightTime = (FlightEdge - Nock.x + PullTravel * _releasedPull) / ArrowSpeed(_releasedPull);
                        if (Ready)
                            _csound.SendScoreEvent(FormattableString.Invariant($"i 2 0 {flightTime} {_releasedPull}"));
                    }
                    CancelPull();
                    GUIUtility.hotControl = 0;
                    current.Use();
                    break;
                case EventType.Ignore:
                    if (GUIUtility.hotControl != control) return;
                    CancelPull();
                    GUIUtility.hotControl = 0;
                    break;
            }
        }

        private void CancelPull()
        {
            _dragging = false;
            _pull = 0f;
        }

        private void DrawBow()
        {
            if (Event.current.type != EventType.Repaint) return;

            var elapsed = Time.unscaledTime - _releaseTime;
            var bend = _dragging ? _pull : _releasedPull * Mathf.Exp(-24f * elapsed);
            var notch = Nock - Vector2.right * (PullTravel * bend);
            var top = new Vector2(395f - 19f * bend, 128f + 6f * bend);
            var bottom = new Vector2(top.x, 2f * Nock.y - top.y);
            var grip = Nock + Vector2.right * 64f;

            DrawLine(top, notch, 2f, Cord);
            DrawLine(notch, bottom, 2f, Cord);
            DrawLimb(grip, top);
            DrawLimb(grip, bottom);
            Fill(new Rect(grip.x - 5f, grip.y - 13f, 10f, 26f), Cord);

            var arrow = notch;
            if (!_dragging && elapsed < 0.52f)
                arrow = Nock + Vector2.right * (elapsed * ArrowSpeed(_releasedPull) - PullTravel * _releasedPull);

            DrawArrow(arrow);
        }

        private static void DrawLimb(Vector2 grip, Vector2 tip)
        {
            var shoulder = new Vector2(grip.x - 3f, Mathf.Lerp(grip.y, tip.y, 0.32f));
            var elbow = new Vector2(Mathf.Lerp(grip.x, tip.x, 0.42f), Mathf.Lerp(grip.y, tip.y, 0.70f));
            DrawLine(grip, shoulder, 8f, Stave);
            DrawLine(shoulder, elbow, 7f, Stave);
            DrawLine(elbow, tip, 5f, Stave);
        }

        private static float ArrowSpeed(float pull) => 630f + 420f * pull;

        private static void DrawArrow(Vector2 tail)
        {
            if (tail.x >= FlightEdge) return;

            var tip = tail + Vector2.right * ArrowLength;
            var shaftEnd = new Vector2(Mathf.Min(tip.x, FlightEdge), tip.y);
            DrawLine(tail, shaftEnd, 3f, Color.white);
            DrawLine(tail + new Vector2(0f, -5f), tail + new Vector2(13f, 0f), 3f, Cord);
            DrawLine(tail + new Vector2(0f, 5f), tail + new Vector2(13f, 0f), 3f, Cord);
            if (tip.x <= FlightEdge)
            {
                DrawLine(tip, tip + new Vector2(-11f, -5f), 3f, Color.white);
                DrawLine(tip, tip + new Vector2(-11f, 5f), 3f, Color.white);
            }
        }

        private static void DrawLine(Vector2 from, Vector2 to, float thickness, Color color)
        {
            var delta = to - from;
            var previousMatrix = GUI.matrix;
            var rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = previousMatrix * Matrix4x4.TRS(from, rotation, Vector3.one);
            Fill(new Rect(0f, -thickness / 2f, delta.magnitude, thickness), color);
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
    }
}
