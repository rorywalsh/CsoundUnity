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
        public const float MinimumPanelWidth = 760f;

        private static readonly GUIContent ActivePresetContent = new GUIContent();
        private static readonly GUIContent SecondaryPresetContent = new GUIContent();
        private static GUISkin _presetHeaderSkin;
        private static GUIStyle _presetHeaderStyle;
        private static GUIStyle _compactPresetHeaderStyle;
        private static GUIStyle _secondaryPresetHeaderStyle;

        public static void DrawPresetHeader(Rect bounds, GUIContent title, GUIStyle titleStyle, string presetName,
            string secondaryName = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_presetHeaderStyle == null || _presetHeaderSkin != GUI.skin)
            {
                _presetHeaderSkin = GUI.skin;
                _presetHeaderStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleRight, clipping = TextClipping.Clip,
                    fontSize = 25, fontStyle = FontStyle.Bold, normal = { textColor = Accent }
                };
                _compactPresetHeaderStyle = new GUIStyle(_presetHeaderStyle) { fontSize = 19 };
                _secondaryPresetHeaderStyle = new GUIStyle(_presetHeaderStyle)
                    { fontSize = 17, fontStyle = FontStyle.Normal, normal = { textColor = Text } };
            }

            var titleWidth = Mathf.Min(Mathf.Ceil(titleStyle.CalcSize(title).x), bounds.width);
            GUI.Label(new Rect(bounds.x, bounds.y, titleWidth, bounds.height), title, titleStyle);

            var presetLeft = bounds.x + titleWidth + 16f;
            var presetWidth = Mathf.Max(0f, bounds.xMax - presetLeft);
            ActivePresetContent.text = string.IsNullOrEmpty(presetName) ? "No preset" : presetName;
            var style = _presetHeaderStyle.CalcSize(ActivePresetContent).x <= presetWidth
                ? _presetHeaderStyle
                : _compactPresetHeaderStyle;

            if (string.IsNullOrEmpty(secondaryName))
            {
                GUI.Label(new Rect(presetLeft, bounds.y, presetWidth, bounds.height), ActivePresetContent, style);
                return;
            }

            SecondaryPresetContent.text = secondaryName;
            var primaryHeight = bounds.height - 16f;
            GUI.Label(new Rect(presetLeft, bounds.y, presetWidth, primaryHeight), ActivePresetContent, style);
            GUI.Label(new Rect(presetLeft, bounds.y + primaryHeight, presetWidth, 16f), SecondaryPresetContent, _secondaryPresetHeaderStyle);
        }

        public static int PresetStep(Event input)
        {
            if (input.type != EventType.KeyDown) return 0;
            switch (input.keyCode)
            {
                case KeyCode.LeftArrow:
                case KeyCode.LeftBracket:
                    return -1;
                case KeyCode.RightArrow:
                case KeyCode.RightBracket:
                    return 1;
                default:
                    return 0;
            }
        }

        public static int NextPresetIndex(int current, int count, int step)
        {
            if (current < 0) return step < 0 ? count - 1 : 0;
            return (current + step + count) % count;
        }

        public static float RevealPresetRow(float scroll, int index, int columns, float rowHeight, int visibleRows)
        {
            var top = (index / columns) * rowHeight;
            return Mathf.Clamp(scroll, Mathf.Max(0f, top - (visibleRows - 1) * rowHeight), top);
        }

        public static GUIContent PresetLabel(string name, string description = null)
        {
            const string reset = "Click again to restore the preset settings.";
            return new GUIContent(name, string.IsNullOrEmpty(description) ? reset : description + "\n" + reset);
        }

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

        /// <summary>Draws a horizontal bar of category filter pills and returns the active index.</summary>
        public static int FilterBar(Rect bounds, GUIContent[] labels, int selected, GUIStyle style,
            Vector2 pointer, float gap = 6f)
        {
            return FilterBar(bounds, labels, 0, labels != null ? labels.Length : 0, selected, style, pointer, gap);
        }

        /// <summary>Draws a slice of category filter pills (useful for two-row filter bars).</summary>
        public static int FilterBar(Rect bounds, GUIContent[] labels, int startIndex, int count, int selected,
            GUIStyle style, Vector2 pointer, float gap = 6f)
        {
            if (labels == null || count <= 0 || startIndex >= labels.Length) return selected;
            var end = Mathf.Min(labels.Length, startIndex + count);
            var n = end - startIndex;
            var pillWidth = (bounds.width - gap * (n - 1)) / n;
            var result = selected;
            for (var i = 0; i < n; i++)
            {
                var idx = startIndex + i;
                var pill = new Rect(bounds.x + i * (pillWidth + gap), bounds.y, pillWidth, bounds.height);
                var active = idx == selected;
                var hovered = pill.Contains(pointer);
                Fill(pill, active || hovered ? Accent : Border);
                Fill(new Rect(pill.x + 1f, pill.y + 1f, pill.width - 2f, pill.height - 2f), active ? Held : Track);
                var prev = GUI.contentColor;
                GUI.contentColor = active ? Accent : (hovered ? Text : Muted);
                if (GUI.Button(pill, labels[idx], style)) result = idx;
                GUI.contentColor = prev;
            }
            return result;
        }

        /// <summary>
        /// Automatic material filter for the unified 0..15 material table shared by MaterialImpacts and BreakingObjects.
        /// Filter indices: 0=All, 1=Pure, 2=Composite, 3=Metal, 4=Wood, 5=Glass, 6=Stone, 7=Plastic, 8=Leather, 9=Ceramic.
        /// Composite materials match both of their constituent base materials.
        /// </summary>
        public static bool MatchesUnifiedMaterialFilter(int materialIndex, int filterIndex)
        {
            switch (filterIndex)
            {
                case 0: return true;
                case 1: return materialIndex >= 0 && materialIndex <= 6;
                case 2: return materialIndex >= 7 && materialIndex <= 15;
                case 3: return materialIndex == 0 || (materialIndex >= 10 && materialIndex <= 15); // Metal
                case 4: return materialIndex == 1 || (materialIndex >= 7 && materialIndex <= 10);  // Wood
                case 5: return materialIndex == 2 || materialIndex == 8 || materialIndex == 11;    // Glass
                case 6: return materialIndex == 3 || materialIndex == 15;                          // Stone
                case 7: return materialIndex == 4 || materialIndex == 12;                          // Plastic
                case 8: return materialIndex == 5 || materialIndex == 7 || materialIndex == 14;    // Leather
                case 9: return materialIndex == 6 || materialIndex == 9 || materialIndex == 13;    // Ceramic
                default: return true;
            }
        }
    }

    /// <summary>
    /// A panel scaled to fit the screen, in either orientation. The caller lays the panel out in its
    /// own coordinates at a fixed height, and reads <see cref="Width"/> for the width it was given.
    /// </summary>
    public readonly struct PanelLayout
    {
        private readonly Matrix4x4 _previousMatrix;
        private static readonly GUIContent TooltipContent = new GUIContent();
        private static GUISkin _tooltipSkin;
        private static GUIStyle _tooltipStyle;

        /// <summary>Panel units per screen pixel.</summary>
        public readonly float Scale;
        /// <summary>The width available in panel coordinates, which grows in landscape.</summary>
        public readonly float Width;
        /// <summary>The panel's top left corner in screen pixels.</summary>
        public readonly Vector2 Offset;
        /// <summary>The pointer in panel coordinates. Hit test against it, not the event position.</summary>
        public readonly Vector2 Pointer;

        private void DrawTooltip(float height)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(GUI.tooltip)) return;
            if (_tooltipStyle == null || _tooltipSkin != GUI.skin)
            {
                _tooltipSkin = GUI.skin;
                _tooltipStyle = new GUIStyle(GUI.skin.box) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
            }

            TooltipContent.text = GUI.tooltip;
            const float width = 315f;
            var textHeight = _tooltipStyle.CalcHeight(TooltipContent, width);
            var x = Mathf.Clamp(Pointer.x + 12f, 4f, Width - width - 4f);
            var y = Mathf.Clamp(Pointer.y + 16f, 4f, height - textHeight - 4f);
            GUI.Box(new Rect(x, y, width, textHeight), TooltipContent, _tooltipStyle);
        }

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
        public static bool TryBegin(float minimumWidth, float height, float padding, out PanelLayout layout, float topBarHeight = 0f)
        {
            var scale = Mathf.Min(Screen.width / (minimumWidth + 2f * padding),
                Screen.height / (height + topBarHeight + 2f * padding));
            if (scale <= 0f)
            {
                layout = default;
                return false;
            }

            var offset = new Vector2(padding * scale, (Screen.height - (height - topBarHeight) * scale) * 0.5f);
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
        public void End(float tooltipPanelHeight = 0f)
        {
            if (tooltipPanelHeight > 0f) DrawTooltip(tooltipPanelHeight);
            GUI.matrix = _previousMatrix;
        }
    }
}
