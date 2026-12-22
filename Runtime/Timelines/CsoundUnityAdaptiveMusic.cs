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
using UnityEngine;
using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    /// <summary>How a layer with several sequences goes from one to the next.</summary>
    public enum AdaptiveVariants
    {
        /// <summary>In the order of the list, then from the first again.</summary>
        InOrder,
        /// <summary>Any of them, the one that has just played included.</summary>
        Random,
        /// <summary>Any of them, never the same one twice in a row.</summary>
        NoRepeat
    }

    /// <summary>When something is heard, following a parameter, and the channel that fades it.</summary>
    [Serializable]
    public class AdaptiveGate
    {
        /// <summary>The parameter to follow. Empty, it is always heard.</summary>
        [Tooltip("The parameter to follow. Empty, it is always heard.")]
        public string parameter;

        /// <summary>The lowest value of the parameter it is heard at.</summary>
        [Tooltip("The lowest value of the parameter it is heard at.")]
        public float min;

        /// <summary>The highest value of the parameter it is heard at.</summary>
        [Tooltip("The highest value of the parameter it is heard at.")]
        public float max = 1f;

        /// <summary>
        /// A Csound channel that goes from 0 to 1 as this comes in and back to 0 as it goes out. The csd has to
        /// multiply the sound by it. Empty, the notes stop and those already sounding end on their own.
        /// </summary>
        [Tooltip("A Csound channel that goes to 1 as this comes in and to 0 as it goes out, for the csd to multiply the sound by. " +
                 "Empty, the notes stop and those already sounding end on their own.")]
        public string gainChannel;

        internal bool Follows => !string.IsNullOrEmpty(parameter);

        internal bool Holds(float value) => value >= min && value <= max;
    }

    /// <summary>
    /// One part of a sequence, one sound of a drum kit or one lane of a Step or Pattern clip, that follows a parameter
    /// of its own.
    /// </summary>
    [Serializable]
    public class AdaptivePart : AdaptiveGate
    {
        /// <summary>The name of the part, sound or lane, or its instrument when it has no name.</summary>
        [Tooltip("The name of the part, sound or lane, or its instrument when it has no name.")]
        public string part;
    }

    /// <summary>What a track of the Timeline does in a section.</summary>
    [Serializable]
    public class AdaptiveLayer : AdaptiveGate
    {
        /// <summary>The Score track. A section holds one layer for each track.</summary>
        [Tooltip("The Score track of the Timeline.")]
        public TrackAsset track;

        /// <summary>
        /// What a track in Notes mode plays in this section: one sequence, or several that take turns.
        /// Empty, the track plays its own clips.
        /// </summary>
        [Tooltip("What a track in Notes mode plays in this section: one sequence, or several that take turns. " +
                 "Empty, the track plays its own clips.")]
        public List<CsoundUnityNoteSequence> sequences = new List<CsoundUnityNoteSequence>();

        /// <summary>How the sequences take turns.</summary>
        [Tooltip("How the sequences take turns.")]
        public AdaptiveVariants variants;

        /// <summary>The parts that follow a parameter of their own. The others are heard with the layer.</summary>
        [Tooltip("The parts or lanes that follow a parameter of their own. The others are heard with the layer.")]
        public List<AdaptivePart> parts = new List<AdaptivePart>();

        internal bool HasSequences => sequences != null && sequences.Exists(s => s != null);

        internal AdaptivePart PartOf(string name) => parts?.Find(p => p != null && p.part == name);
    }

    /// <summary>A state of the music: what plays while the game is in it.</summary>
    [Serializable]
    public class AdaptiveSection
    {
        /// <summary>The name the game asks for.</summary>
        [Tooltip("The name the game asks for.")]
        public string name;

        /// <summary>
        /// How many bars its phrase lasts, for the changes that wait for the end of it. 0 takes the longest
        /// sequence of the section.
        /// </summary>
        [Tooltip("How many bars its phrase lasts, for the changes that wait for the end of it. 0 takes the longest sequence of the section.")]
        [Min(0)] public int phraseBars;

        /// <summary>After how many bars it ends on its own. 0 plays it until another one is asked for.</summary>
        [Tooltip("After how many bars it ends on its own. 0 plays it until another one is asked for.")]
        [Min(0)] public int playBars;

        /// <summary>The section that follows when it ends on its own. Empty, the music stops there.</summary>
        [Tooltip("The section that follows when it ends on its own. Empty, the music stops there.")]
        public string next;

        /// <summary>Channel values to set as the section comes in, on the instances that run the csd of the preset.</summary>
        [Tooltip("Channel values to set as the section comes in, on the instances that run the csd of the preset.")]
        public CsoundUnityPreset preset;

        /// <summary>How many seconds the channels take to reach the preset. 0 sets them at once.</summary>
        [Tooltip("How many seconds the channels take to reach the preset. 0 sets them at once.")]
        [Min(0)] public float presetSeconds;

        /// <summary>The tracks that are heard. A track that is in no section at all is always heard.</summary>
        [Tooltip("The tracks that are heard. A track that is in no section at all is always heard.")]
        public List<AdaptiveLayer> layers = new List<AdaptiveLayer>();

        internal AdaptiveLayer LayerOf(TrackAsset track) => layers?.Find(l => l != null && l.track == track);
    }

    /// <summary>How the music goes from one section to another.</summary>
    [Serializable]
    public class AdaptiveRule
    {
        /// <summary>The section that goes out. Empty stands for any.</summary>
        [Tooltip("The section that goes out. Empty stands for any.")]
        public string from;

        /// <summary>The section that comes in. Empty stands for any.</summary>
        [Tooltip("The section that comes in. Empty stands for any.")]
        public string to;

        /// <summary>The moment of the change.</summary>
        [Tooltip("The moment of the change.")]
        public NoteSwitchTime exitAt = NoteSwitchTime.NextBar;

        /// <summary>Where the sequences of the new section start from.</summary>
        [Tooltip("Where the sequences of the new section start from.")]
        public NoteSwitchEntry enterAt = NoteSwitchEntry.Start;

        /// <summary>A section played once in between, such as a fill. It lasts as many bars as it plays for.</summary>
        [Tooltip("A section played once in between, such as a fill. It lasts its own Play Bars, or its phrase when that is 0.")]
        public string bridge;

        /// <summary>Seconds the layers that go out take to fade, from the moment of the change. Only those with a gain channel.</summary>
        [Tooltip("Seconds the layers that go out take to fade, from the moment of the change. Only those with a gain channel.")]
        [Min(0)] public float fadeOut;

        /// <summary>Seconds the layers that come in take to rise, from the moment of the change. Only those with a gain channel.</summary>
        [Tooltip("Seconds the layers that come in take to rise, from the moment of the change. Only those with a gain channel.")]
        [Min(0)] public float fadeIn;

        /// <summary>A stinger that plays on the change.</summary>
        [Tooltip("A stinger that plays on the change.")]
        public string stinger;
    }

    /// <summary>A value of the game that the music follows, such as an intensity.</summary>
    [Serializable]
    public class AdaptiveParameter
    {
        /// <summary>The name the game sets it by.</summary>
        [Tooltip("The name the game sets it by.")]
        public string name;

        /// <summary>A Csound channel that receives it. Empty, it only drives the layers.</summary>
        [Tooltip("A Csound channel that receives it. Empty, it only drives the layers.")]
        public string channel;

        /// <summary>The lowest value it takes.</summary>
        [Tooltip("The lowest value it takes.")]
        public float min;

        /// <summary>The highest value it takes.</summary>
        [Tooltip("The highest value it takes.")]
        public float max = 1f;

        /// <summary>The value it has until the game sets it.</summary>
        [Tooltip("The value it has until the game sets it.")]
        public float defaultValue;

        /// <summary>Seconds the channel takes to follow a change. The layers look at the new value at once, on the bar.</summary>
        [Tooltip("Seconds the channel takes to follow a change. The layers look at the new value at once, on the bar.")]
        [Min(0)] public float smoothing = 0.1f;

        internal float Clamp(float value) => Mathf.Clamp(value, Mathf.Min(min, max), Mathf.Max(min, max));
    }

    /// <summary>A short piece of music played once over the rest, on the beat.</summary>
    [Serializable]
    public class AdaptiveStinger
    {
        /// <summary>The name the game plays it by.</summary>
        [Tooltip("The name the game plays it by.")]
        public string name;

        /// <summary>What it plays. Its control curves are not sent.</summary>
        [Tooltip("What it plays. Its control curves are not sent.")]
        public CsoundUnityNoteSequence sequence;

        /// <summary>With no sequence, the instrument of the single note it plays.</summary>
        [Tooltip("With no sequence, the instrument of the single note it plays.")]
        public string instrument;

        /// <summary>With no sequence, how many seconds the note lasts.</summary>
        [Tooltip("With no sequence, how many seconds the note lasts.")]
        [Min(0.001f)] public float duration = 1f;

        /// <summary>With no sequence, what the note is given from p4 on, separated by spaces.</summary>
        [Tooltip("With no sequence, what the note is given from p4 on, separated by spaces.")]
        public string pFields;

        /// <summary>When it plays.</summary>
        [Tooltip("When it plays.")]
        public NoteSwitchTime playAt = NoteSwitchTime.NextBeat;

        /// <summary>Seconds before it can play again.</summary>
        [Tooltip("Seconds before it can play again.")]
        [Min(0)] public float cooldown;
    }

    /// <summary>
    /// Music that follows the game: sections, what plays in each, how one goes into another, and the values that
    /// move it. A <see cref="CsoundUnityAdaptiveMusicPlayer"/> plays it over a Timeline.
    /// </summary>
    [CreateAssetMenu(fileName = "NewAdaptiveMusic", menuName = "CsoundUnity/Adaptive Music")]
    public class CsoundUnityAdaptiveMusic : ScriptableObject
    {
        /// <summary>The version <see cref="schemaVersion"/> holds in an asset saved now.</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>The version of the format this asset was saved with.</summary>
        [HideInInspector] public int schemaVersion = CurrentSchemaVersion;

        /// <summary>The Timeline whose tracks the layers are.</summary>
        [Tooltip("The Timeline whose tracks the layers are.")]
        public TimelineAsset timeline;

        /// <summary>The length of a bar in quarter notes: 4 in 4/4, 3 in 3/4 and 6/8, 3.5 in 7/8.</summary>
        [Tooltip("In quarter notes: 4 in 4/4, 3 in 3/4 and 6/8, 3.5 in 7/8.")]
        public double beatsPerBar = 4;

        /// <summary>The section the music starts with. Empty takes the first one.</summary>
        [Tooltip("The section the music starts with. Empty takes the first one.")]
        public string initialSection;

        /// <summary>The states of the music.</summary>
        public List<AdaptiveSection> sections = new List<AdaptiveSection>();

        /// <summary>
        /// The changes that have a rule of their own. The one for the exact pair comes first, then the one towards
        /// a section from any, then the one from a section towards any.
        /// </summary>
        public List<AdaptiveRule> rules = new List<AdaptiveRule>();

        /// <summary>How every other change is made.</summary>
        public AdaptiveRule defaultRule = new AdaptiveRule();

        /// <summary>The values the game sets.</summary>
        public List<AdaptiveParameter> parameters = new List<AdaptiveParameter>();

        /// <summary>Seconds a layer or a part with a gain channel takes to come in and go out when a parameter moves it.</summary>
        [Tooltip("Seconds a layer or a part with a gain channel takes to come in and go out when a parameter moves it.")]
        [Min(0)] public float layerFade = 0.5f;

        /// <summary>What can be played over the music.</summary>
        public List<AdaptiveStinger> stingers = new List<AdaptiveStinger>();

        /// <summary>A Csound channel that receives the position in the list of the section that plays, from 0. Empty for none.</summary>
        [Tooltip("A Csound channel that receives the position in the list of the section that plays, from 0. Empty for none.")]
        public string sectionChannel;

        /// <summary>The version being edited during Play, which the player follows. The asset keeps its own.</summary>
        [NonSerialized] internal CsoundUnityAdaptiveMusic draft;

        /// <summary>The music as it is being edited: the draft when there is one, the asset otherwise.</summary>
        internal CsoundUnityAdaptiveMusic Current => draft != null ? draft : this;

        internal double BarBeats => beatsPerBar > 0 ? beatsPerBar : 4;

        internal AdaptiveSection Section(string name)
            => string.IsNullOrEmpty(name) ? null : sections.Find(s => s.name == name);

        internal AdaptiveSection FirstSection => Section(initialSection) ?? (sections.Count > 0 ? sections[0] : null);

        internal AdaptiveParameter Parameter(string name)
            => string.IsNullOrEmpty(name) ? null : parameters.Find(p => p.name == name);

        internal AdaptiveStinger Stinger(string name)
            => string.IsNullOrEmpty(name) ? null : stingers.Find(s => s.name == name);

        /// <summary>Whether a track is in some section, which leaves it silent in the others.</summary>
        internal bool Holds(TrackAsset track)
        {
            if (track == null) return false;
            foreach (var section in sections)
            {
                if (section.LayerOf(track) != null) return true;
            }
            return false;
        }

        /// <summary>Whether some section chooses the sequences of a track.</summary>
        internal bool Guides(TrackAsset track)
        {
            if (track == null) return false;
            foreach (var section in sections)
            {
                var layer = section.LayerOf(track);
                if (layer != null && layer.HasSequences) return true;
            }
            return false;
        }

        internal AdaptiveRule RuleFor(string from, string to)
        {
            AdaptiveRule towards = null, away = null;
            foreach (var rule in rules)
            {
                var any = (from: string.IsNullOrEmpty(rule.from), to: string.IsNullOrEmpty(rule.to));
                if (!any.from && !any.to && rule.from == from && rule.to == to) return rule;
                if (any.from && !any.to && rule.to == to) towards = towards ?? rule;
                else if (any.to && !any.from && rule.from == from) away = away ?? rule;
            }
            return towards ?? away ?? defaultRule;
        }

        /// <summary>The length of the phrase of a section, in beats.</summary>
        internal double PhraseBeats(AdaptiveSection section)
        {
            if (section == null) return BarBeats;
            if (section.phraseBars > 0) return section.phraseBars * BarBeats;
            var longest = 0.0;
            foreach (var layer in section.layers)
            {
                foreach (var sequence in layer.sequences)
                {
                    if (sequence != null) longest = Math.Max(longest, sequence.Current.lengthBeats);
                }
            }
            return longest > 0 ? longest : 4 * BarBeats;
        }
    }
}

#endif
