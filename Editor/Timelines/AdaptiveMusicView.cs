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
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

namespace Csound.Unity
{
    /// <summary>
    /// Draws and edits an adaptive music: sections, changes, parameters and stingers. The inspector of the asset and
    /// the one of the player both draw this one.
    /// </summary>
    internal class AdaptiveMusicView
    {
        private const string Keys = "CsoundUnity.AdaptiveMusic.";
        private const float Indent = 14;

        private CsoundUnityAdaptiveMusic _asset;
        private CsoundUnity _csound;
        private List<TrackAsset> _tracks;

        private CsoundUnityAdaptiveMusic Music => _asset.Current;

        /// <summary>Draws everything the music holds and applies what is changed in it.</summary>
        /// <param name="asset">The music.</param>
        /// <param name="csound">The instance whose channels and instruments the menus list, or null.</param>
        public void Draw(CsoundUnityAdaptiveMusic asset, CsoundUnity csound)
        {
            _asset = asset;
            _csound = csound;
            _tracks = AdaptiveMusicChecks.TracksOf(Music.timeline);

            NoteEdits.DrawDraftBar(asset);
            AdaptiveMusicChecks.Draw(AdaptiveMusicChecks.Of(asset, csound));

            ObjectRow(new GUIContent("Timeline", "The Timeline whose tracks the sections play."), Music.timeline, "Choose Timeline", (m, t) => m.timeline = t);
            if (Music.timeline == null) return;
            FloatRow(new GUIContent("Beats per Bar", "In quarter notes: 4 in 4/4, 3 in 3/4 and 6/8, 3.5 in 7/8."), (float)Music.BarBeats, "Change the Metre",
                (m, v) => m.beatsPerBar = Mathf.Max(0.25f, v));
            if (Music.sections.Count > 0)
            {
                NameRow(new GUIContent("Starts With", "The section the music starts with."), Music.FirstSection.name, Sections, null, "Choose First Section",
                    (m, v) => m.initialSection = v);
            }

            EditorGUILayout.Space();
            if (Header("Sections", Music.sections.Count, "The states of the music, and what plays in each.", AddSection))
            {
                for (var i = 0; i < Music.sections.Count; i++) DrawSection(i);
            }
            if (Header("Changes", Music.rules.Count, "When and how one section goes into another.", AddRule))
            {
                DrawRule(-1);
                for (var i = 0; i < Music.rules.Count; i++) DrawRule(i);
            }
            if (Header("Parameters", Music.parameters.Count, "Values the game sets, such as an intensity: they open layers and move Csound channels.", AddParameter))
            {
                for (var i = 0; i < Music.parameters.Count; i++) DrawParameter(i);
            }
            if (Header("Stingers", Music.stingers.Count, "Short pieces played once over the music.", AddStinger))
            {
                for (var i = 0; i < Music.stingers.Count; i++) DrawStinger(i);
            }
            if (Header("More", -1, null, null))
            {
                using (Box())
                {
                    FloatRow(new GUIContent("Layer Fade", "Seconds a track or a part with a gain channel takes to come in and go out when a parameter moves it."),
                        Music.layerFade, "Change the Fade", (m, v) => m.layerFade = Mathf.Max(0, v));
                    ChannelRow(new GUIContent("Section Channel", "A Csound channel that receives the number of the section that plays, from 0."),
                        Music.sectionChannel, (m, v) => m.sectionChannel = v);
                }
            }
        }

        private IEnumerable<string> Sections => Music.sections.Select(s => s.name);
        private IEnumerable<string> Parameters => Music.parameters.Select(p => p.name);
        private IEnumerable<string> Stingers => Music.stingers.Select(s => s.name);

        private void Change(string name, Action<CsoundUnityAdaptiveMusic> change) => NoteEdits.Change(_asset, name, change);

        #region Sections

        private void DrawSection(int index)
        {
            var section = Music.sections[index];
            var bars = Music.PhraseBeats(section) / Music.BarBeats;
            var info = (section.playBars > 0 ? $"{Count(section.playBars, "bar")}, then {(string.IsNullOrEmpty(section.next) ? "ends" : section.next)}" : Count(bars, "bar")) +
                       $", {Count(section.layers.Count, "track")}";
            if (!Row($"section.{index}", NameOr(section.name, "(no name)"), info, ItemMenu(m => m.sections, index, "Section"), NotePartsView.ColorOf(index))) return;

            using (Box())
            {
                TextRow(new GUIContent("Name", "The name the game asks for."), section.name, "Rename Section", (m, v) => RenameSection(m, index, v));
                BarsRow(new GUIContent("Phrase Bars", "How many bars its phrase lasts, for the changes that wait for the end of it. 0 takes the longest sequence."),
                    section.phraseBars, $"as its sequences: {bars:0.##}", "Change the Phrase", (m, v) => m.sections[index].phraseBars = v);
                BarsRow(new GUIContent("Ends After Bars", "How many bars it plays before the next section comes in on its own. 0 plays it until another one is asked for."),
                    section.playBars, "until another is asked for", "Change the Length", (m, v) => m.sections[index].playBars = v);
                if (section.playBars > 0)
                {
                    NameRow(new GUIContent("Then", "The section that follows."), section.next, Sections, "The Music Ends", "Choose What Follows",
                        (m, v) => m.sections[index].next = v);
                }
                ObjectRow(new GUIContent("Preset", "Channel values to set as the section comes in."), section.preset, "Choose Preset", (m, v) => m.sections[index].preset = v);
                if (section.preset != null)
                {
                    FloatRow(new GUIContent("Preset Seconds", "How long the channels take to reach the preset. 0 sets them at once."), section.presetSeconds,
                        "Change the Preset Time", (m, v) => m.sections[index].presetSeconds = Mathf.Max(0, v));
                    var kept = CsoundUnityAdaptiveMusicPlayer.LeftOut(Music, section);
                    if (kept.Count > 0) EditorGUILayout.LabelField(" ", $"Not set, the music moves them: {string.Join(", ", kept)}", EditorStyles.wordWrappedMiniLabel);
                }

                EditorGUILayout.LabelField(new GUIContent("Tracks", "The tracks of the Timeline that are heard in this section. A track in no section at all is always heard."),
                    EditorStyles.boldLabel);
                if (_tracks.Count == 0) EditorGUILayout.LabelField("The Timeline has no Score track.", EditorStyles.miniLabel);
                foreach (var track in _tracks) DrawTrack(index, track);
            }
        }

        private void DrawTrack(int section, TrackAsset track)
        {
            var layer = Music.sections[section].LayerOf(track);
            var rect = EditorGUILayout.GetControlRect();
            var toggle = new Rect(rect.x, rect.y, 18, rect.height);
            if (EditorGUI.Toggle(toggle, new GUIContent(string.Empty, "Whether the track is heard in this section."), layer != null) != (layer != null))
            {
                if (layer != null) Change("Take a Track Out", m => m.sections[section].layers.RemoveAll(l => l.track == track));
                else Change("Put a Track In", m => m.sections[section].layers.Add(new AdaptiveLayer { track = track }));
                GUIUtility.ExitGUI();
            }

            var key = $"track.{section}.{track.name}";
            var arrow = new Rect(toggle.xMax + 2, rect.y, 14, rect.height);
            var label = new Rect(arrow.xMax, rect.y, Mathf.Min(110, (rect.width - 34) * 0.4f), rect.height);
            var info = new Rect(label.xMax + 4, rect.y, rect.xMax - label.xMax - 4, rect.height);
            using (new EditorGUI.DisabledScope(layer == null)) GUI.Label(label, new GUIContent(track.name, track.name));
            if (layer == null) return;
            var summary = Summary(layer);
            GUI.Label(info, new GUIContent(summary, summary), EditorStyles.miniLabel);
            if (!Foldout(arrow, new Rect(label.x, rect.y, rect.xMax - label.x, rect.height), key)) return;

            AdaptiveLayer Of(CsoundUnityAdaptiveMusic m) => m.sections[section].LayerOf(track);
            using (Box(1))
            {
                if (AdaptiveMusicChecks.PlaysNotes(track)) DrawSequences(layer, Of);
                DrawGate(layer, Of, "the section");
                var parts = AdaptiveMusicChecks.PartsOf(track, layer);
                parts.AddRange(layer.parts.Select(p => p.part).Where(p => !parts.Contains(p)));
                if (parts.Count < 2 && layer.parts.Count == 0) return;
                EditorGUILayout.LabelField(new GUIContent("Parts", "A part can follow a parameter of its own. The others are heard with the track."), EditorStyles.miniBoldLabel);
                foreach (var part in parts) DrawPart(section, track, layer, part);
            }
        }

        private void DrawPart(int section, TrackAsset track, AdaptiveLayer layer, string name)
        {
            var part = layer.PartOf(name);
            var key = $"part.{section}.{track.name}.{name}";
            var rect = EditorGUILayout.GetControlRect();
            var arrow = new Rect(rect.x, rect.y, 14, rect.height);
            var label = new Rect(arrow.xMax, rect.y, Mathf.Min(110, rect.width * 0.4f), rect.height);
            GUI.Label(label, new GUIContent(name, name), EditorStyles.miniLabel);
            GUI.Label(new Rect(label.xMax + 4, rect.y, rect.xMax - label.xMax - 4, rect.height), part == null ? "with the track" : GateSummary(part, "with the track"),
                EditorStyles.miniLabel);
            if (!Foldout(arrow, new Rect(label.x, rect.y, rect.xMax - label.x, rect.height), key)) return;
            using (Box(1))
            {
                // A part gets an entry of its own with the first thing that is set on it.
                DrawGate(part ?? new AdaptivePart { part = name }, m =>
                {
                    var owner = m.sections[section].LayerOf(track);
                    var own = owner.PartOf(name);
                    if (own == null) owner.parts.Add(own = new AdaptivePart { part = name });
                    return own;
                }, "the track");
            }
        }

        private void DrawSequences(AdaptiveLayer layer, Func<CsoundUnityAdaptiveMusic, AdaptiveLayer> of)
        {
            var label = new GUIContent("Plays", "The sequence this track plays here, or several that take turns. Empty, it plays the one of its clip.");
            for (var i = 0; i <= layer.sequences.Count; i++)
            {
                var slot = i;
                var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), i == 0 ? label : i == layer.sequences.Count ? new GUIContent("Then", "Drop another sequence here, to take turns.") : new GUIContent(" "));
                var open = new Rect(rect.xMax - 40, rect.y, 40, rect.height);
                var held = i < layer.sequences.Count ? layer.sequences[i] : null;
                if (held != null) rect.width -= 44;
                EditorGUI.BeginChangeCheck();
                var chosen = (CsoundUnityNoteSequence)EditorGUI.ObjectField(rect, held, typeof(CsoundUnityNoteSequence), false);
                if (EditorGUI.EndChangeCheck())
                {
                    Change("Choose Sequence", m =>
                    {
                        var sequences = of(m).sequences;
                        if (slot == sequences.Count) sequences.Add(chosen);
                        else sequences[slot] = chosen;
                        sequences.RemoveAll(s => s == null);
                    });
                    GUIUtility.ExitGUI();
                }
                if (held != null && GUI.Button(open, new GUIContent("Edit", "Open it in the piano roll."), EditorStyles.miniButton)) PianoRollWindow.Open(held, _csound);
            }
            if (layer.sequences.Count < 2) return;
            EnumRow(new GUIContent("Take Turns", "In Order goes through the list, Random draws one each time, No Repeat never plays the same twice in a row."),
                layer.variants, "Change the Turns", (m, v) => of(m).variants = v);
        }

        private void DrawGate(AdaptiveGate gate, Func<CsoundUnityAdaptiveMusic, AdaptiveGate> of, string with)
        {
            NameRow(new GUIContent("Heard", "Always, or while a parameter is between two values. It changes on the bar."), gate.parameter, Parameters, $"With {with}",
                "Choose When It Is Heard", (m, v) =>
                {
                    var target = of(m);
                    target.parameter = v;
                    var chosen = m.Parameter(v);
                    if (chosen != null) (target.min, target.max) = ((chosen.min + chosen.max) / 2, chosen.max);
                });
            var parameter = Music.Parameter(gate.parameter);
            if (parameter != null)
            {
                float low = gate.min, high = gate.max;
                var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent("Between", "The values of the parameter it is heard at."));
                EditorGUI.BeginChangeCheck();
                low = EditorGUI.FloatField(new Rect(rect.x, rect.y, 40, rect.height), (float)Math.Round(low, 3));
                high = EditorGUI.FloatField(new Rect(rect.xMax - 40, rect.y, 40, rect.height), (float)Math.Round(high, 3));
                EditorGUI.MinMaxSlider(new Rect(rect.x + 45, rect.y, Mathf.Max(10, rect.width - 90), rect.height), ref low, ref high, parameter.min, parameter.max);
                if (EditorGUI.EndChangeCheck()) Change("Change When It Is Heard", m => (of(m).min, of(m).max) = (low, Mathf.Max(low, high)));
            }
            ChannelRow(new GUIContent("Gain Channel", "A Csound channel that goes to 1 as this comes in and to 0 as it goes out, for the csd to multiply the sound by. " +
                "Without one the notes stop and those already sounding end on their own."), gate.gainChannel, (m, v) => of(m).gainChannel = v);
        }

        private string Summary(AdaptiveLayer layer)
        {
            var sequences = layer.sequences.Where(s => s != null).Select(s => s.name).ToList();
            var plays = sequences.Count == 0 ? "its clip" : string.Join(layer.variants == AdaptiveVariants.InOrder ? ", " : " / ", sequences);
            var follows = GateSummary(layer, null);
            var parts = layer.parts.Count(p => p.Follows);
            return plays + (follows != null ? $", {follows}" : string.Empty) + (parts > 0 ? $", {Count(parts, "part")} on a parameter" : string.Empty);
        }

        private static string GateSummary(AdaptiveGate gate, string always)
            => gate.Follows ? $"{gate.parameter} {gate.min:0.##} to {gate.max:0.##}" : always;

        private void AddSection()
        {
            Change("Add Section", m =>
            {
                var section = new AdaptiveSection { name = FreeName("Section", m.sections.Select(s => s.name)) };
                // The first one starts with every track, and the others with what the one before them plays.
                if (m.sections.Count == 0) section.layers.AddRange(_tracks.Select(t => new AdaptiveLayer { track = t }));
                else section.layers.AddRange(m.sections[m.sections.Count - 1].layers.Select(CopyOf));
                m.sections.Add(section);
            });
            Open($"section.{Music.sections.Count - 1}");
        }

        private static AdaptiveLayer CopyOf(AdaptiveLayer layer)
        {
            var copy = new AdaptiveLayer
            {
                track = layer.track, sequences = layer.sequences.ToList(), variants = layer.variants,
                parameter = layer.parameter, min = layer.min, max = layer.max, gainChannel = layer.gainChannel
            };
            copy.parts.AddRange(layer.parts.Select(p => new AdaptivePart { part = p.part, parameter = p.parameter, min = p.min, max = p.max, gainChannel = p.gainChannel }));
            return copy;
        }

        /// <summary>Renames a section, and what names it with it.</summary>
        internal static void RenameSection(CsoundUnityAdaptiveMusic music, int index, string name)
        {
            var old = music.sections[index].name;
            music.sections[index].name = name;
            if (string.IsNullOrEmpty(old) || music.sections.Any(s => s.name == old)) return;
            string New(string used) => used == old ? name : used;
            music.initialSection = New(music.initialSection);
            foreach (var section in music.sections) section.next = New(section.next);
            foreach (var rule in music.rules) (rule.from, rule.to, rule.bridge) = (New(rule.from), New(rule.to), New(rule.bridge));
            music.defaultRule.bridge = New(music.defaultRule.bridge);
        }

        #endregion Sections

        #region Changes

        private void DrawRule(int index)
        {
            var rule = index < 0 ? Music.defaultRule : Music.rules[index];
            AdaptiveRule Of(CsoundUnityAdaptiveMusic m) => index < 0 ? m.defaultRule : m.rules[index];
            var title = index < 0 ? "Every other change" : $"{NameOr(rule.from, "Any")}  \u2192  {NameOr(rule.to, "Any")}";
            var info = When(rule.exitAt) + (string.IsNullOrEmpty(rule.bridge) ? string.Empty : $", through {rule.bridge}") +
                       (string.IsNullOrEmpty(rule.stinger) ? string.Empty : $", {rule.stinger}");
            if (!Row($"rule.{index}", title, info, index < 0 ? null : ItemMenu(m => m.rules, index, "Change"), null)) return;

            using (Box())
            {
                if (index >= 0)
                {
                    NameRow(new GUIContent("From", "The section that goes out."), rule.from, Sections, "Any", "Choose Section", (m, v) => Of(m).from = v);
                    NameRow(new GUIContent("To", "The section that comes in."), rule.to, Sections, "Any", "Choose Section", (m, v) => Of(m).to = v);
                }
                EnumRow(new GUIContent("Changes At", "The moment of the change."), rule.exitAt, "Change the Moment", (m, v) => Of(m).exitAt = v);
                EnumRow(new GUIContent("Comes In From", "Start plays the new sequences from their first beat, Same Point from where the old ones had got to."),
                    rule.enterAt, "Change the Entry", (m, v) => Of(m).enterAt = v);
                NameRow(new GUIContent("Through", "A section played once in between, such as a fill."), rule.bridge, Sections, "Nothing", "Choose Bridge", (m, v) => Of(m).bridge = v);
                NameRow(new GUIContent("Stinger", "Plays on the change."), rule.stinger, Stingers, "None", "Choose Stinger", (m, v) => Of(m).stinger = v);
                FloatRow(new GUIContent("Fade Out", "Seconds the tracks that go out take to fade, from the moment of the change."), rule.fadeOut, "Change the Fade",
                    (m, v) => Of(m).fadeOut = Mathf.Max(0, v));
                FloatRow(new GUIContent("Fade In", "Seconds the tracks that come in take to rise, from the moment of the change."), rule.fadeIn, "Change the Fade",
                    (m, v) => Of(m).fadeIn = Mathf.Max(0, v));
                if ((rule.fadeIn > 0 || rule.fadeOut > 0) && !Music.sections.Any(s => s.layers.Any(l => !string.IsNullOrEmpty(l.gainChannel))))
                {
                    EditorGUILayout.LabelField("Fades need a Gain Channel on the tracks of the sections.", EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        private static string When(NoteSwitchTime time)
        {
            switch (time)
            {
                case NoteSwitchTime.Immediate: return "at once";
                case NoteSwitchTime.NextBeat: return "on the beat";
                case NoteSwitchTime.NextBar: return "on the bar";
                default: return "at the end of the phrase";
            }
        }

        private void AddRule()
        {
            Change("Add Change", m => m.rules.Add(new AdaptiveRule { to = m.sections.Select(s => s.name).FirstOrDefault(n => m.rules.All(r => r.to != n)) }));
            Open($"rule.{Music.rules.Count - 1}");
        }

        #endregion Changes

        #region Parameters and stingers

        private void DrawParameter(int index)
        {
            var parameter = Music.parameters[index];
            var info = $"{parameter.min:0.##} to {parameter.max:0.##}" + (string.IsNullOrEmpty(parameter.channel) ? string.Empty : $", channel {parameter.channel}");
            if (!Row($"parameter.{index}", NameOr(parameter.name, "(no name)"), info, ItemMenu(m => m.parameters, index, "Parameter"), null)) return;
            using (Box())
            {
                TextRow(new GUIContent("Name", "The name the game sets it by."), parameter.name, "Rename Parameter", (m, v) => RenameParameter(m, index, v));
                FloatRow(new GUIContent("Lowest", "The lowest value it takes."), parameter.min, "Change the Range", (m, v) => m.parameters[index].min = v);
                FloatRow(new GUIContent("Highest", "The highest value it takes."), parameter.max, "Change the Range", (m, v) => m.parameters[index].max = v);
                FloatRow(new GUIContent("Starts At", "The value it has until the game sets it."), parameter.defaultValue, "Change the Start",
                    (m, v) => m.parameters[index].defaultValue = m.parameters[index].Clamp(v));
                ChannelRow(new GUIContent("Channel", "A Csound channel that receives it. Empty, it only opens and closes tracks and parts."), parameter.channel,
                    (m, v) => m.parameters[index].channel = v);
                if (string.IsNullOrEmpty(parameter.channel)) return;
                FloatRow(new GUIContent("Smoothing", "Seconds the channel takes to follow a change."), parameter.smoothing, "Change the Smoothing",
                    (m, v) => m.parameters[index].smoothing = Mathf.Max(0, v));
            }
        }

        /// <summary>Renames a parameter, and what follows it with it.</summary>
        internal static void RenameParameter(CsoundUnityAdaptiveMusic music, int index, string name)
        {
            var old = music.parameters[index].name;
            music.parameters[index].name = name;
            if (string.IsNullOrEmpty(old) || music.parameters.Any(p => p.name == old)) return;
            foreach (var layer in music.sections.SelectMany(s => s.layers))
            {
                foreach (var gate in layer.parts.Append<AdaptiveGate>(layer).Where(g => g.parameter == old)) gate.parameter = name;
            }
        }

        private void DrawStinger(int index)
        {
            var stinger = Music.stingers[index];
            var plays = stinger.sequence != null ? stinger.sequence.name : $"instr {NameOr(stinger.instrument, "?")}";
            if (!Row($"stinger.{index}", NameOr(stinger.name, "(no name)"), $"{plays}, {When(stinger.playAt)}", ItemMenu(m => m.stingers, index, "Stinger"), null)) return;
            using (Box())
            {
                TextRow(new GUIContent("Name", "The name the game plays it by."), stinger.name, "Rename Stinger", (m, v) => RenameStinger(m, index, v));
                ObjectRow(new GUIContent("Sequence", "What it plays. Empty, it is a single note."), stinger.sequence, "Choose Sequence", (m, v) => m.stingers[index].sequence = v);
                if (stinger.sequence == null)
                {
                    PickRow(new GUIContent("Instrument", "The Csound instrument of the note."), stinger.instrument, InstrumentNames.Of(_csound != null ? _csound.csoundString : null),
                        "Choose Instrument", (m, v) => m.stingers[index].instrument = v);
                    FloatRow(new GUIContent("Seconds", "How long the note lasts."), stinger.duration, "Change the Note", (m, v) => m.stingers[index].duration = Mathf.Max(0.001f, v));
                    TextRow(new GUIContent("P-fields", "What the note is given from p4 on, separated by spaces."), stinger.pFields, "Change the Note",
                        (m, v) => m.stingers[index].pFields = v);
                }
                EnumRow(new GUIContent("Plays At", "When it plays. On a change of section it plays with the change."), stinger.playAt, "Change the Moment",
                    (m, v) => m.stingers[index].playAt = v);
                FloatRow(new GUIContent("Not Again For", "Seconds before it can play again."), stinger.cooldown, "Change the Wait", (m, v) => m.stingers[index].cooldown = Mathf.Max(0, v));
            }
        }

        /// <summary>Renames a stinger, and the changes that play it with it.</summary>
        internal static void RenameStinger(CsoundUnityAdaptiveMusic music, int index, string name)
        {
            var old = music.stingers[index].name;
            music.stingers[index].name = name;
            if (string.IsNullOrEmpty(old) || music.stingers.Any(s => s.name == old)) return;
            foreach (var rule in music.rules.Append(music.defaultRule).Where(r => r.stinger == old)) rule.stinger = name;
        }

        private void AddParameter()
        {
            Change("Add Parameter", m => m.parameters.Add(new AdaptiveParameter { name = FreeName(m.parameters.Count == 0 ? "intensity" : "parameter", m.parameters.Select(p => p.name)) }));
            Open($"parameter.{Music.parameters.Count - 1}");
        }

        private void AddStinger()
        {
            Change("Add Stinger", m => m.stingers.Add(new AdaptiveStinger { name = FreeName("Hit", m.stingers.Select(s => s.name)) }));
            Open($"stinger.{Music.stingers.Count - 1}");
        }

        #endregion Parameters and stingers

        #region Rows

        private static string NameOr(string name, string other) => string.IsNullOrEmpty(name) ? other : name;

        private static string Count(double count, string of) => $"{count:0.##} {of}{(count == 1 ? string.Empty : "s")}";

        private static string FreeName(string wanted, IEnumerable<string> taken)
        {
            var names = new HashSet<string>(taken);
            var name = wanted;
            for (var i = 2; names.Contains(name); i++) name = $"{wanted} {i}";
            return name;
        }

        private string Key(string key) => $"{Keys}{_asset.name}.{key}";
        private void Open(string key) => SessionState.SetBool(Key(key), true);

        private bool Header(string title, int count, string tooltip, Action add)
        {
            var rect = EditorGUILayout.GetControlRect(false, 22);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1), new Color(0.5f, 0.5f, 0.5f, 0.35f));
            var button = new Rect(rect.xMax - 46, rect.y + 3, 46, 18);
            var line = new Rect(rect.x, rect.y + 3, rect.width - (add != null ? 50 : 0), 18);
            var key = Key(title);
            var open = SessionState.GetBool(key, count > 0);
            if (EditorGUI.Foldout(line, open, new GUIContent(count > 0 ? $"{title} ({count})" : title, tooltip), true, BoldFoldout) != open)
            {
                SessionState.SetBool(key, !open);
                GUIUtility.ExitGUI();
            }
            if (add == null || !GUI.Button(button, "Add", EditorStyles.miniButton)) return open;
            SessionState.SetBool(key, true);
            add();
            GUIUtility.ExitGUI();
            return open;
        }

        private static GUIStyle _boldFoldout;
        private static GUIStyle BoldFoldout => _boldFoldout ?? (_boldFoldout = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold });

        /// <summary>One line of a list, which opens on a click. A right click or the dots give its menu.</summary>
        private bool Row(string key, string title, string info, Func<GenericMenu> menu, Color? color)
        {
            var rect = EditorGUILayout.GetControlRect(false, 20);
            if (color.HasValue) EditorGUI.DrawRect(new Rect(rect.x, rect.y + 2, 4, rect.height - 4), color.Value);
            rect.xMin += 8;
            var dots = new Rect(rect.xMax - 20, rect.y + 1, 20, 18);
            if (menu != null)
            {
                var asked = GUI.Button(dots, EditorGUIUtility.IconContent("_Menu"), EditorStyles.label);
                if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
                {
                    asked = true;
                    Event.current.Use();
                }
                if (asked) menu().ShowAsContext();
                rect.width -= 22;
            }
            var arrow = new Rect(rect.x, rect.y + 1, 14, 18);
            var width = Mathf.Min(EditorStyles.label.CalcSize(new GUIContent(title)).x + 6, (rect.width - 14) * 0.6f);
            GUI.Label(new Rect(arrow.xMax, rect.y + 1, width, 18), new GUIContent(title, title));
            GUI.Label(new Rect(arrow.xMax + width, rect.y + 1, rect.xMax - arrow.xMax - width, 18), new GUIContent(info, info), EditorStyles.miniLabel);
            return Foldout(arrow, new Rect(arrow.xMax, rect.y, rect.xMax - arrow.xMax, rect.height), key);
        }

        private bool Foldout(Rect arrow, Rect line, string key)
        {
            key = Key(key);
            var open = SessionState.GetBool(key, false);
            var hierarchy = EditorGUIUtility.hierarchyMode;
            EditorGUIUtility.hierarchyMode = false;
            var clicked = EditorGUI.Foldout(arrow, open, GUIContent.none, false) != open;
            EditorGUIUtility.hierarchyMode = hierarchy;
            var current = Event.current;
            if (current.type == EventType.MouseDown && current.button == 0 && line.Contains(current.mousePosition))
            {
                current.Use();
                clicked = true;
            }
            if (!clicked) return open;
            SessionState.SetBool(key, !open);
            GUIUtility.ExitGUI();
            return open;
        }

        private Func<GenericMenu> ItemMenu<T>(Func<CsoundUnityAdaptiveMusic, List<T>> list, int index, string kind) => () =>
        {
            var menu = new GenericMenu();
            Move("Move Up", index - 1);
            Move("Move Down", index + 1);
            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent($"Remove {kind}"), false, () => Change($"Remove {kind}", m => list(m).RemoveAt(index)));
            return menu;

            void Move(string name, int to)
            {
                if (to < 0 || to >= list(Music).Count) menu.AddDisabledItem(new GUIContent(name));
                else menu.AddItem(new GUIContent(name), false, () => Change(name, m => (list(m)[index], list(m)[to]) = (list(m)[to], list(m)[index])));
            }
        };

        private static IDisposable Box(int level = 1) => new BoxScope(level);

        private sealed class BoxScope : IDisposable
        {
            private readonly EditorGUILayout.HorizontalScope _row = new EditorGUILayout.HorizontalScope();
            private readonly EditorGUILayout.VerticalScope _box;
            private readonly float _label = EditorGUIUtility.labelWidth;

            public BoxScope(int level)
            {
                GUILayout.Space(level * Indent);
                _box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                EditorGUIUtility.labelWidth = Mathf.Min(_label, 110);
            }

            public void Dispose()
            {
                EditorGUIUtility.labelWidth = _label;
                _box.Dispose();
                _row.Dispose();
            }
        }

        private void TextRow(GUIContent label, string value, string name, Action<CsoundUnityAdaptiveMusic, string> set)
        {
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUILayout.DelayedTextField(label, value);
            if (EditorGUI.EndChangeCheck()) Change(name, m => set(m, typed.Trim()));
        }

        private void FloatRow(GUIContent label, float value, string name, Action<CsoundUnityAdaptiveMusic, float> set)
        {
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUILayout.DelayedFloatField(label, value);
            if (EditorGUI.EndChangeCheck()) Change(name, m => set(m, typed));
        }

        /// <summary>A number of bars, with what happens at 0 written next to it.</summary>
        private void BarsRow(GUIContent label, int value, string atZero, string name, Action<CsoundUnityAdaptiveMusic, int> set)
        {
            var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), label);
            if (value <= 0)
            {
                GUI.Label(new Rect(rect.x + 44, rect.y, rect.width - 44, rect.height), new GUIContent(atZero, atZero), EditorStyles.miniLabel);
                rect.width = 40;
            }
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUI.DelayedIntField(rect, value);
            if (EditorGUI.EndChangeCheck()) Change(name, m => set(m, Mathf.Max(0, typed)));
        }

        private void EnumRow<T>(GUIContent label, T value, string name, Action<CsoundUnityAdaptiveMusic, T> set) where T : Enum
        {
            EditorGUI.BeginChangeCheck();
            var chosen = (T)EditorGUILayout.EnumPopup(label, value);
            if (EditorGUI.EndChangeCheck()) Change(name, m => set(m, chosen));
        }

        private void ObjectRow<T>(GUIContent label, T value, string name, Action<CsoundUnityAdaptiveMusic, T> set) where T : UnityEngine.Object
        {
            EditorGUI.BeginChangeCheck();
            var chosen = (T)EditorGUILayout.ObjectField(label, value, typeof(T), false);
            if (!EditorGUI.EndChangeCheck()) return;
            Change(name, m => set(m, chosen));
            GUIUtility.ExitGUI();
        }

        /// <summary>Picks a name from those that are there, or none when that has a meaning.</summary>
        private void NameRow(GUIContent label, string value, IEnumerable<string> names, string none, string action, Action<CsoundUnityAdaptiveMusic, string> set)
        {
            var options = names.Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
            var known = string.IsNullOrEmpty(value) || options.Contains(value);
            var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), label);
            var shown = string.IsNullOrEmpty(value) ? none ?? "Choose..." : known ? value : $"{value} (missing)";
            if (!EditorGUI.DropdownButton(rect, new GUIContent(shown), FocusType.Keyboard, EditorStyles.popup)) return;
            var menu = new GenericMenu();
            if (none != null) menu.AddItem(new GUIContent(none), string.IsNullOrEmpty(value), () => Change(action, m => set(m, string.Empty)));
            foreach (var option in options) menu.AddItem(new GUIContent(NoteSequenceGUI.MenuText(option)), option == value, () => Change(action, m => set(m, option)));
            menu.DropDown(rect);
        }

        /// <summary>A name that can be typed, or picked from what the csd declares.</summary>
        private void PickRow(GUIContent label, string value, List<string> options, string action, Action<CsoundUnityAdaptiveMusic, string> set)
        {
            var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), label);
            var pick = new Rect(rect.xMax - 20, rect.y, 20, rect.height);
            if (options.Count > 0) rect.width -= 22;
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUI.DelayedTextField(rect, value);
            if (EditorGUI.EndChangeCheck()) Change(action, m => set(m, typed.Trim()));
            if (options.Count == 0 || !EditorGUI.DropdownButton(pick, GUIContent.none, FocusType.Passive, EditorStyles.popup)) return;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("None"), string.IsNullOrEmpty(value), () => Change(action, m => set(m, string.Empty)));
            menu.AddSeparator(string.Empty);
            foreach (var option in options) menu.AddItem(new GUIContent(NoteSequenceGUI.MenuText(option)), option == value, () => Change(action, m => set(m, option)));
            menu.DropDown(pick);
        }

        private void ChannelRow(GUIContent label, string value, Action<CsoundUnityAdaptiveMusic, string> set)
        {
            var channels = _csound == null || _csound.channels == null ? new List<string>()
                : _csound.channels.Select(c => c.channel).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            PickRow(label, value, channels, "Choose Channel", set);
        }

        #endregion Rows
    }

    /// <summary>Inspector of an adaptive music asset.</summary>
    [CustomEditor(typeof(CsoundUnityAdaptiveMusic))]
    internal class CsoundUnityAdaptiveMusicEditor : Editor
    {
        private readonly AdaptiveMusicView _view = new AdaptiveMusicView();
        private readonly AdaptiveMusicPanel _panel = new AdaptiveMusicPanel();

        private void OnEnable() => NoteEdits.Changed += Repaint;
        private void OnDisable() => NoteEdits.Changed -= Repaint;

        /// <summary>Draws the music, and the buttons to try it when a player in the scene is playing it.</summary>
        public override void OnInspectorGUI()
        {
            var music = (CsoundUnityAdaptiveMusic)target;
            var player = AdaptiveMusicPanel.PlayerOf(music);
            if (player != null && Application.isPlaying) _panel.Draw(player);
            _view.Draw(music, player != null && player.csound != null ? player.csound : NoteSequenceGUI.OnlyCsoundInScene());
        }

        /// <summary>The panel follows the music.</summary>
        public override bool RequiresConstantRepaint() => Application.isPlaying;
    }
}

#endif
