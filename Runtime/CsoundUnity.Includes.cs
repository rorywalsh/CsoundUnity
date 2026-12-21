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
    /// Serialized snapshot of a file referenced via <c>&#35;include</c> inside a CSD's
    /// <c>&lt;CsInstruments&gt;</c> section (typically a shared <c>.udo</c> file).
    /// Resolved in the Editor when the CSD is assigned or saved, then expanded in memory
    /// before compiling so builds on all platforms (including Android, iOS and WebGL)
    /// require no files on disk while the source CSD remains standard Csound CLI compatible.
    /// </summary>
    [Serializable]
    public struct IncludedCsoundFile
    {
        /// <summary>The literal path written in the <c>&#35;include</c> directive (trimmed, forward slashes).</summary>
        public string includePath;

        /// <summary>
        /// Path used by the Editor and <c>CsoundFileWatcher</c> to track edits
        /// without serializing machine-specific absolute paths into scenes or prefabs.
        /// Normally project-relative. Portable snapshots use paths relative to their CSD directory.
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
        /// Directory the CSD's own <c>#include</c> directives are resolved
        /// against: the folder holding the CSD, or "." for a portable snapshot. Serialized because a build has no CSD on disk
        /// and no AssetDatabase, and <see cref="BuildEffectiveCsdString"/> needs it to tell two
        /// included files that share the same directive text apart.
        /// </summary>
        [HideInInspector][SerializeField]
        private string _includeRootDir = string.Empty;

        /// <summary>
        /// Files resolved from <c>&#35;include</c> directives inside <c>&lt;CsInstruments&gt;</c>.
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
        /// The CSD text ready to pass to Csound: the stored one verbatim, with zero allocations,
        /// while no file was resolved from an <c>&#35;include</c>; otherwise a copy whose resolved
        /// directives inside <c>&lt;CsInstruments&gt;</c> are expanded in memory. A directive no
        /// resolved file answers for is left untouched, so runtime <c>INCDIR</c>/<c>CS_UDO_DIR</c>
        /// lookups continue to work unchanged.
        /// </summary>
        /// <returns>The CSD text to compile.</returns>
        public string BuildEffectiveCsdString()
        {
            if (string.IsNullOrEmpty(_csoundString)) return string.Empty;
            if (_includedFiles == null || _includedFiles.Count == 0) return _csoundString;

            var openMatch = s_instrumentsOpenRegex.Match(_csoundString);
            if (!openMatch.Success) return _csoundString;

            var closeMatch = s_instrumentsCloseRegex.Match(_csoundString, openMatch.Index + openMatch.Length);
            if (!closeMatch.Success) return _csoundString;

            var byPath = new Dictionary<string, IncludedCsoundFile>(StringComparer.OrdinalIgnoreCase);
            var byDirective = new Dictionary<string, IncludedCsoundFile>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < _includedFiles.Count; i++)
            {
                var entry = _includedFiles[i];
                if (string.IsNullOrWhiteSpace(entry.includePath)) continue;

                var key = NormalizeIncludeKey(entry.includePath);
                if (!byDirective.ContainsKey(key))
                    byDirective.Add(key, entry);

                var path = NormalizeIncludeKey(entry.projectRelativePath);
                if (path.Length > 0 && !byPath.ContainsKey(path))
                    byPath.Add(path, entry);
            }
            if (byDirective.Count == 0) return _csoundString;

            var orcStart = openMatch.Index + openMatch.Length;
            var orcBody = _csoundString.Substring(orcStart, closeMatch.Index - orcStart);
            var alreadyExpanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var expandedOrc = ExpandIncludesInText(
                orcBody, NormalizeIncludeKey(_includeRootDir), byPath, byDirective, alreadyExpanded, depth: 0);

            var sb = new StringBuilder(_csoundString.Length + expandedOrc.Length);
            sb.Append(_csoundString, 0, orcStart);
            sb.Append(expandedOrc);
            sb.Append(_csoundString, closeMatch.Index, _csoundString.Length - closeMatch.Index);
            return sb.ToString();
        }

        /// <summary>
        /// Expands the resolved <c>#include</c> directives of <paramref name="text"/>, whose own
        /// relative directives are resolved against <paramref name="baseDir"/>.
        /// </summary>
        private static string ExpandIncludesInText(
            string text,
            string baseDir,
            Dictionary<string, IncludedCsoundFile> byPath,
            Dictionary<string, IncludedCsoundFile> byDirective,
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
                        if (TryResolveIncludedFile(key, baseDir, byPath, byDirective, out var included))
                        {
                            var dedupKey = !string.IsNullOrEmpty(included.projectRelativePath)
                                ? included.projectRelativePath
                                : key;

                            if (alreadyExpanded.Add(dedupKey))
                            {
                                sb.Append("; --- begin include: ").Append(included.includePath).Append(" ---\n");
                                var nested = ExpandIncludesInText(
                                    included.content ?? string.Empty,
                                    DirectoryOf(NormalizeIncludeKey(included.projectRelativePath)),
                                    byPath, byDirective, alreadyExpanded, depth + 1);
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

        /// <summary>
        /// Picks the file a directive refers to. The path it resolves to from
        /// <paramref name="baseDir"/> comes first, so two included files whose directives read the
        /// same text, each included from its own folder, stay apart. The directive itself is the
        /// fallback, for a file Csound's own <c>INCDIR</c>/<c>CS_UDO_DIR</c> lookup found elsewhere
        /// and for entries serialized before <see cref="_includeRootDir"/> existed.
        /// </summary>
        private static bool TryResolveIncludedFile(
            string normalizedDirective,
            string baseDir,
            Dictionary<string, IncludedCsoundFile> byPath,
            Dictionary<string, IncludedCsoundFile> byDirective,
            out IncludedCsoundFile included)
        {
            included = default;
            if (string.IsNullOrEmpty(normalizedDirective)) return false;

            var candidate = CombineIncludePath(baseDir, normalizedDirective);
            if (candidate != null && byPath.TryGetValue(candidate, out included))
                return true;

            return byDirective.TryGetValue(normalizedDirective, out included);
        }

        /// <summary>
        /// Joins a normalized relative directive onto a normalized directory, collapsing <c>.</c>
        /// and <c>..</c> as text: the files are stored in the scene, so there is nothing on disk
        /// to canonicalize against in a build. Returns the directive itself when it is already
        /// rooted, and <c>null</c> when there is no directory to join it to.
        /// </summary>
        private static string CombineIncludePath(string baseDir, string normalizedDirective)
        {
            if (normalizedDirective.Length == 0) return null;
            if (normalizedDirective[0] == '/' ||
                (normalizedDirective.Length > 1 && normalizedDirective[1] == ':'))
                return normalizedDirective;
            if (string.IsNullOrEmpty(baseDir)) return null;

            var segments = baseDir == "." ? new List<string>() : new List<string>(baseDir.TrimEnd('/').Split('/'));
            var parts = normalizedDirective.Split('/');
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part.Length == 0 || part == ".") continue;
                if (part == "..")
                {
                    if (segments.Count > 0 && segments[segments.Count - 1] != "..")
                        segments.RemoveAt(segments.Count - 1);
                    else
                        segments.Add("..");
                    continue;
                }
                segments.Add(part);
            }
            return string.Join("/", segments);
        }

        /// <summary>The directory part of a normalized path, empty when it has none.</summary>
        private static string DirectoryOf(string normalizedPath)
        {
            if (string.IsNullOrEmpty(normalizedPath)) return string.Empty;
            var slash = normalizedPath.LastIndexOf('/');
            return slash <= 0 ? string.Empty : normalizedPath.Substring(0, slash);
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
            _includeRootDir = string.Empty;

            if (string.IsNullOrWhiteSpace(csdFullPath) || string.IsNullOrEmpty(csdText))
                return;

            var orcBody = OrchestraBody(csdText);
            if (orcBody.Length == 0) return;

            _includeRootDir = DirectoryOf(ToProjectRelativePath(CanonicalFullPath(csdFullPath)));

            var visitedFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var searchDirs = CollectIncludeSearchDirectories();

            CollectIncludesRecursive(csdFullPath, orcBody, searchDirs, visitedFullPaths, depth: 0);
        }

        /// <summary>
        /// Returns true if any resolved file in <see cref="_includedFiles"/> has changed on disk
        /// since the last <see cref="ResolveIncludesForFile"/> call, or if the csd or one of those
        /// files declares an <c>#include</c> that resolves to a file nothing has recorded yet
        /// (used by <c>CsoundFileWatcher</c> for startup catch-up sync).
        /// </summary>
        public bool HasStaleIncludedFiles() => HasStaleIncludedFiles(DirectoryOf(NormalizeIncludeKey(GetFilePath())));

        internal bool HasStaleIncludedFiles(string csdDirectory)
        {
            var recorded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_includedFiles != null)
            {
                for (var i = 0; i < _includedFiles.Count; i++)
                {
                    var inc = _includedFiles[i];
                    var fullPath = ResolveIncludeFullPath(inc.projectRelativePath, csdDirectory);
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
                    recorded.Add(fullPath);
                }
            }

            // In a build the recorded copies are all Csound gets, so a directive that resolves to a
            // file nobody recorded would arrive with nothing to open: a csd that has just gained an
            // #include, and one whose include was missing when it was resolved and is on disk now.
            return DeclaresUnrecordedInclude(recorded, csdDirectory);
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
        /// Whether the orchestra, or any file already recorded, declares an <c>#include</c> that
        /// resolves to a file on disk which is not in <paramref name="recorded"/>. A directive that
        /// cannot be located is left to Csound's own <c>INCDIR</c>/<c>CS_UDO_DIR</c> lookup at
        /// runtime, so there is nothing for the Editor to record and nothing stale about it.
        /// </summary>
        private bool DeclaresUnrecordedInclude(HashSet<string> recorded, string csdDirectory)
        {
            List<string> searchDirs = null;

            var orchestra = OrchestraBody(_csoundString);
            if (orchestra.Length > 0 &&
                DeclaresUnrecordedInclude(
                    orchestra, csdDirectory, recorded, ref searchDirs))
                return true;

            if (_includedFiles == null) return false;

            for (var i = 0; i < _includedFiles.Count; i++)
            {
                var inc = _includedFiles[i];
                var dir = DirectoryOf(ResolveIncludeFullPath(inc.projectRelativePath, csdDirectory));
                if (dir.Length == 0) continue;
                if (DeclaresUnrecordedInclude(inc.content, dir, recorded, ref searchDirs))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether <paramref name="text"/> declares an <c>#include</c>, outside a block comment,
        /// that resolves from <paramref name="currentDir"/> to a file not in
        /// <paramref name="recorded"/>.
        /// </summary>
        private bool DeclaresUnrecordedInclude(
            string text,
            string currentDir,
            HashSet<string> recorded,
            ref List<string> searchDirs)
        {
            if (string.IsNullOrEmpty(text)) return false;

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
                var located = TryLocateIncludeFile(directive, currentDir, searchDirs);
                if (!string.IsNullOrEmpty(located) && !recorded.Contains(CanonicalFullPath(located)))
                    return true;
            }

            return false;
        }

        // A portable snapshot travels with the CSD. Resolve it from the current asset even
        // when an older installation of the same sample still exists in the project.
        internal string ResolveIncludeFullPath(string storedPath, string csdDirectory)
        {
            if (_includeRootDir != ".") return ResolveProjectRelativeFullPath(storedPath);
            if (string.IsNullOrWhiteSpace(storedPath) || string.IsNullOrEmpty(csdDirectory)) return string.Empty;
            return ResolveProjectRelativeFullPath(csdDirectory + "/" + storedPath);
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

        /// <summary>
        /// Records every file the <c>#include</c> directives of <paramref name="text"/> resolve to,
        /// and walks into each one. A file is recorded once, under the canonical path it resolved
        /// to, so the same file reached through two different directives is stored a single time
        /// and two different files reached through the same directive text are both stored.
        /// </summary>
        private void CollectIncludesRecursive(
            string currentFilePath,
            string text,
            List<string> searchDirs,
            HashSet<string> visitedFullPaths,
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

                var canonicalFull = CanonicalFullPath(resolvedFull);
                if (!visitedFullPaths.Add(canonicalFull))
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

                CollectIncludesRecursive(canonicalFull, content, searchDirs, visitedFullPaths, depth + 1);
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

        private static string CanonicalFullPath(string path)
        {
            return Path.GetFullPath(path).Replace('\\', '/');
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
