// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// What one actor's continuous aura sounds like: the row of parameters a bed of
    /// <see cref="ElementalAuraVoices"/> follows.
    /// </summary>
    [System.Serializable]
    public struct AuraBedSettings
    {
        /// <summary>How loud the bed is, and how much of it is there at all. Zero is silence.</summary>
        [Range(0f, 1f)] public float intensity;

        /// <summary>The element, 0 to 5, in the order the csd lists them.</summary>
        [Range(0, 5)] public int element;

        /// <summary>How much the bed gusts and swirls.</summary>
        [Range(0f, 1f)] public float turbulence;

        /// <summary>How thick the field of sparkles over the bed is.</summary>
        [Range(0f, 1f)] public float detail;

        /// <summary>The pitch the whole bed is transposed by.</summary>
        [Range(0.4f, 2.5f)] public float pitch;

        /// <summary>How open the filters are.</summary>
        [Range(0f, 1f)] public float brightness;

        /// <summary>How much the resonances sing.</summary>
        [Range(0f, 1f)] public float whistle;

        /// <summary>The settings the csd itself starts from.</summary>
        public static AuraBedSettings Default => new AuraBedSettings
        {
            intensity = 0.72f,
            element = 0,
            turbulence = 0.55f,
            detail = 0.60f,
            pitch = 1f,
            brightness = 0.55f,
            whistle = 0.50f,
        };

        /// <summary>
        /// Reads the settings a preset of <c>ElementalAura.csd</c> was saved with.
        /// </summary>
        /// <param name="preset">The preset to read.</param>
        /// <returns>The settings, with <see cref="Default"/> standing in for anything missing.</returns>
        public static AuraBedSettings FromPreset(CsoundUnityPreset preset)
        {
            var settings = Default;
            if (preset == null || preset.channels == null) return settings;
            settings.intensity = Value(preset, "intensity", settings.intensity);
            settings.element = Mathf.Clamp(Mathf.RoundToInt(Value(preset, "element", 0f)), 0, 5);
            settings.turbulence = Value(preset, "turbulence", settings.turbulence);
            settings.detail = Value(preset, "detail", settings.detail);
            settings.pitch = Value(preset, "pitch", settings.pitch);
            settings.brightness = Value(preset, "brightness", settings.brightness);
            settings.whistle = Value(preset, "whistle", settings.whistle);
            return settings;
        }

        // Bed rows use the stored option index even when importing a Cabbage 2 preset.
        private static float Value(CsoundUnityPreset preset, string channel, float fallback)
        {
            var found = preset.channels.Find(c => c != null && c.channel == channel);
            return found == null ? fallback : found.value;
        }
    }
}
