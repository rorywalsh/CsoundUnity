// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Selects which launch audio layers fire when a caster releases a charged spell.
    /// </summary>
    public enum SpellLaunchAudioMode
    {
        /// <summary>Play both EnergyCharge's preset Discharge and SpellRouting's Throw whoosh.</summary>
        ThrowAndDischarge = 0,
        /// <summary>Play only EnergyCharge's preset Discharge (6 styles: Coil, Railgun, Turbine, Crystal, Void, Laser).</summary>
        DischargeOnly = 1,
        /// <summary>Play only SpellRouting's 0.25 s filtered-noise Throw whoosh.</summary>
        ThrowOnly = 2
    }

    /// <summary>
    /// Orchestrates the Spell Forge 3D combat arena using <b>four fixed shared CsoundUnity engines</b>
    /// and reusable 3D <see cref="CsoundUnityChild"/> pools — zero <see cref="CsoundUnity"/> or
    /// <see cref="AudioSource"/> components live on individual casters or targets:
    /// <list type="number">
    ///   <item><b>EnergyChargeVoices</b> (<c>EnergyCharge.csd</c>, 8 pooled <c>charge_1..8</c> children):
    ///     charge wind-up &amp; optional preset discharge following the caster.</item>
    ///   <item><b>ElementalAuraVoices</b> (<c>ElementalAura.csd</c>, 16 pooled <c>aura_1..16</c> children):
    ///     up to 8 continuous caster beds. Target bursts use the remaining slots.</item>
    ///   <item><b>ImpactAudioEngine</b> (<c>MaterialImpacts.csd</c>, 16 pooled <c>impact_1..16</c> children):
    ///     the ringing body follows the struck target. The projectile supplies silent contact.</item>
    ///   <item><b>SpellLaunchVoices + SpellFlightVoices</b> (<c>SpellRouting.csd</c>, 8 <c>launch_1..8</c> + 8 <c>flight_1..8</c> + Doppler):
    ///     throw whooshes following launching casters and Doppler flight voices following flying orbs.</item>
    /// </list>
    /// All four engines send dry 3D audio to the shared Unity
    /// <see cref="AudioReverbFilter"/> on the <see cref="AudioListener"/>. New actors reuse the existing audio pools.
    /// <para>
    /// Core orchestration and audio lifecycle live here; IMGUI presentation lives in <c>SpellCaster3D.UI.cs</c>.
    /// </para>
    /// </summary>
    public sealed partial class SpellCaster3D : MonoBehaviour
    {
        // How long the caster waits for its pools before it reports that one did not come up.
        private const float ReadyTimeoutSeconds = 10f;

        private SpellDefinition[] _resolvedDefinitions;

        // The two casters demonstrate these recipes by name. The shared catalog is sorted by name,
        // so a position would follow whichever asset happens to sort first.
        private static readonly string[] DemoSpellNames = { "Chrono Shard", "Plasma Lance" };

        [Header("Shared Audio Pools")]
        [Tooltip("Shared EnergyCharge.csd pool (charge_1..8): charge wind-up & preset discharge following the caster.")]
        [SerializeField] private EnergyChargeVoices _chargeVoices;

        [Tooltip("Shared ElementalAura.csd pool (aura_1..16): continuous 3D caster beds + target impact bursts.")]
        [SerializeField] private ElementalAuraVoices _auraVoices;

        [Tooltip("Shared MaterialImpacts.csd pool (impact_1..16): physical armour strikes following struck targets.")]
        [SerializeField] private ImpactAudioEngine _impactEngine;

        [Tooltip("Shared SpellRouting.csd launch pool (launch_1..8): throw whooshes following launching casters.")]
        [SerializeField] private SpellLaunchVoices _launchVoices;

        [Tooltip("Shared SpellRouting.csd flight pool (flight_1..8 + CsoundUnityDoppler): per-orb voices shaped by the caster’s aura preset.")]
        [SerializeField] private SpellFlightVoices _flightVoices;

        [Header("Authored Scene Actors & Initial Presets")]
        [Tooltip("The two starting caster roots, in the same order as their projectiles and spells.")]
        [SerializeField] private Transform[] _initialCasters;
        [Tooltip("One Spell Projectile scene instance per starting caster, in matching order.")]
        [SerializeField] private SpellProjectile[] _initialProjectiles;
        [Tooltip("Drag the Spell Projectile prefab here. The arena creates spare orbs from it up to Max Orbs.")]
        [SerializeField] private SpellProjectile _projectilePrefab;
        [Tooltip("Optional shared SpellDefinition assets overriding initial authored casters (index 0..1) so 2D SpellForge and 3D SpellForge3D share identical spell identities.")]
        [SerializeField] private SpellDefinition[] _spellDefinitions;
        [Tooltip("Initial ElementalAura presets assigned to the two authored casters (used when SpellDefinitions entry is absent).")]
        [SerializeField] private CsoundUnityPreset[] _auraPresets;
        [Tooltip("Initial EnergyCharge presets assigned to the two authored casters (used when SpellDefinitions entry is absent).")]
        [SerializeField] private CsoundUnityPreset[] _chargePresets;

        [Header("Targets")]
        [Tooltip("Scene instances in roster order. Set each target's Profile and Impact Force on its SpellTarget component.")]
        [SerializeField] private SpellTarget[] _initialTargets = Array.Empty<SpellTarget>();
        [Tooltip("Drag the Spell Target prefab here. Add a target creates a fresh instance with the selected Armour profile.")]
        [SerializeField] private SpellTarget _targetPrefab;

        [Header("Casting, Launch & Pool Policy")]
        [Tooltip("Choose whether releasing a spell plays SpellRouting Throw, EnergyCharge Discharge, or both.")]
        [SerializeField] private SpellLaunchAudioMode _launchAudioMode = SpellLaunchAudioMode.ThrowAndDischarge;

        [Tooltip("Policy applied across all 3D pools when every slot is busy (DropAndWarn never cuts ringing tails or falls back to 2D).")]
        [SerializeField] private PoolFullPolicy _poolFullPolicy = PoolFullPolicy.DropAndWarn;

        [Tooltip("How fast a spell crosses the ground, in world units per second.")]
        [SerializeField, Range(4f, 40f)] private float _spellSpeed = 12f;

        [Tooltip("Maximum projectiles allowed in flight at once.")]
        [SerializeField, Range(2, 64)] private int _maxOrbs = 32;

        [Tooltip("Optional WAV recorder bar drawn above the left HUD panel.")]
        [SerializeField] private SampleRecording _recording;

        private static readonly string[] ElementNames = { "Fire", "Ice", "Water", "Wind", "Earth", "Arcane" };

        private sealed class Caster
        {
            public int Id;
            public string Name;
            public Transform Root;
            public AuraBedSettings AuraSettings;
            public string FlightDescription;
            public EnergyChargeSettings ChargeSettings;
            public int Element;
            public SpellProjectile Orb;
            public float LaunchColour;
            public float Windup;
            public SpellDefinition Definition;
            public bool Charging;
            public ChargeLease ChargeLease = ChargeLease.Invalid;
            public SpellProjectile WaitingFor;
            public double FreeAt;
            public int InFlight;
            public bool Gone;

            public bool Ready(double now) => !Charging && WaitingFor == null && now >= FreeAt;
            public string State => Charging ? "charging"
                : WaitingFor != null ? "in flight"
                : InFlight > 0 ? "in flight " + InFlight
                : "cooldown";
        }

        private sealed class Target
        {
            public int Id;
            public string Name;
            public Transform Root;
            public bool Gone;
        }

        private readonly List<Caster> _casters = new List<Caster>();
        private readonly List<Target> _targets = new List<Target>();
        private readonly Dictionary<int, Caster> _casterById = new Dictionary<int, Caster>();
        private readonly List<SpellProjectile> _spareOrbs = new List<SpellProjectile>();
        private readonly System.Random _random = new System.Random();

        private CsoundUnityPreset[] _auraLibrary;
        private CsoundUnityPreset[] _chargeLibrary;
        private ImpactBodyAsset[] _armourLibrary;
        private static readonly Color32[] ElementColours = {
            new Color32(245, 112, 55, 255), new Color32(114, 206, 255, 255),
            new Color32(52, 177, 174, 255), new Color32(187, 225, 201, 255),
            new Color32(180, 138, 82, 255), new Color32(180, 115, 245, 255)
        };
        private int _lastAura = -1, _lastCharge = -1, _lastArmour = -1;
        private int _auraChoice = -1;
        private int _chargeChoice = -1;
        private int _armourChoice = -1;
        private int _nextId;
        private int _spawnedCasters;
        private int _spawnedTargets;
        private int _droppedOrbs;
        private int _orbCount;
        // Said once: a target on top of a caster is a layout problem, not a passing state.
        private bool _warnedCoincident;
        private readonly List<string> _virtualNames = new List<string>();
        private string _voiceReport = string.Empty;
#if !UNITY_WEBGL || UNITY_EDITOR
        private double _nextVoiceScan;
#endif

        private Camera _camera;
        private bool _ready;
        private bool _visible = true;
        private int _auraDb = -9;
        private bool _auraMuted;
        private bool _chargeMuted;
        private bool _launchMuted;
        private bool _flightMuted;
        private bool _burstMuted;
        private bool _impactMuted;
        private bool _showGuide;
        private bool _autoCast;
        private bool _freeFire;
        private float _averagePause = 1.5f;
        private float _reload = 0.6f;
        private GUIStyle _actorLabel;
        private Vector2 _rosterScroll;

        private IEnumerator Start()
        {
            _tint = new MaterialPropertyBlock();
            _camera = Camera.main;

            if (_initialCasters == null || _initialCasters.Length != 2 || !_initialCasters[0] || !_initialCasters[1] ||
                _initialProjectiles == null || _initialProjectiles.Length != 2 || !_initialProjectiles[0] ||
                !_initialProjectiles[1] || _initialProjectiles[0] == _initialProjectiles[1] ||
                !_initialProjectiles[0].gameObject.scene.IsValid() || !_initialProjectiles[1].gameObject.scene.IsValid())
            {
                Debug.LogError("Assign two starting casters and two distinct Spell Projectile instances in the same order.", this);
                yield break;
            }
            if (!_projectilePrefab || _projectilePrefab.gameObject.scene.IsValid())
            {
                Debug.LogError("Assign the Spell Projectile asset from Shared/Prefabs to Projectile Prefab.", this);
                yield break;
            }
            _orbCount = _initialProjectiles.Length;
            foreach (var projectile in _initialProjectiles)
                projectile.Initialize(OnFlightFinished);

            var targetColours = new[] { new Color32(159, 177, 190, 255), new Color32(159, 103, 55, 255),
                new Color32(117, 223, 210, 255), new Color32(122, 119, 130, 255) };
            for (var i = 0; i < _initialTargets.Length; i++)
            {
                if (_initialTargets[i]) Tint(_initialTargets[i].gameObject, targetColours[i % targetColours.Length]);
            }

            if (!_chargeVoices) _chargeVoices = GetComponentInChildren<EnergyChargeVoices>(true);
            if (!_auraVoices) _auraVoices = GetComponentInChildren<ElementalAuraVoices>(true);
            if (!_impactEngine) _impactEngine = GetComponentInChildren<ImpactAudioEngine>(true);
            if (!_launchVoices) _launchVoices = GetComponentInChildren<SpellLaunchVoices>(true);
            if (!_flightVoices) _flightVoices = GetComponentInChildren<SpellFlightVoices>(true);

            if (!_chargeVoices || !_auraVoices || !_impactEngine)
            {
                Debug.LogError("SpellCaster3D requires EnergyChargeVoices, ElementalAuraVoices, and ImpactAudioEngine.", this);
                yield break;
            }

            yield return WaitUntilReady(
                () => _chargeVoices.IsReady && _auraVoices.IsReady && _impactEngine.IsReady,
                "the charge, aura and impact pools");
            if (!_chargeVoices.IsReady || !_auraVoices.IsReady || !_impactEngine.IsReady) yield break;

            if (_launchVoices != null)
            {
                yield return WaitUntilReady(() => _launchVoices.IsReady, "the launch pool");
                if (!_launchVoices.IsReady) yield break;
            }

            if (_flightVoices != null)
            {
                yield return WaitUntilReady(() => _flightVoices.IsReady, "the flight pool");
                if (!_flightVoices.IsReady) yield break;
            }

            ApplyPoolPolicy(_poolFullPolicy);
            ApplyAuraLevel();

            for (var actor = 0; actor < _initialCasters.Length; actor++) AddAuthoredCaster(actor);
            foreach (var target in _initialTargets)
                if (target) RegisterTarget(target);

            LoadPresetLibraries();
            _ready = true;
        }

        /// <summary>
        /// Waits for a pool to come up, and gives up with a message instead of waiting for the rest
        /// of the run: a Csound instance that fails to compile never reports ready, and a silent
        /// scene says nothing about why.
        /// </summary>
        private IEnumerator WaitUntilReady(Func<bool> ready, string what)
        {
            var deadline = Time.realtimeSinceStartup + ReadyTimeoutSeconds;
#if UNITY_WEBGL && !UNITY_EDITOR
            var hosts = GetComponentsInChildren<CsoundUnity>(true);
#endif
            while (!ready())
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                foreach (var host in hosts)
                    if (host && host.IsWaitingForUserGesture)
                        deadline = Time.realtimeSinceStartup + ReadyTimeoutSeconds;
#endif
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogError($"SpellCaster3D: {what} did not come up within {ReadyTimeoutSeconds:0} s. " +
                                   "Check that the scene's CsoundUnity instances compiled.", this);
                    yield break;
                }
                yield return null;
            }
        }

        private void ApplyPoolPolicy(PoolFullPolicy policy)
        {
            _poolFullPolicy = policy;
            if (_chargeVoices != null) _chargeVoices.FullPolicy = policy;
            if (_auraVoices != null) _auraVoices.FullPolicy = policy;
            if (_impactEngine != null) _impactEngine.FullPolicy = policy;
            if (_launchVoices != null) _launchVoices.FullPolicy = policy;
            if (_flightVoices != null) _flightVoices.FullPolicy = policy;
        }

        #region roster

        /// <summary>
        /// The definitions driving the authored casters: the ones assigned in the inspector, or the
        /// assets the sample ships, which is how the 2D catalog and this arena name the same spell.
        /// </summary>
        private SpellDefinition[] ResolveDefinitions()
        {
            if (_resolvedDefinitions == null)
            {
                _resolvedDefinitions = _spellDefinitions != null && _spellDefinitions.Length > 0
                    ? _spellDefinitions
                    : SpellDefinition.LoadShared();
            }
            return _resolvedDefinitions;
        }

        // An array filled in the inspector is an author's running order, so there a caster takes the
        // entry at its own position. The shared catalog is matched by name instead.
        private SpellDefinition ResolveCasterDefinition(int actor)
        {
            var definitions = ResolveDefinitions();
            var authored = _spellDefinitions != null && _spellDefinitions.Length > 0;
            if (!authored && actor < DemoSpellNames.Length)
            {
                foreach (var candidate in definitions)
                {
                    if (candidate != null && candidate.spellName == DemoSpellNames[actor]) return candidate;
                }
            }
            return actor < definitions.Length ? definitions[actor] : null;
        }

        private void AddAuthoredCaster(int actor)
        {
            var def = ResolveCasterDefinition(actor);
            var auraPreset = def != null && def.auraPreset != null
                ? def.auraPreset
                : (_auraPresets != null && actor < _auraPresets.Length ? _auraPresets[actor] : null);
            var chargePreset = def != null && def.chargePreset != null
                ? def.chargePreset
                : (_chargePresets != null && actor < _chargePresets.Length ? _chargePresets[actor] : null);
            var auraSettings = AuraBedSettings.FromPreset(auraPreset);
            var chargeSettings = EnergyChargeSettings.FromPreset(chargePreset);

            Register(new Caster
            {
                Name = def != null && !string.IsNullOrWhiteSpace(def.spellName) ? def.spellName : _initialCasters[actor].name,
                Root = _initialCasters[actor],
                AuraSettings = auraSettings,
                ChargeSettings = chargeSettings,
                Element = def != null ? (int)def.element : auraSettings.element,
                Orb = _initialProjectiles[actor],
                Windup = def != null ? def.windupSeconds : (actor == 0 ? 0.65f : 1.15f),
                LaunchColour = def != null ? def.launchColour : actor,
                Definition = def
            }, auraPreset);
        }

        private void ApplyAuraLevel() => _auraVoices.SetBedGainDb(_auraMuted ? -60f : _auraDb);

        private void ToggleAura()
        {
            _auraMuted = !_auraMuted;
            ApplyAuraLevel();
        }

        private void ToggleCharge()
        {
            _chargeMuted = !_chargeMuted;
            _chargeVoices.SetChargeMuted(_chargeMuted);
        }

        private void ToggleLaunch()
        {
            _launchMuted = !_launchMuted;
            _chargeVoices.SetDischargeMuted(_launchMuted);
            if (_launchVoices) _launchVoices.SetThrowMuted(_launchMuted);
        }

        private void ToggleFlight()
        {
            if (!_flightVoices) return;
            _flightMuted = !_flightMuted;
            _flightVoices.SetFlightMuted(_flightMuted);
        }

        private void ToggleBurst()
        {
            _burstMuted = !_burstMuted;
            _auraVoices.SetBurstMuted(_burstMuted);
        }

        private void ToggleImpact()
        {
            _impactMuted = !_impactMuted;
            _impactEngine.SetImpactMuted(_impactMuted);
        }

        private void Register(Caster caster, CsoundUnityPreset auraPreset)
        {
            var preset = auraPreset != null ? auraPreset.presetName : "Default";
            caster.FlightDescription = $"{caster.Name} · {ElementNames[caster.AuraSettings.element]}\n" +
                                       $"Aura and flight: {preset}\nManual casts use the first available caster (next).";
            Tint(caster.Root.gameObject, ElementColours[caster.Element]);
            caster.Id = _nextId++;
            _casterById.Add(caster.Id, caster);
            _casters.Add(caster);
            _auraVoices.Bed(caster.Id, caster.Root, caster.AuraSettings);
        }

        private void RegisterTarget(SpellTarget hit, ImpactBodyAsset armour = null)
        {
            hit.BindToArena(_nextId++, _impactEngine, armour);
            var target = new Target { Id = hit.Id, Name = hit.name, Root = hit.transform };
            _targets.Add(target);
        }

        private void AddCaster()
        {
            var model = _casters[0].Root;
            var copy = Instantiate(model.gameObject, Place(true, _spawnedCasters), model.rotation, transform);
            _spawnedCasters++;
            copy.name = "Caster " + (_spawnedCasters + 2);

            var auraPreset = Pick(_auraLibrary, _auraChoice, ref _lastAura);
            var chargePreset = Pick(_chargeLibrary, _chargeChoice, ref _lastCharge);
            var auraSettings = AuraBedSettings.FromPreset(auraPreset);
            var chargeSettings = EnergyChargeSettings.FromPreset(chargePreset);
            var element = auraSettings.element;

            copy.name += " · " + auraPreset.presetName;

            Register(new Caster
            {
                Name = copy.name,
                Root = copy.transform,
                AuraSettings = auraSettings,
                ChargeSettings = chargeSettings,
                Element = element,
                Windup = 0.9f,
                LaunchColour = element / 5f
            }, auraPreset);
        }

        private void AddTarget()
        {
            if (!_targetPrefab) return;
            var target = Instantiate(_targetPrefab, Place(false, _spawnedTargets), _targetPrefab.transform.rotation, transform);
            _spawnedTargets++;

            var armour = Pick(_armourLibrary, _armourChoice, ref _lastArmour);
            target.name = $"Target {_initialTargets.Length + _spawnedTargets} · {PrettyBodyName(armour.name)}";
            var material = (int)armour.Resolve().material;
            Tint(target.gameObject, Color.HSVToRGB(Mathf.Repeat(0.10f + material * 0.618f, 1f), 0.45f, 0.85f));
            RegisterTarget(target, armour);
        }

        private Vector3 Place(bool caster, int index)
        {
            var column = index % 9;
            var row = index / 9;
            var x = -28f + 7f * column;
            return caster ? new Vector3(x, 1f, -7f - 7f * row) : new Vector3(x, 1f, 34f + 7f * row);
        }

        private void RemoveCaster(int index)
        {
            var caster = _casters[index];
            caster.Gone = true;
            if (caster.Orb != null) _spareOrbs.Add(caster.Orb);

            _auraVoices.StopBed(caster.Id);
            _auraVoices.DetachFrom(caster.Root);
            _chargeVoices.DetachFrom(caster.Root);
            if (_launchVoices != null) _launchVoices.DetachFrom(caster.Root);

            _casterById.Remove(caster.Id);
            _casters.RemoveAt(index);
            Destroy(caster.Root.gameObject);
        }

        private void RemoveTarget(int index)
        {
            var target = _targets[index];
            target.Gone = true;

            // Detach any ringing impact/burst emitters so their tails finish in world space.
            _impactEngine.DetachFrom(target.Root);
            _auraVoices.DetachFrom(target.Root);

            _targets.RemoveAt(index);
            Destroy(target.Root.gameObject);
        }

        private void LoadPresetLibraries()
        {
            _auraLibrary = Library(_auraVoices.CsdName);
            _chargeLibrary = Library(_chargeVoices.CsdName);
            var bodies = Resources.LoadAll<ImpactBodyAsset>("ImpactBodies");
            Array.Sort(bodies, (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.name, right.name));
            _armourLibrary = bodies;
        }

        private static CsoundUnityPreset[] Library(string csoundFileName)
        {
            var all = Resources.LoadAll<CsoundUnityPreset>("Presets");
            var mine = Array.FindAll(all, p => p != null && p.csoundFileName == csoundFileName);
            Array.Sort(mine, (left, right) =>
                StringComparer.OrdinalIgnoreCase.Compare(left.presetName, right.presetName));
            return mine;
        }

        private T Pick<T>(T[] library, int choice, ref int last)
        {
            if (choice >= 0) last = choice;
            else if (library.Length > 1 && last >= 0)
                last = (last + 1 + _random.Next(library.Length - 1)) % library.Length;
            else last = _random.Next(library.Length);
            return library[last];
        }

        private static string PrettyBodyName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Body";
            var idx = raw.IndexOf('_');
            return (idx >= 0 && idx < raw.Length - 1 ? raw.Substring(idx + 1) : raw).Replace('_', ' ');
        }

        private MaterialPropertyBlock _tint;
        private void Tint(GameObject actor, Color colour)
        {
            var renderer = actor.GetComponentInChildren<Renderer>(true);
            if (renderer == null) return;
            renderer.GetPropertyBlock(_tint);
            _tint.SetColor("_Color", colour);
            _tint.SetColor("_BaseColor", colour);
            renderer.SetPropertyBlock(_tint);
        }

        // The value as the preset stores it: for a combobox the 0-based index of its options, which
        // is how the arena names an element, in either Cabbage dialect.
        private static float PresetValue(CsoundUnityPreset preset, string channel, float fallback)
        {
            if (preset == null || preset.channels == null) return fallback;
            var found = preset.channels.Find(c => c != null && c.channel == channel);
            return found == null ? fallback : found.value;
        }

        private static string PresetLabel(CsoundUnityPreset[] library, int index)
        {
            if (library == null || library.Length == 0) return "none";
            return index < 0 ? "Random" : library[index].presetName;
        }

        #endregion

        #region casting

        private void Update()
        {
            ScanVoices();
            if (!_ready || !_autoCast || _targets.Count == 0) return;
            var now = PooledEmitter.Now;
            foreach (var caster in _casters)
                if (caster.Ready(now)) Cast(caster, _targets[_random.Next(_targets.Count)]);
        }

        /// <summary>Launches from the first ready caster at a zero-based roster index. Ignores invalid indices and requests when no caster is ready.</summary>
        public void CastAtTarget(int index)
        {
            if (!_ready || index < 0 || index >= _targets.Count) return;
            var caster = FirstReadyCaster(PooledEmitter.Now);
            if (caster != null) Cast(caster, _targets[index]);
        }

        private Caster FirstReadyCaster(double now)
        {
            foreach (var caster in _casters)
                if (caster.Ready(now)) return caster;
            return null;
        }

        private void Cast(Caster caster, Target target)
        {
            caster.Charging = true;
            StartCoroutine(ChargeAndLaunch(caster, target));
        }

        private IEnumerator ChargeAndLaunch(Caster caster, Target target)
        {
            var started = PooledEmitter.Now;
            var lease = _chargeVoices.BeginCharge(caster.Root, caster.ChargeSettings);
            caster.ChargeLease = lease;
            var progress = 0f;

            while (PooledEmitter.Now - started < caster.Windup)
            {
                if (caster.Gone)
                {
                    if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: false, finalCharge: 0f);
                    caster.ChargeLease = ChargeLease.Invalid;
                    yield break;
                }
                progress = Mathf.Clamp01((float)((PooledEmitter.Now - started) / caster.Windup));
                if (lease.IsValid) _chargeVoices.UpdateCharge(lease, progress, charging: true);
                yield return null;
            }

            if (caster.Gone)
            {
                if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: false, finalCharge: 0f);
                caster.ChargeLease = ChargeLease.Invalid;
                yield break;
            }

            caster.Charging = false;
            caster.ChargeLease = ChargeLease.Invalid;

            if (target.Gone)
            {
                if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: false, finalCharge: 0f);
                yield break;
            }

            var projectile = TakeOrb(caster);
            if (projectile == null)
            {
                if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: false, finalCharge: 0f);
                _droppedOrbs++;
                caster.FreeAt = PooledEmitter.Now + _reload;
                yield break;
            }

            var origin = caster.Root.position;
            var flight = target.Root.position - origin;
            if (flight.sqrMagnitude < SpellDefinition.MinThrowDistance * SpellDefinition.MinThrowDistance)
            {
                // A zero velocity would leave the orb standing inside the caster until it expires,
                // so the wind-up fades out and nothing is thrown or heard.
                if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: false, finalCharge: 0f);
                caster.FreeAt = PooledEmitter.Now + _reload;
                if (!_warnedCoincident)
                {
                    _warnedCoincident = true;
                    Debug.LogWarning($"Caster {caster.Id} and its target are in the same place, " +
                                     "so there is nothing to throw at.", this);
                }
                yield break;
            }

            // Release charge and optionally trigger the caster's EnergyCharge Discharge &/or SpellRouting Throw.
            var wantDischarge = _launchAudioMode == SpellLaunchAudioMode.ThrowAndDischarge
                             || _launchAudioMode == SpellLaunchAudioMode.DischargeOnly;
            var wantThrow = _launchAudioMode == SpellLaunchAudioMode.ThrowAndDischarge
                         || _launchAudioMode == SpellLaunchAudioMode.ThrowOnly;

            if (lease.IsValid) _chargeVoices.EndCharge(lease, fireDischarge: wantDischarge, finalCharge: Mathf.Max(0.85f, progress));
            if (wantThrow && _launchVoices != null) _launchVoices.Throw(caster.Root, caster.LaunchColour);

            projectile.Park(origin);
            var element = caster.Element;
            Tint(projectile.gameObject, ElementColours[element]);
            caster.WaitingFor = _freeFire ? null : projectile;
            var hasOverride = caster.Definition && caster.Definition.strikerOverride;
            projectile.Launch(origin, flight.normalized * _spellSpeed, caster.Id, element,
                              flight.magnitude / _spellSpeed + 1f,
                              caster.AuraSettings.pitch, caster.AuraSettings.brightness,
                              hasOverride, hasOverride ? caster.Definition.ResolveStriker() : default);
            caster.InFlight++;
            caster.FreeAt = PooledEmitter.Now + _reload;

            if (_flightVoices != null)
            {
                _flightVoices.Lend(projectile.transform, caster.LaunchColour,
                                   flight.magnitude / _spellSpeed + 1f, caster.AuraSettings);
            }
        }

        private SpellProjectile TakeOrb(Caster caster)
        {
            if (caster.Orb != null && !caster.Orb.Flying) return caster.Orb;
            foreach (var orb in _spareOrbs)
                if (!orb.Flying) return orb;
            if (_orbCount >= _maxOrbs) return null;
            var projectile = Instantiate(_projectilePrefab, transform);
            projectile.name = "Spare orb " + (_spareOrbs.Count + 1);
            projectile.Initialize(OnFlightFinished);
            _spareOrbs.Add(projectile);
            _orbCount++;
            return projectile;
        }

        private IEnumerable<SpellProjectile> AllOrbs()
        {
            foreach (var caster in _casters)
                if (caster.Orb != null) yield return caster.Orb;
            foreach (var orb in _spareOrbs) yield return orb;
        }

        private void OnFlightFinished(SpellProjectile projectile, int target)
        {
            if (_flightVoices != null) _flightVoices.Return(projectile.transform);
            if (_casterById.TryGetValue(projectile.Caster, out var caster))
            {
                caster.InFlight--;
                if (caster.WaitingFor == projectile)
                {
                    caster.WaitingFor = null;
                    caster.FreeAt = PooledEmitter.Now + _averagePause * (0.5 + _random.NextDouble());
                }
            }
            if (projectile.HitTarget) projectile.HitTarget.PlayBurst(_auraVoices, projectile);
        }

        #endregion

    }
}
