// SPDX-License-Identifier: MIT

using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using Csound.Unity.Utilities.MonoBehaviours;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Shared 3D pool for travelling spell voices (<c>instr 11</c> of <c>SpellRouting.csd</c>,
    /// channels <c>flight_1..flight_8</c>) with physical <see cref="CsoundUnityDoppler"/> delay.
    /// <para>
    /// A flight source follows its orb before the Doppler component measures motion. It holds
    /// the landing position for the gate fade, even when the orb is immediately reused.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class SpellFlightVoices : MonoBehaviour
    {
        private const double GateReleaseHoldSeconds = 0.12;
        private const double WarnCooldownSeconds = 1.5;
        // The orchestra's note outlasts the travel time by this much, so the gate has somewhere to
        // fade. Past it the slot sounds nothing at all.
        private const double FlightTailSeconds = 0.3;

        [Tooltip("Shared SpellRouting.csd bus publishing flight_1..flight_8.")]
        [SerializeField] private CsoundUnity _bus;

        [Tooltip("Number of reusable 3D Doppler flight emitters in this pool (up to 8).")]
        [SerializeField, Range(1, 8)] private int _emitterCount = 8;

        [Tooltip("What to do when all flight slots are busy.")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("AudioSource minDistance (m) for 3D travelling spells.")]
        [SerializeField, Min(0.5f)] private float _minDistance = 8f;

        [Tooltip("The distance at which a travelling spell has faded out.")]
        [SerializeField] private float _spatialRange = 160f;

        [Tooltip("Listener reference used when StealFarthest is active. Falls back to Camera.main / AudioListener.")]
        [SerializeField] private Transform _listener;

        private readonly StringBuilder _score = new StringBuilder(128);
        private Transform _resolvedListener;
        private Transform[] _emitterTransforms;
        private CsoundUnityDoppler[] _dopplers;
        private Transform[] _owners;
        private double[] _freeAt;
        private double[] _returnToPoolAt;
        private string[] _gates;
        private string[] _sequenceChannels;
        private int[] _sequences;
        private double _nextWarnTime;

        /// <summary>Number of 3D sources allocated by this pool.</summary>
        public int EmitterCount => _emitterTransforms != null ? _emitterTransforms.Length : 0;
        /// <summary>Wait for the host and its pooled 3D sources to be ready before requesting a sound.</summary>
        public bool IsReady { get; private set; }
        /// <summary>Occupied slots, including sounds that Unity may have virtualised.</summary>
        public int ActiveEmitters { get; private set; }
        /// <summary>Number of times the pool reused a busy slot for a new flight.</summary>
        public int StolenFlights { get; private set; }
        /// <summary>Number of flight requests rejected for lack of a slot.</summary>
        public int DroppedFlights { get; private set; }

        /// <summary>Controls how the pool handles a request when all slots are occupied.</summary>
        public PoolFullPolicy FullPolicy
        {
            get => _poolFullPolicy;
            set => _poolFullPolicy = value;
        }

        /// <summary>Silences flights while Doppler and voice allocation continue. Launches stay audible. Call once the pool is ready.</summary>
        public void SetFlightMuted(bool muted)
        {
            if (IsReady && _bus) _bus.SetChannel("flightMute", muted ? 1f : 0f);
        }

        private IEnumerator Start()
        {
            if (_bus == null) _bus = GetComponent<CsoundUnity>();
            if (_bus == null)
            {
                Debug.LogError("SpellFlightVoices needs a CsoundUnity running SpellRouting.csd, on this GameObject or assigned to Bus.", this);
                yield break;
            }

            while (!_bus.IsInitialized || !_bus.HasCompiled) yield return null;

            var csdSlots = (int)System.Math.Round((double)_bus.GetChannel("flightSlots"));
            var availableCount = 0;
            while (_bus.availableAudioChannels.IndexOf("flight_" + (availableCount + 1)) >= 0)
                availableCount++;
            if (csdSlots > 0) availableCount = System.Math.Min(availableCount, csdSlots);
            if (availableCount == 0)
            {
                Debug.LogError("SpellFlightVoices: SpellRouting.csd publishes no flight_1..flight_N channels.", this);
                yield break;
            }

            _emitterCount = Mathf.Clamp(_emitterCount, 1, availableCount);
            PooledEmitter.PrepareOutput(_bus, "flight_", _emitterCount, instrument: 101);
            _emitterTransforms = new Transform[_emitterCount];
            _dopplers = new CsoundUnityDoppler[_emitterCount];
            _owners = new Transform[_emitterCount];
            _freeAt = new double[_emitterCount];
            _returnToPoolAt = new double[_emitterCount];
            _gates = new string[_emitterCount];
            _sequenceChannels = new string[_emitterCount];
            _sequences = new int[_emitterCount];

            for (var i = 0; i < _emitterCount; i++)
            {
                var channel = "flight_" + (i + 1);
                var index = _bus.availableAudioChannels.IndexOf(channel);

                var emitter = new GameObject("Flight Emitter " + (i + 1));
                emitter.transform.SetParent(transform, false);
                PooledEmitter.Connect(emitter, _bus, index, _minDistance, _spatialRange);
                var doppler = emitter.AddComponent<CsoundUnityDoppler>();
                doppler.Bind(_bus, channel);

                _emitterTransforms[i] = emitter.transform;
                _dopplers[i] = doppler;
                _gates[i] = channel + "Active";
                _sequenceChannels[i] = channel + "Seq";
                _bus.SetChannel(_gates[i], 0);
            }

            IsReady = true;
        }

        /// <summary>
        /// Leases a 3D Doppler flight emitter that follows <paramref name="orb"/>.
        /// Returns <c>false</c> (with throttled warning) when full under <see cref="PoolFullPolicy.DropAndWarn"/>.
        /// </summary>
        public bool Lend(Transform orb, float colour, double seconds) => Lend(orb, colour, seconds, null);

        /// <summary>
        /// Captures the caster's aura at launch. Later changes to the caster or its bed gain
        /// leave the in-flight voice untouched. A null profile uses the colour-only voice.
        /// </summary>
        public bool Lend(Transform orb, float colour, double seconds, AuraBedSettings? aura)
        {
            if (!IsReady || orb == null) return false;

            var now = PooledEmitter.Now;
            var slot = Allocate(now);
            if (slot < 0)
            {
                DroppedFlights++;
                WarnPoolFull();
                return false;
            }

            _owners[slot] = orb;
            _freeAt[slot] = now + seconds + FlightTailSeconds;
            _returnToPoolAt[slot] = 0;

            var tr = _emitterTransforms[slot];
            if (tr != null)
            {
                PooledEmitter.Follow(tr, orb);
                // The orchestra reads the delay at note start, a frame before the emitter's own
                // Update would publish it from the position it has just been given.
                if (_dopplers[slot] != null) _dopplers[slot].Publish();
            }

            _sequences[slot] = _sequences[slot] % 0xFFFFFF + 1;
            _bus.SetChannel(_sequenceChannels[slot], _sequences[slot]);
            _bus.SetChannel(_gates[slot], 1);
            _score.Clear();
            _score.Append("i 11 0 ").Append((seconds + FlightTailSeconds).ToString("0.###", CultureInfo.InvariantCulture));
            _score.Append(' ').Append(slot + 1);
            AppendField(Mathf.Clamp01(colour));
            _score.Append(' ').Append(_sequences[slot]);
            if (aura.HasValue)
            {
                var voice = aura.Value;
                _score.Append(' ').Append(voice.element);
                AppendField(voice.pitch);
                AppendField(voice.brightness);
                AppendField(voice.turbulence);
                AppendField(voice.detail);
                AppendField(voice.whistle);
                AppendField(voice.intensity);
            }
            _bus.SendScoreEvent(_score.ToString());
            return true;
        }

        private void AppendField(float value) =>
            _score.Append(' ').Append(value.ToString("0.####", CultureInfo.InvariantCulture));

        /// <summary>Detaches the flight emitter from <paramref name="orb"/> on impact and fades its gate cleanly.</summary>
        public void Return(Transform orb)
        {
            if (!IsReady || orb == null) return;
            for (var i = 0; i < _emitterCount; i++)
                if (_owners[i] == orb) Release(i);
        }

        private void Release(int slot)
        {
            PooledEmitter.Follow(_emitterTransforms[slot], _owners[slot]);
            _owners[slot] = null;
            _freeAt[slot] = 0;
            _returnToPoolAt[slot] = PooledEmitter.Now + GateReleaseHoldSeconds;
            _bus.SetChannel(_gates[slot], 0);
        }

        /// <remarks>
        /// The deadline is on the audio clock, like the note itself. An orb's own expiry timer runs
        /// on scaled time, so a slowed or stopped game would otherwise keep the slot for good.
        /// </remarks>
        private void ReleaseExpired(double now)
        {
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_owners[i] != null && _freeAt[i] > 0 && now >= _freeAt[i]) Release(i);
            }
        }

        private int Allocate(double now)
        {
            // Lend can run before Update in the same frame, so a slot whose note has ended is
            // reclaimed here too instead of waiting for a Return its owner may never make.
            ReleaseExpired(now);

            for (var i = 0; i < _emitterCount; i++)
                if (_owners[i] == null && _returnToPoolAt[i] <= now) return i;

            for (var i = 0; i < _emitterCount; i++)
                if (_owners[i] == null) return i;

            if (_poolFullPolicy == PoolFullPolicy.DropAndWarn) return -1;

            var listener = ResolveListener();
            var victim = 0;
            var worstDist = float.NegativeInfinity;
            for (var i = 0; i < _emitterCount; i++)
            {
                var pos = _emitterTransforms[i] != null ? _emitterTransforms[i].position : Vector3.zero;
                var distSqr = listener == null ? 0f : (pos - listener.position).sqrMagnitude;
                if (distSqr > worstDist || (Mathf.Approximately(distSqr, worstDist) && _freeAt[i] < _freeAt[victim]))
                {
                    worstDist = distSqr;
                    victim = i;
                }
            }

            StolenFlights++;
            return victim;
        }

        private Transform ResolveListener()
        {
            if (_listener != null) return _listener;
            if (_resolvedListener != null) return _resolvedListener;
            var cam = Camera.main;
            if (cam != null) return _resolvedListener = cam.transform;
#if UNITY_2023_1_OR_NEWER
            var al = FindFirstObjectByType<AudioListener>();
#else
            var al = FindObjectOfType<AudioListener>();
#endif
            return _resolvedListener = al != null ? al.transform : null;
        }

        private void WarnPoolFull()
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextWarnTime) return;
            _nextWarnTime = now + WarnCooldownSeconds;
            Debug.LogWarning(
                $"[SpellFlightVoices] All {_emitterCount} 3D flight slots are active — orb travelling silently (Dropped: {DroppedFlights}).",
                this);
        }

        private void Update()
        {
            if (!IsReady) return;
            var now = PooledEmitter.Now;
            ReleaseExpired(now);
            var active = 0;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_owners[i] != null)
                {
                    PooledEmitter.Follow(_emitterTransforms[i], _owners[i]);
                    active++;
                    continue;
                }
                if (_freeAt[i] > 0) Release(i);
                var tr = _emitterTransforms[i];
                if (tr != null && _returnToPoolAt[i] > 0 && now >= _returnToPoolAt[i])
                {
                    _returnToPoolAt[i] = 0;
                    tr.localPosition = Vector3.zero;
                }
            }
            ActiveEmitters = active;
        }
    }
}
