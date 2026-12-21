// SPDX-License-Identifier: MIT

using System.Globalization;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>Connects and positions voices owned by a shared 3D pool.</summary>
    public static class PooledEmitter
    {
        // A browser has no Unity audio thread driving the pools. Keep reservations and
        // cast timing on the same unscaled clock while Csound runs in its AudioWorklet.
#if UNITY_WEBGL && !UNITY_EDITOR
        internal static double Now => Time.unscaledTimeAsDouble;
#else
        internal static double Now => AudioSettings.dspTime;
#endif

        internal static double OutputLatency()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return 0.04;
#else
            AudioSettings.GetDSPBufferSize(out var frames, out var buffers);
            return AudioSettings.outputSampleRate > 0
                ? (double)frames * (buffers + 1) / AudioSettings.outputSampleRate
                : 0.04;
#endif
        }

        /// <summary>Set to false before the pools start if your WebGL orchestra handles the named outputs. Ignored on native platforms.</summary>
        public static bool UseWebGLMonoMix { get; set; } = true;

        internal static void PrepareOutput(CsoundUnity host, string prefix, int count, int instrument = 100)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!UseWebGLMonoMix) return;
            // The pool buses publish at instr 99. Only mix this pool's named outputs,
            // never the stereo audition bus or the bodyA/bodyB monitoring taps.
            var orc = new System.Text.StringBuilder();
            orc.Append("instr ").Append(instrument).Append("\naMix = 0\n");
            for (var slot = 1; slot <= count; slot++)
                orc.Append("aMix += chnget:a(\"").Append(prefix).Append(slot).Append("\")\n");
            // Leave headroom for the other engines sharing the browser output.
            orc.Append("aOut = 0.5 * tanh(aMix)\nout aOut, aOut\nendin\nschedule ")
               .Append(instrument).Append(", 0, -1\n");
            host.CompileOrc(orc.ToString());
#else
            var source = host.GetComponent<AudioSource>();
            if (!source) return;
            source.spatialBlend = 0f;
            source.priority = 0;
#endif
        }

        internal static AudioSource Connect(GameObject emitter, CsoundUnity host, int channelIndex,
            float minDistance, float maxDistance)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Keep the transform for ownership, stealing and flight timing.
            return null;
#else
            var child = emitter.AddComponent<CsoundUnityChild>();
            child.Init(host, CsoundUnityChild.AudioChannels.MONO);
            child.SetAudioChannel(0, channelIndex);
            var source = emitter.GetComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.priority = 64;
            return source;
#endif
        }

        // Keep the source under its engine. Unity can disable or destroy an actor during
        // playback, and OnDisable is too late to safely change the actor's children.
        internal static void Follow(Transform emitter, Transform owner)
        {
            if (owner && emitter) emitter.position = owner.position;
        }

        internal static void FollowContact(Transform emitter, Transform owner, Vector3 localPoint)
        {
            if (owner && emitter) emitter.position = owner.TransformPoint(localPoint);
        }

        /// <summary>
        /// Whether a sound at <paramref name="position"/> is farther from <paramref name="listener"/>
        /// than a pool's spatial range. A pool that found no listener places everything.
        /// </summary>
        /// <param name="listener">Where the listener is, or <c>null</c>.</param>
        /// <param name="position">World position of the sound.</param>
        /// <param name="range">The pool's spatial range in metres.</param>
        /// <param name="distanceSqr">Squared distance to the listener, so a warning can name it
        /// without measuring again.</param>
        /// <returns><c>true</c> when the sound is out of range.</returns>
        internal static bool BeyondRange(Transform listener, Vector3 position, float range, out float distanceSqr)
        {
            distanceSqr = 0f;
            if (listener == null) return false;
            distanceSqr = (position - listener.position).sqrMagnitude;
            return distanceSqr > range * range;
        }

        /// <summary>
        /// What a pool logs for a sound its spatial range left out. Distance and a full pool both
        /// end in a dropped sound and need opposite answers: no number of emitters brings back
        /// something the range culled.
        /// </summary>
        /// <param name="pool">Name of the pool, for the message prefix.</param>
        /// <param name="kind">What was dropped, in the pool's own words.</param>
        /// <param name="distanceSqr">Squared distance reported by <see cref="BeyondRange"/>.</param>
        /// <param name="range">The pool's spatial range in metres.</param>
        /// <returns>The warning text.</returns>
        internal static string RangeWarning(string pool, string kind, float distanceSqr, float range)
        {
            var metres = Mathf.Sqrt(distanceSqr).ToString("0.#", CultureInfo.InvariantCulture);
            var limit = range.ToString("0.#", CultureInfo.InvariantCulture);
            return $"[{pool}] {kind} dropped {metres} m from the listener, past Spatial Range ({limit} m). " +
                   "Raise Spatial Range on this instance, or keep the action closer to the listener. " +
                   "Emitters are not the limit here.";
        }
    }
}
