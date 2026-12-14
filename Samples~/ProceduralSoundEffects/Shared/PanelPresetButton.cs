// SPDX-License-Identifier: MIT

using System;
using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// The look of one preset button in a panel's IMGUI grid. Point a sample's preset field at this
    /// prefab and call <see cref="Draw"/> once per preset.
    /// </summary>
    public sealed class PanelPresetButton : MonoBehaviour
    {
        [SerializeField] private Color _selectedColor = new Color(0.55f, 0.94f, 0.93f);

        // PanelPresetButton lives on a prefab asset, which survives across Editor reloads and
        // Play Mode transitions. Keep the cached style non-serialized and tied to the active
        // GUISkin so a stale or empty GUIStyle (missing background / black text) is rebuilt.
        [NonSerialized] private GUIStyle _style;
        [NonSerialized] private GUISkin _skin;

        /// <summary>Draws one button and reports a click.</summary>
        /// <param name="selected">True for the preset currently loaded, which is tinted.</param>
        public bool Draw(Rect rect, GUIContent label, bool selected)
        {
            var previous = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = _selectedColor;
            if (_style == null || _skin != GUI.skin || _style.normal.background == null)
            {
                _skin = GUI.skin;
                _style = new GUIStyle(GUI.skin.button) { fontSize = 15 };
            }
            var pressed = GUI.Button(rect, label, _style);
            GUI.backgroundColor = previous;
            return pressed;
        }
    }
}
