// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Pooled projectile that keeps its launch settings until impact or expiry.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class SpellProjectile : MonoBehaviour
    {
        // Every initialized orb, so a launch can tell the ones already in the air to let it through.
        // Two orbs in flight are both dynamic bodies with a collider, and without this they bounce
        // off each other instead of reaching their targets.
        private static readonly List<SpellProjectile> Live = new List<SpellProjectile>();

        private Rigidbody _body;
        private Collider _collider;
        private Renderer[] _renderers;
        private bool _flying;
        private Action<SpellProjectile, int> _finished;

        /// <summary>The caster that launched the flight in the air, -1 when the orb is parked.</summary>
        public int Caster { get; private set; } = -1;

        /// <summary>The element used for the burst when this spell lands.</summary>
        public int Element { get; private set; }

        /// <summary>Burst pitch captured from the caster at launch (survives caster removal mid-flight).</summary>
        public float BurstPitch { get; private set; } = -1f;

        /// <summary>Burst brightness captured from the caster at launch (survives caster removal mid-flight).</summary>
        public float BurstBrightness { get; private set; } = -1f;

        /// <summary>True when this projectile carries an explicit striker override from a <see cref="SpellDefinition"/>.</summary>
        public bool HasCustomStriker { get; private set; }

        /// <summary>Physical impact striker captured at launch when <see cref="HasCustomStriker"/> is true.</summary>
        public ImpactBodyData CustomStriker { get; private set; }

        /// <summary>Whether this orb is in the air.</summary>
        public bool Flying => _flying;

        /// <summary>Prepares a pooled orb and registers its completion callback, which may be null. A target ID of -1 indicates expiry or cancellation.</summary>
        public void Initialize(Action<SpellProjectile, int> finished)
        {
            _finished = finished;
            _body = GetComponent<Rigidbody>();
            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            // An orb prefab can carry its collider and its visuals on children, and can draw itself
            // with a particle system instead of a Renderer. Only what the prefab shows is parked and
            // brought back, so a child its author left off stays off.
            _collider = GetComponentInChildren<Collider>(true);
            _renderers = Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.enabled);
            if (_collider == null)
            {
                Debug.LogError($"{name} has no Collider, so this orb flies through its targets. " +
                               "Add one to the prefab, on the orb itself or on a child.", this);
            }
            if (!Live.Contains(this)) Live.Add(this);
            Park(transform.position);
        }

        private void OnDestroy() => Live.Remove(this);

        // The list is static, so with domain reload turned off it would carry the orbs of the
        // previous play session into the next one.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOrbs() => Live.Clear();

        // Unity clears its ignore flags when a collider is disabled, which parking an orb does, so
        // they are set again on every launch.
        private void PassThroughTheOthers()
        {
            if (_collider == null) return;
            for (var i = Live.Count - 1; i >= 0; i--)
            {
                var other = Live[i];
                if (other == null)
                {
                    Live.RemoveAt(i);
                    continue;
                }
                if (other == this || !other._flying || other._collider == null) continue;
                Physics.IgnoreCollision(_collider, other._collider);
            }
        }

        /// <summary>Disables rendering and collisions and moves the inactive orb to its storage position.</summary>
        public void Park(Vector3 origin)
        {
            Show(false);
            _body.isKinematic = true;
            Teleport(origin);
        }

        private void Show(bool visible)
        {
            if (_collider != null) _collider.enabled = visible;
            if (_renderers == null) return;
            for (var i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].enabled = visible;
            }
        }

        /// <summary>Puts the body down at <paramref name="origin"/> without a trip from where it was.</summary>
        /// <param name="origin">Where the orb lands.</param>
        /// <remarks>
        /// Interpolation draws a body between its last two physics poses, so one that is put
        /// somewhere else is drawn travelling there. Dropping the smoothing across the move throws
        /// that history away, and a pooled orb appears where it is launched from rather than
        /// crossing the arena back to its caster.
        /// </remarks>
        private void Teleport(Vector3 origin)
        {
            var smoothing = _body.interpolation;
            _body.interpolation = RigidbodyInterpolation.None;
            _body.position = origin;
            transform.position = origin;
            _body.interpolation = smoothing;
        }

        /// <summary>Launches a pooled orb and captures its sound settings for impact.</summary>
        /// <param name="origin">World position at launch.</param>
        /// <param name="velocity">Initial velocity in world units per second.</param>
        /// <param name="caster">ID of the caster that launched this orb.</param>
        /// <param name="element">Zero-based element ID for the burst on contact.</param>
        /// <param name="burstPitch">Pitch multiplier captured at launch. Supply this and brightness together.</param>
        /// <param name="burstBrightness">Brightness from 0 to 1. If negative or pitch is at most 0.01, both values come from the host.</param>
        /// <param name="hasCustomStriker">Use the supplied contact profile when the projectile lands.</param>
        /// <param name="customStriker">Silent contact profile that excites the target.</param>
        /// <param name="lifetime">Seconds before the flight gives up and the orb returns to the
        /// pool. It comes from the distance to the body being aimed at: a fixed one shorter than the
        /// crossing would park the orb in mid air.</param>
        public void Launch(Vector3 origin, Vector3 velocity, int caster, int element, float lifetime,
                           float burstPitch = -1f, float burstBrightness = -1f,
                           bool hasCustomStriker = false, ImpactBodyData customStriker = default)
        {
            Caster = caster;
            Element = element;
            BurstPitch = burstPitch;
            BurstBrightness = burstBrightness;
            HasCustomStriker = hasCustomStriker;
            CustomStriker = customStriker;
            Teleport(origin);
            _body.isKinematic = false;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Show(true);
            PassThroughTheOthers();
#if UNITY_6000_0_OR_NEWER
            _body.linearVelocity = velocity;
#else
            _body.velocity = velocity;
#endif
            _body.angularVelocity = Vector3.zero;
            _flying = true;
            Invoke(nameof(Expire), lifetime);
        }

        internal SpellTarget HitTarget { get; private set; }

        internal bool Finish(SpellTarget target)
        {
            if (!_flying) return false;
            HitTarget = target;
            try { return Finish(target.Id); }
            finally { HitTarget = null; }
        }

        private void Expire() => Finish(-1);

        /// <returns><c>true</c> when this call ended the flight, <c>false</c> when it had already
        /// landed or expired.</returns>
        public bool Finish(int hitTarget)
        {
            if (!_flying) return false;
            _flying = false;
            CancelInvoke(nameof(Expire));
            _body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            Park(_body.position);
            _finished?.Invoke(this, hitTarget);
            Caster = -1;
            return true;
        }
    }
}
