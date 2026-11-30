namespace SpellBrigadeTrinkets.Core;

using System;
using System.Collections.Generic;

/// <summary>Strength, duration and spawn weight of one trinket (from the config).</summary>
public struct TrinketTuning
{
    public float Strength;
    public float Seconds;
    public float Weight;
}

/// <summary>Pure rules, unit-tested without the game.</summary>
public static class TrinketRules
{
    /// <summary>
    /// Picking up a buff you already have adds its full duration on top of what's left, up to <paramref name="cap"/>
    /// seconds left. Returns the new end time.
    /// </summary>
    public static float AddTime(float now, float currentEnd, float seconds, float cap)
    {
        float left = Math.Max(0f, currentEnd - now);
        float total = Math.Min(left + Math.Max(0f, seconds), Math.Max(cap, seconds));
        return now + total;
    }

    /// <summary>Weighted random pick; null when every weight is 0. <paramref name="roll"/> is in [0, 1).</summary>
    public static TrinketKind? Pick(IReadOnlyList<(TrinketKind Kind, float Weight)> weights, double roll)
    {
        double sum = 0;
        foreach (var w in weights) sum += Math.Max(0f, w.Weight);
        if (sum <= 0) return null;
        double target = Math.Clamp(roll, 0, 0.999999) * sum;
        double acc = 0;
        foreach (var w in weights)
        {
            if (w.Weight <= 0f) continue;
            acc += w.Weight;
            if (target < acc) return w.Kind;
        }

        for (int i = weights.Count - 1; i >= 0; i--)
            if (weights[i].Weight > 0f) return weights[i].Kind;
        return null;
    }

    /// <summary>
    /// The game's own buff can't be extended while it runs, so a longer buff is applied as a chain of game buffs:
    /// when the running piece ends and time is still owed, the next piece covers the rest. Returns the length of the
    /// piece to apply now, or 0 when nothing is due (a piece is still running, or the buff is over).
    /// </summary>
    public static float NextPiece(float now, float pieceEnd, float totalEnd, float minPiece = 0.25f)
    {
        if (now < pieceEnd) return 0f;
        float left = totalEnd - now;
        return left >= minPiece ? left : 0f;
    }

    /// <summary>0..1 of the buff still left, for the timer ring.</summary>
    public static float Fraction(float now, float end, float full)
    {
        if (full <= 0f) return 0f;
        return Math.Clamp((end - now) / full, 0f, 1f);
    }

    /// <summary>The banner line, e.g. "+40% move speed for 10 s".</summary>
    public static string EffectLine(TrinketDef def, TrinketTuning t)
    {
        var strength = Math.Abs(t.Strength - MathF.Round(t.Strength)) < 0.01f
            ? ((int)MathF.Round(t.Strength)).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : t.Strength.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        var seconds = ((int)MathF.Round(t.Seconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, def.EffectText, strength, seconds);
    }

    /// <summary>Opacity of a lying orb: blinks during its last <paramref name="blinkSeconds"/>.</summary>
    public static float OrbAlpha(float age, float lifetime, float blinkSeconds)
    {
        if (lifetime <= 0f) return 1f;
        float left = lifetime - age;
        if (left <= 0f) return 0f;
        if (left >= blinkSeconds || blinkSeconds <= 0f) return 1f;
        // 4 blinks per second, never fully gone
        return 0.35f + 0.65f * (0.5f + 0.5f * MathF.Cos(left * MathF.PI * 8f));
    }
}
