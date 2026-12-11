using System.Collections.Generic;
using UnityEngine;

// Sprite de rectangle a bords arrondis genere par code (blanc, bords antialiases), 9-slice :
// a poser sur une Image en Type Sliced, la couleur de l'Image le teinte. Un rayon = 1 texel = 1 unite UI
// (100 pixels par unite, comme le Reference Pixels Per Unit par defaut des Canvas).
// Mis en cache par rayon : un seul sprite par rayon pour tout le jeu, pas d'asset a fournir.
public static class RoundedRectSprite
{
    private static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();

    public static Sprite Get(int radius)
    {
        radius = Mathf.Max(1, radius);
        if (cache.TryGetValue(radius, out Sprite cached) && cached != null)
            return cached;

        // Deux texels pleins au milieu : la partie etiree par le 9-slice
        int size = radius * 2 + 2;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Distance du centre du texel au centre de coin le plus proche (0 hors des coins)
                float px = x + 0.5f;
                float py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius + 0.5f - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        sprite.hideFlags = HideFlags.HideAndDontSave;
        cache[radius] = sprite;
        return sprite;
    }
}
