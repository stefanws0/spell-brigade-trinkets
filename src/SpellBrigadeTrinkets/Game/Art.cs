namespace SpellBrigadeTrinkets.Game;

using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeTrinkets.Core;
using UnityEngine;

/// <summary>The PNGs embedded in the DLL (drawn by tools/make_trinket_icons.py), loaded once as sprites; trinket colours.</summary>
internal static class Art
{
    private static readonly Dictionary<string, Sprite?> Sprites = new();
    private static readonly Dictionary<TrinketKind, (string Text, Color Color)> Colors = new();

    /// <summary>A sprite with its pivot in the middle; <paramref name="pixelsPerUnit"/> = how many pixels make 1 world unit.</summary>
    public static Sprite? Get(string name, float pixelsPerUnit = 128f)
    {
        var key = name + "@" + pixelsPerUnit;
        if (Sprites.TryGetValue(key, out var cached) && (cached == null || !cached.WasCollected)) return cached;
        Sprite? sprite = null;
        try
        {
            var asm = typeof(Art).Assembly;
            using var stream = asm.GetManifestResourceStream("SpellBrigadeTrinkets.Assets." + name + ".png");
            if (stream == null)
            {
                ModLog.WarnOnce("art-" + name, $"Embedded image {name}.png is missing.");
            }
            else
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)ms.ToArray()))
                {
                    tex.name = "SpellBrigadeTrinkets." + name;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
                    sprite.name = tex.name;
                    sprite.hideFlags = HideFlags.HideAndDontSave;
                }
                else
                {
                    ModLog.Error($"Embedded image {name}.png could not be decoded.");
                }
            }
        }
        catch (System.Exception ex)
        {
            ModLog.ErrorThrottled("art", ex, Time.unscaledTime, 60f);
        }

        Sprites[key] = sprite;
        return sprite;
    }

    public static Color ColorOf(TrinketKind kind)
    {
        var text = ModConfig.ColorText(kind);
        if (Colors.TryGetValue(kind, out var c) && c.Text == text) return c.Color;
        Color color;
        if (HexColor.TryParse(text, out var r, out var g, out var b, out var a)) color = new Color(r, g, b, a);
        else
        {
            var def = Trinkets.Of(kind);
            HexColor.TryParse(def.Color, out r, out g, out b, out a);
            color = new Color(r, g, b, a);
            ModLog.Warn($"{def.Name}.Color: '{text}' is not a colour like #7FD8FF; using {def.Color}.");
        }

        Colors[kind] = (text, color);
        return color;
    }
}
