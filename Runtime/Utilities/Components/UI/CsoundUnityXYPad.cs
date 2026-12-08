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

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Csound.Unity.Utilities.Components.UI
{
    /// <summary>
    /// A Unity UI XY Pad that sends two Csound channel values in real time via drag gestures.
    /// <para>
    /// <b>Widget</b> mode: reads channel names and ranges automatically from a Cabbage xypad widget in the CSD.
    /// Assign the X channel name (first channel of the xypad widget) to <see cref="_channel"/>.
    /// </para>
    /// <para>
    /// <b>Manual</b> mode: specify both channel names and all ranges directly in the inspector.
    /// Works with any two Csound channels — no xypad widget required in the CSD.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class CsoundUnityXYPad : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        #region Nested types

        /// <summary>Where the pad takes its channel names and ranges from.</summary>
        public enum XYPadMode
        {
            /// <summary>Reads channel names and ranges from a Cabbage xypad widget in the CSD.</summary>
            Widget,
            /// <summary>Uses two independently specified Csound channels with manually set ranges.</summary>
            Manual
        }

        /// <summary>Which side of the pad the dot's size is measured against.</summary>
        public enum DotSizeAxis
        {
            /// <summary>The pad's width.</summary>
            X,
            /// <summary>The pad's height.</summary>
            Y,
            /// <summary>Whichever of the two is smaller, which keeps a square dot inside a pad of any shape.</summary>
            ShorterSide
        }

        #endregion Nested types

        #region Serialized fields

        [Tooltip("The CsoundUnity instance to drive. Found up the hierarchy when left empty.")]
        [SerializeField] CsoundUnity _csound;
        [Tooltip("Widget reads both channel names and both ranges from an xypad in the csd. Manual takes them from this inspector.")]
        [SerializeField] XYPadMode _mode = XYPadMode.Widget;

        [Header("Widget Mode")]
        [Tooltip("X channel name of the xypad widget (first channel in channel(\"x\",\"y\")).")]
        [SerializeField] string _channel;

        [Header("Manual Mode")]
        [Tooltip("Y axis channel name. The X channel is shared with Widget mode (_channel).")]
        [SerializeField] string _channelYManual;

        [Header("UI")]
        [Tooltip("The RectTransform moved around the pad.")]
        [SerializeField] RectTransform _dot;
        [Tooltip("Optional Text showing the X caption and value.")]
        [SerializeField] Text _labelX;
        [Tooltip("Optional Text showing the Y caption and value.")]
        [SerializeField] Text _labelY;

        [Header("Smoothing")]
        [Tooltip("Seconds of glide applied to the value. 0 writes it straight through.")]
        [SerializeField, Range(0, 1)] float _smoothingTime = 0f;

        [Header("Dot size")]
        [Tooltip("Share of the chosen side the dot takes when the Resize Dot button is pressed.")]
        [SerializeField, Range(0.02f, 0.5f)] float _dotSize = 0.12f;
        [Tooltip("Which side of the pad the share is measured against.")]
        [SerializeField] DotSizeAxis _dotSizeAxis = DotSizeAxis.ShorterSide;

        #endregion Serialized fields

        #region Dot size

        /// <summary>
        /// The square side the dot would take with the current settings, in the pad's own units.
        /// Returns 0 when there is no dot or the pad has no size yet.
        /// </summary>
        /// <returns>The side in the pad's own units, or 0 when there is no dot or no size yet.</returns>
        public float DotSideForCurrentSettings()
        {
            var rect = transform as RectTransform;
            if (_dot == null || rect == null) return 0f;

            var w = rect.rect.width;
            var h = rect.rect.height;
            var side = _dotSizeAxis == DotSizeAxis.X ? w
                     : _dotSizeAxis == DotSizeAxis.Y ? h
                     : Mathf.Min(w, h);
            return side * _dotSize;
        }

        /// <summary>
        /// Sizes the dot to <see cref="DotSideForCurrentSettings"/>, square. Does nothing when
        /// there is no dot or the pad has no size yet, and returns whether it changed anything.
        /// <para>
        /// Called from the inspector button rather than on its own: a pad whose dot was sized by
        /// hand on purpose should keep it.
        /// </para>
        /// </summary>
        /// <returns><c>true</c> when the dot's size changed.</returns>
        public bool ResizeDot()
        {
            var side = DotSideForCurrentSettings();
            if (side <= 0f) return false;

            var size = new Vector2(side, side);
            if (_dot.sizeDelta == size) return false;

            _dot.sizeDelta = size;
            return true;
        }

        #endregion Dot size

        #region Properties

        /// <summary>Whether the component has finished initialisation and is ready to use.</summary>
        public bool IsInitialized => _isInitialized;

        /// <summary>Current normalised position (0-1, 0-1) of the dot.</summary>
        public Vector2 NormalizedPosition => _normalizedPos;

        /// <summary>Current world-space value sent to Csound (xValue, yValue).</summary>
        public Vector2 ChannelValue
        {
            get => _channelValue;
            set
            {
                if (!_isInitialized) return;
                _channelValue = value;
                _targetValue  = value;
                _velocity     = Vector2.zero;
                _normalizedPos = new Vector2(
                    Mathf.InverseLerp(_xMin, _xMax, value.x),
                    Mathf.InverseLerp(_yMin, _yMax, value.y));
                MoveDot(_normalizedPos);
                SendChannels();
            }
        }

        #endregion Properties

        #region Fields

        private RectTransform _rect;
        private CsoundChannelController _controller;
        private float _xMin, _xMax, _yMin, _yMax;
        private string _channelX, _channelY;
        private Vector2 _normalizedPos;
        private Vector2 _channelValue;
        private Vector2 _targetValue;
        private Vector2 _velocity;
        private bool _isInitialized;

        #endregion Fields

        #region Unity messages

        void Start()
        {
            _rect = GetComponent<RectTransform>();

            if (_csound == null)
            {
                _csound = GetComponentInParent<CsoundUnity>();
                if (_csound == null)
                {
                    Debug.LogError($"CsoundUnityXYPad {name} cannot work without CsoundUnity! Please assign it in the inspector.");
                    return;
                }
            }

            _csound.OnCsoundInitialized += OnCsoundInitialized;
            _csound.OnChannelsUpdated   += OnChannelsUpdated;
            _csound.OnCsoundStopped     += OnCsoundStopped;

            if (_csound.IsInitialized)
                InitXYPad();
        }

        private void OnDestroy()
        {
            if (_csound == null) return;
            _csound.OnCsoundInitialized -= OnCsoundInitialized;
            _csound.OnChannelsUpdated   -= OnChannelsUpdated;
            _csound.OnCsoundStopped     -= OnCsoundStopped;
        }

        private void Update()
        {
            if (!_isInitialized || _smoothingTime <= 0f) return;
            if ((_channelValue - _targetValue).sqrMagnitude < 1e-10f && _velocity.sqrMagnitude < 1e-10f)
                return;

            _channelValue = Vector2.SmoothDamp(_channelValue, _targetValue, ref _velocity, _smoothingTime);
            if ((_channelValue - _targetValue).sqrMagnitude < 1e-10f && _velocity.sqrMagnitude < 1e-10f)
            {
                _channelValue = _targetValue;
                _velocity     = Vector2.zero;
            }

            _normalizedPos = new Vector2(
                Mathf.InverseLerp(_xMin, _xMax, _channelValue.x),
                Mathf.InverseLerp(_yMin, _yMax, _channelValue.y));
            MoveDot(_normalizedPos);
            SendChannels();
        }

        /// <summary>Jumps the handle to the pointer and writes both channels.</summary>
        /// <param name="eventData">The pointer event Unity's event system passes in.</param>
        public void OnPointerDown(PointerEventData eventData) => UpdateFromPointer(eventData);
        /// <summary>Follows the pointer and keeps writing both channels.</summary>
        /// <param name="eventData">The pointer event Unity's event system passes in.</param>
        public void OnDrag(PointerEventData eventData)        => UpdateFromPointer(eventData);
        /// <summary>Releases the handle.</summary>
        /// <param name="eventData">The pointer event Unity's event system passes in.</param>
        public void OnPointerUp(PointerEventData eventData)   => UpdateFromPointer(eventData);

        #endregion Unity messages

        #region Private helpers

        // Called straight, with no coroutine: the event fires after CsoundUnity has set
        // initialized = true, so the WaitUntil the coroutine did was already satisfied and only
        // cost a frame.
        private void OnCsoundInitialized() => InitXYPad();

        /// <summary>A preset, or a paste, wrote the channels: re-read them.</summary>
        private void OnChannelsUpdated() => InitXYPad();

        private void OnCsoundStopped()
        {
            _isInitialized = false;
        }

        private void InitXYPad()
        {
            // Cleared first: the listeners below stay attached across a re-init, so setting the
            // control from code would call the handler and push the value straight back to Csound.
            // Every handler returns early while this is false.
            _isInitialized = false;

            if (_mode == XYPadMode.Widget)
            {
                _controller = _csound.GetChannelController(_channel);
                if (_controller == null)
                {
                    Debug.LogError($"CsoundUnityXYPad {name} couldn't find channel '{_channel}'. Make sure the CSD has an xypad widget with that channel name.");
                    return;
                }

                if (_controller.type != "xypad")
                    Debug.LogWarning($"CsoundUnityXYPad {name}: channel '{_channel}' is not an xypad widget (type = '{_controller.type}'). Ranges may be wrong.");

                _channelX = _channel;
                _channelY = _controller.channelY;
                _xMin     = _controller.min;
                _xMax     = _controller.max;
                _yMin     = _controller.minY;
                _yMax     = _controller.maxY;

                _channelValue = new Vector2(_controller.value, _controller.value2);
            }
            else // Manual
            {
                if (string.IsNullOrEmpty(_channel) || string.IsNullOrEmpty(_channelYManual))
                {
                    Debug.LogError($"CsoundUnityXYPad {name} is in Manual mode but channel names are not set.");
                    return;
                }

                _channelX = _channel;
                _channelY = _channelYManual;

                var ctrlX = _csound.GetChannelController(_channelX);
                if (ctrlX != null) { _xMin = ctrlX.min; _xMax = ctrlX.max; }
                else { _xMin = 0f; _xMax = 1f; Debug.LogWarning($"CsoundUnityXYPad {name}: no controller found for X channel '{_channelX}', defaulting to 0-1."); }

                var ctrlY = _csound.GetChannelController(_channelY);
                if (ctrlY != null) { _yMin = ctrlY.min; _yMax = ctrlY.max; }
                else { _yMin = 0f; _yMax = 1f; Debug.LogWarning($"CsoundUnityXYPad {name}: no controller found for Y channel '{_channelY}', defaulting to 0-1."); }

                _channelValue = new Vector2(
                    ctrlX != null ? ctrlX.value : _xMin,
                    ctrlY != null ? ctrlY.value : _yMin);
            }

            _normalizedPos = new Vector2(
                Mathf.InverseLerp(_xMin, _xMax, _channelValue.x),
                Mathf.InverseLerp(_yMin, _yMax, _channelValue.y));

            _targetValue = _channelValue;
            _velocity = Vector2.zero;
            MoveDot(_normalizedPos);
            SendChannels();
            UpdateLabels();

            _isInitialized = true;
        }

        private void UpdateFromPointer(PointerEventData eventData)
        {
            if (!_isInitialized) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _rect, eventData.position, eventData.pressEventCamera, out Vector2 local);

            var rect = _rect.rect;
            if (rect.width <= 0f || rect.height <= 0f) return;
            float nx = Mathf.Clamp01((local.x - rect.xMin) / rect.width);
            float ny = Mathf.Clamp01((local.y - rect.yMin) / rect.height);

            _targetValue = new Vector2(
                Mathf.Lerp(_xMin, _xMax, nx),
                Mathf.Lerp(_yMin, _yMax, ny));

            if (_smoothingTime <= 0)
            {
                _channelValue = _targetValue;
                _normalizedPos = new Vector2(nx, ny);
                MoveDot(_normalizedPos);
                SendChannels();
            }
        }

        private void MoveDot(Vector2 normalizedPos)
        {
            if (_dot == null) return;
            var rect = _rect.rect;

            // Where the point sits in the pad's own space, which depends on the pad's pivot:
            // centred in the prefab, top left once Create UI has laid the widget out from the
            // Cabbage bounds.
            var local = new Vector2(rect.xMin + normalizedPos.x * rect.width,
                                    rect.yMin + normalizedPos.y * rect.height);

            // anchoredPosition is not measured from there, it is measured from the dot's anchor.
            // Writing local straight into it only works while the two coincide, which is to say
            // while the pad's pivot is centred, and leaves the dot half a pad away when it is not.
            var anchor = new Vector2(rect.xMin + _dot.anchorMin.x * rect.width,
                                     rect.yMin + _dot.anchorMin.y * rect.height);

            _dot.anchoredPosition = local - anchor;
        }

        private void SendChannels()
        {
            _csound.SetChannel(_channelX, _channelValue.x);
            if (!string.IsNullOrEmpty(_channelY))
                _csound.SetChannel(_channelY, _channelValue.y);
            UpdateLabels();
        }

        private void UpdateLabels()
        {
            // The axis first, then the channel. Two horizontal labels cannot say which one is
            // which by where they sit, and the channel names do not have to help: a pad driving
            // cutoff and resonance reads the same either way round without this.
            if (_labelX != null) _labelX.text = AxisLabel("X", _channelX, _channelValue.x);
            if (_labelY != null) _labelY.text = AxisLabel("Y", _channelY, _channelValue.y);
        }

        private static string AxisLabel(string axis, string channel, float value) =>
            string.IsNullOrWhiteSpace(channel)
                ? $"{axis}: {value:F2}"
                : $"{axis}  {channel}: {value:F2}";

        #endregion Private helpers
    }
}
