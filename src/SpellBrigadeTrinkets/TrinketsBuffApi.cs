namespace SpellBrigadeTrinkets;

using System;
using System.Collections.Generic;
using SpellBrigadeTrinkets.Game;
using UnityEngine;

/// <summary>
/// For other mods (called by reflection, so they work without Trinkets): show a timed buff of their own in the
/// trinket buff row beside the health bar, in the same style (icon, colour ring that empties, seconds left, punch on
/// arrival, blink at the end). Local to this player's screen; timers run on game time (Time.time) like trinket buffs.
/// </summary>
public static class TrinketsBuffApi
{
    /// <summary>Bumped when something is added.</summary>
    public const int Version = 1;

    internal static readonly List<ShownBuff> Shown = new();
    private static readonly Dictionary<string, int> Kinds = new(StringComparer.Ordinal);

    /// <summary>
    /// Shows (or refreshes) the buff <paramref name="key"/> for <paramref name="seconds"/> of game time. Calling it
    /// again with the same key restarts its timer (and the arrival punch), and takes the new icon and colour.
    /// <paramref name="icon"/> is drawn tinted towards <paramref name="color"/> (a cream or white glyph works best).
    /// Returns false if the key is empty or seconds is not positive.
    /// </summary>
    public static bool ShowBuff(string key, Sprite? icon, Color color, float seconds)
    {
        if (string.IsNullOrEmpty(key) || !(seconds > 0f)) return false;
        if (!Kinds.TryGetValue(key, out var kind)) Kinds[key] = kind = 100 + Kinds.Count;
        float end = Time.time + seconds;
        foreach (var b in Shown)
        {
            if (b.Key != key) continue;
            b.Icon = icon;
            b.Color = color;
            b.End = end;
            b.Full = seconds;
            return true;
        }

        Shown.Add(new ShownBuff { Kind = (Core.TrinketKind)kind, Key = key, Icon = icon, Color = color, End = end, Full = seconds });
        return true;
    }

    /// <summary>Removes the buff <paramref name="key"/> at once (nothing happens if it isn't shown).</summary>
    public static void HideBuff(string key) => Shown.RemoveAll(b => b.Key == key);

    /// <summary>Seconds of game time left on <paramref name="key"/> (0 if not shown).</summary>
    public static float SecondsLeft(string key)
    {
        foreach (var b in Shown)
            if (b.Key == key) return Mathf.Max(0f, b.End - Time.time);
        return 0f;
    }

    internal static void Expire(float now) => Shown.RemoveAll(b => b.End <= now);
}
