// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Drives five dedicated 2D generators. Once IsReady, select a spell and target, then call Tick
    /// from Update. BeginCharge is optional. Cast schedules contact after the supplied flight time.
    /// </summary>
    public sealed class SpellPlayer
    {
        /// <summary>Observable phases of a single cast, advanced by Tick.</summary>
        public enum Phase
        {
            /// <summary>Ready for a new gesture.</summary>
            Idle,
            /// <summary>Holding the charge, including a full charge awaiting release.</summary>
            Charging,
            /// <summary>The launch has sounded and contact is pending.</summary>
            Cast,
            /// <summary>The target is ringing. A critical hit can still trigger a fracture.</summary>
            Impact,
            /// <summary>The fracture and elemental burst have been dispatched.</summary>
            Detonation
        }

        /// <summary>Normalised charge at which a hit also triggers a fracture.</summary>
        public const float CriticalCharge = 0.85f;
        private static readonly ImpactBodyData DefaultFloor = ImpactBodyData.FromPresetId(ImpactPairPresetId.StoneSlab);
        // The balance between the five layers, as a volume on each instance's AudioSource.
        private const float ImpactsLevel = 1.000f;
        private const float BreakingLevel = 0.545f;
        private const float ChargeLevel = 0.509f;
        private const float AuraLevel = 0.376f;
        private const float FxLevel = 0.606f;
        private const float DuckDepth = 0.82f;
        private const float DuckHoldSeconds = 0.028f;
        private const float DuckReleaseSeconds = 0.145f;

        private readonly CsoundUnity _impacts, _breaking, _energy, _elemental, _fx;
        private readonly ImpactPlayer _hits = new ImpactPlayer();
        private ImpactBodyAsset _primary, _secondary;
        private ImpactBodyAsset _strikerOverride;
        private float _strikerSizeScale;
        private ImpactBodyData _contact;
        private float _size, _chargeSeconds, _swingSeconds, _burstDelay;
        private SpellElement _element;
        private bool _configured, _hasTarget;
        private Phase _phase;
        private float _charge;
        private float _power;
        private float _nextPhase;
        private int _swingDirection = 1;
        private float _duckStart = -1f;
#if UNITY_WEBGL && !UNITY_EDITOR
        private float _energyOutput, _auraOutput;
#else
        private readonly AudioSource _energySource, _auraSource;
#endif

        /// <summary>Current step of the cast for animation or input gating.</summary>
        public Phase CurrentPhase => _phase;
        /// <summary>Held energy from zero to one. Resets on release.</summary>
        public float Charge => _charge;
        /// <summary>Strength captured on the last release, including the minimum for a tap.</summary>
        public float Power => _power;
        /// <summary>All five generators have compiled. Select a spell and a target before casting.</summary>
        public bool IsReady => Compiled(_fx) && Compiled(_impacts) && Compiled(_breaking) &&
                               Compiled(_energy) && Compiled(_elemental);

        /// <summary>Sets the mix on dedicated AudioSources for impacts, fractures, charge, aura and cast effects.</summary>
        public SpellPlayer(CsoundUnity impacts, CsoundUnity breaking, CsoundUnity energy,
            CsoundUnity elemental, CsoundUnity fx)
        {
            _impacts = impacts;
            _breaking = breaking;
            _energy = energy;
            _elemental = elemental;
            _fx = fx;
#if !UNITY_WEBGL || UNITY_EDITOR
            ConfigureOutput(_impacts, ImpactsLevel);
            ConfigureOutput(_breaking, BreakingLevel);
            _energySource = ConfigureOutput(_energy, ChargeLevel);
            _auraSource = ConfigureOutput(_elemental, AuraLevel);
            ConfigureOutput(_fx, FxLevel);
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static AudioSource ConfigureOutput(CsoundUnity source, float level)
        {
            var output = source ? source.GetComponent<AudioSource>() : null;
            if (output)
            {
                output.mute = false;
                output.volume = level;
            }
            return output;
        }
#endif

        private void SetContinuousLevels(float scale)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (Compiled(_energy)) _energy.SetChannel("outputLevel", _energyOutput * ChargeLevel * scale);
            if (Compiled(_elemental)) _elemental.SetChannel("outputGain", _auraOutput * AuraLevel * scale);
#else
            if (_energySource) _energySource.volume = ChargeLevel * scale;
            if (_auraSource) _auraSource.volume = AuraLevel * scale;
#endif
        }

        // The detonation accent gets the low end to itself: the charge and the aura drop under it
        // and climb back over the length of the accent.
        private void UpdateDuck()
        {
            var elapsed = Time.unscaledTime - _duckStart;
            var dip = elapsed <= DuckHoldSeconds
                ? 1f
                : 1f - Mathf.Clamp01((elapsed - DuckHoldSeconds) / DuckReleaseSeconds);
            if (dip <= 0f) _duckStart = -1f;
            SetContinuousLevels(1f - DuckDepth * dip);
        }

        private static bool Compiled(CsoundUnity instance) => instance && instance.IsInitialized && instance.HasCompiled;

        /// <summary>Call once per Update. Uses unscaled time so the 2D preview can play while the game is paused.</summary>
        public void Tick()
        {
            if (!IsReady)
            {
                _phase = Phase.Idle;
                _charge = 0f;
                _configured = _hasTarget = false;
                return;
            }
            if (_phase == Phase.Charging && _charge < 1f)
            {
                _charge = Mathf.MoveTowards(_charge, 1f, Time.unscaledDeltaTime / Mathf.Max(0.1f, _chargeSeconds));
                _energy.SetChannel("charge", _charge);
                if (_charge >= 1f) _energy.SetChannel("charging", 0f);
            }
            else if (_phase >= Phase.Cast && Time.unscaledTime >= _nextPhase)
            {
                AdvanceCast();
            }

            if (_duckStart >= 0f) UpdateDuck();
        }

        /// <summary>Loads both presets and resets the current gesture. Wait for IsReady before calling.</summary>
        public void SetSpell(SpellDefinition spell)
        {
            if (!spell) throw new ArgumentNullException(nameof(spell));
            if (!spell.auraPreset || !spell.chargePreset)
                throw new ArgumentException("Assign both an aura preset and a charge preset.", nameof(spell));
            SetSpell(spell.element, spell.auraPreset, spell.chargePreset, spell.windupSeconds,
                spell.swingSeconds, spell.burstDelay, spell.strikerOverride, spell.strikerSizeScale);
        }

        internal void SetSpell(SpellElement element, CsoundUnityPreset aura, CsoundUnityPreset charge,
            float chargeSeconds, float swingSeconds, float burstDelay, ImpactBodyAsset strikerOverride, float strikerSizeScale)
        {
            if (!IsReady) return;
            CancelCharge();
            _element = element;
            _strikerOverride = strikerOverride;
            _strikerSizeScale = strikerSizeScale;
            _chargeSeconds = chargeSeconds;
            _swingSeconds = swingSeconds;
            _burstDelay = Mathf.Max(0f, burstDelay);
            _configured = true;
            _elemental.SendScoreEvent("i 97 0 0.001");
            _energy.SendScoreEvent("i 97 0 0.001");
            _fx.SendScoreEvent("i 97 0 0.001");
            _impacts.SendScoreEvent("i 97 0 0.001");
            _breaking.SendScoreEvent("i 97 0 0.001");
            ElementalAuraDefaults.Apply(_elemental);
            _elemental.SetPreset(aura);
            EnergyChargeDefaults.Apply(_energy);
            _energy.SetPreset(charge);
#if UNITY_WEBGL && !UNITY_EDITOR
            _energyOutput = _energy.GetChannelController("outputLevel")?.value ?? 0.72f;
            _auraOutput = _elemental.GetChannelController("outputGain")?.value ?? 0.55f;
            SetContinuousLevels(1f);
#endif
            SetCharge(0f, false);
        }

        /// <summary>Set the continuous bed gain in dB. Use -60 to silence it without muting bursts.</summary>
        public void SetAuraLevel(float decibels)
        {
            if (Compiled(_elemental)) _elemental.SetChannel("bedGainDb", decibels);
        }

        /// <summary>Assigns the struck body, an optional second layer and their shared size multiplier before launch.</summary>
        public void SetTarget(ImpactBodyAsset body, ImpactBodyAsset secondary = null, float size = 1f)
        {
            if (!IsReady || _phase >= Phase.Cast) return;
            _primary = body;
            _secondary = secondary;
            _size = size > 0f ? size : 1f;
            _hasTarget = true;
            _impacts.SendScoreEvent("i 97 0 0.001");
            _breaking.SendScoreEvent("i 97 0 0.001");
            _fx.SendScoreEvent("i 97 0 0.001");
            _impacts.SetChannel("outputGain", 0f);
            _impacts.SetChannel("listen", 0f);
#if UNITY_WEBGL && !UNITY_EDITOR
            _breaking.SetChannel("outputGain", 20f * Mathf.Log10(BreakingLevel));
            _fx.SetChannel("fxGainDb", 20f * Mathf.Log10(FxLevel));
#else
            _breaking.SetChannel("outputGain", 0f);
#endif
            _breaking.SetChannel("listen", 0f);
        }

        /// <summary>Starts a hold from idle. Release with Cast or abandon it with CancelCharge.</summary>
        public void BeginCharge()
        {
            if (!_configured || !_hasTarget || !IsReady || _phase != Phase.Idle) return;
            _phase = Phase.Charging;
            SetCharge(0f, true);
        }

        /// <summary>Resets the gesture and pending stages. Previously emitted one-shots keep their tails.</summary>
        public void CancelCharge()
        {
            _phase = Phase.Idle;
            if (Compiled(_energy)) SetCharge(0f, false);
            if (_duckStart >= 0f)
            {
                _duckStart = -1f;
                SetContinuousLevels(1f);
            }
        }

        private void SetCharge(float charge, bool charging)
        {
            _charge = charge;
            _energy.SetChannel("charge", charge);
            _energy.SetChannel("charging", charging ? 1f : 0f);
        }

        /// <summary>Releases the current charge or taps from idle. Contact follows after flightSeconds of unscaled time.</summary>
        public void Cast(float flightSeconds)
        {
            if (!_configured || !_hasTarget || !IsReady || (_phase != Phase.Charging && _phase != Phase.Idle)) return;
            // Capture the impulse at launch. The target resolves its own profile on contact.
            _contact = SpellDefinition.ResolveContact(_strikerOverride, _strikerSizeScale);
            _power = Mathf.Max(0.24f, _charge);
            var swingTime = (_swingSeconds > 0f ? _swingSeconds : 0.15f) * Mathf.Lerp(1.87f, 1f, _power);
            _fx.SendScoreEvent(FormattableString.Invariant($"i 10 0 {swingTime} {_power} {_swingDirection}"));
            _energy.SendScoreEvent(FormattableString.Invariant($"i 2 0 0.1 {_power}"));
            _swingDirection = -_swingDirection;
            SetCharge(0f, false);
            SetPhase(Phase.Cast, Mathf.Max(0f, flightSeconds));
        }

        private void AdvanceCast()
        {
            var primary = (_primary ? _primary.Resolve() : ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate)).Scaled(_size);
            var hasSecondary = _secondary != null;

            switch (_phase)
            {
                case Phase.Cast:
                    var striker = _contact;
                    var hitForce = Mathf.Lerp(0.70f, 0.96f, _power);
                    var posA = UnityEngine.Random.Range(0.28f, 0.72f);
                    _hits.Hit(_impacts, primary, striker, hitForce, SpellDefinition.ContactSlip, SpellDefinition.ContactArea, posA, 0.52f);
                    if (hasSecondary)
                    {
                        var secondary = _secondary.Resolve().Scaled(_size);
                        _hits.Hit(_impacts, secondary, striker, hitForce * 0.85f, 0.07f, 0.09f, 1f - posA, 0.52f, 0.008f);
                    }
                    if (_power < CriticalCharge)
                        TriggerAura(20, Mathf.Lerp(0.24f, 0.56f, _power), SpellDefinition.ElementDelay);
                    SetPhase(Phase.Impact, _power >= CriticalCharge ? _burstDelay : 0.17f);
                    if (_power >= CriticalCharge && _burstDelay == 0f) Detonate(primary);
                    break;
                case Phase.Impact when _power >= CriticalCharge:
                    Detonate(primary);
                    break;
                default:
                    _phase = Phase.Idle;
                    break;
            }
        }

        private void Detonate(ImpactBodyData primary)
        {
            var breakForce = Mathf.Clamp(Mathf.Lerp(0.72f, 1.0f, _power), 0.45f, 1.0f);
            _hits.Fracture(_breaking, primary, DefaultFloor, breakForce, 1.05f, 0.90f, 0.50f);
            if (_secondary)
            {
                var secondary = _secondary.Resolve().Scaled(_size);
                _hits.Fracture(_breaking, secondary, DefaultFloor, breakForce * 0.88f, 1.00f, 0.85f, 0.56f, 0.014f);
            }
            _fx.SendScoreEvent(FormattableString.Invariant($"i 11 0 0.36 {_power}"));
            _duckStart = Time.unscaledTime;
            TriggerAura(21, _power);
            SetPhase(Phase.Detonation, 0.30f);
        }

        private void SetPhase(Phase phase, float seconds)
        {
            _phase = phase;
            _nextPhase = Time.unscaledTime + seconds;
        }

        private void TriggerAura(int instrument, float strength, float delay = 0f)
        {
            var element = (int)_element;
            var extra = instrument == 21 ? " 0 -1 -1" : " 0";
            _elemental.SendScoreEvent(FormattableString.Invariant($"i {instrument} {delay} 1 {element} {strength}{extra}"));
        }
    }
}
