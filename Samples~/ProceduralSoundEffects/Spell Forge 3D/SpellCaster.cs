// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Single-projectile caster. Assign one shared Spell Audio Engine to all casters.
    /// Call CastAt from gameplay, or assign a target and invoke Cast from a UnityEvent.
    /// </summary>
    public sealed class SpellCaster : MonoBehaviour
    {
        [Tooltip("Drag the scene's Spell Audio Engine here. All casters can share it.")]
        [SerializeField] private SpellAudioEngine _voices;
        [Tooltip("Sets the charge, elemental sound, flight colour and silent contact profile.")]
        [SerializeField] private SpellDefinition _spell;
        [Tooltip("An orb with a Rigidbody, Renderer and Collider. Reserve one per caster.")]
        [SerializeField] private SpellProjectile _orb;
        [Tooltip("Optional target for Cast(). CastAt accepts a target directly.")]
        [SerializeField] private SpellTarget _target;
        [Tooltip("Projectile speed in world units per second.")]
        [SerializeField, Min(0.1f)] private float _speed = 12f;

        private ChargeLease _lease = ChargeLease.Invalid;
        private SpellTarget _aim;
        private SpellDefinition _active;
        private AuraBedSettings _aura;
        private EnergyChargeSettings _charge;
        private float _elapsed;
        private bool _charging;
        private bool _bed;
        private static int _nextBedId;
        private int _bedId;

        /// <summary>Whether the caster can attempt another shot. Pools can still refuse a request when full.</summary>
        public bool IsReady => isActiveAndEnabled && _spell && _orb && _voices && _voices.IsReady &&
                               !_charging && !_orb.Flying;

        /// <summary>Bind an instantiated caster to the scene pools and a dry spell definition between shots.</summary>
        public bool Configure(SpellAudioEngine voices, SpellDefinition spell)
        {
            if (!voices || !spell || !_orb || _charging || _orb.Flying) return false;
            ReleaseVoices();
            _voices = voices;
            _spell = spell;
            return true;
        }

        private void Awake()
        {
            // Reserve negative IDs below -1 so arena roster IDs cannot alias a prefab bed.
            _bedId = -2 - _nextBedId++;
            if (_orb) _orb.Initialize(Landed);
        }

        // The counter is static, so with domain reload turned off it would carry on from where the
        // previous play session left it.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetBedIds() => _nextBedId = 0;

        private void Update()
        {
            // One engine in a scene is not ambiguous, so a caster dropped in without a reference
            // finds it. Looked up here and not in Awake because the engine publishes itself when it
            // is enabled, which can happen after this component has woken.
            if (!_voices) _voices = SpellAudioEngine.Instance;

            if (_charging)
            {
                if (!_aim || !_aim.isActiveAndEnabled || !_voices || !_voices.IsReady || !_active)
                {
                    EndCharge(false);
                    return;
                }
                _elapsed += Time.deltaTime;
                var progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, _active.windupSeconds));
                _voices.charge.UpdateCharge(_lease, progress, true);
                if (progress >= 1f) Launch();
            }
            else if (IsReady && _active != _spell) Prepare();
        }

        private void Prepare()
        {
            _active = _spell;
            _aura = AuraBedSettings.FromPreset(_active.auraPreset);
            _charge = EnergyChargeSettings.FromPreset(_active.chargePreset);
            if (_bed) _voices.aura.ChangeBed(_bedId, _aura);
            else _bed = _voices.aura.Bed(_bedId, transform, _aura);
        }

        /// <summary>Launch at the assigned target from a UnityEvent or the component menu in Play mode.</summary>
        [ContextMenu("Cast")]
        public void Cast()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("Cast only does something in Play mode.", this);
                return;
            }
            if (!CastAt(_target)) Debug.LogWarning(WhyNothingHappened(), this);
        }

        // Cast is something the user asked for by hand, so a refusal says which piece is missing.
        // CastAt stays quiet: gameplay calls it every frame and a refusal there is ordinary.
        private string WhyNothingHappened()
        {
            if (!_orb) return "Assign an orb: a Spell Projectile instance reserved for this caster.";
            if (!_spell) return "Assign a Spell Definition.";
            if (!_voices) return "No Spell Audio Engine in the scene. Drag the prefab in, or assign one.";
            if (!_voices.IsReady) return "The Spell Audio Engine is still starting up. Try again in a moment.";
            if (!_target) return "Assign a target, or call CastAt with one.";
            if (!_target.isActiveAndEnabled) return "The assigned target is disabled.";
            if (_charging) return "This caster is already charging a spell.";
            if (_orb.Flying) return "This caster's orb is still in flight.";
            return "No charge voice was free. Raise the pool, or cast less often.";
        }

        /// <summary>Returns false while busy, without a valid target, or if no charge voice is available.</summary>
        public bool CastAt(SpellTarget target)
        {
            if (!IsReady || !target || !target.isActiveAndEnabled) return false;
            if (_active != _spell || !_bed) Prepare();
            _lease = _voices.charge.BeginCharge(transform, _charge);
            if (!_lease.IsValid) return false;
            _aim = target;
            _elapsed = 0f;
            _charging = true;
            return true;
        }

        private void EndCharge(bool discharge)
        {
            if (_voices && _voices.charge && _lease.IsValid)
                _voices.charge.EndCharge(_lease, discharge, discharge ? 1f : 0f);
            _lease = ChargeLease.Invalid;
            _aim = null;
            _charging = false;
        }

        private void Launch()
        {
            var origin = transform.position;
            var direction = _aim.transform.position - origin;
            if (direction.sqrMagnitude < SpellDefinition.MinThrowDistance * SpellDefinition.MinThrowDistance)
            {
                // A zero velocity would leave the orb standing inside the caster until it expires,
                // so the wind-up fades out and nothing is thrown or heard.
                EndCharge(false);
                Debug.LogWarning("The target sits on the caster, so there is nothing to throw at. Move them apart.", this);
                return;
            }
            EndCharge(true);
            _voices.launch.Throw(transform, _active.launchColour);
            var speed = Mathf.Max(0.1f, _speed);
            var lifetime = direction.magnitude / speed + 1f;
            _orb.Launch(origin, direction.normalized * speed, _bedId, (int)_active.element,
                lifetime, _aura.pitch, _aura.brightness, true, _active.ResolveStriker());
            _voices.flight.Lend(_orb.transform, _active.launchColour, lifetime, _aura);
        }

        private void Landed(SpellProjectile orb, int id)
        {
            if (!_voices) return;
            if (_voices.flight) _voices.flight.Return(orb.transform);
            if (orb.HitTarget && _voices.aura)
                orb.HitTarget.PlayBurst(_voices.aura, orb);
        }

        private void OnDisable()
        {
            EndCharge(false);
            if (_orb && _orb.Flying) _orb.Finish(-1);
            ReleaseVoices();
        }

        private void ReleaseVoices()
        {
            if (_voices)
            {
                if (_voices.aura && _bed) _voices.aura.StopBed(_bedId);
                if (_voices.launch) _voices.launch.DetachFrom(transform);
                if (_voices.charge) _voices.charge.DetachFrom(transform);
            }
            _bed = false;
            _active = null;
        }
    }
}
