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
using Csound.Unity.Timelines;
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// The list of parts, one row each: colour, name, instrument, mute and solo. The rest of a part opens
    /// under its row. The import window, the inspectors and the piano roll all draw this one.
    /// </summary>
    internal class NotePartsView
    {
        private const int Whole = CsoundUnityNoteSequence.WholePart;
        private const float RowHeight = 20, ButtonWidth = 22;

        private static readonly Color[] Colors =
        {
            new Color(0.36f, 0.72f, 0.95f), new Color(0.98f, 0.66f, 0.27f), new Color(0.48f, 0.82f, 0.44f),
            new Color(0.95f, 0.45f, 0.55f), new Color(0.68f, 0.56f, 0.95f), new Color(0.93f, 0.85f, 0.35f),
            new Color(0.32f, 0.82f, 0.74f), new Color(0.90f, 0.52f, 0.86f), new Color(0.70f, 0.80f, 0.36f),
            new Color(0.55f, 0.65f, 0.98f), new Color(0.88f, 0.60f, 0.48f), new Color(0.60f, 0.75f, 0.80f)
        };

        /// <summary>The colour a part has in the list, in the clip and in the piano roll.</summary>
        public static Color ColorOf(int part) => Colors[part % Colors.Length];

        private static readonly Dictionary<int, string> ControllerNames = new Dictionary<int, string>
        {
            { 1, "Modulation" }, { 2, "Breath" }, { 5, "Portamento" }, { 7, "Volume" }, { 10, "Pan" },
            { 11, "Expression" }, { 64, "Sustain" }, { 71, "Resonance" }, { 72, "Release" }, { 73, "Attack" },
            { 74, "Cutoff" }, { 91, "Reverb" }, { 93, "Chorus" }
        };

        public static IEnumerable<int> KnownControllers => ControllerNames.Keys;

        public static string ControllerName(int number)
            => ControllerNames.TryGetValue(number, out var known) ? $"{known} (CC{number})" : $"CC{number}";

        /// <summary>The part picked in the list, for a window that shows one at a time.</summary>
        public int Selected;

        private readonly HashSet<(int part, int midi)> _open = new HashSet<(int part, int midi)>();
        private readonly bool _selectable;

        private CsoundUnityNoteSequence _sequence;
        private List<string> _instruments = new List<string>();
        private List<CsoundChannelController> _channels = new List<CsoundChannelController>();
        private CsoundUnity _csound;
        private string _csd;

        /// <param name="selectable">Whether a click on a row picks it.</param>
        public NotePartsView(bool selectable = false) => _selectable = selectable;

        /// <summary>Draws the list and applies what is changed in it.</summary>
        /// <param name="sequence">The sequence the parts belong to.</param>
        /// <param name="csound">The instance whose instruments and channels the menus list, or null.</param>
        public void Draw(CsoundUnityNoteSequence sequence, CsoundUnity csound)
        {
            Show(sequence);
            ReadCsound(csound);

            var phrase = sequence.Current;
            // An inspector hangs the arrows of its foldouts in the margin, where the colours are here.
            var hierarchy = EditorGUIUtility.hierarchyMode;
            EditorGUIUtility.hierarchyMode = false;
            DrawHeader(phrase);
            for (var i = 0; i < phrase.parts.Count; i++) DrawPart(phrase, i);
            EditorGUIUtility.hierarchyMode = hierarchy;
        }

        /// <summary>Goes to a sequence, and keeps the picked part among those it has.</summary>
        /// <param name="sequence">The sequence the parts belong to.</param>
        public void Show(CsoundUnityNoteSequence sequence)
        {
            if (_sequence != sequence)
            {
                _sequence = sequence;
                _open.Clear();
                Selected = 0;
            }
            Selected = Mathf.Clamp(Selected, 0, Mathf.Max(0, sequence.Current.parts.Count - 1));
        }

        private void ReadCsound(CsoundUnity csound)
        {
            var csd = csound != null ? csound.csoundString : null;
            if (_csound == csound && ReferenceEquals(_csd, csd)) return;
            _csound = csound;
            _csd = csd;
            _instruments = InstrumentNames.Of(csd);
            _channels = csound == null || csound.channels == null
                ? new List<CsoundChannelController>()
                : csound.channels.Where(c => !string.IsNullOrEmpty(c.channel)).GroupBy(c => c.channel).Select(g => g.First()).ToList();
        }

        /// <summary>Applies a change made with a button or a menu, which may alter what is on screen.</summary>
        private void Apply(string name, Action<NotePhrase> change)
        {
            NoteEdits.Change(_sequence, name, change);
            GUIUtility.ExitGUI();
        }

        private void DrawHeader(NotePhrase phrase)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Parts", EditorStyles.boldLabel, GUILayout.MinWidth(40));
                if (EditorUtility.IsPersistent(_sequence) && GUILayout.Button(new GUIContent("Add Part", "Add an empty part, to write notes in the piano roll."),
                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Instrument"), false, () => Add(false));
                    menu.AddItem(new GUIContent("Drum Kit"), false, () => Add(true));
                    menu.ShowAsContext();
                }
            }

            var missing = InstrumentNames.Missing(phrase, _instruments);
            if (missing.Count == 0) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                var names = string.Join(", ", missing.Take(3)) + (missing.Count > 3 ? $" and {missing.Count - 3} more" : string.Empty);
                EditorGUILayout.LabelField(new GUIContent($" No instrument, so silent: {names}",
                        EditorGUIUtility.IconContent("console.warnicon.sml").image, string.Join("\n", missing)),
                    EditorStyles.miniLabel, GUILayout.MinWidth(60));
                if (missing.Any(name => InstrumentNames.Find(name, _instruments) != null) && GUILayout.Button(new GUIContent("Match by Name",
                            "Give each of them the instrument of the csd whose name is closest."),
                        EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                {
                    Apply("Match Instruments by Name", p => InstrumentNames.Assign(p, _instruments));
                }
            }
        }

        private void Add(bool drums)
        {
            NoteEdits.Change(_sequence, "Add Part", p =>
            {
                var part = new NotePart
                {
                    name = drums ? "Drums" : $"Part {p.parts.Count + 1}",
                    instrument = drums ? string.Empty : _instruments.FirstOrDefault() ?? "1",
                    edited = true
                };
                if (drums)
                {
                    foreach (var midi in new[] { 36, 38, 42, 46 }) part.sounds.Add(new DrumSound { midi = midi, name = DrumNames.Of(midi) });
                }
                p.parts.Add(part);
                if (drums) InstrumentNames.Assign(p, _instruments);
                Selected = p.parts.Count - 1;
            });
        }

        #region Rows

        private void DrawPart(NotePhrase phrase, int index)
        {
            var part = phrase.parts[index];
            var info = part.IsDrums ? $"{part.sounds.Count} sounds" : null;
            DrawRow((index, Whole), part.name, info, part.enabled, 0, part.instrument,
                (p, on) => p.parts[index].enabled = on, (p, value) => p.parts[index].instrument = value);
            if (!_open.Contains((index, Whole))) return;

            if (part.IsDrums)
            {
                foreach (var sound in part.sounds) DrawSound(part, index, sound);
            }
            DrawDetails(phrase, part, index);
        }

        private void DrawSound(NotePart part, int index, DrumSound sound)
        {
            var midi = sound.midi;
            DrawRow((index, midi), sound.name, null, part.enabled && sound.enabled, 1, part.InstrumentOf(midi),
                (p, on) => p.parts[index].SoundOf(midi).enabled = on, (p, value) => p.parts[index].SoundOf(midi).instrument = value);
            if (!_open.Contains((index, midi))) return;
            using (Indented(2))
            {
                TextRow("Name", sound.name, "Rename Sound", (p, value) => p.parts[index].SoundOf(midi).name = value);
                EditorGUILayout.LabelField("Key", $"{MusicUtils.MidiToNoteName(midi)} ({midi}), {part.notes.Count(n => n.midi == midi)} notes");
                PanRow(sound.pan, (p, value) => p.parts[index].SoundOf(midi).pan = value);
                if (GUILayout.Button(new GUIContent("Remove Sound", "Take this sound and its notes away."), EditorStyles.miniButton))
                {
                    _open.Remove((index, midi));
                    Apply("Remove Sound", p =>
                    {
                        var target = p.parts[index];
                        target.notes.RemoveAll(n => n.midi == midi);
                        target.sounds.RemoveAll(s => s.midi == midi);
                        target.edited = true;
                    });
                }
            }
        }

        private void DrawRow((int part, int midi) key, string name, string info, bool on, int indent, string instrument,
            Action<NotePhrase, bool> mute, Action<NotePhrase, string> setInstrument)
        {
            var row = EditorGUILayout.GetControlRect(false, RowHeight);
            row.xMin += indent * 14;
            var current = Event.current;
            var color = ColorOf(key.part);
            var picked = _selectable && key.midi == Whole && key.part == Selected;
            if (picked) EditorGUI.DrawRect(row, new Color(color.r, color.g, color.b, 0.38f));
            if (!on) color.a = 0.3f;
            EditorGUI.DrawRect(picked ? new Rect(row.x, row.y, 6, row.height) : new Rect(row.x, row.y + 2, 4, row.height - 4), color);

            var line = new Rect(row.x + 8, row.y + 1, row.width - 8, row.height - 2);
            var solo = new Rect(line.xMax - ButtonWidth, line.y, ButtonWidth, line.height);
            var muted = new Rect(solo.x - ButtonWidth, line.y, ButtonWidth, line.height);
            var field = new Rect(0, line.y, info != null ? 54 : Mathf.Clamp(line.width * 0.32f, 70, 180), line.height);
            field.x = muted.x - field.width - 4;
            var arrow = new Rect(line.x, line.y, 14, line.height);
            var label = new Rect(arrow.xMax, line.y, Mathf.Max(10, field.x - arrow.xMax - 4), line.height);

            var open = _open.Contains(key);
            if (EditorGUI.Foldout(arrow, open, GUIContent.none, false) != open)
            {
                // The part that is looked into is the one on the grid.
                if (_selectable && !open) Selected = key.part;
                if (!_open.Remove(key)) _open.Add(key);
                GUIUtility.ExitGUI();
            }

            using (new EditorGUI.DisabledScope(!on)) GUI.Label(label, new GUIContent(name, name), picked ? EditorStyles.boldLabel : EditorStyles.label);
            if (current.type == EventType.MouseDown && current.button == 0 && label.Contains(current.mousePosition))
            {
                if (_selectable) Selected = key.part;
                if ((!_selectable || key.midi != Whole) && !_open.Remove(key)) _open.Add(key);
                current.Use();
                GUIUtility.ExitGUI();
            }

            if (info != null) GUI.Label(field, info, EditorStyles.miniLabel);
            else InstrumentField(field, instrument, value => NoteEdits.Change(_sequence, "Choose Instrument", p => setInstrument(p, value)));

            if (ColoredToggle(muted, !IsOn(key), "M", "Mute", new Color(1f, 0.62f, 0.2f), EditorStyles.miniButtonLeft))
            {
                Apply(IsOn(key) ? "Mute" : "Unmute", p => mute(p, !IsOn(key)));
            }
            if (ColoredToggle(solo, _sequence.solo.Contains(key), "S", "Solo: hear only this. It is not saved with the music.",
                    new Color(1f, 0.9f, 0.25f), EditorStyles.miniButtonRight))
            {
                NoteEdits.ToggleSolo(_sequence, key.part, key.midi);
                GUIUtility.ExitGUI();
            }
        }

        private bool IsOn((int part, int midi) key)
        {
            var part = _sequence.Current.parts[key.part];
            return key.midi == Whole ? part.enabled : part.SoundOf(key.midi)?.enabled ?? true;
        }

        private static GUIStyle _lit;

        private static bool ColoredToggle(Rect rect, bool on, string text, string tooltip, Color color, GUIStyle style)
        {
            var clicked = GUI.Toggle(rect, on, new GUIContent(text, tooltip), style) != on;
            if (!on || Event.current.type != EventType.Repaint) return clicked;
            EditorGUI.DrawRect(new Rect(rect.x + 1, rect.y + 1, rect.width - 2, rect.height - 2), color);
            if (_lit == null)
            {
                _lit = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
                _lit.normal.textColor = _lit.hover.textColor = Color.black;
            }
            GUI.Label(rect, text, _lit);
            return clicked;
        }

        private void InstrumentField(Rect rect, string instrument, Action<string> set)
        {
            var missing = InstrumentNames.IsMissing(instrument, _instruments);
            var before = GUI.color;
            if (missing) GUI.color = new Color(1f, 0.85f, 0.4f);
            if (_instruments.Count == 0)
            {
                EditorGUI.BeginChangeCheck();
                var typed = EditorGUI.DelayedTextField(rect, instrument);
                if (EditorGUI.EndChangeCheck()) set(typed);
            }
            else
            {
                var text = string.IsNullOrWhiteSpace(instrument) ? "Choose..." : instrument;
                var tooltip = !missing ? "The Csound instrument that plays it."
                    : string.IsNullOrWhiteSpace(instrument) ? "It has no instrument yet, so it is silent." : $"The csd has no instrument {instrument}.";
                if (EditorGUI.DropdownButton(rect, new GUIContent(text, tooltip), FocusType.Keyboard, EditorStyles.popup))
                {
                    var menu = new GenericMenu();
                    foreach (var option in _instruments) menu.AddItem(new GUIContent(option), option == instrument, () => set(option));
                    menu.AddSeparator(string.Empty);
                    menu.AddItem(new GUIContent("None"), string.IsNullOrWhiteSpace(instrument), () => set(string.Empty));
                    menu.DropDown(rect);
                }
            }
            GUI.color = before;
        }

        #endregion Rows

        #region Details

        private static IDisposable Indented(int level) => new IndentScope(level);

        private sealed class IndentScope : IDisposable
        {
            private readonly EditorGUILayout.HorizontalScope _row = new EditorGUILayout.HorizontalScope();
            private readonly EditorGUILayout.VerticalScope _box;
            private readonly float _label = EditorGUIUtility.labelWidth;

            public IndentScope(int level)
            {
                GUILayout.Space(level * 14);
                _box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                EditorGUIUtility.labelWidth = Mathf.Min(_label, 110);
            }

            public void Dispose()
            {
                EditorGUIUtility.labelWidth = _label;
                _box.Dispose();
                _row.Dispose();
            }
        }

        private void DrawDetails(NotePhrase phrase, NotePart part, int index)
        {
            using (Indented(1))
            {
                TextRow("Name", part.name, "Rename Part", (p, value) => p.parts[index].name = value);

                EditorGUI.BeginChangeCheck();
                var order = (NotePFields)EditorGUILayout.EnumPopup(new GUIContent("P-fields",
                    "What the instrument reads after p1, p2 and p3, and in which order."), part.pFields);
                if (EditorGUI.EndChangeCheck()) Apply("Change P-fields", p => p.parts[index].pFields = order);
                if (part.pFields != NotePFields.HzVelocity && part.pFields != NotePFields.MidiNoteVelocity)
                {
                    PanRow(part.pan, (p, value) => p.parts[index].pan = value);
                }

                if (part.notes.Count > 0)
                {
                    var bar = phrase.beatsPerBar > 0 ? phrase.beatsPerBar : 4;
                    var starts = (int)Math.Floor((part.notes[0].start + NotePhrase.BarTolerance) / bar) + 1;
                    EditorGUI.BeginChangeCheck();
                    var moved = EditorGUILayout.DelayedIntField(new GUIContent("Starts at Bar",
                        "The bar of its first note. Change it to move the whole part, with its curves."), starts);
                    if (EditorGUI.EndChangeCheck() && moved >= 1 && moved != starts)
                    {
                        Apply("Move Part", p => { p.parts[index].Shift((moved - starts) * bar); p.parts[index].edited = true; });
                    }
                }

                for (var lane = 0; lane < part.controls.Count; lane++) DrawControl(part, index, lane);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(part.IsDrums
                                ? new GUIContent("Use One Instrument", "Play every key with the same instrument.")
                                : new GUIContent("Use as Drum Kit", "Give each key its own name and instrument."), EditorStyles.miniButtonLeft))
                    {
                        Apply("Change the Kind of Part", p =>
                        {
                            var target = p.parts[index];
                            if (target.IsDrums) target.sounds.Clear();
                            else
                            {
                                target.MakeDrums();
                                InstrumentNames.Assign(p, _instruments);
                            }
                        });
                    }
                    if (GUILayout.Button(new GUIContent("Remove Part", "Take this part and its notes away."), EditorStyles.miniButtonRight))
                    {
                        _open.Clear();
                        _sequence.solo.Clear();
                        Apply("Remove Part", p => p.parts.RemoveAt(index));
                    }
                }
            }
        }

        private void TextRow(string label, string value, string name, Action<NotePhrase, string> set)
        {
            EditorGUI.BeginChangeCheck();
            var typed = EditorGUILayout.DelayedTextField(label, value);
            if (EditorGUI.EndChangeCheck()) NoteEdits.Change(_sequence, name, p => set(p, typed));
        }

        private void PanRow(float value, Action<NotePhrase, float> set)
        {
            EditorGUI.BeginChangeCheck();
            var pan = EditorGUILayout.Slider(new GUIContent("Pan", "-1 left, 1 right."), value, -1f, 1f);
            if (EditorGUI.EndChangeCheck()) NoteEdits.Change(_sequence, "Pan", p => set(p, pan));
        }

        private void DrawControl(NotePart part, int index, int lane)
        {
            var control = part.controls[lane];
            void Set(Action<ControlLane> change) => NoteEdits.Change(_sequence, "Edit Control Curve", p => change(p.parts[index].controls[lane]));

            var name = ControllerName(control.controller);
            // Reading the file has already given the notes the length the pedal holds them for.
            var isPedal = control.controller == ControlLane.SustainPedal;
            var rect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent(name, isPedal
                ? "The notes already last as long as the pedal holds them. Choose a channel only to use the pedal for something else."
                : "The Csound channel this curve writes while the part plays."));
            if (_channels.Count == 0)
            {
                EditorGUI.BeginChangeCheck();
                var typed = EditorGUI.DelayedTextField(rect, control.channel);
                if (EditorGUI.EndChangeCheck()) Set(c => c.channel = typed);
            }
            else if (EditorGUI.DropdownButton(rect, new GUIContent(!string.IsNullOrEmpty(control.channel) ? control.channel : isPedal ? "In the note lengths" : "Not sent"),
                         FocusType.Keyboard, EditorStyles.popup))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Not sent"), string.IsNullOrEmpty(control.channel), () => Set(c => c.channel = string.Empty));
                menu.AddSeparator(string.Empty);
                var closest = InstrumentNames.Find(name, _channels.Select(c => c.channel).ToList());
                foreach (var channel in _channels.OrderBy(c => c.channel != closest))
                {
                    menu.AddItem(new GUIContent(NoteSequenceGUI.MenuText(channel.channel)), channel.channel == control.channel, () => Set(c =>
                    {
                        c.channel = channel.channel;
                        if (channel.max > channel.min) (c.min, c.max) = (channel.min, channel.max);
                    }));
                }
                menu.DropDown(rect);
            }
            if (string.IsNullOrEmpty(control.channel)) return;

            var line = EditorGUILayout.GetControlRect();
            line.xMin += 14;
            var third = line.width / 3;
            var label = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 28;
            EditorGUI.BeginChangeCheck();
            var min = EditorGUI.FloatField(new Rect(line.x, line.y, third - 4, line.height), new GUIContent("Min", "What the bottom of the curve becomes."), control.min);
            var max = EditorGUI.FloatField(new Rect(line.x + third, line.y, third - 4, line.height), new GUIContent("Max", "What the top of the curve becomes."), control.max);
            var smooth = GUI.Toggle(new Rect(line.x + third * 2, line.y, third, line.height), control.interpolate,
                new GUIContent("Smooth", "Move in a straight line between points instead of holding each value."));
            if (EditorGUI.EndChangeCheck()) Set(c => (c.min, c.max, c.interpolate) = (min, max, smooth));
            EditorGUIUtility.labelWidth = label;
        }

        #endregion Details
    }
}

#endif
