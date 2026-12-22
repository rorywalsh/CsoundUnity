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
using System.Text;
using Csound.Unity.Timelines;
using Csound.Unity.Utilities;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Timeline;
using UnityEngine;

namespace Csound.Unity
{
    /// <summary>
    /// The piano roll of a note sequence: the parts on the left, the notes of the chosen one on the grid, and
    /// its velocities or one of its control curves below. While a clip plays the sequence, edits are heard as
    /// they are made and go to a draft, see <see cref="NoteEdits"/>.
    /// </summary>
    internal class PianoRollWindow : EditorWindow
    {
        private const float PartsWidth = 320, TitleHeight = 24, RulerHeight = 20, LaneBarHeight = 20, BarSize = 13, EdgeWidth = 6;
        private const float WidestBeat = 400, LowestRow = 6, HighestRow = 32;
        private const int Velocity = -1;
        private const double OneBar = -1;

        /// <summary>
        /// A pinch on a trackpad, as the macOS Editor sends it to a window: the change of scale is in delta.x. On
        /// Windows a pinch comes as the wheel with Ctrl.
        /// </summary>
        private const EventType Pinch = (EventType)1000;

        private static readonly (string name, double beats)[] Grids =
        {
            ("Off", 0), ("1 Bar", OneBar), ("1/4", 1), ("1/8", 0.5), ("1/16", 0.25), ("1/32", 0.125), ("1/8 Triplet", 1 / 3.0), ("1/16 Triplet", 1 / 6.0)
        };

        /// <summary>From a soft note to a loud one.</summary>
        private static readonly Color[] VelocityColors =
        {
            new Color(0.55f, 0.47f, 0.92f), new Color(0.35f, 0.66f, 0.96f), new Color(0.38f, 0.80f, 0.52f), new Color(0.95f, 0.80f, 0.32f), new Color(0.95f, 0.42f, 0.34f)
        };

        private enum Drag { None, Move, Resize, Marquee, Velocity, Point, Paint }

        [SerializeField] private CsoundUnityNoteSequence _sequence;
        [SerializeField] private CsoundUnity _csound;
        [SerializeField] private double _gridBeats = 0.25;
        [SerializeField] private bool _showParts = true, _draw, _fold, _follow = true, _hear = true;
        [SerializeField] private float _beatWidth = 32, _rowHeight = 12;
        [SerializeField] private Vector2 _scroll;
        [SerializeField] private int _controller = Velocity;

        private readonly NotePartsView _parts = new NotePartsView(true);
        private Vector2 _partsScroll;
        private HashSet<int> _selected = new HashSet<int>();
        /// <summary>The notes the selection counts by index, as they were after the last edit.</summary>
        private PhraseNote[] _counted = new PhraseNote[0];
        private int _countedParts;
        private bool _editing;
        private int _shownPart = -1;
        private bool _frameNext, _frameSelection;
        private double _cursor;

        private readonly List<int> _rows = new List<int>();
        private readonly int[] _rowOf = new int[128];

        private Drag _drag;
        private Vector2 _dragFrom, _dragTo;
        private bool _dragCopy;
        private int _writing = -1;
        private int _dragIndex;
        private double _dragBeats;
        private int _dragRows;
        private float _dragValue;
        /// <summary>The note pressed with Cmd or Ctrl, until the mouse moves enough to change its velocity.</summary>
        private int _pressed = -1;
        private bool _menuWaits;
        private readonly SortedDictionary<int, float> _painted = new SortedDictionary<int, float>();

        private static List<PhraseNote> _clipboard = new List<PhraseNote>();
        private static double _clipboardSpan;

        private NotePhrase Phrase => _sequence.Current;
        private NotePart Part => _sequence != null && _parts.Selected < Phrase.parts.Count ? Phrase.parts[_parts.Selected] : null;
        private ControlLane Lane => Part?.controls.Find(c => c.controller == _controller);
        private double Bar => Phrase.beatsPerBar > 0 ? Phrase.beatsPerBar : 4;
        private double Grid => _gridBeats == OneBar ? Bar : _gridBeats;
        /// <summary>The grid, or a sixteenth where something has to be a cell long with the grid off.</summary>
        private double Cell => Grid > 0 ? Grid : 0.25;
        private bool IsPlaying => Application.isPlaying && _sequence != null && _sequence.playingFrame >= 0 && Time.frameCount - _sequence.playingFrame <= 2;

        #region Opening

        [MenuItem("CsoundUnity/Piano Roll")]
        private static void OpenEmpty() => Open(null, null);

        /// <summary>Opens a sequence with a double click in the Project window.</summary>
        [OnOpenAsset]
#if UNITY_6000_3_OR_NEWER
        private static bool OpenAsset(EntityId id, int line) => OpenAsset(EditorUtility.EntityIdToObject(id));
#else
        private static bool OpenAsset(int id, int line) => OpenAsset(EditorUtility.InstanceIDToObject(id));
#endif

        private static bool OpenAsset(UnityEngine.Object asset)
        {
            if (!(asset is CsoundUnityNoteSequence sequence)) return false;
            Open(sequence, NoteSequenceGUI.OnlyCsoundInScene());
            return true;
        }

        /// <summary>Opens the window on a sequence.</summary>
        /// <param name="sequence">The sequence, or null to use the one that is selected.</param>
        /// <param name="csound">The instance that plays it, for its instruments and to hear the notes.</param>
        public static void Open(CsoundUnityNoteSequence sequence, CsoundUnity csound)
        {
            var window = GetWindow<PianoRollWindow>("Piano Roll");
            window.minSize = new Vector2(620, 320);
            if (sequence != null) window.Show(sequence, csound);
            else window.OnSelectionChange();
            window.Focus();
        }

        private void Show(CsoundUnityNoteSequence sequence, CsoundUnity csound)
        {
            if (csound != null) _csound = csound;
            if (_sequence == sequence) return;
            _sequence = sequence;
            _shownPart = -1;
            _cursor = 0;
            Repaint();
        }

        /// <summary>Follows the clip or the asset that is selected, like the clip view of a sequencer.</summary>
        private void OnSelectionChange()
        {
            if (Selection.activeObject is CsoundUnityNoteSequence sequence)
            {
                Show(sequence, NoteSequenceGUI.OnlyCsoundInScene());
                return;
            }
            var clip = TimelineEditor.selectedClip;
            var template = (clip?.asset as CsoundUnityScorePlayableClip)?.template;
            if (template != null && template.noteSequence != null && template.scoreInfo.mode == CsoundUnityScorePlayableBehaviour.ScoreMode.Notes)
            {
                Show(template.noteSequence, NoteClips.CsoundOf(clip));
            }
        }

        private void OnEnable()
        {
            wantsMouseMove = true;
            NoteEdits.Changed += FollowEdits;
            Undo.undoRedoPerformed += Deselect;
        }

        private void OnDisable()
        {
            NoteEdits.Changed -= FollowEdits;
            Undo.undoRedoPerformed -= Deselect;
        }

        /// <summary>Lets go of the selection when the notes were changed from outside the grid.</summary>
        private void FollowEdits()
        {
            if (!_editing && !AreCounted())
            {
                Deselect();
                // With a part more or less, another one has taken the place of the one on view.
                if (_sequence != null && Phrase.parts.Count != _countedParts) _shownPart = -1;
            }
            Count();
            Repaint();
        }

        private void Count()
        {
            _counted = Part != null ? Part.notes.ToArray() : new PhraseNote[0];
            _countedParts = _sequence != null ? Phrase.parts.Count : 0;
        }

        private bool AreCounted()
        {
            var notes = Part?.notes;
            if (notes == null || notes.Count != _counted.Length) return false;
            for (var i = 0; i < _counted.Length; i++)
            {
                if (notes[i].midi != _counted[i].midi || Math.Abs(notes[i].start - _counted[i].start) > 1e-6) return false;
            }
            return true;
        }

        private void Deselect()
        {
            _selected.Clear();
            _painted.Clear();
            _drag = Drag.None;
            Repaint();
        }

        private void Update()
        {
            if (IsPlaying) Repaint();
        }

        #endregion Opening

        #region Layout

        private void OnGUI()
        {
            if (_sequence != null) _parts.Show(_sequence);
            // Unity maximizes a window that leaves a pinch unused.
            if (Event.current.type == Pinch && Part == null) Event.current.Use();
            if (_stylesAreDark != Dark)
            {
                _stylesAreDark = Dark;
                _titleLabel = _aboutLabel = _emptyLabel = _aboutBeat = _noteLabel = null;
            }
            if (_sequence == null)
            {
                EditorGUILayout.HelpBox("Select a Timeline clip in Notes mode or a Note Sequence asset to see its notes here.", MessageType.Info);
                return;
            }
            DrawToolbar();
            NoteEdits.DrawDraftBar(_sequence);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (_showParts) DrawParts();
                var area = GUILayoutUtility.GetRect(0, 100000, 0, 100000);
                if (Event.current.type == EventType.Layout) return;
                if (_shownPart != _parts.Selected)
                {
                    _shownPart = _parts.Selected;
                    _selected.Clear();
                    _frameNext = true;
                    Count();
                }
                else if (Part != null && Part.notes.Count != _counted.Length) FollowEdits();
                BuildRows();
                if (Part != null) DrawRoll(area);
                else GUI.Label(new Rect(area.x + 16, area.y + 16, area.width - 32, 40), "Add a part on the left to start writing.", EditorStyles.wordWrappedLabel);
            }
        }

        private void DrawParts()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(PartsWidth)))
            {
                using (var scroll = new EditorGUILayout.ScrollViewScope(_partsScroll))
                {
                    _partsScroll = scroll.scrollPosition;
                    var label = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 110;
                    _parts.Draw(_sequence, _csound != null ? _csound : NoteSequenceGUI.OnlyCsoundInScene());
                    EditorGUILayout.Space();
                    NoteSequenceGUI.DrawPhrase(_sequence);
                    EditorGUIUtility.labelWidth = label;
                }
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                _showParts = GUILayout.Toggle(_showParts, new GUIContent("Parts", "Show the list of the parts."), EditorStyles.toolbarButton);
                GUILayout.Space(8);
                GUILayout.Label("Grid", EditorStyles.miniLabel);
                DrawGridMenu();
                _draw = GUILayout.Toggle(_draw, new GUIContent("Draw",
                    "Click on the grid to write a note, and drag to give it its length (B). A double click writes one with Draw off too."), EditorStyles.toolbarButton);
                using (new EditorGUI.DisabledScope(Part == null || Part.IsDrums))
                    _fold = GUILayout.Toggle(_fold, new GUIContent("Fold", "Show only the keys that are played."), EditorStyles.toolbarButton);
                _follow = GUILayout.Toggle(_follow, new GUIContent("Follow", "Keep the playhead in sight."), EditorStyles.toolbarButton);
                _hear = GUILayout.Toggle(_hear, new GUIContent("Hear Notes", "Play a note when it is clicked or written, during Play."), EditorStyles.toolbarButton);
                if (GUILayout.Button(new GUIContent("Show All", "Zoom to the whole phrase (A)."), EditorStyles.toolbarButton)) ZoomTo(false);
                GUILayout.FlexibleSpace();
                GUILayout.Label(Status(), EditorStyles.miniLabel, GUILayout.MinWidth(0));
                if (GUILayout.Button(new GUIContent("?", "Mouse and keyboard."), EditorStyles.toolbarButton, GUILayout.Width(22)))
                {
                    EditorUtility.DisplayDialog("Piano Roll", Help, "OK");
                }
            }
        }

        private void DrawGridMenu()
        {
            var current = Array.FindIndex(Grids, g => Math.Abs(g.beats - _gridBeats) < 1e-6);
            if (current < 0)
            {
                // A saved layout may hold a value that is not in the menu.
                current = Array.FindIndex(Grids, g => g.beats == 0.25);
                _gridBeats = 0.25;
            }
            var name = Grids[current].name;
            var rect = GUILayoutUtility.GetRect(90, 18, EditorStyles.toolbarPopup, GUILayout.Width(90));
            if (!EditorGUI.DropdownButton(rect, new GUIContent(name, "Where notes start and end when they are written or moved."), FocusType.Passive, EditorStyles.toolbarPopup)) return;
            var menu = new GenericMenu();
            for (var i = 0; i < Grids.Length; i++)
            {
                var (option, beats) = Grids[i];
                if (option == "1/4" || option == "1/8 Triplet") menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent(NoteSequenceGUI.MenuText(option)), i == current, () => _gridBeats = beats);
            }
            menu.DropDown(rect);
        }

        private const string Help =
            "WRITE\n" +
            "Double click: write a note, or delete the one under the mouse\n" +
            "Draw (B): a click is enough, and dragging sets the length\n\n" +
            "EDIT\n" +
            "Drag a note: move it. With Alt: move a copy\n" +
            "Drag its right edge: change its length\n" +
            "Cmd or Ctrl, and drag a note up or down: change its velocity\n" +
            "Hold Cmd or Ctrl once a drag has started: ignore the grid\n" +
            "Drag on the empty grid: select. With Shift: add to the selection\n" +
            "Arrows: move the selection. Shift+Up or Down: one octave\n" +
            "Q: put the selection on the grid\n" +
            "Delete, Copy, Cut, Paste, Duplicate and Select All work as usual\n\n" +
            "ZOOM\n" +
            "Pinch, Cmd or Ctrl with the wheel, + and -: time\n" +
            "Alt with the wheel: height of the keys\n" +
            "F or Z: zoom to the selection. A: show the whole phrase\n" +
            "Wheel: scroll. With Shift: sideways\n\n" +
            "BELOW THE GRID\n" +
            "Drag a velocity, or drag across several to draw them. With several notes selected, only those change.\n" +
            "On a control curve, double click adds or removes a point and dragging on the empty part draws.";

        private string Status()
        {
            if (IsPlaying) return Position(_sequence.playingBeat);
            if (!Application.isPlaying) return "Press Play to hear the notes";
            return "No clip is playing this";
        }

        /// <summary>A position as a sequencer writes it: bar, beat and sixteenth, from 1.</summary>
        private string Position(double beat)
        {
            var bar = Math.Floor(beat / Bar + 1e-6);
            var inBar = Math.Max(0, beat - bar * Bar);
            return $"{bar + 1:0}.{Math.Floor(inBar + 1e-6) + 1:0}.{Math.Floor((inBar - Math.Floor(inBar + 1e-6)) * 4 + 1e-6) + 1:0}";
        }

        #endregion Layout

        #region Geometry

        private float KeysWidth => Part != null && Part.IsDrums ? 110 : 48;
        private float X(double beat) => (float)(beat * _beatWidth - _scroll.x);
        private double Beat(float x) => (x + _scroll.x) / _beatWidth;
        private float Y(int row) => row * _rowHeight - _scroll.y;
        private int Row(float y) => Mathf.Clamp(Mathf.FloorToInt((y + _scroll.y) / _rowHeight), 0, Mathf.Max(0, _rows.Count - 1));
        private int RowOf(int midi) => _rowOf[Mathf.Clamp(midi, 0, 127)];

        private void BuildRows()
        {
            _rows.Clear();
            var part = Part;
            if (part == null) return;
            var some = part.IsDrums || _fold && part.notes.Count > 0;
            for (var midi = 127; midi >= 0; midi--)
            {
                if (!some || part.SoundOf(midi) != null || part.notes.Exists(n => n.midi == midi)) _rows.Add(midi);
            }
            for (var row = 0; row < _rows.Count; row++) _rowOf[_rows[row]] = row;
        }

        private Rect RectOf(PhraseNote note)
            // A drum hit is often shorter than what the mouse can grab.
            => new Rect(X(note.start), Y(RowOf(note.midi)) + 1, Mathf.Max(Part.IsDrums ? 6 : 3, (float)(note.length * _beatWidth) - 1), _rowHeight - 1);

        /// <summary>Has the next repaint show the selected notes, or the whole phrase when there are none.</summary>
        private void ZoomTo(bool selection)
        {
            _frameNext = true;
            _frameSelection = selection && _selected.Count > 0;
            Repaint();
        }

        private void Frame(Rect grid)
        {
            var part = Part;
            var notes = _frameSelection ? _selected.Select(i => part.notes[i]).ToList() : part.notes;
            double from = 0, to = Math.Max(1, Phrase.lengthBeats);
            if (_frameSelection)
            {
                (from, to) = (notes.Min(n => n.start), notes.Max(n => n.start + n.length));
                var margin = Math.Max(Cell, (to - from) * 0.05);
                (from, to) = (Math.Max(0, from - margin), to + margin);
            }
            _beatWidth = Mathf.Clamp(grid.width / (float)(to - from), NarrowestBeat(grid.width), _frameSelection ? WidestBeat : 200);
            _scroll.x = (float)(from * _beatWidth);

            var top = notes.Count > 0 ? notes.Min(n => RowOf(n.midi)) : _rows.Count > 100 ? RowOf(72) : 0;
            var bottom = notes.Count > 0 ? notes.Max(n => RowOf(n.midi)) : _rows.Count > 100 ? RowOf(48) : 0;
            var shown = !_frameSelection && (part.IsDrums || _fold) ? _rows.Count : bottom - top + 5;
            _rowHeight = Mathf.Clamp(grid.height / Mathf.Max(1, shown), 9, part.IsDrums ? 24 : 16);
            _scroll.y = (top + bottom + 1) * 0.5f * _rowHeight - grid.height * 0.5f;
            _frameNext = _frameSelection = false;
        }

        /// <summary>The width of a beat at which a long phrase still fits in the window.</summary>
        private float NarrowestBeat(float gridWidth) => Mathf.Clamp(gridWidth / (float)Math.Max(1, Phrase.lengthBeats), 0.1f, 4);

        /// <summary>Changes the width of a beat. What is at x stays there.</summary>
        private void ZoomTime(float beatWidth, float x, float gridWidth)
        {
            var beat = Beat(x);
            _beatWidth = Mathf.Clamp(beatWidth, NarrowestBeat(gridWidth), WidestBeat);
            _scroll.x = (float)(beat * _beatWidth) - x;
        }

        /// <summary>Changes the height of a key. What is at y stays there.</summary>
        private void ZoomKeys(float rowHeight, float y)
        {
            var row = (y + _scroll.y) / _rowHeight;
            _rowHeight = Mathf.Clamp(rowHeight, LowestRow, HighestRow);
            _scroll.y = row * _rowHeight - y;
        }

        #endregion Geometry

        #region Roll

        private void DrawRoll(Rect area)
        {
            var keys = KeysWidth;
            var laneHeight = Mathf.Clamp(area.height * 0.18f, 60, 160);
            var title = new Rect(area.x, area.y, area.width, TitleHeight);
            area.yMin = title.yMax;
            var grid = new Rect(area.x + keys, area.y + RulerHeight, area.width - keys - BarSize,
                Mathf.Max(20, area.height - RulerHeight - LaneBarHeight - laneHeight - BarSize));
            var laneBar = new Rect(area.x, grid.yMax, area.width, LaneBarHeight);
            var lane = new Rect(grid.x, laneBar.yMax, grid.width, laneHeight);
            if (_frameNext) Frame(grid);
            _beatWidth = Mathf.Max(_beatWidth, NarrowestBeat(grid.width));

            var width = (float)(Math.Max(Phrase.lengthBeats, Part.notes.Count > 0 ? Part.notes.Max(n => n.start + n.length) : 0) + Bar) * _beatWidth;
            var height = _rows.Count * _rowHeight;
            HandleZoom(area, grid);
            if (IsPlaying && _follow && _drag == Drag.None)
            {
                var x = X(_sequence.playingBeat);
                if (x < 0 || x > grid.width) _scroll.x = (float)(_sequence.playingBeat * _beatWidth) - grid.width * 0.05f;
            }
            _scroll.x = GUI.HorizontalScrollbar(new Rect(grid.x, lane.yMax, grid.width, BarSize), _scroll.x, grid.width, 0, Mathf.Max(grid.width, width));
            _scroll.y = GUI.VerticalScrollbar(new Rect(grid.xMax, grid.y, BarSize, grid.height), _scroll.y, grid.height, 0, Mathf.Max(grid.height, height));
            _scroll.x = Mathf.Clamp(_scroll.x, 0, Mathf.Max(0, width - grid.width));
            _scroll.y = Mathf.Clamp(_scroll.y, 0, Mathf.Max(0, height - grid.height));

            DrawTitle(title, grid);
            DrawLaneBar(laneBar);
            DrawKeys(new Rect(area.x, grid.y, keys, grid.height));
            HandleKeyboard(grid);
            HandleGrid(grid);
            HandleLane(lane);
            if (Event.current.type != EventType.Repaint) return;

            DrawRuler(new Rect(grid.x, area.y, grid.width, RulerHeight));
            GUI.BeginClip(grid);
            DrawGrid(new Rect(0, 0, grid.width, grid.height), true);
            DrawNotes(grid.size);
            if (Part.notes.Count == 0) GUI.Label(new Rect(0, 0, grid.width, grid.height), "Double click to write a note, or turn on Draw", EmptyLabel);
            GUI.EndClip();
            GUI.BeginClip(lane);
            DrawGrid(new Rect(0, 0, lane.width, lane.height), false);
            if (_controller == Velocity) DrawVelocities(lane.size);
            else DrawCurve(lane.size);
            GUI.EndClip();
            DrawPlayhead(new Rect(grid.x, area.y, grid.width, lane.yMax - area.y));
        }

        private static bool Dark => EditorGUIUtility.isProSkin;
        private static Color Shade(float dark, float light) => Dark ? new Color(dark, dark, dark) : new Color(light, light, light);

        /// <summary>
        /// The part whose notes are on the grid, in its own colour as in the list. Clicking it goes to another
        /// one, which is the way to do it with the list hidden.
        /// </summary>
        private void DrawTitle(Rect rect, Rect grid)
        {
            var part = Part;
            var color = NotePartsView.ColorOf(_parts.Selected);
            EditorGUI.DrawRect(rect, Color.Lerp(Shade(0.22f, 0.76f), color, 0.38f));
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 6, rect.height), color);

            var zoom = new Rect(rect.xMax - 236, rect.y, 232, rect.height);
            var hasZoom = rect.width > 400;
            var name = new GUIContent(part.name, "The part on the grid. Click to go to another one.");
            var about = part.IsDrums ? $"{part.sounds.Count} sounds" : string.IsNullOrWhiteSpace(part.instrument) ? "no instrument" : part.instrument;
            if (!part.enabled) about += ", muted";
            var button = new Rect(rect.x + 12, rect.y, (hasZoom ? zoom.x : rect.xMax) - rect.x - 16, rect.height);
            var nameWidth = Mathf.Min(TitleLabel.CalcSize(name).x, button.width - 20);
            if (GUI.Button(new Rect(button.x, button.y, nameWidth + 18, button.height), name, TitleLabel)) PartMenu().DropDown(button);
            if (Event.current.type == EventType.Repaint)
            {
                EditorStyles.foldout.Draw(new Rect(button.x + nameWidth + 2, button.y + 5, 14, 14), false, false, true, false);
                var rest = new Rect(button.x + nameWidth + 22, button.y + 1, button.width - nameWidth - 22, button.height);
                if (rest.width > 30) GUI.Label(rest, about, AboutLabel);
            }
            if (!hasZoom) return;

            GUI.Label(new Rect(zoom.x, zoom.y + 1, 32, zoom.height), new GUIContent("Time", "Zoom in time. Also with a pinch, or Cmd or Ctrl and the wheel."), AboutLabel);
            EditorGUI.BeginChangeCheck();
            var width = GUI.HorizontalSlider(new Rect(zoom.x + 34, zoom.y + 4, 76, 16), Mathf.Log(_beatWidth), Mathf.Log(NarrowestBeat(grid.width)), Mathf.Log(WidestBeat));
            if (EditorGUI.EndChangeCheck()) ZoomTime(Mathf.Exp(width), grid.width * 0.5f, grid.width);
            GUI.Label(new Rect(zoom.x + 122, zoom.y + 1, 32, zoom.height), new GUIContent("Keys", "Height of the keys. Also with Alt and the wheel."), AboutLabel);
            EditorGUI.BeginChangeCheck();
            var height = GUI.HorizontalSlider(new Rect(zoom.x + 154, zoom.y + 4, 76, 16), Mathf.Log(_rowHeight), Mathf.Log(LowestRow), Mathf.Log(HighestRow));
            if (EditorGUI.EndChangeCheck()) ZoomKeys(Mathf.Exp(height), grid.height * 0.5f);
        }

        private GenericMenu PartMenu()
        {
            var menu = new GenericMenu();
            for (var i = 0; i < Phrase.parts.Count; i++)
            {
                var index = i;
                menu.AddItem(new GUIContent(NoteSequenceGUI.MenuText($"{i + 1}. {Phrase.parts[i].name}")), i == _parts.Selected, () => _parts.Selected = index);
            }
            return menu;
        }

        /// <summary>The theme the styles were made for.</summary>
        private static bool _stylesAreDark;
        private static GUIStyle _titleLabel, _aboutLabel, _emptyLabel;
        private static GUIStyle TitleLabel => _titleLabel ??= OnColor(EditorStyles.boldLabel, 13);
        private static GUIStyle AboutLabel => _aboutLabel ??= OnColor(EditorStyles.label, 11);
        private static GUIStyle EmptyLabel => _emptyLabel ??= new GUIStyle(OnColor(EditorStyles.label, 13)) { alignment = TextAnchor.MiddleCenter, wordWrap = true };

        private static GUIStyle OnColor(GUIStyle from, int size)
        {
            var style = new GUIStyle(from) { fontSize = size, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            style.normal.textColor = style.hover.textColor = style.active.textColor = Shade(0.96f, 0.05f);
            return style;
        }

        private void DrawRuler(Rect rect)
        {
            EditorGUI.DrawRect(rect, Shade(0.2f, 0.78f));
            GUI.BeginClip(rect);
            var barWidth = (float)(Bar * _beatWidth);
            var every = Math.Max(1, Mathf.CeilToInt(34 / barWidth));
            for (var bar = Math.Max(0, (int)(Beat(0) / Bar)); X(bar * Bar) < rect.width; bar++)
            {
                if (bar % every != 0) continue;
                EditorGUI.DrawRect(new Rect(X(bar * Bar), 4, 1, rect.height), Shade(0.45f, 0.5f));
                GUI.Label(new Rect(X(bar * Bar) + 2, 1, 60, rect.height), (bar + 1).ToString(), EditorStyles.miniLabel);
                if (_beatWidth < 40) continue;
                for (var beat = 1; beat < Bar - 1e-6; beat++)
                {
                    var x = X(bar * Bar + beat);
                    EditorGUI.DrawRect(new Rect(x, 11, 1, rect.height), Shade(0.35f, 0.6f));
                    GUI.Label(new Rect(x + 2, 1, 60, rect.height), $"{bar + 1}.{beat + 1}", AboutBeat);
                }
            }
            GUI.EndClip();
        }

        private static GUIStyle _aboutBeat;
        private static GUIStyle AboutBeat
        {
            get
            {
                if (_aboutBeat != null) return _aboutBeat;
                _aboutBeat = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9 };
                _aboutBeat.normal.textColor = _aboutBeat.hover.textColor = Shade(0.55f, 0.35f);
                return _aboutBeat;
            }
        }

        private void DrawGrid(Rect rect, bool withRows)
        {
            EditorGUI.DrawRect(rect, Shade(0.17f, 0.86f));
            if (withRows)
            {
                for (var row = Row(0); row < _rows.Count && Y(row) < rect.height; row++)
                {
                    var black = Part.IsDrums ? row % 2 == 1 : IsBlack(_rows[row]);
                    if (black) EditorGUI.DrawRect(new Rect(0, Y(row), rect.width, _rowHeight), Shade(0.14f, 0.81f));
                    if (!Part.IsDrums && _rows[row] % 12 == 0) EditorGUI.DrawRect(new Rect(0, Y(row + 1) - 1, rect.width, 1), Shade(0.27f, 0.7f));
                }
            }

            var step = Grid > 0 ? Grid : 1;
            while (step * _beatWidth < 7) step = PianoRollEdits.Coarser(step, Bar);
            for (var i = (long)Math.Floor(Beat(0) / step); X(i * step) < rect.width; i++)
            {
                var beat = i * step;
                var onBar = Math.Abs(beat / Bar - Math.Round(beat / Bar)) < 1e-6;
                var onBeat = Math.Abs(beat - Math.Round(beat)) < 1e-6;
                EditorGUI.DrawRect(new Rect(X(beat), 0, 1, rect.height), onBar ? Shade(0.42f, 0.5f) : onBeat ? Shade(0.27f, 0.7f) : Shade(0.21f, 0.79f));
            }
            var end = X(Phrase.lengthBeats);
            if (end < rect.width) EditorGUI.DrawRect(new Rect(end, 0, rect.width - end, rect.height), new Color(0, 0, 0, Dark ? 0.35f : 0.18f));
            if (withRows) EditorGUI.DrawRect(new Rect(X(_cursor), 0, 1, rect.height), new Color(0.4f, 0.7f, 1f, 0.7f));
        }

        private static bool IsBlack(int midi)
        {
            var key = midi % 12;
            return key == 1 || key == 3 || key == 6 || key == 8 || key == 10;
        }

        private void DrawNotes(Vector2 size)
        {
            var part = Part;
            if (!part.IsDrums)
            {
                // The other parts show through, to write against their harmony.
                var ghost = new Color(0.5f, 0.5f, 0.5f, 0.25f);
                foreach (var other in Phrase.parts.Where(p => p != part && !p.IsDrums && p.enabled))
                {
                    foreach (var note in other.notes)
                    {
                        if (_rows[RowOf(note.midi) % _rows.Count] != note.midi) continue;
                        var rect = RectOf(note);
                        if (rect.xMax > 0 && rect.x < size.x) EditorGUI.DrawRect(rect, ghost);
                    }
                }
            }

            var moving = _drag == Drag.Move || _drag == Drag.Resize || _drag == Drag.Velocity;
            for (var i = 0; i < part.notes.Count; i++)
            {
                var selected = _selected.Contains(i);
                if (moving && selected)
                {
                    if (_dragCopy) DrawNote(part.notes[i], false, size);
                    DrawNote(Preview(part.notes[i]), true, size);
                }
                else DrawNote(part.notes[i], selected, size);
            }

            if (_drag == Drag.Velocity && _pressed < 0) DrawValue(Preview(part.notes[_dragIndex]), size);
            if (_drag != Drag.Marquee) return;
            var box = Marquee;
            EditorGUI.DrawRect(box, new Color(0.4f, 0.7f, 1f, 0.15f));
            Outline(box, new Color(0.4f, 0.7f, 1f, 0.9f));
        }

        private void DrawNote(PhraseNote note, bool selected, Vector2 size)
        {
            var rect = RectOf(note);
            if (rect.xMax < 0 || rect.x > size.x || rect.yMax < 0 || rect.y > size.y) return;
            var part = Part;
            var on = part.enabled && part.SoundOf(note.midi)?.enabled != false;
            var color = ColorOf(note.velocity);
            if (!on) color.a = 0.35f;
            EditorGUI.DrawRect(rect, color);
            Outline(rect, selected ? (Dark ? Color.white : Color.black) : new Color(0, 0, 0, 0.45f), selected && rect.width > 6 && rect.height > 7 ? 2 : 1);
            if (!part.IsDrums && _rowHeight >= 13 && rect.width > 30)
            {
                GUI.Label(new Rect(rect.x + 2, rect.y - 2, rect.width, rect.height + 4), MusicUtils.MidiToNoteName(note.midi), NoteLabel);
            }
        }

        /// <summary>Writes the velocity a note is getting next to it, from 1 to 127.</summary>
        private void DrawValue(PhraseNote note, Vector2 size)
        {
            var rect = RectOf(note);
            var y = rect.y >= 18 ? rect.y - 18 : rect.yMax + 2;
            var box = new Rect(Mathf.Clamp(rect.x, 0, Mathf.Max(0, size.x - 28)), y, 28, 16);
            EditorGUI.DrawRect(box, ColorOf(note.velocity));
            Outline(box, new Color(0, 0, 0, 0.6f));
            GUI.Label(new Rect(box.x + 3, box.y, box.width, box.height), Mathf.RoundToInt(note.velocity * 127).ToString(), NoteLabel);
        }

        private static GUIStyle _noteLabel;
        private static GUIStyle NoteLabel
        {
            get
            {
                if (_noteLabel != null) return _noteLabel;
                _noteLabel = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9, alignment = TextAnchor.MiddleLeft };
                _noteLabel.normal.textColor = _noteLabel.hover.textColor = new Color(0, 0, 0, 0.8f);
                return _noteLabel;
            }
        }

        private static Color ColorOf(float velocity)
        {
            var at = Mathf.Clamp01(velocity) * (VelocityColors.Length - 1);
            var below = Mathf.Min((int)at, VelocityColors.Length - 2);
            return Color.Lerp(VelocityColors[below], VelocityColors[below + 1], at - below);
        }

        private static void Outline(Rect rect, Color color, float width = 1)
        {
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, width), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, width, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - width, rect.y, width, rect.height), color);
        }

        private void DrawPlayhead(Rect rect)
        {
            if (!IsPlaying) return;
            var x = X(_sequence.playingBeat);
            if (x >= 0 && x <= rect.width) EditorGUI.DrawRect(new Rect(rect.x + x, rect.y, 2, rect.height), new Color(1f, 0.95f, 0.6f));
        }

        private void DrawKeys(Rect rect)
        {
            var part = Part;
            var current = Event.current;
            GUI.BeginClip(rect);
            if (current.type == EventType.Repaint)
            {
                for (var row = Row(0); row < _rows.Count && Y(row) < rect.height; row++)
                {
                    var midi = _rows[row];
                    var key = new Rect(0, Y(row), rect.width - 1, _rowHeight - 1);
                    if (part.IsDrums)
                    {
                        EditorGUI.DrawRect(key, Shade(row % 2 == 1 ? 0.2f : 0.23f, row % 2 == 1 ? 0.76f : 0.8f));
                        GUI.Label(new Rect(4, key.y - 1, key.width - 4, key.height + 2), part.SoundOf(midi)?.name ?? MusicUtils.MidiToNoteName(midi), EditorStyles.miniLabel);
                        continue;
                    }
                    EditorGUI.DrawRect(key, IsBlack(midi) ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.85f, 0.85f, 0.85f));
                    if ((midi % 12 == 0 || _fold) && _rowHeight >= 9)
                    {
                        var style = NoteLabel;
                        var before = style.normal.textColor;
                        if (IsBlack(midi)) style.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
                        GUI.Label(new Rect(4, key.y - 2, key.width - 4, key.height + 4), MusicUtils.MidiToNoteName(midi), style);
                        style.normal.textColor = before;
                    }
                }
            }
            else if (current.type == EventType.MouseDown && current.button == 0 && new Rect(0, 0, rect.width, rect.height).Contains(current.mousePosition))
            {
                Hear(new PhraseNote(0, 1, _rows[Row(current.mousePosition.y)]));
                current.Use();
            }
            GUI.EndClip();
        }

        #endregion Roll

        #region Lane

        private void DrawLaneBar(Rect rect)
        {
            EditorGUI.DrawRect(rect, Shade(0.24f, 0.75f));
            var popup = new Rect(rect.x + 2, rect.y + 2, 150, rect.height - 3);
            var lane = Lane;
            if (_controller != Velocity && lane == null) _controller = Velocity;
            if (EditorGUI.DropdownButton(popup, new GUIContent(_controller == Velocity ? "Velocity" : NotePartsView.ControllerName(_controller),
                    "What is shown below the notes."), FocusType.Passive, EditorStyles.miniPullDown))
            {
                LaneMenu().DropDown(popup);
            }

            var text = new Rect(popup.xMax + 8, rect.y + 1, rect.width - popup.width - 130, rect.height);
            if (lane == null) return;
            GUI.Label(text, string.IsNullOrEmpty(lane.channel)
                ? _controller == ControlLane.SustainPedal
                    ? "Already in the length of the notes."
                    : "Not sent: choose its channel in the details of the part."
                : $"to {lane.channel}, {lane.min:0.###} to {lane.max:0.###}", EditorStyles.miniLabel);
            if (GUI.Button(new Rect(rect.xMax - 116, rect.y + 2, 100, rect.height - 4), "Remove Curve", EditorStyles.miniButton))
            {
                var controller = _controller;
                Edit("Remove Control Curve", part => part.controls.RemoveAll(c => c.controller == controller));
                GUIUtility.ExitGUI();
            }
        }

        private GenericMenu LaneMenu()
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Velocity"), _controller == Velocity, () => _controller = Velocity);
            foreach (var control in Part.controls)
            {
                var number = control.controller;
                menu.AddItem(new GUIContent(NotePartsView.ControllerName(number)), _controller == number, () => _controller = number);
            }
            menu.AddSeparator(string.Empty);
            foreach (var number in NotePartsView.KnownControllers.Where(n => n != ControlLane.SustainPedal && Part.controls.All(c => c.controller != n)))
            {
                menu.AddItem(new GUIContent($"Add Curve/{NotePartsView.ControllerName(number)}"), false, () =>
                {
                    Edit("Add Control Curve", part => part.controls.Add(new ControlLane { controller = number, interpolate = true }));
                    _controller = number;
                });
            }
            return menu;
        }

        private static float ValueAt(float y, float height) => Mathf.Clamp01(1 - (y - 4) / Mathf.Max(1, height - 8));
        private static float YOf(float value, float height) => 4 + (1 - value) * (height - 8);

        private void DrawVelocities(Vector2 size)
        {
            var part = Part;
            var onlySelected = PaintsSelection;
            // The selected ones are drawn last, over the others of the same chord.
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < part.notes.Count; i++)
                {
                    var selected = _selected.Contains(i);
                    if (selected != (pass == 1)) continue;
                    var note = selected && (_drag == Drag.Velocity || _drag == Drag.Move) ? Preview(part.notes[i]) : part.notes[i];
                    var x = X(note.start);
                    if (x < -6 || x > size.x) continue;
                    var velocity = (selected || !onlySelected) && IsPainted(note, out var painted) ? painted : note.velocity;
                    var y = YOf(velocity, size.y);
                    var color = selected ? (Dark ? Color.white : Color.black) : ColorOf(velocity);
                    EditorGUI.DrawRect(new Rect(x, y, 2, size.y - y), color);
                    EditorGUI.DrawRect(new Rect(x - 2, y - 2, 6, 5), color);
                }
            }
            DrawStroke(size);
        }

        private bool IsPainted(PhraseNote note, out float value) => _painted.TryGetValue(Mathf.RoundToInt(X(note.start)), out value);

        /// <summary>Whether a stroke leaves the other notes alone: when several are selected and it crosses one of them.</summary>
        private bool PaintsSelection => _selected.Count > 1 && _selected.Any(i => IsPainted(Part.notes[i], out _));

        private void DrawStroke(Vector2 size)
        {
            if (_drag != Drag.Paint) return;
            foreach (var point in _painted) EditorGUI.DrawRect(new Rect(point.Key, YOf(point.Value, size.y) - 1, 1, 2), new Color(1f, 0.95f, 0.6f));
        }

        private void DrawCurve(Vector2 size)
        {
            var lane = Lane;
            if (lane == null) return;
            var color = NotePartsView.ColorOf(_parts.Selected);
            for (var i = 0; i < lane.points.Count; i++)
            {
                var point = i == _dragIndex && _drag == Drag.Point ? DraggedPoint(lane) : lane.points[i];
                var x = X(point.beat);
                var y = YOf(point.value, size.y);
                var hasNext = i + 1 < lane.points.Count;
                var next = !hasNext ? default : i + 1 == _dragIndex && _drag == Drag.Point ? DraggedPoint(lane) : lane.points[i + 1];
                var nextX = hasNext ? X(next.beat) : X(Phrase.lengthBeats);
                if (nextX >= 0 && x <= size.x)
                {
                    if (lane.interpolate && hasNext)
                    {
                        Handles.color = color;
                        Handles.DrawAAPolyLine(2.5f, new Vector3(x, y), new Vector3(nextX, YOf(next.value, size.y)));
                    }
                    else
                    {
                        EditorGUI.DrawRect(new Rect(x, y - 1, Mathf.Max(1, nextX - x), 2), color);
                        if (hasNext)
                        {
                            var nextY = YOf(next.value, size.y);
                            EditorGUI.DrawRect(new Rect(nextX, Mathf.Min(y, nextY), 1, Mathf.Abs(nextY - y)), color);
                        }
                    }
                    if (HasHandle(lane, i)) EditorGUI.DrawRect(new Rect(x - 3, y - 3, 6, 6), Dark ? Color.white : Color.black);
                }
            }
            DrawStroke(size);
        }

        /// <summary>
        /// Whether a point can be grabbed. A curve recorded from a knob has hundreds of them, closer than the
        /// mouse can tell apart: those are drawn over, until zooming in sets them apart.
        /// </summary>
        private bool HasHandle(ControlLane lane, int index)
        {
            var beat = lane.points[index].beat;
            return (index == 0 || (beat - lane.points[index - 1].beat) * _beatWidth >= 9) &&
                   (index + 1 >= lane.points.Count || (lane.points[index + 1].beat - beat) * _beatWidth >= 9);
        }

        private ControlPoint DraggedPoint(ControlLane lane)
        {
            var from = _dragIndex > 0 ? lane.points[_dragIndex - 1].beat : 0;
            var to = _dragIndex + 1 < lane.points.Count ? lane.points[_dragIndex + 1].beat : Phrase.lengthBeats;
            return new ControlPoint { beat = Math.Max(from, Math.Min(to, _dragBeats)), value = _dragValue };
        }

        private void HandleLane(Rect rect)
        {
            var current = Event.current;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            var mouse = current.mousePosition - rect.position;
            switch (current.GetTypeForControl(id))
            {
                case EventType.MouseDown when current.button == 0 && rect.Contains(current.mousePosition):
                    GUIUtility.hotControl = id;
                    GUIUtility.keyboardControl = 0;
                    _dragFrom = _dragTo = mouse;
                    _painted.Clear();
                    if (_controller == Velocity) StartVelocity(mouse, rect.height);
                    else StartPoint(mouse, rect.height, current.clickCount == 2);
                    current.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    if (_drag == Drag.Velocity) _dragValue = ValueAt(mouse.y, rect.height) - Part.notes[_dragIndex].velocity;
                    else if (_drag == Drag.Point)
                    {
                        _dragBeats = Free(current) ? Beat(mouse.x) : PianoRollEdits.Snap(Beat(mouse.x), Grid);
                        _dragValue = ValueAt(mouse.y, rect.height);
                    }
                    else if (_drag == Drag.Paint) Paint(_dragTo, mouse, rect.size);
                    _dragTo = mouse;
                    current.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    EndLane();
                    current.Use();
                    break;
            }
        }

        private void StartVelocity(Vector2 mouse, float height)
        {
            var part = Part;
            var best = -1;
            var nearest = float.MaxValue;
            for (var i = 0; i < part.notes.Count; i++)
            {
                if (Mathf.Abs(X(part.notes[i].start) + 1 - mouse.x) > 5) continue;
                // Within a chord the selected note comes first, then the closest value.
                var distance = Mathf.Abs(YOf(part.notes[i].velocity, height) - mouse.y) + (_selected.Contains(i) ? 0 : 1000);
                if (distance >= nearest) continue;
                nearest = distance;
                best = i;
            }
            _drag = best < 0 ? Drag.Paint : Drag.Velocity;
            _dragIndex = best;
            _dragValue = 0;
            _dragCopy = false;
            if (best >= 0 && !_selected.Contains(best)) _selected = new HashSet<int> { best };
        }

        private void StartPoint(Vector2 mouse, float height, bool twice)
        {
            var lane = Lane;
            if (lane == null) return;
            var hit = lane.points.FindIndex(p => Mathf.Abs(X(p.beat) - mouse.x) <= 5 && Mathf.Abs(YOf(p.value, height) - mouse.y) <= 6);
            if (hit >= 0 && !HasHandle(lane, hit)) hit = -1;
            if (!twice)
            {
                _drag = hit < 0 ? Drag.Paint : Drag.Point;
                _dragIndex = hit;
                if (hit >= 0) (_dragBeats, _dragValue) = (lane.points[hit].beat, lane.points[hit].value);
                return;
            }
            _drag = Drag.None;
            if (hit >= 0) EditLane("Delete a Point", l => l.points.RemoveAt(hit));
            else
            {
                var beat = Math.Max(0, Math.Min(Phrase.lengthBeats, PianoRollEdits.Snap(Beat(mouse.x), Grid)));
                EditLane("Add a Point", l => PianoRollEdits.Draw(l, new[] { new ControlPoint { beat = beat, value = ValueAt(mouse.y, height) } }));
            }
        }

        /// <summary>Fills every pixel between two positions of the mouse.</summary>
        private void Paint(Vector2 from, Vector2 to, Vector2 size)
        {
            int first = Mathf.RoundToInt(from.x), last = Mathf.RoundToInt(to.x);
            var step = last >= first ? 1 : -1;
            for (var x = first; ; x += step)
            {
                var y = first == last ? to.y : Mathf.Lerp(from.y, to.y, (x - first) / (float)(last - first));
                if (x >= 0 && x <= size.x) _painted[x] = ValueAt(y, size.y);
                if (x == last) return;
            }
        }

        private void EndLane()
        {
            var drag = _drag;
            _drag = Drag.None;
            switch (drag)
            {
                case Drag.Velocity when _dragValue != 0:
                    EditNotes("Change Velocity", part => PianoRollEdits.Transform(part, _selected, Preview(drag)));
                    break;
                case Drag.Point when Lane != null:
                    var moved = DraggedPoint(Lane);
                    if (moved.beat != Lane.points[_dragIndex].beat || moved.value != Lane.points[_dragIndex].value)
                    {
                        EditLane("Move a Point", l => l.points[_dragIndex] = moved);
                    }
                    break;
                case Drag.Paint when _painted.Count > 3 && _controller == Velocity:
                    var kept = _selected;
                    var onlySelected = PaintsSelection;
                    EditNotes("Draw Velocities", part =>
                    {
                        for (var i = 0; i < part.notes.Count; i++)
                        {
                            if ((!onlySelected || kept.Contains(i)) && IsPainted(part.notes[i], out var value))
                            {
                                part.notes[i] = PianoRollEdits.WithVelocity(part.notes[i], value);
                            }
                        }
                        return kept;
                    });
                    break;
                case Drag.Paint when _painted.Count > 3 && Lane != null:
                    var stroke = _painted.Select(p => new ControlPoint { beat = Beat(p.Key), value = p.Value }).ToList();
                    var points = PianoRollEdits.Stroke(stroke, Cell, Phrase.lengthBeats);
                    if (points.Count > 0) EditLane("Draw a Curve", l => PianoRollEdits.Draw(l, points, stroke[stroke.Count - 1].beat));
                    break;
            }
            _painted.Clear();
        }

        #endregion Lane

        #region Mouse and keyboard

        private static bool Free(Event current) => current.command || current.control;

        private Rect Marquee => Rect.MinMaxRect(Mathf.Min(_dragFrom.x, _dragTo.x), Mathf.Min(_dragFrom.y, _dragTo.y),
            Mathf.Max(_dragFrom.x, _dragTo.x), Mathf.Max(_dragFrom.y, _dragTo.y));

        private PhraseNote Preview(PhraseNote note) => Preview(_drag)(note);

        private Func<PhraseNote, PhraseNote> Preview(Drag drag)
        {
            var (beats, rows, value) = (_dragBeats, _dragRows, _dragValue);
            switch (drag)
            {
                case Drag.Move:
                    return note =>
                    {
                        note.start = Math.Max(0, note.start + beats);
                        note.midi = _rows[Mathf.Clamp(RowOf(note.midi) + rows, 0, _rows.Count - 1)];
                        return note;
                    };
                case Drag.Resize: return note => PianoRollEdits.Resize(note, beats);
                case Drag.Velocity: return note => PianoRollEdits.WithVelocity(note, note.velocity + value);
                default: return note => note;
            }
        }

        private int NoteAt(Vector2 mouse)
        {
            for (var i = Part.notes.Count - 1; i >= 0; i--)
            {
                if (RectOf(Part.notes[i]).Contains(mouse)) return i;
            }
            return -1;
        }

        /// <summary>
        /// The note whose right edge is under the mouse, or -1. The edge reaches a little past the note, so that
        /// a short one can be lengthened without zooming in.
        /// </summary>
        private int EdgeAt(Vector2 mouse)
        {
            var inside = NoteAt(mouse);
            if (inside >= 0)
            {
                var rect = RectOf(Part.notes[inside]);
                return mouse.x > rect.xMax - Mathf.Min(EdgeWidth, rect.width * 0.35f) ? inside : -1;
            }
            return Part.notes.FindLastIndex(n =>
            {
                var rect = RectOf(n);
                return mouse.x >= rect.xMax && mouse.x < rect.xMax + 5 && mouse.y >= rect.y && mouse.y < rect.yMax;
            });
        }

        private int NoteOrEdgeAt(Vector2 mouse)
        {
            var edge = EdgeAt(mouse);
            return edge >= 0 ? edge : NoteAt(mouse);
        }

        private void HandleGrid(Rect grid)
        {
            var current = Event.current;
            var id = GUIUtility.GetControlID(FocusType.Passive);
            var mouse = current.mousePosition - grid.position;
            var inside = grid.Contains(current.mousePosition);
            switch (current.GetTypeForControl(id))
            {
                case EventType.Repaint when GUIUtility.hotControl == id && _drag == Drag.Velocity:
                    EditorGUIUtility.AddCursorRect(grid, MouseCursor.ResizeVertical, id);
                    break;
                case EventType.Repaint when inside && _drag == Drag.None:
                    if (Free(current) && NoteOrEdgeAt(mouse) >= 0) EditorGUIUtility.AddCursorRect(grid, MouseCursor.ResizeVertical, id);
                    else if (EdgeAt(mouse) >= 0) EditorGUIUtility.AddCursorRect(grid, MouseCursor.ResizeHorizontal, id);
                    else if (_draw && NoteAt(mouse) < 0) EditorGUIUtility.AddCursorRect(grid, MouseCursor.ArrowPlus, id);
                    break;
                case EventType.MouseMove when inside:
                    Repaint();
                    break;
                case EventType.ContextClick when inside:
                    // macOS sends this for a click with Ctrl, before the click itself. On a note that may be the start
                    // of a drag, so the menu waits for the button to go up.
                    _menuWaits = Application.platform == RuntimePlatform.OSXEditor && current.button == 0 && NoteOrEdgeAt(mouse) >= 0;
                    if (!_menuWaits) NoteMenu(NoteAt(mouse)).ShowAsContext();
                    current.Use();
                    break;
                case EventType.MouseDown when current.button == 0 && inside:
                    GUIUtility.hotControl = id;
                    GUIUtility.keyboardControl = 0;
                    StartGrid(mouse, current);
                    current.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    DragGrid(mouse, current);
                    current.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    EndGrid(current);
                    current.Use();
                    break;
            }
        }

        private void StartGrid(Vector2 mouse, Event current)
        {
            _dragFrom = _dragTo = mouse;
            (_dragBeats, _dragRows, _dragCopy) = (0, 0, false);
            _drag = Drag.None;
            _writing = _pressed = -1;
            var menuWaits = _menuWaits;
            _menuWaits = false;
            var hit = NoteOrEdgeAt(mouse);
            if (hit >= 0 && !current.shift && (Free(current) || menuWaits))
            {
                _menuWaits = menuWaits;
                _dragIndex = _pressed = hit;
                _dragValue = 0;
                _drag = Drag.Velocity;
                return;
            }
            hit = NoteAt(mouse);
            if (current.clickCount == 2)
            {
                if (hit >= 0) EditNotes("Delete a Note", part => PianoRollEdits.Delete(part, new[] { hit }));
                else WriteNote(mouse, EditorGUI.actionKey);
                return;
            }
            var edge = EdgeAt(mouse);
            if (edge >= 0) hit = edge;
            if (hit < 0 && _draw && !current.shift)
            {
                WriteNote(mouse, EditorGUI.actionKey);
                return;
            }
            if (hit < 0)
            {
                if (!current.shift) _selected.Clear();
                _cursor = Math.Max(0, PianoRollEdits.SnapDown(Beat(mouse.x), Grid));
                _drag = Drag.Marquee;
                return;
            }
            if (current.shift)
            {
                Pick(hit);
                return;
            }
            if (!_selected.Contains(hit)) _selected = new HashSet<int> { hit };
            _dragIndex = hit;
            _drag = edge >= 0 && !current.alt ? Drag.Resize : Drag.Move;
            _dragCopy = _drag == Drag.Move && current.alt;
            Hear(Part.notes[hit]);
        }

        /// <summary>Adds a note to the selection, or takes it away.</summary>
        private void Pick(int note)
        {
            if (!_selected.Remove(note)) _selected.Add(note);
        }

        /// <summary>Writes a note a cell long. While the button is held, dragging changes its length.</summary>
        private void WriteNote(Vector2 mouse, bool free)
        {
            var start = free ? Beat(mouse.x) : PianoRollEdits.SnapDown(Beat(mouse.x), Grid);
            if (start < 0 || start >= Phrase.lengthBeats) return;
            var note = new PhraseNote(start, Cell, _rows[Row(mouse.y)]);
            Undo.IncrementCurrentGroup();
            _writing = Undo.GetCurrentGroup();
            EditNotes("Write a Note", part => PianoRollEdits.Insert(part, new[] { note }));
            _dragIndex = _selected.First();
            _drag = Drag.Resize;
            Hear(note);
        }

        private void DragGrid(Vector2 mouse, Event current)
        {
            _dragTo = mouse;
            var grabbed = _drag == Drag.Move || _drag == Drag.Resize ? Part.notes[_dragIndex] : default;
            var moved = (mouse.x - _dragFrom.x) / _beatWidth;
            var free = Free(current) || Grid <= 0;
            // A shaky click does not nudge a note off its place.
            var still = (mouse - _dragFrom).sqrMagnitude < 9;
            switch (_drag)
            {
                case Drag.Move:
                    var row = _dragRows;
                    // The note under the mouse goes to the grid, the others keep their distance from it.
                    var beats = still ? 0 : free ? moved : PianoRollEdits.Snap(grabbed.start + moved, Grid) - grabbed.start;
                    if (!free && Math.Abs(moved) < Grid * 0.5) beats = 0;
                    (_dragBeats, _dragRows) = PianoRollEdits.LimitMove(_selected.Select(i => Part.notes[i]), RowOf, _rows.Count, Phrase.lengthBeats,
                        beats, still ? 0 : Row(mouse.y) - Row(_dragFrom.y));
                    if (row != _dragRows) Hear(Preview(grabbed));
                    break;
                case Drag.Resize:
                    var end = grabbed.start + grabbed.length;
                    _dragBeats = still ? 0 : free ? moved : Math.Max(grabbed.start + Grid, PianoRollEdits.Snap(end + moved, Grid)) - end;
                    break;
                case Drag.Velocity:
                    var up = Mathf.Round(_dragFrom.y - mouse.y);
                    if (_pressed >= 0 && Mathf.Abs(up) < 3) break;
                    _pressed = -1;
                    if (!_selected.Contains(_dragIndex)) _selected = new HashSet<int> { _dragIndex };
                    _dragValue = up / 127;
                    break;
            }
        }

        private void EndGrid(Event current)
        {
            var drag = _drag;
            _drag = Drag.None;
            if (drag == Drag.Marquee)
            {
                var box = Marquee;
                if (box.width + box.height < 4) return;
                if (!current.shift) _selected.Clear();
                for (var i = 0; i < Part.notes.Count; i++)
                {
                    if (RectOf(Part.notes[i]).Overlaps(box)) _selected.Add(i);
                }
                return;
            }
            if (drag == Drag.Velocity)
            {
                EndVelocity();
                return;
            }
            if (_dragBeats == 0 && _dragRows == 0 || drag == Drag.None) return;
            var copy = _dragCopy;
            _dragCopy = false;
            EditNotes(_writing >= 0 ? "Write a Note" : drag == Drag.Resize ? "Change the Length" : copy ? "Copy Notes" : "Move Notes",
                part => PianoRollEdits.Transform(part, _selected, Preview(drag), copy));
            // One undo takes away a note written and stretched in the same gesture.
            if (_writing >= 0) Undo.CollapseUndoOperations(_writing);
        }

        private void HandleZoom(Rect area, Rect grid)
        {
            var current = Event.current;
            // Off the grid the nearest point of it is the one that stays in place.
            var mouse = Vector2.Max(Vector2.zero, Vector2.Min(current.mousePosition - grid.position, grid.size));
            if (current.type == Pinch)
            {
                var scale = Mathf.Max(0.5f, 1 + current.delta.x);
                if (current.alt) ZoomKeys(_rowHeight * scale, mouse.y);
                else ZoomTime(_beatWidth * scale, mouse.x, grid.width);
                // Unity maximizes a window that leaves a pinch unused.
                current.Use();
                return;
            }
            if (current.type != EventType.ScrollWheel || !area.Contains(current.mousePosition)) return;
            var amount = Mathf.Abs(current.delta.y) > Mathf.Abs(current.delta.x) ? current.delta.y : current.delta.x;
            if (current.command || current.control) ZoomTime(_beatWidth * Mathf.Pow(1.06f, -amount), mouse.x, grid.width);
            else if (current.alt) ZoomKeys(_rowHeight * Mathf.Pow(1.05f, -amount), mouse.y);
            else if (current.shift) _scroll.x += amount * 12;
            else _scroll += current.delta * 12;
            current.Use();
        }

        /// <summary>Zooms in time from the keyboard, around the mouse when it is on the grid.</summary>
        private void ZoomStep(Rect grid, float scale)
        {
            var mouse = Event.current.mousePosition;
            ZoomTime(_beatWidth * scale, grid.Contains(mouse) ? mouse.x - grid.x : grid.width * 0.5f, grid.width);
        }

        private void HandleKeyboard(Rect grid)
        {
            var current = Event.current;
            if (EditorGUIUtility.editingTextField) return;
            if (current.type == EventType.ValidateCommand || current.type == EventType.ExecuteCommand)
            {
                if (!CanRun(current.commandName)) return;
                if (current.type == EventType.ExecuteCommand) Run(current.commandName);
                current.Use();
                return;
            }
            if (current.type != EventType.KeyDown) return;
            var zoom = ZoomOf(current);
            if (zoom != 0)
            {
                ZoomStep(grid, zoom);
                current.Use();
                return;
            }
            if (Free(current)) return;
            switch (current.keyCode)
            {
                case KeyCode.Delete:
                case KeyCode.Backspace: Run("Delete"); break;
                case KeyCode.Escape: _selected.Clear(); break;
                case KeyCode.B: _draw = !_draw; break;
                case KeyCode.F:
                case KeyCode.Z: ZoomTo(true); break;
                case KeyCode.A: ZoomTo(false); break;
                case KeyCode.Q: Quantize(); break;
                case KeyCode.LeftArrow: Nudge(-Cell, 0); break;
                case KeyCode.RightArrow: Nudge(Cell, 0); break;
                case KeyCode.UpArrow: Nudge(0, current.shift && _rows.Count == 128 ? -12 : -1); break;
                case KeyCode.DownArrow: Nudge(0, current.shift && _rows.Count == 128 ? 12 : 1); break;
                default: return;
            }
            current.Use();
        }

        /// <summary>How much a key zooms, or 0 when it is not one that does.</summary>
        private static float ZoomOf(Event key)
        {
            const float closer = 1.25f, farther = 0.8f;
            // By character, because the key that writes + is not the same on every keyboard. With Cmd or Ctrl there is none.
            if (!Free(key)) return key.character == '+' || key.character == '=' ? closer : key.character == '-' ? farther : 0;
            switch (key.keyCode)
            {
                case KeyCode.Plus:
                case KeyCode.Equals:
                case KeyCode.KeypadPlus: return closer;
                case KeyCode.Minus:
                case KeyCode.KeypadMinus: return farther;
                default: return 0;
            }
        }

        private bool CanRun(string command)
        {
            switch (command)
            {
                case "SelectAll": return true;
                case "Paste": return _clipboard.Count > 0;
                case "Copy":
                case "Cut":
                case "Duplicate":
                case "Delete":
                case "SoftDelete": return _selected.Count > 0;
                default: return false;
            }
        }

        private void Run(string command)
        {
            if (!CanRun(command)) return;
            switch (command)
            {
                case "SelectAll":
                    _selected = new HashSet<int>(Enumerable.Range(0, Part.notes.Count));
                    Repaint();
                    break;
                case "Copy":
                    Copy();
                    break;
                case "Cut":
                    Copy();
                    EditNotes("Cut Notes", part => PianoRollEdits.Delete(part, _selected));
                    break;
                case "Paste":
                    Paste(_clipboard, _cursor, "Paste Notes");
                    _cursor = Math.Min(Phrase.lengthBeats, _cursor + _clipboardSpan);
                    break;
                case "Duplicate":
                    var notes = _selected.Select(i => Part.notes[i]).ToList();
                    Paste(notes, notes.Min(n => n.start) + PianoRollEdits.Span(notes, Cell), "Duplicate Notes");
                    break;
                default:
                    EditNotes("Delete Notes", part => PianoRollEdits.Delete(part, _selected));
                    break;
            }
        }

        private void Copy()
        {
            _clipboard = _selected.Select(i => Part.notes[i]).ToList();
            _clipboardSpan = PianoRollEdits.Span(_clipboard, Cell);
        }

        /// <summary>Adds notes from a beat on. Those that would start past the end are left out.</summary>
        private void Paste(List<PhraseNote> notes, double at, string name)
        {
            var offset = at - notes.Min(n => n.start);
            var moved = notes.Select(n => new PhraseNote(n.start + offset, n.length, n.midi, n.velocity))
                .Where(n => n.start < Phrase.lengthBeats - 1e-6).ToList();
            if (moved.Count == 0) return;
            EditNotes(name, part =>
            {
                var added = PianoRollEdits.Insert(part, moved);
                if (part.IsDrums) part.MakeDrums();
                return added;
            });
        }

        private void Nudge(double beats, int rows)
        {
            if (_selected.Count == 0) return;
            (_dragBeats, _dragRows) = PianoRollEdits.LimitMove(_selected.Select(i => Part.notes[i]), RowOf, _rows.Count, Phrase.lengthBeats, beats, rows);
            if (_dragBeats == 0 && _dragRows == 0) return;
            EditNotes("Move Notes", part => PianoRollEdits.Transform(part, _selected, Preview(Drag.Move)));
            if (rows != 0 && _selected.Count == 1) Hear(Part.notes[_selected.First()]);
        }

        private void Quantize()
        {
            if (Grid <= 0) return;
            var which = _selected.Count > 0 ? _selected : new HashSet<int>(Enumerable.Range(0, Part.notes.Count));
            EditNotes("Quantize Notes", part => PianoRollEdits.Transform(part, which, n => PianoRollEdits.Quantize(n, Grid, Phrase.lengthBeats)));
        }

        private void EndVelocity()
        {
            var (pressed, menu) = (_pressed, _menuWaits);
            (_pressed, _menuWaits) = (-1, false);
            if (pressed >= 0)
            {
                if (menu) NoteMenu(pressed).ShowAsContext();
                else Pick(pressed);
                return;
            }
            if (_dragValue == 0) return;
            var change = Preview(Drag.Velocity);
            var changed = change(Part.notes[_dragIndex]);
            EditNotes("Change Velocity", part => PianoRollEdits.Transform(part, _selected, change));
            Hear(changed);
        }

        private GenericMenu NoteMenu(int hit)
        {
            if (hit >= 0 && !_selected.Contains(hit)) _selected = new HashSet<int> { hit };
            var menu = new GenericMenu();
            foreach (var command in new[] { "Cut", "Copy", "Paste", "Duplicate", "Delete" }) Item(command, CanRun(command), () => Run(command));
            menu.AddSeparator(string.Empty);
            Item(_selected.Count > 0 ? "Quantize Selection" : "Quantize All", Grid > 0 && Part.notes.Count > 0, Quantize);
            Item("Select All", Part.notes.Count > 0, () => Run("SelectAll"));
            return menu;

            void Item(string name, bool can, GenericMenu.MenuFunction run)
            {
                if (can) menu.AddItem(new GUIContent(name), false, run);
                else menu.AddDisabledItem(new GUIContent(name));
            }
        }

        #endregion Mouse and keyboard

        #region Edits

        private void Edit(string name, Action<NotePart> change)
        {
            var index = _parts.Selected;
            _editing = true;
            try
            {
                NoteEdits.Change(_sequence, name, phrase =>
                {
                    change(phrase.parts[index]);
                    phrase.parts[index].edited = true;
                });
            }
            finally { _editing = false; }
        }

        private void EditNotes(string name, Func<NotePart, HashSet<int>> change)
        {
            Edit(name, part => _selected = change(part));
            BuildRows();
        }

        private void EditLane(string name, Action<ControlLane> change)
        {
            var controller = _controller;
            Edit(name, part => change(part.controls.Find(c => c.controller == controller)));
        }

        /// <summary>Plays a note at once, with the instrument of its part.</summary>
        private void Hear(PhraseNote note)
        {
            if (!_hear || !Application.isPlaying) return;
            var csound = _sequence.playingOn != null ? _sequence.playingOn : _csound != null ? _csound : NoteSequenceGUI.OnlyCsoundInScene();
            if (csound == null || !csound.IsInitialized || string.IsNullOrWhiteSpace(Part.InstrumentOf(note.midi))) return;
            var line = new StringBuilder();
            Part.AppendScoreLine(line, note, 0, Math.Min(1, note.length * 60 / Math.Max(1, Phrase.sourceBpm)));
            csound.SendScoreEvent(line.ToString());
        }

        #endregion Edits
    }
}

#endif
