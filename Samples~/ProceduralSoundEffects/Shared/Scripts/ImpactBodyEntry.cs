// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>One row in the two impact browsers. Keep the asset live until a gesture starts.</summary>
    internal sealed class ImpactBodyEntry
    {
        private readonly ImpactBodyAsset _asset;
        private readonly ImpactBodyData _fallback;

        public readonly string Name;
        public readonly GUIContent Label;
        public int MaterialIndex { get; private set; }
        public bool IsBreakable { get; private set; }

        private ImpactBodyEntry(string name, string tooltip, ImpactBodyAsset asset, ImpactBodyData fallback)
        {
            Name = name;
            Label = new GUIContent(name, tooltip);
            _asset = asset;
            _fallback = fallback;
            UpdateCategory();
        }

        public ImpactBodyData Resolve() => _asset ? _asset.Resolve() : _fallback;

        private bool UpdateCategory()
        {
            var material = Resolve().material;
            var breakable = _asset ? _asset.IsBreakable : ImpactBodyData.IsMaterialBreakableByDefault(material);
            var changed = MaterialIndex != (int)material || IsBreakable != breakable;
            MaterialIndex = (int)material;
            IsBreakable = breakable;
            return changed;
        }

        public static bool RefreshCategories(List<ImpactBodyEntry> entries)
        {
            var changed = false;
            foreach (var entry in entries) changed |= entry.UpdateCategory();
            return changed;
        }

        public static void Load(List<ImpactBodyEntry> entries, ImpactBodyAsset[] extraBodies,
            Func<string, string> displayName, string tooltip = "")
        {
            entries.Clear();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Append(ImpactBodyAsset[] assets)
            {
                if (assets == null) return;
                foreach (var asset in assets)
                {
                    if (!asset || !seen.Add(asset.name)) continue;
                    entries.Add(new ImpactBodyEntry(displayName(asset.name), tooltip, asset, asset.Resolve()));
                }
            }

            Append(extraBodies);
            Append(Resources.LoadAll<ImpactBodyAsset>("ImpactBodies"));
            if (entries.Count == 0)
            {
                foreach (ImpactPairPresetId id in Enum.GetValues(typeof(ImpactPairPresetId)))
                    entries.Add(new ImpactBodyEntry(displayName(id.ToString()), tooltip, null, ImpactBodyData.FromPresetId(id)));
            }

            entries.Sort((a, b) =>
            {
                var cmp = a.MaterialIndex.CompareTo(b.MaterialIndex);
                return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }
    }
}
