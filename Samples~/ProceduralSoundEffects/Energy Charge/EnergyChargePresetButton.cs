// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.EnergyCharge
{
    /// <summary>Visual template for an Energy Charge preset button in the sample's IMGUI grid.</summary>
    public sealed class EnergyChargePresetButton : MonoBehaviour
    {
        [SerializeField] private Color _selectedColor = new Color(0.55f, 0.94f, 0.93f);

        private GUIStyle _style;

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
