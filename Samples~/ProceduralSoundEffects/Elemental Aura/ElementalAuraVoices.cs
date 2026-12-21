// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// One shared <c>ElementalAura.csd</c> instance for an entire 3D scene, heard through a pool of
    /// reusable 3D <see cref="CsoundUnityChild"/> emitters (<c>aura_1..aura_16</c>).
    /// <para>
    /// Continuous caster auras (beds) and one-shot impact bursts each lease a pooled 3D child that
    /// follows the caster or target. The spatial channels are dry. The scene owns the room.
    /// </para>
    /// <para>
    /// Never silently falls back to 2D: when every burst or bed slot is occupied, obeys
    /// <see cref="FullPolicy"/> (<see cref="PoolFullPolicy.DropAndWarn"/> by default).
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ElementalAuraVoices : MonoBehaviour
    {
        private const double DefaultMaxBurstDur = 2.65;
        private const double BurstGuardSeconds = 0.05;
        private const int DefaultBedRowCount = 8;
        private const int NoBed = -1;
        private const int ParamIntensity = 0;
        private const double WarnCooldownSeconds = 1.5;

        [Tooltip("Shared ElementalAura.csd instance. The standalone bed is muted in 3D pooled mode.")]
        [SerializeField] private CsoundUnity _csound;

        [Tooltip("Total 3D aura_1..aura_N emitters in this pool (up to 16 published by ElementalAura.csd).")]
        [SerializeField, Range(1, 16)] private int _emitterCount = 16;

        [Tooltip("Maximum continuous 3D caster beds held simultaneously; the remaining slots stay reserved for target bursts.")]
        [SerializeField, Range(0, 8)] private int _bedCeiling = 8;

        [Tooltip("What to do when all burst slots are busy. Never silently falls back to 2D.")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("AudioSource minDistance (m) for 3D aura beds and target bursts.")]
        [SerializeField, Min(0.5f)] private float _minDistance = 8f;

        [Tooltip("AudioSource maxDistance (m) and spatial culling range from the listener.")]
        [SerializeField] private float _spatialRange = 120f;

        [Tooltip("Where the listener is. Falls back to Camera.main.")]
        [SerializeField] private Transform _listener;

        private Transform[] _emitterTransforms;
        private Transform[] _owners;
        private double[] _freeAt;
        private int[] _bedOf;
        private bool[] _rowTaken;
        private int[] _rowGen;
        private int _nextBedGen;
        private readonly Dictionary<int, int> _rowOfBed = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _slotOfBed = new Dictionary<int, int>();
        private Transform _resolvedListener;
        private int _bedRowCount = DefaultBedRowCount;
        private double _burstSeconds = DefaultMaxBurstDur + BurstGuardSeconds;
        private double _outputLatency;
        private double _nextWarnTime;
        private double _nextRangeWarnTime;

        /// <summary>Wait for the host and its pooled 3D sources to be ready before requesting a sound.</summary>
        public bool IsReady { get; private set; }
        /// <summary>File assigned to the host, or an empty string if no host is bound.</summary>
        public string CsdName => _csound == null ? string.Empty : _csound.csoundFileName;
        /// <summary>Number of 3D sources allocated by this pool.</summary>
        public int EmitterCount => _emitterTransforms != null ? _emitterTransforms.Length : 0;
        /// <summary>Occupied slots, including sounds that Unity may have virtualised.</summary>
        public int ActiveEmitters { get; private set; }
        /// <summary>Number of times the pool reused a busy slot for a new burst.</summary>
        public int StolenVoices { get; private set; }
        /// <summary>Number of burst requests rejected for lack of a slot or for being out of range.</summary>
        public int DroppedVoices { get; private set; }
        /// <summary>Actor IDs with a continuous aura.</summary>
        public int Beds => _rowOfBed.Count;
        /// <summary>Maximum simultaneous continuous auras allowed by the host and this pool.</summary>
        public int BedRows => Math.Min(_bedRowCount, _bedCeiling);
        /// <summary>Emitters occupied by continuous auras and unavailable for bursts.</summary>
        public int PlacedBeds { get; private set; }
        /// <summary>Continuous aura requests refused because no row or source was free. Counted separately from dropped bursts.</summary>
        public int BedsRefused { get; private set; }

        /// <summary>Controls how the pool handles a request when all slots are occupied.</summary>
        public PoolFullPolicy FullPolicy
        {
            get => _poolFullPolicy;
            set => _poolFullPolicy = value;
        }

        private void Awake()
        {
            if (!_csound) _csound = GetComponent<CsoundUnity>();
            if (!_csound || !enabled) return;

            // A CSD refresh restores the stereo panel defaults. Seed silence before CsoundUnity.Awake
            // copies the controls to Csound, since the first audio block can precede Start.
            var intensity = _csound.GetChannelController("intensity");
            if (intensity != null) intensity.value = 0f;
        }

        private IEnumerator Start()
        {
            if (_csound == null)
            {
                Debug.LogError("ElementalAuraVoices has no CsoundUnity instance.", this);
                yield break;
            }

            while (!_csound.IsInitialized || !_csound.HasCompiled) yield return null;

            // Only the pooled channels should be audible in this scene.
            // Ensure outputGain is audible even if the host scene never pushed Cabbage defaults.
            _csound.SetChannel("intensity", 0f);
            _csound.SetChannel("auraMute", 1f);
            _csound.GetChannel("outputGain", gain =>
            {
                if (_csound && gain <= 0.001) _csound.SetChannel("outputGain", 0.55f);
            });

            _outputLatency = PooledEmitter.OutputLatency();

            // Pull slot capacity, bed capacity, and max burst tail from ElementalAura.csd (published at instr 0).
            var csdSlots = (int)Math.Round((double)_csound.GetChannel("auraSlots"));
            var csdRows = (int)Math.Round((double)_csound.GetChannel("bedRows"));
            if (csdRows > 0) _bedRowCount = csdRows;
            _csound.GetChannel("maxBurstDur", raw =>
            {
                var v = (double)raw;
                if (v > 0.05) _burstSeconds = v + BurstGuardSeconds;
            });

            var availableCount = 0;
            while (_csound.availableAudioChannels.IndexOf("aura_" + (availableCount + 1)) >= 0)
                availableCount++;
            if (csdSlots > 0) availableCount = Math.Min(availableCount, csdSlots);
            if (availableCount == 0)
            {
                Debug.LogError("ElementalAuraVoices: ElementalAura.csd publishes no aura_1..aura_N channels.", this);
                yield break;
            }

            _emitterCount = Mathf.Clamp(_emitterCount, 1, availableCount);
            PooledEmitter.PrepareOutput(_csound, "aura_", _emitterCount);
            _bedCeiling = Mathf.Clamp(_bedCeiling, 0, Math.Min(_bedRowCount, _emitterCount));
            _emitterTransforms = new Transform[_emitterCount];
            _owners = new Transform[_emitterCount];
            _freeAt = new double[_emitterCount];
            _bedOf = new int[_emitterCount];
            for (var i = 0; i < _emitterCount; i++) _bedOf[i] = NoBed;
            _rowTaken = new bool[_bedRowCount];
            _rowGen = new int[_bedRowCount];

            for (var i = 0; i < _emitterCount; i++)
            {
                var channel = "aura_" + (i + 1);
                var index = _csound.availableAudioChannels.IndexOf(channel);

                var emitter = new GameObject("Aura Emitter " + (i + 1));
                emitter.transform.SetParent(transform, false);
                PooledEmitter.Connect(emitter, _csound, index, _minDistance, _spatialRange);

                _emitterTransforms[i] = emitter.transform;
            }

            ResolveListener();
            IsReady = true;
        }

        /// <summary>
        /// Assigns actor <paramref name="id"/> a continuous 3D aura bed following
        /// <paramref name="at"/>. Returns <c>false</c> (and logs a warning) if all 3D bed slots are
        /// already occupied — never falls back to 2D.
        /// </summary>
        public bool Bed(int id, Transform at, AuraBedSettings settings)
        {
            if (!IsReady || at == null || _rowOfBed.ContainsKey(id)) return false;

            var row = -1;
            for (var i = 0; i < _bedRowCount; i++)
            {
                if (_rowTaken[i]) continue;
                row = i;
                break;
            }

            var slot = (row >= 0 && PlacedBeds < _bedCeiling) ? FreeSlot(PooledEmitter.Now) : -1;
            if (row < 0 || slot < 0)
            {
                BedsRefused++;
                WarnPoolFull($"caster bed (max 3D beds = {BedRows})");
                return false;
            }

            _owners[slot] = at;
            _bedOf[slot] = id;
            _freeAt[slot] = double.MaxValue;
            _slotOfBed[id] = slot;
            PlacedBeds++;

            var tr = _emitterTransforms[slot];
            if (tr != null)
            {
                tr.name = $"Aura Bed (aura_{slot + 1})";
                PooledEmitter.Follow(tr, at);
            }

            _rowTaken[row] = true;
            _rowOfBed[id] = row;
            var gen = ++_nextBedGen;
            _rowGen[row] = gen;
            SendBedGen(row, gen);
            SetBed(row, settings);
            // Unique fractional ID per generation so a fading previous bed on the same row never
            // collides with the newly spawned bed.
            var fracId = 10.0 + ((row + 1) * 0.01) + ((gen % 99) * 0.0001);
            // Seed the smoothing filters at the preset values so only intensity fades in.
            _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                "i {0:0.####} 0 -1 {1} {2} {3} {4:0.####} {5:0.####} {6:0.####} {7:0.####} {8:0.####}",
                fracId, slot + 1, row + 1, gen,
                Mathf.Clamp01(settings.turbulence),
                Mathf.Clamp01(settings.detail),
                Mathf.Clamp(settings.pitch, 0.4f, 2.5f),
                Mathf.Clamp01(settings.brightness),
                Mathf.Clamp01(settings.whistle)));
            return true;
        }

        /// <summary>Silences spatial bursts, surges and their particles without affecting caster beds. Call once the pool is ready.</summary>
        public void SetBurstMuted(bool muted)
        {
            if (IsReady && _csound) _csound.SetChannel("burstMute", muted ? 1f : 0f);
        }

        /// <summary>Adjusts all continuous beds and their particles. Bursts keep their own gain.</summary>
        public void SetBedGainDb(float db)
        {
            if (IsReady) _csound.SetChannel("bedGainDb", Mathf.Clamp(db, -60f, 0f));
        }

        /// <summary>Updates a running aura by actor ID. An unknown ID leaves the pool unchanged.</summary>
        public void ChangeBed(int id, AuraBedSettings settings)
        {
            if (IsReady && _rowOfBed.TryGetValue(id, out var row)) SetBed(row, settings);
        }

        /// <summary>Fades out the continuous bed of actor <paramref name="id"/> via generation bump and returns its emitter to the pool.</summary>
        public void StopBed(int id)
        {
            if (!IsReady || !_rowOfBed.TryGetValue(id, out var row)) return;

            // Bump generation so the old instr 10 fades out in 40 ms and self-terminates without
            // ever reading newly written parameters if this row is immediately reused.
            var nextGen = ++_nextBedGen;
            _rowGen[row] = nextGen;
            SendBedGen(row, nextGen);
            Send(row, ParamIntensity, 0f);
            _rowOfBed.Remove(id);
            _rowTaken[row] = false;
            if (!_slotOfBed.TryGetValue(id, out var slot)) return;
            _slotOfBed.Remove(id);
            PooledEmitter.Follow(_emitterTransforms[slot], _owners[slot]);
            _owners[slot] = null;
            _bedOf[slot] = NoBed;
            // Hold the emitter for the 40 ms stop fade + DSP buffer latency before returning to pool.
            _freeAt[slot] = PooledEmitter.Now + 0.08 + _outputLatency;
            PlacedBeds--;
        }

        private void SendBedGen(int row, int gen)
        {
            _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                "i 12 0 0.01 {0} {1}", row + 1, gen));
        }

        /// <summary>
        /// Plays a 3D elemental burst following <paramref name="at"/>. Returns <c>false</c>
        /// (with throttled warning) when out of range or when all burst slots are occupied under
        /// <see cref="PoolFullPolicy.DropAndWarn"/> — never falls back to 2D.
        /// </summary>
        public bool Burst(Transform at, int element, float strength, float pitch = -1f,
            float brightness = -1f, float delaySeconds = 0f)
        {
            if (!IsReady || at == null) return false;

            var now = PooledEmitter.Now;
            var slot = AllocateBurst(at, now);
            if (slot < 0)
            {
                DroppedVoices++;
                WarnDropped("elemental burst", at);
                return false;
            }

            _owners[slot] = at;
            var delay = Mathf.Clamp(delaySeconds, 0f, 1f);
            _freeAt[slot] = Math.Max(_freeAt[slot], now + delay + _burstSeconds + _outputLatency);

            var tr = _emitterTransforms[slot];
            if (tr != null)
            {
                tr.name = $"Aura Burst (aura_{slot + 1})";
                PooledEmitter.Follow(tr, at);
            }

            var clampedStrength = Mathf.Clamp01(strength);
            if (pitch > 0.01f && brightness >= 0f)
            {
                _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                    "i 21 {5:0.###} 1 {0} {1:0.###} {2} {3:0.###} {4:0.###}",
                    Mathf.Clamp(element, 0, 5), clampedStrength, slot + 1,
                    Mathf.Clamp(pitch, 0.4f, 2.5f), Mathf.Clamp01(brightness), delay));
            }
            else
            {
                _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                    "i 21 {3:0.###} 1 {0} {1:0.###} {2} -1 -1", Mathf.Clamp(element, 0, 5),
                    clampedStrength, slot + 1, delay));
            }
            return true;
        }

        /// <summary>
        /// Safely detaches any pooled emitter currently following <paramref name="owner"/> before
        /// <paramref name="owner"/> is destroyed, keeping any ringing burst tail alive in place.
        /// </summary>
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

        private void SetBed(int row, AuraBedSettings settings)
        {
            Send(row, ParamIntensity, Mathf.Clamp01(settings.intensity));
            Send(row, 1, Mathf.Clamp(settings.element, 0, 5));
            Send(row, 2, Mathf.Clamp01(settings.turbulence));
            Send(row, 3, Mathf.Clamp01(settings.detail));
            Send(row, 4, Mathf.Clamp(settings.pitch, 0.4f, 2.5f));
            Send(row, 5, Mathf.Clamp01(settings.brightness));
            Send(row, 6, Mathf.Clamp01(settings.whistle));
        }

        private void Send(int row, int parameter, float value)
        {
            _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                "i 11 0 0.01 {0} {1} {2:0.####}", row + 1, parameter, value));
        }

        private int FreeSlot(double now)
        {
            for (var i = 0; i < _emitterCount; i++)
                if (_bedOf[i] == NoBed && _freeAt[i] <= now) return i;
            return -1;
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

        private int AllocateBurst(Transform at, double now)
        {
            var listener = ResolveListener();
            if (PooledEmitter.BeyondRange(listener, at.position, _spatialRange, out _)) return -1;

            var free = -1;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_bedOf[i] != NoBed) continue;
                if (_owners[i] == at && _freeAt[i] > now) return i;
                if (free < 0 && _freeAt[i] <= now) free = i;
            }
            if (free >= 0) return free;

            if (_poolFullPolicy == PoolFullPolicy.DropAndWarn) return -1;

            var victim = -1;
            var worstDist = float.NegativeInfinity;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_bedOf[i] != NoBed) continue;
                var pos = _emitterTransforms[i] != null ? _emitterTransforms[i].position : Vector3.zero;
                var distSqr = listener == null ? float.MaxValue : (pos - listener.position).sqrMagnitude;
                if (victim < 0 || distSqr > worstDist || (Mathf.Approximately(distSqr, worstDist) && _freeAt[i] < _freeAt[victim]))
                {
                    worstDist = distSqr;
                    victim = i;
                }
            }
            if (victim >= 0) StolenVoices++;
            return victim;
        }

        // Each reason keeps its own throttle, so a flood of one still leaves the other visible.
        private void WarnDropped(string kind, Transform at)
        {
            if (PooledEmitter.BeyondRange(ResolveListener(), at.position, _spatialRange, out var distanceSqr))
            {
                var now = Time.unscaledTimeAsDouble;
                if (now < _nextRangeWarnTime) return;
                _nextRangeWarnTime = now + WarnCooldownSeconds;
                Debug.LogWarning(PooledEmitter.RangeWarning("ElementalAuraVoices", kind, distanceSqr, _spatialRange), this);
                return;
            }
            WarnPoolFull(kind);
        }

        private void WarnPoolFull(string kind)
        {
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextWarnTime) return;
            _nextWarnTime = now + WarnCooldownSeconds;
            Debug.LogWarning(
                $"[ElementalAuraVoices] No free 3D aura slot for {kind} ({ActiveEmitters}/{_emitterCount} active, " +
                $"Beds: {PlacedBeds}/{BedRows}, Dropped: {DroppedVoices}).",
                this);
        }

        private void Update()
        {
            if (!IsReady) return;

            var now = PooledEmitter.Now;
            var active = 0;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_bedOf[i] != NoBed && !_owners[i]) StopBed(_bedOf[i]);
                if (_bedOf[i] == NoBed && _freeAt[i] <= now)
                {
                    _owners[i] = null;
                    continue;
                }
                PooledEmitter.Follow(_emitterTransforms[i], _owners[i]);
                active++;
            }
            ActiveEmitters = active;
        }
    }
}
