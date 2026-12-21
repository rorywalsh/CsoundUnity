// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using Csound.Unity.Utilities;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Snapshot of a physical impact dispatched by <see cref="ImpactSurface"/>, published via
    /// <see cref="ImpactSurface.OnImpact"/> for gameplay listeners (fracture/breaking thresholds,
    /// damage, particle sparks, splash VFX).
    /// </summary>
    public readonly struct ImpactHitInfo
    {
        /// <summary>Acoustic profile of the body receiving the callback.</summary>
        public readonly ImpactBodyData SelfBody;
        /// <summary>Contact partner, including the fallback profile for an unconfigured collider.</summary>
        public readonly ImpactBodyData OtherBody;
        /// <summary>Component on the other body, if present.</summary>
        public readonly ImpactSurface OtherSurface;
        /// <summary>Force, slip, contact area and strike positions for this hit.</summary>
        public readonly ImpactCollisionParams Collision;
        /// <summary>Contact location in world space.</summary>
        public readonly Vector3 WorldPoint;
        /// <summary>Contact normal as seen by this body.</summary>
        public readonly Vector3 Normal;
        /// <summary>Speed used for the break threshold and integrity loss, in metres per second.</summary>
        public readonly float EffectiveSpeed;

        public ImpactHitInfo(
            ImpactBodyData selfBody,
            ImpactBodyData otherBody,
            ImpactSurface otherSurface,
            ImpactCollisionParams collision,
            Vector3 worldPoint,
            Vector3 normal,
            float effectiveSpeed)
        {
            SelfBody = selfBody;
            OtherBody = otherBody;
            OtherSurface = otherSurface;
            Collision = collision;
            WorldPoint = worldPoint;
            Normal = normal;
            EffectiveSpeed = effectiveSpeed;
        }
    }
    /// <summary>
    /// Drop-in physics impact component for any colliding GameObject (dynamic props like a ball
    /// or bucket, static surfaces like floors and walls, or trigger volumes like a water pond).
    /// <para>
    /// Attach this alongside a <see cref="Collider"/> (and optional <see cref="Rigidbody"/>).
    /// This component never owns a <see cref="CsoundUnity"/> instance: it extracts physical
    /// collision quantities (normal speed, tangential slip, contact area, center-vs-corner hit
    /// position, and body mass) and sends ONE paired collision to the scene's shared
    /// <see cref="ImpactAudioEngine"/>.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ImpactSurface : MonoBehaviour
    {
        [Header("Acoustic Body")]
        [Tooltip("Optional shared ImpactBodyAsset ScriptableObject. Takes precedence over Built-In Preset unless Use Custom Body is enabled.")]
        [SerializeField] private ImpactBodyAsset _bodyAsset;

        [Tooltip("Built-in physical preset used when no ImpactBodyAsset is assigned.")]
        [SerializeField] private ImpactPairPresetId _builtInPreset = ImpactPairPresetId.WoodBlock;

        [Tooltip("Override asset/preset with the inline Custom Body values below.")]
        [SerializeField] private bool _useCustomBody;

        [Tooltip("Inline body values, used when Use Custom Body is enabled.")]
        [SerializeField] private ImpactBodyData _customBody = ImpactBodyData.FromPresetId(ImpactPairPresetId.WoodBlock);

        [Header("Per-Instance Scaling")]
        [Tooltip("Geometric size multiplier (>1 = larger/lower pitch, <1 = smaller/higher pitch).")]
        [SerializeField, Range(0.25f, 4f)] private float _sizeScale = 1f;

        [Tooltip("Ring / splash decay multiplier.")]
        [SerializeField, Range(0.15f, 4f)] private float _ringScale = 1f;

        [Tooltip("Acoustic radiation gain multiplier.")]
        [SerializeField, Range(0.1f, 4f)] private float _levelScale = 1f;

        [Tooltip("When true, dynamic Rigidbodies supply their physical Rigidbody.mass to Csound; static surfaces use Static Mass.")]
        [SerializeField] private bool _syncMassFromRigidbody = true;

        [Tooltip("Effective immovable mass (kg) used when this surface has no dynamic Rigidbody (floors, walls, ponds).")]
        [SerializeField, Range(1f, 30f)] private float _staticMass = 25f;

        [Header("Spatial & Trigger Behaviour")]
        [Tooltip("Optional explicit engine reference. Leave it empty to use the scene's ImpactAudioEngine.")]
        [SerializeField] private ImpactAudioEngine _engine;

        private bool _saidThereIsNoEngine;

        [Tooltip("Follow this Transform while ringing when it is a moving Rigidbody. Static surfaces always ring at the contact point.")]
        [SerializeField] private bool _followWhenDynamic = true;

        [Tooltip("Enable for trigger colliders such as water ponds, puddles, or magic shields so passing objects trigger an impact.")]
        [SerializeField] private bool _triggerOnEnter;

        [Tooltip("If colliding with a Collider that has no ImpactSurface, still synthesize against Untagged Fallback Preset.")]
        [SerializeField] private bool _playAgainstUntaggedColliders = true;

        [Tooltip("Body assumed for a Collider that has no ImpactSurface of its own.")]
        [SerializeField] private ImpactPairPresetId _untaggedFallbackPreset = ImpactPairPresetId.StoneSlab;

        [Header("Velocity & Anti-Chatter")]
        [Tooltip("Minimum impact speed (m/s) required to trigger sound.")]
        [SerializeField, Min(0.01f)] private float _minImpactSpeed = 0.14f;

        [Tooltip("Impact speed (m/s) that maps to full force = 1.0.")]
        [SerializeField, Min(0.5f)] private float _maxImpactSpeed = 10f;

        [Tooltip("Perceptual velocity curve (<1 gives more presence to soft bounces; 1 is linear).")]
        [SerializeField, Range(0.3f, 2f)] private float _forceCurve = 0.55f;

        [Tooltip("Minimum Csound force (0..1) applied to impacts that pass the speed threshold so delicate settling taps remain audible.")]
        [SerializeField, Range(0.02f, 0.35f)] private float _minAudibleForce = 0.14f;

        [Tooltip("Minimum seconds between repeated impacts against the exact same collider (prevents resting-contact jitter).")]
        [SerializeField, Range(0.005f, 0.25f)] private float _pairCooldown = 0.032f;

        [Tooltip("Detect secondary slams and settling taps while still touching the same surface (e.g., a bottle landing on its base, tipping onto its side, and rocking to rest).")]
        [SerializeField] private bool _detectSecondaryImpacts = true;

        [Tooltip("Minimum upward delta-v spike (m/s) between consecutive FixedUpdate steps required to trigger a secondary tap during OnCollisionStay.")]
        [SerializeField, Min(0.03f)] private float _minSecondarySpeed = 0.14f;

        [Tooltip("Minimum seconds between secondary taps while continuously touching the same collider.")]
        [SerializeField, Range(0.02f, 0.30f)] private float _secondaryCooldown = 0.042f;

        [Tooltip("Fallback strike position (0 = clamped corner/edge, 1 = open center) for huge static surfaces or manual hits.")]
        [SerializeField, Range(0f, 1f)] private float _defaultStrikePosition = 0.65f;

        [Tooltip("Base contact footprint (0 = sharp point, 1 = wide flat face).")]
        [SerializeField, Range(0f, 1f)] private float _baseContactArea = 0.18f;

        private struct ContactTrack
        {
            public float PrevStepDeltaV;
            public int PrevContactCount;
        }

        private Rigidbody _rigidbody;
        private Collider _collider;
        private readonly Dictionary<int, double> _lastPairHitTime = new Dictionary<int, double>(8);
        private readonly Dictionary<int, ContactTrack> _contactTracks = new Dictionary<int, ContactTrack>(8);

        /// <summary>
        /// Fired whenever this surface dispatches an impact (collision, liquid trigger, or manual
        /// hit). Subscribe from breakable/damage/VFX components to react with exact physical data.
        /// </summary>
        public event Action<ImpactHitInfo> OnImpact;

        /// <summary>True when this GameObject is controlled by a non-kinematic Rigidbody.</summary>
        public bool IsDynamic => _rigidbody != null && !_rigidbody.isKinematic;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
        }

        /// <summary>Speaks with a different acoustic profile from the next impact on.</summary>
        /// <param name="body">The asset to speak with. Null falls back to Built-In Preset.</param>
        /// <remarks>
        /// <see cref="ResolveBody"/> reads the profile on every hit, so nothing else has to be told:
        /// a crate that becomes metal after a power-up rings as metal on its next contact. Clears
        /// Use Custom Body, which would otherwise win.
        /// </remarks>
        public void SetBody(ImpactBodyAsset body)
        {
            _bodyAsset = body;
            _useCustomBody = false;
        }

        /// <summary>Speaks with inline values from the next impact on, ignoring asset and preset.</summary>
        /// <param name="body">The values to speak with.</param>
        public void SetBody(ImpactBodyData body)
        {
            _customBody = body;
            _useCustomBody = true;
        }

        /// <summary>
        /// Resolves the final scaled <see cref="ImpactBodyData"/> for this GameObject, including
        /// Rigidbody / static mass synchronization.
        /// </summary>
        public ImpactBodyData ResolveBody()
        {
            ImpactBodyData raw;
            if (_useCustomBody)
                raw = _customBody;
            else if (_bodyAsset != null)
                raw = _bodyAsset.Resolve();
            else
                raw = ImpactBodyData.FromPresetId(_builtInPreset);

            var scaled = raw.Scaled(_sizeScale, _ringScale, _levelScale);
            if (_syncMassFromRigidbody)
            {
                if (IsDynamic)
                    scaled.mass = Mathf.Clamp(_rigidbody.mass, 0.05f, 30f);
                else
                    scaled.mass = Mathf.Clamp(Mathf.Max(scaled.mass, _staticMass), 0.05f, 30f);
            }
            return scaled.Clamped();
        }

        /// <summary>
        /// Transform the 3D emitter should follow while this body rings, or <c>null</c> to stay
        /// anchored at the exact world contact point (floors, walls, ponds).
        /// </summary>
        public Transform GetFollowTransform()
        {
            return (_followWhenDynamic && IsDynamic) ? transform : null;
        }

        /// <summary>
        /// Manual gameplay trigger against another <see cref="ImpactSurface"/> (useful for melee
        /// raycasts, arrows, water shields, or scripted impacts without Rigidbody collisions).
        /// </summary>
        public bool TriggerHit(
            ImpactSurface other,
            float force,
            Vector3 worldPoint,
            float slip = 0.10f,
            float area = -1f)
        {
            if (other == null) return false;
            var engine = ResolveEngine();
            if (engine == null || !engine.IsReady) return false;

            var bodyA = ResolveBody();
            var bodyB = other.ResolveBody();
            var hit = new ImpactCollisionParams
            {
                force = Mathf.Clamp01(force),
                slip = Mathf.Clamp01(slip),
                area = area >= 0f ? Mathf.Clamp01(area) : Mathf.Clamp01((_baseContactArea + other._baseContactArea) * 0.5f),
                posA = EstimateStrikePosition(worldPoint),
                posB = other.EstimateStrikePosition(worldPoint)
            };

            var spatialized = engine.PlayCollision(
                bodyA, GetFollowTransform(), worldPoint,
                bodyB, other.GetFollowTransform(), worldPoint,
                hit);

            var approxSpeed = ForceToSpeed(hit.force);
            var normal = (transform.position - other.transform.position).normalized;
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            NotifyImpact(bodyA, bodyB, other, hit, worldPoint, normal, approxSpeed);
            return spatialized;
        }

        /// <summary>
        /// Manual gameplay trigger using an arbitrary striker <see cref="ImpactBodyData"/> against
        /// this surface (for example, a raycast bullet or spell hitting a stone wall or water shield).
        /// </summary>
        public bool TriggerHit(
            ImpactBodyData strikerBody,
            float force,
            Vector3 worldPoint,
            float slip = 0.10f,
            float area = 0.18f,
            Transform strikerFollow = null)
        {
            var engine = ResolveEngine();
            if (engine == null || !engine.IsReady) return false;

            var selfBody = ResolveBody();
            var hit = new ImpactCollisionParams
            {
                force = Mathf.Clamp01(force),
                slip = Mathf.Clamp01(slip),
                area = Mathf.Clamp01(area),
                posA = 0.55f,
                posB = EstimateStrikePosition(worldPoint)
            };

            var spatialized = engine.PlayCollision(
                strikerBody, strikerFollow, worldPoint,
                selfBody, GetFollowTransform(), worldPoint,
                hit);

            var approxSpeed = ForceToSpeed(hit.force);
            var selfHit = new ImpactCollisionParams
            {
                force = hit.force,
                slip = hit.slip,
                area = hit.area,
                posA = hit.posB,
                posB = hit.posA
            };
            NotifyImpact(selfBody, strikerBody, null, selfHit, worldPoint, Vector3.up, approxSpeed);
            return spatialized;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isActiveAndEnabled || collision == null || collision.contactCount == 0) return;

            var otherCollider = collision.collider;
            if (otherCollider == null) return;

            var otherSurface = otherCollider.GetComponentInParent<ImpactSurface>();

            // Deterministic anti-double-trigger rule:
            // When two dynamic Rigidbodies collide, Unity invokes OnCollisionEnter on BOTH.
            // Only the component with the smaller InstanceID dispatches the paired Csound voice.
            if (otherSurface != null)
            {
                var otherAlsoFires = otherSurface.isActiveAndEnabled && otherSurface.IsDynamic;
                if (IsDynamic && otherAlsoFires && SceneObjectUtils.GetRuntimeId(this) > SceneObjectUtils.GetRuntimeId(otherSurface))
                    return;
                // If this surface is static/kinematic and the other is dynamic, let the dynamic one fire.
                if (!IsDynamic && otherAlsoFires)
                    return;
            }
            else if (!_playAgainstUntaggedColliders)
            {
                return;
            }

            if (!PassPairCooldown(SceneObjectUtils.GetRuntimeId(otherCollider))) return;

            var contact = collision.GetContact(0);
            var relVel = collision.relativeVelocity;
            var normalSpeed = Mathf.Abs(Vector3.Dot(relVel, contact.normal));
            var tangentVel = relVel - contact.normal * Vector3.Dot(relVel, contact.normal);
            var tangentSpeed = tangentVel.magnitude;

            // Combine normal impact with partial tangential scraping so glancing hits still speak.
            var effectiveSpeed = normalSpeed + 0.35f * tangentSpeed;
            if (effectiveSpeed < _minImpactSpeed) return;

            var engine = ResolveEngine();
            if (engine == null || !engine.IsReady) return;

            var force = SpeedToForce(effectiveSpeed);
            var slip = Mathf.Clamp01(tangentSpeed / (normalSpeed + tangentSpeed + 0.001f));
            var multiContactBoost = Mathf.Clamp01((collision.contactCount - 1) * 0.14f);
            var area = Mathf.Clamp01(_baseContactArea + multiContactBoost);

            var bodyA = ResolveBody();
            var followA = GetFollowTransform();
            var posA = EstimateStrikePosition(contact.point);

            ImpactBodyData bodyB;
            Transform followB;
            float posB;
            if (otherSurface != null)
            {
                bodyB = otherSurface.ResolveBody();
                followB = otherSurface.GetFollowTransform();
                posB = otherSurface.EstimateStrikePosition(contact.point);
                area = Mathf.Clamp01((_baseContactArea + otherSurface._baseContactArea) * 0.5f + multiContactBoost);
            }
            else
            {
                bodyB = ImpactBodyData.FromPresetId(_untaggedFallbackPreset);
                var otherRb = collision.rigidbody;
                if (otherRb != null && !otherRb.isKinematic)
                {
                    bodyB.mass = Mathf.Clamp(otherRb.mass, 0.05f, 30f);
                    followB = otherRb.transform;
                }
                else
                {
                    bodyB.mass = Mathf.Max(bodyB.mass, _staticMass);
                    followB = null;
                }
                posB = 0.65f;
            }

            var hit = new ImpactCollisionParams
            {
                force = force,
                slip = slip,
                area = area,
                posA = posA,
                posB = posB
            };

            engine.PlayCollision(bodyA, followA, contact.point, bodyB, followB, contact.point, hit);
            NotifyImpact(bodyA, bodyB, otherSurface, hit, contact.point, contact.normal, effectiveSpeed);

            // Seed stay-tracking so the very next FixedUpdate knows our initial contact state.
            _contactTracks[SceneObjectUtils.GetRuntimeId(otherCollider)] = new ContactTrack
            {
                PrevStepDeltaV = effectiveSpeed,
                PrevContactCount = collision.contactCount
            };
        }

        private void OnCollisionExit(Collision collision)
        {
            if (collision != null && collision.collider != null)
                _contactTracks.Remove(SceneObjectUtils.GetRuntimeId(collision.collider));
        }

        private void OnCollisionStay(Collision collision)
        {
            if (!isActiveAndEnabled || !_detectSecondaryImpacts || !IsDynamic) return;
            if (collision == null || collision.contactCount == 0) return;

            var otherCollider = collision.collider;
            if (otherCollider == null) return;

            var otherId = SceneObjectUtils.GetRuntimeId(otherCollider);
            var otherSurface = otherCollider.GetComponentInParent<ImpactSurface>();
            if (otherSurface != null)
            {
                var otherAlsoFires = otherSurface.isActiveAndEnabled && otherSurface.IsDynamic;
                if (otherAlsoFires && SceneObjectUtils.GetRuntimeId(this) > SceneObjectUtils.GetRuntimeId(otherSurface))
                    return;
            }
            else if (!_playAgainstUntaggedColliders)
            {
                return;
            }

            // Convert solver impulse for this FixedUpdate into an effective delta-v.
            var mA = Mathf.Max(0.05f, _rigidbody.mass);
            var otherRb = collision.rigidbody;
            var mEff = (otherRb != null && !otherRb.isKinematic)
                ? (mA * Mathf.Max(0.05f, otherRb.mass)) / (mA + Mathf.Max(0.05f, otherRb.mass))
                : mA;

            var stepDeltaV = collision.impulse.magnitude / mEff;
            var gravityDv = Physics.gravity.magnitude * Time.fixedDeltaTime;

            var hadTrack = _contactTracks.TryGetValue(otherId, out var prev);
            if (!hadTrack)
            {
                prev = new ContactTrack
                {
                    PrevStepDeltaV = gravityDv,
                    PrevContactCount = collision.contactCount
                };
            }

            var deltaJump = stepDeltaV - prev.PrevStepDeltaV;
            var addedContacts = collision.contactCount > prev.PrevContactCount;

            // Update tracked state before any early return so resting baseline stays accurate.
            if (_contactTracks.Count > 32) _contactTracks.Clear();
            _contactTracks[otherId] = new ContactTrack
            {
                PrevStepDeltaV = stepDeltaV,
                PrevContactCount = collision.contactCount
            };

            // Rest guard: completely still bodies never chatter.
            var linSpeed = GetLinearVelocity(_rigidbody).magnitude;
            var angSpeed = _rigidbody.angularVelocity.magnitude;
            var motionSpeed = linSpeed + angSpeed * 0.22f;
            if (motionSpeed < 0.08f && stepDeltaV < gravityDv * 1.45f) return;

            // Trigger on either:
            //  1) An upward impulse spike above steady gravity support (rocking/settling clinks), OR
            //  2) A new contact point slapping down while the body is tipping/rolling.
            var isImpulseSpike = stepDeltaV > gravityDv * 1.12f && deltaJump >= _minSecondarySpeed;
            var isNewFaceSlap = addedContacts && motionSpeed >= 0.16f && stepDeltaV > gravityDv * 0.65f;
            if (!isImpulseSpike && !isNewFaceSlap) return;

            if (!PassPairCooldown(otherId, _secondaryCooldown)) return;

            var engine = ResolveEngine();
            if (engine == null || !engine.IsReady) return;

            var contact = SelectStrongestContact(collision);
            var relVel = collision.relativeVelocity;
            var normalSpeed = Mathf.Abs(Vector3.Dot(relVel, contact.normal));
            var tangentSpeed = (relVel - contact.normal * Vector3.Dot(relVel, contact.normal)).magnitude;

            var effectiveTapSpeed = Mathf.Max(
                Mathf.Max(0f, stepDeltaV - gravityDv * 0.90f),
                Mathf.Max(deltaJump, normalSpeed));
            var force = SpeedToForce(effectiveTapSpeed + 0.25f * tangentSpeed);
            var slip = Mathf.Clamp01(tangentSpeed / (Mathf.Max(effectiveTapSpeed, normalSpeed) + tangentSpeed + 0.001f));
            var multiContactBoost = Mathf.Clamp01((collision.contactCount - 1) * 0.14f);

            var bodyA = ResolveBody();
            var followA = GetFollowTransform();
            var posA = EstimateStrikePosition(contact.point);

            ImpactBodyData bodyB;
            Transform followB;
            float posB;
            float area;
            if (otherSurface != null)
            {
                bodyB = otherSurface.ResolveBody();
                followB = otherSurface.GetFollowTransform();
                posB = otherSurface.EstimateStrikePosition(contact.point);
                area = Mathf.Clamp01((_baseContactArea + otherSurface._baseContactArea) * 0.5f + multiContactBoost);
            }
            else
            {
                bodyB = ImpactBodyData.FromPresetId(_untaggedFallbackPreset);
                if (otherRb != null && !otherRb.isKinematic)
                {
                    bodyB.mass = Mathf.Clamp(otherRb.mass, 0.05f, 30f);
                    followB = otherRb.transform;
                }
                else
                {
                    bodyB.mass = Mathf.Max(bodyB.mass, _staticMass);
                    followB = null;
                }
                posB = 0.65f;
                area = Mathf.Clamp01(_baseContactArea + multiContactBoost);
            }

            var hit = new ImpactCollisionParams
            {
                force = force,
                slip = slip,
                area = area,
                posA = posA,
                posB = posB
            };

            engine.PlayCollision(bodyA, followA, contact.point, bodyB, followB, contact.point, hit);
            NotifyImpact(bodyA, bodyB, otherSurface, hit, contact.point, contact.normal, effectiveTapSpeed);
        }

        private ContactPoint SelectStrongestContact(Collision collision)
        {
            var count = collision.contactCount;
            var best = collision.GetContact(0);
            if (count <= 1 || _rigidbody == null) return best;

            var bestScore = -1f;
            for (var i = 0; i < count; i++)
            {
                var cp = collision.GetContact(i);
                var v = _rigidbody.GetPointVelocity(cp.point);
                var score = Mathf.Abs(Vector3.Dot(v, cp.normal)) + 0.25f * v.magnitude;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cp;
                }
            }
            return best;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || !_triggerOnEnter || other == null) return;

            var otherSurface = other.GetComponentInParent<ImpactSurface>();
            if (otherSurface == null && !_playAgainstUntaggedColliders) return;
            if (otherSurface != null && otherSurface._triggerOnEnter && SceneObjectUtils.GetRuntimeId(this) > SceneObjectUtils.GetRuntimeId(otherSurface))
                return;

            if (!PassPairCooldown(SceneObjectUtils.GetRuntimeId(other))) return;

            var otherRb = other.attachedRigidbody;
            var vel = GetLinearVelocity(otherRb) - GetLinearVelocity(_rigidbody);
            var speed = vel.magnitude;
            if (speed < _minImpactSpeed) return;

            var engine = ResolveEngine();
            if (engine == null || !engine.IsReady) return;

            var entryPoint = _collider != null
                ? _collider.ClosestPoint(other.transform.position)
                : other.transform.position;

            // Approximate entry surface normal (falls back to world up for horizontal water surfaces).
            var surfaceNormal = (other.transform.position - entryPoint).normalized;
            if (surfaceNormal.sqrMagnitude < 0.01f) surfaceNormal = Vector3.up;

            var normalSpeed = Mathf.Abs(Vector3.Dot(vel, surfaceNormal));
            var tangentSpeed = (vel - surfaceNormal * Vector3.Dot(vel, surfaceNormal)).magnitude;
            var force = SpeedToForce(normalSpeed + 0.35f * tangentSpeed);
            var slip = Mathf.Clamp01(tangentSpeed / (normalSpeed + tangentSpeed + 0.001f));

            var bodyA = otherSurface != null
                ? otherSurface.ResolveBody()
                : ImpactBodyData.FromPresetId(_untaggedFallbackPreset);
            if (otherSurface == null && otherRb != null)
                bodyA.mass = Mathf.Clamp(otherRb.mass, 0.05f, 30f);

            var followA = otherSurface != null
                ? otherSurface.GetFollowTransform()
                : (otherRb != null && !otherRb.isKinematic ? otherRb.transform : null);

            var bodyB = ResolveBody();
            var followB = GetFollowTransform();

            var hit = new ImpactCollisionParams
            {
                force = force,
                slip = slip,
                area = Mathf.Clamp01(_baseContactArea + 0.10f),
                posA = otherSurface != null ? otherSurface.EstimateStrikePosition(entryPoint) : 0.55f,
                posB = EstimateStrikePosition(entryPoint)
            };

            engine.PlayCollision(bodyA, followA, entryPoint, bodyB, followB, entryPoint, hit);
            // Pass hit with self (bodyB) as posA so NotifyImpact swaps back cleanly for otherSurface.
            var selfHit = new ImpactCollisionParams
            {
                force = hit.force,
                slip = hit.slip,
                area = hit.area,
                posA = hit.posB,
                posB = hit.posA
            };
            NotifyImpact(bodyB, bodyA, otherSurface, selfHit, entryPoint, surfaceNormal, normalSpeed + 0.35f * tangentSpeed);
        }

        private void NotifyImpact(
            ImpactBodyData selfBody,
            ImpactBodyData otherBody,
            ImpactSurface otherSurface,
            ImpactCollisionParams hit,
            Vector3 point,
            Vector3 normal,
            float speed)
        {
            OnImpact?.Invoke(new ImpactHitInfo(selfBody, otherBody, otherSurface, hit, point, normal, speed));
            if (otherSurface != null)
            {
                var swapped = new ImpactCollisionParams
                {
                    force = hit.force,
                    slip = hit.slip,
                    area = hit.area,
                    posA = hit.posB,
                    posB = hit.posA
                };
                otherSurface.OnImpact?.Invoke(
                    new ImpactHitInfo(otherBody, selfBody, this, swapped, point, -normal, speed));
            }
        }

        private float SpeedToForce(float speed)
        {
            var span = Mathf.Max(0.1f, _maxImpactSpeed - _minImpactSpeed);
            var normalized = Mathf.Clamp01((speed - _minImpactSpeed) / span);
            return Mathf.Lerp(_minAudibleForce, 1f, Mathf.Pow(normalized, _forceCurve));
        }

        /// <summary>
        /// Exact inverse of <see cref="SpeedToForce"/> across the audible range so manual
        /// <c>TriggerHit</c> calls produce the exact same break decisions as physics collisions.
        /// </summary>
        private float ForceToSpeed(float force)
        {
            var f = Mathf.Clamp01(force);
            if (f <= _minAudibleForce)
                return _minImpactSpeed * (f / Mathf.Max(0.001f, _minAudibleForce));
            var t = Mathf.Clamp01((f - _minAudibleForce) / Mathf.Max(0.001f, 1f - _minAudibleForce));
            var normalized = Mathf.Pow(t, 1f / Mathf.Max(0.05f, _forceCurve));
            var span = Mathf.Max(0.1f, _maxImpactSpeed - _minImpactSpeed);
            return _minImpactSpeed + normalized * span;
        }

        /// <summary>
        /// Estimates physical strike position on this body (0 = clamped corner/edge, 1 = resonant
        /// face center) from the collider's bounds. Huge static surfaces (&gt;6 m radius) return
        /// <see cref="_defaultStrikePosition"/> so floor impacts do not falsely read as corners.
        /// </summary>
        private float EstimateStrikePosition(Vector3 worldPoint)
        {
            if (_collider == null) return _defaultStrikePosition;

            Vector3 d;
            Vector3 ext;
            if (_collider is BoxCollider box)
            {
                var lossy = transform.lossyScale;
                var worldExt = new Vector3(
                    Mathf.Abs(box.size.x * 0.5f * lossy.x),
                    Mathf.Abs(box.size.y * 0.5f * lossy.y),
                    Mathf.Abs(box.size.z * 0.5f * lossy.z));
                if (worldExt.sqrMagnitude < 0.0001f || worldExt.magnitude > 6f)
                    return _defaultStrikePosition;

                var localPt = transform.InverseTransformPoint(worldPoint) - box.center;
                d = localPt;
                ext = box.size * 0.5f;
            }
            else
            {
                var bounds = _collider.bounds;
                ext = bounds.extents;
                if (ext.sqrMagnitude < 0.0001f || ext.magnitude > 6f)
                    return _defaultStrikePosition;

                d = worldPoint - bounds.center;
            }

            var nx = ext.x > 0.001f ? Mathf.Clamp01(Mathf.Abs(d.x) / ext.x) : 0f;
            var ny = ext.y > 0.001f ? Mathf.Clamp01(Mathf.Abs(d.y) / ext.y) : 0f;
            var nz = ext.z > 0.001f ? Mathf.Clamp01(Mathf.Abs(d.z) / ext.z) : 0f;

            // On the surface of a box/panel, one axis is ~1.0 (the struck face normal) while the
            // remaining two axes indicate how close the hit is to an edge/corner vs the face center.
            // Drop the largest axis (surface normal) and combine the two in-plane axes.
            float inPlane;
            if (nx >= ny && nx >= nz) inPlane = Mathf.Sqrt(0.5f * (ny * ny + nz * nz));
            else if (ny >= nx && ny >= nz) inPlane = Mathf.Sqrt(0.5f * (nx * nx + nz * nz));
            else inPlane = Mathf.Sqrt(0.5f * (nx * nx + ny * ny));

            // Center of face (inPlane = 0) -> 0.92 (open ring); corner (inPlane = 1) -> 0.14 (clamped).
            return Mathf.Lerp(0.92f, 0.14f, Mathf.Clamp01(inPlane));
        }

        private bool PassPairCooldown(int otherId, float cooldownOverride = -1f)
        {
            var cd = cooldownOverride > 0f ? cooldownOverride : _pairCooldown;
            var now = PooledEmitter.Now;
            if (_lastPairHitTime.TryGetValue(otherId, out var prev) && (now - prev) < cd)
                return false;

            // Periodic cleanup prevents unbounded growth if many temporary colliders spawn and die.
            if (_lastPairHitTime.Count > 32) _lastPairHitTime.Clear();
            _lastPairHitTime[otherId] = now;
            return true;
        }

        private ImpactAudioEngine ResolveEngine()
        {
            var engine = _engine != null ? _engine : ImpactAudioEngine.Instance;
            // Said on the first impact that would have sounded, which is when someone is wondering
            // why the scene is silent. Once per surface, with this object as the context.
            if (engine == null && !_saidThereIsNoEngine)
            {
                _saidThereIsNoEngine = true;
                Debug.LogWarning("No Impact Audio Engine in the scene, so this surface stays silent. "
                                 + "Drag in the Impact Audio Engine prefab.", this);
            }
            return engine;
        }

        /// <remarks>
        /// Leave the sound at the last contact position if the body is disabled or reused elsewhere.
        /// </remarks>
        private void OnDisable()
        {
            var engine = _engine != null ? _engine : ImpactAudioEngine.Instance;
            if (engine != null) engine.DetachFrom(transform);
        }

        private static Vector3 GetLinearVelocity(Rigidbody rb)
        {
            if (rb == null) return Vector3.zero;
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }
    }
}
