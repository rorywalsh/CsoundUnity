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
using System.Text;

namespace Csound.Unity.Timelines
{
    /// <summary>Turns a Standard MIDI File into a <see cref="NotePhrase"/>.</summary>
    internal sealed class MidiFileReader
    {
        private readonly byte[] _bytes;
        private int _at;
        private double _ticksPerBeat;

        private double _bpm, _beatsPerBar;
        private int _tempoChanges, _meterChanges;
        private const int DrumChannel = 9;
        private static readonly string[] DrumWords = { "drum", "percuss", "batteria", "beat" };

        private bool _pitchBend;
        private readonly List<int> _channels = new List<int>();

        private MidiFileReader(byte[] bytes) => _bytes = bytes;

        public static NotePhrase Read(byte[] bytes, List<string> warnings)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            return new MidiFileReader(bytes).Read(warnings);
        }

        private NotePhrase Read(List<string> warnings)
        {
            if (_bytes.Length < 14 || ReadTag() != "MThd") throw new FormatException("Not a Standard MIDI File.");
            var headerLength = ReadUInt(4);
            if (headerLength < 6 || headerLength > _bytes.Length - _at) throw new FormatException("The MIDI header has a wrong length.");
            var bodyStart = _at + (int)headerLength;
            var format = (int)ReadUInt(2);
            ReadUInt(2);
            var division = (int)ReadUInt(2);
            // An SMPTE division counts ticks per second; at 120 BPM a beat is half of that.
            _ticksPerBeat = (division & 0x8000) == 0 ? division : -(sbyte)(division >> 8) * (division & 0xFF) * 0.5;
            if (_ticksPerBeat <= 0) throw new FormatException("The MIDI header holds no time division.");
            if (format == 2) warnings?.Add("The file holds independent sequences. They are imported as if they played together.");

            _at = bodyStart;
            var parts = new List<NotePart>();
            for (var track = 1; _at + 8 <= _bytes.Length;)
            {
                var tag = ReadTag();
                var length = ReadUInt(4);
                var end = (int)Math.Min(_bytes.Length, _at + length);
                if (tag == "MTrk")
                {
                    if (_at + length > _bytes.Length) warnings?.Add($"Track {track} is cut short.");
                    ReadTrack(end, track++, parts);
                }
                _at = end;
            }

            if (_tempoChanges > 0)
            {
                warnings?.Add($"The file changes tempo ({_tempoChanges}x). The notes keep their beats and follow the clip's tempo.");
            }
            if (_meterChanges > 0)
            {
                warnings?.Add($"The file changes time signature ({_meterChanges}x). The first one is used.");
            }
            if (_pitchBend) warnings?.Add("Pitch bend and aftertouch are left out.");

            var phrase = new NotePhrase
            {
                parts = parts, beatsPerBar = _beatsPerBar > 0 ? _beatsPerBar : 4,
                sourceBpm = _bpm > 0 ? (float)Math.Round(_bpm, 3) : 120f
            };
            phrase.Sort();
            JoinRegions(parts);
            NameAndNumber(parts);
            phrase.FitLength();
            var sustained = parts.Sum(p => p.ApplySustain(phrase.lengthBeats));
            if (sustained > 0) warnings?.Add($"The sustain pedal (CC64) lengthened {sustained} notes.");
            return phrase;
        }

        private void ReadTrack(int end, int number, List<NotePart> parts)
        {
            var channels = new SortedDictionary<int, NotePart>();
            var open = new Dictionary<int, Queue<(double start, float velocity)>>();
            var name = string.Empty;
            // Ticks are whole numbers, so a bar line stays exactly on its beat however long the file is.
            long tick = 0;
            double beat = 0;
            // The last channel message's status, which the following ones may leave out.
            var running = 0;

            NotePart Part(int channel)
            {
                if (!channels.TryGetValue(channel, out var part)) channels[channel] = part = new NotePart();
                return part;
            }

            void Close(int channel, int key, double at)
            {
                if (!open.TryGetValue(channel << 8 | key, out var started) || started.Count == 0) return;
                var (start, velocity) = started.Dequeue();
                Part(channel).notes.Add(new PhraseNote(start, Math.Max(1 / _ticksPerBeat, at - start), key, velocity));
            }

            while (_at < end)
            {
                tick += ReadVariable(end);
                beat = tick / _ticksPerBeat;
                if (_at >= end) break;
                var status = _bytes[_at] >= 0x80 ? _bytes[_at++] : running;

                if (status == 0xFF)
                {
                    if (_at >= end) break;
                    var type = _bytes[_at++];
                    var declared = ReadVariable(end);
                    var length = (int)Math.Min(declared, end - _at);
                    if (type == 0x2F) break;
                    ReadMeta(type, length, ref name);
                    _at += length;
                }
                else if (status == 0xF0 || status == 0xF7)
                {
                    var length = ReadVariable(end);
                    _at = (int)Math.Min(end, _at + length);
                }
                else if (status >= 0x80 && status < 0xF0)
                {
                    running = status;
                    var kind = status & 0xF0;
                    var channel = status & 0x0F;
                    var size = kind == 0xC0 || kind == 0xD0 ? 1 : 2;
                    if (_at + size > end) break;
                    var first = _bytes[_at] & 0x7F;
                    var second = size == 2 ? _bytes[_at + 1] & 0x7F : 0;
                    _at += size;

                    if (kind == 0x90 && second > 0)
                    {
                        var key = channel << 8 | first;
                        if (!open.TryGetValue(key, out var started)) open[key] = started = new Queue<(double, float)>();
                        started.Enqueue((beat, second / 127f));
                    }
                    else if (kind == 0x80 || kind == 0x90) Close(channel, first, beat);
                    else if (kind == 0xB0 && first < 120)
                    {
                        var part = Part(channel);
                        var lane = part.controls.Find(c => c.controller == first);
                        if (lane == null) part.controls.Add(lane = new ControlLane { controller = first, channel = string.Empty });
                        lane.points.Add(new ControlPoint { beat = beat, value = second / 127f });
                    }
                    else if (kind == 0xA0 || kind == 0xD0 || kind == 0xE0) _pitchBend = true;
                }
                else throw new FormatException($"Track {number} holds a byte that is not a MIDI event.");
            }

            foreach (var held in open)
            {
                while (held.Value.Count > 0) Close(held.Key >> 8, held.Key & 0xFF, beat);
            }

            var playing = channels.Where(c => c.Value.notes.Count > 0 || c.Value.controls.Count > 0).ToList();
            // A track whose notes are all on one channel may send their controllers on another, as MPE does.
            var sounding = playing.Where(c => c.Value.notes.Count > 0).ToList();
            if (sounding.Count == 1)
            {
                var controls = sounding[0].Value.controls;
                foreach (var lane in playing.Where(c => c.Key != sounding[0].Key).SelectMany(c => c.Value.controls))
                {
                    if (controls.All(c => c.controller != lane.controller)) controls.Add(lane);
                }
                playing = sounding;
            }
            foreach (var entry in playing)
            {
                var part = entry.Value;
                part.name = string.IsNullOrEmpty(name)
                    ? $"Channel {entry.Key + 1}"
                    : playing.Count > 1 ? $"{name} ch {entry.Key + 1}" : name;
                if (entry.Key == DrumChannel || DrumWords.Any(w => part.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    part.MakeDrums();
                }
                parts.Add(part);
                _channels.Add(entry.Key);
            }
        }

        /// <summary>
        /// A sequencer may write each region of a track as a track of its own, with the same name. Regions that
        /// follow one another are joined; one that plays over another stays a part of its own.
        /// </summary>
        private void JoinRegions(List<NotePart> parts)
        {
            for (var i = 0; i < parts.Count; i++)
            {
                for (var j = i + 1; j < parts.Count; j++)
                {
                    if (parts[j].name != parts[i].name || _channels[j] != _channels[i] || Overlap(parts[i], parts[j])) continue;
                    parts[i].notes.AddRange(parts[j].notes);
                    foreach (var lane in parts[j].controls)
                    {
                        var mine = parts[i].controls.Find(c => c.controller == lane.controller);
                        if (mine == null) parts[i].controls.Add(lane);
                        else mine.points.AddRange(lane.points);
                    }
                    parts[i].Sort();
                    // A region with no notes has no sounds yet, even on the channel of the drums.
                    if (parts[i].IsDrums || parts[j].IsDrums) parts[i].MakeDrums();
                    parts.RemoveAt(j);
                    _channels.RemoveAt(j--);
                }
            }
        }

        private static bool Overlap(NotePart a, NotePart b)
        {
            if (a.notes.Count == 0 || b.notes.Count == 0) return false;
            double Start(NotePart part) => part.notes[0].start;
            double End(NotePart part) => part.notes.Max(n => n.start + n.length) - NotePhrase.BarTolerance;
            return Start(a) < End(b) && Start(b) < End(a);
        }

        private static void NameAndNumber(List<NotePart> parts)
        {
            var seen = new Dictionary<string, int>();
            for (var i = 0; i < parts.Count; i++)
            {
                parts[i].instrument = (i + 1).ToString();
                var name = parts[i].name;
                seen[name] = seen.TryGetValue(name, out var times) ? times + 1 : 1;
                if (seen[name] > 1) parts[i].name = $"{name} ({seen[name]})";
            }
        }

        private void ReadMeta(int type, int length, ref string name)
        {
            switch (type)
            {
                case 0x03:
                    if (string.IsNullOrEmpty(name)) name = ReadText(length);
                    break;
                case 0x51 when length >= 3:
                    var micros = _bytes[_at] << 16 | _bytes[_at + 1] << 8 | _bytes[_at + 2];
                    if (micros > 0) KeepFirst(60000000.0 / micros, ref _bpm, ref _tempoChanges);
                    break;
                case 0x58 when length >= 2:
                    KeepFirst(_bytes[_at] * 4.0 / (1 << Math.Min((int)_bytes[_at + 1], 10)), ref _beatsPerBar, ref _meterChanges);
                    break;
            }
        }

        private static void KeepFirst(double value, ref double first, ref int changes)
        {
            if (first <= 0) first = value;
            else if (Math.Abs(value - first) > 0.01) changes++;
        }

        /// <summary>A name in UTF-8, or in Latin-1 when its bytes are not UTF-8.</summary>
        private string ReadText(int length)
        {
            string text;
            try { text = new UTF8Encoding(false, true).GetString(_bytes, _at, length); }
            catch (ArgumentException) { text = string.Concat(_bytes.Skip(_at).Take(length).Select(b => (char)b)); }
            return text.Trim('\0', ' ', '\t', '\r', '\n');
        }

        private string ReadTag()
        {
            var tag = Encoding.ASCII.GetString(_bytes, _at, 4);
            _at += 4;
            return tag;
        }

        private long ReadUInt(int size)
        {
            if (_at + size > _bytes.Length) throw new FormatException("The MIDI file is cut short.");
            long value = 0;
            while (size-- > 0) value = value << 8 | _bytes[_at++];
            return value;
        }

        private long ReadVariable(int end)
        {
            long value = 0;
            for (var i = 0; i < 4 && _at < end; i++)
            {
                var b = _bytes[_at++];
                value = value << 7 | (uint)(b & 0x7F);
                if (b < 0x80) break;
            }
            return value;
        }
    }
}

#endif
