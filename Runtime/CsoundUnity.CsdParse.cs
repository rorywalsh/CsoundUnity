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

using System.IO;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections;
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;
using Csound.Unity.Utilities;
#if UNITY_EDITOR
using UnityEditor;
#endif
#if UNITY_EDITOR || UNITY_STANDALONE
using MYFLT = System.Double;
#elif UNITY_ANDROID || UNITY_IOS || UNITY_WEBGL || UNITY_VISIONOS
using MYFLT = System.Single;
#endif
using ASU = Csound.Unity.Utilities.AudioSamplesUtils;
using RU = Csound.Unity.Utilities.RemapUtils;

namespace Csound.Unity
{
    public partial class CsoundUnity
    {
        #region CSD_PARSE

        /// <summary>
        /// Splits CSD text into lines, matching <see cref="File.ReadAllLines(string)"/> semantics
        /// (handles CRLF, CR and LF). Using a plain <c>Split('\n')</c> would leave a trailing
        /// <c>\r</c> on each line on Windows-authored CSDs, which breaks the Cabbage widget parser's
        /// string matching (e.g. attributes ending in a quote).
        /// </summary>
        private static string[] SplitCsdLines(string csdContent)
        {
            return csdContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        }

        /// <summary>
        /// Reads the CSD file and returns the value of <c>nchnls</c> (output channels)
        /// declared in the orchestra header.  Correctly ignores <c>nchnls_i</c> (input
        /// channels).  Returns 0 when the directive is absent — in that case Csound
        /// defaults to 1, but callers should treat 0 as "unknown / not specified".
        /// </summary>
        /// <param name="filename">Full path to the CSD file.</param>
        /// <returns>The declared <c>nchnls</c> value, or 0 if not found.</returns>
        public static int ParseCsdFileForNchnls(string filename)
        {
            if (!File.Exists(filename)) return 0;
            return ParseCsdStringForNchnls(File.ReadAllText(filename));
        }

        /// <summary>
        /// String equivalent of <see cref="ParseCsdFileForNchnls"/>, used when only the CSD
        /// content is available (no file path), e.g. from <see cref="LoadCsdFromString"/>.
        /// </summary>
        /// <param name="csdContent">The full CSD text.</param>
        /// <returns>The declared <c>nchnls</c> value, or 0 if not found.</returns>
        public static int ParseCsdStringForNchnls(string csdContent)
        {
            if (string.IsNullOrEmpty(csdContent)) return 0;
            foreach (var line in SplitCsdLines(csdContent))
            {
                var t = line.TrimStart();
                if (t.StartsWith(";")) continue;
                if (!t.StartsWith("nchnls")) continue;

                // Exclude nchnls_i — the character immediately after "nchnls" must be
                // whitespace or '=' (not '_').
                int afterKw = "nchnls".Length;
                if (afterKw < t.Length && t[afterKw] == '_') continue;

                var eq = t.IndexOf('=');
                if (eq < 0) continue;
                var valToken = t.Substring(eq + 1).TrimStart().Split(new char[]{' ', '\t', ';'}, 2)[0];
                if (int.TryParse(valToken, out int n) && n > 0) return n;
            }
            return 0; // not specified — Csound default is 1
        }

        /// <summary>
        /// Parses ksmps from the global header of the CSD's <c>&lt;CsInstruments&gt;</c> section.
        /// Returns the explicit <c>ksmps</c> value if declared; otherwise computes
        /// <c>round(sr / kr)</c> if both are present; otherwise returns 0 (not specified).
        /// Only scans lines before the first <c>instr</c> declaration.
        /// </summary>
        /// <param name="filename">Full path to the CSD file.</param>
        /// <returns>The resolved ksmps value, or 0 if it cannot be determined.</returns>
        public static int ParseCsdFileForKsmps(string filename)
        {
            if (!File.Exists(filename)) return 0;
            return ParseCsdStringForKsmps(File.ReadAllText(filename));
        }

        /// <summary>
        /// String equivalent of <see cref="ParseCsdFileForKsmps"/>, used when only the CSD
        /// content is available (no file path), e.g. from <see cref="LoadCsdFromString"/>.
        /// </summary>
        /// <param name="csdContent">The full CSD text.</param>
        /// <returns>The resolved ksmps value, or 0 if it cannot be determined.</returns>
        public static int ParseCsdStringForKsmps(string csdContent)
        {
            if (string.IsNullOrEmpty(csdContent)) return 0;

            var inInstruments = false;
            int parsedSr = 0, parsedKr = 0;

            foreach (var line in SplitCsdLines(csdContent))
            {
                var t = line.TrimStart();

                if (t.StartsWith("<CsInstruments"))  { inInstruments = true;  continue; }
                if (t.StartsWith("</CsInstruments")) { break; }
                if (!inInstruments) continue;

                // Stop at first instr block — ksmps/sr/kr must be in the global header.
                if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^\binstr\b")) break;

                if (t.StartsWith(";")) continue;

                // Strip inline comment.
                var semicolon = t.IndexOf(';');
                var stmt = semicolon >= 0 ? t.Substring(0, semicolon) : t;

                var eq = stmt.IndexOf('=');
                if (eq < 0) continue;
                var keyword = stmt.Substring(0, eq).Trim();
                var valStr  = stmt.Substring(eq + 1).Trim().Split(new char[]{' ', '\t'}, 2)[0];

                switch (keyword)
                {
                    case "ksmps" when int.TryParse(valStr, out var k) && k > 0:
                        return k;
                    case "sr":
                        int.TryParse(valStr, out parsedSr);
                        break;
                    case "kr":
                        int.TryParse(valStr, out parsedKr);
                        break;
                }
            }

            // ksmps not explicit — derive from sr/kr if both present.
            if (parsedSr > 0 && parsedKr > 0)
                return Mathf.Max(1, Mathf.RoundToInt(parsedSr / (float)parsedKr));

            return 0;
        }

        /// <summary>
        /// Parses the CSD file and returns the names of all audio-rate channels declared via
        /// <c>chnset avar, "channel name"</c> (channels driven by <c>a</c>- or <c>ga</c>-rate variables with literal string names).
        /// </summary>
        /// <param name="filename">Full path to the CSD file.</param>
        /// <returns>A list of audio channel name strings, or <c>null</c> if the file does not exist or is empty.</returns>
        public static List<string> ParseCsdFileForAudioChannels(string filename)
        {
            if (!File.Exists(filename)) return null;
            var content = File.ReadAllText(filename);
            if (string.IsNullOrEmpty(content)) return null;
            return ParseCsdStringForAudioChannels(content);
        }

        /// <summary>
        /// What this instance last said about the csd's limitations. Not serialized: a fresh load
        /// of the scene says it once, which is what someone opening it needs to read.
        /// </summary>
        [NonSerialized] private string _reportedLimits;

        /// <summary>
        /// Stores the unsupported widgets found in <paramref name="csdContent"/> and says what the
        /// csd declares that this package does not act on.
        /// <para>
        /// Here rather than inside the parser, which also runs on selection changes and on every
        /// repaint, and only when what there is to say has changed: the file watcher calls this
        /// again on every save of the csd, so a limitation that has always been there would
        /// otherwise print the same lines each time. The inspector shows the stored list for as
        /// long as it applies.
        /// </para>
        /// </summary>
        private void SetUnsupportedWidgets(string csdContent, string source)
        {
            var cabbage3 = Cabbage3Parser.Read(csdContent);
            _unsupportedWidgets = cabbage3 != null
                ? cabbage3.UnsupportedWidgets
                : ParseCsdStringForUnsupportedWidgets(csdContent);

            var limits = DescribeLimits(cabbage3);
            if (limits == _reportedLimits) return;
            _reportedLimits = limits;

            if (cabbage3 != null) ReportCabbage3(cabbage3, source);

            if (_unsupportedWidgets.Count == 0) return;

            Debug.LogWarning($"[CsoundUnity] {string.Join(", ", _unsupportedWidgets)} " +
                             $"{(_unsupportedWidgets.Count == 1 ? "is a Cabbage widget" : "are Cabbage widgets")} " +
                             $"CsoundUnity cannot build a control for, so {(_unsupportedWidgets.Count == 1 ? "it" : "they")} " +
                             $"will not appear in the inspector or in a generated UI. " +
                             $"The csd still runs: only the control is missing. Source: {source}");
        }

        /// <summary>
        /// Everything there is to warn about, as one string, so that saying it again can be
        /// decided by comparing it with what was said last time.
        /// </summary>
        private string DescribeLimits(Cabbage3Reading reading)
        {
            var limits = string.Join(",", _unsupportedWidgets);
            if (reading == null) return limits;

            return limits + "|" + reading.Error +
                   "|" + string.Join(",", reading.UnknownKeys) +
                   "|" + string.Join(",", reading.StringChannels) +
                   "|" + string.Join(",", reading.EventChannels);
        }

        /// <summary>
        /// Says what a Cabbage 3 csd declares that this version does not act on. One line per kind,
        /// so a csd with several of them does not print a paragraph, and nothing at all for a csd
        /// that is read whole.
        /// </summary>
        /// <param name="reading">What reading the section produced.</param>
        /// <param name="source">Where the csd came from, for the message.</param>
        private static void ReportCabbage3(Cabbage3Reading reading, string source)
        {
            if (!string.IsNullOrEmpty(reading.Error))
            {
                Debug.LogWarning($"[CsoundUnity] The Cabbage section of this csd could not be read, " +
                                 $"so it declares no channels: {reading.Error}. The csd still runs. " +
                                 $"Source: {source}");
                return;
            }

            if (reading.UnknownKeys.Count > 0)
            {
                Debug.LogWarning($"[CsoundUnity] The Cabbage section uses " +
                                 $"{(reading.UnknownKeys.Count == 1 ? "a key" : "keys")} this version does not read: " +
                                 $"{string.Join(", ", reading.UnknownKeys)}. " +
                                 $"{(reading.UnknownKeys.Count == 1 ? "That property is" : "Those properties are")} " +
                                 $"ignored, and anything {(reading.UnknownKeys.Count == 1 ? "it" : "they")} would set " +
                                 $"keeps its default. Check the spelling against the widget's page. " +
                                 $"Source: {source}");
            }

            if (reading.StringChannels.Count > 0)
            {
                Debug.LogWarning($"[CsoundUnity] {string.Join(", ", reading.StringChannels)} " +
                                 $"{(reading.StringChannels.Count == 1 ? "is a text channel" : "are text channels")}, " +
                                 $"and no control is built for " +
                                 $"{(reading.StringChannels.Count == 1 ? "it" : "them")}: a channel controller " +
                                 $"carries a number. Read and write " +
                                 $"{(reading.StringChannels.Count == 1 ? "it" : "them")} with " +
                                 $"GetStringChannel and SetStringChannel. Source: {source}");
            }

            if (reading.EventChannels.Count > 0)
            {
                Debug.LogWarning($"[CsoundUnity] {string.Join(", ", reading.EventChannels)} " +
                                 $"{(reading.EventChannels.Count == 1 ? "is written by a mouse interaction" : "are written by mouse interactions")} " +
                                 $"rather than by a value change. The " +
                                 $"{(reading.EventChannels.Count == 1 ? "channel exists and can be set from code" : "channels exist and can be set from code")}, " +
                                 $"but nothing here drives " +
                                 $"{(reading.EventChannels.Count == 1 ? "it" : "them")} from the pointer. Source: {source}");
            }
        }

        /// <summary>
        /// Cabbage widget names that appear in a csd but that the parser does not build a channel
        /// for, so the inspector and the UI generator can say so instead of silently showing less
        /// than the csd declares.
        /// <para>
        /// A line counts as a widget when it carries a <c>bounds(</c> attribute. <c>keyboard</c> is
        /// deliberately not reported: <see cref="!:Csound.Unity.Utilities.Components.UI.CsoundUnityKeyboard">CsoundUnityKeyboard</see> exists, it is
        /// simply built in the scene rather than read from the csd.
        /// </para>
        /// </summary>
        /// <param name="csdContent">The full CSD text.</param>
        /// <returns>The distinct unsupported widget names, in the order they appear.</returns>
        public static List<string> ParseCsdStringForUnsupportedWidgets(string csdContent)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(csdContent)) return result;

            if (Cabbage3Parser.IsCabbage3(csdContent))
            {
                var reading = Cabbage3Parser.Read(csdContent);
                return reading == null ? result : reading.UnsupportedWidgets;
            }

            foreach (var rawLine in SplitCsdLines(csdContent))
            {
                if (rawLine.Contains("</")) break;

                var trimmd = rawLine.TrimStart();
                if (trimmd.StartsWith(";") || trimmd.StartsWith("<")) continue;
                if (trimmd.IndexOf("bounds(", StringComparison.OrdinalIgnoreCase) < 0) continue;

                var space = trimmd.IndexOf(" ");
                if (space < 1) continue;
                var control = trimmd.Substring(0, space);

                if (control == "xypad" || control == "hrange" || control == "vrange" ||
                    control == "encoder" || control == "form" || IsMeter(control) ||
                    control == "keyboard" ||
                    control.Contains("slider") || control.Contains("button") ||
                    control.Contains("checkbox") || control.Contains("groupbox") ||
                    control.Contains("combobox") || control.Contains("label")) continue;

                if (!result.Contains(control)) result.Add(control);
            }

            return result;
        }

        /// <summary>
        /// Parses a CSD string (already in memory) for named audio channels written with <c>chnset</c>.
        /// Runtime equivalent of <see cref="ParseCsdFileForAudioChannels"/> used when only the CSD
        /// content is available (no file path), e.g. during <see cref="Init"/> on first play after a
        /// fresh package import where the inspector was never opened to trigger <c>SetCsd</c>.
        /// </summary>
        /// <param name="csdContent">The full CSD text.</param>
        /// <returns>Unique scalar audio channel names, including indexed array elements but excluding whole arrays; never null.</returns>
        public static List<string> ParseCsdStringForAudioChannels(string csdContent)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(csdContent)) return result;

            var globalArrays = new HashSet<string>();
            var localArrays = new HashSet<string>();
            var localScope = false;
            foreach (var rawLine in SplitCsdLines(csdContent))
            {
                var line = StripCsoundInlineComment(rawLine).Trim();
                if (string.IsNullOrEmpty(line)) continue;
                var identifier = ReadCsoundIdentifier(line);
                if (identifier == "instr" || identifier == "opcode")
                {
                    localArrays.Clear();
                    localScope = true;
                }
                else if (identifier == "endin" || identifier == "endop")
                {
                    localArrays.Clear();
                    localScope = false;
                }

                if (DeclaresAudioArray(line, identifier))
                {
                    if (!localScope || identifier.StartsWith("ga")) globalArrays.Add(identifier);
                    else localArrays.Add(identifier);
                }

                var lndx = FindCsoundKeyword(line, "chnset");
                if (lndx < 0) continue;

                var arguments = SplitArguments(line.Substring(lndx + "chnset".Length));
                if (arguments.Count < 2) continue;
                // Reading an array as a scalar can create the wrong native channel before its producer starts.
                if (!IsAudioExpression(arguments[0], name => localArrays.Contains(name) || globalArrays.Contains(name)))
                    continue;

                var channelToken = arguments[1];
                if (!channelToken.StartsWith("\"") || !channelToken.EndsWith("\"") || channelToken.Length < 2)
                    continue; // discard non-literal channel names

                var ach = channelToken.Replace('\\', ' ').Replace('\"', ' ').Trim();
                if (!string.IsNullOrEmpty(ach) && !result.Contains(ach))
                    result.Add(ach);
            }
            return result;
        }

        private static string StripCsoundInlineComment(string line)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;
            var inQuotes = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    continue;
                }
                if (inQuotes) continue;
                if (c == ';') return line.Substring(0, i);
                if (c == '/' && i + 1 < line.Length && line[i + 1] == '/') return line.Substring(0, i);
            }
            return line;
        }

        private static int FindCsoundKeyword(string line, string keyword)
        {
            var inQuotes = false;
            var kwLen = keyword.Length;
            for (var i = 0; i <= line.Length - kwLen; i++)
            {
                var c = line[i];
                if (c == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    continue;
                }
                if (inQuotes) continue;

                if (string.Compare(line, i, keyword, 0, kwLen, StringComparison.Ordinal) != 0) continue;

                var beforeOk = i == 0 || !(char.IsLetterOrDigit(line[i - 1]) || line[i - 1] == '_');
                var afterIdx = i + kwLen;
                var afterOk = afterIdx < line.Length && (char.IsWhiteSpace(line[afterIdx]) || line[afterIdx] == '(');
                if (beforeOk && afterOk) return i;
            }
            return -1;
        }

        private static string ReadCsoundIdentifier(string line)
        {
            var end = 0;
            while (end < line.Length && (char.IsLetterOrDigit(line[end]) || line[end] == '_')) end++;
            return line.Substring(0, end);
        }

        /// <summary>
        /// The arguments of an opcode, written after its name or between the parentheses of a call.
        /// A comma inside parentheses, brackets or quotes belongs to the argument it is in.
        /// </summary>
        private static List<string> SplitArguments(string text)
        {
            text = text.Trim();
            if (text.StartsWith("(") && FindClosing(text, 0) == text.Length - 1)
            {
                text = text.Substring(1, text.Length - 2);
            }

            var arguments = new List<string>();
            var start = 0;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '(' || c == '[' || c == '"') i = FindClosing(text, i);
                else if (c == ',')
                {
                    arguments.Add(text.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }
            arguments.Add(text.Substring(start).Trim());
            return arguments;
        }

        /// <summary>The index that closes the parenthesis, bracket or quote at <paramref name="open"/>, or the last one of the text when nothing does.</summary>
        private static int FindClosing(string text, int open)
        {
            var depth = 0;
            for (var i = open; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '"')
                {
                    var end = text.IndexOf('"', i + 1);
                    if (end < 0) return text.Length - 1;
                    if (depth == 0) return end;
                    i = end;
                }
                else if (c == '(' || c == '[') depth++;
                else if ((c == ')' || c == ']') && --depth == 0) return i;
            }
            return text.Length - 1;
        }

        /// <summary>The functions that answer at the rate of what they are given.</summary>
        private static readonly HashSet<string> RateKeepingFunctions = new HashSet<string>
        {
            "abs", "int", "frac", "round", "floor", "ceil", "sqrt", "exp", "log", "log2", "log10", "logbtwo",
            "powoftwo", "sin", "cos", "tan", "sinh", "cosh", "tanh", "sininv", "cosinv", "taninv", "ampdb",
            "ampdbfs", "db", "cent", "octave", "semitone", "signum", "limit", "min", "max"
        };

        /// <summary>
        /// Whether an expression is a single a-rate signal: one of its operands is. A function counts by the
        /// rate written after its name, as in <c>oscili:a(...)</c>, or by its arguments when it keeps their
        /// rate. Any other function, such as <c>rms</c>, is taken for control: Csound refuses to write a
        /// control value on a channel already declared as audio.
        /// </summary>
        private static bool IsAudioExpression(string expression, Func<string, bool> isArray)
        {
            for (var i = 0; i < expression.Length; i++)
            {
                var c = expression[i];
                if (c == '[' || c == '"')
                {
                    i = FindClosing(expression, i);
                    continue;
                }
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '$') continue;

                // Numbers and macros are read like names: 1e3, 0dbfs, $LEVEL.
                var name = c + ReadCsoundIdentifier(expression.Substring(i + 1));
                i += name.Length;

                var rate = ' ';
                if (i + 2 < expression.Length && expression[i] == ':' && expression[i + 2] == '(')
                {
                    rate = expression[i + 1];
                    i += 2;
                }
                while (i < expression.Length && char.IsWhiteSpace(expression[i])) i++;
                var next = i < expression.Length ? expression[i] : ' ';

                if (next == '(' && !char.IsDigit(c))
                {
                    var close = FindClosing(expression, i);
                    if (rate == 'a' || (rate == ' ' && name == "a")) return true;
                    if (rate == ' ' && RateKeepingFunctions.Contains(name) &&
                        IsAudioExpression(expression.Substring(i + 1, Math.Max(0, close - i - 1)), isArray)) return true;
                    i = close;
                    continue;
                }

                if (next != '[' && isArray(name)) return false;
                if (name.StartsWith("a") || name.StartsWith("ga")) return true;
                i--; // the character after the name still has to be read
            }
            return false;
        }

        private static bool DeclaresAudioArray(string line, string identifier)
        {
            if (!identifier.StartsWith("a") && !identifier.StartsWith("ga")) return false;
            var suffix = line.Substring(identifier.Length).TrimStart();
            return suffix.StartsWith("[") && suffix.Substring(1).TrimStart().StartsWith("]");
        }

        /// <summary>
        /// Parses the CSD file's Cabbage widget section and returns a list of <see cref="CsoundChannelController"/>
        /// objects describing every slider, button, checkbox, combobox, xypad, and similar widget found.
        /// </summary>
        /// <param name="filename">Full path to the CSD file.</param>
        /// <returns>A list of parsed channel controllers, or <c>null</c> if the file does not exist or is empty.</returns>
        public static List<CsoundChannelController> ParseCsdFile(string filename)
        {
            if (!File.Exists(filename)) return null;
            return ParseCsdString(File.ReadAllText(filename));
        }

        /// <summary>
        /// String equivalent of <see cref="ParseCsdFile"/> — parses the Cabbage widget section
        /// from CSD text already in memory (no file path), e.g. from <see cref="LoadCsdFromString"/>.
        /// </summary>
        /// <param name="csdContent">The full CSD text.</param>
        /// <returns>A list of parsed channel controllers, or <c>null</c> if the content is empty.</returns>
        public static List<CsoundChannelController> ParseCsdString(string csdContent)
        {
            if (string.IsNullOrEmpty(csdContent)) return null;

            if (Cabbage3Parser.IsCabbage3(csdContent))
            {
                // Cabbage 3 writes its widgets as JSON, and nothing below can read it: the loop
                // stops at the first line holding "</", which here is the section's own closing tag.
                // What the reading also noticed is reported from SetUnsupportedWidgets, which warns
                // once instead of on every repaint and every file-watcher reload.
                var reading = Cabbage3Parser.Read(csdContent);
                return reading == null ? new List<CsoundChannelController>() : reading.Controllers;
            }

            var fullCsdText = SplitCsdLines(csdContent);
            if (fullCsdText.Length < 1) return null;

            var locaChannelControllers = new List<CsoundChannelController>();

            foreach (string line in fullCsdText)
            {

                if (line.Contains("</"))
                    break;

                var trimmd = line.TrimStart();
                //discard csound comments in cabbage widgets
                if (trimmd.StartsWith(";"))
                    continue;
                // Normalise optional spaces before "(" so that e.g. "caption (" == "caption("
                trimmd = NormaliseAttributeSpacing(trimmd);
                var control = trimmd.Substring(0, trimmd.IndexOf(" ") > -1 ? trimmd.IndexOf(" ") : 0);
                if (control == "xypad")
                {
                    var controller = new CsoundChannelController();
                    controller.type = control;

                    ParseBounds(trimmd, controller);

                    if (TryGetAttribute(trimmd, "text(", out var padText))
                        controller.text = SplitAttributeValues(padText)[0];

                    // channel("xchan", "ychan")
                    if (TryGetAttribute(trimmd, "channel(", out var padChannels))
                    {
                        var parts = SplitAttributeValues(padChannels);
                        controller.channel = parts[0];
                        if (parts.Length > 1) controller.channelY = parts[1];
                    }

                    // rangeX(min, max, value) — case-insensitive
                    controller.SetRange(0, 1, 0);
                    if (TryGetAttribute(trimmd, "rangex(", out var rxContent, StringComparison.OrdinalIgnoreCase))
                    {
                        var tokens = rxContent.Split(',');
                        float xMin = tokens.Length > 0 ? ParseCsdFloatOrDefault(tokens[0], 0f) : 0f;
                        float xMax = tokens.Length > 1 ? ParseCsdFloatOrDefault(tokens[1], 1f) : 1f;
                        float xVal = tokens.Length > 2 ? ParseCsdFloatOrDefault(tokens[2], xMin) : xMin;
                        controller.SetRange(xMin, xMax, xVal);
                    }

                    // rangeY(min, max, value) — case-insensitive
                    controller.minY   = 0f;
                    controller.maxY   = 1f;
                    controller.value2 = 0f;
                    if (TryGetAttribute(trimmd, "rangey(", out var ryContent, StringComparison.OrdinalIgnoreCase))
                    {
                        var tokens = ryContent.Split(',');
                        float yMin = tokens.Length > 0 ? ParseCsdFloatOrDefault(tokens[0], 0f) : 0f;
                        float yMax = tokens.Length > 1 ? ParseCsdFloatOrDefault(tokens[1], 1f) : 1f;
                        float yVal = tokens.Length > 2 ? ParseCsdFloatOrDefault(tokens[2], yMin) : yMin;
                        controller.minY   = yMin;
                        controller.maxY   = yMax;
                        controller.value2 = yVal;
                    }

                    locaChannelControllers.Add(controller);
                }
                else if (control == "hrange" || control == "vrange")
                {
                    // Cabbage hrange / vrange: two handles on a shared axis → two Csound channels.
                    // Syntax: hrange bounds(x,y,w,h) channel("minChan","maxChan")
                    //         range(absMin, absMax, defMin:defMax[, skew[, increment]])
                    //         text("Label")
                    // The third range() argument uses a colon to separate the two default values.
                    var controller = new CsoundChannelController();
                    controller.type = control;

                    ParseBounds(trimmd, controller);

                    if (TryGetAttribute(trimmd, "text(", out var rangeText))
                        controller.text = SplitAttributeValues(rangeText)[0];

                    // channel("minChan", "maxChan")
                    if (TryGetAttribute(trimmd, "channel(", out var rangeChannels))
                    {
                        var parts = SplitAttributeValues(rangeChannels);
                        controller.channel  = parts[0];
                        if (parts.Length > 1) controller.channelY = parts[1];
                    }

                    // range(absMin, absMax, defMin:defMax[, skew[, increment]])
                    controller.SetRange(0, 1, 0);
                    controller.value2 = 1f;
                    if (TryGetAttribute(trimmd, "range(", out var rsContent, StringComparison.OrdinalIgnoreCase))
                    {
                        var tokens = rsContent.Split(',');
                        float absMin = tokens.Length > 0 ? ParseCsdFloatOrDefault(tokens[0], 0f) : 0f;
                        float absMax = tokens.Length > 1 ? ParseCsdFloatOrDefault(tokens[1], 1f) : 1f;
                        float defMin, defMax, rsSkew;

                        if (tokens.Length > 2 && tokens[2].Contains(":"))
                        {
                            // Cabbage colon format: "defMin:defMax"
                            var halves = tokens[2].Split(':');
                            defMin = ParseCsdFloatOrDefault(halves[0], absMin);
                            defMax = halves.Length > 1 ? ParseCsdFloatOrDefault(halves[1], absMax) : absMax;
                            rsSkew = tokens.Length > 3 ? ParseCsdFloatOrDefault(tokens[3], 1f) : 1f;
                            if (tokens.Length > 4 && TryParseCsdFloat(tokens[4], out var rsInc))
                                controller.SetRange(absMin, absMax, defMin, rsSkew, rsInc);
                            else
                                controller.SetRange(absMin, absMax, defMin, rsSkew);
                        }
                        else
                        {
                            // Four-value format: defMin and defMax as separate tokens
                            defMin = tokens.Length > 2 ? ParseCsdFloatOrDefault(tokens[2], absMin) : absMin;
                            defMax = tokens.Length > 3 ? ParseCsdFloatOrDefault(tokens[3], absMax) : absMax;
                            rsSkew = tokens.Length > 4 ? ParseCsdFloatOrDefault(tokens[4], 1f) : 1f;
                            if (tokens.Length > 5 && TryParseCsdFloat(tokens[5], out var rsInc))
                                controller.SetRange(absMin, absMax, defMin, rsSkew, rsInc);
                            else
                                controller.SetRange(absMin, absMax, defMin, rsSkew);
                        }
                        controller.value2 = defMax;
                    }

                    locaChannelControllers.Add(controller);
                }
                else if (control == "encoder")
                {
                    // Cabbage encoder: endless rotary controller with no fixed min/max.
                    // Syntax: encoder bounds(x,y,w,h) channel("name") value(initial)
                    //                 increment(step) repeatInterval(ms) popupPrefix("text")
                    // An encoder range() supplies the initial value and step only.
                    var controller = new CsoundChannelController();
                    controller.type = control;

                    ParseBounds(trimmd, controller);

                    // channel("name")
                    if (TryGetAttribute(trimmd, "channel(", out var encoderChannel))
                        controller.channel = SplitAttributeValues(encoderChannel)[0];

                    // range(min, max, value[, skew[, increment]]) — Cabbage leaves it out of the
                    // encoder's own identifiers, and on a control with no limits only the initial
                    // value and the step carry over. An explicit value() or increment() below wins.
                    if (TryGetAttribute(trimmd, "range(", out var encoderRange))
                    {
                        Debug.LogWarning($"[CsoundUnity] Encoder '{controller.channel}': Cabbage documents value() and increment() for encoders. " +
                                         "CsoundUnity reads the initial value and step from range() and ignores min, max and skew.");
                        var rangeTokens = SplitAttributeValues(encoderRange);
                        if (rangeTokens.Length > 2 && TryParseCsdFloat(rangeTokens[2], out float encRangeValue))
                            controller.value = encRangeValue;
                        if (rangeTokens.Length > 4 && TryParseCsdFloat(rangeTokens[4], out float encRangeInc))
                            controller.increment = encRangeInc;
                    }

                    // increment(step) — step size per encoder tick
                    if (TryGetAttribute(trimmd, "increment(", out var incStr, StringComparison.OrdinalIgnoreCase)
                        && TryParseCsdFloat(incStr, out float inc))
                        controller.increment = inc;

                    // value(initial) — optional starting value
                    if (TryGetAttribute(trimmd, "value(", out var valStr, StringComparison.OrdinalIgnoreCase)
                        && TryParseCsdFloat(valStr, out float val))
                        controller.value = val;

                    // text("label") — display label, takes priority over popupPrefix
                    if (TryGetAttribute(trimmd, "text(", out var encoderText))
                        controller.text = SplitAttributeValues(encoderText)[0];

                    // popupPrefix("text") — fallback label if text() is absent
                    if (string.IsNullOrEmpty(controller.text) &&
                        TryGetAttribute(trimmd, "popupPrefix(", out var popupPrefix,
                                        StringComparison.OrdinalIgnoreCase))
                        controller.text = SplitAttributeValues(popupPrefix)[0];

                    locaChannelControllers.Add(controller);
                }
                else if (control == "form")
                {
                    // Cabbage form: defines the plugin window size and caption.
                    // Syntax: form caption("Title") size(width, height) ...
                    // size() is used instead of bounds() for the form widget.
                    var controller = new CsoundChannelController();
                    controller.type = control;
                    // A form has no channel, but it needs a name usable as a dictionary key, and
                    // one that matches what the same entry deserialises to from a preset asset,
                    // where an empty YAML field reads back as "".
                    controller.channel = string.Empty;

                    if (TryGetAttribute(trimmd, "caption(", out var formCaption))
                        controller.caption = SplitAttributeValues(formCaption)[0];

                    // size(width, height) — plugin window dimensions (word-boundary safe so fontSize() won't match)
                    if (TryGetAttribute(trimmd, "size(", out var sizeContent, StringComparison.OrdinalIgnoreCase))
                    {
                        var tokens = sizeContent.Split(',');
                        if (tokens.Length >= 2)
                        {
                            if (int.TryParse(tokens[0].Trim(), out var w)) controller.width  = w;
                            if (int.TryParse(tokens[1].Trim(), out var h)) controller.height = h;
                        }
                    }

                    locaChannelControllers.Add(controller);
                }
                else if (control.Contains("slider") || control.Contains("button") || control.Contains("checkbox")
                    || control.Contains("groupbox") || control.Contains("combobox")
                    || control.Contains("label") || IsMeter(control))
                {
                    var controller = new CsoundChannelController();
                    controller.type = control;

                    ParseBounds(trimmd, controller);

                    if (TryGetAttribute(trimmd, "caption(", out var widgetCaption))
                        controller.caption = SplitAttributeValues(widgetCaption)[0];

                    if (TryGetAttribute(trimmd, "text(", out var textContent))
                    {
                        if (controller.type == "combobox") // for a combobox text() holds the options, not a label
                        {
                            var tokens = SplitAttributeValues(textContent);
                            controller.SetRange(1, tokens.Length, 0);
                            controller.options = tokens;
                        }
                        else
                        {
                            // A single label: take the quoted value, or the raw content if unquoted.
                            var values = SplitAttributeValues(textContent);
                            controller.text = values.Length > 0 ? values[0] : textContent.Trim();
                        }
                    }

                    // items() is the other spelling of a combobox's option list, and overrides text().
                    if (controller.type == "combobox" && TryGetAttribute(trimmd, "items(", out var itemsContent))
                    {
                        var tokens = SplitAttributeValues(itemsContent);
                        controller.SetRange(1, tokens.Length, 0);
                        controller.options = tokens;
                    }

                    if (TryGetAttribute(trimmd, "channel(", out var widgetChannel))
                        controller.channel = SplitAttributeValues(widgetChannel)[0];

                    if (TryGetAttribute(trimmd, "range(", out var rangeContent, StringComparison.OrdinalIgnoreCase))
                    {
                        var tokens = rangeContent.Split(',');
                        if (tokens.Length >= 2 &&
                            TryParseCsdFloat(tokens[0], out var min) &&
                            TryParseCsdFloat(tokens[1], out var max))
                        {
                            var val  = tokens.Length > 2 ? ParseCsdFloatOrDefault(tokens[2], 0f) : 0f;
                            var skew = tokens.Length > 3 ? ParseCsdFloatOrDefault(tokens[3], 1f) : 1f;
                            // Only pass increment when explicitly declared in range() — otherwise
                            // SetRange uses its own default (0.01f) so sliders behave as floats.
                            if (tokens.Length > 4 && TryParseCsdFloat(tokens[4], out var increment))
                                controller.SetRange(min, max, val, skew, increment);
                            else
                                controller.SetRange(min, max, val, skew);
                        }
                    }

                    if (TryGetAttribute(trimmd, "value(", out var rawValue, StringComparison.OrdinalIgnoreCase))
                    {
                        var valueStr = rawValue.Replace("\"", "").Trim();
                        // Cabbage's value() is already in Csound's terms, 1-based for a combobox
                        if (valueStr.Length == 0)
                            controller.SetFromCsoundValue(0f);
                        else if (TryParseCsdFloat(valueStr, out var parsedVal))
                            controller.SetFromCsoundValue(parsedVal);
                    }
                    locaChannelControllers.Add(controller);
                }
            }
            return locaChannelControllers;
        }

        /// <summary>
        /// Drops the whitespace before an opening parenthesis, so <c>caption ("x")</c> reads the same
        /// as <c>caption("x")</c> — but only outside quotes.
        /// <para>
        /// A plain <c>Regex.Replace(line, @"\s+\(", "(")</c> knows nothing about quotes, so it edited
        /// the user's own text too: a label written <c>text("Filter range (Hz)")</c> came out as
        /// "Filter range(Hz)", with the space silently removed.
        /// </para>
        /// </summary>
        private static string NormaliseAttributeSpacing(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('(') < 0) return line;

            var sb = new System.Text.StringBuilder(line.Length);
            var inQuotes = false;

            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"') inQuotes = !inQuotes;

                if (!inQuotes && char.IsWhiteSpace(c))
                {
                    // Past the whole run of whitespace: it goes only when a '(' follows it.
                    var j = i;
                    while (j < line.Length && char.IsWhiteSpace(line[j])) j++;
                    if (j < line.Length && line[j] == '(')
                    {
                        i = j - 1;   // the loop's own i++ lands on the '('
                        continue;
                    }
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        /// <summary>
        /// The text between the parentheses of a Cabbage attribute — the <c>"a", "b"</c> of
        /// <c>text("a", "b")</c>.
        /// <para>
        /// Scans to the matching close parenthesis and ignores anything inside quotes, which is
        /// what makes it safe for both shapes at once: another quoted attribute later on the same
        /// line cannot cut it short, and a multi-value <c>text()</c> is not truncated to its first
        /// entry. Reaching for the first or the last quote on the line can only ever get one of
        /// those two right.
        /// </para>
        /// </summary>
        /// <param name="line">The widget line.</param>
        /// <param name="attribute">Attribute name including the opening parenthesis, e.g. <c>text(</c>.</param>
        /// <param name="content">The text between the parentheses, on success.</param>
        /// <param name="comparison">How to match the attribute name. Cabbage writes them in lower
        /// case, and popupPrefix is accepted in any case.</param>
        private static bool TryGetAttribute(string line, string attribute, out string content,
                                            StringComparison comparison = StringComparison.Ordinal)
        {
            content = null;
            if (string.IsNullOrEmpty(line) || string.IsNullOrEmpty(attribute)) return false;

            var open = -1;
            var attrLen = attribute.Length;
            var scanInQuotes = false;
            for (var i = 0; i <= line.Length - attrLen; i++)
            {
                var c = line[i];
                if (c == '"') { scanInQuotes = !scanInQuotes; continue; }
                if (scanInQuotes) continue;

                if (string.Compare(line, i, attribute, 0, attrLen, comparison) != 0) continue;
                if (i > 0 && (char.IsLetterOrDigit(line[i - 1]) || line[i - 1] == '_')) continue;

                open = i;
                break;
            }
            if (open < 0) return false;

            var start    = open + attrLen;
            var depth    = 1;
            var inQuotes = false;

            for (var i = start; i < line.Length; i++)
            {
                var c = line[i];
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (inQuotes) continue;

                if (c == '(') depth++;
                else if (c == ')' && --depth == 0)
                {
                    content = line.Substring(start, i - start);
                    return true;
                }
            }
            return false;
        }

        private static bool TryParseCsdFloat(string raw, out float result)
        {
            result = 0f;
            if (string.IsNullOrWhiteSpace(raw)) return false;

            var cleaned = string.Join("", raw.Split(default(string[]), StringSplitOptions.RemoveEmptyEntries));
            if (cleaned.Length == 0) return false;
            if (cleaned.StartsWith("."))  cleaned = "0"  + cleaned;
            else if (cleaned.StartsWith("-.")) cleaned = "-0." + cleaned.Substring(2);

            return float.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                   && !float.IsNaN(result) && !float.IsInfinity(result);
        }

        private static float ParseCsdFloatOrDefault(string raw, float fallback)
        {
            return TryParseCsdFloat(raw, out var parsed) ? parsed : fallback;
        }

        /// <summary>
        /// The quoted strings inside an attribute's content, in order. Falls back to splitting on
        /// commas when nothing is quoted, so <c>text(One, Two)</c> still yields two entries.
        /// </summary>
        private static string[] SplitAttributeValues(string content)
        {
            var values = new List<string>();

            for (var i = 0; i < content.Length; )
            {
                var q1 = content.IndexOf('"', i);
                if (q1 < 0) break;
                var q2 = content.IndexOf('"', q1 + 1);
                if (q2 < 0) break;

                values.Add(content.Substring(q1 + 1, q2 - q1 - 1).Trim());
                i = q2 + 1;
            }

            if (values.Count > 0) return values.ToArray();

            var plain = content.Split(',');
            for (var i = 0; i < plain.Length; i++) plain[i] = plain[i].Trim();
            return plain;
        }

        /// <summary>
        /// Whether a widget is a level meter. Cabbage names it by its orientation: <c>vmeter</c>
        /// or <c>hmeter</c>.
        /// </summary>
        private static bool IsMeter(string control) =>
            control == "vmeter" || control == "hmeter";

        /// <summary>
        /// Parses the <c>bounds(x, y, width, height)</c> attribute from a Cabbage widget line
        /// and writes the values into the supplied <see cref="CsoundChannelController"/>.
        /// Does nothing if the attribute is absent or malformed.
        /// </summary>
        private static void ParseBounds(string line, CsoundChannelController controller)
        {
            if (!TryGetAttribute(line, "bounds(", out var boundsContent, StringComparison.OrdinalIgnoreCase))
                return;
            var tokens = boundsContent.Split(',');
            if (tokens.Length < 4) return;
            if (int.TryParse(tokens[0].Trim(), out var x))      controller.x      = x;
            if (int.TryParse(tokens[1].Trim(), out var y))      controller.y      = y;
            if (int.TryParse(tokens[2].Trim(), out var width))  controller.width  = width;
            if (int.TryParse(tokens[3].Trim(), out var height)) controller.height = height;
        }

        #endregion CSD_PARSE
    }
}
