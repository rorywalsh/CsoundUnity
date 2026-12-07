// SPDX-License-Identifier: MIT

using UnityEngine;

namespace Csound.Unity.Samples.ProceduralSoundEffects
{
    /// <summary>
    /// Colours, drawing primitives and the scaled layout shared by the panels of this sample folder.
    /// Import it with <c>using static</c> so the call sites stay short.
    /// </summary>
    public static class ProceduralPanel
    {
        /// <summary>Fills the view behind the panel.</summary>
        public static readonly Color Background = new Color32(9, 15, 27, 255);
        /// <summary>The panel's own surface.</summary>
        public static readonly Color Panel = new Color32(17, 26, 43, 255);
        /// <summary>Recessed areas such as meter backgrounds and disabled buttons.</summary>
        public static readonly Color Track = new Color32(11, 20, 35, 255);
        /// <summary>One pixel outlines and inactive indicators.</summary>
        public static readonly Color Border = new Color32(43, 62, 86, 255);
        /// <summary>Headings and button captions.</summary>
        public static readonly Color Text = new Color32(238, 246, 255, 255);
        /// <summary>Secondary labels.</summary>
        public static readonly Color Muted = new Color32(159, 180, 203, 255);
        /// <summary>The live value: readouts, hovered buttons, the lit part of a meter.</summary>
        public static readonly Color Accent = new Color32(104, 243, 244, 255);

        private static readonly Color Held = new Color32(37, 92, 102, 255);

        /// <summary>
        /// Creates an empty RGBA32 texture that is generated in code and never saved with the scene.
        /// The caller destroys it.
        /// </summary>
        public static Texture2D CreateTexture(int width, int height, FilterMode filter)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        /// <summary>Fills a rectangle with a flat colour, on repaint events only.</summary>
        public static void Fill(Rect rect, Color colour)
        {
            if (Event.current.type != EventType.Repaint) return;
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>Draws part of a texture, tinted. The region is in normalised coordinates.</summary>
        public static void DrawTexture(Rect rect, Texture2D texture, Rect coordinates, Color colour)
        {
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTextureWithTexCoords(rect, texture, coordinates, true);
            GUI.color = previous;
        }

        /// <summary>Draws an outlined button and reports a click.</summary>
        /// <param name="pointer">The pointer in panel coordinates, from <see cref="PanelLayout"/>.</param>
        /// <param name="hold">True for a button the caller tracks itself, which never reports a click.</param>
        public static bool Button(Rect bounds, GUIContent caption, GUIStyle style, Vector2 pointer,
            bool enabled, bool hold = false, bool pressed = false)
        {
            var hovered = enabled && bounds.Contains(pointer);
            Fill(bounds, pressed || hovered ? Accent : Border);
            var background = !enabled ? Track : pressed ? Held : Panel;
            Fill(new Rect(bounds.x + 1f, bounds.y + 1f, bounds.width - 2f, bounds.height - 2f), background);
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && enabled;
            var clicked = false;
            if (hold) GUI.Label(bounds, caption, style);
            else clicked = GUI.Button(bounds, caption, style);
            GUI.enabled = wasEnabled;
            return clicked;
        }
    }

    /// <summary>
    /// A panel scaled to fit the screen, in either orientation. The caller lays the panel out in its
    /// own coordinates at a fixed height, and reads <see cref="Width"/> for the width it was given.
    /// </summary>
    public readonly struct PanelLayout
    {
        private readonly Matrix4x4 _previousMatrix;

        /// <summary>Panel units per screen pixel.</summary>
        public readonly float Scale;
        /// <summary>The width available in panel coordinates, which grows in landscape.</summary>
        public readonly float Width;
        /// <summary>The panel's top left corner in screen pixels.</summary>
        public readonly Vector2 Offset;
        /// <summary>The pointer in panel coordinates. Hit test against it, not the event position.</summary>
        public readonly Vector2 Pointer;

        private PanelLayout(float scale, float width, Vector2 offset, Vector2 pointer, Matrix4x4 previousMatrix)
        {
            Scale = scale;
            Width = width;
            Offset = offset;
            Pointer = pointer;
            _previousMatrix = previousMatrix;
        }

        /// <summary>
        /// Scales the GUI matrix to fit a panel of this size, and centres it vertically. Sizes are in
        /// panel coordinates. Returns false when the screen has no room, leaving the matrix alone.
        /// </summary>
        public static bool TryBegin(float minimumWidth, float height, float padding, out PanelLayout layout)
        {
            var scale = Mathf.Min(Screen.width / (minimumWidth + 2f * padding),
                Screen.height / (height + 2f * padding));
            if (scale <= 0f)
            {
                layout = default;
                return false;
            }

            var offset = new Vector2(padding * scale, (Screen.height - height * scale) * 0.5f);
            layout = new PanelLayout(scale, Screen.width / scale - 2f * padding, offset,
                (Event.current.mousePosition - offset) / scale, GUI.matrix);
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
            return true;
        }

        /// <summary>Fills the whole view, including the margins outside the panel.</summary>
        public void FillScreen(Color colour)
        {
            ProceduralPanel.Fill(new Rect(-Offset.x / Scale, -Offset.y / Scale,
                Screen.width / Scale, Screen.height / Scale), colour);
        }

        /// <summary>Restores the GUI matrix. Call it once for every <see cref="TryBegin"/> that returned true.</summary>
        public void End()
        {
            GUI.matrix = _previousMatrix;
        }
    }
}
