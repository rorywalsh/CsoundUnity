// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// IMGUI presentation half of <see cref="SpellCaster3D"/>: floating 3D actor labels, control
    /// panel, live pool/voice telemetry, dynamic caster/target roster, and F1 architecture guide.
    /// <para>
    /// Core arena orchestration, pool leasing, and casting lifecycle live in <c>SpellCaster3D.cs</c>.
    /// </para>
    /// </summary>
    public sealed partial class SpellCaster3D
    {
        #region voice telemetry

        private void ScanVoices()
        {
            if (!_visible) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            _voiceReport = !_ready ? "Click or tap to start audio"
                : PooledEmitter.UseWebGLMonoMix ? "WebGL · mono mix · no spatial audio" : "WebGL · custom output";
#else
            var now = Time.unscaledTimeAsDouble;
            if (now < _nextVoiceScan) return;
            _nextVoiceScan = now + 0.5;
            var playing = 0;
            var virtualised = 0;
            _virtualNames.Clear();
#if UNITY_6000_4_OR_NEWER
            var sources = FindObjectsByType<AudioSource>();
#elif UNITY_2023_1_OR_NEWER
            var sources = FindObjectsByType<AudioSource>(FindObjectsSortMode.None);
#else
            var sources = FindObjectsOfType<AudioSource>();
#endif
            foreach (var source in sources)
            {
                if (!source.isPlaying) continue;
                playing++;
                if (!source.isVirtual) continue;
                virtualised++;
                if (_virtualNames.Count < 3) _virtualNames.Add(source.name);
            }
            _voiceReport = $"voices: {playing} playing, {virtualised} virtual";
            if (virtualised == 0) return;
            _voiceReport += "   ·   " + string.Join(", ", _virtualNames)
                          + (virtualised > _virtualNames.Count ? ", ..." : string.Empty)
                          + "   ·   raise Real Voices in Project Settings > Audio";
#endif
        }

        #endregion

        #region interface

        private void OnGUI()
        {
            var input = Event.current;
            if (input.type == EventType.KeyDown)
            {
                var target = (int)input.keyCode - (int)KeyCode.Alpha1;
                if (target >= 0 && target < 9) { CastAtTarget(target); input.Use(); }
                else if (input.keyCode == KeyCode.H) { _visible = !_visible; input.Use(); }
                else if (input.keyCode == KeyCode.Escape && _showGuide) { _showGuide = false; input.Use(); }
            }
            if (_ready && input.type == EventType.KeyUp && !input.alt && !input.control && !input.command)
            {
                switch (input.keyCode)
                {
                    case KeyCode.M: ToggleAura(); input.Use(); break;
                    case KeyCode.C: ToggleCharge(); input.Use(); break;
                    case KeyCode.L: ToggleLaunch(); input.Use(); break;
                    case KeyCode.F: ToggleFlight(); input.Use(); break;
                    case KeyCode.B: ToggleBurst(); input.Use(); break;
                    case KeyCode.I: ToggleImpact(); input.Use(); break;
                }
            }
            if (!_visible || !_camera) return;
            if (_actorLabel == null)
                _actorLabel = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
            DrawLabels();
            DrawPanel();
            DrawRoster();
            ProceduralPanel.DrawGuideOverlay(
                new Rect(0f, 0f, Screen.width, Screen.height),
                "Spell Forge 3D",
                "Listen to a spell travel from the caster to the target. Each projectile carries the tone of its caster’s aura.",
                "Four CsoundUnity engines share five groups of sources for charging, auras and bursts, hits, throws and flights. The listener adds room reverb after positioning the dry sounds.",
                "Leave only Impact (I) unchecked under Mute. Press 1 twice to hear overlapping hits on metal. Restore Burst (B) to hear the spell alongside the material. Aura and Charge in the roster affect the next caster you add.",
                Event.current.mousePosition, ref _showGuide);
            ProceduralPanel.DrawTooltipBox(GUI.tooltip, Event.current.mousePosition, Screen.width, Screen.height);
        }

        private void DrawLabels()
        {
            var from = _camera.transform.position;
            foreach (var caster in _casters) DrawLabel(from, caster.Root, caster.Name);
            foreach (var target in _targets) DrawLabel(from, target.Root, target.Name);
        }

        private void DrawLabel(Vector3 from, Transform actor, string label)
        {
            if (actor == null || !actor.gameObject.activeInHierarchy) return;
            if ((actor.position - from).sqrMagnitude > 50f * 50f) return;
            var screen = _camera.WorldToScreenPoint(actor.position + Vector3.up * 1.05f);
            if (screen.z > 0) GUI.Box(new Rect(screen.x - 65, Screen.height - screen.y - 20, 130, 23), label, _actorLabel);
        }

        private static readonly GUIContent MuteAuraLabel =
            new GUIContent("Aura (M)", "Silence the stationary caster sounds. Moving the aura slider restores them.");
        private static readonly GUIContent MuteChargeLabel =
            new GUIContent("Charge (C)", "Silence the wind-up, sparks and full-charge cue. The spell still launches on time.");
        private static readonly GUIContent MuteLaunchLabel =
            new GUIContent("Launch (L)", "Silence the throw and discharge together. Restore them with the same launch mode.");
        private static readonly GUIContent MuteFlightLabel =
            new GUIContent("Flight (F)", "Silence the travelling orb independently of the launch.");
        private static readonly GUIContent MuteBurstLabel =
            new GUIContent("Burst (B)", "Silence the spell's elemental burst at contact. The target still rings.");
        private static readonly GUIContent MuteImpactLabel =
            new GUIContent("Impact (I)", "Silence the target material. The spell's elemental burst still plays.");

        private void DrawPanel()
        {
            var width = Mathf.Min(Screen.width - 340f, 620f);
            var wrapMutes = width < 600f;
            var height = wrapMutes ? 328f : 304f;
            const float top = 8f + SampleRecording.BarHeight;
            GUI.BeginGroup(new Rect(8, top, width, height));
            GUI.Box(new Rect(0, 0, width, height), "Spell Forge 3D");
            var localMouse = Event.current.mousePosition;
            ProceduralPanel.DrawGuideToggle(new Rect(width - 96f, 2f, 92f, 21f), localMouse, ref _showGuide);
            GUI.Label(new Rect(8, 23, width - 16, 22), "1–9: Cast   ·   F1: Guide   ·   H: Hide");

            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _ready;
            if (_ready)
            {
                var half = (width - 16) * 0.5f;
                var launchLabel = _launchAudioMode == SpellLaunchAudioMode.ThrowAndDischarge
                    ? "Launch: Throw + Discharge"
                    : _launchAudioMode == SpellLaunchAudioMode.DischargeOnly
                        ? "Launch: Discharge Only"
                        : "Launch: Throw Only";
                if (GUI.Button(new Rect(8, 47, half - 3, 25), new GUIContent(launchLabel,
                    "Switch launch sound layers at the caster:\n" +
                    "• Throw + Discharge: plays both EnergyCharge preset Discharge and SpellRouting whoosh.\n" +
                    "• Discharge Only: plays only EnergyCharge's 6-style Discharge.\n" +
                    "• Throw Only: plays only SpellRouting's 0.25 s whoosh.")))
                {
                    _launchAudioMode = (SpellLaunchAudioMode)(((int)_launchAudioMode + 1) % 3);
                }

                var policyLabel = _poolFullPolicy == PoolFullPolicy.DropAndWarn
                    ? "Pool Full: Drop & Warn"
                    : "Pool Full: Steal Farthest";
                if (GUI.Button(new Rect(8 + half, 47, half - 3, 25), new GUIContent(policyLabel,
                    "When a 3D pool fills up:\n" +
                    "• Drop & Warn: refuses new voices with a console warning so ringing tails are never cut.\n" +
                    "• Steal Farthest: reuses the farthest eligible source. Continuous auras keep their slots.")))
                {
                    ApplyPoolPolicy(_poolFullPolicy == PoolFullPolicy.DropAndWarn
                        ? PoolFullPolicy.StealFarthest
                        : PoolFullPolicy.DropAndWarn);
                }
            }

            var flying = 0;
            foreach (var orb in AllOrbs())
                if (orb.Flying) flying++;

            var totalDropped = (_chargeVoices != null ? _chargeVoices.DroppedVoices : 0)
                             + (_auraVoices != null ? _auraVoices.DroppedVoices + _auraVoices.BedsRefused : 0)
                             + (_impactEngine != null ? _impactEngine.DroppedVoices : 0)
                             + (_launchVoices != null ? _launchVoices.DroppedThrows : 0)
                             + (_flightVoices != null ? _flightVoices.DroppedFlights : 0);

            var poolLine1 = $"charge {(_chargeVoices == null ? 0 : _chargeVoices.ActiveEmitters)}/{(_chargeVoices == null ? 0 : _chargeVoices.EmitterCount)}" +
                            $"   ·   aura {(_auraVoices == null ? 0 : _auraVoices.ActiveEmitters)}/{(_auraVoices == null ? 0 : _auraVoices.EmitterCount)}" +
                            $" (beds {(_auraVoices == null ? 0 : _auraVoices.PlacedBeds)}/{(_auraVoices == null ? 0 : _auraVoices.BedRows)})" +
                            $"   ·   impacts {(_impactEngine == null ? 0 : _impactEngine.ActiveEmitters)}/{(_impactEngine == null ? 0 : _impactEngine.EmitterCapacity)}";
            var poolLine2 = $"launch {(_launchVoices == null ? 0 : _launchVoices.ActiveEmitters)}/{(_launchVoices == null ? 0 : _launchVoices.EmitterCount)}" +
                            $"   ·   flight {(_flightVoices == null ? 0 : _flightVoices.ActiveEmitters)}/{(_flightVoices == null ? 0 : _flightVoices.EmitterCount)}" +
                            $"   ·   {flying} orbs in air" +
                            (totalDropped > 0 ? $"   ·   {totalDropped} dropped" : string.Empty) +
                            (_droppedOrbs > 0 ? $" ({_droppedOrbs} orbs)" : string.Empty);

            GUI.Label(new Rect(8, 75, width - 16, 20), new GUIContent(poolLine1,
                "Active voice slots per engine, following casters, targets and projectiles."));
            GUI.Label(new Rect(8, 94, width - 16, 20), new GUIContent(poolLine2,
                "Launch and flight sources, airborne orbs and rejected sounds. Check the Console for distance and pool limits."));

            if (GUI.Button(new Rect(8, 118, 118, 26), new GUIContent(_autoCast ? "Stop autocast" : "Start autocast",
                "Automatically lets every ready caster pick a random target and fire continuously.")))
            {
                _autoCast = !_autoCast;
                if (_autoCast)
                {
                    var now = PooledEmitter.Now;
                    for (var i = 0; i < _casters.Count; i++) _casters[i].FreeAt = now + 0.15 * i;
                }
            }
            var freeFire = GUI.Toggle(new Rect(134, 120, 180, 22), _freeFire, new GUIContent("Free after launch",
                "OFF: caster waits until its orb hits before reloading.\nON: caster reloads immediately so multiple orbs fly at once."));
            if (freeFire != _freeFire)
            {
                _freeFire = freeFire;
                foreach (var caster in _casters) caster.WaitingFor = null;
            }
            if (_freeFire)
            {
                GUI.Label(new Rect(8, 148, width - 16, 22), new GUIContent($"Reload after launch: {_reload:F1} s",
                    "Minimum seconds before a caster begins charging its next shot in Free-after-launch mode."));
                _reload = Mathf.Round(GUI.HorizontalSlider(new Rect(8, 172, width - 20, 18),
                    _reload, 0.1f, 3f) * 10f) / 10f;
            }
            else
            {
                GUI.Label(new Rect(8, 148, width - 16, 22), new GUIContent($"Average pause after impact: {_averagePause:F1} s",
                    "Average delay (50%..150% randomized) after impact before the caster fires again in Autocast."));
                _averagePause = Mathf.Round(GUI.HorizontalSlider(new Rect(8, 172, width - 20, 18),
                    _averagePause, 0.2f, 5f) * 10f) / 10f;
            }
            var sliderWidth = (width - 32f) * 0.5f;
            GUI.Label(new Rect(8, 194, sliderWidth, 22), new GUIContent($"Speed · {_spellSpeed:F0} units/s",
                "Projectile speed in world units/s. Faster orbs produce a stronger Doppler shift."));
            _spellSpeed = Mathf.Round(GUI.HorizontalSlider(new Rect(8, 218, sliderWidth, 18),
                _spellSpeed, 4f, 40f));
            GUI.Label(new Rect(24 + sliderWidth, 194, sliderWidth, 22),
                new GUIContent(_auraMuted ? "Caster aura · Muted" : $"Caster aura · {_auraDb} dB",
                    "Caster beds only. Press M to hear the flying spells without the stationary auras."));
            var db = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(24 + sliderWidth, 218, sliderWidth, 18),
                _auraDb, -30f, 0f));
            if (db != _auraDb)
            {
                _auraDb = db;
                _auraMuted = false;
                ApplyAuraLevel();
            }
            GUI.Label(new Rect(8, 241, 44, 22), "Mute");
            var cell = (width - 60f) / (wrapMutes ? 3f : 6f);
            var x = wrapMutes ? 52f : 52f + 3 * cell;
            var y = wrapMutes ? 265f : 241f;
            if (GUI.Toggle(new Rect(52, 241, cell, 22), _auraMuted, MuteAuraLabel) != _auraMuted)
                ToggleAura();
            if (GUI.Toggle(new Rect(52 + cell, 241, cell, 22), _chargeMuted, MuteChargeLabel) != _chargeMuted)
                ToggleCharge();
            if (GUI.Toggle(new Rect(52 + 2 * cell, 241, cell, 22), _launchMuted, MuteLaunchLabel) != _launchMuted)
                ToggleLaunch();
            GUI.enabled = wasEnabled && _ready && _flightVoices;
            if (GUI.Toggle(new Rect(x, y, cell, 22), _flightMuted, MuteFlightLabel) != _flightMuted)
                ToggleFlight();
            GUI.enabled = wasEnabled && _ready;
            if (GUI.Toggle(new Rect(x + cell, y, cell, 22), _burstMuted, MuteBurstLabel) != _burstMuted)
                ToggleBurst();
            if (GUI.Toggle(new Rect(x + 2 * cell, y, cell, 22), _impactMuted, MuteImpactLabel) != _impactMuted)
                ToggleImpact();
            GUI.enabled = wasEnabled;
            GUI.Label(new Rect(8, y + 29, width - 16, 22), "Fly: WASD   ·   Q/E down/up   ·   Shift faster   ·   Hold RMB to look");
            GUI.EndGroup();

            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Translate(new Vector3(8, top, 0)) * previous;
            _recording.Draw(width, "Spell Forge 3D", null);
            GUI.matrix = previous;

            GUI.Box(new Rect(8, top + height + 4, width, 25), string.Empty);
            GUI.Label(new Rect(16, top + height + 6, width - 16, 22), new GUIContent(_voiceReport,
                "For virtual sources, check Max Real Voices in Unity Audio settings. For dropped sounds, check Spatial Range and available slots."));
        }

        private readonly GUIContent _casterLabel = new GUIContent();

        private void DrawRoster()
        {
            if (!_ready) return;
            const float width = 316f;
            const float listTop = 238f;
            var rows = _casters.Count + _targets.Count;
            const float top = 8f + SampleRecording.BarHeight;
            var height = Mathf.Min(Screen.height - top - 8f, listTop + 6f + 24f * rows);
            var left = Screen.width - width - 8f;
            GUI.BeginGroup(new Rect(left, top, width, height));
            GUI.Box(new Rect(0, 0, width, height),
                $"Roster   ·   {_casters.Count} casters, {_targets.Count} targets");
            var y = 26f;
            y = DrawChoice(y, "Aura", _auraLibrary, ref _auraChoice,
                ElementName(_auraLibrary, _auraChoice));
            y = DrawChoice(y, "Charge", _chargeLibrary, ref _chargeChoice, string.Empty);
            GUI.enabled = _auraLibrary.Length > 0 && _chargeLibrary.Length > 0;
            if (GUI.Button(new Rect(8, y, width - 16, 24), new GUIContent("Add a caster",
                "The Aura selection sets the new caster’s bed and flight sound. Existing casters keep their presets."))) AddCaster();
            GUI.enabled = true;
            y += 30f;
            y = DrawBodyChoice(y, "Armour", _armourLibrary, ref _armourChoice);
            GUI.enabled = _targetPrefab && _armourLibrary != null && _armourLibrary.Length > 0;
            if (GUI.Button(new Rect(8, y, width - 16, 24), new GUIContent("Add a target",
                _targetPrefab ? "Create a Spell Target with the selected armour. It uses the shared audio pools."
                              : "Assign the Spell Target prefab on SpellCaster3D to enable this button."))) AddTarget();
            GUI.enabled = true;
            y += 32f;

            var list = new Rect(4, y, width - 8, Mathf.Max(24f, height - y - 6f));
            _rosterScroll = GUI.BeginScrollView(list, _rosterScroll,
                new Rect(0, 0, width - 28, rows * 24f));
            var row = 0f;
            var now = PooledEmitter.Now;
            var next = FirstReadyCaster(now);
            for (var i = 0; i < _casters.Count; i++)
            {
                var caster = _casters[i];
                _casterLabel.text = caster.Name;
                _casterLabel.tooltip = caster.FlightDescription;
                GUI.Label(new Rect(4, row, 146, 22), _casterLabel);
                var state = caster.Ready(now) && caster.InFlight == 0 ? "ready" : caster.State;
                if (caster == next) state = caster.InFlight > 0 ? $"next · {caster.InFlight} flying" : "next";
                GUI.Label(new Rect(150, row, 90, 22), state);
                GUI.enabled = _casters.Count > 1;
                if (GUI.Button(new Rect(width - 52, row, 24, 22), "x"))
                {
                    GUI.enabled = true;
                    RemoveCaster(i);
                    break;
                }
                GUI.enabled = true;
                row += 24f;
            }
            for (var i = 0; i < _targets.Count; i++)
            {
                var target = _targets[i];
                GUI.Label(new Rect(4, row, 150, 22), target.Name);
                if (GUI.Button(new Rect(150, row, 60, 22), "cast")) CastAtTarget(i);
                GUI.enabled = _targets.Count > 1;
                if (GUI.Button(new Rect(width - 52, row, 24, 22), "x"))
                {
                    GUI.enabled = true;
                    RemoveTarget(i);
                    break;
                }
                GUI.enabled = true;
                row += 24f;
            }
            GUI.EndScrollView();
            GUI.EndGroup();
        }

        private float DrawChoice(float y, string label, CsoundUnityPreset[] library, ref int choice,
                                 string suffix)
        {
            var count = library == null ? 0 : library.Length;
            GUI.Label(new Rect(8, y, 300, 22), label + ": " + PresetLabel(library, choice) + suffix);
            GUI.enabled = count > 0;
            if (GUI.Button(new Rect(8, y + 22, 26, 22), "<")) choice = choice < 0 ? count - 1 : choice - 1;
            if (GUI.Button(new Rect(38, y + 22, 26, 22), ">")) choice = choice + 1 == count ? -1 : choice + 1;
            GUI.enabled = true;
            GUI.Label(new Rect(70, y + 22, 200, 22), count == 0 ? "no preset found"
                : choice < 0 ? "per spawn" : (choice + 1) + " of " + count);
            return y + 48f;
        }

        private float DrawBodyChoice(float y, string label, ImpactBodyAsset[] library, ref int choice)
        {
            var count = library == null ? 0 : library.Length;
            var name = count == 0 ? "none" : choice < 0 ? "Random" : PrettyBodyName(library[choice].name);
            GUI.Label(new Rect(8, y, 300, 22), label + ": " + name);
            GUI.enabled = count > 0;
            if (GUI.Button(new Rect(8, y + 22, 26, 22), "<")) choice = choice < 0 ? count - 1 : choice - 1;
            if (GUI.Button(new Rect(38, y + 22, 26, 22), ">")) choice = choice + 1 == count ? -1 : choice + 1;
            GUI.enabled = true;
            GUI.Label(new Rect(70, y + 22, 200, 22), count == 0 ? "no body found"
                : choice < 0 ? "per spawn" : (choice + 1) + " of " + count);
            return y + 48f;
        }

        private static string ElementName(CsoundUnityPreset[] library, int choice)
        {
            if (library == null || library.Length == 0 || choice < 0) return string.Empty;
            var element = Mathf.RoundToInt(PresetValue(library[choice], "element", 0));
            return element >= 0 && element < ElementNames.Length ? " · " + ElementNames[element] : string.Empty;
        }

        #endregion
    }
}
