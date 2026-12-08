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

namespace Csound.Unity.Utilities.Components.UI
{
    /// <summary>
    /// A Unity UI Button component that integrates with CsoundUnity.
    /// Can operate in two modes:
    /// <see cref="ButtonMode.Score"/> sends a score event to Csound when clicked,
    /// <see cref="ButtonMode.Channel"/> acts as a trigger on a named channel, toggling its value between 0 and 1.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class CsoundUnityButton : MonoBehaviour
    {
        #region Serialized fields

        [Tooltip("The CsoundUnity instance to drive. Found up the hierarchy when left empty.")]
        [SerializeField] CsoundUnity _csound;
        [Tooltip("Score sends the score event below on click. Channel toggles the channel between 0 and 1.")]
        [SerializeField] ButtonMode _mode = ButtonMode.Score;
        [Tooltip("Channel name, used in Channel mode.")]
        [SerializeField] string _channel;
        [Tooltip("The score event sent on click in Score mode, for example i1 0 1.")]
        [SerializeField] string _score;
        [Tooltip("Optional Text showing the widget caption, or the channel name.")]
        [SerializeField] Text _labelText;

        #endregion Serialized fields

        #region Nested types

        /// <summary>What the button does when it is pressed.</summary>
        public enum ButtonMode
        {
            /// <summary>Writes to a Csound control channel.</summary>
            Channel,
            /// <summary>Sends a score event.</summary>
            Score
        }

        #endregion Nested types

        #region Properties

        /// <summary>Whether the component has finished initialisation and is ready to use.</summary>
        public bool IsInitialized => _isInitialized;

        #endregion Properties

        #region Fields

        private Button _button;
        private CsoundChannelController _channelController;
        private bool _isInitialized;

        #endregion Fields

        #region Unity messages

        void Start()
        {
            _button = GetComponent<Button>();
            if (!_button)
            {
                Debug.LogError($"CsoundUnityButton {name} cannot work without a Button! Please add a UnityEngine.UI.Button component to this GameObject");
                return;
            }
            if (_csound == null)
            {
                _csound = GetComponentInParent<CsoundUnity>();
                if (_csound == null)
                {
                    Debug.LogError($"CsoundUnityButton {name} cannot work without CsoundUnity! Please assign it in the inspector");
                    return;
                }
            }

            _csound.OnCsoundInitialized += OnCsoundInitialized;
            _csound.OnCsoundStopped     += OnCsoundStopped;

            if (_csound.IsInitialized)
                InitButton();
        }

        private void OnDestroy()
        {
            if (_csound == null) return;
            _csound.OnCsoundInitialized -= OnCsoundInitialized;
            _csound.OnCsoundStopped     -= OnCsoundStopped;
        }

        #endregion Unity messages

        #region Private helpers

        private void OnCsoundInitialized() => InitButton();

        private void OnCsoundStopped()
        {
            if (_button != null) _button.onClick.RemoveListener(OnButtonClick);
            _isInitialized = false;
        }

        private void InitButton()
        {
            _isInitialized = false;

            switch (_mode)
            {
                case ButtonMode.Channel:
                    _channelController = _csound.GetChannelController(_channel);
                    SetLabel((_channelController == null) ? "Channel not found" : string.IsNullOrWhiteSpace(_channelController.text) ? $"{_channel}" : $"{_channelController.text}\n({_channel})");

                    if (_channelController == null) return;

                    break;
                case ButtonMode.Score:
                    SetLabel(string.IsNullOrWhiteSpace(_score) ? "No score set" : $"Send score:\n{_score}");
                    break;
            }

            // Remove before adding: a second csd, or a Restart, runs this again, and the handler
            // would otherwise be stacked and the channel toggled twice per click.
            _button.onClick.RemoveListener(OnButtonClick);
            _button.onClick.AddListener(OnButtonClick);

            _isInitialized = true;
        }

        private void OnButtonClick()
        {
            switch (_mode)
            {
                case ButtonMode.Channel:
                    _csound.SetChannel(_channel, _csound.GetChannel(_channel) == 1 ? 0 : 1);
                    break;
                case ButtonMode.Score:
                    _csound.SendScoreEvent(_score);
                    break;
            }
        }

        private void SetLabel(string text)
        {
            if (_labelText != null) _labelText.text = text;
        }

        #endregion Private helpers
    }
}
