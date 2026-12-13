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

#if !UNITY_WEBGL || UNITY_EDITOR

using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_VISIONOS
using MYFLT = System.Single;
#endif

namespace Csound.Unity
{
    /// <summary>
    /// CsoundUnityChild is a component that can output AudioChannels found in the csd of the associated CsoundUnity gameObject
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public partial class CsoundUnityChild : MonoBehaviour
    {
        #region PUBLIC_FIELDS

        /// <summary>
        /// The gameObject with the CsoundUnity component to load Audio Channels from
        /// </summary>
        [Tooltip("The gameObject with the CsoundUnity component to load Audio Channels from")]
        [SerializeField]
        public GameObject csoundUnityGameObject;

        /// <summary>How many output channels a <see cref="CsoundUnityChild"/> reads from its parent.</summary>
        public enum AudioChannels
        {
            /// <summary>One channel, which reaches every speaker, like a mono orchestra does.</summary>
            MONO = 1,
            /// <summary>Two channels, sent to the first two outputs as they are.</summary>
            STEREO = 2/*, QUAD?, FIVE_PLUS_ONE???*/
        }

        /// <summary>
        /// Defines if this CsoundUnityChild will use one (MONO) or two (STEREO) channels.
        /// MONO reaches every output channel, the way a mono orchestra does on the parent; STEREO
        /// maps its two channels to the first two outputs and leaves the rest silent.
        /// </summary>
        [Tooltip("Audio Output settings")]
        public AudioChannels AudioChannelsSetting = AudioChannels.MONO;

        /// <summary>
        /// Ramps the output up from silence over this many seconds when the component starts
        /// producing, masking the transient of joining a parent that is already running.
        /// <b>0 disables it</b>, which is the default: the component starts at full level.
        /// <para>
        /// In seconds rather than samples so it means the same thing at any output sample rate.
        /// Applies from the next start.
        /// </para>
        /// </summary>
        [Tooltip("Seconds to ramp the output up from silence on start, masking the transient of " +
                 "joining a parent that is already running. 0 (the default) starts at full level.")]
        [Min(0f)]
        public float fadeInSeconds = 0f;

        /// <summary>
        /// An array containing the selected audiochannel indexes by channel: MONO = 0, STEREO = 1
        /// </summary>
        [SerializeField, HideInInspector]
        public int[] selectedAudioChannelIndexByChannel;

        /// <summary>
        /// A list to hold available audioChannels names
        /// </summary>
        [SerializeField, HideInInspector]
        public List<string> availableAudioChannels;

        /// <summary>
        /// A list to hold the current audio buffer data for each channel.
        /// <para>
        /// These are this instance's own buffers, refilled from the parent's published snapshots
        /// once per audio block — not references into the parent's live working arrays.
        /// </para>
        /// </summary>
        [SerializeField]
        public List<MYFLT[]> namedAudioChannelData = new List<MYFLT[]>();

        /// <summary>
        /// Publish every finished DSP block to <see cref="OutputBuffer"/>, where the main thread
        /// can read it. The inspector's Audio Monitor and any visualiser need it, and it costs one
        /// copy per block, so it stays off until something asks for it. The parent component has
        /// the same switch, with the same default.
        /// </summary>
        [HideInInspector] public bool updateOutputBuffer = false;

        /// <summary>Latest complete block of the child output after gain and startup fade.
        /// Read once on the main thread to obtain matching samples and format. The block is
        /// invalid while capture is off or awaiting data. Slow readers can skip blocks.
        /// <para>
        /// This is what a visualiser wants. <see cref="namedAudioChannelData"/> holds the parent's
        /// channel data for the same block, per channel and still in Csound units, so a csd that
        /// leaves 0dbfs at its 32768 default fills it with values three orders of magnitude outside
        /// what a ±1 view can draw. It is also written on the audio thread with no synchronisation,
        /// so a main-thread reader can catch it half rewritten.
        /// </para>
        /// </summary>
        public AudioOutputBlock OutputBlock => _outputCache.Get(_outputPublisher, updateOutputBuffer);

        /// <summary>Borrowed interleaved samples from <see cref="OutputBlock"/>, or an empty array.
        /// Read on the main thread. Copy before modifying or retaining across reads.</summary>
        public float[] OutputBuffer => OutputBlock.Samples ?? System.Array.Empty<float>();

        /// <summary>Channel count of the block <see cref="OutputBlock"/> or <see cref="OutputBuffer"/>
        /// handed back last, or one before the first of them is read. This is the AudioSource's
        /// output channel count, which is not <see cref="AudioChannelsSetting"/>: a MONO component
        /// still puts out stereo, the same signal on both. Reading this takes no new block, so
        /// samples read just before it still describe the same one.</summary>
        public int OutputChannels => System.Math.Max(1, _outputCache.Current.Channels);

        /// <summary>The publisher's version of the block <see cref="OutputBlock"/> handed back
        /// last, for a reader that keeps a history and needs to know what it missed.</summary>
        internal int OutputVersion => _outputCache.Version;

        #endregion PUBLIC_FIELDS

        #region PRIVATE_FIELDS

        [SerializeField, HideInInspector]
        int bufferSize;
        int numBuffers;
        private MYFLT zerodbfs;
        private AudioSource audioSource;
        private volatile CsoundUnity csoundUnity;
        private volatile string[] _availableChannelsSnapshot = System.Array.Empty<string>();
        private volatile bool _destroyed;
        private bool _started;

        /// <summary>
        /// Per-channel copies of the parent's published snapshots, and the read cursors into them.
        /// <para>
        /// This component runs on its own AudioSource, so its <c>OnAudioFilterRead</c> is a
        /// different callback from the parent's, with no ordering defined between the two.
        /// Reading the parent's live arrays directly therefore meant sometimes seeing a block
        /// that was only half written — and, with no memory barrier, a torn <c>MYFLT</c> on
        /// 32-bit ARM. Both are audible as clicks. It also meant that a parent which stopped
        /// updating those arrays (muted, paused, or finished) left this component repeating its
        /// last block for ever, rather than falling silent.
        /// </para>
        /// </summary>
        private float[][] _channelSnapshots = System.Array.Empty<float[]>();
        private int[] _channelCursors = System.Array.Empty<int>();
        private int[] _channelStaleCounts = System.Array.Empty<int>();

        /// <summary>
        /// The channel names this block reads, resolved from the inspector's indexes. Kept in an
        /// array that is reused rather than rebuilt, because it is filled on the audio thread.
        /// </summary>
        private string[] _channelNames = System.Array.Empty<string>();

        /// <summary>
        /// Consecutive blocks a channel may reuse its snapshot before being treated as silent.
        /// One miss is normal — the parent publishes once per DSP buffer and the two callbacks
        /// are not ordered — so the tolerance only has to catch a parent that has stopped
        /// publishing altogether.
        /// </summary>
        internal const int MaxStaleBlocks = 2;

        /// <summary>
        /// Publisher backing <see cref="OutputBuffer"/>. Both audio paths hand it the block they
        /// just played, so a monitor sees the same thing whichever path is driving the component.
        /// </summary>
        private readonly CsoundSharedBuffer _outputPublisher = new CsoundSharedBuffer();

        /// <summary>
        /// Interleaving scratch for <see cref="_outputPublisher"/>. Audio thread only. Grows on
        /// the first block and whenever the block size changes, never in steady state.
        /// </summary>
        private float[] _publishScratch = System.Array.Empty<float>();

        /// <summary>Main-thread copy handed out by <see cref="OutputBuffer"/>, and its cursor.</summary>
        private readonly OutputBlockCache _outputCache = new OutputBlockCache();

        /// <summary>
        /// Output frames elapsed since this component started producing, counted by the
        /// OnAudioFilterRead path. The IAudioGenerator path keeps its own inside its realtime
        /// struct, which is created and thrown away with the generator.
        /// </summary>
        private int _startupFadeIndex;

        /// <summary>
        /// Output sample rate, read once on the main thread so <see cref="StartupFadeFrames"/>
        /// stays plain arithmetic — the audio thread must not call into Unity for it.
        /// </summary>
        private int _outputSampleRate = 48000;

        #endregion PRIVATE_FIELDS

        #region Unity Messages

        /// <summary>
        /// Sets up the AudioSource the way a Child usually wants it, once, when the component
        /// is first added. Unity calls this in the editor only.
        /// <para>
        /// Once, and not in <c>Awake</c> on every play: forcing them each time makes the inspector
        /// lie, turning a source set to 2D back into 3D with no explanation. A Child exposes a named
        /// channel as a Unity output — spatialising it is one thing you may want to do with it, not
        /// what it is.
        /// </para>
        /// </summary>
        private void Reset() => ApplyDefaultAudioSourceSettings();

        /// <summary>
        /// Applies the 3D defaults. Called from <see cref="Reset"/> for a Child added in the
        /// inspector and from <see cref="Init"/> for one created by script — <c>Reset</c> is an
        /// editor-only message and never runs for <c>AddComponent</c>, which is how the
        /// Partikkel sample and most runtime code build their children.
        /// <para>
        /// Set the AudioSource after these calls to override them; nothing overwrites it later.
        /// </para>
        /// </summary>
        private void ApplyDefaultAudioSourceSettings()
        {
            var source = GetComponent<AudioSource>();
            if (!source) return;

            source.velocityUpdateMode    = AudioVelocityUpdateMode.Fixed;
            source.spatialBlend          = 1.0f;
            source.spatializePostEffects = true;
        }

        /// <summary>
        /// Rebuilds <see cref="namedAudioChannelData"/> to hold exactly one buffer per channel of
        /// the current <see cref="AudioChannelsSetting"/>.
        /// <para>
        /// Always a rebuild, never an append. Both entry points can run on the same instance:
        /// <c>AddComponent</c> runs <see cref="Awake"/> before the caller has had a chance to
        /// configure anything, so a script-created Child is always populated once as MONO and then
        /// again by <see cref="Init"/>. Appending there left the list one or two entries too long —
        /// harmless, since only the first <c>(int)AudioChannelsSetting</c> are ever read, but a
        /// list whose length does not mean what it looks like it means.
        /// </para>
        /// <para>
        /// It also re-allocates rather than reusing: a serialised entry may carry a stale size from
        /// a session with a different DSP buffer, or be null/empty after a fresh package import.
        /// </para>
        /// </summary>
        private void RebuildNamedAudioChannelData()
        {
            // Init can be reached before Awake — AddComponent on an inactive GameObject defers
            // Awake until activation — so the size may not have been fetched yet.
            if (bufferSize <= 0)
                AudioSettings.GetDSPBufferSize(out bufferSize, out numBuffers);

            namedAudioChannelData.Clear();
            for (var chan = 0; chan < (int)AudioChannelsSetting; chan++)
                namedAudioChannelData.Add(new MYFLT[bufferSize]);
        }

        private void Awake()
        {
            _destroyed = false;
            if (csoundUnityGameObject)
            {
                csoundUnity = csoundUnityGameObject.GetComponent<CsoundUnity>();
                if (csoundUnity)
                    csoundUnity.RequestAudioChannelSnapshots();
                else
                    Debug.LogError("CsoundUnity was not found?");
            }

            AudioSettings.GetDSPBufferSize(out bufferSize, out numBuffers);
            _outputSampleRate = AudioSettings.outputSampleRate;

            audioSource = GetComponent<AudioSource>();
            if (!audioSource)
                Debug.LogError("AudioSource was not found?");

            // FIX SPATIALIZATION ISSUES: requires a dummy clip so FMOD creates an audio DSP node
            if (audioSource.clip == null)
            {
                CreateCarrierClip();
                audioSource.loop = true;
                audioSource.Play();

                // Ours, so ours to silence. A clip the user assigned is left alone — see
                // SilenceIfCarrier.
                _usingCarrierClip = true;
            }

            // The carrier clip does not survive an audio reconfiguration, and without it FMOD builds no
            // DSP node for this AudioSource, so nothing of this child is heard again. -= first so a
            // second Awake on the same instance cannot subscribe twice.
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;

            RebuildNamedAudioChannelData();

            if (selectedAudioChannelIndexByChannel == null) selectedAudioChannelIndexByChannel = new int[2];
        }

        /// <summary>
        /// Re-arms the start fade, so a component switched back on ramps in the way a fresh start
        /// does, and resumes the carrier the matching OnDisable paused. The IAudioGenerator path gets
        /// the fade for free: its counter lives in the realtime struct, which is rebuilt with the
        /// generator.
        /// </summary>
        private void OnEnable()
        {
            _startupFadeIndex = 0;
            SetCarrierPaused(false);
#if UNITY_6000_0_OR_NEWER
            OnEnableGenerator();
#endif
        }

        void Start()
        {
            _started = true;
            if (csoundUnity)
            {
                SubscribeParentInitialized(csoundUnity);
                SyncFromParent();
            }
#if UNITY_6000_0_OR_NEWER
            OnStartGenerator();
#endif
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
#if UNITY_6000_0_OR_NEWER
            // When IAudioGenerator path is active, audio is produced by CsoundChildRealtime.
            // Skip the classic multiplication loop so we don't double-process.
            if (_childUsingIAudioGenerator) return;
#endif
            var parent = csoundUnity;
            if (_destroyed || ReferenceEquals(parent, null))
            {
                // The parent is gone — destroyed, or never wired up. Nothing will write this block,
                // so the carrier underneath it must not be passed through.
                ClearOutput();
                SilenceIfCarrier(data);
                return;
            }

            ProcessBlock(data, channels, parent);
        }

#if UNITY_6000_0_OR_NEWER
        private void OnApplicationQuit()
        {
            // Clear the generator BEFORE FMOD starts tearing down its DSP graph.
            // OnDisable/OnDestroy fire too late (after FMOD system objects are freed),
            // which causes a null-pointer crash inside flushDSPConnectionRequests.
            if (_childUsingIAudioGenerator && audioSource != null)
                audioSource.generator = null;

            _quitting = true;
        }

#endif

        /// <summary>
        /// Pauses the carrier, and on Unity 6 clears the generator.
        /// <para>
        /// Outside the Unity 6 guard the generator teardown needs, the way <c>OnDestroy</c> already is:
        /// the carrier is created on every version, so it has to be paused on every version. Before
        /// this, disabling a child left its all-ones clip looping on the output — see
        /// <see cref="SetCarrierPaused"/>.
        /// </para>
        /// </summary>
        private void OnDisable()
        {
            _outputPublisher.Clear();
            SetCarrierPaused(true);
#if UNITY_6000_0_OR_NEWER
            OnDisableGenerator();
#endif
        }

        private void OnDestroy()
        {
            _destroyed = true;
            // Outside the Unity 6 guard the other two messages sit in: the subscription is made on
            // every version, so it has to be dropped on every version.
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
            if (csoundUnity != null)
                csoundUnity.OnCsoundInitialized -= OnParentCsoundInitialized;
#if UNITY_6000_0_OR_NEWER
            OnDestroyGenerator();
#endif
        }

        #endregion Unity Messages

        #region Public API

        /// <summary>
        /// Initializes this CsoundUnityChild instance setting the CsoundUnity reference and the audioChannels settings.
        /// </summary>
        /// <param name="csound">The parent instance to read the audio channels from.</param>
        /// <param name="audioChannels">Whether to read one channel or two.</param>
        public void Init(CsoundUnity csound, AudioChannels audioChannels = AudioChannels.MONO)
        {
            AudioChannelsSetting = audioChannels;

            ApplyDefaultAudioSourceSettings();

            RebuildNamedAudioChannelData();

            if (csoundUnity != null)
                csoundUnity.OnCsoundInitialized -= OnParentCsoundInitialized;

            this.csoundUnity = csound;
            csound.RequestAudioChannelSnapshots();
            this.csoundUnityGameObject = csound.gameObject;
            this.selectedAudioChannelIndexByChannel = new int[2];
            SubscribeParentInitialized(csound);
            SyncFromParent();
#if UNITY_6000_0_OR_NEWER
            OnAudioChannelSelectionChanged();
#endif
        }

        /// <summary>
        /// Used after Init(), sets the audioChannel index from the CsoundUnity.availableAudioChannels for each channel
        /// </summary>
        /// <param name="channel">The channel this setting refers to: 0 = LEFT, 1 = RIGHT</param>
        /// <param name="audioChannel">The CsoundUnity audioChannel index in the CsoundUnity.availableAudioChannels list</param>
        public void SetAudioChannel(int channel, int audioChannel)
        {
            if (selectedAudioChannelIndexByChannel == null)
                selectedAudioChannelIndexByChannel = new int[2];
            if (channel < 0 || channel >= selectedAudioChannelIndexByChannel.Length) return;

            selectedAudioChannelIndexByChannel[channel] = audioChannel;
#if UNITY_6000_0_OR_NEWER
            OnAudioChannelSelectionChanged();
#endif
        }

#if UNITY_EDITOR
        /// <summary>Creates a GameObject with a <see cref="CsoundUnityChild"/> on it, from the
        /// GameObject menu. Editor only.</summary>
        /// <param name="menuCommand">The menu context, which gives the object to parent to.</param>
        [MenuItem("GameObject/CsoundUnity/CsoundUnity Child", false, 2001)]
        static public void CreateCsoundUnityObject(MenuCommand menuCommand)
        {
            var go = new GameObject();
            go.AddComponent(typeof(CsoundUnityChild));
            go.name = "CsoundUnityChild";
            Selection.activeObject = go;
        }
#endif

        #endregion Public API

        #region Private Helpers

#if UNITY_6000_0_OR_NEWER
        /// <summary>Set to true by CsoundUnityChild.Generator.cs when IAudioGenerator path is active.</summary>
        private volatile bool _childUsingIAudioGenerator;

        partial void OnStartGenerator();
        partial void OnEnableGenerator();
        partial void OnDisableGenerator();
        partial void OnDestroyGenerator();
        partial void OnParentInitializedGenerator();
        partial void OnAudioChannelSelectionChanged();
#endif

        /// <summary>
        /// Set to true in OnApplicationQuit so teardown skips FMOD DSP calls. Declared outside the
        /// Unity 6 guard, unlike its only writer: the dummy-clip rebuild reads it on every version, and
        /// below Unity 6 — where there is no OnApplicationQuit here — it simply stays false.
        /// </summary>
        private volatile bool _quitting;

        private void SubscribeParentInitialized(CsoundUnity parent)
        {
            if (parent == null) return;
            parent.OnCsoundInitialized -= OnParentCsoundInitialized;
            parent.OnCsoundInitialized += OnParentCsoundInitialized;
        }

        private void OnParentCsoundInitialized()
        {
            SyncFromParent();
#if UNITY_6000_0_OR_NEWER
            OnParentInitializedGenerator();
#endif
        }

        /// <summary>
        /// Copies the parent's <c>0dbfs</c> and <c>availableAudioChannels</c> into local state and
        /// publishes an immutable array snapshot for the audio thread so it never aliases or races
        /// the parent's mutable <see cref="List{T}"/>.
        /// </summary>
        private void SyncFromParent()
        {
            var parent = csoundUnity;
            if (!parent) return;

            zerodbfs = parent.Get0dbfs();

            var parentChannels = parent.availableAudioChannels;
            if (parentChannels != null)
            {
                // Copy rather than alias: the parent's audio thread mutates its own list in
                // UpdateAvailableAudioChannels().
                var copy = new List<string>(parentChannels);
                availableAudioChannels    = copy;
                _availableChannelsSnapshot = copy.ToArray();
            }
        }

        /// <summary>
        /// True while the application is shutting down, whether or not <c>OnApplicationQuit</c>
        /// reached this component — Unity does not send it to a component on an inactive GameObject,
        /// and on those <c>_quitting</c> alone stays false right through FMOD's teardown. Mirrors
        /// <c>CsoundUnity.IsShuttingDown</c>, and the static half comes from there.
        /// </summary>
        private bool IsShuttingDown => _quitting || CsoundUnity.ApplicationIsQuitting;

        /// <summary>
        /// Copies the blocks this component is about to play into
        /// <see cref="namedAudioChannelData"/>, which is public API and keeps holding the parent's
        /// channel data as it always has — Csound units, before this component normalises it.
        /// <para>
        /// Called from the audio thread by <b>both</b> paths — <see cref="ProcessBlock"/> and
        /// <c>CsoundChildGeneratorInstance.Process</c>. Anything an observer is meant to see has
        /// to go through here and through <see cref="PublishOutput"/>, or it works on one path and
        /// silently does nothing on the other: the inspector monitor drew nothing at all under
        /// IAudioGenerator for exactly that reason, because this lived inside
        /// <c>ProcessBlock</c>, which that path never runs.
        /// </para>
        /// </summary>
        /// <param name="snapshots">Per-channel blocks, indexed by output channel.</param>
        /// <param name="channelCount">Channels to take from <paramref name="snapshots"/>.</param>
        /// <param name="frames">
        /// Samples per channel actually published this block. Passed in rather than taken from the
        /// arrays: a snapshot array is grown to fit, never shrunk, so after the DSP buffer size
        /// drops its tail still holds the previous block and <c>Length</c> would over-report.
        /// </param>
        internal void SyncNamedAudioChannelData(float[][] snapshots, int channelCount, int frames)
        {
            if (snapshots == null || frames <= 0) return;
            if (channelCount <= 0 || channelCount > snapshots.Length) return;

            for (var ch = 0; ch < channelCount; ch++)
            {
                var snap = snapshots[ch];
                if (snap == null) continue;
                if (ch >= namedAudioChannelData.Count || namedAudioChannelData[ch] == null) continue;

                var dst = namedAudioChannelData[ch];
                var n = System.Math.Min(System.Math.Min(frames, snap.Length), dst.Length);
                for (var s = 0; s < n; s++) dst[s] = snap[s];
            }
        }

        /// <summary>
        /// Length of the start fade in output frames, or 0 when it is off. Read by both audio
        /// paths, so it is plain arithmetic over the cached sample rate rather than a Unity call,
        /// and it is recomputed per block so toggling the fade takes effect on the next one.
        /// </summary>
        internal int StartupFadeFrames =>
            fadeInSeconds > 0f ? (int)(fadeInSeconds * _outputSampleRate) : 0;

        /// <summary>
        /// The fade multiplier for the next output frame, advancing the ramp. OnAudioFilterRead
        /// side only — the IAudioGenerator path runs the same ramp over its own counter.
        /// </summary>
        private float NextStartupFade()
            => AudioPathShared.NextFade(StartupFadeFrames, ref _startupFadeIndex);

        /// <summary>
        /// Scratch buffer for a path that has to build its interleaved output before it can
        /// publish it. Grows on demand and is reused, so it allocates on the first block and on a
        /// block size change, never in steady state. Audio thread only.
        /// </summary>
        internal float[] GetOutputScratch(int samples)
        {
            if (_publishScratch.Length < samples) _publishScratch = new float[samples];
            return _publishScratch;
        }

        internal void ClearOutput()
        {
            if (_outputPublisher.Length > 0) _outputPublisher.Clear();
        }

        internal bool BeginOutputCapture()
        {
            if (System.Threading.Volatile.Read(ref updateOutputBuffer)) return true;
            ClearOutput();
            return false;
        }

        /// <summary>
        /// Publishes the finished output block for <see cref="OutputBuffer"/>.
        /// <para>
        /// Deliberately the samples the component actually emits, not the channel data it started
        /// from: whatever the path applies on the way out — the 0dbfs normalisation, the mono
        /// gain, the IAudioGenerator startup fade — is already in them. Publishing the source data
        /// instead made the monitor useless on a csd that leaves 0dbfs at its 32768 default, since
        /// the view is drawn in Unity's ±1 range and everything sat pinned at full scale.
        /// </para>
        /// </summary>
        /// <param name="interleaved">Interleaved output samples.</param>
        /// <param name="samples">Total samples to publish (frames × <paramref name="channels"/>).</param>
        /// <param name="channels">Interleaved channel count.</param>
        internal void PublishOutput(float[] interleaved, int samples, int channels)
        {
            if (interleaved == null || samples <= 0 || channels <= 0) return;
            _outputPublisher.Publish(interleaved, samples, channels);
        }

        /// <summary>
        /// Name of the carrier clip we create ourselves (see <c>Awake</c>), the counterpart of
        /// CsoundUnity's. Its own name, not the parent's: the two are told apart by name when deciding
        /// whose clip an AudioSource is playing, so sharing one string would let either stop the
        /// other's.
        /// </summary>
        private const string SpatializerClipName = "CsoundUnityChildSpatializerClip";

        /// <summary>
        /// True when the all-ones carrier clip playing on this AudioSource is the one this
        /// component created in <c>Awake</c>, rather than one the user assigned.
        /// <para>
        /// Written on the main thread in <c>Awake</c>, read on the audio thread, hence volatile.
        /// </para>
        /// </summary>
        private volatile bool _usingCarrierClip;

        /// <summary>
        /// Builds a 32-frame carrier clip of ones at the width of Unity's output. It
        /// carries no audio, it only exists so FMOD gives this AudioSource a DSP node — without one
        /// <c>OnAudioFilterRead</c> is never called here and the child is silent.
        /// </summary>
        private void CreateCarrierClip()
        {
            // As wide as Unity's output, so every channel of the buffer this filter gets reads 1: a
            // narrower carrier leaves zeros in the channels it does not cover, and those zero out the
            // samples written there.
            var clipChannels = AudioPathShared.OutputChannelCount();
            _carrierChannels = clipChannels;
            _spatialBlend    = Mathf.Clamp01(audioSource.spatialBlend);

            audioSource.clip = CarrierClip.Build(SpatializerClipName, clipChannels,
                                                 AudioSettings.outputSampleRate);
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        /// <summary>
        /// Keeps the audio thread's copy of the AudioSource's spatial blend current, for the same
        /// reason CsoundUnity does: projects animate it, and how the carrier has to be read depends
        /// on it.
        /// </summary>
        private void Update()
        {
            if (audioSource != null) _spatialBlend = Mathf.Clamp01(audioSource.spatialBlend);
        }
#endif

        /// <summary>
        /// The carrier's channel count and the AudioSource's spatial blend, kept here for the audio
        /// thread: the filter needs both to read the carrier as the gain vector it is.
        /// </summary>
        private volatile int   _carrierChannels;
        private volatile float _spatialBlend;

        /// <summary>
        /// How far this component's AudioSource is spatialized, as the audio thread may read it. The
        /// IAudioGenerator path needs it to know what a MONO bed costs there.
        /// </summary>
        internal float SpatialBlend => _spatialBlend;

        /// <summary>
        /// Rebuilds the dummy clip after an audio reconfiguration, for the reason spelled out on
        /// CsoundUnity's own handler: a reset invalidates clips built with
        /// <c>AudioClip.Create</c>, and re-playing one is refused for good — it has to be built again,
        /// a frame later, once the audio system has finished reconfiguring.
        /// </summary>
        private void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            // Not gated on the dummy clip: the block length changed whether or not the clip is ours.
            if (_quitting || !isActiveAndEnabled) return;
            StartCoroutine(ReconfigureAudio());
        }

        /// <summary>
        /// The reconfiguration work, a frame later on the main thread: the new block length, the
        /// buffers sized from the old one, then the carrier clip.
        /// </summary>
        private System.Collections.IEnumerator ReconfigureAudio()
        {
            yield return null;

            if (_quitting) yield break;

            AudioSettings.GetDSPBufferSize(out bufferSize, out numBuffers);
            _outputSampleRate = AudioSettings.outputSampleRate;

            // In place, entry by entry — not RebuildNamedAudioChannelData, which clears the list the
            // audio thread is indexing. Only the references change, the count never does.
            for (var ch = 0; ch < namedAudioChannelData.Count; ch++)
                if (namedAudioChannelData[ch] == null || namedAudioChannelData[ch].Length != bufferSize)
                    namedAudioChannelData[ch] = new MYFLT[bufferSize];

            if (!_usingCarrierClip || audioSource == null) yield break;

            CreateCarrierClip();
            audioSource.loop = true;
            audioSource.Play();
        }

        /// <summary>
        /// Zeroes the block when the clip underneath it is our own carrier.
        /// <para>
        /// <c>ProcessBlock</c> <b>multiplies</b> into the buffer Unity hands it, so the buffer arrives
        /// holding whatever the AudioSource is playing — and that is a 32-sample clip whose every
        /// sample is 1.0, created in <c>Awake</c> so FMOD builds a DSP node. Returning early therefore
        /// does not mean "write nothing", it means "pass the carrier straight through as full-scale
        /// DC". Measured: stopping the parent left a pure DC offset on the output — <c>|dc|/rms</c>
        /// exactly 1.00 — that fell to zero only when both children's AudioSources were stopped.
        /// </para>
        /// <para>
        /// DC is the worst shape for this to take: it is inaudible at a low level while it holds the
        /// speaker cone off centre and eats the headroom every other source then clips against. The
        /// parent does the same for its own carrier, for the same reason.
        /// </para>
        /// </summary>
        private void SilenceIfCarrier(float[] data)
        {
            if (_usingCarrierClip) System.Array.Clear(data, 0, data.Length);
        }

        /// <summary>
        /// Pauses or resumes the carrier along with the component, for the reason
        /// <see cref="SilenceIfCarrier"/> gives: the clip is all 1.0 and <c>ProcessBlock</c> multiplies
        /// into it, so a block nobody writes leaves as full-scale DC. Disabling the component stops
        /// Unity calling the filter, which is the one route the early returns inside it cannot cover.
        /// <para>
        /// Gated on <see cref="_usingCarrierClip"/>, like the silencing is: a clip the user assigned is
        /// theirs. <c>CsoundUnity.ApplicationIsQuitting</c> rather than this component's own
        /// <c>_quitting</c>, which is written on Unity 6 only, only when <c>OnApplicationQuit</c>
        /// reaches this GameObject, and never cleared again.
        /// </para>
        /// </summary>
        private void SetCarrierPaused(bool paused)
        {
            if (!audioSource || !_usingCarrierClip || IsShuttingDown) return;

            if (paused)
            {
                // Zero first, then pause; on the way back, unpause first, then refill. Both orderings
                // are picked so that whatever slips out in between is silence rather than DC.
                FillCarrier(0f);
                audioSource.Pause();
            }
            else
            {
                audioSource.UnPause();
                FillCarrier(1f);
            }
        }

        /// <summary>
        /// 1 to make the carrier the multiplicand this component's filter needs, 0 to make it silence.
        /// Why zeroing rather than pausing: <see cref="CarrierClip.Fill"/>.
        /// </summary>
        private void FillCarrier(float value) => CarrierClip.Fill(audioSource.clip, value);

        /// <summary>
        /// Pulls one complete published block per channel from the parent, into
        /// <paramref name="snapshots"/>, and answers the longest block any channel had.
        /// <para>
        /// Never reads the parent's live arrays: those are written sample by sample on the parent's
        /// own audio callback, which is not ordered against the caller's. A channel that has nothing
        /// to give — no name, no publisher, an empty block — is marked stale rather than zeroed, so
        /// the caller can tell "nothing new this block", which is normal, from "the parent has
        /// stopped", which is not: <see cref="MaxStaleBlocks"/> is where one becomes the other.
        /// </para>
        /// <para>
        /// Shared by this component's two audio paths, which hold the same state in different places:
        /// fields here, the registry entry there.
        /// </para>
        /// </summary>
        internal static int PullPublishedChannels(CsoundUnity parent, string[] names,
                                                  float[][] snapshots, int[] cursors, int[] staleCounts)
        {
            var publishedFrames = 0;

            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                var publisher = string.IsNullOrWhiteSpace(name) ? null : parent.GetPublishedAudioChannel(name);
                var wanted = publisher?.Length ?? 0;
                if (wanted <= 0)
                {
                    staleCounts[i] = MaxStaleBlocks + 1;
                    continue;
                }

                // Longest valid block across the channels — what gets handed to observers.
                if (wanted > publishedFrames) publishedFrames = wanted;

                var snapshot = snapshots[i];
                if (snapshot == null || snapshot.Length < wanted)
                {
                    snapshot = new float[wanted];
                    snapshots[i] = snapshot;
                }

                // Zero means nothing new since the last block: reuse what we hold, unless the parent
                // has clearly stopped publishing, in which case go silent rather than loop its last
                // block.
                if (publisher.Read(snapshot, wanted, ref cursors[i]) > 0) staleCounts[i] = 0;
                else staleCounts[i]++;
            }

            return publishedFrames;
        }

        void ProcessBlock(float[] samples, int numChannels, CsoundUnity parent)
        {
            var capture = BeginOutputCapture();
            var channelsSnapshot = _availableChannelsSnapshot;
            if (channelsSnapshot == null || channelsSnapshot.Length < 1 || !parent.IsInitialized)
            {
                ClearOutput();
                SilenceIfCarrier(samples);
                return;
            }

            // 0dbfs not yet known — wait for OnParentCsoundInitialized.
            var z = zerodbfs;
            if (z <= 0)
            {
                ClearOutput();
                SilenceIfCarrier(samples);
                return;
            }
            var inv0dbfs = (float)(1.0 / z);

            var channelCount = (int)AudioChannelsSetting;
            if (_channelSnapshots.Length != channelCount)
            {
                _channelSnapshots   = new float[channelCount][];
                _channelCursors     = new int[channelCount];
                _channelStaleCounts = new int[channelCount];
                _channelNames       = new string[channelCount];
            }

            // The names this block reads, resolved into an array the pull can take. Out of bounds is
            // left as no name, which the pull treats as a channel with nothing to give: the indexes
            // come from the inspector and can outlive the list they point into.
            for (var i = 0; i < channelCount; i++)
            {
                var idx = selectedAudioChannelIndexByChannel != null
                          && i < selectedAudioChannelIndexByChannel.Length
                    ? selectedAudioChannelIndexByChannel[i]
                    : -1;
                _channelNames[i] = idx >= 0 && idx < channelsSnapshot.Length
                    ? channelsSnapshot[idx]
                    : null;
            }

            var publishedFrames = PullPublishedChannels(
                parent, _channelNames, _channelSnapshots, _channelCursors, _channelStaleCounts);

            SyncNamedAudioChannelData(_channelSnapshots, channelCount, publishedFrames);

            var blend        = _spatialBlend;
            var invBlendNorm = AudioPathShared.BlendInvNorm(blend, _carrierChannels);
            var mono         = channelCount == 1;
            var monoSnapshot = mono && _channelStaleCounts[0] <= MaxStaleBlocks
                ? _channelSnapshots[0]
                : null;
            for (int i = 0, sampleIndex = 0; i < samples.Length; i += numChannels, sampleIndex++)
            {
                // Once per frame, not per sample: the ramp is in frames, and calling it per
                // sample would run it numChannels times too fast.
                var fade = NextStartupFade();

                // This component as one signal, for a spatialized instance: its channels summed, the
                // same way the parent sums the orchestra's. Once per frame, and only when asked for.
                if (mono)
                {
                    var bed = monoSnapshot != null && sampleIndex < monoSnapshot.Length
                        ? monoSnapshot[sampleIndex] * inv0dbfs
                        : 0f;
                    // Keep the signed-zero behavior of summing from silence.
                    var mix = blend > 0f ? 0f + bed : 0f;
                    var gain = AudioPathShared.BlendOutputPrecomputed(bed, mix, blend, invBlendNorm) * fade;

                    for (var ch = 0; ch < numChannels; ch++)
                        samples[i + ch] *= gain;
                    continue;
                }

                var spatialMix = 0f;
                if (blend > 0f)
                {
                    for (var c = 0; c < channelCount; c++)
                    {
                        var snap = _channelSnapshots[c];
                        if (snap == null || _channelStaleCounts[c] > MaxStaleBlocks
                            || sampleIndex >= snap.Length) continue;
                        spatialMix += snap[sampleIndex] * inv0dbfs;
                    }
                }

                for (uint channel = 0; channel < numChannels; channel++)
                {
                    // Channel per speaker, the rule the parent follows: a MONO component is one
                    // signal and reaches every speaker, a STEREO one maps one to one and leaves the
                    // speakers past its second silent.
                    var source = AudioPathShared.BedChannel((int)channel, channelCount);

                    var bed = 0f;
                    if (source >= 0)
                    {
                        var snapshot = _channelSnapshots[source];
                        if (snapshot != null && _channelStaleCounts[source] <= MaxStaleBlocks
                            && sampleIndex < snapshot.Length)
                            bed = snapshot[sampleIndex] * inv0dbfs;
                    }

                    samples[i + channel] *=
                        AudioPathShared.BlendOutputPrecomputed(bed, spatialMix, blend, invBlendNorm) * fade;
                }
            }

            // The finished block, straight from the buffer we just wrote — no second copy of the
            // scaling to drift out of step with this one.
            if (capture) PublishOutput(samples, samples.Length, numChannels);
        }

        #endregion Private Helpers
    }
}
#endif