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
using System.IO;
using System.Linq;
using Csound.Unity.Timelines;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// Imports one or more MIDI files into a note sequence. Each track becomes a part, and what was chosen
    /// for it is found again when the files are read another time.
    /// </summary>
    internal class MidiImportWindow : EditorWindow
    {
        /// <summary>A file of the list, with what reading it said.</summary>
        [Serializable]
        private class Source
        {
            public string path;
            public double lengthBeats;
            public string said;
            public bool failed;
        }

        [SerializeField] private List<Source> _sources = new List<Source>();
        [SerializeField] private CsoundUnityNoteSequence _draft;
        [SerializeField] private CsoundUnityNoteSequence _target;
        [SerializeField] private CsoundUnityScorePlayableClip _clip;
        [SerializeField] private CsoundUnity _csound;
        [SerializeField] private bool _addToTimeline = true;
        [SerializeField] private bool _trimStart = true;
        [SerializeField] private bool _keepEdited = true;
        [SerializeField] private Vector2 _scroll;

        private readonly NotePartsView _parts = new NotePartsView();

        [MenuItem("CsoundUnity/Import MIDI File...")]
        private static void OpenEmpty() => Open(null);

        [MenuItem("Assets/Create/CsoundUnity/Note Sequence from MIDI")]
        private static void OpenSelection() => Open(SelectedMidi());

        [MenuItem("Assets/Create/CsoundUnity/Note Sequence from MIDI", true)]
        private static bool CanOpenSelection() => SelectedMidi().Any();

        private static IEnumerable<string> SelectedMidi()
            => Selection.objects.Select(AssetDatabase.GetAssetPath).Where(IsMidi);

        private static bool IsMidi(string path)
            => path != null && (path.EndsWith(".mid", StringComparison.OrdinalIgnoreCase) ||
                                path.EndsWith(".midi", StringComparison.OrdinalIgnoreCase));

        [InitializeOnLoadMethod]
        private static void OfferOnMidiFiles() => Editor.finishedDefaultHeaderGUI += editor =>
        {
            // A locked inspector shows files that are not the selected ones.
            if (!IsMidi(AssetDatabase.GetAssetPath(editor.target))) return;
            if (GUILayout.Button("Import as Note Sequence...")) Open(editor.targets.Select(AssetDatabase.GetAssetPath).Where(IsMidi));
        };

        /// <summary>Opens the window.</summary>
        /// <param name="files">MIDI files to read at once, or null.</param>
        /// <param name="target">A sequence to import into, or null to make a new one.</param>
        /// <param name="clip">A clip that will play the sequence, or null.</param>
        public static void Open(IEnumerable<string> files, CsoundUnityNoteSequence target = null, CsoundUnityScorePlayableClip clip = null)
        {
            var window = GetWindow<MidiImportWindow>(true, "Import MIDI");
            window.minSize = new Vector2(400, 480);
            window._target = target;
            window._clip = clip;
            var paths = files?.ToArray() ?? new string[0];
            if (paths.Length == 0 && target != null) paths = Remembered.FilesOf(target).Where(File.Exists).ToArray();
            if (paths.Length > 0 || target != null) window.Clear();
            var csound = clip != null ? NoteClips.CsoundOf(NoteClips.Find(clip)) : null;
            if (csound != null) window._csound = csound;
            window.Add(paths);
        }

        private void OnEnable()
        {
            if (_csound == null) _csound = NoteSequenceGUI.OnlyCsoundInScene();
            NoteEdits.Changed += Repaint;
        }

        private void OnDisable() => NoteEdits.Changed -= Repaint;

        private void OnDestroy()
        {
            if (_draft != null) DestroyImmediate(_draft);
        }

        #region Files

        private void Clear()
        {
            _sources.Clear();
            if (_draft != null) DestroyImmediate(_draft);
            _draft = null;
        }

        private void Add(IEnumerable<string> files)
        {
            var added = files.Where(f => _sources.All(s => s.path != f)).Select(f => new Source { path = f }).ToArray();
            if (added.Length == 0) return;
            _sources.AddRange(added);
            ReadAll();
        }

        /// <summary>Reads every file again. What was chosen for a part stays with it.</summary>
        private void ReadAll()
        {
            NotePhrase phrase = null;
            foreach (var source in _sources)
            {
                try
                {
                    var warnings = new List<string>();
                    var read = ReadFile(source.path, warnings, _trimStart);
                    (source.failed, source.said, source.lengthBeats) = (false, string.Join(" ", warnings), read.lengthBeats);
                    if (phrase == null) phrase = read;
                    else Merge(phrase, read);
                }
                catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
                {
                    (source.failed, source.said, source.lengthBeats) = (true, $"Not read. {e.Message}", 0);
                }
            }

            var before = _draft != null ? _draft.phrase : _target != null ? _target.phrase : null;
            if (phrase != null)
            {
                Remembered.ApplyTo(phrase);
                if (before != null) KeepChoices(phrase, before);
                if (_csound != null) InstrumentNames.Assign(phrase, InstrumentNames.Of(_csound.csoundString));
            }
            if (_draft != null) DestroyImmediate(_draft);
            _draft = null;
            if (phrase == null) return;
            _draft = CreateInstance<CsoundUnityNoteSequence>();
            _draft.hideFlags = HideFlags.DontSave;
            _draft.phrase = phrase;
            Repaint();
        }

        /// <summary>Reads a file, and names its only part after it when the track has no name.</summary>
        internal static NotePhrase ReadFile(string path, List<string> warnings, bool trimStart)
        {
            var phrase = NotePhrase.FromMidi(File.ReadAllBytes(path), warnings);
            if (phrase.IsEmpty) throw new FormatException("It holds no notes.");
            var trimmed = trimStart ? phrase.TrimStart() : 0;
            if (trimmed > 0) warnings?.Add($"{(trimmed == 1 ? "1 empty bar" : $"{trimmed} empty bars")} taken away at the start.");
            var file = Path.GetFileNameWithoutExtension(path);
            foreach (var part in phrase.parts) part.importedFrom = $"{file}/{part.name}";
            if (phrase.parts.Count == 1 && phrase.parts[0].name.StartsWith("Channel ")) phrase.parts[0].name = file;
            return phrase;
        }

        /// <summary>Adds the parts of a phrase to another, which keeps its own metre and tempo.</summary>
        internal static void Merge(NotePhrase into, NotePhrase from)
        {
            foreach (var part in from.parts)
            {
                into.parts.Add(part);
                part.instrument = into.parts.Count.ToString();
            }
            into.lengthBeats = Math.Max(into.lengthBeats, from.lengthBeats);
        }

        private static NotePart SameAs(NotePart part, NotePhrase other)
            => other.parts.Find(p => !string.IsNullOrEmpty(p.importedFrom) && p.importedFrom == part.importedFrom) ??
               other.parts.Find(p => p.name == part.name);

        /// <summary>Gives each part the name, the instruments and the channels it had in an earlier reading.</summary>
        internal static void KeepChoices(NotePhrase phrase, NotePhrase before)
        {
            foreach (var part in phrase.parts)
            {
                var same = SameAs(part, before);
                if (same == null) continue;
                part.name = same.name;
                part.CopySettingsFrom(same);
            }
        }

        /// <summary>Puts back the notes and curves changed by hand, and the parts that were never in a file.</summary>
        internal static void KeepEdited(NotePhrase phrase, NotePhrase before)
        {
            foreach (var theirs in before.parts.Where(p => p.edited))
            {
                var mine = phrase.parts.Find(p => SameAs(p, before) == theirs);
                if (mine == null) phrase.parts.Add(theirs);
                else phrase.parts[phrase.parts.IndexOf(mine)] = theirs;
            }
        }

        #endregion Files

        #region Interface

        private void OnGUI()
        {
            EditorGUIUtility.labelWidth = 120;
            DrawFiles();
            if (_draft == null) return;

            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            _csound = (CsoundUnity)EditorGUILayout.ObjectField(new GUIContent("Csound",
                "The instance that will play the notes. Its instruments and channels fill the menus below."), _csound, typeof(CsoundUnity), true);
            if (EditorGUI.EndChangeCheck() && _csound != null)
            {
                InstrumentNames.Assign(_draft.phrase, InstrumentNames.Of(_csound.csoundString));
            }
            if (_csound == null)
            {
                EditorGUILayout.HelpBox("Choose the Csound instance that will play, and the instruments are matched by name.", MessageType.Info);
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scroll))
            {
                _scroll = scroll.scrollPosition;
                _parts.Draw(_draft, _csound);
            }
            DrawImport();
        }

        private void DrawFiles()
        {
            EditorGUILayout.LabelField("MIDI Files", EditorStyles.boldLabel);
            HandleDrop(new Rect(0, 0, position.width, position.height));
            if (_sources.Count == 0)
            {
                var area = GUILayoutUtility.GetRect(0, 72, GUILayout.ExpandWidth(true));
                GUI.Box(area, "Drop one or more .mid files here.\nTogether they become the parts of one sequence.", EditorStyles.helpBox);
            }

            Source removed = null;
            foreach (var source in _sources)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var name = Path.GetFileName(source.path);
                    EditorGUILayout.LabelField(new GUIContent(name, source.path), GUILayout.MinWidth(80), GUILayout.MaxWidth(170));
                    EditorGUILayout.LabelField(new GUIContent(source.failed ? source.said : $"{Bars(source.lengthBeats)}. {source.said}", source.said),
                        EditorStyles.miniLabel, GUILayout.MinWidth(80));
                    if (GUILayout.Button(new GUIContent("\u2715", $"Take {name} away."), EditorStyles.miniButton, GUILayout.Width(22))) removed = source;
                }
            }
            if (removed != null)
            {
                _sources.Remove(removed);
                ReadAll();
                GUIUtility.ExitGUI();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_sources.Count == 0 ? "Choose a File..." : "Add a File...", GUILayout.ExpandWidth(false)))
                {
                    var path = EditorUtility.OpenFilePanel("Import MIDI", string.Empty, "mid,midi");
                    if (!string.IsNullOrEmpty(path)) Add(new[] { path });
                    GUIUtility.ExitGUI();
                }
                if (_sources.Count == 0) return;
                var trim = EditorGUILayout.ToggleLeft(new GUIContent("Start every file on bar 1",
                    "Takes away the empty bars at the start of each file. Turn it off for files whose empty bars keep them in time with the others."), _trimStart);
                if (trim != _trimStart)
                {
                    _trimStart = trim;
                    ReadAll();
                    GUIUtility.ExitGUI();
                }
            }
            if (_draft != null) DrawLengths();
        }

        private string Bars(double beats)
            => $"{beats / Math.Max(1, _draft != null ? _draft.phrase.beatsPerBar : 4):0.##} bars";

        /// <summary>Asks how long the phrase is to be, when the files are not equally long.</summary>
        private void DrawLengths()
        {
            var lengths = _sources.Where(s => !s.failed).Select(s => s.lengthBeats).Distinct().OrderBy(l => l).ToArray();
            if (lengths.Length < 2) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Starts again after", "The files are not equally long. A shorter one stays silent " +
                    "until the phrase starts again, and what goes past the end is not played."));
                foreach (var length in lengths)
                {
                    var chosen = Math.Abs(_draft.phrase.lengthBeats - length) < 0.001;
                    if (GUILayout.Toggle(chosen, Bars(length), EditorStyles.miniButton) != chosen && !chosen) _draft.phrase.lengthBeats = length;
                }
            }
        }

        private void HandleDrop(Rect area)
        {
            var current = Event.current;
            if (current.type != EventType.DragUpdated && current.type != EventType.DragPerform) return;
            var files = DragAndDrop.paths.Where(IsMidi).ToArray();
            if (files.Length == 0 || !area.Contains(current.mousePosition)) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                Add(files);
            }
            current.Use();
        }

        private void DrawImport()
        {
            EditorGUILayout.LabelField("Import Into", EditorStyles.boldLabel);
            _target = (CsoundUnityNoteSequence)EditorGUILayout.ObjectField(new GUIContent("Sequence",
                "A sequence whose notes this import replaces. Empty makes a new asset."), _target, typeof(CsoundUnityNoteSequence), false);
            var edited = _target != null ? _target.Current.parts.Where(p => p.edited).Select(p => p.name).ToArray() : new string[0];
            if (edited.Length > 0)
            {
                _keepEdited = EditorGUILayout.ToggleLeft(new GUIContent($"Keep what was changed by hand: {string.Join(", ", edited)}",
                    "These parts keep the notes and curves they have in the sequence. Off, only what is in the files stays."), _keepEdited);
            }

            var timeline = TimelineEditor.inspectedAsset;
            var clip = NoteClips.Find(_clip);
            if (clip != null) EditorGUILayout.LabelField("Clip", $"{clip.displayName}, on {clip.GetParentTrack().name}");
            else if (timeline != null && _target == null)
            {
                _addToTimeline = EditorGUILayout.ToggleLeft(new GUIContent($"Add a track to {timeline.name}",
                    "Makes a Score track with a clip that plays the sequence, bound to the Csound instance above."), _addToTimeline);
            }

            if (!GUILayout.Button(_target != null ? $"Replace the Notes of {_target.name}" : "Import", GUILayout.Height(28))) return;
            var isNew = _target == null;
            var sequence = Save(edited.Length > 0 && _keepEdited);
            if (sequence != null)
            {
                Remembered.Keep(sequence, _sources.Where(s => !s.failed).Select(s => s.path));
                if (clip != null)
                {
                    Undo.RecordObject(clip.asset, "Import MIDI");
                    NoteClips.Assign(clip, sequence);
                    TimelineEditor.Refresh(RefreshReason.ContentsModified);
                }
                else if (isNew && _addToTimeline && timeline != null) TimelineEditor.selectedClip = NoteClips.AddTrack(timeline, sequence, _csound);
                EditorGUIUtility.PingObject(sequence);
                Close();
            }
            GUIUtility.ExitGUI();
        }

        private CsoundUnityNoteSequence Save(bool keepEdited)
        {
            var phrase = _draft.phrase.Clone();
            if (_target != null)
            {
                // It is kept by the number of the part, and the parts may come in another order.
                _target.solo.Clear();
                NoteEdits.Change(_target, "Import MIDI", p =>
                {
                    if (keepEdited) KeepEdited(phrase, p);
                    (p.parts, p.lengthBeats, p.beatsPerBar, p.sourceBpm) = (phrase.parts, phrase.lengthBeats, phrase.beatsPerBar, phrase.sourceBpm);
                });
                AssetDatabase.SaveAssetIfDirty(_target);
                return _target;
            }

            var path = EditorUtility.SaveFilePanelInProject("Save the note sequence",
                CommonName(_sources.Where(s => !s.failed).Select(s => Path.GetFileNameWithoutExtension(s.path)).ToArray()), "asset",
                "Where to keep the imported notes.");
            if (string.IsNullOrEmpty(path)) return null;
            var sequence = CreateInstance<CsoundUnityNoteSequence>();
            sequence.phrase = phrase;
            AssetDatabase.CreateAsset(sequence, path);
            AssetDatabase.SaveAssetIfDirty(sequence);
            return sequence;
        }

        /// <summary>What the names of the files start with, or a plain name when they have nothing in common.</summary>
        internal static string CommonName(string[] names)
        {
            var common = names[0];
            foreach (var name in names)
            {
                while (!name.StartsWith(common, StringComparison.OrdinalIgnoreCase)) common = common.Substring(0, common.Length - 1);
            }
            common = common.Trim(' ', '-', '_', '.');
            return common.Length >= 3 ? common : "Notes";
        }

        #endregion Interface

        /// <summary>What was chosen in earlier imports, kept per project and per user.</summary>
        internal static class Remembered
        {
            private const string Key = "CsoundUnity.MidiAssignments";
            private const int MaxEntries = 200;

            [Serializable]
            private class Store
            {
                public List<NotePart> parts = new List<NotePart>();
                public List<Import> imports = new List<Import>();
            }

            [Serializable]
            private class Import
            {
                public string sequence;
                public List<string> files;
            }

            private static Store Read()
            {
                try { return JsonUtility.FromJson<Store>(EditorUserSettings.GetConfigValue(Key) ?? "{}") ?? new Store(); }
                catch (ArgumentException) { return new Store(); }
            }

            private static string IdOf(CsoundUnityNoteSequence sequence) => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sequence));

            /// <summary>The files a sequence was imported from.</summary>
            public static IEnumerable<string> FilesOf(CsoundUnityNoteSequence sequence)
                => Read().imports.Find(i => i.sequence == IdOf(sequence))?.files ?? Enumerable.Empty<string>();

            public static void Keep(CsoundUnityNoteSequence sequence, IEnumerable<string> files)
            {
                var store = Read();
                foreach (var part in sequence.Current.parts)
                {
                    store.parts.RemoveAll(p => p.name == part.name);
                    var kept = JsonUtility.FromJson<NotePart>(JsonUtility.ToJson(part));
                    kept.notes.Clear();
                    foreach (var lane in kept.controls) lane.points.Clear();
                    store.parts.Add(kept);
                }
                store.imports.RemoveAll(i => i.sequence == IdOf(sequence));
                store.imports.Add(new Import { sequence = IdOf(sequence), files = files.ToList() });
                if (store.parts.Count > MaxEntries) store.parts.RemoveRange(0, store.parts.Count - MaxEntries);
                if (store.imports.Count > MaxEntries) store.imports.RemoveRange(0, store.imports.Count - MaxEntries);
                EditorUserSettings.SetConfigValue(Key, JsonUtility.ToJson(store));
            }

            public static void ApplyTo(NotePhrase phrase)
            {
                var store = Read();
                foreach (var part in phrase.parts)
                {
                    var known = store.parts.FindLast(p => p.name == part.name);
                    if (known != null) part.CopySettingsFrom(known);
                }
            }
        }
    }
}

#endif
