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

using System;
using System.Collections.Generic;
using System.Linq;
using Csound.Unity.Timelines;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEditor.Timeline.Actions;
using UnityEngine;
using UnityEngine.Timeline;

namespace Csound.Unity
{
    /// <summary>Makes and sets up the clips that play a note sequence.</summary>
    internal static class NoteClips
    {
        private static CsoundUnityTimelineController _controller;
        private static double _controllerReadAt = double.MinValue;

        /// <summary>The controller of the timeline on screen, looked up again once a second.</summary>
        private static CsoundUnityTimelineController Controller
        {
            get
            {
                var now = EditorApplication.timeSinceStartup;
                if (now < _controllerReadAt || now - _controllerReadAt > 1)
                {
                    _controller = CsoundUnityTimelineController.TempoControllerFor(TimelineEditor.inspectedDirector);
                    _controllerReadAt = now;
                }
                return _controller;
            }
        }

        /// <summary>How many seconds of the Timeline one beat of this clip takes.</summary>
        public static double SecondsPerBeat(CsoundUnityScorePlayableBehaviour clip)
        {
            var controller = Controller;
            var bpm = clip.bpm;
            if (clip.followSharedTempo && controller != null && controller.useMasterTempo)
            {
                bpm = controller.useMusicalTransport && controller.useSharedBeatClock ? controller.referenceBpm : controller.CurrentBpm;
            }
            return 60.0 / Math.Max(1.0, bpm * Math.Max(0.001, clip.tempoScale));
        }

        /// <summary>Has a clip play a sequence, at the tempo of the timeline or its own, for as long as it lasts.</summary>
        public static void Assign(TimelineClip clip, CsoundUnityNoteSequence sequence)
        {
            _controllerReadAt = double.MinValue;
            var template = ((CsoundUnityScorePlayableClip)clip.asset).template;
            template.scoreInfo.mode = CsoundUnityScorePlayableBehaviour.ScoreMode.Notes;
            template.noteSequence = sequence;
            template.notes = new NotePhrase();
            template.bpm = sequence.Current.sourceBpm;
            template.followSharedTempo = Controller != null && Controller.useMasterTempo;
            clip.displayName = sequence.name;
            clip.duration = sequence.Current.lengthBeats * SecondsPerBeat(template);
            EditorUtility.SetDirty(clip.asset);
        }

        /// <summary>The clip of the timeline on screen that holds this asset, or null.</summary>
        public static TimelineClip Find(CsoundUnityScorePlayableClip asset)
            => asset == null || TimelineEditor.inspectedAsset == null
                ? null
                : TimelineEditor.inspectedAsset.GetOutputTracks().SelectMany(t => t.GetClips()).FirstOrDefault(c => c.asset == asset);

        /// <summary>Adds a Score track whose only clip plays the sequence once through.</summary>
        public static TimelineClip AddTrack(TimelineAsset timeline, CsoundUnityNoteSequence sequence, CsoundUnity csound)
        {
            var track = timeline.CreateTrack<CsoundUnityScoreTrack>(null, sequence.name);
            var clip = track.CreateClip<CsoundUnityScorePlayableClip>();
            clip.start = 0;
            Assign(clip, sequence);

            var director = TimelineEditor.inspectedDirector;
            if (director != null && csound != null)
            {
                Undo.RecordObject(director, "Add a Track of Notes");
                director.SetGenericBinding(track, csound);
                EditorUtility.SetDirty(director);
            }
            TimelineEditor.Refresh(RefreshReason.ContentsAddedOrRemoved);
            return clip;
        }

        /// <summary>The instance a track plays, or the only one of the scene.</summary>
        public static CsoundUnity CsoundOf(TimelineClip clip)
        {
            var track = clip?.GetParentTrack();
            var director = TimelineEditor.inspectedDirector;
            var bound = track != null && director != null ? director.GetGenericBinding(track) as CsoundUnity : null;
            return bound != null ? bound : NoteSequenceGUI.OnlyCsoundInScene();
        }
    }

    /// <summary>Opens the piano roll from the menu of a clip in Notes mode.</summary>
    [MenuEntry("Open Piano Roll")]
    internal class OpenPianoRollAction : ClipAction
    {
        private static CsoundUnityNoteSequence SequenceOf(IEnumerable<TimelineClip> clips)
        {
            var all = clips.ToArray();
            var template = all.Length == 1 ? (all[0].asset as CsoundUnityScorePlayableClip)?.template : null;
            return template != null && template.scoreInfo.mode == CsoundUnityScorePlayableBehaviour.ScoreMode.Notes ? template.noteSequence : null;
        }

        /// <summary>Shows the entry on one clip in Notes mode that has a sequence.</summary>
        /// <param name="clips">The clips the menu was opened on.</param>
        /// <returns>Whether the entry applies to them.</returns>
        public override ActionValidity Validate(IEnumerable<TimelineClip> clips)
            => SequenceOf(clips) != null ? ActionValidity.Valid : ActionValidity.NotApplicable;

        /// <summary>Opens the piano roll on the clip's sequence.</summary>
        /// <param name="clips">The clips the menu was opened on.</param>
        /// <returns>True, the window was opened.</returns>
        public override bool Execute(IEnumerable<TimelineClip> clips)
        {
            var clip = clips.First();
            PianoRollWindow.Open(SequenceOf(new[] { clip }), NoteClips.CsoundOf(clip));
            return true;
        }
    }

    /// <summary>Draws the notes of a Score clip in Notes mode inside the clip, in the Timeline window.</summary>
    [CustomTimelineEditor(typeof(CsoundUnityScorePlayableClip))]
    internal class NoteClipDrawer : ClipEditor
    {
        private const int MaxPasses = 256;

        /// <summary>A sequence dropped on a Score track makes a clip that is ready to play it.</summary>
        /// <param name="clip">The new clip.</param>
        /// <param name="track">The track it goes on.</param>
        /// <param name="clonedFrom">The clip it is a copy of, or null.</param>
        public override void OnCreate(TimelineClip clip, TrackAsset track, TimelineClip clonedFrom)
        {
            base.OnCreate(clip, track, clonedFrom);
            if (clonedFrom != null || !(clip.asset is CsoundUnityScorePlayableClip asset)) return;
            var sequence = asset.template.noteSequence;
            if (sequence != null) NoteClips.Assign(clip, sequence);
        }

        /// <summary>Draws the notes, one strip for each part, and a line where the phrase starts again.</summary>
        /// <param name="clip">The clip being drawn.</param>
        /// <param name="region">The visible part of it.</param>
        public override void DrawBackground(TimelineClip clip, ClipBackgroundRegion region)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!(clip.asset is CsoundUnityScorePlayableClip asset) ||
                asset.template.scoreInfo.mode != CsoundUnityScorePlayableBehaviour.ScoreMode.Notes) return;
            var phrase = asset.template.AuthoredNotes;
            if (phrase == null || phrase.IsEmpty || phrase.lengthBeats <= 0 || region.endTime <= region.startTime) return;

            var strips = phrase.parts.Count(p => p.notes.Count > 0);
            if (strips == 0) return;
            var area = region.position;
            area.yMin += 2;
            area.yMax -= 2;
            var secondsPerBeat = NoteClips.SecondsPerBeat(asset.template);
            var pixelsPerSecond = area.width / (region.endTime - region.startTime);
            var strip = area.height / strips;
            var y = area.yMin;
            for (var i = 0; i < phrase.parts.Count; i++)
            {
                var part = phrase.parts[i];
                if (part.notes.Count == 0) continue;
                DrawStrip(part, NotePartsView.ColorOf(i), new Rect(area.x, y, area.width, strip));
                y += strip;
            }

            foreach (var start in Passes())
            {
                if (start > region.startTime)
                {
                    EditorGUI.DrawRect(new Rect(X(start), region.position.y, 1, region.position.height), new Color(1, 1, 1, 0.35f));
                }
            }

            float X(double seconds) => (float)(area.x + (seconds - region.startTime) * pixelsPerSecond);

            IEnumerable<double> Passes()
            {
                var length = phrase.lengthBeats * secondsPerBeat;
                var first = Math.Max(0, (int)Math.Floor(region.startTime / length));
                for (var pass = first; pass < first + MaxPasses; pass++)
                {
                    var start = pass * length;
                    if (start >= region.endTime || pass > 0 && asset.template.scoreInfo.notesPlayOnce) yield break;
                    yield return start;
                }
            }

            void DrawStrip(NotePart part, Color color, Rect rect)
            {
                color.a = part.enabled ? 0.8f : 0.2f;
                int low = int.MaxValue, high = 0;
                double longest = 0;
                foreach (var note in part.notes)
                {
                    low = Math.Min(low, note.midi);
                    high = Math.Max(high, note.midi);
                    longest = Math.Max(longest, note.length);
                }
                var range = high - low;
                var thickness = Mathf.Clamp(rect.height / (range + 1), 1f, Mathf.Max(1f, rect.height * 0.6f));
                foreach (var start in Passes())
                {
                    // A note that started before the visible part may still reach into it.
                    for (var n = part.FirstNoteAt((region.startTime - start) / secondsPerBeat - longest); n < part.notes.Count; n++)
                    {
                        var note = part.notes[n];
                        if (note.start >= phrase.lengthBeats || start + note.start * secondsPerBeat > region.endTime) break;
                        var from = Mathf.Max(X(start + note.start * secondsPerBeat), rect.xMin);
                        var to = Mathf.Min(X(start + (note.start + note.length) * secondsPerBeat), rect.xMax);
                        if (to < rect.xMin) continue;
                        var height = range == 0 ? 0.5f : (note.midi - low) / (float)range;
                        EditorGUI.DrawRect(new Rect(from, Mathf.Lerp(rect.yMax - thickness - 1, rect.yMin, height), Mathf.Max(1.5f, to - from - 1), thickness), color);
                    }
                }
            }
        }
    }
}

#endif
