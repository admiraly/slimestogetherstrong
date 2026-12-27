using System;
using System.Collections.Generic;
using UnityEngine;

namespace SRMultiplayer.Features
{
    /// <summary>Draws the pins and the crosshair of the map.</summary>
    public static class MapPinPictures
    {
        private const int Width = 128, Height = 164;
        private const float Radius = 60, HoleRadius = 17, Border = 9, Edge = 4;
        private static readonly Color s_Dark = new Color(0.09f, 0.13f, 0.2f);

        // Easy to tell from each other and from the map
        private static readonly Color[] s_Colors =
        {
            new Color(1, 0.82f, 0.05f), new Color(0.12f, 0.55f, 1), new Color(0.45f, 0.88f, 0.1f), new Color(0.62f, 0.3f, 1),
            new Color(1, 0.48f, 0), new Color(0.1f, 0.85f, 0.85f), new Color(1, 0.3f, 0.65f), new Color(0.55f, 0.55f, 0.6f)
        };

        private static readonly Dictionary<int, Sprite> s_Pins = new Dictionary<int, Sprite>();
        private static Sprite s_Crosshair;

        /// <summary>The pin of the player with this number. It points at the middle of its lower edge.</summary>
        public static Sprite Pin(int player)
        {
            int color = player % s_Colors.Length;
            if (s_Pins.TryGetValue(color, out var pin)) return pin;
            var head = new Vector2(Width / 2f, Height - Radius - 2);
            return s_Pins[color] = Draw(Width, Height, new Vector2(0.5f, 0), at =>
            {
                float outside = FromDrop(at - head, head.y - Edge);
                float hole = HoleRadius - (at - head).magnitude;
                var fill = Color.Lerp(s_Colors[color], Color.white, Mathf.Clamp01(Mathf.Max(outside + Edge + Border, hole) + 0.5f));
                return Over(fill, outside);
            });
        }

        /// <summary>Marks the middle of the map, where a controller places its pins.</summary>
        public static Sprite Crosshair => s_Crosshair != null ? s_Crosshair : s_Crosshair = Draw(64, 64, new Vector2(0.5f, 0.5f), at =>
        {
            float distance = (at - new Vector2(32, 32)).magnitude;
            return Over(Color.white, Mathf.Min(Mathf.Abs(distance - 22) - 6, distance - 7));
        });

        // White or colored inside, with a dark edge that lets it stand out from bright parts of the map
        private static Color Over(Color fill, float outside)
        {
            var color = Color.Lerp(fill, s_Dark, Mathf.Clamp01(outside + Edge + 0.5f));
            color.a = Mathf.Clamp01(0.5f - outside);
            return color;
        }

        // How far a point is outside of a circle that runs out into a tip this far below its middle; negative inside
        private static float FromDrop(Vector2 at, float tip)
        {
            float x = Mathf.Abs(at.x), y = -at.y;
            float sin = Radius / tip, cos = Mathf.Sqrt(1 - sin * sin);
            float along = y * cos - x * sin;
            if (along < 0) return at.magnitude - Radius;
            return along > tip * cos ? new Vector2(x, y - tip).magnitude : x * cos + y * sin - Radius;
        }

        private static Sprite Draw(int width, int height, Vector2 pivot, Func<Vector2, Color> colorAt)
        {
            var pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colorAt(new Vector2(i % width + 0.5f, i / width + 0.5f));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), pivot, 100, 0, SpriteMeshType.FullRect);
        }
    }
}
