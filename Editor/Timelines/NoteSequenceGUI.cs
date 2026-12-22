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
using System.Linq;
using Csound.Unity.Timelines;
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>What the inspectors of a sequence and of a clip that plays one have in common.</summary>
    internal static class NoteSequenceGUI
    {
        /// <summary>The instance of the scene to read names from, when there is only one.</summary>
        public static CsoundUnity OnlyCsoundInScene()
        {
            var all = SceneObjectUtils.FindAll<CsoundUnity>();
            return all.Length == 1 ? all[0] : null;
        }

        /// <summary>A name as a menu has to be given it: a plain slash would open a submenu.</summary>
        public static string MenuText(string name) => name.Replace("/", "\u2215");

        /// <summary>One line that says what a phrase holds.</summary>
        public static string Summary(NotePhrase phrase)
        {
            var notes = phrase.parts.Sum(p => p.notes.Count);
            return $"{phrase.Bars:0.##} bars, {phrase.parts.Count} {(phrase.parts.Count == 1 ? "part" : "parts")}, {notes} notes. " +
                   $"Written at {phrase.sourceBpm:0.##} BPM.";
        }

        /// <summary>The two ways into the notes: writing them and importing them.</summary>
        public static void DrawButtons(CsoundUnityNoteSequence sequence, CsoundUnity csound)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Open Piano Roll", "See, write and change the notes and the control curves."), GUILayout.Height(26)))
                {
                    PianoRollWindow.Open(sequence, csound);
                }
                if (GUILayout.Button(new GUIContent("Import MIDI...", "Replace the notes with those of one or more MIDI files."), GUILayout.Height(26)))
                {
                    MidiImportWindow.Open(null, sequence);
                }
            }
        }

        /// <summary>Draws the length and the metre.</summary>
        public static void DrawPhrase(CsoundUnityNoteSequence sequence)
        {
            var phrase = sequence.Current;
            EditorGUILayout.LabelField("Phrase", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                var bars = EditorGUILayout.DelayedDoubleField(new GUIContent("Length in Bars",
                    "Where the phrase starts again. Notes past the end are kept and not played."), Math.Round(phrase.Bars, 3));
                if (EditorGUI.EndChangeCheck() && bars > 0)
                {
                    NoteEdits.Change(sequence, "Change the Length", p => p.lengthBeats = Math.Max(0.25, bars * p.beatsPerBar));
                }
                if (GUILayout.Button(new GUIContent("Fit to Notes", "As many whole bars as the parts that are not muted need."),
                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                {
                    NoteEdits.Change(sequence, "Fit the Length to the Notes", p => p.FitLength());
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUI.BeginChangeCheck();
            var perBar = EditorGUILayout.DelayedDoubleField(new GUIContent("Beats per Bar", "In quarter notes: 4 in 4/4, 3 in 3/4 and 6/8."), phrase.beatsPerBar);
            if (EditorGUI.EndChangeCheck() && perBar >= 0.25) NoteEdits.Change(sequence, "Change the Metre", p => p.beatsPerBar = perBar);
        }
    }

    /// <summary>Inspector of a note sequence asset.</summary>
    [CustomEditor(typeof(CsoundUnityNoteSequence))]
    internal class CsoundUnityNoteSequenceEditor : Editor
    {
        private readonly NotePartsView _parts = new NotePartsView();

        private void OnEnable() => NoteEdits.Changed += Repaint;
        private void OnDisable() => NoteEdits.Changed -= Repaint;

        /// <summary>Draws the parts instead of the raw list of notes, which can hold thousands.</summary>
        public override void OnInspectorGUI()
        {
            var sequence = (CsoundUnityNoteSequence)target;
            var csound = NoteSequenceGUI.OnlyCsoundInScene();
            NoteEdits.DrawDraftBar(sequence);
            NoteSequenceGUI.DrawButtons(sequence, csound);
            EditorGUILayout.LabelField(NoteSequenceGUI.Summary(sequence.Current), EditorStyles.wordWrappedMiniLabel);
            NoteSequenceGUI.DrawPhrase(sequence);
            EditorGUILayout.Space();
            _parts.Draw(sequence, csound);
        }
    }
}

#endif
