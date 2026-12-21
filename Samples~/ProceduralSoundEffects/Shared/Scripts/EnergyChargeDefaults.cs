// SPDX-License-Identifier: MIT

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Defaults for optional channels in EnergyCharge.csd.</summary>
    public static class EnergyChargeDefaults
    {
        /// <summary>
        /// Call before SetPreset so omitted channels cannot inherit values from the previous preset.
        /// </summary>
        /// <param name="csound">The instance running EnergyCharge.csd.</param>
        public static void Apply(CsoundUnity csound)
        {
            if (csound == null) return;
            SetControllerDefault(csound, "fmDepth",        0f);
            SetControllerDefault(csound, "fmRatio",        2.0f);
            SetControllerDefault(csound, "coil2Semi",      0f);
            SetControllerDefault(csound, "subLevel",       0f);
            SetControllerDefault(csound, "stereoWidth",    0.35f);
            SetControllerDefault(csound, "airLevel",       0f);
            SetControllerDefault(csound, "airTone",        0.50f);
            SetControllerDefault(csound, "pulseDepth",     0f);
            SetControllerDefault(csound, "pulseRate",      4.5f);
            SetControllerDefault(csound, "pulseShape",     0.35f);
            SetControllerDefault(csound, "shimmerLevel",   0f);
            SetControllerDefault(csound, "shimmerTone",    0.25f);
            SetControllerDefault(csound, "lockCueLevel",   0f);
            SetControllerDefault(csound, "lockCueStyle",   0f);
            SetControllerDefault(csound, "dischargeBoom",  0f);
            SetControllerDefault(csound, "dischargeCrack", 0f);
            SetControllerDefault(csound, "dischargeStyle", 0f);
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
