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

using System.IO;
using System.Linq;
using Csound.Unity.Timelines;
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

namespace Csound.Unity
{
    /// <summary>What the game would do, on buttons and sliders: tries the music in Play.</summary>
    internal class AdaptiveMusicPanel
    {
        private static readonly Color Playing = new Color(0.45f, 0.85f, 0.5f), Waiting = new Color(1f, 0.8f, 0.35f);

        /// <summary>The player of the scene that has this music.</summary>
        public static CsoundUnityAdaptiveMusicPlayer PlayerOf(CsoundUnityAdaptiveMusic music)
            => SceneObjectUtils.FindAll<CsoundUnityAdaptiveMusicPlayer>().Where(p => p.music == music).OrderByDescending(p => p.IsPlaying).FirstOrDefault();

        public void Draw(CsoundUnityAdaptiveMusicPlayer player)
        {
            var music = player.Music;
            if (music == null) return;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawState(player);
                DrawSections(player, music);
                foreach (var parameter in music.parameters)
                {
                    EditorGUI.BeginChangeCheck();
                    var value = EditorGUILayout.Slider(new GUIContent(parameter.name, "SetParameter"), player.GetParameter(parameter.name), parameter.min, parameter.max);
                    if (EditorGUI.EndChangeCheck()) player.SetParameter(parameter.name, value);
                }
                if (music.stingers.Count > 0)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PrefixLabel(new GUIContent("Stingers", "PlayStinger"));
                        foreach (var stinger in music.stingers)
                        {
                            if (GUILayout.Button(stinger.name, EditorStyles.miniButton)) player.PlayStinger(stinger.name);
                        }
                    }
                }
                DrawTracks(player, music);
            }
        }

        private static void DrawState(CsoundUnityAdaptiveMusicPlayer player)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var (bar, beat) = player.Logic.Position(player.Beat);
                var text = player.ActiveSection != null ? $"{player.ActiveSection}, bar {bar + 1}, beat {(int)beat + 1}" :
                    player.IsPlaying ? "Waiting for Csound, or fading out" : "Stopped";
                EditorGUILayout.LabelField(text, EditorStyles.boldLabel, GUILayout.MinWidth(60));
                if (GUILayout.Button(player.IsPlaying ? new GUIContent("Stop", "Stop at once.") : new GUIContent("Play", "Play from the first section."),
                        EditorStyles.miniButton, GUILayout.Width(50)))
                {
                    if (player.IsPlaying) player.Stop();
                    else player.Play();
                }
            }
        }

        private static void DrawSections(CsoundUnityAdaptiveMusicPlayer player, CsoundUnityAdaptiveMusic music)
        {
            var width = EditorGUIUtility.currentViewWidth - 40;
            var used = 0f;
            var style = GUI.skin.button;
            EditorGUILayout.BeginHorizontal();
            foreach (var section in music.sections)
            {
                var content = new GUIContent(section.name, "RequestSection");
                var needs = Mathf.Max(60, style.CalcSize(content).x + 6);
                if (used > 0 && used + needs > width)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    used = 0;
                }
                used += needs;
                var before = GUI.backgroundColor;
                if (section.name == player.ActiveSection) GUI.backgroundColor = Playing;
                else if (section.name == player.PendingSection) GUI.backgroundColor = Waiting;
                if (GUILayout.Button(content, GUILayout.MinWidth(needs), GUILayout.Height(24)))
                {
                    if (player.IsPlaying) player.RequestSection(section.name);
                    else player.Play(section.name);
                }
                GUI.backgroundColor = before;
            }
            EditorGUILayout.EndHorizontal();

            using (new EditorGUILayout.HorizontalScope())
            {
                var beats = player.BeatsToChange;
                EditorGUILayout.LabelField(beats < 0 ? "No change waiting." : player.Logic.Next == null ? $"The music ends in {beats:0.0} beats."
                    : $"{player.Logic.Next} in {beats:0.0} beats{(player.Logic.Next != player.PendingSection ? $", then {player.PendingSection}" : string.Empty)}.",
                    EditorStyles.miniLabel, GUILayout.MinWidth(60));
                using (new EditorGUI.DisabledScope(beats < 0 || !player.Logic.WasAsked))
                {
                    if (GUILayout.Button(new GUIContent("Cancel", "Stay in the section that plays."), EditorStyles.miniButton, GUILayout.Width(50)))
                    {
                        player.RequestSection(player.ActiveSection);
                    }
                }
            }
        }

        /// <summary>Which tracks are heard now, and what keeps the others silent.</summary>
        private static void DrawTracks(CsoundUnityAdaptiveMusicPlayer player, CsoundUnityAdaptiveMusic music)
        {
            var section = music.Section(player.ActiveSection);
            if (section == null) return;
            foreach (var layer in section.layers.Where(l => l.track != null))
            {
                Line(layer.track.name, layer, player.Logic.IsOpen(layer, player.Beat), 0);
                foreach (var part in layer.parts.Where(p => p.Follows))
                {
                    Line(part.part, part, player.Logic.IsOpen(layer, player.Beat) && player.Logic.IsOpen(part, player.Beat), 1);
                }
            }
        }

        private static void Line(string name, AdaptiveGate gate, bool heard, int indent)
        {
            var rect = EditorGUILayout.GetControlRect(false, 15);
            rect.xMin += indent * 14;
            EditorGUI.DrawRect(new Rect(rect.x + 2, rect.y + 4, 7, 7), heard ? Playing : new Color(0.5f, 0.5f, 0.5f, 0.4f));
            using (new EditorGUI.DisabledScope(!heard))
            {
                GUI.Label(new Rect(rect.x + 14, rect.y, rect.width - 14, rect.height),
                    gate.Follows ? $"{name}   {gate.parameter} {gate.min:0.##} to {gate.max:0.##}" : name, EditorStyles.miniLabel);
            }
        }
    }

    /// <summary>Inspector of the player: what it plays, what is wrong with the scene, the buttons to try it and the music itself.</summary>
    [CustomEditor(typeof(CsoundUnityAdaptiveMusicPlayer))]
    internal class CsoundUnityAdaptiveMusicPlayerEditor : Editor
    {
        private readonly AdaptiveMusicView _view = new AdaptiveMusicView();
        private readonly AdaptiveMusicPanel _panel = new AdaptiveMusicPanel();
        private bool _showEvents, _showMusic = true;

        private void OnEnable() => NoteEdits.Changed += Repaint;
        private void OnDisable() => NoteEdits.Changed -= Repaint;

        /// <summary>Draws the player and the music it holds.</summary>
        public override void OnInspectorGUI()
        {
            var player = (CsoundUnityAdaptiveMusicPlayer)target;
            serializedObject.Update();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.music)));
                if (player.music == null && GUILayout.Button(new GUIContent("New", "Make one from the Timeline of the scene, with a first section where every track plays."),
                        EditorStyles.miniButton, GUILayout.Width(44)))
                {
                    MakeMusic(player);
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.controller)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.csound)));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.playOnStart)));
            _showEvents = EditorGUILayout.Foldout(_showEvents, "Events", true);
            if (_showEvents)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.OnSectionChanged)));
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(player.OnStinger)));
            }
            serializedObject.ApplyModifiedProperties();

            AdaptiveMusicChecks.Draw(AdaptiveMusicChecks.Of(player));
            if (player.music == null) return;
            if (Application.isPlaying && player.isActiveAndEnabled) _panel.Draw(player);
            else EditorGUILayout.LabelField("In Play the sections, the parameters and the stingers can be tried here.", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space();
            _showMusic = EditorGUILayout.Foldout(_showMusic, player.music.name, true, EditorStyles.foldoutHeader);
            if (_showMusic) _view.Draw(player.music, player.csound != null ? player.csound : NoteSequenceGUI.OnlyCsoundInScene());
        }

        private static void MakeMusic(CsoundUnityAdaptiveMusicPlayer player)
        {
            var controller = AdaptiveMusicChecks.ControllerOf(player);
            var director = controller != null ? controller.ResolvedDirector : null;
            var timeline = director != null ? director.playableAsset as TimelineAsset : null;
            var folder = timeline != null ? Path.GetDirectoryName(AssetDatabase.GetAssetPath(timeline)) : "Assets";
            var path = EditorUtility.SaveFilePanelInProject("New Adaptive Music", timeline != null ? $"{timeline.name} Music" : "Adaptive Music", "asset",
                "Where to keep the music.", string.IsNullOrEmpty(folder) ? "Assets" : folder);
            if (string.IsNullOrEmpty(path)) return;

            var music = CreateInstance<CsoundUnityAdaptiveMusic>();
            music.timeline = timeline;
            var section = new AdaptiveSection { name = "Section 1" };
            section.layers.AddRange(AdaptiveMusicChecks.TracksOf(timeline).Select(t => new AdaptiveLayer { track = t }));
            music.sections.Add(section);
            AssetDatabase.CreateAsset(music, path);
            Undo.RecordObject(player, "New Adaptive Music");
            player.music = music;
            EditorUtility.SetDirty(player);
        }

        /// <summary>The panel follows the music.</summary>
        public override bool RequiresConstantRepaint() => Application.isPlaying;
    }
}

#endif
