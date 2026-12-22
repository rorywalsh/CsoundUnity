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
    /// Every edit of a note sequence or of an adaptive music goes through here. Outside Play it changes the asset;
    /// during Play it changes a draft, which what is running follows and which stays, even across a restart of the
    /// Editor, until it is saved into the asset or thrown away.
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

        [Serializable]
        private class MusicDraft
        {
            public CsoundUnityAdaptiveMusic music;
            /// <summary>Lives in memory, and is made again from the text after a restart of the Editor.</summary>
            public CsoundUnityAdaptiveMusic copy;
            public string json;
        }

        [SerializeField] private List<Draft> _drafts = new List<Draft>();
        [SerializeField] private List<MusicDraft> _musicDrafts = new List<MusicDraft>();

        private readonly List<CsoundUnityNoteSequence> _linked = new List<CsoundUnityNoteSequence>();
        private readonly List<CsoundUnityAdaptiveMusic> _linkedMusic = new List<CsoundUnityAdaptiveMusic>();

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
            foreach (var draft in _musicDrafts.Where(d => d.copy != null)) draft.json = EditorJsonUtility.ToJson(draft.copy);
            if (_drafts.Count > 0 || _musicDrafts.Count > 0 || File.Exists(GetFilePath())) Save(true);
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
            LinkMusic();
        }

        private void LinkMusic()
        {
            _musicDrafts.RemoveAll(d => d.music == null || d.copy == null && string.IsNullOrEmpty(d.json));
            foreach (var music in _linkedMusic.Where(m => m != null)) music.draft = null;
            _linkedMusic.Clear();
            foreach (var draft in _musicDrafts)
            {
                if (draft.copy == null)
                {
                    draft.copy = CopyOf(draft.music);
                    EditorJsonUtility.FromJsonOverwrite(draft.json, draft.copy);
                }
                draft.music.draft = draft.copy;
                _linkedMusic.Add(draft.music);
            }
        }

        private static CsoundUnityAdaptiveMusic CopyOf(CsoundUnityAdaptiveMusic music)
        {
            var copy = Instantiate(music);
            copy.name = music.name;
            copy.hideFlags = HideFlags.HideAndDontSave;
            return copy;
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

        internal static bool HasDraft(CsoundUnityAdaptiveMusic music) => music != null && music.draft != null;

        /// <summary>Changes an adaptive music, or its draft, with an entry in the Undo menu.</summary>
        internal static void Change(CsoundUnityAdaptiveMusic music, string name, Action<CsoundUnityAdaptiveMusic> change)
        {
            if (Application.isPlaying && EditorUtility.IsPersistent(music) && !HasDraft(music))
            {
                Undo.RegisterCompleteObjectUndo(instance, name);
                instance._musicDrafts.Add(new MusicDraft { music = music, copy = CopyOf(music) });
                instance.LinkMusic();
            }
            var edited = music.Current;
            Undo.RegisterCompleteObjectUndo(edited, name);
            change(edited);
            if (edited == music) EditorUtility.SetDirty(music);
            Notify();
        }

        /// <summary>Writes the draft into the asset.</summary>
        internal static void SaveDraft(CsoundUnityAdaptiveMusic music)
        {
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { music, instance }, "Save the Music");
            var name = music.name;
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(music.draft), music);
            music.name = name;
            Forget(music);
            EditorUtility.SetDirty(music);
            AssetDatabase.SaveAssetIfDirty(music);
        }

        /// <summary>Throws the draft away and goes back to what the asset holds.</summary>
        internal static void RestoreAsset(CsoundUnityAdaptiveMusic music)
        {
            Undo.RegisterCompleteObjectUndo(instance, "Restore the Music");
            Forget(music);
        }

        private static void Forget(CsoundUnityAdaptiveMusic music)
        {
            instance._musicDrafts.RemoveAll(d => d.music == music);
            instance.LinkMusic();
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
            => DrawDraftBar(HasDraft(sequence), () => SaveDraft(sequence), () => RestoreAsset(sequence));

        /// <summary>Says that there is a draft, and offers to keep it or to go back.</summary>
        internal static void DrawDraftBar(CsoundUnityAdaptiveMusic music)
            => DrawDraftBar(HasDraft(music), () => SaveDraft(music), () => RestoreAsset(music));

        private static void DrawDraftBar(bool hasDraft, Action saveDraft, Action restoreAsset)
        {
            if (!hasDraft) return;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(EditorGUIUtility.IconContent("console.warnicon.sml"), GUILayout.ExpandWidth(false));
                EditorGUILayout.LabelField("Changed during Play, not saved yet.", EditorStyles.wordWrappedLabel, GUILayout.MinWidth(60));
                var save = GUILayout.Button(new GUIContent("Save to Asset", "Keep the changes: write them into the asset."), GUILayout.ExpandWidth(false));
                var restore = GUILayout.Button(new GUIContent("Restore", "Throw the changes away and go back to what the asset holds."), GUILayout.ExpandWidth(false));
                if (save) saveDraft();
                else if (restore) restoreAsset();
                if (save || restore) GUIUtility.ExitGUI();
            }
        }
    }
}

#endif
