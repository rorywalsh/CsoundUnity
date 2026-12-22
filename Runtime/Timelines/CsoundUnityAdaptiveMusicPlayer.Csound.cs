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
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    // What reaches Csound besides the notes of the tracks: parameters, gains, presets and stingers.
    public partial class CsoundUnityAdaptiveMusicPlayer
    {
        #region Parameters

        private sealed class ParameterState
        {
            public float Wanted, Value;
            public bool Written;
        }

        private readonly Dictionary<string, ParameterState> _parameters = new Dictionary<string, ParameterState>();
        private readonly HashSet<string> _warned = new HashSet<string>();

        /// <summary>Sets a value the music follows. It can be called on every frame, before the music starts too.</summary>
        /// <param name="parameter">The name of the parameter.</param>
        /// <param name="value">The value, brought inside the range of the parameter.</param>
        /// <returns>False when the music has no such parameter.</returns>
        public bool SetParameter(string parameter, float value)
        {
            var declared = Music != null ? Music.Parameter(parameter) : null;
            if (declared == null)
            {
                if (_warned.Add(parameter ?? string.Empty))
                {
                    Debug.LogWarning($"[CsoundUnity][Adaptive Music] There is no parameter called \"{parameter}\".", this);
                }
                return false;
            }
            if (float.IsNaN(value)) return false;
            StateOf(declared).Wanted = declared.Clamp(value);
            _logic.SetParameter(parameter, declared.Clamp(value));
            return true;
        }

        /// <summary>The value a parameter was last set to.</summary>
        /// <param name="parameter">The name of the parameter.</param>
        /// <returns>The value, or 0 when the music has no such parameter.</returns>
        public float GetParameter(string parameter)
        {
            var declared = Music != null ? Music.Parameter(parameter) : null;
            return declared == null ? 0 : StateOf(declared).Wanted;
        }

        private ParameterState StateOf(AdaptiveParameter parameter)
        {
            var name = parameter.name ?? string.Empty;
            if (!_parameters.TryGetValue(name, out var state))
            {
                var value = parameter.Clamp(parameter.defaultValue);
                _parameters[name] = state = new ParameterState { Wanted = value, Value = value };
            }
            return state;
        }

        private void MoveParameters(float delta)
        {
            if (Music == null || _logic.Active == null) return;
            foreach (var parameter in Music.parameters)
            {
                var state = StateOf(parameter);
                if (state.Written && state.Value == state.Wanted) continue;
                // Close to its goal within the given time, however often the goal moves meanwhile.
                state.Value += (state.Wanted - state.Value) * (parameter.smoothing > 0 ? 1 - Mathf.Exp(-4 * delta / parameter.smoothing) : 1);
                if (Mathf.Abs(state.Wanted - state.Value) <= 0.001f * Mathf.Abs(parameter.max - parameter.min)) state.Value = state.Wanted;
                WriteParameter(parameter, state);
            }
        }

        private void WriteParameter(AdaptiveParameter parameter, ParameterState state)
        {
            state.Written = true;
            WriteToAll(parameter.channel, state.Value);
        }

        private void WriteToAll(string channel, float value)
        {
            if (string.IsNullOrEmpty(channel)) return;
            foreach (var instance in _instances)
            {
                if (instance != null) instance.SetChannel(channel, value);
            }
        }

        #endregion Parameters

        #region Channels of a section

        /// <summary>A channel that fades layers or parts. Those that share it keep it up as long as one of them is heard.</summary>
        private sealed class Gain
        {
            public CsoundUnity Csound;
            public string Channel;
            public float Value, Speed;
            public bool Open, WasOpen;
        }

        private readonly List<Gain> _gains = new List<Gain>();
        private float _fadeIn, _fadeOut;
        private bool _changing;

        // What presets were cut down to, by csd. An instance can still be on its way to the last one of its csd, and keeps
        // it as its current preset, so that one is left alone.
        private readonly Dictionary<string, CsoundUnityPreset> _presetCopies = new Dictionary<string, CsoundUnityPreset>();

        private Gain GainOf(TrackAsset track, string channel)
        {
            var instance = InstanceOf(track);
            foreach (var known in _gains)
            {
                if (known.Channel == channel && known.Csound == instance) return known;
            }
            var gain = new Gain { Csound = instance, Channel = channel };
            _gains.Add(gain);
            return gain;
        }

        /// <summary>Puts every channel where the first section wants it, with no fade.</summary>
        private void StartChannels()
        {
            _gains.Clear();
            foreach (var section in Music.sections)
            {
                foreach (var layer in section.layers)
                {
                    if (!string.IsNullOrEmpty(layer.gainChannel)) GainOf(layer.track, layer.gainChannel);
                    foreach (var part in layer.parts)
                    {
                        if (!string.IsNullOrEmpty(part.gainChannel)) GainOf(layer.track, part.gainChannel);
                    }
                }
            }
            ApplySection(Music.Section(_logic.Active), 0);
            foreach (var parameter in Music.parameters)
            {
                var state = StateOf(parameter);
                state.Value = state.Wanted;
                WriteParameter(parameter, state);
            }
            (_changing, _fadeIn, _fadeOut) = (true, 0, 0);
            MoveGains(_beat);
            foreach (var gain in _gains) Write(gain, gain.Open ? 1 : 0);
        }

        /// <summary>Sets the channels of the section that is about to come in.</summary>
        private void EnterNext()
        {
            _entered = _logic.NextBeat;
            var rule = _logic.NextRule;
            var next = Music.Section(_logic.Next);
            (_changing, _fadeIn, _fadeOut) = (true, rule?.fadeIn ?? 0, next == null ? _endFade : rule?.fadeOut ?? 0);
            if (next != null) ApplySection(next, next.presetSeconds);
        }

        private void ApplySection(AdaptiveSection section, float seconds)
        {
            WriteToAll(Music.sectionChannel, Music.sections.IndexOf(section));
            if (section.preset == null || section.preset.channels == null) return;

            var preset = WithoutOwnChannels(section);
            var found = false;
            foreach (var instance in _instances)
            {
                if (instance == null || instance.csoundFileName != preset.csoundFileName) continue;
                found = true;
                instance.StopMorph();
                instance.MorphToPreset(preset, seconds);
            }
            if (!found && _warned.Add("preset " + section.preset.name))
            {
                Debug.LogWarning($"[CsoundUnity][Adaptive Music] The preset \"{section.preset.name}\" of section \"{section.name}\" was saved " +
                                 $"with {section.preset.csoundFileName}, which no instance of this music runs.", this);
            }
        }

        /// <summary>
        /// The preset without what the music moves by itself: the parameters, the gains, the channel of the section and
        /// the control curves of the sequences that come in with it.
        /// </summary>
        private CsoundUnityPreset WithoutOwnChannels(AdaptiveSection section)
        {
            var own = OwnChannels(Music, section);
            var channels = section.preset.channels.FindAll(c => c != null && !IsOwn(own, c));
            if (channels.Count == section.preset.channels.Count) return section.preset;
            var csd = section.preset.csoundFileName ?? string.Empty;
            if (_presetCopies.TryGetValue(csd, out var last)) Destroy(last);
            return _presetCopies[csd] = CsoundUnity.CreatePreset(section.preset.presetName, section.preset.csoundFileName, channels);
        }

        private static bool IsOwn(HashSet<string> own, CsoundChannelController channel)
            => own.Contains(channel.channel ?? string.Empty) || channel.HasSecondValue && own.Contains(channel.channelY ?? string.Empty);

        /// <summary>The channels the preset of a section leaves alone, because the music moves them by itself.</summary>
        internal static List<string> LeftOut(CsoundUnityAdaptiveMusic music, AdaptiveSection section)
        {
            var names = new List<string>();
            if (section.preset == null || section.preset.channels == null) return names;
            var own = OwnChannels(music, section);
            foreach (var channel in section.preset.channels)
            {
                if (channel == null || !IsOwn(own, channel)) continue;
                names.Add(channel.channel);
                if (channel.HasSecondValue) names.Add(channel.channelY);
            }
            return names;
        }

        private static HashSet<string> OwnChannels(CsoundUnityAdaptiveMusic music, AdaptiveSection section)
        {
            var own = new HashSet<string>();
            void Add(string channel)
            {
                if (!string.IsNullOrEmpty(channel)) own.Add(channel);
            }
            Add(music.sectionChannel);
            foreach (var parameter in music.parameters) Add(parameter.channel);
            foreach (var each in music.sections)
            {
                foreach (var layer in each.layers)
                {
                    Add(layer.gainChannel);
                    foreach (var part in layer.parts) Add(part.gainChannel);
                    if (each != section) continue;
                    foreach (var sequence in layer.sequences)
                    {
                        if (sequence == null) continue;
                        foreach (var part in sequence.Current.parts)
                        {
                            foreach (var lane in part.controls) Add(lane.channel);
                        }
                    }
                }
            }
            return own;
        }

        /// <summary>Finds which gains are to be up at a beat, and starts the fade of those that change.</summary>
        private void MoveGains(double beat)
        {
            foreach (var gain in _gains) (gain.WasOpen, gain.Open) = (gain.Open, false);
            var section = Music.Section(_logic.SectionAt(beat));
            if (section != null)
            {
                foreach (var layer in section.layers)
                {
                    var heard = _logic.IsOpen(layer, beat);
                    if (!string.IsNullOrEmpty(layer.gainChannel)) GainOf(layer.track, layer.gainChannel).Open |= heard;
                    foreach (var part in layer.parts)
                    {
                        if (string.IsNullOrEmpty(part.gainChannel)) continue;
                        GainOf(layer.track, part.gainChannel).Open |= heard && _logic.IsOpen(part, beat);
                    }
                }
            }
            foreach (var gain in _gains)
            {
                if (gain.Open == gain.WasOpen) continue;
                var seconds = !_changing ? Music.layerFade : gain.Open ? _fadeIn : _fadeOut;
                gain.Speed = seconds > 0 ? 1 / seconds : float.PositiveInfinity;
                if (seconds <= 0) Write(gain, gain.Open ? 1 : 0);
            }
            _changing = false;
        }

        private void RampGains(float delta)
        {
            foreach (var gain in _gains)
            {
                var goal = gain.Open ? 1 : 0;
                if (gain.Value != goal) Write(gain, Mathf.MoveTowards(gain.Value, goal, gain.Speed * delta));
            }
        }

        private void CloseGains()
        {
            foreach (var gain in _gains)
            {
                gain.Open = false;
                if (gain.Value != 0) Write(gain, 0);
            }
        }

        private static void Write(Gain gain, float value)
        {
            gain.Value = value;
            if (gain.Csound != null) gain.Csound.SetChannel(gain.Channel, value);
        }

        #endregion Channels of a section

        #region Stingers

        private sealed class PendingStinger
        {
            public AdaptiveStinger Stinger;
            public double Beat;
            public NotePhraseCursor Cursor;
            public bool Sent, Heard;
        }

        private readonly List<PendingStinger> _pendingStingers = new List<PendingStinger>();
        private readonly Dictionary<string, float> _lastStinger = new Dictionary<string, float>();
        private readonly List<NotePhraseCursor.Due> _stingerNotes = new List<NotePhraseCursor.Due>();
        private readonly StringBuilder _stingerLines = new StringBuilder();

        /// <summary>Plays a stinger over the music, at the moment the asset gives it.</summary>
        /// <param name="stinger">The name of the stinger.</param>
        /// <returns>
        /// False when there is no such stinger, the music is not playing, the stinger is already waiting for its moment
        /// or it has played too recently.
        /// </returns>
        public bool PlayStinger(string stinger)
        {
            var declared = Music != null ? Music.Stinger(stinger) : null;
            if (declared == null)
            {
                Debug.LogWarning($"[CsoundUnity][Adaptive Music] There is no stinger called \"{stinger}\".", this);
                return false;
            }
            return _logic.Active != null && TryQueueStinger(declared, _logic.Boundary(declared.playAt, _beat + _margin));
        }

        private bool TryQueueStinger(AdaptiveStinger stinger, double beat)
        {
            if (_pendingStingers.Exists(p => p.Stinger.name == stinger.name && !p.Heard)) return false;
            if (_lastStinger.TryGetValue(stinger.name, out var last) && Time.unscaledTime - last < stinger.cooldown) return false;

            var pending = new PendingStinger { Stinger = stinger, Beat = beat };
            if (stinger.sequence != null)
            {
                pending.Cursor = new NotePhraseCursor { PlayOnce = true };
                pending.Cursor.Start(stinger.sequence.CopyToPlay(), beat, beat);
            }
            _pendingStingers.Add(pending);
            return true;
        }

        private void SendStingers()
        {
            for (var i = _pendingStingers.Count - 1; i >= 0; i--)
            {
                var pending = _pendingStingers[i];
                if (pending.Cursor != null) SendPhrase(pending.Cursor);
                if (pending.Beat > _beat + _margin) continue;
                if (pending.Cursor == null && !pending.Sent) SendNote(pending);
                if (pending.Beat > _beat) continue;
                if (!pending.Heard)
                {
                    pending.Heard = true;
                    _lastStinger[pending.Stinger.name] = Time.unscaledTime;
                    _events.Enqueue((OnStinger, pending.Stinger.name));
                }
                if (pending.Cursor == null || !pending.Cursor.TryPosition(_beat, out _)) _pendingStingers.RemoveAt(i);
            }
        }

        private void SendPhrase(NotePhraseCursor cursor)
        {
            cursor.Take(_beat, _bpm, _lookahead, double.PositiveInfinity, _stingerNotes);
            if (_stingerNotes.Count == 0 || csound == null) return;
            _stingerLines.Clear();
            foreach (var due in _stingerNotes)
            {
                if (string.IsNullOrWhiteSpace(due.Part.InstrumentOf(due.Note.midi))) continue;
                if (_stingerLines.Length > 0) _stingerLines.Append('\n');
                due.Part.AppendScoreLine(_stingerLines, due.Note, due.Delay, due.Seconds);
            }
            if (_stingerLines.Length > 0) csound.SendScoreEvent(_stingerLines.ToString());
        }

        private void SendNote(PendingStinger pending)
        {
            pending.Sent = true;
            var stinger = pending.Stinger;
            if (csound == null || string.IsNullOrWhiteSpace(stinger.instrument)) return;
            var delay = Math.Max(0, (pending.Beat - _beat) * 60 / _bpm);
            csound.SendScoreEvent(string.Format(CultureInfo.InvariantCulture, "i{0} {1:F4} {2:F4} {3}",
                NotePart.InstrumentField(stinger.instrument), delay, Math.Max(0.001f, stinger.duration), stinger.pFields));
        }

        #endregion Stingers
    }
}

#endif
