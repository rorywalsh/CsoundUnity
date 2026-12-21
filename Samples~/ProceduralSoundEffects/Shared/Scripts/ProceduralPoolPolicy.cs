// SPDX-License-Identifier: MIT

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Controls what a pooled 3D <see cref="CsoundUnityChild"/> voice engine does when every
    /// spatial emitter slot is currently busy.
    /// <para>
    /// Pooled 3D engines never silently fall back to a 2D stereo mix — falling back to 2D makes
    /// spatialized events suddenly jump into the listener's head and obscures voice-budget limits.
    /// </para>
    /// </summary>
    public enum PoolFullPolicy
    {
        /// <summary>
        /// Refuse the new sound, leave all currently ringing 3D emitters untouched, increment
        /// the pool's dropped counter, and emit a throttled console warning.
        /// </summary>
        DropAndWarn = 0,

        /// <summary>
        /// Steal the active emitter farthest from the listener (tie-break: soonest to finish)
        /// and increment the pool's stolen counter.
        /// </summary>
        StealFarthest = 1
    }
}
