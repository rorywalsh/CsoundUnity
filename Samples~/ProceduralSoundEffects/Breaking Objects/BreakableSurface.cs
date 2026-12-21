// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Listens to <see cref="ImpactSurface.OnImpact"/> and breaks the object when a hit
    /// reaches the speed threshold or repeated hits exhaust its integrity.
    /// The collision already supplied the initial blow. The fracture adds the break
    /// and the sound of pieces landing, possibly on a different surface below.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ImpactSurface))]
    public sealed class BreakableSurface : MonoBehaviour
    {
        [Header("Breaking Threshold")]
        [Tooltip("Minimum impact speed (m/s) that immediately breaks this object in a single blow.")]
        [SerializeField, Min(0.2f)] private float _breakSpeedThreshold = 3.2f;

        [Tooltip("When enabled, repeated sub-threshold impacts above Min Damage Speed accumulate damage until Integrity reaches zero.")]
        [SerializeField] private bool _useIntegrity;

        [Tooltip("Cumulative impact speed budget before fracture when Use Integrity is enabled.")]
        [SerializeField, Min(0.5f)] private float _maxIntegrity = 8f;

        [Tooltip("Minimum impact speed (m/s) that chips away Integrity (light taps below this never cause damage).")]
        [SerializeField, Min(0.1f)] private float _minDamageSpeed = 1.2f;

        [Header("Fracture Acoustics")]
        [Tooltip("Fragmentation multiplier (scales shard count and spall/dust cloud density).")]
        [SerializeField, Range(0.2f, 2.5f)] private float _frangibility = 1f;

        [Tooltip("Shard fall height in meters (0 = auto-estimate from collider height above contact point).")]
        [SerializeField, Range(0f, 2.5f)] private float _shardFallHeight;

        [Tooltip("Optional explicit engine reference; leaves empty to use ImpactAudioEngine.Instance.")]
        [SerializeField] private ImpactAudioEngine _engine;

        [Header("Break Behaviour")]
        [Tooltip("Disable child Renderers and Colliders on fracture while Csound continues ringing and bouncing shards in 3D.")]
        [SerializeField] private bool _hideVisualsOnBreak = true;

        [Tooltip("Choose where the pieces land. Leave empty to use Detect Ground Below or the contact surface.")]
        [SerializeField] private ImpactBodyAsset _floorOverride;

        [Tooltip("When true, raycasts downward from the break point to find the actual landing floor ImpactSurface (e.g., carpet below a side-struck bottle).")]
        [SerializeField] private bool _detectGroundBelow = true;

        [Tooltip("Fallback floor material used when BreakNow() is called manually without a physics collision or detected floor.")]
        [SerializeField] private ImpactPairPresetId _manualFloorFallback = ImpactPairPresetId.StoneSlab;

        /// <summary>Fall height assumed when no collider can be measured.</summary>
        private const float DefaultShardHeight = 0.55f;

        private ImpactSurface _surface;
        private Rigidbody _rigidbody;
        private Renderer[] _renderers;
        private Collider[] _colliders;
        private bool _hadKinematic;
        private float _integrity;

        /// <summary>True once this object has fractured (until <see cref="ResetIntact"/> is called).</summary>
        public bool IsBroken { get; private set; }

        /// <summary>Remaining integrity (0..1) when cumulative integrity mode is enabled.</summary>
        public float IntegrityNormalized => _maxIntegrity > 0f ? Mathf.Clamp01(_integrity / _maxIntegrity) : 0f;

        /// <summary>Raised immediately after the object breaks (hook for shard VFX, decals, or scoring).</summary>
        public event Action<BreakableSurface> OnBroken;

        private void Awake()
        {
            _surface = GetComponent<ImpactSurface>();
            _rigidbody = GetComponent<Rigidbody>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            if (_rigidbody != null) _hadKinematic = _rigidbody.isKinematic;
            _integrity = _maxIntegrity;
        }

        private void OnEnable()
        {
            if (_surface != null) _surface.OnImpact += HandleImpact;
        }

        private void OnDisable()
        {
            if (_surface != null) _surface.OnImpact -= HandleImpact;
        }

        /// <summary>
        /// Immediately fractures this object (e.g., from a spell, projectile, or explosion) without
        /// waiting for a physics collision. Synthesizes the full initial blow + crack + shards.
        /// </summary>
        public void BreakNow(float force = 0.92f, ImpactBodyData? floorOverride = null)
        {
            if (IsBroken || _surface == null) return;

            var objBody = _surface.ResolveBody();
            var point = transform.position;
            var fallback = ImpactBodyData.FromPresetId(_manualFloorFallback);
            var floorBody = floorOverride ?? ResolveLandingFloor(point, fallback, out _);
            var height = EstimateShardHeight(point);

            TriggerFracture(objBody, floorBody, point, force, height, skipInitialBlow: false);
        }

        /// <summary>Restores the object's visuals, colliders, and integrity so it can break again.</summary>
        public void ResetIntact()
        {
            IsBroken = false;
            _integrity = _maxIntegrity;

            if (_hideVisualsOnBreak)
            {
                SetVisualsAndColliders(true);
                if (_rigidbody != null)
                {
                    _rigidbody.isKinematic = _hadKinematic;
                    if (!_hadKinematic)
                    {
                        ZeroVelocity(_rigidbody);
                        _rigidbody.angularVelocity = Vector3.zero;
                    }
                }
            }
        }

        private void HandleImpact(ImpactHitInfo hit)
        {
            if (IsBroken) return;

            var shouldBreak = hit.EffectiveSpeed >= _breakSpeedThreshold;
            if (!shouldBreak && _useIntegrity && hit.EffectiveSpeed >= _minDamageSpeed)
            {
                _integrity -= hit.EffectiveSpeed;
                shouldBreak = _integrity <= 0f;
            }

            if (!shouldBreak) return;

            var landingFloor = ResolveLandingFloor(hit.WorldPoint, hit.OtherBody, out var groundDrop);
            var height = _shardFallHeight > 0.01f
                ? _shardFallHeight
                : (groundDrop > 0.05f ? Mathf.Clamp(groundDrop, 0.20f, 2.50f) : EstimateShardHeight(hit.WorldPoint));
            var breakForce = Mathf.Clamp(Mathf.Max(hit.Collision.force, 0.55f), 0.25f, 1f);
            TriggerFracture(
                hit.SelfBody,
                landingFloor,
                hit.WorldPoint,
                breakForce,
                height,
                skipInitialBlow: true);
        }

        private static readonly RaycastHit[] GroundHitsBuffer = new RaycastHit[8];

        private ImpactBodyData ResolveLandingFloor(Vector3 origin, ImpactBodyData fallback, out float dropHeight)
        {
            dropHeight = 0f;
            if (_floorOverride != null)
                return _floorOverride.Resolve();

            if (!_detectGroundBelow)
                return fallback;

            var count = Physics.RaycastNonAlloc(
                origin + Vector3.up * 0.05f,
                Vector3.down,
                GroundHitsBuffer,
                3.5f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            var bestDist = float.MaxValue;
            ImpactSurface bestSurface = null;
            for (var i = 0; i < count; i++)
            {
                var h = GroundHitsBuffer[i];
                if (h.collider == null || h.transform.IsChildOf(transform) || h.transform == transform)
                    continue;
                if (h.distance < bestDist)
                {
                    var surf = h.collider.GetComponentInParent<ImpactSurface>();
                    if (surf != null && surf != _surface)
                    {
                        bestDist = h.distance;
                        bestSurface = surf;
                    }
                }
            }

            if (bestSurface != null)
            {
                dropHeight = Mathf.Max(0f, bestDist - 0.05f);
                return bestSurface.ResolveBody();
            }

            return fallback;
        }

        private void TriggerFracture(
            ImpactBodyData objBody,
            ImpactBodyData floorBody,
            Vector3 worldPoint,
            float force,
            float heightMeters,
            bool skipInitialBlow)
        {
            IsBroken = true;
            _integrity = 0f;

            var engine = _engine != null ? _engine : ImpactAudioEngine.Instance;
            if (engine != null && engine.IsReady)
            {
                engine.PlayFracture(
                    objBody,
                    floorBody,
                    worldPoint,
                    force,
                    _frangibility,
                    heightMeters,
                    skipInitialBlow);
            }

            if (_hideVisualsOnBreak)
            {
                SetVisualsAndColliders(false);
                if (_rigidbody != null)
                {
                    if (!_rigidbody.isKinematic)
                    {
                        ZeroVelocity(_rigidbody);
                        _rigidbody.angularVelocity = Vector3.zero;
                    }
                    _rigidbody.isKinematic = true;
                }
            }

            OnBroken?.Invoke(this);
        }

        private float EstimateShardHeight(Vector3 contactPoint)
        {
            if (_shardFallHeight > 0.01f) return Mathf.Clamp(_shardFallHeight, 0.15f, 2.5f);

            if (_colliders == null) return DefaultShardHeight;

            // A collider that is disabled, or that sits on an inactive object, reports empty bounds
            // at the world origin, which would drag the top of the object down to the floor.
            var bounds = new Bounds();
            var measured = false;
            for (var i = 0; i < _colliders.Length; i++)
            {
                var collider = _colliders[i];
                if (collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (measured)
                {
                    bounds.Encapsulate(collider.bounds);
                }
                else
                {
                    bounds = collider.bounds;
                    measured = true;
                }
            }
            if (!measured) return DefaultShardHeight;

            var topAboveContact = bounds.max.y - contactPoint.y;
            return Mathf.Clamp(topAboveContact * 0.9f, 0.25f, 2.0f);
        }

        private void SetVisualsAndColliders(bool active)
        {
            if (_renderers != null)
            {
                for (var i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null) _renderers[i].enabled = active;
                }
            }
            if (_colliders != null)
            {
                for (var i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null) _colliders[i].enabled = active;
                }
            }
        }
        private static void ZeroVelocity(Rigidbody rb)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = Vector3.zero;
#else
            rb.velocity = Vector3.zero;
#endif
        }
    }
}
