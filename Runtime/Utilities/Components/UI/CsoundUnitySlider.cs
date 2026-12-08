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
using UnityEngine.UI;
using RU = Csound.Unity.Utilities.RemapUtils;

namespace Csound.Unity.Utilities.Components.UI
{
    /// <summary>
    /// A Unity UI Slider component that integrates with CsoundUnity.
    /// Automatically maps the slider range (0-1) to the min/max of a named Csound channel,
    /// and updates the channel value in real time as the slider is moved.
    /// Exposes both sides of the widget to code: <see cref="Value"/>, the slider's own position,
    /// and <see cref="ChannelValue"/>, the value in the channel's own range.
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class CsoundUnitySlider : MonoBehaviour
    {
        #region Serialized fields

        [Tooltip("The CsoundUnity instance to drive. Found up the hierarchy when left empty.")]
        [SerializeField] CsoundUnity _csound;
        [Tooltip("Channel name, exactly as the csd declares it. Its range, skew, increment and caption come from the Cabbage widget.")]
        [SerializeField] string _channel;
        [Tooltip("Optional Text showing the widget caption, or the channel name.")]
        [SerializeField] Text _labelText;
        [Tooltip("Optional Text showing the current value.")]
        [SerializeField] Text _valueText;
        [Tooltip("Seconds of glide applied to the value. 0 writes it straight through.")]
        [SerializeField, Range(0, 1)] float _smoothingTime = 0f;

        #endregion Serialized fields

        #region Properties

        /// <summary>The Unity Slider's own position, 0 to 1. Reads 0 and ignores writes until the component is initialised.</summary>
        public float Value
        {
            get
            {
                if (!_isInitialized) return 0;
                return _slider.value;
            }
            set
            {
                if (!_isInitialized) return;
                _slider.value = value;
            }
        }

        /// <summary>
        /// The channel's value in its own range. Setting it also moves the slider, applying the
        /// channel's skew.
        /// </summary>
        public float ChannelValue
        {
            get => _channelController != null ? _channelController.value : 0f;
            set
            {
                if (!_isInitialized || _channelController == null) return;
                _channelController.value = value;
                var norm = RU.RemapTo0to1(value, _channelController.min, _channelController.max, _channelController.skew);
                if (_slider != null) _slider.SetValueWithoutNotify(norm);
                UpdateSlider(norm);
            }
        }

        /// <summary>True once Csound is initialised and this component has bound to its channel.</summary>
        public bool IsInitialized => _csound != null && _csound.IsInitialized && _isInitialized;

        #endregion Properties

        #region Fields

        private Slider _slider;
        private CsoundChannelController _channelController;
        private bool _isInitialized = false;
        private float _targetValue;
        private float _currentValue;
        private float _velocity;

        #endregion Fields

        #region Unity messages

        void Start()
        {
            _slider = GetComponent<Slider>();
            if (_slider == null)
            {
                Debug.LogError($"No slider found in {name}. Please add a UnityEngine.UI.Slider component to this GameObject");
                return;
            }
            if (_csound == null)
            {
                _csound = GetComponentInParent<CsoundUnity>();
                if (_csound == null)
                {
                    Debug.LogError($"CsoundUnitySlider {name} cannot work without CsoundUnity! Please assign it in the inspector");
                    return;
                }
            }

            _csound.OnCsoundInitialized += OnCsoundInitialized;
            _csound.OnChannelsUpdated   += OnChannelsUpdated;
            _csound.OnCsoundStopped     += OnCsoundStopped;

            if (_csound.IsInitialized)
                InitSlider();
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
            if (Mathf.Abs(_currentValue - _targetValue) < 1e-5f && Mathf.Abs(_velocity) < 1e-5f)
                return;

            _currentValue = Mathf.SmoothDamp(_currentValue, _targetValue, ref _velocity, _smoothingTime);
            if (Mathf.Abs(_currentValue - _targetValue) < 1e-5f && Mathf.Abs(_velocity) < 1e-5f)
            {
                _currentValue = _targetValue;
                _velocity     = 0f;
            }
            _csound.SetChannel(_channel, _currentValue);
        }

        #endregion Unity messages

        #region Private helpers

        // Called straight, with no coroutine: the event fires after CsoundUnity has set
        // initialized = true, so the WaitUntil the coroutine did was already satisfied and only
        // cost a frame.
        private void OnCsoundInitialized() => InitSlider();

        /// <summary>A preset, or a paste, wrote the channels: re-read them.</summary>
        private void OnChannelsUpdated() => InitSlider();

        private void OnCsoundStopped()
        {
            _slider.onValueChanged.RemoveListener(UpdateSlider);
            _isInitialized = false;
        }

        private void InitSlider()
        {
            // Cleared first: the listeners below stay attached across a re-init, so setting the
            // control from code would call the handler and push the value straight back to Csound.
            // Every handler returns early while this is false.
            _isInitialized = false;

            _channelController = _csound.GetChannelController(_channel);
            if (_channelController == null)
            {
                Debug.LogError($"CsoundUnitySlider {name} couldn't find channel '{_channel}'");
                return;
            }

            if (_labelText != null)
                _labelText.text = string.IsNullOrWhiteSpace(_channelController.text) ? $"{_channel}" : $"{_channelController.text}\n({_channel})";
            if (_valueText != null)
                _valueText.text = $"{_channelController.value}";
            _slider.value = RU.RemapTo0to1(_channelController.value, _channelController.min, _channelController.max, _channelController.skew);

            _targetValue = _channelController.value;
            _currentValue = _channelController.value;
            _velocity = 0f;

            _slider.onValueChanged.RemoveListener(UpdateSlider);
            _slider.onValueChanged.AddListener(UpdateSlider);
            _isInitialized = true;
        }

        private void UpdateSlider(float value)
        {
            if (!_isInitialized) return;
            var remapped = RU.RemapFrom0to1(value, _channelController.min, _channelController.max, _channelController.skew);
            if (_channelController.increment > 1e-5f)
            {
                remapped = _channelController.min + Mathf.Round((remapped - _channelController.min) / _channelController.increment) * _channelController.increment;
                remapped = Mathf.Clamp(remapped, _channelController.min, _channelController.max);
                _slider.SetValueWithoutNotify(RU.RemapTo0to1(remapped, _channelController.min, _channelController.max, _channelController.skew));
            }
            if (_valueText != null)
                _valueText.text = $"{remapped:F2}";
            _targetValue = remapped;
            if (_smoothingTime <= 0f)
            {
                _currentValue = remapped;
                _velocity     = 0f;
                _csound.SetChannel(_channel, remapped);
            }
        }

        #endregion Private helpers
    }
}
