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

#if UNITY_6000_0_OR_NEWER && (!UNITY_WEBGL || UNITY_EDITOR)

using Unity.IntegerTime;
using UnityEngine;
using UnityEngine.Audio;

namespace Csound.Unity
{
    /// <summary>
    /// IAudioGenerator implementation for <see cref="CsoundUnityChild"/> (Unity 6+).
    ///
    /// <para>
    /// When <see cref="CsoundUnityChild._audioPath"/> is set to
    /// <see cref="AudioPath.IAudioGenerator"/> this partial class:
    /// <list type="bullet">
    ///   <item>Bypasses the classic dummy-clip × named-channel multiplication in
    ///     <c>OnAudioFilterRead</c>.</item>
    ///   <item>Drives the <c>AudioSource</c> via a <see cref="CsoundChildRealtime"/> /
    ///     <see cref="CsoundChildControl"/> pair that pulls completed blocks from the
    ///     parent's publishers.</item>
    ///   <item>Registers a <see cref="CsoundChildEntry"/> in
    ///     <see cref="CsoundChildRegistry"/> holding the parent <b>instance</b>, so the
    ///     unmanaged struct can reach it by integer index on the audio thread.</item>
    /// </list>
    /// </para>
    ///
    /// <para>
    /// The entry deliberately does not hold the parent's <c>namedAudioChannelDataDict</c>: those
    /// are live working arrays written on the parent's own audio callback, which Unity does not
    /// order against this child's. See the remarks on <see cref="CsoundChildEntry.Parent"/>.
    /// </para>
    ///
    /// <para>
    /// The parent <see cref="CsoundUnity"/> must be running, so that it publishes a snapshot of
    /// each named channel at the end of every DSP period.
    /// </para>
    /// </summary>
    public partial class CsoundUnityChild : IAudioGenerator
    {
        #region Serialized

        [Tooltip("OnAudioFilterRead is the default: the lowest-latency path, and the only one " +
                 "available on every supported Unity version.\n" +
                 "IAudioGenerator (Unity 6+) drives the AudioSource directly without a dummy clip, at " +
                 "the cost of one extra audio block of latency.\n" +
                 "RootOutput is not implemented for children yet and falls back to OnAudioFilterRead.")]
        [SerializeField] private AudioPath _audioPath = AudioPath.OnAudioFilterRead;

#if UNITY_EDITOR
        /// <summary>
        /// Keeps <see cref="_audioPath"/> to the values this component actually implements.
        /// <para>
        /// The enum is shared with <see cref="CsoundUnity"/>, so <c>RootOutput</c> shows up in the
        /// inspector here too — but there is no child implementation of it, and selecting it would
        /// silently fall back to <c>OnAudioFilterRead</c>. Rather than let the inspector claim
        /// something that does not happen, snap it back and say so.
        /// </para>
        /// </summary>
        private void OnValidate()
        {
            if (_audioPath != AudioPath.RootOutput) return;

            _audioPath = AudioPath.OnAudioFilterRead;
            Debug.LogWarning($"[CsoundUnityChild] RootOutput is not implemented for children — " +
                             $"'{name}' has been set back to OnAudioFilterRead. A child needs its " +
                             $"own AudioSource, which RootOutput bypasses.", this);
        }
#endif

        #endregion
        #region Runtime state (IAudioGenerator)

        private int _childInstanceId = -1;

        #endregion
        #region GeneratorInstance.ICapabilities

        /// <summary>Not finite.</summary>
        public bool          isFinite   => false;
        /// <summary>Realtime.</summary>
        public bool          isRealtime => true;
        /// <summary>Infinite.</summary>
        public DiscreteTime? length     => null;

        #endregion
        #region IAudioGenerator.CreateInstance

        /// <summary>
        /// Called by Unity when <c>AudioSource.generator = this</c> is set.
        /// Creates the unmanaged <see cref="CsoundChildRealtime"/> /
        /// <see cref="CsoundChildControl"/> pair.
        /// </summary>
        /// <param name="context">The control thread context Unity passes in.</param>
        /// <param name="nestedFormat">The format of a nested graph, or null for the output's own.</param>
        /// <param name="creationParameters">What Unity asks the instance to be created with.</param>
        /// <returns>The generator instance Unity will drive.</returns>
        public GeneratorInstance CreateInstance(
            ControlContext                       context,
            AudioFormat?                         nestedFormat       = null,
            ProcessorInstance.CreationParameters creationParameters = default)
        {
            if (_childInstanceId < 0)
            {
                Debug.LogError("[CsoundUnityChild] IAudioGenerator: not yet registered — " +
                               "ensure the parent CsoundUnity is initialized first.");
                return default;
            }

            var realtime = new CsoundChildRealtime { InstanceId = _childInstanceId };
            var control  = new CsoundChildControl  { InstanceId = _childInstanceId };
            return context.AllocateGenerator(in realtime, in control, nestedFormat, in creationParameters);
        }

        #endregion
        #region Partial-method hook from CsoundUnityChild.cs

        partial void OnStartGenerator()
        {
            if (_audioPath != AudioPath.IAudioGenerator) return;

            if (csoundUnity == null)
            {
                Debug.LogError("[CsoundUnityChild] IAudioGenerator: csoundUnity reference is null. " +
                               "Assign the parent CsoundUnity GameObject in the Inspector.");
                return;
            }

            if (csoundUnity.IsInitialized)
                SetupChildGenerator();
        }

        partial void OnEnableGenerator()
        {
            if (!_started || _audioPath != AudioPath.IAudioGenerator) return;
            if (_childInstanceId >= 0) return;
            if (csoundUnity != null && csoundUnity.IsInitialized)
                SetupChildGenerator();
        }

        partial void OnParentInitializedGenerator()
        {
            if (!_started || !isActiveAndEnabled || _audioPath != AudioPath.IAudioGenerator) return;
            if (_childInstanceId < 0)
                SetupChildGenerator();
            else
                RefreshChildRegistryEntry();
        }

        partial void OnAudioChannelSelectionChanged()
        {
            if (_audioPath != AudioPath.IAudioGenerator) return;
            if (_childInstanceId >= 0)
                RefreshChildRegistryEntry();
            else if (_started && isActiveAndEnabled && csoundUnity != null && csoundUnity.IsInitialized)
                SetupChildGenerator();
        }

        #endregion
        #region Generator lifecycle

        private string[] ResolveGeneratorChannelNames()
        {
            var numSlots  = (int)AudioChannelsSetting;
            var chanNames = new string[numSlots];
            var list      = csoundUnity != null ? csoundUnity.availableAudioChannels : null;
            for (int ch = 0; ch < numSlots; ch++)
            {
                var idx = (selectedAudioChannelIndexByChannel != null && selectedAudioChannelIndexByChannel.Length > ch)
                    ? selectedAudioChannelIndexByChannel[ch]
                    : 0;
                chanNames[ch] = (list != null && idx >= 0 && idx < list.Count) ? list[idx] : null;
            }
            return chanNames;
        }

        private void RefreshChildRegistryEntry()
        {
            var entry = CsoundChildRegistry.GetEntry(_childInstanceId);
            if (entry == null || csoundUnity == null) return;

            var chanNames = ResolveGeneratorChannelNames();
            System.Threading.Volatile.Write(ref entry.ChannelNames, chanNames);
            System.Threading.Volatile.Write(ref entry.Zerodbfs, csoundUnity.Get0dbfs());
        }

        private void SetupChildGenerator()
        {
            if (csoundUnity == null || !csoundUnity.IsInitialized) return;
            if (_childInstanceId >= 0)
            {
                RefreshChildRegistryEntry();
                return;
            }

            var chanNames = ResolveGeneratorChannelNames();

            var entry = new CsoundChildEntry
            {
                ChannelNames = chanNames,
                Parent       = csoundUnity,
                Child        = this,
                Zerodbfs     = csoundUnity.Get0dbfs(),
            };

            _childInstanceId           = CsoundChildRegistry.Register(entry);
            _childUsingIAudioGenerator = true;

            // Replace the dummy-clip approach with IAudioGenerator.
            // Clear _usingCarrierClip because we drop the carrier clip here; leaving it true
            // would cause SetCarrierPaused / SilenceIfCarrier to treat a null or user clip as ours.
            audioSource.Stop();
            audioSource.clip      = null;
            _usingCarrierClip     = false;
            audioSource.generator = this;
            audioSource.Play();

            Debug.Log($"[CsoundUnityChild] IAudioGenerator path active — childInstanceId={_childInstanceId} " +
                      $"channels=[{string.Join(", ", chanNames)}]");
        }

        private void TeardownChildGenerator()
        {
            if (_childInstanceId >= 0)
            {
                CsoundChildRegistry.Unregister(_childInstanceId);
                _childInstanceId = -1;
            }

            _childUsingIAudioGenerator = false;

            // Skip clearing audioSource.generator during application shutdown.
            // At that point FMOD is already partially torn down; touching DSP
            // connections triggers a null-pointer crash inside
            // FMOD::SystemI::flushDSPConnectionRequests.  Unity/FMOD will clean
            // up the generator naturally as part of their own shutdown sequence.
            if (audioSource != null && !IsShuttingDown)
                audioSource.generator = null;
        }

        partial void OnDisableGenerator()
        {
            if (_audioPath != AudioPath.IAudioGenerator) return;
            TeardownChildGenerator();
        }

        partial void OnDestroyGenerator()
        {
            TeardownChildGenerator();
        }

        #endregion
    }
}

#endif
