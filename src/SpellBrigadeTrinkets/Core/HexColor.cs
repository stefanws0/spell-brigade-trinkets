namespace SpellBrigadeTrinkets.Core;

using System.Globalization;

/// <summary>Reads the colour settings: "#RRGGBB" or "#RRGGBBAA", with or without the '#'.</summary>
public static class HexColor
{
    /// <summary>True and the channels as 0..1 when <paramref name="text"/> is a valid colour, else false.</summary>
    public static bool TryParse(string? text, out float r, out float g, out float b, out float a)
    {
        r = g = b = 0f;
        a = 1f;
        if (text == null) return false;
        var s = text.Trim();
        if (s.StartsWith("#")) s = s.Substring(1);
        if (s.Length != 6 && s.Length != 8) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        if (s.Length == 6) v = (v << 8) | 0xFF;
        r = ((v >> 24) & 0xFF) / 255f;
        g = ((v >> 16) & 0xFF) / 255f;
        b = ((v >> 8) & 0xFF) / 255f;
        a = (v & 0xFF) / 255f;
        return true;
    }
}
