using System;
using System.Collections.Generic;
using System.IO;
using TamQuoc.Core;
using UnityEngine;

namespace TamQuoc.Presentation
{
    // Original procedural ink landscapes and fallback card illustrations.
    internal static class GameArt
    {
        private static readonly Dictionary<string, Texture2D> CharacterPortraits = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> Portraits = new Dictionary<string, Texture2D>();
        private static Texture2D _landscape;
        private static Texture2D _battleBackground;
        private static Texture2D _battleTable;
        private static Texture2D _battleSlot;
        public static Texture2D Landscape => _landscape ?? (_landscape = MakeLandscape());
        public static Texture2D BattleBackground => _battleBackground ?? (_battleBackground =
            LoadTexture("battle-background.png", "Thành ven sông") ?? Landscape);
        public static Texture2D BattleTable => _battleTable ?? (_battleTable =
            LoadTexture("battle-table.png", "Mặt bàn sơn mài") ?? BattleBackground);
        public static Texture2D BattleSlot => _battleSlot ?? (_battleSlot = MakeBattleSlot());

        private static Texture2D MakeBattleSlot()
        {
            const int width = 128, height = 160;
            var pixels = new Color[width * height];
            Color metal = GameTheme.Hex("B69560");
            Color recess = GameTheme.Hex("203630");
            Color edge = GameTheme.Hex("141C1A");
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float px = Math.Abs(x - (width - 1) / 2f);
                float py = Math.Abs(y - (height - 1) / 2f);
                float inset = Math.Min(Math.Min(63 - px, 79 - py), (121 - px - py) * .707f);
                if (inset < 0) continue;
                Color fill = inset < 2 ? edge : inset < 5 || (inset >= 9 && inset < 10) ? metal : recess;
                float seal = Math.Abs(px + py - 23);
                if (inset > 13 && seal < 1.5f) fill = metal;
                fill.a = Mathf.Clamp01(inset);
                pixels[x + y * width] = fill;
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D MakeLandscape()
        {
            const int w = 960, h = 600;
            var pixels = new Color[w * h];
            var random = new System.Random(906);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float t = y / (float)h;
                Color c = Color.Lerp(GameTheme.Hex("182C30"), GameTheme.Hex("36464A"), t);
                float moonDistance = Mathf.Sqrt((x - 706) * (x - 706) + (y - 415) * (y - 415));
                if (moonDistance < 68) c = Color.Lerp(GameTheme.Hex("899482"), GameTheme.Hex("68796F"), moonDistance / 68);
                for (int layer = 0; layer < 5; layer++)
                {
                    float ridge = 95 + layer * 37 + (float)Math.Sin(x * .009 + layer * 2.3) * (42 + layer * 8)
                        + (float)Math.Sin(x * .021 + layer * 1.4) * 23 + (float)Math.Cos(x * .043 + layer) * 10;
                    if (y < ridge)
                        c = Color.Lerp(GameTheme.Hex("0C1B1E"), GameTheme.Hex("506465"), (4 - layer) / 6f);
                }
                float mist = (float)Math.Exp(-Math.Pow((y - 235 - 10 * Math.Sin(x * .009)) / 38, 2)) * .12f;
                c = Color.Lerp(c, GameTheme.Hex("A2AFA0"), mist);
                float noise = ((float)random.NextDouble() - .5f) * .035f;
                pixels[x + y * w] = new Color(c.r + noise, c.g + noise, c.b + noise, 1);
            }
            var image = new Texture2D(w, h, TextureFormat.RGB24, false) { name = "Sơn hà thủy mặc", filterMode = FilterMode.Bilinear };
            image.SetPixels(pixels); image.Apply(); return image;
        }

        public static Texture2D Portrait(CardDefinition card)
        {
            if (!string.IsNullOrEmpty(card.CharacterId))
            {
                if (!CharacterPortraits.TryGetValue(card.CharacterId, out Texture2D portrait))
                {
                    portrait = LoadCharacterPortrait(card.CharacterId);
                    CharacterPortraits.Add(card.CharacterId, portrait);
                }
                if (portrait != null) return portrait;
            }

            int variation = 0;
            foreach (char c in card.Id) variation = (variation * 31 + c) & 0x7fffffff;
            string key = card.Faction + ":" + card.Type + ":" + (variation % 7);
            if (Portraits.TryGetValue(key, out Texture2D result)) return result;
            const int w = 160, h = 192;
            var canvas = new Painter(w, h);
            Color accent = GameTheme.FactionColor(card.Faction);
            var random = new System.Random(variation);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float glow = Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(90, 80)) / 150f);
                Color color = Color.Lerp(GameTheme.Hex("17262A"), accent * .64f, glow * .75f);
                float grain = ((float)random.NextDouble() - .5f) * .07f;
                canvas.Pixel(x, y, new Color(color.r + grain, color.g + grain, color.b + grain, 1));
            }
            Color ink = GameTheme.Hex("0C171C"), gold = GameTheme.Hex("B29965"), skin = GameTheme.Hex("BDA588");
            // Distant banners, moon and mountains give every card an illustrated setting.
            canvas.Circle(111, 48, 29, accent * .64f);
            canvas.Polygon(new[] { 0, 145, 28, 100, 54, 122, 95, 92, 160, 140, 160, 192, 0, 192 }, ink * .8f);
            if (card.Type == CardType.Unit)
            {
                bool healer = card is UnitDefinition unit && unit.Role == UnitRole.Healer;
                canvas.Polygon(new[] { 7, 192, 21, 139, 48, 118, 103, 117, 142, 143, 157, 192 }, ink);
                canvas.Polygon(new[] { 28, 192, 40, 139, 70, 121, 96, 125, 128, 192 }, accent * .54f);
                canvas.Polygon(new[] { 46, 45, 80, 30, 107, 52, 104, 98, 84, 123, 61, 108 }, ink);
                canvas.Polygon(new[] { 58, 60, 87, 49, 103, 65, 97, 97, 82, 112, 64, 94 }, skin);
                canvas.Polygon(new[] { 62, 87, 76, 95, 91, 88, 91, 110, 78, 137, 67, 110 }, ink);
                canvas.Polygon(new[] { 43, 57, 58, 37, 79, 20, 103, 41, 115, 59, 83, 52 }, healer ? GameTheme.Hex("C5C3AC") : accent * .62f);
                canvas.Polygon(new[] { 49, 57, 57, 51, 107, 51, 115, 58, 88, 64, 61, 63 }, gold);
                if (!healer)
                {
                    canvas.Polygon(new[] { 75, 22, 79, 8, 86, 18, 90, 48, 78, 50 }, gold);
                    for (int row = 0; row < 5; row++)
                    for (int col = 0; col < 5; col++)
                        canvas.Line(47 + col * 12, 142 + row * 10, 53 + col * 12, 149 + row * 10, gold * .7f, 1);
                    canvas.Line(132, 186, 124, 34, gold, 3);
                    canvas.Polygon(new[] { 123, 36, 129, 8, 137, 30, 131, 52 }, GameTheme.Hex("BEC8C0"));
                }
                else
                {
                    canvas.Polygon(new[] { 35, 154, 83, 133, 128, 154, 81, 172 }, GameTheme.Hex("BEB99A"));
                    for (int i = 0; i < 6; i++) canvas.Line(43 + i * 12, 153, 80, 166, ink * .6f, 1);
                }
                canvas.Line(66, 77, 74, 76, ink, 2); canvas.Line(87, 75, 95, 76, ink, 2);
            }
            else if (card is WeaponDefinition weapon)
            {
                if (weapon.Ability == WeaponAbility.FireFan)
                {
                    canvas.Polygon(new[] { 26, 105, 47, 51, 80, 29, 120, 54, 139, 106, 82, 144 }, accent);
                    for (int i = 0; i < 6; i++) canvas.Line(80, 148, 29 + i * 21, 95 - (i < 3 ? i * 15 : (5 - i) * 15), gold, 3);
                    canvas.Line(80, 145, 84, 176, gold, 6);
                }
                else
                {
                    canvas.Line(49, 166, 103, 36, gold, 6);
                    canvas.Polygon(new[] { 97, 49, 112, 13, 121, 52, 102, 91, 91, 79 }, GameTheme.Hex("D0D9C7"));
                    canvas.Line(72, 100, 110, 117, gold, 6);
                    if (weapon.Ability == WeaponAbility.KillStrike) canvas.Polygon(new[] { 91, 55, 68, 35, 73, 79, 93, 91 }, gold);
                }
            }
            else if (card.Type == CardType.Tactic)
            {
                canvas.Polygon(new[] { 31, 139, 38, 58, 125, 47, 119, 135 }, GameTheme.Hex("C5B48D"));
                canvas.Line(35, 56, 127, 46, gold, 5); canvas.Line(29, 141, 121, 135, gold, 5);
                for (int i = 0; i < 5; i++) canvas.Line(51, 75 + i * 11, 105 - i % 3 * 13, 69 + i * 11, ink, 2);
                canvas.Circle(102, 119, 11, GameTheme.Hex("9F5143"));
            }
            else
            {
                canvas.Line(39, 155, 116, 44, GameTheme.Hex("C1C8B5"), 5);
                canvas.Line(122, 156, 45, 44, GameTheme.Hex("C1C8B5"), 5);
                canvas.Line(21, 149, 59, 173, gold, 5); canvas.Line(100, 171, 140, 144, gold, 5);
                canvas.Polygon(new[] { 54, 73, 80, 57, 109, 73, 104, 114, 80, 137, 56, 115 }, accent * .7f);
                canvas.Polygon(new[] { 64, 79, 80, 69, 97, 80, 94, 108, 80, 122, 66, 107 }, ink);
            }
            result = canvas.Texture(); Portraits[key] = result; return result;
        }

        private static Texture2D LoadCharacterPortrait(string characterId)
        {
            foreach (char c in characterId)
            {
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') return null;
            }

            return LoadTexture(Path.Combine("Portraits", characterId + ".png"), characterId);
        }

        private static Texture2D LoadTexture(string relativePath, string name)
        {
            string path = Path.Combine(UnityEngine.Application.streamingAssetsPath, relativePath);
            if (!File.Exists(path)) return null;

            byte[] image;
            try
            {
                image = File.ReadAllBytes(path);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear
            };
            if (ImageConversion.LoadImage(texture, image, true)) return texture;

            UnityEngine.Object.Destroy(texture);
            return null;
        }

        private sealed class Painter
        {
            private readonly int _w, _h;
            private readonly Color[] _pixels;
            public Painter(int w, int h) { _w = w; _h = h; _pixels = new Color[w * h]; }
            public void Pixel(int x, int y, Color c) { if (x >= 0 && x < _w && y >= 0 && y < _h) _pixels[x + (_h - 1 - y) * _w] = c; }
            public void Circle(int cx, int cy, int radius, Color color)
            {
                for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius) Pixel(x, y, color);
            }
            public void Line(int x1, int y1, int x2, int y2, Color color, int thickness)
            {
                int steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                for (int i = 0; i <= steps; i++)
                {
                    float t = steps == 0 ? 0 : i / (float)steps;
                    Circle((int)(x1 + (x2 - x1) * t), (int)(y1 + (y2 - y1) * t), thickness, color);
                }
            }
            public void Polygon(int[] points, Color color)
            {
                for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    bool inside = false;
                    int count = points.Length / 2;
                    for (int i = 0, j = count - 1; i < count; j = i++)
                    {
                        int ax = points[i * 2], ay = points[i * 2 + 1], bx = points[j * 2], by = points[j * 2 + 1];
                        if ((ay > y) != (by > y) && x < (bx - ax) * (y - ay) / (float)(by - ay) + ax) inside = !inside;
                    }
                    if (inside) Pixel(x, y, color);
                }
            }
            public Texture2D Texture()
            {
                var texture = new Texture2D(_w, _h, TextureFormat.RGB24, false) { filterMode = FilterMode.Bilinear };
                texture.SetPixels(_pixels); texture.Apply(); return texture;
            }
        }
    }
}
