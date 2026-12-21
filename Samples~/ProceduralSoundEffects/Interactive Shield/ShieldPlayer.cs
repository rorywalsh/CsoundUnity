// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Drives a dedicated shield bus and its generators without a preset browser or input bindings.
    /// Use Tick and Strike for the example damage rules, or Follow and PlayContact for game-owned state.
    /// </summary>
    public sealed class ShieldPlayer
    {
        private readonly CsoundUnity _impacts, _breaking, _energy, _elemental, _bus;
        private readonly ImpactPlayer _hits;
        private readonly HashSet<CsoundUnity> _resetting = new HashSet<CsoundUnity>();
        private readonly List<(CsoundUnity Host, string Score)> _pending = new List<(CsoundUnity, string)>();
        private static int s_nextReset;
        private int _resetId;
        private const float ResetTimeoutSeconds = 2f;
        private double _resetDeadline;
        private const float ImpactWakeDuration = 3.8f;
        private const float BreakWakeDuration = 6.0f;
        private const float EnergyTailDuration = 3.6f;
        private const float ElementalTailDuration = 4.0f;
        private float _lastHitTime = float.NegativeInfinity;
        private float _regenCooldown = 2.0f;
        private float _dischargeGateDuration = 0.6f;
        private float _baseElementalIntensity = 0.75f;
        private float _impactWakeUntil = float.NegativeInfinity;
        private float _breakWakeUntil = float.NegativeInfinity;
        private float _energyWakeUntil = float.NegativeInfinity;
        private float _elementalWakeUntil = float.NegativeInfinity;

        private float _sentCharge = float.NaN;
        private float _sentCharging = float.NaN;
        private float _sentElementalIntensity = float.NaN;
#if UNITY_WEBGL && !UNITY_EDITOR
        private float _energyOutput, _auraOutput;
        private float _lastScale = float.NaN;
        private float _lastGate = float.NaN;
        private bool BusReady => true;
#else
        private bool BusReady => IsReady(_bus);
#endif
        private float _sentBusIntegrity = float.NaN;
        private float _sentBusEnergy = float.NaN;
        private float _sentDischargeGate = float.NaN;

        private static readonly ImpactBodyData DefaultStriker = ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate).Scaled(0.75f);
        private static readonly ImpactBodyData DefaultFloor = ImpactBodyData.FromPresetId(ImpactPairPresetId.StoneSlab);

        /// <summary>Currently loaded sound and behaviour settings. Cleared on Stop.</summary>
        public InteractiveShieldPreset ActivePreset { get; private set; }
        /// <summary>Whether all assigned generators can accept a preset.</summary>
        public bool IsReadyForPreset => IsReady(_impacts) && IsReady(_breaking) && IsReady(_energy) &&
                                        BusReady && (!_elemental || IsReady(_elemental));
        /// <summary>Whether a preset is active and the audio system can accept events.</summary>
        public bool Ready => IsReadyForPreset && ActivePreset;
        /// <summary>Remaining physical strength, normalised from broken to intact.</summary>
        public float Integrity { get; private set; } = 1f;
        /// <summary>Normalised field strength sent to the continuous layers.</summary>
        public float Energy { get; private set; }
        /// <summary>A broken shield ignores strikes until repaired or restored through Follow.</summary>
        public bool IsBroken { get; private set; }
        /// <summary>Enables automatic recharge in Tick. Follow never regenerates energy.</summary>
        public bool AutoRegen { get; set; }
        /// <summary>The selected preset has an audible charge layer.</summary>
        public bool HasEnergy { get; private set; }
        /// <summary>The selected preset has an audible elemental layer.</summary>
        public bool HasElemental { get; private set; }
        /// <summary>Strength of impact modulation on the bus, from zero to one.</summary>
        public float Coupling { get; private set; }
        /// <summary>Common multiplier on both continuous layers.</summary>
        public float ContinuousScale { get; private set; }
        internal float LastEnergyFlash { get; private set; } = float.NegativeInfinity;
        internal float LastBreakFlash { get; private set; } = float.NegativeInfinity;
        internal float GateRemaining { get; private set; }

        /// <summary>Uses the routed bus on native players and direct generator outputs on WebGL.</summary>
        public ShieldPlayer(CsoundUnity impacts, CsoundUnity breaking, CsoundUnity energy,
            CsoundUnity bus, CsoundUnity elemental = null)
        {
            _hits = new ImpactPlayer(Send);
            _impacts = impacts;
            _breaking = breaking;
            _energy = energy;
            _elemental = elemental;
#if UNITY_WEBGL && !UNITY_EDITOR
            _bus = null;
#else
            _bus = bus;
            SetMonitorMute(_impacts, true);
            SetMonitorMute(_breaking, true);
            SetMonitorMute(_energy, true);
            SetMonitorMute(_elemental, true);
            SetMonitorMute(_bus, false);
#endif
        }

        /// <summary>Adjust coupling (0–1) and continuous layer gain (0–2.5) without resetting the preset.</summary>
        public void SetMix(float coupling, float continuousScale)
        {
            if (!Ready) return;
            Coupling = Mathf.Clamp01(coupling);
            ContinuousScale = Mathf.Clamp(continuousScale, 0f, 2.5f);
#if UNITY_WEBGL && !UNITY_EDITOR
            UpdateDirectMix();
#else
            _bus.SetChannel("coupling", Coupling);
            _bus.SetChannel("continuousScale", ContinuousScale);
#endif
        }

        /// <summary>Call once per frame instead of Tick when gameplay owns health and recharge.</summary>
        public void Follow(float integrity, float energy, bool charging)
        {
            if (!Ready) return;
            Integrity = Mathf.Clamp01(integrity);
            IsBroken = Integrity <= 0f;
            Energy = IsBroken ? 0f : Mathf.Clamp01(energy);
            AdvanceGate(Time.unscaledDeltaTime);
            SyncChannels(!IsBroken && charging);
            UpdateGeneratorSleepStates();
        }

        /// <summary>Play one event without calculating damage. Call before Follow on the frame of a fracture.</summary>
        public void PlayContact(float force, bool fracture, bool heavy = false)
        {
            if (!Ready || IsBroken) return;
            force = Mathf.Clamp01(force);
            if (fracture) TriggerBreak(force, heavy);
            else TriggerImpact(force, heavy);
        }

        private void AdvanceGate(float dt)
        {
            if (GateRemaining > 0f)
                GateRemaining = Mathf.Max(0f, GateRemaining - dt);
        }

        /// <summary>Advances example recharge rules using unscaled time. Call once per frame unless using Follow.</summary>
        public void Tick(bool rechargeHeld = false)
        {
            if (!Ready) return;
            var preset = ActivePreset;
            var dt = Time.unscaledDeltaTime;
            AdvanceGate(dt);

            var manualCharging = !IsBroken && rechargeHeld;
            var autoCharging = !IsBroken && AutoRegen && Energy < 1f &&
                               GateRemaining <= 0.05f &&
                               (Time.unscaledTime - _lastHitTime) >= _regenCooldown;

            if (manualCharging)
                Energy = Mathf.MoveTowards(Energy, 1f, dt / Mathf.Max(0.2f, preset.chargeSeconds));
            else if (autoCharging)
                Energy = Mathf.MoveTowards(Energy, 1f, dt * preset.autoRegenRate);

            SyncChannels(manualCharging || autoCharging);
            UpdateGeneratorSleepStates();
        }

        /// <summary>Resets continuous controls and releases processing pauses. Select a preset to resume.</summary>
        public void Stop()
        {
            _pending.Clear();
            _resetting.Clear();
            ActivePreset = null;
            if (IsReady(_bus)) _bus.SetChannel("dischargeGate", 0f);
            GateRemaining = 0f;
            if (IsReady(_energy))
            {
                _energy.SetChannel("charge", 0);
                _energy.SetChannel("charging", 0);
            }
            if (IsReady(_elemental))
            {
                _elemental.SetChannel("intensity", 0);
            }
            if (_impacts) _impacts.pauseProcessing = false;
            if (_breaking) _breaking.pauseProcessing = false;
            if (_energy) _energy.pauseProcessing = false;
            if (_elemental) _elemental.pauseProcessing = false;
        }

        /// <summary>Applies a hit with force clamped to 0.1–1. A heavy hit deals more damage.</summary>
        public void Strike(float force, bool heavy = false)
        {
            if (!Ready || IsBroken) return;

            var preset = ActivePreset;
            force = Mathf.Clamp(force, 0.1f, 1f);
            _lastHitTime = Time.unscaledTime;
            _regenCooldown = preset.autoRegenDelay;

            var rawDamage = (heavy ? 0.42f : 0.20f) * (0.45f + 0.90f * force) / Mathf.Max(0.2f, preset.toughness);

            var prevEnergy = Energy;
            var physicalDamage = rawDamage;
            var barrierCollapsed = false;

            if (Energy > 0.005f)
            {
                LastEnergyFlash = Time.unscaledTime;
                var absorbed = Mathf.Min(Energy, rawDamage * 0.85f);
                Energy = Mathf.Max(0f, Energy - absorbed);
                physicalDamage = Mathf.Max(rawDamage * 0.15f, rawDamage - absorbed);

                if (Energy <= 0.001f && prevEnergy > 0.02f)
                {
                    Energy = 0f;
                    barrierCollapsed = true;
                    _regenCooldown = preset.collapseRegenDelay;
                }
                else
                {
                    if (HasEnergy && IsReady(_energy))
                    {
                        var sparkGain = Mathf.Clamp(0.45f + 0.55f * force, 0.35f, 1f);
                        var sparkTone = Control(_energy, "sparkTone", 0.45f);
                        WakeGenerator(_energy, ref _energyWakeUntil, EnergyTailDuration);
                        Send(_energy, FormattableString.Invariant(
                            $"i 3 0 0.06 {prevEnergy} {sparkGain} {sparkTone}"));
                    }
                    TriggerElementalSurge(Mathf.Clamp(0.55f + 0.50f * force, 0.4f, 1.1f));
                }
            }

            Integrity = Mathf.Max(0f, Integrity - physicalDamage);

            var fracture = Integrity <= 0.001f;
            if (barrierCollapsed)
            {
                FireDischargeEvent(Mathf.Clamp(Mathf.Max(0.82f, prevEnergy * 1.15f), 0.75f, 1f));
                if (!fracture) TriggerElementalBurst(Mathf.Clamp(0.85f + 0.25f * force, 0.75f, 1.15f));
            }

            SyncChannels(charging: false);

            PlayContact(force, fracture, heavy);
        }

        /// <summary>Releases the field when the shield is intact and has at least 8% energy.</summary>
        public void Discharge()
        {
            if (!Ready || IsBroken || Energy < 0.08f) return;

            var preset = ActivePreset;
            var power = Energy;
            Energy = 0f;
            _lastHitTime = Time.unscaledTime;
            _regenCooldown = preset.collapseRegenDelay;
            LastEnergyFlash = Time.unscaledTime;

            FireDischargeEvent(power);
            TriggerElementalBurst(Mathf.Clamp(0.70f + 0.45f * power, 0.65f, 1.15f));
            SyncChannels(charging: false);
        }

        /// <summary>Restores full integrity and the starting energy of the active preset.</summary>
        public void Repair()
        {
            var preset = ActivePreset;
            if (preset == null) return;
            Integrity = 1f;
            Energy = preset.startEnergy;
            IsBroken = false;
            GateRemaining = 0f;
            _regenCooldown = preset.autoRegenDelay;
            _lastHitTime = Time.unscaledTime;
            SyncChannels(charging: false);
        }

        /// <summary>After IsReadyForPreset, load the asset and restore its initial integrity and energy.</summary>
        public void SelectPreset(InteractiveShieldPreset preset)
        {
            if (!preset || !IsReadyForPreset) return;
            _pending.Clear();
            _resetting.Clear();
            // The token must be exactly representable even when MYFLT is a float.
            _resetId = s_nextReset = s_nextReset % 0xFFFFFF + 1;
            _resetDeadline = Time.realtimeSinceStartupAsDouble + ResetTimeoutSeconds;
            var reset = FormattableString.Invariant($"i 97 0 0.001 {_resetId}");
            ActivePreset = preset;
            _sentBusIntegrity = _sentBusEnergy = _sentDischargeGate = float.NaN;
            if (IsReady(_impacts))
            {
                ResetGenerator(_impacts, reset);
                _impacts.SetChannel("outputGain", 0f);
                _impacts.SetChannel("listen", 0f);
            }
            if (IsReady(_breaking))
            {
                ResetGenerator(_breaking, reset);
                _breaking.SetChannel("outputGain", 0f);
                _breaking.SetChannel("listen", 0f);
                ApplyOverrides(_breaking, preset.breakOverrides);
            }
            if (IsReady(_energy)) ResetGenerator(_energy, reset);
            if (IsReady(_elemental)) ResetGenerator(_elemental, reset);
            if (IsReady(_bus)) _bus.SendScoreEvent("i 97 0 0.001");

            HasEnergy = preset.energyPreset != null && preset.energyLevel > 0.001f && IsReady(_energy);
            if (HasEnergy)
            {
                EnergyChargeDefaults.Apply(_energy);
                _energy.SetPreset(preset.energyPreset);
                ApplyOverrides(_energy, preset.energyOverrides);
            }
            else if (IsReady(_energy))
            {
                _energy.SetChannel("charge", 0f);
                _energy.SetChannel("charging", 0f);
            }
            _sentCharge = float.NaN;
            _sentCharging = float.NaN;

            HasElemental = preset.elementalPreset != null && preset.elementalLevel > 0.001f && IsReady(_elemental);
            if (HasElemental)
            {
                ElementalAuraDefaults.Apply(_elemental);
                _elemental.SetPreset(preset.elementalPreset);
                ApplyOverrides(_elemental, preset.elementalOverrides);
                _baseElementalIntensity = Control(_elemental, "intensity", 0.75f);
            }
            else if (IsReady(_elemental))
            {
                _baseElementalIntensity = 0f;
                _elemental.SetChannel("intensity", 0f);
            }
            _sentElementalIntensity = float.NaN;

#if UNITY_WEBGL && !UNITY_EDITOR
            _energyOutput = Control(_energy, "outputLevel", 0.72f);
            _auraOutput = Control(_elemental, "outputGain", 0.55f);
            _lastScale = float.NaN;
            GateRemaining = 0f;
            _impacts.SetChannel("outputGain", DirectGainDb(preset.impactLevel));
            _breaking.SetChannel("outputGain", DirectGainDb(preset.breakLevel));
#else
            _bus.SetChannel("impactLevel", preset.impactLevel);
            _bus.SetChannel("breakLevel", preset.breakLevel);
            _bus.SetChannel("energyLevel", HasEnergy ? preset.energyLevel : 0f);
            _bus.SetChannel("elementalLevel", HasElemental ? preset.elementalLevel : 0f);
            _bus.SetChannel("dischargeGain", HasEnergy ? preset.dischargeGain : 0f);
#endif
            SetMix(preset.coupling, 1f);

            var now = Time.unscaledTime;
            _impactWakeUntil = float.NegativeInfinity;
            _breakWakeUntil = float.NegativeInfinity;
            _energyWakeUntil = (HasEnergy && preset.startEnergy > 0.001f) ? now + EnergyTailDuration : float.NegativeInfinity;
            _elementalWakeUntil = (HasElemental && preset.startEnergy > 0.001f) ? now + ElementalTailDuration : float.NegativeInfinity;

            AutoRegen = preset.startEnergy > 0.05f;
            Repair();
            UpdateGeneratorSleepStates();
        }

        private void ResetGenerator(CsoundUnity host, string reset)
        {
            _resetting.Add(host);
            host.SendScoreEvent(reset);
            host.pauseProcessing = false;
        }

        // A reset cancels future notes too, so a score delay alone cannot protect the first hit.
        private void Send(CsoundUnity host, string score)
        {
            if (_resetting.Contains(host)) _pending.Add((host, score));
            else host.SendScoreEvent(score);
        }

        private bool KeepAwakeForReset(CsoundUnity host, ref float wakeUntil, float tailSeconds)
        {
            if (!_resetting.Contains(host)) return false;
            var complete = host.GetChannel("presetResetDone") == _resetId;
            if (!complete && Time.realtimeSinceStartupAsDouble < _resetDeadline) return true;

            _resetting.Remove(host);
            if (!complete)
                Debug.LogWarning($"ShieldPlayer: {host.csoundFileName} did not confirm the preset reset. " +
                                 "Check audio processing and refresh the CSD. Discarding pending sounds.");

            var sent = false;
            for (var i = 0; i < _pending.Count;)
            {
                if (_pending[i].Host != host)
                {
                    i++;
                    continue;
                }
                if (complete)
                {
                    host.SendScoreEvent(_pending[i].Score);
                    sent = true;
                }
                _pending.RemoveAt(i);
            }
            if (sent) wakeUntil = Mathf.Max(wakeUntil, Time.unscaledTime + tailSeconds);
            return sent;
        }

        private void WakeGenerator(CsoundUnity instance, ref float wakeUntil, float duration)
        {
            if (!instance) return;
            if (instance.pauseProcessing) instance.pauseProcessing = false;
            var target = Time.unscaledTime + duration;
            if (target > wakeUntil) wakeUntil = target;
        }

        private void UpdateGeneratorSleepStates()
        {
            var now = Time.unscaledTime;

            if (_impacts) _impacts.pauseProcessing = !KeepAwakeForReset(_impacts, ref _impactWakeUntil, ImpactWakeDuration)
                && now > _impactWakeUntil;
            if (_breaking) _breaking.pauseProcessing = !KeepAwakeForReset(_breaking, ref _breakWakeUntil, BreakWakeDuration)
                && now > _breakWakeUntil;

            if (_energy)
            {
                var energyActive = HasEnergy && (Energy > 0.001f || GateRemaining > 0f);
                if (energyActive) _energyWakeUntil = now + EnergyTailDuration;
                _energy.pauseProcessing = !KeepAwakeForReset(_energy, ref _energyWakeUntil, EnergyTailDuration)
                    && (!HasEnergy || now > _energyWakeUntil);
            }

            if (_elemental)
            {
                var elActive = HasElemental && !IsBroken && Energy > 0.001f;
                if (elActive) _elementalWakeUntil = now + ElementalTailDuration;
                _elemental.pauseProcessing = !KeepAwakeForReset(_elemental, ref _elementalWakeUntil, ElementalTailDuration)
                    && (!HasElemental || now > _elementalWakeUntil);
            }
        }

        private void FireDischargeEvent(float power)
        {
            var actualSeconds = 0.55f;
            if (HasEnergy && IsReady(_energy))
            {
                WakeGenerator(_energy, ref _energyWakeUntil, EnergyTailDuration + 1.2f);
                var dischargeMs = Control(_energy, "dischargeMs", 540f);
                actualSeconds = Mathf.Clamp(dischargeMs * 0.001f * (0.55f + 0.45f * power), 0.15f, 1.15f);
                Send(_energy, FormattableString.Invariant($"i 2 0 1 {Mathf.Clamp01(power)}"));
            }

            _dischargeGateDuration = Mathf.Max(actualSeconds + 0.20f, HasElemental ? 1.15f : 0.35f);
            GateRemaining = _dischargeGateDuration;

            if (IsReady(_bus))
            {
                _sentDischargeGate = 1f;
                _bus.SetChannel("dischargeGate", 1f);
            }
        }

        private void TriggerElementalSurge(float strength)
        {
            if (!HasElemental || !IsReady(_elemental)) return;
            WakeGenerator(_elemental, ref _elementalWakeUntil, ElementalTailDuration);
            var elIdx = Mathf.Clamp(Mathf.RoundToInt(Raw(_elemental, "element", 0f)), 0, 5);
            Send(_elemental, FormattableString.Invariant($"i 20 0 1 {elIdx} {strength:0.###}"));
        }

        private void TriggerElementalBurst(float strength)
        {
            if (!HasElemental || !IsReady(_elemental)) return;
            WakeGenerator(_elemental, ref _elementalWakeUntil, ElementalTailDuration);
            var elIdx = Mathf.Clamp(Mathf.RoundToInt(Raw(_elemental, "element", 0f)), 0, 5);
            Send(_elemental, FormattableString.Invariant($"i 21 0 1 {elIdx} {strength:0.###}"));
        }

        private void TriggerImpact(float force, bool heavy)
        {
            WakeGenerator(_impacts, ref _impactWakeUntil, ImpactWakeDuration);
            var preset = ActivePreset;
            if (preset == null) return;

            var scale = Mathf.Clamp(preset.bodySizeScale > 0.05f ? preset.bodySizeScale : 1f, 0.4f, 2.0f);
            var primary = (preset.shieldBody ? preset.shieldBody.Resolve() : ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate)).Scaled(scale);
            var striker = preset.strikerBody ? preset.strikerBody.Resolve() : DefaultStriker;

            // Low integrity makes the shield sound tighter and slightly brighter under stress.
            primary.decay = Mathf.Max(0.03f, primary.decay * (0.68f + 0.32f * Integrity));
            primary.brightness = Mathf.Clamp01(primary.brightness + (1f - Integrity) * 0.18f);

            var hitForce = Mathf.Clamp01(force * (heavy ? 1.18f : 0.92f));
            var slip = heavy ? UnityEngine.Random.Range(0.05f, 0.18f) : UnityEngine.Random.Range(0.10f, 0.30f);
            var area = heavy ? 0.34f : 0.20f;
            var posA = UnityEngine.Random.Range(0.24f, 0.76f);
            var posB = UnityEngine.Random.Range(0.35f, 0.72f);

            _hits.Hit(_impacts, primary, striker, hitForce, slip, area, posA, posB, 0f);

            if (preset.secondaryBody != null)
            {
                var secondary = preset.secondaryBody.Resolve().Scaled(scale);
                secondary.decay = Mathf.Max(0.03f, secondary.decay * (0.70f + 0.30f * Integrity));
                _hits.Hit(_impacts, secondary, striker, hitForce * 0.82f, slip * 0.85f, area, 1f - posA, posB, 0.006f);
            }
        }

        private void TriggerBreak(float force, bool heavy)
        {
            WakeGenerator(_breaking, ref _breakWakeUntil, BreakWakeDuration);
            Integrity = 0f;
            IsBroken = true;
            LastBreakFlash = Time.unscaledTime;

            if (Energy > 0.02f)
            {
                var remaining = Mathf.Max(0.75f, Energy);
                Energy = 0f;
                FireDischargeEvent(remaining);
            }
            if (HasElemental)
            {
                _dischargeGateDuration = Mathf.Max(_dischargeGateDuration, 1.25f);
                GateRemaining = Mathf.Max(GateRemaining, _dischargeGateDuration);
                TriggerElementalBurst(1.05f);
            }
            SyncChannels(charging: false);

            var preset = ActivePreset;
            if (preset == null) return;

            var scale = Mathf.Clamp(preset.bodySizeScale > 0.05f ? preset.bodySizeScale : 1f, 0.4f, 2.0f);
            var primary = (preset.shieldBody ? preset.shieldBody.Resolve() : ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate)).Scaled(scale);
            var breakForce = Mathf.Clamp(0.62f + 0.38f * force * (heavy ? 1.15f : 1f), 0.35f, 1.0f);
            var frangibility = Mathf.Clamp(preset.frangibility > 0.01f ? preset.frangibility : 1f, 0.2f, 2.2f);
            var pan = UnityEngine.Random.Range(0.43f, 0.57f);

            _hits.Fracture(_breaking, primary, DefaultFloor, breakForce, frangibility, 0.85f, pan, 0f);

            if (preset.secondaryBody != null)
            {
                var secondary = preset.secondaryBody.Resolve().Scaled(scale);
                _hits.Fracture(_breaking, secondary, DefaultFloor, breakForce * 0.86f, frangibility, 0.80f, Mathf.Clamp(pan + 0.08f, 0.1f, 0.9f), 0.014f);
            }
        }

        private void SyncChannels(bool charging)
        {
            if (HasEnergy && IsReady(_energy))
            {
                var chargingVal = charging ? 1f : 0f;
                if (_sentCharge != Energy)
                {
                    _sentCharge = Energy;
                    _energy.SetChannel("charge", Energy);
                }
                if (_sentCharging != chargingVal)
                {
                    _sentCharging = chargingVal;
                    _energy.SetChannel("charging", chargingVal);
                }
            }

            if (IsReady(_elemental))
            {
                var targetElInt = (!HasElemental || IsBroken || Energy <= 0.001f)
                    ? 0f
                    : _baseElementalIntensity * (0.18f + 0.82f * Energy);
                if (float.IsNaN(_sentElementalIntensity) || Mathf.Abs(_sentElementalIntensity - targetElInt) > 0.004f ||
                    (targetElInt == 0f && _sentElementalIntensity != 0f))
                {
                    _sentElementalIntensity = targetElInt;
                    _elemental.SetChannel("intensity", targetElInt);
                }
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            UpdateDirectMix();
#endif
            if (IsReady(_bus))
            {
                if (_sentBusIntegrity != Integrity)
                {
                    _sentBusIntegrity = Integrity;
                    _bus.SetChannel("integrity", Integrity);
                }
                if (_sentBusEnergy != Energy)
                {
                    _sentBusEnergy = Energy;
                    _bus.SetChannel("energy", Energy);
                }

                var gate = GateRemaining <= 0f
                    ? 0f
                    : Mathf.Clamp01(GateRemaining / Mathf.Min(0.18f, _dischargeGateDuration));
                if (float.IsNaN(_sentDischargeGate) || Mathf.Abs(_sentDischargeGate - gate) > 0.005f || (gate == 0f && _sentDischargeGate != 0f))
                {
                    _sentDischargeGate = gate;
                    _bus.SetChannel("dischargeGate", gate);
                }
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // Four independent browser outputs share headroom. Keep the preset trims separate
        // from the live controls so subsequent slider changes never compound a previous gain.
        private const float DirectTrim = 0.35f;
        private static float DirectGainDb(float gain) =>
            Mathf.Clamp(20f * Mathf.Log10(Mathf.Max(0.001f, gain * DirectTrim)), -24f, 12f);

        private void UpdateDirectMix()
        {
            var gate = Mathf.Clamp01(GateRemaining / 0.18f);
            if (_lastScale == ContinuousScale && _lastGate == gate) return;
            _lastScale = ContinuousScale;
            _lastGate = gate;
            if (HasEnergy)
            {
                var level = ActivePreset.energyLevel * ContinuousScale;
                var gain = Mathf.Lerp(level, Mathf.Max(level, ActivePreset.dischargeGain), gate);
                _energy.SetChannel("outputLevel", Mathf.Clamp01(_energyOutput * gain * DirectTrim));
            }
            if (HasElemental)
            {
                var gain = ActivePreset.elementalLevel * ContinuousScale * (1f + 0.65f * gate);
                _elemental.SetChannel("outputGain", Mathf.Min(1.5f, _auraOutput * gain * DirectTrim));
            }
        }
#endif

        private static bool IsReady(CsoundUnity instance) =>
            instance && instance.IsInitialized && instance.HasCompiled;

        private static void SetMonitorMute(CsoundUnity instance, bool muted)
        {
            if (!instance) return;
            var src = instance.GetComponent<AudioSource>();
            if (src) src.mute = muted;
        }

        private static void ApplyOverrides(CsoundUnity csound, ShieldChannelOverride[] overrides)
        {
            if (!IsReady(csound) || overrides == null) return;
            for (var i = 0; i < overrides.Length; i++)
            {
                if (!string.IsNullOrEmpty(overrides[i].channel))
                    csound.SetChannel(overrides[i].channel, overrides[i].value);
            }
        }

        private static float Control(CsoundUnity csound, string channel, float fallback)
        {
            if (!csound) return fallback;
            var controller = csound.GetChannelController(channel);
            return controller != null ? (float)controller.CsoundValue : fallback;
        }

        private static float Raw(CsoundUnity csound, string channel, float fallback)
        {
            if (!csound) return fallback;
            var controller = csound.GetChannelController(channel);
            return controller != null ? controller.value : fallback;
        }
    }
}
