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

using System.IO;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections;
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using Csound.Unity.Utilities;
#if UNITY_EDITOR
using UnityEditor;
#endif
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_VISIONOS
using MYFLT = System.Single;
#endif
using ASU = Csound.Unity.Utilities.AudioSamplesUtils;
using RU = Csound.Unity.Utilities.RemapUtils;

namespace Csound.Unity
{
    public partial class CsoundUnity
    {
        #region WEBGL_INIT

#if UNITY_WEBGL && !UNITY_EDITOR

    /// <summary>
    /// The per-instance identifier assigned by the WebGL Csound bridge.
    /// Used to route asynchronous initialization callbacks to the correct <see cref="CsoundUnity"/> instance.
    /// </summary>
    public int InstanceId => _instanceId;
    private int _instanceId = -1;
    
    /// <summary>
    /// Init method for WebGL platform only
    /// </summary>
    private void InitWebGL()
    { 
        // listen for the OnCsoundWebGLInitialized event
        CsoundUnityBridge.OnCsoundWebGLInitialized += OnWebGLBridgeInitialized;
        // create CsoundUnityBridge and start initialization, we pass the csd and the list of the assets to be loaded, no environment settings as they won't work on Unity WebGL
        // creating a new CsoundUnityBridge instance increases the internal instanceId counter
        csound = new CsoundUnityBridge(BuildEffectiveCsdString(), this.webGLAssetsList, InitialChannelsForWebGL());
        // save the instanceId grabbing the last generated instanceId
        this._instanceId = CsoundUnityBridge.LastInstanceId;
        Debug.Log($"[CsoundUnity] InitWebGL, CsoundUnityBridge.LastInstanceId: {CsoundUnityBridge.LastInstanceId}");
    }

    private void OnWebGLBridgeInitialized(int instanceId)
    {
        Debug.Log($"[CsoundUnity] OnWebGLBridgeInitialized for instance #{instanceId} received by CsoundUnity instance {this._instanceId}");
        if (instanceId != this._instanceId) return;
        if (IsInitialized || csound == null) return;
        
        CsoundUnityBridge.OnCsoundWebGLInitialized -= OnWebGLBridgeInitialized;
        // channels are created when a csd file is selected in the inspector
        if (channels != null)
        {
            // initialise channels if found in xml descriptor..
            for (var i = 0; i < channels.Count; i++)
            {
                if (channels[i] == null || string.IsNullOrWhiteSpace(channels[i].channel)) continue;
                if (IsButtonChannel(channels[i])) continue;
                csound.SetChannel(channels[i].channel, channels[i].CsoundValue);
                // xypad / hrange / vrange have a second channel
                if (channels[i].HasSecondValue)
                    csound.SetChannel(channels[i].channelY, channels[i].value2);
            }
        }
        compiledOk = csound.CompiledWithoutError();
        initialized = true;
        _initializing = false;
        // Now that the channels exist, apply the preset the scene stores, as Init() does on
        // every other platform.
        if (_currentPreset != null) SetPreset(_currentPreset);
        OnCsoundInitialized?.Invoke();
    }

    private void CleanupWebGL()
    {
        CsoundUnityBridge.OnCsoundWebGLInitialized -= OnWebGLBridgeInitialized;
        _cachedRolloffCurve = null;
        _hasSentSpatialChannels = false;
    }

#endif

        #endregion WEBGL_INIT

        #region WEBGL

        /// <summary>
        /// The control channels and the values Csound starts from, as "channel=value" lines, for the
        /// bridge to set before performance begins. An instrument that reads a channel at init time
        /// reads it on the first pass, which in the browser happens before any callback reaches C#, so
        /// the preset the scene stores has to be in here: on every other platform it is applied by
        /// <c>SetPreset</c> while Csound waits.
        /// </summary>
        internal string InitialChannelsForWebGL()
        {
            if (channels == null || channels.Count == 0) return string.Empty;

            var preset = PresetValuesForWebGL();

            var sb = new System.Text.StringBuilder();
            foreach (var c in channels)
            {
                if (c == null || string.IsNullOrEmpty(c.channel)) continue;
                // Same exclusion the native path and SetChannels make: writing a button back would fire
                // the instrument it triggers, with nobody touching the button.
                if (IsButtonChannel(c)) continue;

                var value = c.value;
                var secondValue = c.value2;
                if (preset != null && preset.TryGetValue(c.channel, out var saved))
                {
                    value = saved.value;
                    secondValue = saved.value2;
                }

                // The live controller decides the combobox conversion and names the second channel: a
                // preset saved against an older csd can disagree about both.
                sb.Append(c.channel).Append('=')
                  .Append(c.ToCsoundValue(value).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');

                if (c.HasSecondValue)
                    sb.Append(c.channelY).Append('=')
                      .Append(secondValue.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// The stored preset's channels by name, or null when there is no preset to apply. The csd has
        /// to match, the same way <c>TryApplyPreset</c> requires, so a preset this instance would refuse
        /// does not reach Csound through the back door.
        /// </summary>
        internal Dictionary<string, CsoundChannelController> PresetValuesForWebGL()
        {
            if (_currentPreset == null || _currentPreset.channels == null) return null;
            if (this.csoundFileName != _currentPreset.csoundFileName)
            {
                Debug.LogError($"[CsoundUnity] '{name}': the stored preset {_currentPreset.presetName} was saved with csd " +
                               $"{_currentPreset.csoundFileName}, this instance uses {this.csoundFileName}: " +
                               "Csound starts from the values in the inspector.");
                return null;
            }

            var byChannel = new Dictionary<string, CsoundChannelController>();
            foreach (var saved in _currentPreset.channels)
            {
                if (saved == null || string.IsNullOrWhiteSpace(saved.channel)) continue;
                byChannel[saved.channel] = saved;
            }
            return byChannel;
        }

        /// <summary>
        /// List of asset paths that will be loaded asynchronously by the WebGL Csound bridge
        /// before performance begins (e.g. sample files that must be available in the virtual file system).
        /// </summary>
        [HideInInspector] public List<string> webGLAssetsList;

        /// <summary>
        /// Whether this instance sends its position to the csd on WebGL, as the channels
        /// <c>azimuth</c>, <c>elevation</c> and <c>rolloff</c>, once a frame.
        ///
        /// <para>On WebGL Csound plays through the browser's own graph, so the AudioSource cannot
        /// place it: the csd does, from these three. The names are taken for as long as this is on,
        /// so a csd that keeps something of its own under one of them needs this off. Off also
        /// spares three channel writes a frame to a csd that never reads them. Declared on every
        /// platform so that a scene authored anywhere can set it, and read only in a WebGL player.</para>
        /// </summary>
        [Tooltip("Send this instance's position to the csd on WebGL, as the channels azimuth, " +
                 "elevation and rolloff, once a frame. Turn off for a csd that does not read them, " +
                 "or that uses those names for something else.")]
        [HideInInspector][SerializeField] private bool _webGLSpatialization = true;

        /// <summary>
        /// Whether the position is sent to the csd on WebGL.
        /// </summary>
        public bool WebGLSpatialization
        {
            get => _webGLSpatialization;
            set => _webGLSpatialization = value;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
    private static AudioListener _activeAudioListener;
    private static float _nextListenerSearchTime = float.NegativeInfinity;
    private const float ListenerSearchInterval = 1f;

    /// <summary>
    /// Returns the currently active and enabled <see cref="AudioListener"/> in the scene.
    /// Used on WebGL to compute spatialization parameters (azimuth, elevation, rolloff) each frame.
    /// </summary>
    public static AudioListener ActiveAudioListener
    {
        get
        {
            if (_activeAudioListener
                && _activeAudioListener.isActiveAndEnabled) return _activeAudioListener;

            var now = Time.unscaledTime;
            if (now < _nextListenerSearchTime) return null;
            _nextListenerSearchTime = now + ListenerSearchInterval;

            var audioListeners = SceneObjectUtils.FindAll<AudioListener>();
            _activeAudioListener = Array.Find(audioListeners, audioListener => audioListener.enabled);

            return _activeAudioListener;
        }
    }
    
    private AnimationCurve _cachedRolloffCurve;
    private bool _hasSentSpatialChannels;
    private Vector3 _lastWebGLSourcePos;
    private Vector3 _lastWebGLListenerPos;
    private Quaternion _lastWebGLListenerRot;
    private float _lastWebGLMinDist;
    private float _lastWebGLMaxDist;
    private float _lastWebGLRolloff;
    private float _lastWebGLAzimuth;
    private float _lastWebGLElevation;

    private void Update()
    {
        if (!IsInitialized || !_webGLSpatialization) return;

        // No fade push here, unlike the non-WebGL Update. The bridge field lives under
        // !UNITY_WEBGL || UNITY_EDITOR, and the only readers of it — IAudioGenerator and
        // RootOutput — do not exist in a WebGL player either. OnAudioFilterRead is the only
        // path here and reads StartupFadeFrames off this component directly.

        var listener = ActiveAudioListener;
        if (listener == null || audioSource == null) return;

        var listenerTransform = listener.transform;
        var listenerPos = listenerTransform.position;
        var listenerRot = listenerTransform.rotation;
        var sourcePos = transform.position;
        var minDist = audioSource.minDistance;
        var maxDist = audioSource.maxDistance;

        if (_hasSentSpatialChannels &&
            sourcePos == _lastWebGLSourcePos &&
            listenerPos == _lastWebGLListenerPos &&
            listenerRot == _lastWebGLListenerRot &&
            Mathf.Approximately(minDist, _lastWebGLMinDist) &&
            Mathf.Approximately(maxDist, _lastWebGLMaxDist))
            return;

        _lastWebGLSourcePos = sourcePos;
        _lastWebGLListenerPos = listenerPos;
        _lastWebGLListenerRot = listenerRot;
        _lastWebGLMinDist = minDist;
        _lastWebGLMaxDist = maxDist;

        // Calculate distance and local direction relative to the AudioListener
        var direction = sourcePos - listenerPos;
        var distance = direction.magnitude;
        var localDirection = listenerTransform.InverseTransformDirection(direction);

        // Calculate the azimuth
        var azimuth = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
        if (azimuth < 0) azimuth += 360; // Ensure azimuth is in the range [0, 360]

        // Calculate the elevation
        var elevation =
            Mathf.Atan2(localDirection.y, new Vector2(localDirection.x, localDirection.z).magnitude) * Mathf.Rad2Deg;

        if (_cachedRolloffCurve == null)
            _cachedRolloffCurve = audioSource.GetCustomCurve(AudioSourceCurveType.CustomRolloff);

        var span = maxDist - minDist;
        var normalized = span > 1e-5f
            ? Mathf.Clamp01((distance - minDist) / span)
            : (distance <= minDist ? 0f : 1f);
        var rolloff = _cachedRolloffCurve != null ? _cachedRolloffCurve.Evaluate(normalized) : 1f - normalized;

        if (!_hasSentSpatialChannels ||
            !Mathf.Approximately(rolloff, _lastWebGLRolloff) ||
            !Mathf.Approximately(azimuth, _lastWebGLAzimuth) ||
            !Mathf.Approximately(elevation, _lastWebGLElevation))
        {
            _hasSentSpatialChannels = true;
            _lastWebGLRolloff = rolloff;
            _lastWebGLAzimuth = azimuth;
            _lastWebGLElevation = elevation;
            SetChannel("rolloff", rolloff);
            SetChannel("azimuth", azimuth);
            SetChannel("elevation", elevation);
        }
    }
#endif
        #endregion WEBGL
    }
}
