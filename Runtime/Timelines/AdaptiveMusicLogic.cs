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
using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    /// <summary>
    /// Works out which section plays at any beat, when the next one comes in and which layers are open. It counts
    /// beats and reads the asset, so it runs with no Timeline and no Csound. Sections go by name, which keeps
    /// them right while the asset is edited.
    /// </summary>
    internal sealed class AdaptiveMusicLogic
    {
        internal struct Change
        {
            /// <summary>The section that went out, null at the start.</summary>
            public string From;
            /// <summary>The section that came in, null when the music ended.</summary>
            public string To;
            public double Beat;
            public AdaptiveRule Rule;
        }

        private const double Epsilon = 1e-6;

        public CsoundUnityAdaptiveMusic Music;

        /// <summary>The section that plays, null when none does.</summary>
        public string Active { get; private set; }

        /// <summary>The beat the active section came in on.</summary>
        public double EnteredAt { get; private set; }

        public bool HasNext { get; private set; }

        /// <summary>The section that comes in next, null for the end of the music.</summary>
        public string Next { get; private set; }
        public double NextBeat { get; private set; }
        public AdaptiveRule NextRule { get; private set; }

        /// <summary>Whether the next change was asked for, and asking for the active section would call it off.</summary>
        public bool WasAsked { get; private set; }

        /// <summary>Where the music is going, past the bridge when there is one.</summary>
        public string Destination => HasNext ? _nextLeadsTo ?? Next : _bridgeTo;

        /// <summary>The beat the sequences of the next section count from.</summary>
        public double NextOrigin => NextStartsOver ? NextBeat : Origin;

        /// <summary>The stinger of the next change. A change made through a bridge plays it on the way in.</summary>
        public string NextStinger => HasNext && NextRule != null && (_bridgeTo == null || NextRule != _enteredBy) ? NextRule.stinger : null;

        /// <summary>The beat the active section counts its bars from.</summary>
        public double Origin { get; private set; }

        private bool NextStartsOver => _nextLeadsTo != null || NextRule == null || NextRule.enterAt == NoteSwitchEntry.Start;

        private string _previous;
        private AdaptiveRule _enteredBy;

        // The section a bridge leads to, and the rule it does it by: of the change to come, and of the one playing.
        private string _nextLeadsTo, _bridgeTo;
        private AdaptiveRule _bridgeRule;

        // What was asked for when the notes of the next section were already on their way.
        private string _afterwards;

        // The value each parameter has for the layers: up to a bar, from that bar, and as the game set it last.
        private readonly Dictionary<string, float> _before = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _after = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _live = new Dictionary<string, float>();
        private double _decided;

        // The sections as they were called, in their order.
        private readonly List<string> _names = new List<string>();

        public void Start(string section, double beat)
        {
            KeepNames();
            Active = section;
            _previous = null;
            _enteredBy = null;
            EnteredAt = Origin = _decided = beat;
            _bridgeTo = _afterwards = null;
            Freeze(_before);
            Freeze(_after);
            PlanEnd();
        }

        /// <summary>Ends the music at once.</summary>
        public void Clear()
        {
            Active = _previous = _bridgeTo = _afterwards = null;
            Drop();
        }

        #region Sections

        /// <summary>
        /// Asks for a section. The last one asked for wins, and asking for the one that plays drops the change that
        /// was waiting.
        /// </summary>
        /// <param name="name">The section.</param>
        /// <param name="beat">Where the music is.</param>
        /// <param name="margin">How many beats of notes may already have been sent.</param>
        /// <returns>False when there is no such section, or nothing plays.</returns>
        public bool Request(string name, double beat, double margin)
        {
            if (Active == null || Music.Section(name) == null) return false;
            var earliest = beat + margin;
            // The end of the music has sent nothing yet, and can still be called off.
            if (HasNext && Next != null && NextBeat < earliest - Epsilon)
            {
                _afterwards = name == Destination ? null : name;
                return true;
            }
            _afterwards = null;

            if (_bridgeTo != null)
            {
                if (name == Active || name == _bridgeTo) return true;
                var way = Music.RuleFor(Active, name);
                _bridgeTo = name;
                _bridgeRule = way;
                Plan(name, way, way.exitAt == NoteSwitchTime.Immediate ? earliest : NextBeat);
                return true;
            }
            if (name == Active)
            {
                PlanEnd();
                return true;
            }

            var rule = Music.RuleFor(Active, name);
            var at = Boundary(rule.exitAt, earliest);
            var end = EndOfSection();
            GoTo(name, rule, end >= earliest - Epsilon ? Math.Min(at, end) : at);
            WasAsked = true;
            return true;
        }

        /// <summary>Asks for the end of the music.</summary>
        public void RequestEnd(NoteSwitchTime at, double beat, double margin)
        {
            if (Active == null) return;
            _afterwards = null;
            _bridgeTo = null;
            var earliest = beat + margin;
            Plan(null, null, HasNext && NextBeat < earliest - Epsilon ? earliest : Boundary(at, earliest));
            WasAsked = true;
        }

        /// <summary>Makes the change that is due, if any. To be called until it says there is none.</summary>
        public bool Advance(double beat, double margin, out Change change)
        {
            change = default;
            if (!HasNext || beat < NextBeat) return false;

            change = new Change { From = Active, To = Next, Beat = NextBeat, Rule = NextRule };
            if (NextStartsOver) Origin = NextBeat;
            _enteredBy = NextRule;
            _previous = Active;
            Active = Next;
            EnteredAt = NextBeat;
            _bridgeTo = _nextLeadsTo;
            _bridgeRule = NextRule;
            var asked = _afterwards;
            _afterwards = null;
            if (Active == null) Drop();
            else PlanEnd();
            if (asked != null) Request(asked, beat, margin);
            return true;
        }

        /// <summary>The section that is heard at a beat, null for none.</summary>
        public string SectionAt(double beat)
            => HasNext && beat >= NextBeat - Epsilon ? Next : beat >= EnteredAt - Epsilon ? Active : _previous;

        /// <summary>The next moment of a kind, from a beat on, counted from where the section started.</summary>
        public double Boundary(NoteSwitchTime time, double from)
        {
            switch (time)
            {
                case NoteSwitchTime.NextBeat: return Line(1, from);
                case NoteSwitchTime.NextBar: return Line(Music.BarBeats, from);
                case NoteSwitchTime.EndOfPhrase: return Line(Music.PhraseBeats(Music.Section(Active)), from);
                default: return from;
            }
        }

        private double Line(double unit, double from) => Origin + Math.Ceiling((from - Origin - Epsilon) / unit) * unit;

        /// <summary>Where the music is, as a bar and a beat of the section, both from 0.</summary>
        public (int bar, double beat) Position(double beat)
        {
            var from = Math.Max(0, beat - Origin);
            var bar = (int)(from / Music.BarBeats);
            return (bar, from - bar * Music.BarBeats);
        }

        /// <summary>Goes on in a section whose name has changed, by hand or by an undo.</summary>
        public void FollowNames()
        {
            for (var i = 0; i < _names.Count && _names.Count == Music.sections.Count; i++)
            {
                var (from, to) = (_names[i], Music.sections[i].name);
                if (from != to && !string.IsNullOrEmpty(from) && Music.Section(from) == null) Rename(from, to);
            }
            KeepNames();
        }

        private void KeepNames()
        {
            _names.Clear();
            foreach (var section in Music.sections) _names.Add(section.name);
        }

        private void Rename(string from, string to)
        {
            if (Active == from) Active = to;
            if (Next == from) Next = to;
            if (_previous == from) _previous = to;
            if (_nextLeadsTo == from) _nextLeadsTo = to;
            if (_bridgeTo == from) _bridgeTo = to;
            if (_afterwards == from) _afterwards = to;
        }

        private double EndOfSection()
        {
            var section = Music.Section(Active);
            if (section == null) return double.PositiveInfinity;
            if (section.playBars > 0) return EnteredAt + section.playBars * Music.BarBeats;
            return _bridgeTo != null ? EnteredAt + Music.PhraseBeats(section) : double.PositiveInfinity;
        }

        /// <summary>Plans what happens when the active section is left alone.</summary>
        private void PlanEnd()
        {
            Drop();
            var end = EndOfSection();
            if (double.IsInfinity(end)) return;
            if (_bridgeTo != null)
            {
                Plan(_bridgeTo, _bridgeRule, end);
                return;
            }
            var next = Music.Section(Active).next;
            if (Music.Section(next) == null || next == Active) Plan(next == Active ? next : null, next == Active ? Music.defaultRule : null, end);
            else GoTo(next, Music.RuleFor(Active, next), end);
        }

        private void GoTo(string name, AdaptiveRule rule, double beat)
        {
            var bridged = Music.Section(rule.bridge) != null && rule.bridge != name && rule.bridge != Active;
            Plan(bridged ? rule.bridge : name, rule, beat);
            if (bridged) _nextLeadsTo = name;
        }

        private void Plan(string name, AdaptiveRule rule, double beat)
        {
            (HasNext, Next, NextRule, NextBeat, _nextLeadsTo) = (true, name, rule, beat, null);
        }

        private void Drop()
        {
            (HasNext, Next, NextRule, NextBeat, _nextLeadsTo) = (false, null, null, 0, null);
            WasAsked = false;
        }

        #endregion Sections

        #region Layers

        public void SetParameter(string name, float value) => _live[name] = value;

        /// <summary>
        /// Decides the parameters of the bars whose notes are about to be sent. A bar that has been decided stays as
        /// it is, so no layer opens or closes halfway through it.
        /// </summary>
        public void DecideBars(double beat, double margin)
        {
            while (true)
            {
                var bar = Line(Music.BarBeats, _decided + 2 * Epsilon);
                if (HasNext && NextBeat > _decided + Epsilon) bar = Math.Min(bar, NextBeat);
                if (bar > beat + margin) return;
                foreach (var pair in _after) _before[pair.Key] = pair.Value;
                Freeze(_after);
                _decided = bar;
            }
        }

        private void Freeze(Dictionary<string, float> into)
        {
            foreach (var pair in _live) into[pair.Key] = pair.Value;
        }

        /// <summary>Whether a gate is open at a beat. One that follows a parameter nobody declared is.</summary>
        public bool IsOpen(AdaptiveGate gate, double beat)
        {
            if (gate == null || !gate.Follows) return true;
            var bar = Line(Music.BarBeats, _decided + 2 * Epsilon);
            var values = beat < _decided - Epsilon ? _before : beat < bar - Epsilon ? _after : _live;
            return !values.TryGetValue(gate.parameter, out var value) || gate.Holds(value);
        }

        /// <summary>Whether a part of a track is heard at a beat, in the section that plays then.</summary>
        public bool IsOpen(TrackAsset track, string part, double beat)
            => !Music.Holds(track) || IsOpen(Music.Section(SectionAt(beat))?.LayerOf(track), part, beat);

        public bool IsOpen(AdaptiveLayer layer, string part, double beat)
            => layer != null && IsOpen(layer, beat) && IsOpen(layer.PartOf(part), beat);

        #endregion Layers
    }
}

#endif
