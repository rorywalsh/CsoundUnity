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
using System.Text.RegularExpressions;
using Csound.Unity.Timelines;

namespace Csound.Unity
{
    /// <summary>Reads the instruments a csd declares, and finds the one a part's name speaks of.</summary>
    internal static class InstrumentNames
    {
        private static readonly Regex Comments = new Regex(@"/\*.*?\*/|;[^\n]*|//[^\n]*", RegexOptions.Singleline);
        private static readonly Regex Instr = new Regex(@"^[ \t]*instr[ \t]+([^\n]+)", RegexOptions.Multiline);
        private static readonly Regex Words = new Regex(@"[A-Z]?[a-z]+|[A-Z]+(?![a-z])");

        /// <summary>Different words for the same sound, each line led by the one the others are read as.</summary>
        private static readonly string[][] Synonyms =
        {
            new[] { "kick", "bd", "bassdrum", "kik", "cassa" }, new[] { "snare", "sd", "rullante" },
            new[] { "hat", "hh", "hihat", "charleston" }, new[] { "closed", "ch", "pedal" }, new[] { "open", "oh" },
            new[] { "rim", "rimshot", "stick", "sidestick" }, new[] { "tom", "toms" }, new[] { "clap", "claps", "cp" },
            new[] { "cymbal", "crash", "ride", "splash", "china", "cym" }, new[] { "piano", "keyboard", "keys", "rhodes", "epiano" },
            new[] { "pad", "pads", "strings" }, new[] { "bass", "basso", "sub" }, new[] { "lead", "melody", "solo" },
            new[] { "guitar", "gtr", "chitarra" }, new[] { "organ", "organo" }, new[] { "drum", "drums", "drummer", "batteria", "percussion" }
        };

        /// <summary>The instruments a csd declares, by number or by name, in the order they are written.</summary>
        public static List<string> Of(string csd)
            => string.IsNullOrEmpty(csd)
                ? new List<string>()
                : Instr.Matches(Comments.Replace(csd, string.Empty).Replace("\r", string.Empty)).Cast<Match>()
                    .SelectMany(m => m.Groups[1].Value.Split(','))
                    .Select(n => n.Trim().TrimStart('+')).Where(n => n.Length > 0).Distinct().ToList();

        public static bool IsMissing(string instrument, List<string> instruments)
            => string.IsNullOrWhiteSpace(instrument) ||
               instruments.Count > 0 && !instruments.Contains(instrument.Trim().Trim('"'));

        /// <summary>The instrument whose name shares the most words with this one, or null.</summary>
        public static string Find(string name, List<string> instruments)
        {
            var wanted = Split(name);
            string best = null;
            var bestScore = 0.0;
            foreach (var instrument in instruments)
            {
                var words = Split(instrument);
                var shared = words.Count(wanted.Contains);
                // Between two that share as many words, the one with less to say about something else.
                var score = shared == 0 ? 0 : shared - 0.1 * (words.Count - shared);
                if (score <= bestScore) continue;
                best = instrument;
                bestScore = score;
            }
            return best;
        }

        private static HashSet<string> Split(string name)
        {
            var words = Words.Matches(name ?? string.Empty).Cast<Match>().Select(m => m.Value.ToLowerInvariant()).ToList();
            // "Hi-Hat" and "BassDrum" are one word written as two.
            for (var i = 0; i + 1 < words.Count; i++)
            {
                var pair = words[i] + words[i + 1];
                if (!Synonyms.Any(s => s.Contains(pair))) continue;
                words[i] = pair;
                words.RemoveAt(i + 1);
            }
            return new HashSet<string>(words.Select(w => Synonyms.FirstOrDefault(s => s.Contains(w))?[0] ?? w));
        }

        /// <summary>
        /// Gives an instrument to everything that has none the csd knows: by name, or by number when the csd
        /// numbers its instruments. What is left without one stays silent.
        /// </summary>
        /// <returns>How many were given one.</returns>
        public static int Assign(NotePhrase phrase, List<string> instruments)
        {
            if (instruments.Count == 0) return 0;
            var given = 0;
            foreach (var part in phrase.parts)
            {
                if (IsMissing(part.instrument, instruments))
                {
                    part.instrument = Find(part.name, instruments) ?? string.Empty;
                    if (part.instrument.Length > 0) given++;
                }
                if (!part.IsDrums) continue;
                foreach (var sound in part.sounds)
                {
                    if (!string.IsNullOrEmpty(sound.instrument) && !IsMissing(sound.instrument, instruments)) continue;
                    sound.instrument = Find(sound.name, instruments) ?? string.Empty;
                    if (sound.instrument.Length > 0) given++;
                }
            }
            return given;
        }

        /// <summary>The names of the parts, and of the sounds of a drum kit, that have no instrument to play them.</summary>
        public static List<string> Missing(NotePhrase phrase, List<string> instruments)
            => phrase.parts.SelectMany(part => part.IsDrums
                ? part.sounds.Where(s => IsMissing(part.InstrumentOf(s.midi), instruments)).Select(s => s.name)
                : IsMissing(part.instrument, instruments) ? new[] { part.name } : Enumerable.Empty<string>()).ToList();
    }
}

#endif
