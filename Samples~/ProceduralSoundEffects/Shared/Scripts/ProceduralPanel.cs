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
        /// <summary>Minimum layout width before scaling the panel to fit the screen.</summary>
        public const float MinimumPanelWidth = 760f;

        private static readonly GUIContent ActivePresetContent = new GUIContent();
        private static readonly GUIContent SecondaryPresetContent = new GUIContent();
        private static GUISkin _presetHeaderSkin;
        private static GUIStyle _presetHeaderStyle;
        private static GUIStyle _compactPresetHeaderStyle;
        private static GUIStyle _secondaryPresetHeaderStyle;

        /// <summary>Shows the active preset beside the title and optionally a second selection below it.</summary>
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

        /// <summary>Returns -1 or 1 for the arrow and bracket shortcuts, otherwise zero.</summary>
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

        /// <summary>Steps through a non-empty list with wraparound. Pass a negative current index for no selection.</summary>
        public static int NextPresetIndex(int current, int count, int step)
        {
            if (current < 0) return step < 0 ? count - 1 : 0;
            return (current + step + count) % count;
        }

        /// <summary>Returns a scroll offset that reveals the selected row while preserving the visible rows where possible.</summary>
        public static float RevealPresetRow(float scroll, int index, int columns, float rowHeight, int visibleRows)
        {
            var top = (index / columns) * rowHeight;
            return Mathf.Clamp(scroll, Mathf.Max(0f, top - (visibleRows - 1) * rowHeight), top);
        }

        /// <summary>Use on buttons where selecting the active preset restores its settings.</summary>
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
        /// <param name="bounds">Button rectangle in panel coordinates.</param>
        /// <param name="caption">Button text and tooltip.</param>
        /// <param name="style">Text style for the caption.</param>
        /// <param name="enabled">Whether the button accepts input.</param>
        /// <param name="pressed">Keep the button highlighted while its action is active.</param>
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

        private static readonly GUIContent SharedTooltipContent = new GUIContent();
        private static readonly GUIContent GuideOpenLabel = new GUIContent("? Guide", "Press F1 or click here for listening tips and setup details.");
        private static readonly GUIContent GuideCloseLabel = new GUIContent("× Close Guide", "Press F1 or click here to close the guide.");
        private static GUISkin _sharedOverlaySkin;
        private static GUIStyle _tooltipTextStyle;
        private static GUIStyle _guideBtnStyle;
        private static GUIStyle _guideTitleStyle;
        private static GUIStyle _guideHeadingStyle;
        private static GUIStyle _guideBodyStyle;
        private static readonly Color TooltipBackdrop = new Color32(8, 14, 26, 245);
        private static readonly Color GuideScrim = new Color32(6, 10, 19, 215);

        private static void EnsureOverlayStyles()
        {
            if (_tooltipTextStyle != null && _sharedOverlaySkin == GUI.skin) return;
            _sharedOverlaySkin = GUI.skin;
            _tooltipTextStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                fontSize = 13,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(8, 8, 6, 6),
                normal = { textColor = Text }
            };
            _guideBtnStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Accent }
            };
            _guideTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Accent }
            };
            _guideHeadingStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Accent }
            };
            _guideBodyStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                richText = true,
                fontSize = 13,
                normal = { textColor = Text }
            };
        }

        /// <summary>
        /// Draws a high-contrast hover tooltip box for the current <see cref="GUI.tooltip"/>.
        /// Works in both scaled <see cref="PanelLayout"/> coordinates and raw screen coordinates.
        /// </summary>
        public static void DrawTooltipBox(string tooltip, Vector2 pointer, float maxWidth, float maxHeight)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(tooltip)) return;
            EnsureOverlayStyles();

            SharedTooltipContent.text = tooltip;
            var width = Mathf.Min(340f, Mathf.Max(180f, maxWidth - 16f));
            var textHeight = Mathf.Max(26f, _tooltipTextStyle.CalcHeight(SharedTooltipContent, width));
            var x = Mathf.Clamp(pointer.x + 14f, 6f, Mathf.Max(6f, maxWidth - width - 6f));
            var y = pointer.y + 18f;
            if (y + textHeight > maxHeight - 6f) y = Mathf.Max(6f, pointer.y - textHeight - 10f);
            var box = new Rect(x, y, width, textHeight);
            Fill(box, Accent);
            Fill(new Rect(box.x + 1f, box.y + 1f, box.width - 2f, box.height - 2f), TooltipBackdrop);
            GUI.Label(box, SharedTooltipContent, _tooltipTextStyle);
        }

        /// <summary>
        /// Draws a compact "? Guide" toggle button (also toggled with F1).
        /// </summary>
        public static void DrawGuideToggle(Rect bounds, Vector2 pointer, ref bool showGuide)
        {
            EnsureOverlayStyles();
            var input = Event.current;
            if (input.type == EventType.KeyDown && input.keyCode == KeyCode.F1)
            {
                showGuide = !showGuide;
                input.Use();
            }
            if (Button(bounds, showGuide ? GuideCloseLabel : GuideOpenLabel, _guideBtnStyle, pointer, true, false, showGuide))
            {
                showGuide = !showGuide;
            }
        }

        /// <summary>
        /// Draws a structured "How This Scene Works" overlay explaining the scene purpose,
        /// CsoundUnity signal graph / pools, and quick things to try.
        /// </summary>
        public static void DrawGuideOverlay(Rect bounds, string title, string summary,
            string architecture, string tips, Vector2 pointer, ref bool showGuide)
        {
            if (!showGuide) return;
            EnsureOverlayStyles();

            Fill(bounds, GuideScrim);
            var cardW = Mathf.Min(bounds.width - 36f, 680f);
            var cardH = Mathf.Min(bounds.height - 36f, 440f);
            var card = new Rect(
                bounds.x + (bounds.width - cardW) * 0.5f,
                bounds.y + (bounds.height - cardH) * 0.5f,
                cardW, cardH);

            Fill(card, Accent);
            Fill(new Rect(card.x + 1f, card.y + 1f, card.width - 2f, card.height - 2f), Panel);

            var pad = 18f;
            var innerW = card.width - pad * 2f;
            var y = card.y + 14f;

            GUI.Label(new Rect(card.x + pad, y, innerW - 116f, 28f), title, _guideTitleStyle);
            var closeRect = new Rect(card.xMax - pad - 110f, y, 110f, 26f);
            if (Button(closeRect, GuideCloseLabel, _guideBtnStyle, pointer, true, false, false))
            {
                showGuide = false;
                return;
            }
            y += 36f;

            y = DrawGuideSection(card.x + pad, y, innerW, "WHAT THIS SCENE SHOWS", summary);
            y = DrawGuideSection(card.x + pad, y, innerW, "WHAT TO TRY", tips);
            DrawGuideSection(card.x + pad, y, innerW, "HOW IT WORKS", architecture);
        }

        private static float DrawGuideSection(float x, float y, float width, string heading, string body)
        {
            if (string.IsNullOrEmpty(body)) return y;
            GUI.Label(new Rect(x, y, width, 18f), heading, _guideHeadingStyle);
            y += 19f;
            SharedTooltipContent.text = body;
            var h = _guideBodyStyle.CalcHeight(SharedTooltipContent, width);
            GUI.Label(new Rect(x, y, width, h + 2f), body, _guideBodyStyle);
            return y + h + 12f;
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

        private void DrawTooltip(float height)
        {
            ProceduralPanel.DrawTooltipBox(GUI.tooltip, Pointer, Width, height);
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
