// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Element IDs match the zero-based Element combo box in <c>ElementalAura.csd</c>.
    /// </summary>
    public enum SpellElement
    {
        Fire = 0,
        Ice = 1,
        Water = 2,
        Wind = 3,
        Earth = 4,
        Arcane = 5
    }

    /// <summary>
    /// Dry spell data shared by the 2D workbench and the 3D arena. The spell supplies the
    /// element, charge and contact impulse. Each target supplies its own resonance, and the
    /// listening scene owns any room effect. Swing and burst delay are 2D controls, while
    /// launch colour belongs to the 3D throw and flight.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewSpellDefinition",
        menuName = "CsoundUnity/Procedural SFX/Spell Definition",
        order = 105)]
    public sealed class SpellDefinition : ScriptableObject
    {
        [Tooltip("Use a unique name. In 2D a matching name replaces the built-in spell, ignoring case.")]
        public string spellName = "Ember Lance";

        [Tooltip("Elemental family (0=Fire, 1=Ice, 2=Water, 3=Wind, 4=Earth, 5=Arcane).")]
        public SpellElement element = SpellElement.Fire;

        [Header("Procedural Presets")]
        [Tooltip("ElementalAura.csd preset driving the continuous bed and impact burst.")]
        public CsoundUnityPreset auraPreset;

        [Tooltip("EnergyCharge.csd preset driving the wind-up charge and optional Discharge.")]
        public CsoundUnityPreset chargePreset;

        [Header("Timing & Launch Character")]
        [Tooltip("Wind-up duration in seconds before launching.")]
        [Range(0.2f, 4f)] public float windupSeconds = 0.85f;

        [Tooltip("Cast sweep duration in seconds (2D SpellForgeFx).")]
        [Range(0.1f, 1f)] public float swingSeconds = 0.25f;

        [Tooltip("Delay in seconds between impact and critical detonation burst (2D SpellForge).")]
        [Range(0f, 0.5f)] public float burstDelay = 0.16f;

        [Tooltip("Throw & flight colour (0..1) sent to SpellRouting.csd in 3D.")]
        [Range(0f, 1f)] public float launchColour;

        [Header("Contact (silent)")]
        [Tooltip("Optional mass, hardness and grain for the impulse. Only the struck target resonates.")]
        public ImpactBodyAsset strikerOverride;

        [Tooltip("With Striker Override assigned, doubling this size multiplies the contact mass by eight.")]
        [Range(0.25f, 3f)] public float strikerSizeScale = 1f;

        /// <summary>
        /// The spell definitions shipped with the sample under a <c>Resources/SpellDefinitions</c>
        /// folder, ordered by name for deterministic loading. The arena finds its demo casters by name.
        /// </summary>
        public static SpellDefinition[] LoadShared()
        {
            var all = Resources.LoadAll<SpellDefinition>("SpellDefinitions");
            Array.Sort(all, (a, b) => string.CompareOrdinal(a != null ? a.spellName : string.Empty,
                                                            b != null ? b.spellName : string.Empty));
            return all;
        }

        // A short broadband impulse also excites small glass targets. A soft, heavy contact
        // can remove most of their modes before the resonator even sees the signal.
        /// <summary>Short, silent impulse used when no contact override is assigned.</summary>
        public static ImpactBodyData DefaultContact => new ImpactBodyData
        {
            mass = 0.12f, hardness = 0.99f, grain = 0.10f, level = 0f
        }.Clamped();

        internal const float ContactSlip = 0.08f;
        internal const float ContactArea = 0.10f;
        internal const float ElementDelay = 0.020f;
        // Under this a target sits on its caster, and there is no direction to throw in.
        internal const float MinThrowDistance = 0.05f;

        /// <summary>Builds a silent contact using the override mass, hardness and grain. The target supplies the audible resonance.</summary>
        public ImpactBodyData ResolveStriker() => ResolveContact(strikerOverride, strikerSizeScale);

        internal static ImpactBodyData ResolveContact(ImpactBodyAsset profile, float size)
        {
            if (profile == null) return DefaultContact;
            var body = profile.Resolve();
            var scale = size > 0f ? Mathf.Clamp(size, 0.25f, 3f) : 1f;
            return new ImpactBodyData
            {
                mass = body.mass * scale * scale * scale,
                hardness = body.hardness,
                grain = body.grain,
                level = 0f
            }.Clamped();
        }

        [Obsolete("Use SpellDefinition.DefaultContact. The element is rendered by ElementalAura.")]
        public static ImpactBodyData DefaultStrikerForElement(int elementId) => DefaultContact;
    }
}
