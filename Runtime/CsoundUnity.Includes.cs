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

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// Serialized snapshot of a file referenced via <c>#include</c> inside a CSD's
    /// <c>&lt;CsInstruments&gt;</c> section (typically a shared <c>.udo</c> file).
    /// Resolved in the Editor when the CSD is assigned or saved, then expanded in memory
    /// before compiling so builds on all platforms (including Android, iOS and WebGL)
    /// require no files on disk while the source CSD remains standard Csound CLI compatible.
    /// </summary>
    [Serializable]
    public struct IncludedCsoundFile
    {
        /// <summary>The literal path written in the <c>#include</c> directive (trimmed, forward slashes).</summary>
        public string includePath;

        /// <summary>
        /// Project-relative path used by the Editor and <c>CsoundFileWatcher</c> to track edits
        /// without serializing machine-specific absolute paths into scenes or prefabs.
        /// </summary>
        public string projectRelativePath;

        /// <summary>UTF-8 text of the included file.</summary>
        public string content;
    }

    public partial class CsoundUnity
    {
        #region INCLUDED_FILES

        [HideInInspector][SerializeField]
        private List<IncludedCsoundFile> _includedFiles = new List<IncludedCsoundFile>();

        /// <summary>
        /// Files resolved from <c>#include</c> directives inside <c>&lt;CsInstruments&gt;</c>.
        /// Read-only view used by the Editor inspector and <c>CsoundFileWatcher</c>.
        /// </summary>
        public IReadOnlyList<IncludedCsoundFile> IncludedFiles => _includedFiles;

        private static readonly Regex s_includeDirectiveRegex =
            new Regex(@"^\s*#include\s+[""']([^""']+)[""'](?:\s*(?:;.*|/\*.*)?)?$", RegexOptions.Compiled);

        private static readonly Regex s_instrumentsOpenRegex =
            new Regex(@"<CsInstruments\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex s_instrumentsCloseRegex =
            new Regex(@"</CsInstruments>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Returns the CSD text ready to pass to Csound: if <see cref="_includedFiles"/> is empty,
        /// returns <see cref="_csoundString"/> verbatim with zero allocations; otherwise expands
        /// resolved <c>#include</c> directives inside <c>&lt;CsInstruments&gt;</c> in memory.
        /// Any <c>#include</c> not present in <see cref="_includedFiles"/> is left untouched so
        /// runtime <c>INCDIR</c>/<c>CS_UDO_DIR</c> lookups continue to work unchanged.
        /// </summary>
        public string BuildEffectiveCsdString()
        {
            if (string.IsNullOrEmpty(_csoundString)) return string.Empty;
            if (_includedFiles == null || _includedFiles.Count == 0) return _csoundString;

            var openMatch = s_instrumentsOpenRegex.Match(_csoundString);
            if (!openMatch.Success) return _csoundString;

            var closeMatch = s_instrumentsCloseRegex.Match(_csoundString, openMatch.Index + openMatch.Length);
            if (!closeMatch.Success) return _csoundString;

            var lookup = new Dictionary<string, IncludedCsoundFile>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < _includedFiles.Count; i++)
            {
                var entry = _includedFiles[i];
                if (string.IsNullOrWhiteSpace(entry.includePath)) continue;
                var key = NormalizeIncludeKey(entry.includePath);
                if (!lookup.ContainsKey(key))
                    lookup.Add(key, entry);
            }
            if (lookup.Count == 0) return _csoundString;

            var orcStart = openMatch.Index + openMatch.Length;
            var orcBody = _csoundString.Substring(orcStart, closeMatch.Index - orcStart);
            var alreadyExpanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var expandedOrc = ExpandIncludesInText(orcBody, lookup, alreadyExpanded, depth: 0);

            var sb = new StringBuilder(_csoundString.Length + expandedOrc.Length);
            sb.Append(_csoundString, 0, orcStart);
            sb.Append(expandedOrc);
            sb.Append(_csoundString, closeMatch.Index, _csoundString.Length - closeMatch.Index);
            return sb.ToString();
        }

        private static string ExpandIncludesInText(
            string text,
            Dictionary<string, IncludedCsoundFile> lookup,
            HashSet<string> alreadyExpanded,
            int depth)
        {
            if (string.IsNullOrEmpty(text) || depth > 16) return text;

            var sb = new StringBuilder(text.Length + 256);
            var inBlockComment = false;
            var pos = 0;

            while (pos < text.Length)
            {
                var lineEnd = text.IndexOf('\n', pos);
                string rawLine;
                string lineBreak;
                if (lineEnd < 0)
                {
                    rawLine = text.Substring(pos);
                    lineBreak = string.Empty;
                    pos = text.Length;
                }
                else
                {
                    var hasCr = lineEnd > pos && text[lineEnd - 1] == '\r';
                    rawLine = hasCr ? text.Substring(pos, lineEnd - pos - 1) : text.Substring(pos, lineEnd - pos);
                    lineBreak = hasCr ? "\r\n" : "\n";
                    pos = lineEnd + 1;
                }

                var wasInBlockComment = inBlockComment;
                inBlockComment = UpdateBlockCommentState(rawLine, inBlockComment);

                if (!wasInBlockComment)
                {
                    var m = s_includeDirectiveRegex.Match(rawLine);
                    if (m.Success)
                    {
                        var key = NormalizeIncludeKey(m.Groups[1].Value);
                        if (lookup.TryGetValue(key, out var included))
                        {
                            var dedupKey = !string.IsNullOrEmpty(included.projectRelativePath)
                                ? included.projectRelativePath
                                : key;

                            if (alreadyExpanded.Add(dedupKey))
                            {
                                sb.Append("; --- begin include: ").Append(included.includePath).Append(" ---\n");
                                var nested = ExpandIncludesInText(included.content ?? string.Empty, lookup, alreadyExpanded, depth + 1);
                                sb.Append(nested);
                                if (nested.Length > 0 && nested[nested.Length - 1] != '\n')
                                    sb.Append('\n');
                                sb.Append("; --- end include: ").Append(included.includePath).Append(" ---").Append(lineBreak);
                            }
                            else
                            {
                                sb.Append("; --- already included: ").Append(included.includePath).Append(" ---").Append(lineBreak);
                            }
                            continue;
                        }
                    }
                }

                sb.Append(rawLine).Append(lineBreak);
            }

            return sb.ToString();
        }

        private static bool UpdateBlockCommentState(string line, bool inBlockComment)
        {
            var i = 0;
            var inString = false;
            while (i < line.Length)
            {
                if (inBlockComment)
                {
                    if (line[i] == '*' && i + 1 < line.Length && line[i + 1] == '/')
                    {
                        inBlockComment = false;
                        i += 2;
                        continue;
                    }
                    i++;
                    continue;
                }

                var c = line[i];
                if (c == '"' && (i == 0 || line[i - 1] != '\\'))
                {
                    inString = !inString;
                    i++;
                    continue;
                }
                if (!inString)
                {
                    if (c == ';') break;
                    if (c == '/' && i + 1 < line.Length && line[i + 1] == '/') break;
                    if (c == '/' && i + 1 < line.Length && line[i + 1] == '*')
                    {
                        inBlockComment = true;
                        i += 2;
                        continue;
                    }
                }
                i++;
            }
            return inBlockComment;
        }

        private static string NormalizeIncludeKey(string directivePath)
        {
            return (directivePath ?? string.Empty).Trim().Replace('\\', '/');
        }

#if UNITY_EDITOR
        /// <summary>
        /// Scans <paramref name="csdText"/> for <c>#include</c> directives inside
        /// <c>&lt;CsInstruments&gt;</c> and populates <see cref="_includedFiles"/> with their
        /// resolved contents. Supports nested includes and prevents circular inclusion.
        /// </summary>
        public void ResolveIncludesForFile(string csdFullPath, string csdText)
        {
            if (_includedFiles == null)
                _includedFiles = new List<IncludedCsoundFile>();
            else
                _includedFiles.Clear();

            if (string.IsNullOrWhiteSpace(csdFullPath) || string.IsNullOrEmpty(csdText))
                return;

            var orcBody = OrchestraBody(csdText);
            if (orcBody.Length == 0) return;

            var visitedFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var recordedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var searchDirs = CollectIncludeSearchDirectories();

            CollectIncludesRecursive(csdFullPath, orcBody, searchDirs, visitedFullPaths, recordedKeys, depth: 0);
        }

        /// <summary>
        /// Returns true if any resolved file in <see cref="_includedFiles"/> has changed on disk
        /// since the last <see cref="ResolveIncludesForFile"/> call, or if the orchestra declares an
        /// <c>#include</c> that resolves to a file while nothing is recorded yet (used by
        /// <c>CsoundFileWatcher</c> for startup catch-up sync).
        /// </summary>
        public bool HasStaleIncludedFiles()
        {
            // A csd that has just gained an #include has nothing recorded yet, and in a build the
            // directive would reach Csound unresolved, with no file to open.
            if (_includedFiles == null || _includedFiles.Count == 0)
                return OrchestraDeclaresResolvableInclude(_csoundString);

            for (var i = 0; i < _includedFiles.Count; i++)
            {
                var inc = _includedFiles[i];
                var fullPath = ResolveProjectRelativeFullPath(inc.projectRelativePath);
                if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
                    return true;

                try
                {
                    var diskText = File.ReadAllText(fullPath);
                    if (!string.Equals(diskText, inc.content, StringComparison.Ordinal))
                        return true;
                }
                catch (IOException)
                {
                    return false;
                }
            }
            return false;
        }

        /// <summary>
        /// The text between <c>&lt;CsInstruments&gt;</c> and <c>&lt;/CsInstruments&gt;</c>, or an
        /// empty string when <paramref name="csdText"/> has no orchestra section.
        /// </summary>
        private static string OrchestraBody(string csdText)
        {
            if (string.IsNullOrEmpty(csdText)) return string.Empty;

            var openMatch = s_instrumentsOpenRegex.Match(csdText);
            if (!openMatch.Success) return string.Empty;

            var start = openMatch.Index + openMatch.Length;
            var closeMatch = s_instrumentsCloseRegex.Match(csdText, start);
            if (!closeMatch.Success) return string.Empty;

            return csdText.Substring(start, closeMatch.Index - start);
        }

        /// <summary>
        /// Whether the orchestra of <paramref name="csdText"/> declares an <c>#include</c>, outside
        /// a block comment, that resolves to a file on disk. A directive that cannot be located is
        /// left to Csound's own <c>INCDIR</c>/<c>CS_UDO_DIR</c> lookup at runtime, so there is
        /// nothing for the Editor to record and nothing stale about an empty list.
        /// </summary>
        private bool OrchestraDeclaresResolvableInclude(string csdText)
        {
            var text = OrchestraBody(csdText);
            if (text.Length == 0) return false;

            var currentDir = Path.GetDirectoryName(GetFilePath()) ?? string.Empty;
            List<string> searchDirs = null;
            var pos = 0;
            var inBlockComment = false;

            while (pos < text.Length)
            {
                var lineEnd = text.IndexOf('\n', pos);
                string rawLine;
                if (lineEnd < 0)
                {
                    rawLine = text.Substring(pos);
                    pos = text.Length;
                }
                else
                {
                    var hasCr = lineEnd > pos && text[lineEnd - 1] == '\r';
                    rawLine = hasCr ? text.Substring(pos, lineEnd - pos - 1) : text.Substring(pos, lineEnd - pos);
                    pos = lineEnd + 1;
                }

                var wasInBlockComment = inBlockComment;
                inBlockComment = UpdateBlockCommentState(rawLine, inBlockComment);
                if (wasInBlockComment) continue;

                var m = s_includeDirectiveRegex.Match(rawLine);
                if (!m.Success) continue;

                var directive = NormalizeIncludeKey(m.Groups[1].Value);
                if (string.IsNullOrEmpty(directive)) continue;

                if (searchDirs == null) searchDirs = CollectIncludeSearchDirectories();
                if (!string.IsNullOrEmpty(TryLocateIncludeFile(directive, currentDir, searchDirs)))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Converts a stored <see cref="IncludedCsoundFile.projectRelativePath"/> back to a
        /// normalized full filesystem path on the current machine.
        /// </summary>
        public static string ResolveProjectRelativeFullPath(string projectRelativePath)
        {
            if (string.IsNullOrWhiteSpace(projectRelativePath)) return string.Empty;
            try
            {
                return Path.GetFullPath(projectRelativePath).Replace('\\', '/');
            }
            catch
            {
                return string.Empty;
            }
        }

        private void CollectIncludesRecursive(
            string currentFilePath,
            string text,
            List<string> searchDirs,
            HashSet<string> visitedFullPaths,
            HashSet<string> recordedKeys,
            int depth)
        {
            if (string.IsNullOrEmpty(text) || depth > 16) return;

            var currentDir = Path.GetDirectoryName(currentFilePath) ?? string.Empty;
            var inBlockComment = false;
            var pos = 0;

            while (pos < text.Length)
            {
                var lineEnd = text.IndexOf('\n', pos);
                string rawLine;
                if (lineEnd < 0)
                {
                    rawLine = text.Substring(pos);
                    pos = text.Length;
                }
                else
                {
                    var hasCr = lineEnd > pos && text[lineEnd - 1] == '\r';
                    rawLine = hasCr ? text.Substring(pos, lineEnd - pos - 1) : text.Substring(pos, lineEnd - pos);
                    pos = lineEnd + 1;
                }

                var wasInBlockComment = inBlockComment;
                inBlockComment = UpdateBlockCommentState(rawLine, inBlockComment);
                if (wasInBlockComment) continue;

                var m = s_includeDirectiveRegex.Match(rawLine);
                if (!m.Success) continue;

                var directive = NormalizeIncludeKey(m.Groups[1].Value);
                if (string.IsNullOrEmpty(directive)) continue;

                var resolvedFull = TryLocateIncludeFile(directive, currentDir, searchDirs);
                if (string.IsNullOrEmpty(resolvedFull))
                {
                    Debug.LogWarning($"[CsoundUnity] '{name}': could not resolve #include \"{directive}\" relative to '{currentFilePath}'. " +
                                     "Leaving the directive as-is for Csound's runtime INCDIR/CS_UDO_DIR lookup.");
                    continue;
                }

                var canonicalFull = Path.GetFullPath(resolvedFull).Replace('\\', '/');
                var isFirstVisit = visitedFullPaths.Add(canonicalFull);

                if (!recordedKeys.Add(directive))
                    continue;

                string content;
                try
                {
                    content = File.ReadAllText(canonicalFull);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[CsoundUnity] '{name}': failed to read included file '{canonicalFull}': {ex.Message}");
                    continue;
                }

                _includedFiles.Add(new IncludedCsoundFile
                {
                    includePath = directive,
                    projectRelativePath = ToProjectRelativePath(canonicalFull),
                    content = content
                });

                if (isFirstVisit)
                    CollectIncludesRecursive(canonicalFull, content, searchDirs, visitedFullPaths, recordedKeys, depth + 1);
            }
        }

        private List<string> CollectIncludeSearchDirectories()
        {
            var dirs = new List<string>();
            if (environmentSettings == null) return dirs;

            for (var i = 0; i < environmentSettings.Count; i++)
            {
                var env = environmentSettings[i];
                if (env == null) continue;
                if (env.type != EnvType.INCDIR && env.type != EnvType.CS_UDO_DIR) continue;
                var p = env.GetPath(runtime: false);
                if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
                    dirs.Add(p);
            }
            return dirs;
        }

        private static string TryLocateIncludeFile(string directive, string currentDir, List<string> searchDirs)
        {
            if (Path.IsPathRooted(directive) && File.Exists(directive))
                return directive;

            if (!string.IsNullOrEmpty(currentDir))
            {
                var candidate = Path.GetFullPath(Path.Combine(currentDir, directive));
                if (File.Exists(candidate))
                    return candidate;
            }

            for (var i = 0; i < searchDirs.Count; i++)
            {
                var candidate = Path.GetFullPath(Path.Combine(searchDirs[i], directive));
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private static string ToProjectRelativePath(string canonicalFullPath)
        {
            var projectRoot = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/');
            if (canonicalFullPath.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
                return canonicalFullPath.Substring(projectRoot.Length + 1);
            return canonicalFullPath;
        }
#endif

        #endregion INCLUDED_FILES
    }
}
