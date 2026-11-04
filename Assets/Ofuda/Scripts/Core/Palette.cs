using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>Fixed colours (prototype COLORS) and per-time-of-day theme colours (THEMES).</summary>
    public static class Palette
    {
        public static Color Hex(uint rgb, float a = 1f) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static readonly Color Silhouette = Hex(0x0a0a0d);
        public static readonly Color White = Color.white;
        public static readonly Color Red = Hex(0xd8233a);
        public static readonly Color RedDark = Hex(0x5a0812);
        public static readonly Color Talisman = Hex(0xc8162c);
        public static readonly Color TalismanInk = Hex(0x1a0306);
        public static readonly Color Petal = Hex(0xff8fa0);
        public static readonly Color Firefly = Hex(0x9dff7a);
        /// <summary>The player's own effect colour: blossom pink (#FFC2CF).</summary>
        public static readonly Color PlayerFx = Hex(0xffc2cf);
        public static readonly Color Ink = Hex(0x0b0a08);

        public struct Theme
        {
            public Color far, mid, near, ground, fog, rim, ambient;
            public float fogA;
        }

        public static readonly Theme Day = new() { far = Hex(0xd8b66e), mid = Hex(0x8c7442), near = Hex(0x2a2212), ground = Hex(0x2a2414), fog = Hex(0xffe2a0), fogA = 0.28f, rim = Hex(0xffd27a), ambient = Hex(0xfff0c8) };
        public static readonly Theme Dusk = new() { far = Hex(0xc08a6e), mid = Hex(0x7a4e44), near = Hex(0x1b1214), ground = Hex(0x221618), fog = Hex(0xffb48a), fogA = 0.24f, rim = Hex(0xff9e6e), ambient = Hex(0xffd0b8) };
        public static readonly Theme Night = new() { far = Hex(0x3a8584), mid = Hex(0x1d5153), near = Hex(0x050f12), ground = Hex(0x081417), fog = Hex(0x7fe0d8), fogA = 0.2f, rim = Hex(0x8ff5e8), ambient = Hex(0xb8fff4) };

        /// <summary>Blend themes: t = 0 day, 1 dusk, 2 night.</summary>
        public static Theme At(float t)
        {
            t = Mathf.Clamp(t, 0, 1.999f);
            Theme a = t < 1 ? Day : Dusk, b = t < 1 ? Dusk : Night;
            float k = t % 1f;
            return new Theme
            {
                far = Color.Lerp(a.far, b.far, k), mid = Color.Lerp(a.mid, b.mid, k), near = Color.Lerp(a.near, b.near, k),
                ground = Color.Lerp(a.ground, b.ground, k), fog = Color.Lerp(a.fog, b.fog, k), rim = Color.Lerp(a.rim, b.rim, k),
                ambient = Color.Lerp(a.ambient, b.ambient, k), fogA = Mathf.Lerp(a.fogA, b.fogA, k),
            };
        }
    }
}
