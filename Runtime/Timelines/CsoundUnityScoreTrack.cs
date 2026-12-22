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

#if USE_TIMELINES

using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    /// <summary>
    /// A Unity Timeline track that sends Csound score events.
    /// Clips placed on this track will trigger score events on the bound <see cref="CsoundUnity"/> component.
    /// Bind a <see cref="CsoundUnity"/> component to this track in the Timeline window.
    /// </summary>
    [TrackColor(0.1f, .3f, 0.9f)]
    [TrackClipType(typeof(CsoundUnityScorePlayableClip))]
    [TrackBindingType(typeof(CsoundUnity))]
    public class CsoundUnityScoreTrack : TrackAsset
    {
        #region Public API

        /// <summary>
        /// Creates the mixer that passes the bound <see cref="CsoundUnity"/> instance to this track's clips.
        /// </summary>
        /// <param name="graph">The graph the clip belongs to.</param>
        /// <param name="go">The object that holds the director.</param>
        /// <param name="inputCount">How many clips feed the mixer.</param>
        /// <returns>The mixer playable.</returns>
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<CsoundUnityScoreMixerBehaviour>.Create(graph, inputCount);
        }

        /// <summary>Creates the playable of a clip, which knows the track it is on.</summary>
        /// <param name="graph">The graph the clip belongs to.</param>
        /// <param name="gameObject">The object that holds the director.</param>
        /// <param name="clip">The clip.</param>
        /// <returns>The playable that was created.</returns>
        protected override Playable CreatePlayable(PlayableGraph graph, GameObject gameObject, TimelineClip clip)
        {
            var playable = base.CreatePlayable(graph, gameObject, clip);
            if (playable.IsValid() && playable.GetPlayableType() == typeof(CsoundUnityScorePlayableBehaviour))
            {
                ((ScriptPlayable<CsoundUnityScorePlayableBehaviour>)playable).GetBehaviour().track = this;
            }
            return playable;
        }

        #endregion Public API
    }
}

#endif
