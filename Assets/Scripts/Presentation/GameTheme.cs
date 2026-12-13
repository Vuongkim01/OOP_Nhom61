using System;
using System.Collections.Generic;
using UnityEngine;
using TamQuoc.Core;

namespace TamQuoc.Presentation
{
    internal static class GameTheme
    {
        public static readonly Color Ink = Hex("10191F");
        public static readonly Color PanelColor = Hex("18242B");
        public static readonly Color Gold = Hex("D7B77B");
        public static readonly Color TextColor = Hex("F0EADD");
        public static readonly Color Muted = Hex("A1AEAF");
        public static readonly Color Line = Hex("34434A");
        public static readonly Color Jade = Hex("6BBDA7");
        public static readonly Color Red = Hex("DB8979");
        private static Font _font;
        private static Font _titleFont;
        private static float _scale;
        private static readonly Dictionary<(int Size, bool Bold, TextAnchor Align, bool Title), GUIStyle> Styles =
            new Dictionary<(int, bool, TextAnchor, bool), GUIStyle>();

        public static Color Hex(string hex)
        {
            return new Color(Convert.ToInt32(hex.Substring(0, 2), 16) / 255f,
                Convert.ToInt32(hex.Substring(2, 2), 16) / 255f,
                Convert.ToInt32(hex.Substring(4, 2), 16) / 255f, 1);
        }

        public static void Initialize()
        {
            if (_font != null) return;
            _font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 20);
            _titleFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif" }, 40);
        }

        public static void BeginViewport(int screenWidth, int screenHeight, float designWidth, float designHeight)
        {
            _scale = Mathf.Min(screenWidth / designWidth, screenHeight / designHeight);
            int width = Mathf.RoundToInt(designWidth * _scale);
            int height = Mathf.RoundToInt(designHeight * _scale);
            GUI.BeginGroup(new Rect(Mathf.RoundToInt((screenWidth - width) * .5f),
                Mathf.RoundToInt((screenHeight - height) * .5f), width, height));
        }

        public static Vector2 DesignPoint(Vector2 point) => new Vector2(point.x / _scale, point.y / _scale);

        public static Rect PixelRect(Rect rect)
        {
            int x = Mathf.RoundToInt(rect.x * _scale);
            int y = Mathf.RoundToInt(rect.y * _scale);
            int right = Mathf.RoundToInt(rect.xMax * _scale);
            int bottom = Mathf.RoundToInt(rect.yMax * _scale);
            // Keep strokes narrower than a pixel visible after rounding.
            if (rect.width > 0 && right == x) right++;
            if (rect.height > 0 && bottom == y) bottom++;
            return new Rect(x, y, right - x, bottom - y);
        }

        public static bool HitArea(Rect rect)
        {
            return GUI.Button(PixelRect(rect), GUIContent.none, GUIStyle.none);
        }

        public static void Texture(Rect rect, Texture texture, ScaleMode scaleMode = ScaleMode.StretchToFill)
        {
            GUI.DrawTexture(PixelRect(rect), texture, scaleMode);
        }

        public static string TextField(Rect rect, string text, int maxLength, int size)
        {
            return GUI.TextField(PixelRect(rect), text, maxLength, Style(size));
        }

        public static Vector2 BeginScrollView(Rect rect, Vector2 scroll, Rect content)
        {
            Vector2 scrollPixels = new Vector2(scroll.x * _scale, scroll.y * _scale);
            scrollPixels = GUI.BeginScrollView(PixelRect(rect), scrollPixels, PixelRect(content));
            return new Vector2(scrollPixels.x / _scale, scrollPixels.y / _scale);
        }

        public static float TextHeight(string text, float width, int size)
        {
            return Style(size).CalcHeight(new GUIContent(text), PixelRect(new Rect(0, 0, width, 0)).width) / _scale;
        }

        public static GUIStyle Style(int size = 18, bool bold = false, TextAnchor align = TextAnchor.UpperLeft, bool title = false)
        {
            int fontSize = Math.Max(1, Mathf.RoundToInt(size * _scale));
            var key = (fontSize, bold, align, title);
            if (Styles.TryGetValue(key, out GUIStyle style)) return style;
            style = new GUIStyle(GUI.skin.label)
            {
                font = title ? _titleFont : _font,
                fontSize = fontSize,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = align,
                wordWrap = true,
                richText = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            Styles[key] = style;
            return style;
        }

        public static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            Texture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Border(Rect rect, Color color, float thickness = 1)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            Fill(new Rect(rect.x, rect.y, thickness, rect.height), color);
            Fill(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        public static void Panel(Rect rect, bool accent = false, float opacity = .96f)
        {
            Fill(new Rect(rect.x + 5, rect.y + 7, rect.width, rect.height), new Color(0, 0, 0, .19f));
            Fill(rect, new Color(PanelColor.r, PanelColor.g, PanelColor.b, opacity));
            Border(rect, accent ? Gold * .7f : Line);
            if (accent) Fill(new Rect(rect.x, rect.y, 3, rect.height), Gold);
        }

        public static void Label(Rect rect, string text, int size = 18, Color? color = null,
            bool bold = false, TextAnchor align = TextAnchor.UpperLeft, bool title = false)
        {
            GUIStyle style = Style(size, bold, align, title);
            Color before = style.normal.textColor;
            style.normal.textColor = color ?? TextColor;
            GUI.Label(PixelRect(rect), text ?? "", style);
            style.normal.textColor = before;
        }

        public static bool Button(Rect rect, string text, bool primary = false, bool enabled = true, int size = 17)
        {
            Rect hitRect = PixelRect(rect);
            bool hover = hitRect.Contains(Event.current.mousePosition) && enabled;
            Fill(rect, !enabled ? Hex("263035") : primary ? (hover ? Hex("E5C891") : Gold)
                : hover ? Hex("33464C") : Hex("233239"));
            Border(rect, primary ? Gold : hover ? Muted : Line);
            Label(rect, text, size, enabled ? primary ? Ink : TextColor : Hex("657176"), true, TextAnchor.MiddleCenter);
            bool old = GUI.enabled;
            GUI.enabled = old && enabled;
            bool clicked = GUI.Button(hitRect, GUIContent.none, GUIStyle.none);
            GUI.enabled = old;
            return clicked;
        }

        public static void Tag(Rect rect, string text, Color color)
        {
            Fill(rect, new Color(color.r, color.g, color.b, .13f));
            Border(rect, new Color(color.r, color.g, color.b, .4f));
            Label(rect, text, 13, color, true, TextAnchor.MiddleCenter);
        }

        public static Color FactionColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.Shu: return Jade;
                case Faction.Wei: return Hex("93A8D6");
                case Faction.Wu: return Red;
                default: return Gold;
            }
        }

        public static string FactionName(Faction faction)
        { return faction == Faction.Shu ? "THỤC" : faction == Faction.Wei ? "NGỤY" : faction == Faction.Wu ? "NGÔ" : "QUẦN"; }
        public static string RarityName(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Soldier: return "LÍNH";
                case Rarity.Rare: return "HIẾM";
                case Rarity.Epic: return "SỬ THI";
                case Rarity.Legendary: return "HUYỀN THOẠI";
                default: return "THƯỜNG";
            }
        }
        public static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Soldier: return new Color(1, 1, 1);
                case Rarity.Legendary: return Hex("FFCB45");
                case Rarity.Epic: return Hex("CD85FF");
                case Rarity.Rare: return Hex("58B9FF");
                default: return Hex("64D88A");
            }
        }

        public static void CardFrame(Rect rect, Rarity rarity, bool selected)
        {
            Color rim = RarityColor(rarity);
            Border(rect, rim, rarity == Rarity.Legendary ? 4 : 3);
            if (selected)
                Border(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), TextColor, 2);
        }
        public static string DifficultyName(Difficulty difficulty)
        { return difficulty == Difficulty.Easy ? "DỄ" : difficulty == Difficulty.Hard ? "KHÓ" : "THƯỜNG"; }
    }
}
