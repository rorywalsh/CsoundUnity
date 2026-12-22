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
    /// Every edit of a note sequence goes through here. Outside Play it changes the asset; during Play it
    /// changes a draft, which the running clips follow and which stays, even across a restart of the Editor,
    /// until it is saved into the asset or thrown away.
    /// </summary>
    [FilePath("UserSettings/CsoundUnityNoteDrafts.asset", FilePathAttribute.Location.ProjectFolder)]
    internal class NoteEdits : ScriptableSingleton<NoteEdits>
    {
        [Serializable]
        private class Draft
        {
            public CsoundUnityNoteSequence sequence;
            public NotePhrase phrase;
        }

        [SerializeField] private List<Draft> _drafts = new List<Draft>();

        private readonly List<CsoundUnityNoteSequence> _linked = new List<CsoundUnityNoteSequence>();

        /// <summary>Raised after every edit, undo included.</summary>
        internal static event Action Changed;

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            Undo.undoRedoPerformed += FollowUndo;
            EditorApplication.playModeStateChanged += _ => { instance.Link(); Notify(); };
            EditorApplication.quitting += () => instance.Keep();
            AssemblyReloadEvents.beforeAssemblyReload += () => instance.Keep();
            // Entering Play the clips start before any delayed call. When the Editor opens it is too early to load the
            // sequences, and a draft that finds none would be dropped.
            if (EditorApplication.isPlayingOrWillChangePlaymode) instance.Link();
            else EditorApplication.delayCall += () => { instance.Link(); Notify(); };
        }

        /// <summary>Writes the drafts to disk. A project that never had one gets no file.</summary>
        private void Keep()
        {
            if (_drafts.Count > 0 || File.Exists(GetFilePath())) Save(true);
        }

        private static void FollowUndo()
        {
            instance.Link();
            if (Application.isPlaying)
            {
                // An undo does not say what it changed, so every running clip takes its copy again.
                foreach (var sequence in Resources.FindObjectsOfTypeAll<CsoundUnityNoteSequence>()) sequence.revision++;
            }
            Notify();
        }

        /// <summary>Hands each sequence its draft. The clips that play one that gets another take their copy again.</summary>
        private void Link()
        {
            _drafts.RemoveAll(d => d.sequence == null);
            foreach (var sequence in _linked.Where(s => s != null && _drafts.All(d => d.sequence != s))) Point(sequence, null);
            _linked.Clear();
            foreach (var draft in _drafts)
            {
                Point(draft.sequence, draft.phrase);
                _linked.Add(draft.sequence);
            }
        }

        private static void Point(CsoundUnityNoteSequence sequence, NotePhrase draft)
        {
            if (sequence.draft == draft) return;
            sequence.draft = draft;
            sequence.revision++;
        }

        private static void Notify()
        {
            Changed?.Invoke();
            if (TimelineEditor.inspectedAsset != null) TimelineEditor.Refresh(RefreshReason.WindowNeedsRedraw);
        }

        internal static bool HasDraft(CsoundUnityNoteSequence sequence) => sequence != null && sequence.draft != null;

        /// <summary>Changes a sequence, or its draft, with an entry in the Undo menu.</summary>
        internal static void Change(CsoundUnityNoteSequence sequence, string name, Action<NotePhrase> change)
        {
            var toDraft = HasDraft(sequence) || Application.isPlaying && EditorUtility.IsPersistent(sequence);
            if (toDraft)
            {
                Undo.RegisterCompleteObjectUndo(instance, name);
                var draft = instance._drafts.Find(d => d.sequence == sequence);
                if (draft == null)
                {
                    instance._drafts.Add(draft = new Draft { sequence = sequence, phrase = sequence.phrase.Clone() });
                    instance.Link();
                }
                change(draft.phrase);
            }
            else
            {
                Undo.RegisterCompleteObjectUndo(sequence, name);
                change(sequence.phrase);
                EditorUtility.SetDirty(sequence);
            }
            sequence.DropLostSolos();
            sequence.revision++;
            Notify();
        }

        /// <summary>Turns solo on or off. It is a way of listening, so it is not kept with the music.</summary>
        internal static void ToggleSolo(CsoundUnityNoteSequence sequence, int part, int midi = CsoundUnityNoteSequence.WholePart)
        {
            if (!sequence.solo.Remove((part, midi))) sequence.solo.Add((part, midi));
            sequence.revision++;
            Notify();
        }

        /// <summary>Writes the draft into the asset.</summary>
        internal static void SaveDraft(CsoundUnityNoteSequence sequence)
        {
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { sequence, instance }, "Save the Notes");
            sequence.phrase = sequence.draft.Clone();
            Forget(sequence);
            EditorUtility.SetDirty(sequence);
            AssetDatabase.SaveAssetIfDirty(sequence);
        }

        /// <summary>Throws the draft away and goes back to what the asset holds.</summary>
        internal static void RestoreAsset(CsoundUnityNoteSequence sequence)
        {
            Undo.RegisterCompleteObjectUndo(instance, "Restore the Notes");
            Forget(sequence);
        }

        private static void Forget(CsoundUnityNoteSequence sequence)
        {
            instance._drafts.RemoveAll(d => d.sequence == sequence);
            instance.Link();
            sequence.DropLostSolos();
            Notify();
        }

        /// <summary>Says that there is a draft, and offers to keep it or to go back.</summary>
        internal static void DrawDraftBar(CsoundUnityNoteSequence sequence)
        {
            if (!HasDraft(sequence)) return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(EditorGUIUtility.IconContent("console.warnicon.sml"), GUILayout.ExpandWidth(false));
                EditorGUILayout.LabelField("Changed during Play, not saved yet.", EditorStyles.wordWrappedLabel, GUILayout.MinWidth(60));
                var save = GUILayout.Button(new GUIContent("Save to Asset", "Keep the changes: write them into the asset."), GUILayout.ExpandWidth(false));
                var restore = GUILayout.Button(new GUIContent("Restore", "Throw the changes away and go back to what the asset holds."), GUILayout.ExpandWidth(false));
                if (save) SaveDraft(sequence);
                else if (restore) RestoreAsset(sequence);
                if (save || restore) GUIUtility.ExitGUI();
            }
        }
    }
}

#endif
