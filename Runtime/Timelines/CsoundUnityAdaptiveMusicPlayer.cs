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
using Csound.Unity.Utilities;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Csound.Unity.Timelines
{
    /// <summary>
    /// Plays a <see cref="CsoundUnityAdaptiveMusic"/> over the Timeline of a
    /// <see cref="CsoundUnityTimelineController"/>. The game says which section it wants with
    /// <see cref="RequestSection"/>, moves the music with <see cref="SetParameter"/> and plays accents over it with
    /// <see cref="PlayStinger"/>; when and how each of these is heard is written in the asset.
    /// </summary>
    [AddComponentMenu("CsoundUnity/CsoundUnity Adaptive Music Player")]
    [DefaultExecutionOrder(-40)]
    public partial class CsoundUnityAdaptiveMusicPlayer : MonoBehaviour, INoteGuide
    {
        /// <summary>The music to play. Another one can be given at any time, and starts with the next <see cref="Play"/>.</summary>
        [Tooltip("The music to play.")]
        public CsoundUnityAdaptiveMusic music;

        /// <summary>The controller of the Timeline. Empty takes the one on this object, then one in the scene.</summary>
        [Tooltip("The controller of the Timeline. Empty takes the one on this object, then one in the scene.")]
        public CsoundUnityTimelineController controller;

        /// <summary>
        /// The instance that plays the stingers and the tracks bound to none. Empty takes the one of the first track.
        /// </summary>
        [Tooltip("The instance that plays the stingers and the tracks bound to none. Empty takes the one of the first track.")]
        public CsoundUnity csound;

        /// <summary>Start with the scene, as soon as Csound is ready.</summary>
        [Tooltip("Start with the scene, as soon as Csound is ready.")]
        public bool playOnStart = true;

        /// <summary>Raised when a section comes in, with its name, and when the music ends, with an empty one.</summary>
        [Tooltip("Raised when a section comes in, with its name, and when the music ends, with an empty one.")]
        public UnityEvent<string> OnSectionChanged = new UnityEvent<string>();

        /// <summary>Raised when a stinger is heard, with its name.</summary>
        [Tooltip("Raised when a stinger is heard, with its name.")]
        public UnityEvent<string> OnStinger = new UnityEvent<string>();

        /// <summary>Whether the music plays, or waits for Csound to be ready.</summary>
        public bool IsPlaying => _starting != null || _logic.Active != null || _ending != null;

        /// <summary>The section that plays, null when none does.</summary>
        public string ActiveSection => _logic.Active;

        /// <summary>The section the music is going to, null when it is not going anywhere.</summary>
        public string PendingSection => _starting ?? _logic.Destination;

        /// <summary>Beats left before the section changes or ends, or -1 when it does not.</summary>
        public double BeatsToChange => _logic.HasNext ? Math.Max(0, _logic.NextBeat - _beat) : -1;

        internal CsoundUnityAdaptiveMusic Music => music != null ? music.Current : null;
        internal AdaptiveMusicLogic Logic => _logic;
        internal double Beat => _beat;

        private readonly AdaptiveMusicLogic _logic = new AdaptiveMusicLogic();
        private readonly List<CsoundUnity> _instances = new List<CsoundUnity>();
        private readonly Dictionary<TrackAsset, CsoundUnity> _bindings = new Dictionary<TrackAsset, CsoundUnity>();
        private readonly Queue<(UnityEvent<string> raised, string name)> _events = new Queue<(UnityEvent<string>, string)>();
        private PlayableDirector _director;

        // The section to start with, while Csound is not ready.
        private string _starting;

        // Where the music is, in beats that go on across a loop of the Timeline, and how far ahead of it the clips
        // may already have sent notes.
        private double _beat, _bpm = 120, _margin, _lookahead;
        private int _frame = -1;

        // The end of the music: the section that fades, and the seconds it still has.
        private string _ending;
        private float _endFade, _endLeft;

        // The changes whose stinger has been sent and whose channels have been set, by their beat.
        private double _announced = double.NaN, _entered = double.NaN;

        #region Playing

        /// <summary>Starts the music from the beginning of a section.</summary>
        /// <param name="section">The section, or null for the one the asset starts with.</param>
        /// <returns>False when there is no such section, or something needed to play is missing.</returns>
        public bool Play(string section = null)
        {
            var asset = Music;
            if (!isActiveAndEnabled || asset == null || !Resolve())
            {
                Debug.LogWarning($"[CsoundUnity][Adaptive Music] \"{name}\" can't play: it needs to be active, with its Music and " +
                                 "a CsoundUnityTimelineController that has a Playable Director.", this);
                return false;
            }
            var first = string.IsNullOrEmpty(section) ? asset.FirstSection : asset.Section(section);
            if (first == null)
            {
                Debug.LogWarning($"[CsoundUnity][Adaptive Music] \"{asset.name}\" has no section called \"{section}\".", this);
                return false;
            }
            StopNow();
            if (_director.state == PlayState.Playing) _director.Stop();
            Bind(asset);
            _starting = first.name;
            StartWhenReady();
            return true;
        }

        /// <summary>
        /// Ends the music. Notes already sounding end on their own, and the layers and parts with a gain channel fade
        /// while they go on playing.
        /// </summary>
        /// <param name="at">When to end it.</param>
        /// <param name="fadeOut">Seconds the gain channels take to fade, from that moment.</param>
        public void Stop(NoteSwitchTime at = NoteSwitchTime.Immediate, float fadeOut = 0f)
        {
            _starting = null;
            if (_logic.Active == null) return;
            if (_director.state != PlayState.Playing)
            {
                // A paused Timeline never gets to the moment of the end.
                StopNow();
                _events.Enqueue((OnSectionChanged, string.Empty));
                return;
            }
            _endFade = Mathf.Max(0, fadeOut);
            _logic.RequestEnd(at, _beat, _margin);
        }

        /// <summary>
        /// Asks for a section. The rule for the change says when it comes in. The last section asked for wins, and
        /// asking for the one that plays calls off the change that was waiting.
        /// </summary>
        /// <param name="section">The name of the section.</param>
        /// <returns>False when there is no such section or the music is not playing.</returns>
        public bool RequestSection(string section)
        {
            var asset = Music;
            if (asset == null || asset.Section(section) == null)
            {
                Debug.LogWarning($"[CsoundUnity][Adaptive Music] There is no section called \"{section}\".", this);
                return false;
            }
            if (_starting != null)
            {
                _starting = section;
                return true;
            }
            _logic.Music = asset;
            if (!_logic.Request(section, _beat, _margin)) return false;
            _endFade = 0;
            return true;
        }

        /// <summary>Whether everything needed to play is there. Finds what was left empty.</summary>
        private bool Resolve()
        {
            if (controller == null) controller = GetComponent<CsoundUnityTimelineController>();
            if (controller == null) controller = SceneObjectUtils.FindAny<CsoundUnityTimelineController>();
            if (controller == null || controller.ResolvedDirector == null) return false;
            controller.Guide = this;
            if (_director == controller.ResolvedDirector) return true;
            if (_director != null) _director.stopped -= OnDirectorStopped;
            _director = controller.ResolvedDirector;
            _director.stopped += OnDirectorStopped;
            return true;
        }

        /// <summary>Works out which instance every track plays on, and how far ahead the clips send their notes.</summary>
        private void Bind(CsoundUnityAdaptiveMusic asset)
        {
            if (asset.timeline != null && _director.playableAsset != asset.timeline) _director.playableAsset = asset.timeline;
            _instances.Clear();
            _bindings.Clear();
            _lookahead = CsoundUnityScorePlayableBehaviour.DefaultNotesLookahead;
            if (_director.playableAsset is TimelineAsset timeline)
            {
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!(track is CsoundUnityScoreTrack)) continue;
                    var bound = _director.GetGenericBinding(track) as CsoundUnity;
                    if (bound == null) continue;
                    if (csound == null) csound = bound;
                    _bindings[track] = bound;
                }
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!asset.Holds(track)) continue;
                    if (!_bindings.ContainsKey(track) && csound != null)
                    {
                        _director.SetGenericBinding(track, csound);
                        _bindings[track] = csound;
                    }
                    if (_bindings.TryGetValue(track, out var instance) && !_instances.Contains(instance)) _instances.Add(instance);
                    foreach (var clip in track.GetClips())
                    {
                        if (clip.asset is CsoundUnityScorePlayableClip score)
                        {
                            _lookahead = Math.Max(_lookahead, CsoundUnityScorePlayableBehaviour.LookaheadOf(score.template.scoreInfo));
                        }
                    }
                }
            }
            if (csound != null && !_instances.Contains(csound)) _instances.Add(csound);
        }

        private CsoundUnity InstanceOf(TrackAsset track)
            => track != null && _bindings.TryGetValue(track, out var bound) ? bound : csound;

        private void StartWhenReady()
        {
            foreach (var instance in _instances)
            {
                if (instance == null || !instance.IsInitialized) return;
            }
            var section = _starting;
            _starting = null;
            _director.Stop();
            _director.time = 0;

            var asset = _logic.Music = Music;
            Sample();
            foreach (var parameter in asset.parameters) _logic.SetParameter(parameter.name, StateOf(parameter).Wanted);
            _logic.Start(section, _beat);
            _announced = _entered = double.NaN;
            _endFade = 0;
            StartTracks();
            StartChannels();
            _events.Enqueue((OnSectionChanged, section));
            _director.Play();
        }

        private void Sample()
        {
            var frame = controller.SampleBeatClock();
            _beat = frame.Continuous;
            _bpm = frame.Bpm > 0 ? frame.Bpm : _bpm;
            _margin = _lookahead * _bpm / 60;
        }

        private void StopNow()
        {
            _starting = null;
            if (_logic.Active == null && _ending == null) return;
            _logic.Clear();
            _ending = null;
            _pendingStingers.Clear();
            CloseGains();
            if (_director != null) _director.Stop();
        }

        /// <summary>
        /// Brings the music to where the Timeline is. The clips call it before they choose their notes, so that a
        /// change is decided on the beat they are about to play and not on the one of the frame before.
        /// </summary>
        private void Follow()
        {
            if (_logic.Active == null && _ending == null || controller == null) return;
            var asset = Music;
            if (asset == null) return;
            var frame = controller.SampleBeatClock();
            if (_frame == Time.frameCount && frame.Continuous == _beat) return;
            _frame = Time.frameCount;
            _logic.Music = asset;
            _logic.FollowNames();
            Sample();

            // The section that plays can be deleted while its asset is edited.
            if (_logic.Active != null && asset.Section(_logic.Active) == null && !_logic.HasNext && asset.FirstSection != null)
            {
                _logic.Request(asset.FirstSection.name, _beat, _margin);
            }

            _logic.DecideBars(_beat, _margin);
            // What a note reads as it starts has to be in place before it does, and a frame can come late.
            var lead = Math.Min(_margin, 1.5 * Time.unscaledDeltaTime * _bpm / 60);
            do
            {
                AnnounceChange();
                if (_logic.HasNext && _entered != _logic.NextBeat && _logic.NextBeat <= _beat + lead) EnterNext();
            } while (MakeChange());

            SteerTracks();
            SendStingers();
            MoveGains(_beat + lead);
        }

        /// <summary>Sends the stinger of a change that can no longer be called off.</summary>
        private void AnnounceChange()
        {
            if (!_logic.HasNext || _announced == _logic.NextBeat || _logic.NextBeat > _beat + _margin) return;
            _announced = _logic.NextBeat;
            var stinger = Music.Stinger(_logic.NextStinger);
            if (stinger != null) TryQueueStinger(stinger, _logic.NextBeat);
        }

        private bool MakeChange()
        {
            // After a stall the change can be due before the tracks have heard of it.
            if (_logic.HasNext && _logic.NextBeat <= _beat) SteerTracks();
            if (!_logic.Advance(_beat, _margin, out var change)) return false;
            if (_logic.Active == null)
            {
                _ending = change.From;
                _endLeft = _endFade;
            }
            _events.Enqueue((OnSectionChanged, change.To ?? string.Empty));
            return true;
        }

        #endregion Playing

        #region Notes

        /// <summary>A track whose sequences the sections choose.</summary>
        private sealed class GuidedTrack
        {
            public TrackAsset Track;
            public readonly NotePhraseCursor Cursor = new NotePhraseCursor();
            /// <summary>What the clip of the track holds, for the sections that choose nothing.</summary>
            public readonly List<CsoundUnityNoteSequence> Own = new List<CsoundUnityNoteSequence>();
            public Turn Playing, Waiting;
        }

        /// <summary>A sequence, and when it comes in.</summary>
        private sealed class Turn
        {
            public string Section;
            public CsoundUnityNoteSequence Sequence;
            public int Index;
            public double Beat, Origin;
        }

        private readonly Dictionary<TrackAsset, GuidedTrack> _tracks = new Dictionary<TrackAsset, GuidedTrack>();
        private readonly System.Random _random = new System.Random();

        bool INoteGuide.IsOpen(TrackAsset track, string part, string sound, double beat)
        {
            var asset = Music;
            if (asset == null || !asset.Holds(track)) return true;
            Follow();
            _logic.Music = asset;
            var section = _logic.SectionAt(beat);
            var fading = section == null && _endFade > 0;
            if (fading) section = _logic.Active ?? _ending;
            var layer = asset.Section(section)?.LayerOf(track);
            if (!_logic.IsOpen(layer, part, beat) || sound != null && !_logic.IsOpen(layer.PartOf(sound), beat)) return false;
            return !fading || Fades(layer) || Fades(layer.PartOf(part)) || sound != null && Fades(layer.PartOf(sound));
        }

        private static bool Fades(AdaptiveGate gate) => gate != null && !string.IsNullOrEmpty(gate.gainChannel);

        NotePhraseCursor INoteGuide.CursorOf(TrackAsset track)
        {
            var asset = Music;
            if (asset == null || !asset.Guides(track)) return null;
            Follow();
            return TrackOf(track).Cursor;
        }

        private GuidedTrack TrackOf(TrackAsset track)
        {
            if (_tracks.TryGetValue(track, out var guided)) return guided;
            _tracks[track] = guided = new GuidedTrack { Track = track };
            foreach (var clip in track.GetClips())
            {
                if (!(clip.asset is CsoundUnityScorePlayableClip score) || score.template.noteSequence == null) continue;
                guided.Own.Add(score.template.noteSequence);
                break;
            }
            return guided;
        }

        private void StartTracks()
        {
            _tracks.Clear();
            foreach (var section in Music.sections)
            {
                foreach (var layer in section.layers)
                {
                    if (!Music.Guides(layer.track)) continue;
                    var guided = TrackOf(layer.track);
                    guided.Playing = guided.Waiting = null;
                    guided.Cursor.Start(null, _beat, _beat);
                }
            }
            SteerTracks();
        }

        /// <summary>
        /// Puts in line for every track what it plays next: the sequence of the section that comes in, or the turn of
        /// another one when the phrase ends, whichever is first.
        /// </summary>
        private void SteerTracks()
        {
            foreach (var guided in _tracks.Values)
            {
                var cursor = guided.Cursor;
                if (guided.Waiting != null && !cursor.HasNext) (guided.Playing, guided.Waiting) = (guided.Waiting, null);
                if (guided.Waiting != null && guided.Waiting.Beat <= _beat) continue;

                var end = TurnBeat(guided);
                var changes = _logic.HasNext && _logic.NextBeat <= end + (_logic.Next != null ? _margin : 0);
                if (!changes || !TryChange(guided, out var next)) next = TurnOf(guided, end);
                if (next == guided.Waiting) continue;
                guided.Waiting = next;
                if (next == null) cursor.CancelNext();
                else cursor.QueueAt(next.Sequence.CopyToPlay(), next.Beat, next.Origin);
            }
        }

        private double TurnBeat(GuidedTrack guided)
        {
            var phrase = guided.Cursor.Phrase;
            if (phrase != null && phrase.lengthBeats > 0) return guided.Cursor.NextEnd;
            if (guided.Waiting != null) return guided.Waiting.Beat;
            return _logic.EnteredAt >= _beat ? _logic.EnteredAt : _logic.Boundary(NoteSwitchTime.NextBar, _beat + _margin);
        }

        /// <summary>
        /// What a track plays from the change on, null when it is not in the section that comes in. False when it goes
        /// on with what it plays.
        /// </summary>
        private bool TryChange(GuidedTrack guided, out Turn turn)
        {
            turn = null;
            var layer = Music.Section(_logic.Next)?.LayerOf(guided.Track);
            if (layer == null) return true;
            var sequences = SequencesOf(guided, layer);
            // The notes ahead of the change have been handed out: it plays the next section already.
            if (guided.Playing != null && guided.Playing.Section == _logic.Next && guided.Playing.Beat == _logic.NextBeat) return false;
            var plays = Music.Section(_logic.Active)?.LayerOf(guided.Track) != null;
            if (plays && guided.Playing != null && sequences.Contains(guided.Playing.Sequence)) return false;
            turn = Choose(guided, layer, sequences, _logic.Next, _logic.NextBeat, _logic.NextOrigin, -1);
            return true;
        }

        /// <summary>What a track plays when its phrase ends. Null when it plays the same one again.</summary>
        private Turn TurnOf(GuidedTrack guided, double beat)
        {
            var section = _logic.SectionAt(beat);
            var layer = Music.Section(section)?.LayerOf(guided.Track);
            if (layer == null) return null;
            var sequences = SequencesOf(guided, layer);
            var last = guided.Playing;
            var playing = last == null ? -1 : last.Index < sequences.Count && sequences[last.Index] == last.Sequence
                ? last.Index : sequences.IndexOf(last.Sequence);
            if (sequences.Count == 1 && playing == 0) return null;
            return Choose(guided, layer, sequences, section, beat, beat, playing);
        }

        private List<CsoundUnityNoteSequence> SequencesOf(GuidedTrack guided, AdaptiveLayer layer)
            => layer.HasSequences ? layer.sequences : guided.Own;

        private Turn Choose(GuidedTrack guided, AdaptiveLayer layer, List<CsoundUnityNoteSequence> sequences,
            string section, double beat, double origin, int playing)
        {
            // A choice stands until its moment, or a random one would be drawn again on every frame.
            var waiting = guided.Waiting;
            if (waiting != null && waiting.Section == section && waiting.Beat == beat && waiting.Origin == origin &&
                sequences.Contains(waiting.Sequence)) return waiting;

            if (sequences.Count == 0) return null;
            var index = playing;
            for (var tries = 0; tries < sequences.Count * 8; tries++)
            {
                index = layer.variants == AdaptiveVariants.InOrder ? (index + 1) % sequences.Count : _random.Next(sequences.Count);
                if (sequences[index] == null) continue;
                if (layer.variants == AdaptiveVariants.NoRepeat && index == playing) continue;
                break;
            }
            if (sequences[index] == null) return null;
            return new Turn { Section = section, Sequence = sequences[index], Index = index, Beat = beat, Origin = origin };
        }

        #endregion Notes

        #region Unity Messages

        // Before the director evaluates anything: until the music starts, the tracks of the sections are silent.
        private void OnEnable() => Resolve();

        private void Start()
        {
            if (playOnStart && _starting == null && _logic.Active == null) Play();
        }

        private void LateUpdate()
        {
            if (_starting != null) StartWhenReady();
            Follow();

            var delta = _director != null && _director.timeUpdateMode == DirectorUpdateMode.GameTime ? Time.deltaTime : Time.unscaledDeltaTime;
            MoveParameters(delta);
            RampGains(delta);
            if (_ending != null)
            {
                _endLeft -= delta;
                if (_endLeft <= 0) StopNow();
            }
            while (_events.Count > 0)
            {
                var (raised, section) = _events.Dequeue();
                raised.Invoke(section);
            }
        }

        private void OnDisable()
        {
            StopNow();
            if (controller != null && ReferenceEquals(controller.Guide, this)) controller.Guide = null;
            if (_director != null) _director.stopped -= OnDirectorStopped;
            _director = null;
        }

        private void OnDirectorStopped(PlayableDirector _)
        {
            if (_logic.Active == null) return;
            _logic.Clear();
            _ending = null;
            _pendingStingers.Clear();
            CloseGains();
            _events.Enqueue((OnSectionChanged, string.Empty));
        }

        #endregion Unity Messages
    }
}

#endif
