// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Controls how a two-body collision allocates 3D <see cref="CsoundUnityChild"/> emitters
    /// from the <see cref="ImpactAudioEngine"/> pool.
    /// </summary>
    public enum ImpactSpatialMode
    {
        /// <summary>
        /// Each body requests its own 3D emitter so moving objects can carry their own
        /// resonance as they separate after impact (e.g., ball flying left, bucket tumbling right),
        /// while static surfaces can reuse a nearby source. A single available slot can carry both bodies.
        /// </summary>
        SplitBodies = 0,

        /// <summary>
        /// Both bodies share a single 3D emitter at the contact point.
        /// </summary>
        SharedContactPoint = 1,

        /// <summary>
        /// Distance-adaptive hybrid mode: uses <see cref="SplitBodies"/> for close impacts within
        /// <see cref="ImpactAudioEngine.SplitDistance"/>, switches automatically to
        /// <see cref="SharedContactPoint"/> at medium range and skips hits outside the configured spatial range.
        /// </summary>
        Auto = 2
    }

    /// <summary>
    /// Per-collision physical event geometry matching <c>struct ImpactEvent</c> in
    /// <c>Shared/UDOs/Impacts.udo</c> and <c>p20..p24</c> of <c>MaterialImpacts.csd</c> (<c>instr 11</c>).
    /// </summary>
    [Serializable]
    public struct ImpactCollisionParams
    {
        /// <summary>Normal impact speed / strike intensity (0..1; controls loudness and Hertzian bandwidth).</summary>
        [Range(0f, 1f)] public float force;

        /// <summary>Tangential scrape vs square head-on hit (0 = pure normal hit, 1 = heavy graze/slide).</summary>
        [Range(0f, 1f)] public float slip;

        /// <summary>Contact patch width (0 = sharp point tip, 1 = broad flat surface favouring lower modes).</summary>
        [Range(0f, 1f)] public float area;

        /// <summary>Strike position on Body A (0 = clamped corner/edge, 1 = resonant centre).</summary>
        [Range(0f, 1f)] public float posA;

        /// <summary>Strike position on Body B (0 = clamped corner/edge, 1 = resonant centre).</summary>
        [Range(0f, 1f)] public float posB;

        /// <summary>Balanced default collision geometry for quick programmatic strikes.</summary>
        public static ImpactCollisionParams Default => new ImpactCollisionParams
        {
            force = 0.75f,
            slip = 0.10f,
            area = 0.20f,
            posA = 0.50f,
            posB = 0.65f
        };

        /// <summary>Returns a copy with every field clamped to <c>[0, 1]</c>.</summary>
        public ImpactCollisionParams Clamped()
        {
            return new ImpactCollisionParams
            {
                force = Mathf.Clamp01(force),
                slip = Mathf.Clamp01(slip),
                area = Mathf.Clamp01(area),
                posA = Mathf.Clamp01(posA),
                posB = Mathf.Clamp01(posB)
            };
        }
    }

    /// <summary>
    /// Scene-wide two-body collision and fracture audio engine backed by <b>ONE</b> shared
    /// <see cref="CsoundUnity"/> instance running <c>MaterialImpacts.csd</c> and a pool of up to
    /// <b>16</b> dry mono 3D <see cref="CsoundUnityChild"/> emitters reading named audio channels
    /// <c>impact_1..impact_16</c>.
    /// <para>
    /// <b>End-to-End Signal &amp; Call Flow:</b>
    /// <code>
    ///   1. ImpactSurface / SpellTarget detects OnCollisionEnter (or OnTriggerEnter for Water)
    ///      └─► calls PlayCollision(bodyA, followA, pointA, bodyB, followB, pointB, hit)
    ///   2. AllocatePair() chooses SplitBodies (2 slots) or SharedContactPoint (1 slot)
    ///      └─► calls AllocateSlot() (reuse owner -> merge nearby static -> free -> steal farthest)
    ///      └─► calls AssignSlot()   (places emitter GameObject &amp; reserves _freeAt[slot])
    ///   3. PlayCollision() formats a Csound score event ("i 11 0 0.01 ... destA destB 0")
    ///      where dest = 1..16 selects the named mono channel impact_1..impact_16. A body that
    ///      got no slot borrows the other body's; when neither did, the event is not sent.
    ///   4. MaterialImpacts.csd computes one shared Hertzian contact pulse (PairContact) and
    ///      injects it into persistent live body resonators (instr 50), writing dry mono audio
    ///      to impact_N.
    ///   5. CsoundUnityChild on "Impact Emitter N" reads impact_N into Unity's 3D AudioSource,
    ///      while Update() tracks moving Transform owners until _freeAt[i] expires.
    /// </code>
    /// </para>
    /// <para>
    /// Individual colliding GameObjects never host their own <see cref="CsoundUnity"/>: adding
    /// dozens of props or targets costs zero extra Csound instances.
    /// </para>
    /// </summary>
    public sealed class ImpactAudioEngine : MonoBehaviour
    {
        #region Singleton & Inspector Settings

        /// <summary>
        /// Convenience reference to the active engine in the scene. <see cref="ImpactSurface"/>
        /// and <see cref="BreakableSurface"/> fall back to this when no explicit engine reference
        /// is assigned in the Inspector.
        /// </summary>
        public static ImpactAudioEngine Instance { get; private set; }

        [Header("Shared Csound Instance")]
        [Tooltip("The single CsoundUnity running MaterialImpacts.csd. Auto-resolved on this GameObject if omitted.")]
        [SerializeField] private CsoundUnity _csound;

        [Header("3D Emitter Pool")]
        [Tooltip("Maximum pooled 3D CsoundUnityChild emitters (MaterialImpacts.csd publishes impact_1..impact_16).")]
        [SerializeField, Range(1, 16)] private int _emitterCount = 16;

        [Tooltip("Auto separates nearby bodies and shares one source farther away. Split Bodies requests up to two sources. Shared Contact Point uses one.")]
        [SerializeField] private ImpactSpatialMode _spatialMode = ImpactSpatialMode.Auto;

        [Tooltip("What to do when all 3D impact slots are busy. Never silently falls back to 2D.")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("Distance (m) from the listener within which Auto requests separate sources. Farther impacts share 1 emitter at the contact point.")]
        [SerializeField, Min(1f)] private float _splitDistance = 12f;

        [Tooltip("Put idle sources to sleep. Leave off to avoid the wake-up delay on the next hit.")]
        [SerializeField] private bool _sleepIdleEmitters = false;

        /// <summary>How long an idle emitter waits past <see cref="_freeAt"/> before sleeping (only when <see cref="_sleepIdleEmitters"/> is enabled).</summary>
        private const double IdleSleepGraceSeconds = 3.5;

        /// <summary>Score pre-delay applied ONLY when waking a sleeping emitter so FMOD finishes attaching its IAudioGenerator before the attack transient.</summary>
        private const float WakePreDelaySeconds = 0.040f;

        /// <summary>Minimum interval (s) between console warnings when the 3D pool is full.</summary>
        private const double WarnCooldownSeconds = 1.5;

        [Tooltip("Static contact points (floors, walls, ponds) within this radius (m) reuse an existing active static emitter instead of consuming a new slot on every bounce.")]
        [SerializeField, Min(0.1f)] private float _staticMergeRadius = 1.25f;

        [Tooltip("Maximum audible 3D distance (m) from the listener. Collisions beyond this range are culled instead of falling back to 2D.")]
        [SerializeField, Min(1f)] private float _spatialRange = 120f;

        [Tooltip("Minimum 3D AudioSource rolloff distance for pooled emitters.")]
        [SerializeField, Min(0.1f)] private float _minDistance = 8f;

        [Tooltip("AudioSource rolloff mode applied to pooled 3D emitters.")]
        [SerializeField] private AudioRolloffMode _rolloffMode = AudioRolloffMode.Logarithmic;

        [Tooltip("Optional listener Transform for range culling and voice stealing. Falls back to Camera.main / AudioListener.")]
        [SerializeField] private Transform _listener;

        #endregion

        #region Runtime Pool State & Telemetry

        // Parallel arrays indexed by emitter slot (0 .. _emitterCount - 1), corresponding to
        // Csound named audio channels "impact_1" .. "impact_N" (dest = slot + 1).
        private Transform[] _emitterTransforms;  // Sources stay under the engine, independent of body lifetime.
        private AudioSource[] _emitterSources;   // 3D AudioSource on each child emitter.
        private Vector3[] _contactOffsets;
        private Transform[] _owners;             // Dynamic Transform currently tracked by slot i (null for static anchors).
        private double[] _freeAt;                // PooledEmitter.Now when slot i's Csound tail finishes ringing.

        private double _outputLatency;           // Unity DSP buffer latency reserve added to _freeAt so tails are never cut early.
        private double _nextWarnTime;            // Throttle timestamp for PoolFullPolicy.DropAndWarn warnings.
        private double _nextRangeWarnTime;       // Throttle timestamp for out of range drops, apart so neither warning hides the other.
        private Transform _resolvedListener;     // Cached fallback listener (Camera.main or AudioListener).
        private readonly StringBuilder _score = new StringBuilder(256); // Zero-GC reusable score formatter.

        // Timing & capacity contract read once from MaterialImpacts.csd at startup via GetChannel().
        // Csound owns the canonical values; these fields initialize to matching safe fallbacks for
        // any custom CSD that does not publish the contract channels.
        private const double SlotGuardSeconds         = 0.04; // Extra safety margin on top of Csound's hold formula + _outputLatency.
        private const double GravityMetersPerSecSq    = 9.81; // Free-fall acceleration for ballistic shard landing time.
        private const double FractureSafetyMargin     = 0.55; // Extra headroom before releasing a fracture emitter slot (s).
        private double _holdMin                       = 0.32;
        private double _holdFixed                     = 0.14;
        private double _holdSlipScale                 = 0.26;
        private double _holdDecayScale                = 1.50;
        private double _fracBounceMult                = 2.40;
        private double _fracSpreadOff                 = 0.65;
        private double _fracRingMult                  = 1.25;
        private double _fracMinHold                   = 2.15;
        private double _fracMaxHold                   = 4.20;

        /// <summary>True once <c>MaterialImpacts.csd</c> has compiled and all pooled 3D emitters are bound.</summary>
        public bool IsReady { get; private set; }

        /// <summary>Total number of 3D emitters actually bound to the loaded CSD.</summary>
        public int EmitterCapacity => _emitterTransforms != null ? _emitterTransforms.Length : 0;

        /// <summary>Number of 3D emitters currently ringing (updated every frame in <see cref="Update"/>).</summary>
        public int ActiveEmitters { get; private set; }

        /// <summary>Distance threshold (m) used by <see cref="ImpactSpatialMode.Auto"/>.</summary>
        public float SplitDistance
        {
            get => _splitDistance;
            set => _splitDistance = Mathf.Max(1f, value);
        }

        /// <summary>Total number of times an emitter was stolen from a farther/older ringing tail.</summary>
        public int StolenVoices { get; private set; }

        /// <summary>Total number of impacts/fractures dropped because all 3D slots were busy or out of range.</summary>
        public int DroppedVoices { get; private set; }

        /// <summary>Live count of active Csound resonators reported by <c>MaterialImpacts.csd</c> (<c>activeVoices</c>).</summary>
        public int ActiveCsoundVoices => IsReady && _csound != null
            ? Mathf.RoundToInt((float)_csound.GetChannel("activeVoices"))
            : 0;

        /// <summary>Silences spatial impacts and fractures without interrupting resonance or releasing emitters. Call once the pool is ready.</summary>
        public void SetImpactMuted(bool muted)
        {
            if (IsReady && _csound) _csound.SetChannel("impactMute", muted ? 1f : 0f);
        }

        /// <summary>Current spatial routing policy for two-body collisions.</summary>
        public ImpactSpatialMode SpatialMode
        {
            get => _spatialMode;
            set => _spatialMode = value;
        }

        /// <summary>What this pool does when all 3D impact emitters are currently active.</summary>
        public PoolFullPolicy FullPolicy
        {
            get => _poolFullPolicy;
            set => _poolFullPolicy = value;
        }

        #endregion

        #region Unity Lifecycle

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Waits for <c>MaterialImpacts.csd</c> to finish compiling, pins the shared host AudioSource
        /// to 2D at maximum priority (<c>0</c>), discovers how many <c>impact_1..impact_N</c> audio
        /// channels the CSD publishes, and spawns one pooled 3D <see cref="CsoundUnityChild"/>
        /// emitter per channel.
        /// </summary>
        private IEnumerator Start()
        {
            if (_csound == null) _csound = GetComponent<CsoundUnity>();
            if (_csound == null)
            {
                Debug.LogError("ImpactAudioEngine requires a CsoundUnity running MaterialImpacts.csd.", this);
                yield break;
            }

            while (!_csound.IsInitialized || !_csound.HasCompiled) yield return null;

            // Reserve Unity's DSP ring-buffer latency so emitters stay active until the final
            // Csound samples have actually played out through the audio hardware.
            _outputLatency = PooledEmitter.OutputLatency();

            // Pull the timing contract published by MaterialImpacts.csd at init time (instr 0) so
            // Unity's emitter reservations stay automatically in sync if the CSD formula changes.
            ReadCsdTimingContract();
#if UNITY_WEBGL && !UNITY_EDITOR
            _sleepIdleEmitters = false;
#endif

            // Detect how many impact_1..impact_N channels the loaded CSD actually publishes (up to 16).
            var availableCount = 0;
            for (var i = 0; i < 16; i++)
            {
                if (_csound.availableAudioChannels.IndexOf("impact_" + (i + 1)) >= 0)
                    availableCount = i + 1;
                else
                    break;
            }

            if (availableCount == 0)
            {
                Debug.LogError(
                    "ImpactAudioEngine: MaterialImpacts.csd did not publish any 'impact_1..impact_N' audio channels.",
                    this);
                yield break;
            }

            _emitterCount = Mathf.Clamp(_emitterCount, 1, availableCount);
            PooledEmitter.PrepareOutput(_csound, "impact_", _emitterCount);
            _emitterTransforms = new Transform[_emitterCount];
            _emitterSources = new AudioSource[_emitterCount];
            _owners = new Transform[_emitterCount];
            _contactOffsets = new Vector3[_emitterCount];
            _freeAt = new double[_emitterCount];

            for (var i = 0; i < _emitterCount; i++)
            {
                CreateEmitter(i);
            }

            ResolveListener();
            IsReady = true;
        }

        /// <summary>
        /// Builds pooled emitter <paramref name="slot"/>: a child reading <c>impact_(slot+1)</c>
        /// through its own <see cref="CsoundUnityChild"/>, on a 3D AudioSource set from this
        /// instance's rolloff fields. The slot comes back free and unowned.
        /// </summary>
        /// <returns><c>false</c> when the CSD publishes no channel for that slot.</returns>
        private bool CreateEmitter(int slot)
        {
            var channelName = "impact_" + (slot + 1);
            var channelIndex = _csound.availableAudioChannels.IndexOf(channelName);
            if (channelIndex < 0) return false;

            var emitterGo = new GameObject("Impact Emitter " + (slot + 1));
            emitterGo.transform.SetParent(transform, false);

            var src = PooledEmitter.Connect(emitterGo, _csound, channelIndex, _minDistance, _spatialRange);
            if (src) src.rolloffMode = _rolloffMode;

            _emitterTransforms[slot] = emitterGo.transform;
            _emitterSources[slot] = src;
            _owners[slot] = null;
            _freeAt[slot] = 0;
            if (_sleepIdleEmitters) emitterGo.SetActive(false);
            return true;
        }

        /// <summary>
        /// Tracks the local contact point while its owner exists. When an object disappears,
        /// keep the emitter in place and reserve its channel until the tail has finished.
        /// </summary>
        private void Update()
        {
            if (!IsReady) return;

            var now = PooledEmitter.Now;
            var active = 0;
            for (var i = 0; i < _emitterCount; i++)
            {
                var tr = _emitterTransforms[i];
                if (tr == null)
                {
                    // Recover if an emitter itself was deleted outside the pool.
                    if (!CreateEmitter(i)) continue;
                    tr = _emitterTransforms[i];
                }
                if (_freeAt[i] <= now)
                {
                    _owners[i] = null;
                    if (_sleepIdleEmitters &&
                        _freeAt[i] + IdleSleepGraceSeconds <= now &&
                        tr != null &&
                        tr.gameObject.activeSelf)
                    {
                        tr.gameObject.SetActive(false);
                    }
                    continue;
                }

                PooledEmitter.FollowContact(_emitterTransforms[i], _owners[i], _contactOffsets[i]);
                active++;
            }
            ActiveEmitters = active;
        }

        /// <summary>
        /// Stops following a body without interrupting an active tail or releasing its slot early.
        /// </summary>
        public void DetachFrom(Transform owner)
        {
            if (!IsReady || owner == null) return;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (_owners[i] != owner) continue;
                PooledEmitter.FollowContact(_emitterTransforms[i], _owners[i], _contactOffsets[i]);
                _owners[i] = null;
            }
        }

        #endregion

        #region Public Collision & Fracture API

        /// <summary>
        /// Triggers a full physical two-body collision via <c>instr 11</c> of <c>MaterialImpacts.csd</c>.
        /// </summary>
        /// <param name="bodyA">Physical material profile of Body A (e.g., falling prop or struck target).</param>
        /// <param name="followA">Dynamic Transform to follow while Body A rings, or <c>null</c> to stay anchored at <paramref name="pointA"/>.</param>
        /// <param name="pointA">World-space anchor position for Body A.</param>
        /// <param name="bodyB">Physical material profile of Body B (e.g., floor, wall, or incoming striker).</param>
        /// <param name="followB">Dynamic Transform to follow while Body B rings, or <c>null</c> to stay anchored at <paramref name="pointB"/>.</param>
        /// <param name="pointB">World-space anchor position for Body B.</param>
        /// <param name="hit">Collision geometry (velocity/force, slip, contact area, strike positions).</param>
        /// <returns><c>true</c> if at least one body was spatialized on a 3D emitter.</returns>
        public bool PlayCollision(
            ImpactBodyData bodyA, Transform followA, Vector3 pointA,
            ImpactBodyData bodyB, Transform followB, Vector3 pointB,
            ImpactCollisionParams hit)
        {
            if (!IsReady) return false;

            var a = bodyA.Clamped();
            var b = bodyB.Clamped();
            var h = hit.Clamped();
            if (h.force <= 0.001f) return false;

            if (a.level <= 0f && b.level <= 0f) return false;
            var durA = a.level > 0f ? ComputeBodyDuration(a.decay, h.slip) : 0;
            var durB = b.level > 0f ? ComputeBodyDuration(b.decay, h.slip) : 0;
            var wokeAny = AllocatePair(followA, pointA, durA, followB, pointB, durB, out var destA, out var destB);

            // Never fall back to 2D stereo in 3D pool mode: if no 3D slot was available, drop cleanly.
            if (destA == 0 && destB == 0)
            {
                DroppedVoices++;
                if (durA <= 0) WarnDropped("collision", followB, pointB);
                else if (durB <= 0) WarnDropped("collision", followA, pointA);
                else WarnDropped("collision", followA ? followA : followB, (pointA + pointB) * 0.5f);
                return false;
            }

            // instr 11: p4..p11 = Body A, p12..p19 = Body B, p20..p24 = Event, p25..p26 = destA/B, p27 = 0 (C# call).
            _score.Clear();
            _score.Append("i 11 ");
            _score.Append(wokeAny ? WakePreDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture) : "0");
            _score.Append(" 0.01");
            a.AppendToScore(_score);
            b.AppendToScore(_score);
            AppendFloat(h.force);
            AppendFloat(h.slip);
            AppendFloat(h.area);
            AppendFloat(h.posA);
            AppendFloat(h.posB);
            _score.Append(' ').Append(destA).Append(' ').Append(destB).Append(" 0");

            _csound.SendScoreEvent(_score.ToString());
            return true;
        }

        /// <summary>
        /// Convenience overload for triggering two built-in Csound templates (<c>instr 10</c>,
        /// matching <c>Shared/UDOs/Impacts.udo</c>) without authoring <see cref="ImpactBodyAsset"/> files.
        /// </summary>
        /// <returns><c>true</c> if at least one body was spatialized on a 3D emitter.</returns>
        public bool PlayPresetCollision(
            ImpactPairPresetId presetA, Transform followA, Vector3 pointA,
            ImpactPairPresetId presetB, Transform followB, Vector3 pointB,
            ImpactCollisionParams hit,
            float sizeA = 1f, float ringA = 1f,
            float sizeB = 1f, float ringB = 1f)
        {
            if (!IsReady) return false;

            var h = hit.Clamped();
            if (h.force <= 0.001f) return false;

            var decayA = ImpactBodyData.FromPresetId(presetA).decay * Mathf.Clamp(ringA, 0.15f, 4f);
            var decayB = ImpactBodyData.FromPresetId(presetB).decay * Mathf.Clamp(ringB, 0.15f, 4f);
            var durA = ComputeBodyDuration(decayA, h.slip);
            var durB = ComputeBodyDuration(decayB, h.slip);
            var wokeAny = AllocatePair(followA, pointA, durA, followB, pointB, durB, out var destA, out var destB);
            if (destA == 0 && destB == 0)
            {
                DroppedVoices++;
                WarnDropped("preset collision", followA != null ? followA : followB, (pointA + pointB) * 0.5f);
                return false;
            }

            // instr 10: p4=presetA, p5=presetB, p6..p10=event, p11..p14=scales, p15..p16=destA/B, p17=0.
            _score.Clear();
            _score.Append("i 10 ");
            _score.Append(wokeAny ? WakePreDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture) : "0");
            _score.Append(" 0.01 ")
                  .Append((int)presetA).Append(' ')
                  .Append((int)presetB);
            AppendFloat(h.force);
            AppendFloat(h.slip);
            AppendFloat(h.area);
            AppendFloat(h.posA);
            AppendFloat(h.posB);
            AppendFloat(Mathf.Clamp(sizeA, 0.25f, 4f));
            AppendFloat(Mathf.Clamp(ringA, 0.15f, 4f));
            AppendFloat(Mathf.Clamp(sizeB, 0.25f, 4f));
            AppendFloat(Mathf.Clamp(ringB, 0.15f, 4f));
            _score.Append(' ').Append(destA).Append(' ').Append(destB).Append(" 0");

            _csound.SendScoreEvent(_score.ToString());
            return true;
        }

        /// <summary>
        /// Triggers a coherent physical fracture (<c>instr 20</c> of <c>MaterialImpacts.csd</c>)
        /// anchored at <paramref name="worldPoint"/> in 3D space.
        /// <para>
        /// When invoked from a physics listener such as <see cref="BreakableSurface"/> reacting to
        /// <see cref="ImpactSurface.OnImpact"/>, pass <paramref name="skipInitialBlow"/> = <c>true</c>
        /// so the initial blow already dispatched by <see cref="ImpactSurface"/> is not duplicated;
        /// the fracture crack, settling dust, and <c>MakeShardBody</c>-scaled shards seamlessly
        /// continue from that exact blow and bounce on <paramref name="floorBody"/>.
        /// </para>
        /// </summary>
        /// <param name="objectBody">Physical material profile of the shattering object.</param>
        /// <param name="floorBody">Physical material profile of the landing surface underneath.</param>
        /// <param name="worldPoint">World-space anchor where the break occurs.</param>
        /// <param name="force">Normalized breaking impact energy (0.1..1.0).</param>
        /// <param name="frangibility">Fragmentation multiplier (scales shard count, dust density, and metal debris mode).</param>
        /// <param name="heightMeters">Estimated drop height in meters (controls shard ballistic spread).</param>
        /// <param name="skipInitialBlow">If true, skips Csound's t=0 initial blow because <see cref="ImpactSurface"/> already played it.</param>
        /// <returns><c>true</c> if the fracture was spatialized on a 3D emitter.</returns>
        public bool PlayFracture(
            ImpactBodyData objectBody,
            ImpactBodyData floorBody,
            Vector3 worldPoint,
            float force,
            float frangibility = 1f,
            float heightMeters = 0.65f,
            bool skipInitialBlow = true)
        {
            if (!IsReady) return false;

            var obj = objectBody.Clamped();
            var flr = floorBody.Clamped();
            var f = Mathf.Clamp(force, 0.10f, 1f);
            var frang = Mathf.Clamp(frangibility, 0.20f, 2.50f);
            var height = Mathf.Clamp(heightMeters, 0.15f, 2.50f);

            var now = PooledEmitter.Now;
            var dur = ComputeFractureDuration(obj.decay, flr.decay, height);
            var slot = AllocateSlot(null, worldPoint, now, excludeSlot: -1);
            if (slot < 0)
            {
                DroppedVoices++;
                WarnDropped("fracture", null, worldPoint);
                return false;
            }
            var wokeAny = AssignSlot(slot, null, worldPoint, now + dur + _outputLatency);
            var dest = slot + 1;

            // instr 20: p4..p11 = object body, p12..p19 = floor body,
            // p20 = force, p21 = frangibility, p22 = heightM, p23 = pan, p24 = dest, p25 = skipBlow.
            _score.Clear();
            _score.Append("i 20 ");
            _score.Append(wokeAny ? WakePreDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture) : "0");
            _score.Append(" 0.01");
            obj.AppendToScore(_score);
            flr.AppendToScore(_score);
            AppendFloat(f);
            AppendFloat(frang);
            AppendFloat(height);
            AppendFloat(0.5f);
            _score.Append(' ').Append(dest).Append(skipInitialBlow ? " 1" : " 0");

            _csound.SendScoreEvent(_score.ToString());
            return true;
        }

        #endregion

        #region Emitter Pool Allocation & Voice Stealing

        /// <summary>
        /// Allocates 3D emitter destination(s) for a two-body impact according to
        /// <see cref="_spatialMode"/>:
        /// <list type="bullet">
        ///   <item><b>SharedContactPoint</b> (or <b>Auto</b> beyond <see cref="_splitDistance"/>):
        ///     both bodies share one emitter at the midpoint (<c>destA == destB</c>).</item>
        ///   <item><b>SplitBodies</b> (or <b>Auto</b> within <see cref="_splitDistance"/>):
        ///     Body A and Body B receive independent slots (passing <c>excludeSlot: slotA</c> so
        ///     Body B never steals Body A's slot).</item>
        /// </list>
        /// Destinations are returned as 1-based Csound bus IDs (<c>1..16</c> for <c>impact_1..impact_16</c>,
        /// or <c>0</c> when allocation failed).
        /// </summary>
        /// <returns><c>true</c> if any allocated emitter had to be woken from sleep (caller should apply <see cref="WakePreDelaySeconds"/>).</returns>
        private bool AllocatePair(
            Transform followA, Vector3 pointA, double durA,
            Transform followB, Vector3 pointB, double durB,
            out int destA, out int destB)
        {
            var now = PooledEmitter.Now;
            var endA = now + durA + _outputLatency;
            var endB = now + durB + _outputLatency;
            // The silent body still sets contact hardness and mass, but cannot move
            // the audible source, extend its lease or consume a second slot.
            if (durA <= 0 || durB <= 0)
            {
                var owner = durA > 0 ? followA : followB;
                var point = durA > 0 ? pointA : pointB;
                var slot = AllocateSlot(owner, point, now, excludeSlot: -1);
                destA = destB = slot + 1;
                return slot >= 0 && AssignSlot(slot, owner, point, durA > 0 ? endA : endB);
            }

            var endShared = Math.Max(endA, endB);
            var anchor = (pointA + pointB) * 0.5f;

            var useShared = _spatialMode == ImpactSpatialMode.SharedContactPoint;
            if (_spatialMode == ImpactSpatialMode.Auto)
            {
                var listener = ResolveListener();
                if (listener != null &&
                    (anchor - listener.position).sqrMagnitude > _splitDistance * _splitDistance)
                {
                    useShared = true;
                }
            }

            if (useShared)
            {
                var sharedOwner = followA != null ? followA : followB;
                var slot = AllocateSlot(sharedOwner, anchor, now, excludeSlot: -1);
                if (slot < 0)
                {
                    destA = 0;
                    destB = 0;
                    return false;
                }
                var woke = AssignSlot(slot, sharedOwner, anchor, endShared);
                destA = slot + 1;
                destB = slot + 1;
                return woke;
            }

            // SplitBodies mode: Body A and Body B get independent slots (never stealing each other),
            // each held for its own ring duration. If only one slot is available under DropAndWarn,
            // both bodies share that single slot for max(endA, endB) so neither tail is ever cut early.
            var wokeA = false;
            var slotA = AllocateSlot(followA, pointA, now, excludeSlot: -1);
            if (slotA >= 0) wokeA = AssignSlot(slotA, followA, pointA, endA);

            var wokeB = false;
            var sameFollower = followA != null && followA == followB;
            var slotB = sameFollower
                ? slotA
                : AllocateSlot(followB, pointB, now, excludeSlot: slotA);
            if (slotB >= 0) wokeB = AssignSlot(slotB, followB, pointB, endB);

            if (slotA >= 0 && slotB < 0)
            {
                slotB = slotA;
                _freeAt[slotA] = Math.Max(_freeAt[slotA], endShared);
            }
            else if (slotB >= 0 && slotA < 0)
            {
                slotA = slotB;
                _freeAt[slotB] = Math.Max(_freeAt[slotB], endShared);
            }

            destA = slotA >= 0 ? slotA + 1 : 0;
            destB = slotB >= 0 ? slotB + 1 : 0;
            return wokeA || wokeB;
        }

        /// <summary>
        /// Selects a 0-based emitter slot using a 4-tier priority hierarchy:
        /// <list type="number">
        ///   <item><b>Same dynamic owner</b>: if <paramref name="owner"/> already holds an active slot
        ///     (e.g., rapid bounces on the same object), reuse it so Csound's <c>instr 50</c> re-excites cleanly.</item>
        ///   <item><b>Nearby static anchor</b>: if <paramref name="owner"/> is <c>null</c> (floor/wall),
        ///     reuse an active static emitter within <see cref="_staticMergeRadius"/> so floor bounces don't flood the pool.</item>
        ///   <item><b>First idle slot</b>: any slot whose <see cref="_freeAt"/> has already elapsed.</item>
        ///   <item><b>Voice stealing</b>: when all slots are active, steal the emitter farthest from the listener (tie-break: oldest).</item>
        /// </list>
        /// Returns <c>-1</c> when the contact is beyond <see cref="_spatialRange"/> or when the pool
        /// is full under <see cref="PoolFullPolicy.DropAndWarn"/> (dropped, never routed to 2D).
        /// </summary>
        /// <param name="owner">Dynamic Transform to track, or <c>null</c> for a fixed world point.</param>
        /// <param name="position">World-space contact position.</param>
        /// <param name="now">Current <see cref="PooledEmitter.Now"/>.</param>
        /// <param name="excludeSlot">Slot index forbidden from selection (prevents Body B from stealing Body A's slot).</param>
        private int AllocateSlot(Transform owner, Vector3 position, double now, int excludeSlot)
        {
            if (BeyondSpatialRange(owner, position, out _)) return -1;

            var listener = ResolveListener();
            var free = -1;
            var nearbyStatic = -1;
            var bestStaticDistSqr = _staticMergeRadius * _staticMergeRadius;

            for (var i = 0; i < _emitterCount; i++)
            {
                if (i == excludeSlot) continue;
                if (_emitterTransforms[i] == null) continue;
                var active = _freeAt[i] > now;
                if (owner != null && active && _owners[i] == owner) return i;
                if (owner == null && active && _owners[i] == null)
                {
                    var d2 = (_emitterTransforms[i].position - position).sqrMagnitude;
                    if (d2 <= bestStaticDistSqr)
                    {
                        bestStaticDistSqr = d2;
                        nearbyStatic = i;
                    }
                }
                if (free < 0 && !active) free = i;
            }
            if (nearbyStatic >= 0) return nearbyStatic;
            if (free >= 0) return free;

            if (_poolFullPolicy == PoolFullPolicy.DropAndWarn) return -1;

            // Pool saturated under StealFarthest: steal the emitter farthest from the listener (tie-break: soonest to finish).
            var victim = -1;
            var worstDist = float.NegativeInfinity;
            for (var i = 0; i < _emitterCount; i++)
            {
                if (i == excludeSlot) continue;
                if (_emitterTransforms[i] == null) continue;
                var emitterPos = _owners[i] != null ? _owners[i].position : _emitterTransforms[i].position;
                var distSqr = listener == null ? float.MaxValue : (emitterPos - listener.position).sqrMagnitude;
                if (victim < 0 || distSqr > worstDist || (Mathf.Approximately(distSqr, worstDist) && _freeAt[i] < _freeAt[victim]))
                {
                    worstDist = distSqr;
                    victim = i;
                }
            }

            if (victim >= 0) StolenVoices++;
            return victim;
        }

        /// <summary>
        /// Whether a contact there is farther from the listener than <see cref="_spatialRange"/>, which
        /// <see cref="AllocateSlot"/> refuses before it looks at the pool. Also reports the squared
        /// distance, so the warning can name it without a second measurement.
        /// </summary>
        private bool BeyondSpatialRange(Transform owner, Vector3 position, out float distanceSqr) =>
            PooledEmitter.BeyondRange(ResolveListener(), owner != null ? owner.position : position,
                _spatialRange, out distanceSqr);

        /// <remarks>
        /// Each reason keeps its own throttle, so a flood of one still leaves the other visible.
        /// </remarks>
        private void WarnDropped(string kind, Transform owner, Vector3 position)
        {
            var now = Time.unscaledTimeAsDouble;
            if (BeyondSpatialRange(owner, position, out var distanceSqr))
            {
                if (now < _nextRangeWarnTime) return;
                _nextRangeWarnTime = now + WarnCooldownSeconds;
                Debug.LogWarning(PooledEmitter.RangeWarning("ImpactAudioEngine", kind, distanceSqr, _spatialRange), this);
                return;
            }
            if (now < _nextWarnTime) return;
            _nextWarnTime = now + WarnCooldownSeconds;
            // Several contacts may have reserved slots since the last Update.
            var occupied = 0;
            var dspNow = PooledEmitter.Now;
            for (var i = 0; i < _emitterCount; i++)
                if (_freeAt[i] > dspNow) occupied++;
            Debug.LogWarning(
                $"[ImpactAudioEngine] No free 3D impact slot for {kind} ({occupied}/{_emitterCount} active, " +
                $"Dropped: {DroppedVoices}). Increase _emitterCount or switch PoolFullPolicy to StealFarthest.",
                this);
        }

        /// <summary>
        /// Stores the contact relative to a moving body, wakes a sleeping source and preserves
        /// any longer reservation when a second hit reuses the same slot.
        /// </summary>
        private bool AssignSlot(int slot, Transform owner, Vector3 initialPosition, double endTime)
        {
            _owners[slot] = owner;
            var tr = _emitterTransforms[slot];
            if (owner) _contactOffsets[slot] = owner.InverseTransformPoint(initialPosition);
            if (tr) tr.position = initialPosition;

            var woke = false;
            if (_sleepIdleEmitters && tr != null && !tr.gameObject.activeSelf)
            {
                tr.gameObject.SetActive(true);
                var src = _emitterSources[slot];
                if (src != null && !src.isPlaying) src.Play();
                woke = true;
                endTime += WakePreDelaySeconds;
            }
            _freeAt[slot] = Math.Max(_freeAt[slot], endTime);
            return woke;
        }

        #endregion

        #region Duration & Score Formatting Helpers

        /// <summary>
        /// Reads the immutable timing contract published by <c>MaterialImpacts.csd</c> at init time
        /// (<c>instr 0</c>) via <see cref="CsoundUnity.GetChannel(string, Action{double})"/>.
        /// Works synchronously on Desktop/Mobile and asynchronously on WebGL, keeping safe defaults
        /// for any custom CSD that does not expose a given channel.
        /// </summary>
        private void ReadCsdTimingContract()
        {
            ReadPositiveChannel("holdMin",        v => _holdMin        = v);
            ReadPositiveChannel("holdFixed",      v => _holdFixed      = v);
            ReadPositiveChannel("holdSlipScale",  v => _holdSlipScale  = v);
            ReadPositiveChannel("holdDecayScale", v => _holdDecayScale = v);
            ReadPositiveChannel("fracBounceMult", v => _fracBounceMult = v);
            ReadPositiveChannel("fracSpreadOff",  v => _fracSpreadOff  = v);
            ReadPositiveChannel("fracRingMult",   v => _fracRingMult   = v);
            ReadPositiveChannel("fracMinHold",    v => _fracMinHold    = v);
            ReadPositiveChannel("fracMaxHold",    v => _fracMaxHold    = v);
        }

        private void ReadPositiveChannel(string channel, Action<double> apply)
        {
            _csound.GetChannel(channel, raw =>
            {
                var value = (double)raw;
                if (value > 0.0001) apply(value);
            });
        }

        /// <summary>
        /// Computes how long (in seconds) Unity must keep a 3D emitter slot reserved for one
        /// colliding body so it never gets stolen or repositioned while Csound's <c>instr 50</c>
        /// resonator is still ringing on <c>impact_N</c>.
        /// <para>
        /// Uses the exact coefficients read from <c>MaterialImpacts.csd</c> at startup
        /// (<c>holdMin</c>, <c>holdFixed</c>, <c>holdSlipScale</c>, <c>holdDecayScale</c>) plus
        /// <see cref="SlotGuardSeconds"/> (and <see cref="_outputLatency"/> added by the caller).
        /// </para>
        /// </summary>
        private double ComputeBodyDuration(float decay, float slip)
        {
            var csdHold = Math.Max(_holdMin,
                _holdFixed + _holdSlipScale * slip + _holdDecayScale * decay);
            return csdHold + SlotGuardSeconds;
        }

        /// <summary>
        /// Estimates the total emitter reservation (in seconds) needed for a multi-stage 3D
        /// fracture (<c>instr 20</c>): initial ballistic fall (<c>sqrt(2h/g)</c>), damped shard
        /// bounces, final modal/dust tail, and safety margin, using the bounds read from
        /// <c>MaterialImpacts.csd</c> at startup (<c>fracBounceMult</c>, <c>fracSpreadOff</c>,
        /// <c>fracRingMult</c>, <c>fracMinHold</c>, <c>fracMaxHold</c>).
        /// </summary>
        private double ComputeFractureDuration(float objDecay, float floorDecay, float heightMeters)
        {
            var freeFallSeconds = Math.Sqrt(2.0 * Math.Max(0.15, heightMeters) / GravityMetersPerSecSq);
            var bounceWindow = freeFallSeconds * _fracBounceMult + _fracSpreadOff;
            var tailRing = Math.Min(1.8, Math.Max(objDecay, floorDecay) * _fracRingMult);
            return Math.Min(_fracMaxHold, Math.Max(_fracMinHold, bounceWindow + tailRing + FractureSafetyMargin));
        }

        /// <summary>Appends a single invariant-culture float p-field to <see cref="_score"/>.</summary>
        private void AppendFloat(float value)
        {
            _score.Append(' ').Append(value.ToString("0.#####", CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Resolves the active listener Transform used for distance culling, Auto split/shared
        /// decisions, and farthest-emitter voice stealing (explicit <see cref="_listener"/> ->
        /// <see cref="Camera.main"/> -> first <see cref="AudioListener"/> in scene).
        /// </summary>
        private Transform ResolveListener()
        {
            if (_listener != null) return _listener;
            if (_resolvedListener != null) return _resolvedListener;

            if (Camera.main != null)
            {
                _resolvedListener = Camera.main.transform;
                return _resolvedListener;
            }

#if UNITY_2023_1_OR_NEWER
            var audioListener = FindFirstObjectByType<AudioListener>();
#else
            var audioListener = FindObjectOfType<AudioListener>();
#endif
            if (audioListener != null) _resolvedListener = audioListener.transform;
            return _resolvedListener;
        }

        #endregion
    }
}
