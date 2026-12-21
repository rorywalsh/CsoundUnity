// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Snapshot of all 44 preset channels for one <c>EnergyCharge.csd</c> voice, extracted once
    /// from a <see cref="CsoundUnityPreset"/> so any caster in a scene can share one pooled
    /// <see cref="EnergyChargeVoices"/> instance while keeping its own charge &amp; discharge sound.
    /// </summary>
    public sealed class EnergyChargeSettings
    {
        /// <summary>Number of columns written to one actor row by instrument 13 of EnergyCharge.csd.</summary>
        public const int ParameterCount = 44;

        private static readonly string[] ChannelOrder =
        {
            "outputLevel", "chargeLevel", "chargePitch", "chargeRise", "chargeCurvePower",
            "chargeDrive", "coilResonance", "coilWave", "coilSaturation", "coilPulseWidth",
            "coil2Level", "coil2Detune", "coil2Semi", "subLevel", "fmDepth",
            "fmRatio", "stereoWidth", "coilJitter", "coilJitterRate", "fullPitchDepth",
            "fullPitchRate", "holdRipple", "humLevel", "humPitch", "sparkLevel",
            "sparkRate", "sparkTone", "sparkTrigger", "airLevel", "airTone",
            "pulseDepth", "pulseRate", "pulseShape", "shimmerLevel", "shimmerTone",
            "lockCueLevel", "lockCueStyle", "dischargeLevel", "dischargeMs", "dischargePitch",
            "dischargeSnap", "dischargeBoom", "dischargeCrack", "dischargeStyle"
        };

        private static readonly float[] Defaults =
        {
            0.72f, 0.56f, 62f, 2.2f, 1f,
            0.54f, 0.70f, 0f, 0.65f, 28f,
            0.28f, 3.5f, 0f, 0f, 0f,
            2.0f, 0.35f, 30f, 3.5f, 0f,
            0.7f, 0.36f, 0.45f, 50f, 0.41f,
            31f, 0.45f, 1f, 0f, 0.50f,
            0f, 4.5f, 0.35f, 0f, 0.25f,
            0f, 0f, 0.70f, 540f, 0f,
            0.58f, 0f, 0f, 0f
        };

        /// <summary>One value per column of the Csound parameter row. Combo box indices start at zero.</summary>
        public readonly float[] Values = new float[ParameterCount];

        /// <summary>Creates a complete row using the default channel values.</summary>
        public EnergyChargeSettings()
        {
            Array.Copy(Defaults, Values, ParameterCount);
        }

        /// <summary>Copies charge channels from a preset. Missing channels keep their default values.</summary>
        public static EnergyChargeSettings FromPreset(CsoundUnityPreset preset)
        {
            var settings = new EnergyChargeSettings();
            if (preset == null || preset.channels == null) return settings;

            for (var i = 0; i < ParameterCount; i++)
            {
                var name = ChannelOrder[i];
                var found = preset.channels.Find(c => c != null && c.channel == name);
                if (found != null) settings.Values[i] = found.value;
            }
            return settings;
        }
    }

    /// <summary>
    /// Generation-checked lease token returned by <see cref="EnergyChargeVoices.BeginCharge"/>.
    /// If a slot is stolen under <see cref="PoolFullPolicy.StealFarthest"/>, stale calls from the
    /// previous owner carrying an older token are silently ignored.
    /// </summary>
    public readonly struct ChargeLease
    {
        /// <summary>Returned when a charge cannot start.</summary>
        public static readonly ChargeLease Invalid = new ChargeLease(-1, 0);
        /// <summary>Zero-based emitter index, or -1 on allocation failure.</summary>
        public readonly int Slot;
        /// <summary>Generation assigned when the emitter was lent. A reused slot has a new token.</summary>
        public readonly int Token;
        /// <summary>Checks the handle format. The pool also checks its token before accepting updates.</summary>
        public bool IsValid => Slot >= 0 && Token > 0;

        /// <summary>Pairs a slot and generation. Use the handle returned by BeginCharge for updates.</summary>
        public ChargeLease(int slot, int token)
        {
            Slot = slot;
            Token = token;
        }
    }

    /// <summary>
    /// One shared <c>EnergyCharge.csd</c> instance for an entire 3D scene, heard through a pool of
    /// reusable 3D <see cref="CsoundUnityChild"/> emitters (<c>charge_1..charge_8</c>).
    /// <para>
    /// While a caster winds up (and optionally fires a coherent <c>EnergyDischargeVoice</c> on launch),
    /// its emitter follows the caster. If the caster disappears, the tail finishes at its last position.
    /// </para>
    /// <para>
    /// Never silently falls back to 2D: if every slot is busy, obeys <see cref="FullPolicy"/>
    /// (<see cref="PoolFullPolicy.DropAndWarn"/> by default).
    /// </para>
    /// </summary>
    public sealed class EnergyChargeVoices : MonoBehaviour
    {
        private const double DefaultMaxDischargeDur = 1.45;
        private const double ReleaseFadeSeconds = 0.26;
        private const double DischargeGuardSeconds = 0.08;
        private const double WarnCooldownSeconds = 1.5;

        [Tooltip("Shared EnergyCharge.csd instance. Its 2D master stays silent in pooled 3D mode.")]
        [SerializeField] private CsoundUnity _csound;

        [Tooltip("Number of reusable 3D charge_1..charge_N CsoundUnityChild emitters in this pool.")]
        [SerializeField, Range(1, 8)] private int _emitterCount = 8;

        [Tooltip("What to do when all 3D charge slots are busy. Never silently falls back to 2D.")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("AudioSource minDistance (m) for 3D charge & discharge emitters.")]
        [SerializeField, Min(0.5f)] private float _minDistance = 8f;

        [Tooltip("AudioSource maxDistance (m) and spatial culling range from the listener.")]
        [SerializeField] private float _spatialRange = 120f;

        [Tooltip("Listener reference used for range culling and farthest-steal tie-breaking. Falls back to Camera.main.")]
        [SerializeField] private Transform _listener;

        private Transform[] _emitterTransforms;
        private Transform[] _owners;
        private double[] _freeAt;
        private bool[] _charging;
        private int[] _tokens;
        private int _nextToken;
        private string[] _valChannels;
        private string[] _onChannels;
        private string[] _genChannels;
        private Transform _resolvedListener;
        private double _maxDischargeDur = DefaultMaxDischargeDur;
        private double _outputLatency;
        private double _nextWarnTime;
        private double _nextRangeWarnTime;
        private readonly StringBuilder _score = new StringBuilder(192);

        /// <summary>Wait for the host and its pooled 3D sources to be ready before requesting a sound.</summary>
        public bool IsReady { get; private set; }
        /// <summary>File assigned to the host, or an empty string if no host is bound.</summary>
        public string CsdName => _csound == null ? string.Empty : _csound.csoundFileName;
        /// <summary>Number of 3D sources allocated by this pool.</summary>
        public int EmitterCount => _emitterTransforms != null ? _emitterTransforms.Length : 0;
        /// <summary>Occupied slots, including sounds that Unity may have virtualised.</summary>
        public int ActiveEmitters { get; private set; }
        /// <summary>Number of charge requests rejected for lack of a slot or for being out of range.</summary>
        public int DroppedVoices { get; private set; }
        /// <summary>Number of times the pool reused a busy slot for a new charge.</summary>
        public int StolenVoices { get; private set; }

        /// <summary>Controls how the pool handles a request when all slots are occupied.</summary>
        public PoolFullPolicy FullPolicy
        {
            get => _poolFullPolicy;
            set => _poolFullPolicy = value;
        }

        private IEnumerator Start()
        {
            if (_csound == null) _csound = GetComponent<CsoundUnity>();
            if (_csound == null)
            {
                Debug.LogError("EnergyChargeVoices requires a CsoundUnity running EnergyCharge.csd.", this);
                yield break;
            }

            while (!_csound.IsInitialized || !_csound.HasCompiled) yield return null;

            // Keep standalone 2D panel voice silent so only 3D pooled emitters sound.
            _csound.SetChannel("charge", 0f);
            _csound.SetChannel("charging", 0f);

            _outputLatency = PooledEmitter.OutputLatency();

            // Pull slot capacity and max discharge duration contracts published by EnergyCharge.csd at instr 0.
            var csdSlots = (int)Math.Round((double)_csound.GetChannel("chargeSlots"));
            _csound.GetChannel("maxDischargeDur", raw =>
            {
                var v = (double)raw;
                if (v > 0.1) _maxDischargeDur = v;
            });

            var availableCount = 0;
            while (_csound.availableAudioChannels.IndexOf("charge_" + (availableCount + 1)) >= 0)
                availableCount++;
            if (csdSlots > 0) availableCount = Math.Min(availableCount, csdSlots);
            if (availableCount == 0)
            {
                Debug.LogError("EnergyChargeVoices: EnergyCharge.csd publishes no charge_1..charge_N channels.", this);
                yield break;
            }

            _emitterCount = Mathf.Clamp(_emitterCount, 1, availableCount);
            PooledEmitter.PrepareOutput(_csound, "charge_", _emitterCount);
            _emitterTransforms = new Transform[_emitterCount];
            _owners = new Transform[_emitterCount];
            _freeAt = new double[_emitterCount];
            _charging = new bool[_emitterCount];
            _tokens = new int[_emitterCount];
            _valChannels = new string[_emitterCount];
            _onChannels = new string[_emitterCount];
            _genChannels = new string[_emitterCount];

            for (var i = 0; i < _emitterCount; i++)
            {
                var channelName = "charge_" + (i + 1);
                var channelIndex = _csound.availableAudioChannels.IndexOf(channelName);

                var emitterGo = new GameObject("Charge Emitter " + (i + 1));
                emitterGo.transform.SetParent(transform, false);

                PooledEmitter.Connect(emitterGo, _csound, channelIndex, _minDistance, _spatialRange);

                _emitterTransforms[i] = emitterGo.transform;
                _valChannels[i] = "chg" + (i + 1) + "_val";
                _onChannels[i] = "chg" + (i + 1) + "_on";
                _genChannels[i] = "chg" + (i + 1) + "_gen";
                _csound.SetChannel(_valChannels[i], 0f);
                _csound.SetChannel(_onChannels[i], 0f);
                _csound.SetChannel(_genChannels[i], 0f);
            }

            ResolveListener();
            IsReady = true;
        }

        /// <summary>Silences spatial wind-ups, sparks and full-charge cues. Discharges keep playing. Call once the pool is ready.</summary>
        public void SetChargeMuted(bool muted)
        {
            if (IsReady && _csound) _csound.SetChannel("chargeMute", muted ? 1f : 0f);
        }

        /// <summary>Silences spatial discharges and their sparks. Wind-ups keep playing. Call once the pool is ready.</summary>
        public void SetDischargeMuted(bool muted)
        {
            if (IsReady && _csound) _csound.SetChannel("dischargeMute", muted ? 1f : 0f);
        }

        /// <summary>
        /// Leases a 3D <c>charge_N</c> emitter for <paramref name="caster"/>, uploads <paramref name="settings"/> to its Csound row, and starts
        /// <c>instr 12.&lt;slot&gt;</c>. Returns a generation-checked <see cref="ChargeLease"/>
        /// (or <see cref="ChargeLease.Invalid"/> if dropped).
        /// </summary>
        public ChargeLease BeginCharge(Transform caster, EnergyChargeSettings settings)
        {
            if (!IsReady || caster == null || settings == null) return ChargeLease.Invalid;

            var now = PooledEmitter.Now;
            var slot = Allocate(caster, now);
            if (slot < 0)
            {
                DroppedVoices++;
                WarnDropped("charge", caster);
                return ChargeLease.Invalid;
            }

            var token = ++_nextToken;
            if (token <= 0) token = _nextToken = 1;
            _tokens[slot] = token;
            _owners[slot] = caster;
            _charging[slot] = true;
            _freeAt[slot] = double.MaxValue;

            PooledEmitter.Follow(_emitterTransforms[slot], caster);

            UploadPresetRow(slot, settings);
            _csound.SetChannel(_genChannels[slot], token);
            _csound.SetChannel(_valChannels[slot], 0f);
            _csound.SetChannel(_onChannels[slot], 1f);
            var fracId = 12.0 + ((slot + 1) * 0.01) + ((token % 99) * 0.0001);
            _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                "i {0:0.####} 0 -1 {1} {2}", fracId, slot + 1, token));
            return new ChargeLease(slot, token);
        }

        /// <summary>Updates the normalized charge progress (0..1) of an active leased slot (ignores stale tokens).</summary>
        public void UpdateCharge(ChargeLease lease, float charge, bool charging)
        {
            if (!IsReady || !lease.IsValid || lease.Slot >= _emitterCount) return;
            if (_tokens[lease.Slot] != lease.Token) return;
            _csound.SetChannel(_valChannels[lease.Slot], Mathf.Clamp01(charge));
            _csound.SetChannel(_onChannels[lease.Slot], charging ? 1f : 0f);
        }

        /// <summary>
        /// Ends the wind-up on <paramref name="lease"/> and optionally fires Csound's coherent
        /// multi-layer <c>EnergyDischargeVoice</c> (<c>instr 14</c>) right on that same 3D emitter.
        /// Silently ignores stale leases whose slot was stolen by another caster.
        /// </summary>
        public void EndCharge(ChargeLease lease, bool fireDischarge, float finalCharge)
        {
            if (!IsReady || !lease.IsValid || lease.Slot >= _emitterCount) return;
            if (_tokens[lease.Slot] != lease.Token) return;

            var slot = lease.Slot;
            _charging[slot] = false;
            _csound.SetChannel(_valChannels[slot], 0f);
            _csound.SetChannel(_onChannels[slot], 0f);

            // The lease ends here. Without revoking the token a second call on the same lease would
            // fire another discharge and a late update would still be taken. The DSP tail is left
            // alone: it runs out on _freeAt.
            _tokens[slot] = 0;

            var now = PooledEmitter.Now;
            if (fireDischarge)
            {
                _csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture,
                    "i 14 0 0.1 {0} {1:0.###}", slot + 1, Mathf.Clamp(finalCharge, 0.05f, 1f)));
                _freeAt[slot] = now + _maxDischargeDur + DischargeGuardSeconds + _outputLatency;
            }
            else
            {
                _freeAt[slot] = now + ReleaseFadeSeconds + _outputLatency;
            }
        }

        /// <summary>
        /// Safely detaches any pooled emitter currently following <paramref name="owner"/> before
        /// <paramref name="owner"/> is destroyed, preserving any ringing tail in world space.
        /// </summary>
        public void DetachFrom(Transform owner)
        {
            if (!IsReady || owner == null) return;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_owners[i] != owner) continue;
                if (_charging[i])
                {
                    _charging[i] = false;
                    _csound.SetChannel(_valChannels[i], 0f);
                    _csound.SetChannel(_onChannels[i], 0f);
                    _freeAt[i] = PooledEmitter.Now + ReleaseFadeSeconds + _outputLatency;
                }
                PooledEmitter.Follow(_emitterTransforms[i], owner);
                _owners[i] = null;
                _tokens[i] = 0;
            }
        }

        private void UploadPresetRow(int slot, EnergyChargeSettings settings)
        {
            // Batch 12 parameters per instr 13 call (4 score events total for all 44 preset channels).
            var vals = settings.Values;
            for (var start = 0; start < vals.Length; start += 12)
            {
                _score.Clear();
                _score.Append("i 13 0 0.01 ").Append(slot + 1).Append(' ').Append(start);
                var end = Math.Min(vals.Length, start + 12);
                for (var c = start; c < end; c++)
                    _score.Append(' ').Append(vals[c].ToString("0.#####", CultureInfo.InvariantCulture));
                // Keep p6..p17 present on the final row. The CSD ignores columns beyond 43.
                for (var c = end; c < start + 12; c++) _score.Append(" 0");
                _csound.SendScoreEvent(_score.ToString());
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

        private int Allocate(Transform caster, double now)
        {
            var listener = ResolveListener();
            if (PooledEmitter.BeyondRange(listener, caster.position, _spatialRange, out _)) return -1;

            // Prefer reusing an idle slot (or one already parked on this caster).
            var free = -1;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (!_charging[i] && _freeAt[i] <= now)
                {
                    if (free < 0) free = i;
                    if (_owners[i] == caster) return i;
                }
            }
            if (free >= 0) return free;

            if (_poolFullPolicy == PoolFullPolicy.DropAndWarn) return -1;

            // StealFarthest: prefer stealing a finishing discharge tail before stealing an active wind-up.
            var victim = -1;
            var worstScore = float.NegativeInfinity;
            for (var i = 0; i < _emitterCount; i++)
            {
                var pos = _emitterTransforms[i] != null ? _emitterTransforms[i].position : Vector3.zero;
                var distSqr = listener == null ? 0f : (pos - listener.position).sqrMagnitude;
                var score = distSqr + (_charging[i] ? 0f : 1e8f);
                if (victim < 0 || score > worstScore)
                {
                    worstScore = score;
                    victim = i;
                }
            }

            if (victim >= 0)
            {
                _charging[victim] = false;
                _csound.SetChannel(_valChannels[victim], 0f);
                _csound.SetChannel(_onChannels[victim], 0f);
                StolenVoices++;
            }
            return victim;
        }

        // Each reason keeps its own throttle, so a flood of one still leaves the other visible.
        private void WarnDropped(string kind, Transform caster)
        {
            if (PooledEmitter.BeyondRange(ResolveListener(), caster.position, _spatialRange, out var distanceSqr))
            {
                var now = Time.unscaledTimeAsDouble;
                if (now < _nextRangeWarnTime) return;
                _nextRangeWarnTime = now + WarnCooldownSeconds;
                Debug.LogWarning(PooledEmitter.RangeWarning("EnergyChargeVoices", kind, distanceSqr, _spatialRange), this);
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
                $"[EnergyChargeVoices] All {_emitterCount} 3D charge slots are active — skipped new {kind} " +
                $"(Dropped: {DroppedVoices}). Increase _emitterCount or switch PoolFullPolicy to StealFarthest.",
                this);
        }

        private void Update()
        {
            if (!IsReady) return;
            var now = PooledEmitter.Now;
            var active = 0;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_charging[i] && !_owners[i])
                    EndCharge(new ChargeLease(i, _tokens[i]), false, 0f);
                var busy = _charging[i] || _freeAt[i] > now;
                if (busy)
                {
                    PooledEmitter.Follow(_emitterTransforms[i], _owners[i]);
                    active++;
                    continue;
                }
                _owners[i] = null;
                _tokens[i] = 0;
            }
            ActiveEmitters = active;
        }
    }
}
