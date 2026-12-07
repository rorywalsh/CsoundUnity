// SPDX-License-Identifier: MIT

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

        private GUIStyle _style;

        /// <summary>Draws one button and reports a click.</summary>
        /// <param name="selected">True for the preset currently loaded, which is tinted.</param>
        public bool Draw(Rect rect, GUIContent label, bool selected)
        {
            var previous = GUI.backgroundColor;
            if (selected) GUI.backgroundColor = _selectedColor;
            _style ??= new GUIStyle(GUI.skin.button) { fontSize = 15 };
            var pressed = GUI.Button(rect, label, _style);
            GUI.backgroundColor = previous;
            return pressed;
        }
    }
}
