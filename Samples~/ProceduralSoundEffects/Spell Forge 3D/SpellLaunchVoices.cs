// SPDX-License-Identifier: MIT

using System.Collections;
using System.Globalization;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Shared 3D pool for caster throw whooshes (<c>instr 10</c> of <c>SpellRouting.csd</c>,
    /// channels <c>launch_1..launch_8</c>).
    /// <para>
    /// Each leased <see cref="CsoundUnityChild"/> follows the throwing caster for the
    /// duration of the throw (<see cref="ThrowSeconds"/>, read from Csound's <c>throwDur</c>
    /// channel). Never falls back to 2D.
    /// </para>
    /// </summary>
    public sealed class SpellLaunchVoices : MonoBehaviour
    {
        private const double DefaultThrowSeconds = 0.25;
        private const double WarnCooldownSeconds = 1.5;

        [Tooltip("Shared SpellRouting.csd bus publishing launch_1..launch_8.")]
        [SerializeField] private CsoundUnity _bus;

        [Tooltip("Number of reusable 3D launch emitters in this pool (up to 8).")]
        [SerializeField, Range(1, 8)] private int _emitterCount = 8;

        [Tooltip("What to do when all launch emitters are busy. Never falls back to 2D.")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("AudioSource minDistance (m) for 3D throw whooshes.")]
        [SerializeField, Min(0.5f)] private float _minDistance = 8f;

        [Tooltip("AudioSource maxDistance (m) and spatial culling range from the listener.")]
        [SerializeField] private float _spatialRange = 120f;

        [Tooltip("Where the listener is. Falls back to Camera.main.")]
        [SerializeField] private Transform _listener;

        /// <summary>Duration of one throw, read from <c>SpellRouting.csd</c>'s <c>throwDur</c> channel at startup.</summary>
        public double ThrowSeconds { get; private set; } = DefaultThrowSeconds;

        private Transform[] _emitterTransforms;
        private Transform[] _owners;
        private double[] _freeAt;
        private Transform _resolvedListener;
        private double _outputLatency;
        private double _nextWarnTime;
        private double _nextRangeWarnTime;

        /// <summary>Number of 3D sources allocated by this pool.</summary>
        public int EmitterCount => _emitterTransforms != null ? _emitterTransforms.Length : 0;
        /// <summary>Wait for the host and its pooled 3D sources to be ready before requesting a sound.</summary>
        public bool IsReady { get; private set; }
        /// <summary>Occupied slots, including sounds that Unity may have virtualised.</summary>
        public int ActiveEmitters { get; private set; }
        /// <summary>Number of times the pool reused a busy slot for a new throw.</summary>
        public int StolenThrows { get; private set; }
        /// <summary>Number of throw requests rejected for lack of a slot or for being out of range.</summary>
        public int DroppedThrows { get; private set; }

        /// <summary>Controls how the pool handles a request when all slots are occupied.</summary>
        public PoolFullPolicy FullPolicy
        {
            get => _poolFullPolicy;
            set => _poolFullPolicy = value;
        }

        /// <summary>Silences spatial throws. Flights and the separate discharge engine keep playing. Call once the pool is ready.</summary>
        public void SetThrowMuted(bool muted)
        {
            if (IsReady && _bus) _bus.SetChannel("throwMute", muted ? 1f : 0f);
        }

        private IEnumerator Start()
        {
            if (_bus == null) _bus = GetComponent<CsoundUnity>();
            if (_bus == null)
            {
                Debug.LogError("SpellLaunchVoices needs a CsoundUnity running SpellRouting.csd, on this GameObject or assigned to Bus.", this);
                yield break;
            }

            while (!_bus.IsInitialized || !_bus.HasCompiled) yield return null;

            _outputLatency = PooledEmitter.OutputLatency();

            var csdSlots = (int)System.Math.Round((double)_bus.GetChannel("launchSlots"));
            _bus.GetChannel("throwDur", raw =>
            {
                var v = (double)raw;
                if (v > 0.02) ThrowSeconds = v;
            });

            var availableCount = 0;
            while (_bus.availableAudioChannels.IndexOf("launch_" + (availableCount + 1)) >= 0)
                availableCount++;
            if (csdSlots > 0) availableCount = System.Math.Min(availableCount, csdSlots);
            if (availableCount == 0)
            {
                Debug.LogError("SpellLaunchVoices: SpellRouting.csd publishes no launch_1..launch_N channels.", this);
                yield break;
            }

            _emitterCount = Mathf.Clamp(_emitterCount, 1, availableCount);
            PooledEmitter.PrepareOutput(_bus, "launch_", _emitterCount);
            _emitterTransforms = new Transform[_emitterCount];
            _owners = new Transform[_emitterCount];
            _freeAt = new double[_emitterCount];

            for (var i = 0; i < _emitterCount; i++)
            {
                var channel = "launch_" + (i + 1);
                var index = _bus.availableAudioChannels.IndexOf(channel);

                var emitter = new GameObject("Launch Emitter " + (i + 1));
                emitter.transform.SetParent(transform, false);
                PooledEmitter.Connect(emitter, _bus, index, _minDistance, _spatialRange);

                _emitterTransforms[i] = emitter.transform;
            }

            ResolveListener();
            IsReady = true;
        }

        /// <summary>
        /// Plays a 3D throw whoosh following <paramref name="at"/>. Returns <c>false</c>
        /// (with throttled warning) if out of range or full under <see cref="PoolFullPolicy.DropAndWarn"/>.
        /// </summary>
        public bool Throw(Transform at, float colour)
        {
            if (!IsReady || at == null) return false;

            var now = PooledEmitter.Now;
            var slot = Allocate(at, now);
            if (slot < 0)
            {
                DroppedThrows++;
                WarnDropped(at);
                return false;
            }

            _owners[slot] = at;
            _freeAt[slot] = now + ThrowSeconds + _outputLatency;
            PooledEmitter.Follow(_emitterTransforms[slot], at);

            _bus.SendScoreEvent("i 10 0 " + ThrowSeconds.ToString("0.###", CultureInfo.InvariantCulture)
                                + " " + (slot + 1).ToString(CultureInfo.InvariantCulture)
                                + " " + Mathf.Clamp01(colour).ToString("0.###", CultureInfo.InvariantCulture));
            return true;
        }

        /// <summary>Detaches any emitter following <paramref name="owner"/> before destruction.</summary>
        public void DetachFrom(Transform owner)
        {
            if (!IsReady || owner == null) return;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_owners[i] != owner) continue;
                PooledEmitter.Follow(_emitterTransforms[i], owner);
                _owners[i] = null;
            }
        }

        private Transform ResolveListener()
        {
            if (_listener != null) return _resolvedListener = _listener;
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

        private int Allocate(Transform at, double now)
        {
            var listener = ResolveListener();
            if (PooledEmitter.BeyondRange(listener, at.position, _spatialRange, out _)) return -1;

            for (var i = 0; i < _emitterCount; i++)
                if (_freeAt[i] <= now) return i;

            if (_poolFullPolicy == PoolFullPolicy.DropAndWarn) return -1;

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

            StolenThrows++;
            return victim;
        }

        // Each reason keeps its own throttle, so a flood of one still leaves the other visible.
        private void WarnDropped(Transform at)
        {
            if (PooledEmitter.BeyondRange(ResolveListener(), at.position, _spatialRange, out var distanceSqr))
            {
                var now = Time.unscaledTimeAsDouble;
                if (now < _nextRangeWarnTime) return;
                _nextRangeWarnTime = now + WarnCooldownSeconds;
                Debug.LogWarning(PooledEmitter.RangeWarning("SpellLaunchVoices", "throw", distanceSqr, _spatialRange), this);
                return;
            }
            WarnPoolFull();
        }

        private void WarnPoolFull()
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextWarnTime) return;
            _nextWarnTime = now + WarnCooldownSeconds;
            Debug.LogWarning(
                $"[SpellLaunchVoices] All {_emitterCount} 3D launch slots are active — skipped throw (Dropped: {DroppedThrows}).",
                this);
        }

        private void Update()
        {
            if (!IsReady) return;
            var now = PooledEmitter.Now;
            var active = 0;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_freeAt[i] > now)
                {
                    PooledEmitter.Follow(_emitterTransforms[i], _owners[i]);
                    active++;
                    continue;
                }
                _owners[i] = null;
            }
            ActiveEmitters = active;
        }
    }
}
