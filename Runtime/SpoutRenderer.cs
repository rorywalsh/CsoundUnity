/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

This interface would not have been possible without Richard Henninger's .NET interface to the Csound API.

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), 
to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF 
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR 
ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH 
THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
*/

#if UNITY_6000_0_OR_NEWER && (!UNITY_WEBGL || UNITY_EDITOR)

using UnityEngine.Audio;

namespace Csound.Unity
{
    /// <summary>
    /// Drives Csound for one Unity audio block and copies spout into the block's buffer. The two
    /// Unity 6 audio paths, <see cref="AudioPath.IAudioGenerator"/> and
    /// <see cref="AudioPath.RootOutput"/>, both consist of this: they differ in where Unity hands the
    /// buffer to them, not in what they do with it, so they embed this and keep their own plumbing.
    /// <para>
    /// Unmanaged and blittable, like the two structs that hold it: Unity stores them in its own audio
    /// memory between invocations, which is also what makes the three fields below persist.
    /// </para>
    /// </summary>
    internal struct SpoutRenderer
    {
        /// <summary>
        /// Position within the current ksmps block. Mirrors <c>CsoundUnity.ksmpsIndex</c>, and
        /// persists across blocks.
        /// </summary>
        private int _ksmpsIndex;

        /// <summary>
        /// Frames produced since this instance started, which drives the startup fade: a ramp that
        /// masks the transients of audio-route sources that have not filled their buffers yet. Its
        /// length comes from the component's <c>fadeInSeconds</c> through
        /// <see cref="CsoundUnityBridge.StartupFadeFrames"/>, and is 0 — no fade — by default.
        /// </summary>
        private int _startupFadeIndex;

        /// <summary>
        /// Set the first time <c>PerformKsmps</c> returns a positive value, which is the score
        /// ending. From then on every block is silence rather than stale spout.
        /// </summary>
        private bool _performanceFinished;

        /// <summary>
        /// Last <see cref="CsoundUnityBridge.ResetGeneration"/> observed by this renderer. When
        /// <c>CsoundReset()</c> → <c>CompileOrc()</c> → <c>CsoundStart()</c> starts a fresh
        /// orchestra on the same bridge, the generation bumps and this struct resets its local
        /// ksmps cursor, fade counter and finished flag.
        /// </summary>
        private int _resetGeneration;

        /// <summary>
        /// Fills one block: performs Csound every <c>ksmps</c> frames and writes spout into
        /// <paramref name="buffer"/>, honouring mute, pause and the startup fade. Writes silence
        /// instead whenever the bridge is not there to be read, so the caller never has to.
        /// </summary>
        /// <param name="instanceId">This instance's key in <see cref="CsoundBridgeRegistry"/>.</param>
        /// <param name="buffer">The block Unity gave the caller, this instance's own.</param>
        /// <param name="pannedByUnity">
        /// True on IAudioGenerator, where Unity's panner receives what is written here and sums the
        /// channels for a spatialized source. False on RootOutput, which goes to the main output with
        /// no panner in between. See <see cref="AudioPathShared.SpreadDivisor"/>.
        /// </param>
        internal void Render(int instanceId, ChannelBuffer buffer, bool pannedByUnity)
        {
            var totalFrames = buffer.frameCount;

            var bridge = CsoundBridgeRegistry.GetBridge(instanceId);
            if (bridge == null)
            {
                buffer.Clear();
                return;
            }

            var gen = bridge.ResetGeneration;
            if (gen != _resetGeneration)
            {
                _resetGeneration     = gen;
                _ksmpsIndex          = 0;
                _startupFadeIndex    = 0;
                _performanceFinished = false;
            }

            if (_performanceFinished)
            {
                buffer.Clear();
                return;
            }

            // The runaway guard, read once per block. The peak goes back to the bridge at the end,
            // where CsoundUnity picks it up on the main thread and prints it.
            var loudLimit = bridge.LoudThreshold;
            var loudPeak  = 0f;

            // Claim the bridge for the whole block: it is resolved once and then used for hundreds of
            // native calls, so without the claim a destroy landing here would be read as valid audio
            // for the rest of the block.
            if (!bridge.TryEnterAudio())
            {
                buffer.Clear();
                return;
            }

            try
            {
                var nchnls = (int)bridge.GetNchnls();
                var ksmps  = (int)bridge.GetKsmps();

                // nchnls == 0 means the bridge is gone: the destroy clears the cached channel count,
                // and the getter answers 0 rather than handing Csound a null handle. ksmps == 0 means
                // Csound has not started yet. Either way there is nothing to read, and answering here
                // beats reading spout a block at a time from a bridge that cannot answer.
                if (nchnls <= 0 || ksmps <= 0)
                {
                    buffer.Clear();
                    return;
                }

                var inv0dbfs = AudioPathShared.Inv0dbfs(bridge.Get0dbfs());

                // Honour mute and pause. Seeded here and re-read at every ksmps boundary below,
                // because the callback there is what refreshes them from CsoundUnity.
                //   muted  — Csound still performs, only this output is silenced, so the score stays
                //            in time and routed destinations receive published silence.
                //   paused — PerformKsmps is skipped below: no DSP work at all, score frozen.
                var outputGain        = bridge.OutputGain;
                var startupFadeFrames = bridge.StartupFadeFrames;

                // A mono orchestra is written into every channel, and where Unity pans what we write
                // that costs the width of the output as soon as the source is spatialized.
                var chCount   = buffer.channelCount;
                var invSpread = 1f / AudioPathShared.SpreadDivisor(
                    nchnls, chCount, pannedByUnity ? bridge.SpatialBlend : 0f);
                var baseGain  = inv0dbfs * invSpread;
                var blockGain = baseGain * outputGain;
                var activeChannels = System.Math.Min(chCount, nchnls);

                for (var f = 0; f < totalFrames;)
                {
                    int result = 0;
                    bool newPeriod = _ksmpsIndex >= ksmps;
                    if (newPeriod)
                    {
                        // Spin-fill immediately before PerformKsmps, at the real ksmps boundary frame.
                        // Keep firing this even while paused: it is what refreshes Muted and Paused
                        // from CsoundUnity, so skipping it would leave the pause impossible to lift.
                        CsoundBridgeRegistry.InvokeSpinFillCallback(instanceId, f);

                        // Re-read the gain here, not once per block: the callback above is what
                        // refreshes Muted and Paused, so a pause starting mid-block would otherwise be
                        // applied a block late — and spout still holds the last performed block, so
                        // those samples replay at full level. Audible as one buffer repeating.
                        outputGain = bridge.OutputGain;
                        blockGain  = baseGain * outputGain;

                        if (!bridge.Paused) result = bridge.PerformKsmps();
                        _ksmpsIndex = 0;
                    }

                    int count = System.Math.Min(ksmps - _ksmpsIndex, totalFrames - f);
                    CsoundBridgeRegistry.GetOutputCallback(instanceId)?.Invoke(f, _ksmpsIndex, count, totalFrames, newPeriod);
                    if (result > 0)
                    {
                        _performanceFinished = true;
                        CsoundBridgeRegistry.InvokePerformanceFinishedCallback(instanceId);
                        for (var ff = f; ff < totalFrames; ff++)
                            for (var ch = 0; ch < chCount; ch++)
                                buffer[ch, ff] = 0f;
                        return;
                    }

                    int end = f + count;
                    if (nchnls == 1)
                    {
                        for (; f < end; f++, _ksmpsIndex++)
                        {
                            var frameGain = blockGain * AudioPathShared.NextFade(startupFadeFrames, ref _startupFadeIndex);
                            var sample = AudioPathShared.GuardSample(
                                (float)bridge.GetSpoutSample(_ksmpsIndex, 0) * frameGain,
                                loudLimit, ref loudPeak);
                            for (var ch = 0; ch < chCount; ch++)
                                buffer[ch, f] = sample;
                        }
                    }
                    else
                    {
                        for (; f < end; f++, _ksmpsIndex++)
                        {
                            var frameGain = blockGain * AudioPathShared.NextFade(startupFadeFrames, ref _startupFadeIndex);
                            for (var ch = 0; ch < activeChannels; ch++)
                            {
                                buffer[ch, f] = AudioPathShared.GuardSample(
                                    (float)bridge.GetSpoutSample(_ksmpsIndex, ch) * frameGain,
                                    loudLimit, ref loudPeak);
                            }
                            for (var ch = activeChannels; ch < chCount; ch++)
                                buffer[ch, f] = 0f;
                        }
                    }
                }
            }
            finally
            {
                // In the finally, so a score that ends mid-block still reports what it silenced.
                if (loudPeak > 0f || float.IsNaN(loudPeak)) bridge.LoudPeak = loudPeak;
                bridge.ExitAudio();
            }
        }
    }
}

#endif
