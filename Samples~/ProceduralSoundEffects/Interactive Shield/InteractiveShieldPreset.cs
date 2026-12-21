// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Category used by the Interactive Shield panel's filter bar.</summary>
    public enum ShieldCategory
    {
        Medieval = 1,
        Arcane = 2,
        Elemental = 3,
        Tactical = 4,
        SciFi = 5
    }

    /// <summary>Single Csound channel override applied on top of a generator preset.</summary>
    [Serializable]
    public struct ShieldChannelOverride
    {
        [Tooltip("Exact Csound channel name in the selected generator.")]
        public string channel;
        [Tooltip("Value applied after loading the generator preset, in the channel’s own units.")]
        public float value;
    }

    /// <summary>
    /// Reusable ScriptableObject defining one Interactive Shield archetype: links physical
    /// <see cref="ImpactBodyAsset"/> definitions (for <c>MaterialImpacts.csd</c> and
    /// <c>BreakingObjects.csd</c>) together with optional <c>EnergyCharge</c> / <c>ElementalAura</c>
    /// presets, gameplay timings, and ShieldBus mix levels.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewShieldPreset",
        menuName = "CsoundUnity/Procedural SFX/Interactive Shield Preset")]
    public sealed class InteractiveShieldPreset : ScriptableObject
    {
        [Header("Identity")]
        public string presetName;
        [TextArea(1, 3)] public string description;
        public ShieldCategory category = ShieldCategory.Medieval;
        [Tooltip("Display order inside the panel grid.")]
        public int sortOrder;

        [Header("Physical Material Bodies (MaterialImpacts + BreakingObjects)")]
        [Tooltip("Primary physical shield body used for both intact hits and coherent fracture.")]
        public ImpactBodyAsset shieldBody;

        [Tooltip("Optional secondary body for composite shields (e.g., Metal rim on Ironbound Oak).")]
        public ImpactBodyAsset secondaryBody;

        [Tooltip("Incoming weapon/striker body, Body B of the collision. Left empty the panel " +
                 "falls back to a Metal_SteelPlate scaled to 0.75.")]
        public ImpactBodyAsset strikerBody;

        [Tooltip("Geometric size scale applied to shieldBody (<1 = smaller/higher, >1 = larger/deeper).")]
        [Range(0.4f, 2.0f)] public float bodySizeScale = 1.0f;

        [Tooltip("Fracture frangibility multiplier when integrity reaches 0.")]
        [Range(0.2f, 2.2f)] public float frangibility = 1.0f;

        [Header("Aura / Energy Presets")]
        [Tooltip("Optional EnergyCharge preset (leave empty for pure physical/arcane/elemental shields).")]
        public CsoundUnityPreset energyPreset;

        [Tooltip("Optional ElementalAura preset (Fire, Ice, Water, Wind, Earth, Arcane).")]
        public CsoundUnityPreset elementalPreset;

        [Header("Gameplay & Timings")]
        [Tooltip("Raise this to reduce the damage from each blow.")]
        [Min(0.2f)] public float toughness = 1.0f;
        [Tooltip("Unused by the sample controller. Use Toughness to adjust damage.")]
        [Min(1.0f)] public float breakForceRef = 6.8f;
        [Tooltip("Fraction of the field available on selection and after repair.")]
        [Range(0f, 1f)] public float startEnergy = 0.75f;
        [Tooltip("Seconds to refill an empty field while holding Recharge.")]
        [Min(0.2f)] public float chargeSeconds = 2.2f;
        [Tooltip("Seconds to wait after a hit before automatic recharge.")]
        [Min(0.2f)] public float autoRegenDelay = 2.0f;
        [Tooltip("Seconds to wait after the field collapses or discharges.")]
        [Min(0.2f)] public float collapseRegenDelay = 3.2f;
        [Tooltip("Fraction of the field restored per second during automatic recharge.")]
        [Min(0.02f)] public float autoRegenRate = 0.22f;

        [Header("ShieldBus Mix")]
        [Tooltip("How strongly a hit makes the energy field flare.")]
        [Range(0f, 1f)] public float coupling = 0.65f;
        [Tooltip("Level of the contact sound.")]
        [Range(0f, 5f)] public float impactLevel = 2.8f;
        [Tooltip("Level of the shield breaking.")]
        [Range(0f, 3f)] public float breakLevel = 1.6f;
        [Tooltip("Level of the electrical hum at 100% Continuous scale.")]
        [Range(0f, 2.5f)] public float energyLevel = 0.45f;
        [Tooltip("Level of the assigned aura at 100% Continuous scale. Set above zero to hear it.")]
        [Range(0f, 2.5f)] public float elementalLevel = 0.0f;
        [Tooltip("Boost applied during a discharge.")]
        [Range(0f, 5f)] public float dischargeGain = 3.2f;

        [Header("Optional Channel Overrides")]
        [Tooltip("Override named Breaking Objects channels for this shield.")]
        public ShieldChannelOverride[] breakOverrides = Array.Empty<ShieldChannelOverride>();
        [Tooltip("Override named Energy Charge channels for this shield.")]
        public ShieldChannelOverride[] energyOverrides = Array.Empty<ShieldChannelOverride>();
        [Tooltip("Override named Elemental Aura channels for this shield.")]
        public ShieldChannelOverride[] elementalOverrides = Array.Empty<ShieldChannelOverride>();
    }
}
