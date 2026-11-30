namespace SpellBrigadeTrinkets;

using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;
using SpellBrigadeTrinkets.Game;
using UnityEngine;

/// <summary>
/// For other mods (the Minimap reads it through reflection, so neither mod needs the other): the trinkets lying on
/// the ground right now, as this machine sees them (host and clients alike). Every pickup Trinkets adds shows up
/// here, new kinds included. Keep the signatures as they are; add new methods instead of changing these.
/// </summary>
public static class TrinketsApi
{
    /// <summary>Bumped when something is added.</summary>
    public const int Version = 1;

    /// <summary>
    /// Clears the lists and fills them with one entry per trinket on the ground: its id (the same on every player's
    /// game), where it lies, its colour, its cream glyph (tint it with the colour; may be null) and its name.
    /// Returns how many there are.
    /// </summary>
    public static int Pickups(List<int> ids, List<Vector3> positions, List<Color> colors, List<Sprite?> icons, List<string> names)
    {
        ids.Clear();
        positions.Clear();
        colors.Clear();
        icons.Clear();
        names.Clear();
        foreach (var kv in ClientView.Orbs)
        {
            var info = kv.Value.Info;
            if (!Trinkets.IsValid((int)info.Kind)) continue;
            var def = Trinkets.Of(info.Kind);
            ids.Add(info.Id);
            positions.Add(new Vector3(info.X, info.Y, info.Z));
            colors.Add(Art.ColorOf(info.Kind));
            icons.Add(Art.Get("buff_" + def.Icon) ?? Art.Get(def.Icon));
            names.Add(def.Name);
        }

        return ids.Count;
    }
}
