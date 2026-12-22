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
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Score = Csound.Unity.Timelines.CsoundUnityScorePlayableBehaviour;

namespace Csound.Unity
{
    /// <summary>Finds what would keep an adaptive music from playing as it is written, with the way to put it right.</summary>
    internal static class AdaptiveMusicChecks
    {
        internal struct Issue
        {
            public string Text;
            public string FixName;
            public Action Fix;
        }

        /// <summary>The Score tracks of a Timeline, from top to bottom.</summary>
        public static List<TrackAsset> TracksOf(TimelineAsset timeline)
            => timeline == null ? new List<TrackAsset>() : timeline.GetOutputTracks().Where(t => t is CsoundUnityScoreTrack).ToList();

        public static IEnumerable<CsoundUnityScorePlayableClip> ClipsOf(TrackAsset track)
            => track == null ? Enumerable.Empty<CsoundUnityScorePlayableClip>()
                : track.GetClips().Select(c => c.asset as CsoundUnityScorePlayableClip).Where(c => c != null);

        public static bool PlaysNotes(TrackAsset track) => ClipsOf(track).Any(c => c.template.scoreInfo.mode == Score.ScoreMode.Notes);

        /// <summary>The names a gate can choose on a track: parts and drum sounds of its sequences, or lanes of its clips.</summary>
        public static List<string> PartsOf(TrackAsset track, AdaptiveLayer layer)
        {
            var names = new List<string>();
            foreach (var clip in ClipsOf(track))
            {
                var info = clip.template.scoreInfo;
                if (info.mode == Score.ScoreMode.Pattern) names.AddRange(info.patternLanes.Select(l => Score.PartName(l.label, l.instrN)));
                else if (info.mode == Score.ScoreMode.Step) names.AddRange(info.stepLanes.Select(l => Score.PartName(l.label, l.instrN)));
                else if (info.mode == Score.ScoreMode.Notes && !layer.HasSequences && clip.template.AuthoredNotes != null) Add(clip.template.AuthoredNotes);
            }
            foreach (var sequence in layer.sequences.Where(s => s != null)) Add(sequence.Current);
            return names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();

            void Add(NotePhrase phrase)
            {
                foreach (var part in phrase.parts)
                {
                    names.Add(Score.PartName(part.name, part.instrument));
                    names.AddRange(part.sounds.Select(s => s.name));
                }
            }
        }

        /// <summary>What is wrong with the music itself.</summary>
        public static List<Issue> Of(CsoundUnityAdaptiveMusic asset, CsoundUnity csound)
        {
            var issues = new List<Issue>();
            var music = asset.Current;
            void Warn(string text, string fixName = null, Action<CsoundUnityAdaptiveMusic> fix = null) => issues.Add(new Issue
            {
                Text = text, FixName = fixName,
                Fix = fix == null ? (Action)null : () => NoteEdits.Change(asset, fixName, fix)
            });

            if (music.timeline == null)
            {
                Warn("Choose the Timeline whose tracks the sections play.");
                return issues;
            }

            CheckNames(music.sections.Select(s => s.name), "section", Warn);
            CheckNames(music.parameters.Select(p => p.name), "parameter", Warn);
            CheckNames(music.stingers.Select(s => s.name), "stinger", Warn);

            var tracks = TracksOf(music.timeline);
            var csd = csound != null ? csound.csoundString : null;
            var instruments = InstrumentNames.Of(csd);
            var channels = new List<(string channel, string user)> { (music.sectionChannel, "the section number") };
            channels.AddRange(music.parameters.Select(p => (p.channel, $"\"{p.name}\"")));

            for (var i = 0; i < music.sections.Count; i++)
            {
                var index = i;
                var section = music.sections[i];
                var name = NameOr(section.name, "(no name)");
                if (section.playBars > 0 && !string.IsNullOrEmpty(section.next) && music.Section(section.next) == null)
                {
                    Warn($"{name} goes on to \"{section.next}\", which is not there: the music would stop.");
                }
                var lost = section.layers.Count(l => l.track == null || !tracks.Contains(l.track));
                if (lost > 0)
                {
                    Warn($"{name} has {lost} {(lost == 1 ? "track" : "tracks")} that the Timeline no longer has.", "Remove",
                        m => m.sections[index].layers.RemoveAll(l => l.track == null || !tracks.Contains(l.track)));
                }
                foreach (var layer in section.layers.Where(l => l.track != null))
                {
                    if (layer.HasSequences && !PlaysNotes(layer.track))
                    {
                        Warn($"{name} gives sequences to {layer.track.name}, which has no clip in Notes mode to play them.");
                    }
                    var where = $"{layer.track.name} in {name}";
                    CheckGate(music, layer, where, Warn);
                    channels.Add((layer.gainChannel, where));
                    foreach (var part in layer.parts)
                    {
                        CheckGate(music, part, $"{part.part} of {where}", Warn);
                        channels.Add((part.gainChannel, $"{part.part} of {where}"));
                    }
                }
            }

            var gains = music.sections.SelectMany(s => s.layers).Where(l => l.track != null)
                .SelectMany(l => l.parts.Append<AdaptiveGate>(l).Select(g => (channel: g.gainChannel, l.track)))
                .Where(g => !string.IsNullOrEmpty(g.channel)).Distinct().GroupBy(g => g.channel);
            foreach (var shared in gains.Where(g => g.Count() > 1))
            {
                Warn($"{string.Join(" and ", shared.Select(g => g.track.name))} share the gain channel \"{shared.Key}\": one can't fade out while the other plays.");
            }

            foreach (var rule in music.rules)
            {
                var title = $"{NameOr(rule.from, "Any")} to {NameOr(rule.to, "any")}";
                foreach (var name in new[] { rule.from, rule.to, rule.bridge }.Where(n => !string.IsNullOrEmpty(n) && music.Section(n) == null).Distinct())
                {
                    Warn($"The change from {title} names \"{name}\", which is not a section.");
                }
                if (string.IsNullOrEmpty(rule.from) && string.IsNullOrEmpty(rule.to))
                {
                    Warn("A change from any section to any other is what \"Every other change\" is for: this one is never used.", "Remove",
                        m => m.rules.RemoveAll(r => string.IsNullOrEmpty(r.from) && string.IsNullOrEmpty(r.to)));
                }
            }
            foreach (var twice in music.rules.GroupBy(r => (r.from ?? string.Empty, r.to ?? string.Empty)).Where(g => g.Count() > 1))
            {
                Warn($"There are {twice.Count()} changes from {NameOr(twice.Key.Item1, "Any")} to {NameOr(twice.Key.Item2, "any")}: only the first is used.");
            }
            foreach (var rule in music.rules.Append(music.defaultRule).Where(r => !string.IsNullOrEmpty(r.stinger) && music.Stinger(r.stinger) == null))
            {
                Warn($"A change plays the stinger \"{rule.stinger}\", which is not there.");
            }
            foreach (var stinger in music.stingers.Where(s => s.sequence == null))
            {
                if (string.IsNullOrWhiteSpace(stinger.instrument)) Warn($"The stinger {stinger.name} has neither a sequence nor an instrument.");
                else if (InstrumentNames.IsMissing(stinger.instrument, instruments)) Warn($"The csd has no instrument {stinger.instrument}, which the stinger {stinger.name} plays.");
            }

            if (!string.IsNullOrEmpty(csd))
            {
                foreach (var unread in channels.Where(c => !string.IsNullOrEmpty(c.channel) && !csd.Contains($"\"{c.channel}\"")).GroupBy(c => c.channel))
                {
                    Warn($"The csd does not read the channel \"{unread.Key}\", used by {unread.First().user}.");
                }
            }

            CheckClips(music, tracks, issues);
            return issues;
        }

        private static string NameOr(string name, string any) => string.IsNullOrEmpty(name) ? any : name;

        private static void CheckNames(IEnumerable<string> names, string kind, Action<string, string, Action<CsoundUnityAdaptiveMusic>> warn)
        {
            foreach (var group in names.GroupBy(n => n ?? string.Empty))
            {
                if (group.Key.Length == 0) warn($"A {kind} has no name, so nothing can ask for it.", null, null);
                else if (group.Count() > 1) warn($"{group.Count()} {kind}s are called \"{group.Key}\": only the first is used.", null, null);
            }
        }

        private static void CheckGate(CsoundUnityAdaptiveMusic music, AdaptiveGate gate, string where,
            Action<string, string, Action<CsoundUnityAdaptiveMusic>> warn)
        {
            if (gate.Follows && music.Parameter(gate.parameter) == null)
            {
                warn($"{where} follows \"{gate.parameter}\", which is not a parameter: it is always heard.", null, null);
            }
        }

        /// <summary>What the clips do that a section could not control.</summary>
        private static void CheckClips(CsoundUnityAdaptiveMusic music, List<TrackAsset> tracks, List<Issue> issues)
        {
            var length = music.timeline.duration;
            foreach (var track in tracks.Where(music.Holds))
            {
                foreach (var clip in track.GetClips())
                {
                    if (!(clip.asset is CsoundUnityScorePlayableClip score)) continue;
                    var info = score.template.scoreInfo;
                    var ownTempo = !score.template.followSharedTempo && info.mode != Score.ScoreMode.Notes && info.mode != Score.ScoreMode.Score;
                    if (info.mode == Score.ScoreMode.Score)
                    {
                        issues.Add(new Issue { Text = $"{track.name} has a clip in Score mode, which sends its text once and can't be silenced by a section." });
                    }
                    else if (info.mode == Score.ScoreMode.Pattern && !info.patternPerStepBpm || info.mode == Score.ScoreMode.Step && !info.stepPerStepBpm)
                    {
                        issues.Add(ClipIssue(score, $"{track.name} sends a whole cycle ahead, so a change of section reaches it late.",
                            "Send Step by Step", b => b.scoreInfo.patternPerStepBpm = b.scoreInfo.stepPerStepBpm = b.followSharedTempo = true));
                    }
                    else if (ownTempo)
                    {
                        issues.Add(ClipIssue(score, $"{track.name} keeps a tempo of its own, so its bars can drift from those of the sections.",
                            "Follow the Shared Tempo", b => b.followSharedTempo = true));
                    }
                }
                var clips = track.GetClips().OrderBy(c => c.start).ToList();
                var reached = 0.0;
                foreach (var clip in clips.Where(c => c.start <= reached + 0.001)) reached = Math.Max(reached, clip.end);
                if (reached < length - 0.001)
                {
                    issues.Add(new Issue
                    {
                        Text = clips.Count == 0 ? $"{track.name} has no clip, so it is silent."
                            : $"The clips of {track.name} do not cover the whole Timeline, so it is silent where there are none."
                    });
                }
            }
        }

        private static Issue ClipIssue(CsoundUnityScorePlayableClip clip, string text, string fixName, Action<Score> fix) => new Issue
        {
            Text = text, FixName = fixName,
            Fix = () =>
            {
                Undo.RecordObject(clip, fixName);
                fix(clip.template);
                EditorUtility.SetDirty(clip);
            }
        };

        /// <summary>What is wrong with the scene that plays the music.</summary>
        public static List<Issue> Of(CsoundUnityAdaptiveMusicPlayer player)
        {
            var issues = new List<Issue>();
            void Warn(string text, string fixName = null, UnityEngine.Object changed = null, Action fix = null) => issues.Add(new Issue
            {
                Text = text, FixName = fixName, Fix = fix == null ? (Action)null : () =>
                {
                    if (changed != null) Undo.RecordObject(changed, fixName);
                    fix();
                    if (changed != null) EditorUtility.SetDirty(changed);
                }
            });

            var controller = ControllerOf(player);
            if (controller == null)
            {
                Warn("There is no Timeline Controller, which gives the music its tempo.", "Add One Here", null,
                    () => player.controller = Undo.AddComponent<CsoundUnityTimelineController>(player.gameObject));
                return issues;
            }
            if (!controller.useMasterTempo || !controller.useSharedBeatClock)
            {
                Warn("The Timeline Controller does not keep the clips on one tempo and one beat.", "Turn Them On", controller,
                    () => controller.useMasterTempo = controller.useSharedBeatClock = true);
            }

            var director = controller.ResolvedDirector;
            if (director == null)
            {
                Warn("There is no Playable Director to play the Timeline.", "Add One Here", null,
                    () => controller.director = Undo.AddComponent<PlayableDirector>(controller.gameObject));
                return issues;
            }
            if (director.extrapolationMode != DirectorWrapMode.Loop)
            {
                Warn("The Playable Director does not loop, so the music ends with the Timeline.", "Loop", director,
                    () => director.extrapolationMode = DirectorWrapMode.Loop);
            }
            if (director.playOnAwake)
            {
                Warn("The Playable Director plays on its own as the scene starts, and the player starts it again.", "Leave It to the Player", director,
                    () => director.playOnAwake = false);
            }

            var music = player.Music;
            if (music == null || music.timeline == null) return issues;
            if (player.csound == null && TracksOf(music.timeline).All(t => director.GetGenericBinding(t) == null))
            {
                Warn("No track has a CsoundUnity to play on. Assign one here.");
            }

            var bpm = controller.useMusicalTransport ? controller.referenceBpm : controller.masterBpm;
            var barSeconds = music.BarBeats * 60 / Math.Max(1, bpm);
            var bars = music.timeline.duration / barSeconds;
            var restarts = TracksOf(music.timeline).Any(t => !PlaysNotes(t) && ClipsOf(t).Any());
            if (restarts && Math.Abs(bars - Math.Round(bars)) * barSeconds > 0.002)
            {
                Warn($"At {bpm:0.##} BPM the Timeline lasts {bars:0.##} bars. The clips that are not in Notes mode start over with it, " +
                     $"off the beat: {Math.Max(1, Math.Round(bars)):0} bars would be {Math.Max(1, Math.Round(bars)) * barSeconds:0.###} seconds.");
            }
            return issues;
        }

        internal static CsoundUnityTimelineController ControllerOf(CsoundUnityAdaptiveMusicPlayer player)
        {
            if (player.controller != null) return player.controller;
            var own = player.GetComponent<CsoundUnityTimelineController>();
            return own != null ? own : Csound.Unity.Utilities.SceneObjectUtils.FindAny<CsoundUnityTimelineController>();
        }

        /// <summary>Draws the issues, each with the button that puts it right when there is one.</summary>
        public static void Draw(List<Issue> issues)
        {
            foreach (var issue in issues)
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label(EditorGUIUtility.IconContent("console.warnicon.sml"), GUILayout.ExpandWidth(false));
                    EditorGUILayout.LabelField(issue.Text, EditorStyles.wordWrappedMiniLabel, GUILayout.MinWidth(60));
                    if (issue.Fix == null || !GUILayout.Button(issue.FixName, EditorStyles.miniButton, GUILayout.ExpandWidth(false))) continue;
                    issue.Fix();
                    GUIUtility.ExitGUI();
                }
            }
        }
    }
}

#endif
