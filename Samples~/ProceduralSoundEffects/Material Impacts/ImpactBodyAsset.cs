// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Canonical append-only material IDs matching <c>MakeImpactBody</c> in
    /// <c>Shared/UDOs/Impacts.udo</c> and the <c>materialA</c>/<c>materialB</c> comboboxes of
    /// <c>MaterialImpacts.csd</c>. Existing numeric values are frozen so saved presets and scenes
    /// remain valid when new materials are added later.
    /// </summary>
    public enum ImpactPairMaterial
    {
        Metal = 0,
        Wood = 1,
        Glass = 2,
        Stone = 3,
        Plastic = 4,
        Leather = 5,
        Ceramic = 6,
        Rubber = 7,
        Granular = 8,
        Cardboard = 9,
        Fabric = 10,
        Ice = 11,
        Water = 12
    }

    /// <summary>
    /// Built-in physical body templates matching <c>ImpactBodyPreset(0..23)</c> in
    /// <c>Shared/UDOs/Impacts.udo</c> (used by <c>instr 10</c> and for quick Inspector seeding).
    /// </summary>
    public enum ImpactPairPresetId
    {
        WoodBlock = 0,
        MetalWasher = 1,
        Pebble = 2,
        StoneBlock = 3,
        GlassTumbler = 4,
        CeramicMug = 5,
        PlasticBlock = 6,
        LeatherGlove = 7,
        WoodPanel = 8,
        SteelPlate = 9,
        StoneSlab = 10,
        GlassBottle = 11,
        CeramicPlate = 12,
        PlasticBin = 13,
        LeatherBag = 14,
        Basketball = 15,
        BouncyBall = 16,
        GravelBed = 17,
        PackedDirt = 18,
        CardboardBox = 19,
        ClothCushion = 20,
        IceSlab = 21,
        WaterPuddle = 22,
        WaterShield = 23
    }

    /// <summary>
    /// Authored settings for one colliding body. Treat preset values as sound design unless a
    /// measurement is documented. Field order mirrors <c>struct ImpactBody</c> in
    /// <c>Shared/UDOs/Impacts.udo</c> and <c>instr 11</c> of <c>MaterialImpacts.csd</c>.
    /// </summary>
    [Serializable]
    public struct ImpactBodyData
    {
        [Tooltip("Physical material synthesis family (canonical append-only ID 0..12).")]
        public ImpactPairMaterial material;

        [Tooltip("Fundamental body resonance in Hz (lower = larger/deeper object).")]
        [Range(25f, 6000f)] public float pitch;

        [Tooltip("Nominal 60 dB ring / splash decay time in seconds (up to 8 s for large gongs & bells).")]
        [Range(0.01f, 8.0f)] public float decay;

        [Tooltip("Spectral brightness / high-frequency damping balance (0 = dark, 1 = bright).")]
        [Range(0f, 1f)] public float brightness;

        [Tooltip("Effective inertial mass in kg (controls contact duration & reduced mass).")]
        [Range(0.005f, 200f)] public float mass;

        [Tooltip("Surface contact hardness (0.02 = water/soft cushion, 1 = rigid steel/glass).")]
        [Range(0.02f, 1f)] public float hardness;

        [Tooltip("Surface roughness, granular density, foam turbulence, or crackle (0..1).")]
        [Range(0f, 1f)] public float grain;

        [Tooltip("[Design] Output multiplier for this body after synthesis (0..8).")]
        [Range(0f, 8f)] public float level;

        /// <summary>
        /// Appends the 8 canonical p-fields (<c>material pitch decay brightness mass hardness grain level</c>)
        /// expected by <c>MaterialImpacts.csd</c> (<c>instr 11</c>) and <c>BreakingObjects.csd</c> (<c>instr 20</c>)
        /// in invariant culture. Single source of truth shared across all impact/fracture callers.
        /// </summary>
        public void AppendToScore(StringBuilder sb)
        {
            var c = Clamped();
            sb.Append(' ').Append((int)c.material);
            sb.Append(' ').Append(c.pitch.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.decay.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.brightness.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.mass.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.hardness.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.grain.ToString("0.#####", CultureInfo.InvariantCulture));
            sb.Append(' ').Append(c.level.ToString("0.#####", CultureInfo.InvariantCulture));
        }

        /// <summary>Default breakability rule for a material family (excludes Water, Rubber, and Granular).</summary>
        public static bool IsMaterialBreakableByDefault(ImpactPairMaterial material)
        {
            return material != ImpactPairMaterial.Water
                && material != ImpactPairMaterial.Rubber
                && material != ImpactPairMaterial.Granular;
        }

        /// <summary>Returns a copy clamped to the exact safe physical ranges enforced by <c>MakeImpactBody</c> in Csound.</summary>
        public ImpactBodyData Clamped()
        {
            return new ImpactBodyData
            {
                material = material,
                pitch = Mathf.Clamp(pitch, 25f, 6000f),
                decay = Mathf.Clamp(decay, 0.01f, 8.0f),
                brightness = Mathf.Clamp01(brightness),
                mass = Mathf.Clamp(mass, 0.005f, 200f),
                hardness = Mathf.Clamp(hardness, 0.02f, 1f),
                grain = Mathf.Clamp01(grain),
                level = Mathf.Clamp(level, 0f, 8f)
            };
        }

        /// <summary>
        /// Returns a geometrically scaled copy matching <c>ScaleImpactBody</c> in
        /// <c>Impacts.udo</c>: larger <paramref name="sizeScale"/> lowers pitch inversely
        /// while keeping mass independent so designers can tune size and weight separately.
        /// </summary>
        public ImpactBodyData Scaled(float sizeScale, float ringScale = 1f, float levelScale = 1f)
        {
            var s = Mathf.Clamp(sizeScale, 0.25f, 4f);
            var r = Mathf.Clamp(ringScale, 0.15f, 4f);
            var g = Mathf.Clamp(levelScale, 0.1f, 4f);
            var copy = this;
            copy.pitch = pitch / s;
            copy.decay = decay * r;
            copy.level = level * g;
            return copy.Clamped();
        }

        /// <summary>
        /// Exact C# mirror of <c>ImpactBodyPreset(0..23)</c> in <c>Shared/UDOs/Impacts.udo</c>.
        /// </summary>
        public static ImpactBodyData FromPresetId(ImpactPairPresetId preset)
        {
            switch (preset)
            {
                case ImpactPairPresetId.WoodBlock:    return Make(ImpactPairMaterial.Wood,      142f,    0.110f, 0.38f,  0.18f,  0.70f, 0.24f, 1.85f);
                case ImpactPairPresetId.MetalWasher:  return Make(ImpactPairMaterial.Metal,    1765f,    0.364f, 0.71f,  0.075f, 0.99f, 0.06f, 2.00f);
                case ImpactPairPresetId.Pebble:       return Make(ImpactPairMaterial.Stone,    1180f,    0.058f, 0.68f,  0.18f,  0.93f, 0.45f, 1.50f);
                case ImpactPairPresetId.StoneBlock:   return Make(ImpactPairMaterial.Stone,     275f,    0.078f, 0.64f,  4.00f,  0.91f, 0.60f, 1.00f);
                case ImpactPairPresetId.GlassTumbler: return Make(ImpactPairMaterial.Glass,     620f,    0.440f, 0.72f,  0.22f,  0.97f, 0.04f, 1.55f);
                case ImpactPairPresetId.CeramicMug:   return Make(ImpactPairMaterial.Ceramic,   820f,    0.210f, 0.56f,  0.28f,  0.93f, 0.14f, 1.50f);
                case ImpactPairPresetId.PlasticBlock: return Make(ImpactPairMaterial.Plastic,   430f,    0.068f, 0.52f,  0.09f,  0.80f, 0.07f, 1.55f);
                case ImpactPairPresetId.LeatherGlove: return Make(ImpactPairMaterial.Leather,   205f,    0.044f, 0.48f,  0.18f,  0.36f, 0.44f, 2.55f);
                case ImpactPairPresetId.WoodPanel:    return Make(ImpactPairMaterial.Wood,       58.4f,  0.205f, 0.28f, 12.0f,   0.58f, 0.28f, 1.05f);
                case ImpactPairPresetId.SteelPlate:   return Make(ImpactPairMaterial.Metal,     182.94f, 0.780f, 0.79f,  5.0f,   0.95f, 0.12f, 0.76f);
                case ImpactPairPresetId.StoneSlab:    return Make(ImpactPairMaterial.Stone,     165f,    0.092f, 0.64f, 24.0f,   0.90f, 0.58f, 1.00f);
                case ImpactPairPresetId.GlassBottle:  return Make(ImpactPairMaterial.Glass,     340f,    0.360f, 0.62f,  0.48f,  0.96f, 0.04f, 1.65f);
                case ImpactPairPresetId.CeramicPlate: return Make(ImpactPairMaterial.Ceramic,   560f,    0.250f, 0.58f,  0.65f,  0.92f, 0.16f, 1.50f);
                case ImpactPairPresetId.PlasticBin:   return Make(ImpactPairMaterial.Plastic,   250f,    0.095f, 0.46f,  0.42f,  0.75f, 0.08f, 1.50f);
                case ImpactPairPresetId.LeatherBag:   return Make(ImpactPairMaterial.Leather,   150f,    0.054f, 0.44f,  1.60f,  0.24f, 0.48f, 2.75f);
                case ImpactPairPresetId.Basketball:   return Make(ImpactPairMaterial.Rubber,    108f,    0.240f, 0.58f,  0.62f,  0.44f, 0.22f, 1.35f);
                case ImpactPairPresetId.BouncyBall:   return Make(ImpactPairMaterial.Rubber,    285f,    0.095f, 0.48f,  0.08f,  0.54f, 0.18f, 1.50f);
                case ImpactPairPresetId.GravelBed:    return Make(ImpactPairMaterial.Granular,  185f,    0.155f, 0.70f, 45.0f,   0.46f, 0.78f, 1.45f);
                case ImpactPairPresetId.PackedDirt:   return Make(ImpactPairMaterial.Granular,  118f,    0.090f, 0.34f, 80.0f,   0.32f, 0.48f, 1.75f);
                case ImpactPairPresetId.CardboardBox: return Make(ImpactPairMaterial.Cardboard, 168f,    0.062f, 0.44f,  0.32f,  0.48f, 0.38f, 1.75f);
                case ImpactPairPresetId.ClothCushion: return Make(ImpactPairMaterial.Fabric,    130f,    0.065f, 0.34f,  1.20f,  0.14f, 0.62f, 2.30f);
                case ImpactPairPresetId.IceSlab:      return Make(ImpactPairMaterial.Ice,       320f,    0.155f, 0.74f,  6.00f,  0.93f, 0.48f, 1.40f);
                case ImpactPairPresetId.WaterPuddle:  return Make(ImpactPairMaterial.Water,     440f,    0.460f, 0.62f,  6.0f,   0.16f, 0.60f, 1.60f);
                case ImpactPairPresetId.WaterShield:  return Make(ImpactPairMaterial.Water,     520f,    0.480f, 0.72f,  8.0f,   0.22f, 0.72f, 1.55f);
                default:                              return Make(ImpactPairMaterial.Wood,      142f,    0.110f, 0.38f,  0.18f,  0.70f, 0.24f, 1.85f);
            }
        }

        /// <summary>
        /// Reads Body A (default) or Body B (<paramref name="readBodyB"/> = true) out of a
        /// <see cref="CsoundUnityPreset"/> authored with <c>MaterialImpacts.csd</c>.
        /// </summary>
        public static ImpactBodyData FromCsoundPreset(CsoundUnityPreset preset, bool readBodyB = false)
        {
            var fallback = FromPresetId(readBodyB ? ImpactPairPresetId.WoodPanel : ImpactPairPresetId.WoodBlock);
            if (preset == null) return fallback;

            var s = readBodyB ? "B" : "A";
            var matIdx = Mathf.Clamp(Mathf.RoundToInt(ReadChannel(preset, "material" + s, (float)fallback.material)), 0, 12);
            return new ImpactBodyData
            {
                material = (ImpactPairMaterial)matIdx,
                pitch = ReadChannel(preset, "pitch" + s, fallback.pitch),
                decay = ReadChannel(preset, "decay" + s, fallback.decay),
                brightness = ReadChannel(preset, "bright" + s, fallback.brightness),
                mass = ReadChannel(preset, "mass" + s, fallback.mass),
                hardness = ReadChannel(preset, "hard" + s, fallback.hardness),
                grain = ReadChannel(preset, "grain" + s, fallback.grain),
                level = ReadChannel(preset, "level" + s, fallback.level)
            }.Clamped();
        }

        private static ImpactBodyData Make(
            ImpactPairMaterial mat, float pitch, float decay, float bright,
            float mass, float hard, float grain, float level)
        {
            return new ImpactBodyData
            {
                material = mat,
                pitch = pitch,
                decay = decay,
                brightness = bright,
                mass = mass,
                hardness = hard,
                grain = grain,
                level = level
            };
        }

        private static float ReadChannel(CsoundUnityPreset preset, string channel, float fallback)
        {
            if (preset == null || preset.channels == null) return fallback;
            var found = preset.channels.Find(c => c.channel == channel);
            return found == null ? fallback : (float)found.CsoundValue;
        }
    }

    /// <summary>
    /// Controls eligibility in the Breaking Objects browser. In a 3D scene the presence of
    /// <c>BreakableSurface</c> on a prop determines whether that prop can break.
    /// </summary>
    public enum ImpactBreakability
    {
        /// <summary>Follows <see cref="ImpactBodyData.IsMaterialBreakableByDefault"/> (breakable except Water/Rubber/Granular).</summary>
        Auto = 0,
        /// <summary>Always selectable as a breakable object.</summary>
        Breakable = 1,
        /// <summary>Selectable only as the landing surface in the 2D browser.</summary>
        Unbreakable = 2
    }

    /// <summary>
    /// Reusable ScriptableObject defining the physical acoustic properties of a material/object
    /// (e.g., Basketball, Steel Bucket, Oak Floor, Pond Water) shared across any number of
    /// <see cref="ImpactSurface"/> GameObjects in a project.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewImpactBody",
        menuName = "CsoundUnity/Procedural SFX/Impact Body Asset",
        order = 100)]
    public sealed class ImpactBodyAsset : ScriptableObject
    {
        [Tooltip("Physical acoustic parameters sent to MaterialImpacts.csd (instr 11).")]
        public ImpactBodyData body = ImpactBodyData.FromPresetId(ImpactPairPresetId.WoodBlock);

        [Tooltip("In Breaking Objects, Auto follows the material default. Breakable adds this profile to Object. Unbreakable leaves it available only under Surface.")]
        public ImpactBreakability breakability = ImpactBreakability.Auto;

        /// <summary>True when this asset represents an object that can fracture/shatter.</summary>
        public bool IsBreakable => breakability == ImpactBreakability.Breakable
            || (breakability == ImpactBreakability.Auto && ImpactBodyData.IsMaterialBreakableByDefault(Resolve().material));

        [Header("Optional Authoring Helpers")]
        [Tooltip("Built-in template applied when invoking 'Apply Built-In Template' from the context menu.")]
        [SerializeField] private ImpactPairPresetId _templatePreset = ImpactPairPresetId.WoodBlock;

        [Tooltip("Optional CsoundUnityPreset saved from MaterialImpacts.csd.")]
        [SerializeField] private CsoundUnityPreset _sourcePreset;

        [Tooltip("Read Body B channels instead of Body A channels when importing from Source Preset.")]
        [SerializeField] private bool _readBodyBFromPreset;

        [Tooltip("When enabled and Source Preset is assigned, Resolve() reads directly from the CsoundUnityPreset at runtime.")]
        [SerializeField] private bool _liveFromSourcePreset;

        /// <summary>Returns the active physical body parameters for this asset.</summary>
        public ImpactBodyData Resolve()
        {
            if (_liveFromSourcePreset && _sourcePreset != null)
                return ImpactBodyData.FromCsoundPreset(_sourcePreset, _readBodyBFromPreset);
            return body.Clamped();
        }

        [ContextMenu("Apply Built-In Template")]
        private void ApplyBuiltInTemplate()
        {
            body = ImpactBodyData.FromPresetId(_templatePreset);
            NotifyEdit();
        }

        [ContextMenu("Load From Csound Preset")]
        private void LoadFromCsoundPreset()
        {
            if (_sourcePreset == null)
            {
                Debug.LogWarning("ImpactBodyAsset has no Source Preset assigned.", this);
                return;
            }
            body = ImpactBodyData.FromCsoundPreset(_sourcePreset, _readBodyBFromPreset);
            NotifyEdit();
        }

        // OnValidate can run on a loading thread. Browsers update their UI on the main thread.
        private static int _editVersion;
        internal static int EditVersion => System.Threading.Volatile.Read(ref _editVersion);

        private static void NotifyEdit() => System.Threading.Interlocked.Increment(ref _editVersion);

        private void OnValidate()
        {
            body = body.Clamped();
            NotifyEdit();
        }
    }
}
