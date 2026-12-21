// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// The projectile supplies a silent contact. The target supplies the resonator, and the
    /// caster schedules the elemental voice on the same target when the projectile lands.
    /// </summary>
    public sealed class SpellTarget : MonoBehaviour
    {
        [Tooltip("Resonating body read at each impact. If empty, the target sounds like a steel plate.")]
        [SerializeField] private ImpactBodyAsset _profile;
        [Tooltip("Strength of the material response to a spell, from silent to full force.")]
        [SerializeField, Range(0f, 1f)] private float _impactForce = 0.85f;

        private ElementalAuraVoices _burstVoices;
        private ImpactAudioEngine _engine;
        private bool _initialized;
        private ImpactBodyData _fallbackBody;
        private float _force;

        /// <summary>Identifies this target for as long as it is in the scene, wherever it sits
        /// in the roster.</summary>
        public int Id { get; private set; }

        /// <summary>Binds the target ID and acoustic profile to the shared impact engine.</summary>
        public void Initialize(int id, ImpactAudioEngine engine, ImpactBodyData body, float force)
        {
            _profile = null;
            Bind(id, engine, body, force);
        }

        internal void BindToArena(int id, ImpactAudioEngine engine, ImpactBodyAsset armour)
        {
            if (armour) _profile = armour;
            Bind(id, engine, ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate), _impactForce);
        }

        private void Bind(int id, ImpactAudioEngine engine, ImpactBodyData fallback, float force)
        {
            _initialized = true;
            Id = id;
            _engine = engine;
            _fallbackBody = fallback;
            _force = Mathf.Clamp01(force);
        }

        internal void PlayBurst(ElementalAuraVoices voices, SpellProjectile orb)
        {
            _burstVoices = voices;
            voices.Burst(transform, orb.Element, 0.32f, orb.BurstPitch, orb.BurstBrightness, SpellDefinition.ElementDelay);
        }

        private void OnDisable()
        {
            if (_burstVoices) _burstVoices.DetachFrom(transform);
            // Detaching twice costs nothing: the arena detaches its own targets before destroying
            // them, and by then no emitter is following this transform any more.
            if (_engine) _engine.DetachFrom(transform);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!collision.rigidbody ||
                !collision.rigidbody.TryGetComponent<SpellProjectile>(out var projectile))
            {
                return;
            }

            // Finish answers false for a projectile that has already landed or expired, so a
            // second contact does not strike the armour twice.
            if (!projectile.Finish(this)) return;
            if (!_initialized)
            {
                _engine = ImpactAudioEngine.Instance;
                _fallbackBody = ImpactBodyData.FromPresetId(ImpactPairPresetId.SteelPlate);
                _force = _impactForce;
            }
            if (_engine == null) return;

            var contactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            var striker = projectile.HasCustomStriker
                ? projectile.CustomStriker
                : SpellDefinition.DefaultContact;
            striker.level = 0f;
            var hit = new ImpactCollisionParams
            {
                force = _force,
                slip = SpellDefinition.ContactSlip,
                area = SpellDefinition.ContactArea,
                posA = Random.Range(0.28f, 0.72f),
                posB = 0.52f
            };
            // The common owner keeps the hit on one emitter even in SplitBodies mode.
            var body = _profile ? _profile.Resolve() : _fallbackBody;
            _engine.PlayCollision(body, transform, contactPoint, striker, transform, contactPoint, hit);
        }
    }
}
