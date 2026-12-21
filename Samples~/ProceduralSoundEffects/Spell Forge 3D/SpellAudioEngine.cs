// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>One shared set of spatial voices per scene. Target resonance uses ImpactAudioEngine.</summary>
    public sealed class SpellAudioEngine : MonoBehaviour
    {
        /// <summary>
        /// The first engine enabled in the scene. <see cref="SpellCaster"/> falls back to this when
        /// no engine is assigned in the Inspector, so one engine in a scene needs no wiring.
        /// </summary>
        public static SpellAudioEngine Instance { get; private set; }

        [Tooltip("EnergyCharge generator for wind-up and discharge.")]
        [SerializeField] internal EnergyChargeVoices charge;
        [Tooltip("ElementalAura generator for caster beds and bursts on the actual collider hit.")]
        [SerializeField] internal ElementalAuraVoices aura;
        [Tooltip("Launch voices on the SpellRouting generator.")]
        [SerializeField] internal SpellLaunchVoices launch;
        [Tooltip("Moving projectile voices on the same SpellRouting generator.")]
        [SerializeField] internal SpellFlightVoices flight;

        /// <summary>All four voice pools are ready. Target impacts use a separate ImpactAudioEngine.</summary>
        public bool IsReady => isActiveAndEnabled && charge && charge.IsReady && aura && aura.IsReady &&
                               launch && launch.IsReady && flight && flight.IsReady;

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }
    }
}
