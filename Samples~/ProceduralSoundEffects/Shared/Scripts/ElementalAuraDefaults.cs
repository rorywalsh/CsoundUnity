// SPDX-License-Identifier: MIT

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Defaults for optional channels in ElementalAura.csd.</summary>
    public static class ElementalAuraDefaults
    {
        /// <summary>
        /// Call before SetPreset so omitted channels cannot inherit values from the previous preset.
        /// </summary>
        /// <param name="csound">The instance running ElementalAura.csd.</param>
        public static void Apply(CsoundUnity csound)
        {
            if (csound == null) return;
            SetControllerDefault(csound, "motion",    0.50f);
            SetControllerDefault(csound, "subWeight", 0.35f);
            SetControllerDefault(csound, "surgeAir",  0.55f);
        }

        private static void SetControllerDefault(CsoundUnity csound, string channelName, float widgetValue)
        {
            var ctrl = csound.GetChannelController(channelName);
            if (ctrl != null)
            {
                ctrl.value = widgetValue;
                csound.SetChannel(channelName, ctrl.CsoundValue);
            }
        }
    }
}
