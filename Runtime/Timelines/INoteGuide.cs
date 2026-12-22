/*
Copyright (c) 2015 Rory Walsh and the CsoundUnity contributors

This file is part of CsoundUnity: https://github.com/rorywalsh/CsoundUnity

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

using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    /// <summary>
    /// What a <see cref="CsoundUnityTimelineController"/> asks before its clips send a note: the way adaptive
    /// music chooses what is heard, without touching the clips. Every beat is one of
    /// <c>CsoundUnitySharedBeatClock.Frame.Continuous</c>.
    /// </summary>
    internal interface INoteGuide
    {
        /// <summary>Whether a note is heard.</summary>
        /// <param name="track">The track it is on.</param>
        /// <param name="part">The part or the lane it belongs to, by name.</param>
        /// <param name="sound">The sound it plays when the part is a drum kit, null when it is not.</param>
        /// <param name="beat">The beat it sounds on.</param>
        bool IsOpen(TrackAsset track, string part, string sound, double beat);

        /// <summary>The phrases a track in Notes mode plays, or null to leave its clips to the sequence they hold.</summary>
        NotePhraseCursor CursorOf(TrackAsset track);
    }
}

#endif
