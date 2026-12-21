// SPDX-License-Identifier: MIT

using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem;
#endif

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Interactive 3D physics test controller for <c>MaterialImpacts.csd</c>,
    /// <see cref="ImpactAudioEngine"/>, and <see cref="ImpactSurface"/>.
    /// <para>
    /// Provides one-click scenarios (Ball + Bucket + Floor, Pebble in Pond, Glass/Ceramic/Ice on
    /// Stone, Wood Crate, Drop All, Reset), click-to-toss on any 3D prop, and live 3D emitter pool
    /// telemetry.
    /// </para>
    /// </summary>
    public sealed class MaterialImpactsPlayground : MonoBehaviour
    {
        [Serializable]
        public struct PropSlot
        {
            public string label;
            public Rigidbody body;
            public Vector3 startPosition;
            public Quaternion startRotation;
            public Vector3 launchVelocity;
            public Vector3 launchTorque;
            public Color tint;
            public float bounciness;
        }

        [Serializable]
        public struct ZoneVisual
        {
            public Renderer renderer;
            public Color tint;
        }

        [Header("Shared 3D Impact Engine")]
        [Tooltip("Single MaterialImpacts.csd host + pooled 3D CsoundUnityChild emitters shared by every Rigidbody in this scene.")]
        [SerializeField] private ImpactAudioEngine _engine;

        [Header("Scene Props & Floor Zones")]
        [Tooltip("Physics props configured with ImpactSurface (Ball, Bucket, Crate, Bottle, Mug, Pebble, Rock, Ice, Cardboard, Solo Ball).")]
        [SerializeField] private PropSlot[] _props;
        [Tooltip("Floor & pond zone renderers tinted at startup (Oak Wood, Stone Flagstone, Water Pond).")]
        [SerializeField] private ZoneVisual[] _zones;
        [SerializeField] private int _ballIndex = 0;
        [SerializeField] private int _bucketIndex = 1;
        [SerializeField] private int _crateIndex = 2;
        [SerializeField] private int _bottleIndex = 3;
        [SerializeField] private int _mugIndex = 4;
        [SerializeField] private int _pebbleIndex = 5;
        [SerializeField] private int _rockIndex = 6;
        [SerializeField] private int _iceIndex = 7;
        [SerializeField] private int _boxIndex = 8;
        [SerializeField] private int _soloBallIndex = 9;

        private bool _showUi = true;
        private bool _showGuide;
        private Camera _cam;

        private void Start()
        {
            _cam = Camera.main;
            ApplyRuntimeVisualsAndBounce();
            ResetAllProps(asleep: true);
        }

        private void ApplyRuntimeVisualsAndBounce()
        {
            if (_zones != null)
            {
                foreach (var z in _zones) ApplyTint(z.renderer, z.tint);
            }
            if (_props != null)
            {
                foreach (var p in _props)
                {
                    if (p.body == null) continue;
                    ApplyTint(p.body.GetComponent<Renderer>(), p.tint);
                    if (p.bounciness > 0.01f)
                    {
                        var col = p.body.GetComponent<Collider>();
                        if (col != null)
                        {
#if UNITY_6000_0_OR_NEWER
                            col.material = new PhysicsMaterial(p.label + "_Bounce")
                            {
                                bounciness = p.bounciness,
                                dynamicFriction = 0.45f,
                                staticFriction = 0.45f,
                                bounceCombine = PhysicsMaterialCombine.Maximum
                            };
#else
                            col.material = new PhysicMaterial(p.label + "_Bounce")
                            {
                                bounciness = p.bounciness,
                                dynamicFriction = 0.45f,
                                staticFriction = 0.45f,
                                bounceCombine = PhysicMaterialCombine.Maximum
                            };
#endif
                        }
                    }
                }
            }
        }

        private static void ApplyTint(Renderer r, Color color)
        {
            if (r == null || color.a <= 0.001f) return;
            var mat = r.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private void Update()
        {
            // Left-click any 3D Rigidbody prop to toss it gently into the air.
            // Keyboard shortcuts are handled in OnGUI via Event.current so they work across both
            // Legacy Input Manager and New Input System projects without backend coupling.
            if (TryGetLeftClick(out var pointerPos) && !IsPointerOverHud(pointerPos))
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam != null && Physics.Raycast(_cam.ScreenPointToRay(pointerPos), out var hit, 60f))
                {
                    var rb = hit.rigidbody;
                    if (rb != null && !rb.isKinematic)
                    {
                        SetKinematic(rb, false);
                        rb.AddForce(Vector3.up * 4.2f + _cam.transform.forward * 2.0f, ForceMode.VelocityChange);
                        rb.AddTorque(UnityEngine.Random.insideUnitSphere * 3.5f, ForceMode.VelocityChange);
                    }
                }
            }
        }

        private static bool TryGetLeftClick(out Vector2 screenPosition)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                screenPosition = mouse.position.ReadValue();
                return true;
            }
            screenPosition = default;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0))
            {
                screenPosition = Input.mousePosition;
                return true;
            }
            screenPosition = default;
            return false;
#else
            screenPosition = default;
            return false;
#endif
        }

        private void TriggerBallHitsBucket()
        {
            ResetProp(_bucketIndex, asleep: false);
            ResetProp(_ballIndex, asleep: false);
            if (_props == null || _ballIndex < 0 || _ballIndex >= _props.Length) return;
            var ball = _props[_ballIndex];
            if (ball.body == null) return;
            SetVelocity(ball.body, ball.launchVelocity);
            ball.body.angularVelocity = ball.launchTorque;
        }

        private void DropProp(int index, float heightOffset = 1.4f, Vector3 torque = default, Vector3 velocity = default)
        {
            if (_props == null || index < 0 || index >= _props.Length) return;
            var slot = _props[index];
            if (slot.body == null) return;

            RestoreIfBroken(slot.body);
            slot.body.position = slot.startPosition + Vector3.up * heightOffset;
            slot.body.rotation = slot.startRotation;
            SetKinematic(slot.body, false);
            SetVelocity(slot.body, velocity);
            slot.body.angularVelocity = torque;
        }

        private void TriggerStaggeredCascade()
        {
            // Simultaneous release from staggered heights (0.6 m -> 3.6 m) across all 3 zones so
            // impacts arrive in a natural spatial cascade with increasing velocities.
            DropProp(_crateIndex,  heightOffset: 0.75f, torque: new Vector3(2.0f, 0.3f, 1.4f));
            DropProp(_bottleIndex, heightOffset: 1.45f, torque: new Vector3(1.3f, 0.2f, 1.0f));
            DropProp(_pebbleIndex, heightOffset: 2.15f);
            DropProp(_mugIndex,    heightOffset: 2.80f, torque: new Vector3(-1.2f, 0.4f, 1.5f));
            DropProp(_bucketIndex, heightOffset: 3.30f, torque: new Vector3(1.8f, 0.6f, -1.3f));
            DropProp(_rockIndex,   heightOffset: 3.90f, torque: new Vector3(0.9f, 0.4f, 0.7f));
        }

        private void TriggerStoneZoneChaos()
        {
            // Four different materials dropped together from staggered heights onto the Stone Floor
            // with gentle inward velocities so they also collide with each other.
            DropProp(_bottleIndex, heightOffset: 0.70f, torque: new Vector3(1.4f, 0.2f, 0.8f),  velocity: new Vector3( 0.6f, 0f,  0.2f));
            DropProp(_mugIndex,    heightOffset: 1.45f, torque: new Vector3(-1.5f, 0.3f, 1.1f), velocity: new Vector3(-0.5f, 0f, -0.3f));
            DropProp(_iceIndex,    heightOffset: 2.25f, torque: new Vector3(1.0f, 0.5f, -1.2f), velocity: new Vector3(-0.7f, 0f,  0.6f));
            DropProp(_boxIndex,    heightOffset: 3.10f, torque: new Vector3(1.8f, 0.2f, 1.3f),  velocity: new Vector3( 0.3f, 0f, -0.8f));
        }

        private void DropAll()
        {
            if (_props == null) return;
            for (var i = 0; i < _props.Length; i++)
            {
                if (i == _ballIndex)
                {
                    TriggerBallHitsBucket();
                    continue;
                }
                if (i == _bucketIndex) continue;
                DropProp(i, heightOffset: 0.8f + i * 0.38f, torque: new Vector3(1.2f, 0.3f, 0.9f));
            }
        }

        private void ResetAllProps(bool asleep)
        {
            if (_props == null) return;
            for (var i = 0; i < _props.Length; i++) ResetProp(i, asleep);
        }

        private void ResetProp(int index, bool asleep)
        {
            if (_props == null || index < 0 || index >= _props.Length) return;
            var slot = _props[index];
            if (slot.body == null) return;

            RestoreIfBroken(slot.body);
            SetKinematic(slot.body, asleep);
            slot.body.transform.SetPositionAndRotation(slot.startPosition, slot.startRotation);
            if (!asleep)
            {
                SetVelocity(slot.body, Vector3.zero);
                slot.body.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>Puts a prop that broke back together, so a drop or a reset has a body to move.</summary>
        /// <param name="body">The prop.</param>
        /// <remarks>
        /// Breaking leaves the renderers and colliders off. The bottle is in three of the demos as
        /// well as its own button, so a broken one left as it is would make each of them a body
        /// short, and every drop of it would move something invisible.
        /// </remarks>
        private static void RestoreIfBroken(Rigidbody body)
        {
            var breakable = body.GetComponent<BreakableSurface>();
            if (breakable != null && breakable.IsBroken) breakable.ResetIntact();
        }

        private static void SetKinematic(Rigidbody rb, bool kinematic)
        {
            if (!kinematic && rb.isKinematic) rb.isKinematic = false;
            else if (kinematic && !rb.isKinematic)
            {
                SetVelocity(rb, Vector3.zero);
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
        }

        private static void SetVelocity(Rigidbody rb, Vector3 vel)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = vel;
#else
            rb.velocity = vel;
#endif
        }

        private bool IsPointerOverHud(Vector2 pointerPos)
        {
            if (!_showUi) return false;
            var guiY = Screen.height - pointerPos.y;
            return pointerPos.x <= 360f && guiY <= 455f;
        }

        private void HandleKeyboardShortcut(Event input)
        {
            if (input == null || input.type != EventType.KeyDown) return;
            switch (input.keyCode)
            {
                case KeyCode.H:
                    _showUi = !_showUi;
                    input.Use();
                    break;
                case KeyCode.Escape when _showGuide:
                    _showGuide = false;
                    input.Use();
                    break;
                case KeyCode.R:
                    ResetAllProps(asleep: true);
                    input.Use();
                    break;
                case KeyCode.Space:
                    DropAll();
                    input.Use();
                    break;
                case KeyCode.Alpha1:
                    TriggerBallHitsBucket();
                    input.Use();
                    break;
                case KeyCode.Alpha2:
                    DropProp(_pebbleIndex, heightOffset: 1.6f);
                    input.Use();
                    break;
                case KeyCode.Alpha3:
                    DropProp(_bottleIndex, heightOffset: 1.4f, torque: new Vector3(1.4f, 0.2f, 1.1f));
                    input.Use();
                    break;
                case KeyCode.Alpha4:
                    DropProp(_crateIndex, heightOffset: 1.8f, torque: new Vector3(2.2f, 0.4f, 1.6f));
                    input.Use();
                    break;
                case KeyCode.Alpha5:
                    DropProp(_rockIndex, heightOffset: 2.2f);
                    input.Use();
                    break;
                case KeyCode.Alpha6:
                    TriggerStaggeredCascade();
                    input.Use();
                    break;
                case KeyCode.Alpha7:
                    TriggerStoneZoneChaos();
                    input.Use();
                    break;
                case KeyCode.Alpha8:
                    DropProp(_soloBallIndex, heightOffset: 2.4f);
                    input.Use();
                    break;
            }
        }

        private void OnGUI()
        {
            var input = Event.current;
            HandleKeyboardShortcut(input);
            if (!_showUi) return;

            GUILayout.BeginArea(new Rect(14, 14, 356, 452), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Material Impacts 3D — Physics Sandbox</b>");
            GUILayout.FlexibleSpace();
            var guideRect = GUILayoutUtility.GetRect(84f, 22f, GUILayout.Width(84f));
            ProceduralPanel.DrawGuideToggle(guideRect, Event.current.mousePosition, ref _showGuide);
            GUILayout.EndHorizontal();

            if (_engine == null || !_engine.IsReady)
            {
                GUILayout.Label("Initialising CsoundUnity (MaterialImpacts.csd)...");
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label("Click any 3D prop to toss it.  [F1] Guide  [H] Hide  [R] Reset");
            GUILayout.Space(4);

            if (GUILayout.Button(new GUIContent("[1] Basketball → Steel Bucket → Oak Floor",
                "Launches the rubber basketball into the steel bucket on the wood floor: listen for two-body separation as ball and bucket ring in different 3D positions.")))
                TriggerBallHitsBucket();
            if (GUILayout.Button(new GUIContent("[2] Stone Pebble → Water Pond (Trigger)",
                "Drops a small stone into the Water Pond trigger collider: triggers WaterImpact splash, foam, cavity bubbles, and re-falling droplets.")))
                DropProp(_pebbleIndex, 1.6f);
            if (GUILayout.Button(new GUIContent("[3] Glass Bottle → Stone Flagstone",
                "Drop the bottle onto stone. Listen for the impact, the break and the pieces bouncing. Press 3 again to restore and drop it.")))
                DropProp(_bottleIndex, 1.4f, new Vector3(1.4f, 0.2f, 1.1f));
            if (GUILayout.Button(new GUIContent("[4] Wood Crate → Oak Floor",
                "Drops a hollow wooden crate onto the oak floor: wood-on-wood double cavity resonance across multiple tumbling bounces.")))
                DropProp(_crateIndex, 1.8f, new Vector3(2.2f, 0.4f, 1.6f));
            if (GUILayout.Button(new GUIContent("[5] Heavy Stone → Water Pond (Big Splash)",
                "Drops a heavy boulder from 2.2 m into the water pond for a deep, foamy plunge splash.")))
                DropProp(_rockIndex, 2.2f);
            if (GUILayout.Button(new GUIContent("[6] Staggered Cascade (6 Props · 3 Zones)",
                "Releases 6 objects from staggered heights across Wood, Stone, and Water zones simultaneously to audition multi-material 3D polyphony.")))
                TriggerStaggeredCascade();
            if (GUILayout.Button(new GUIContent("[7] Stone Zone Chaos (4 Props · Different Heights)",
                "Drops Glass Bottle, Ceramic Mug, Ice Block, and Cardboard Box onto Stone with inward drift so they collide mid-air and bounce together.")))
                TriggerStoneZoneChaos();
            if (GUILayout.Button(new GUIContent("[8] Solo Bouncing Basketball → Stone Floor",
                "Drops a solo basketball onto Stone to hear clean damped air-cavity bounce decays.")))
                DropProp(_soloBallIndex, 2.4f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("[Space] Drop All", "Release every prop in the arena at once."))) DropAll();
            if (GUILayout.Button(new GUIContent("[R] Reset", "Return every prop to its resting start position."))) ResetAllProps(asleep: true);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            var modeLabel = _engine.SpatialMode == ImpactSpatialMode.Auto
                ? $"Auto (Split < {_engine.SplitDistance:0}m / Shared far)"
                : _engine.SpatialMode == ImpactSpatialMode.SplitBodies
                    ? "Split Bodies (2 emitters/hit)"
                    : "Shared Contact Point (1 emitter/hit)";
            if (GUILayout.Button(new GUIContent("3D Routing: " + modeLabel,
                "• Auto: uses Split Bodies within Split Distance (12 m), Shared Contact Point farther away.\n" +
                "• Split Bodies: Body A and Body B get separate 3D emitters so separating objects carry their own resonance.\n" +
                "• Shared Contact Point: both bodies share 1 3D emitter at the contact point (halves emitter usage).")))
            {
                _engine.SpatialMode = _engine.SpatialMode == ImpactSpatialMode.Auto
                    ? ImpactSpatialMode.SplitBodies
                    : _engine.SpatialMode == ImpactSpatialMode.SplitBodies
                        ? ImpactSpatialMode.SharedContactPoint
                        : ImpactSpatialMode.Auto;
            }

            GUILayout.Space(4);
            var policyLabel = _engine.FullPolicy == PoolFullPolicy.DropAndWarn
                ? "Drop & Warn (never cut ringing)"
                : "Steal Farthest (recycle distant)";
            if (GUILayout.Button(new GUIContent("Pool Full: " + policyLabel,
                "What happens when all 16 3D emitters are busy (never silently falls back to 2D):\n" +
                "• Drop & Warn: refuses new impacts with a console warning so ringing tails are never cut.\n" +
                "• Steal Farthest: recycles the active emitter farthest from the camera.")))
            {
                _engine.FullPolicy = _engine.FullPolicy == PoolFullPolicy.DropAndWarn
                    ? PoolFullPolicy.StealFarthest
                    : PoolFullPolicy.DropAndWarn;
            }

            GUILayout.Space(4);
#if UNITY_WEBGL && !UNITY_EDITOR
            GUILayout.Label(PooledEmitter.UseWebGLMonoMix ? "WebGL · mono mix · no spatial audio" : "WebGL · custom output");
#endif
            GUILayout.Label(new GUIContent(
                $"Voice slots: {_engine.ActiveEmitters}/{_engine.EmitterCapacity}   Csound Voices: {_engine.ActiveCsoundVoices}\n" +
                $"Dropped: {_engine.DroppedVoices}   Stolen: {_engine.StolenVoices}",
                "Live pool telemetry:\n• Voice slots: active channels following colliding props\n• Csound Voices: active persistent body resonators (instr 50)\n• Dropped: outside Spatial Range or no slot available\n• Stolen: recycled farthest emitter under Steal Farthest"));

            GUILayout.EndArea();

            ProceduralPanel.DrawGuideOverlay(
                new Rect(0f, 0f, Screen.width, Screen.height),
                "Material Impacts 3D",
                "Follow the sound of a moving object as it hits other objects and bounces.",
                "ImpactSurface sends collisions to a shared ImpactAudioEngine. Nearby objects can ring separately. More distant contacts can share one 3D sound source.",
                "Press 1 to hit the bucket or 2–8 for other collisions. Click a prop to toss it. Press Space to drop everything and R to reset. Compare the emitter count under each 3D Routing setting.",
                Event.current.mousePosition, ref _showGuide);

            ProceduralPanel.DrawTooltipBox(GUI.tooltip, Event.current.mousePosition, Screen.width, Screen.height);
        }
    }
}
