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
    /// A read-only Unity UI Slider that displays a value written to a Csound channel
    /// by the orchestra (i.e. the data flows FROM Csound TO the UI, not vice-versa).
    /// Corresponds to the Cabbage <c>meter</c> widget.
    /// The slider's <c>interactable</c> flag is forced to <c>false</c> at runtime.
    /// Range (min/max) is read from the <see cref="CsoundChannelController"/> parsed
    /// from the CSD, so make sure the <c>meter</c> widget declares a <c>range()</c>.
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class CsoundUnityMeter : MonoBehaviour
    {
        #region Serialized fields

        [Tooltip("The CsoundUnity instance to drive. Found up the hierarchy when left empty.")]
        [SerializeField] CsoundUnity _csound;
        [Tooltip("Channel name, exactly as the csd declares it. The orchestra writes it with chnset, and the widget must declare a range().")]
        [SerializeField] string _channel;
        [Tooltip("Optional Text showing the widget caption, or the channel name.")]
        [SerializeField] Text _labelText;
        [Tooltip("Optional Text showing the current value.")]
        [SerializeField] Text _valueText;

        #endregion

        #region Properties

        /// <summary>Current channel value in world units (min–max range).</summary>
        public float ChannelValue => _isInitialized ? (float)_csound.GetChannel(_channel) : 0f;

        /// <summary>True once the component has found its channel and started reading it.</summary>
        public bool IsInitialized => _isInitialized;

        #endregion

        #region Fields

        private Slider _slider;
        private CsoundChannelController _channelController;
        private bool _isInitialized = false;
        private float _lastValue = float.NaN;

        #endregion

        #region Unity messages

        void Start()
        {
            _slider = GetComponent<Slider>();
            _slider.interactable = false;

            if (_csound == null)
                _csound = GetComponentInParent<CsoundUnity>();

            if (_csound == null)
            {
                Debug.LogError($"CsoundUnityMeter {name}: no CsoundUnity found. Assign it in the inspector.");
                return;
            }

            _csound.OnCsoundInitialized += OnCsoundInitialized;
            _csound.OnCsoundStopped     += OnCsoundStopped;

            if (_csound.IsInitialized)
                Init();
        }

        private void OnDestroy()
        {
            if (_csound == null) return;
            _csound.OnCsoundInitialized -= OnCsoundInitialized;
            _csound.OnCsoundStopped     -= OnCsoundStopped;
        }

        private void Update()
        {
            if (!_isInitialized) return;

            var val = (float)_csound.GetChannel(_channel);
            if (!float.IsNaN(_lastValue) && Mathf.Approximately(val, _lastValue)) return;
            _lastValue = val;

            _slider.SetValueWithoutNotify(
                RU.RemapTo0to1(val, _channelController.min, _channelController.max, _channelController.skew));

            if (_valueText != null)
                _valueText.text = $"{val:F2}";
        }

        #endregion

        #region Private helpers

        private void Init()
        {
            _isInitialized = false;
            _lastValue     = float.NaN;

            _channelController = _csound.GetChannelController(_channel);
            if (_channelController == null)
            {
                Debug.LogError($"CsoundUnityMeter {name}: channel '{_channel}' not found in CSD.");
                return;
            }

            if (_labelText != null)
                _labelText.text = string.IsNullOrWhiteSpace(_channelController.text)
                    ? _channel
                    : _channelController.text;

            _isInitialized = true;
        }

        private void OnCsoundInitialized() => Init();

        private void OnCsoundStopped() => _isInitialized = false;

        #endregion
    }
}
