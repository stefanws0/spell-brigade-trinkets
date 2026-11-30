namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SpellBrigadeTrinkets.Core;
using UObject = UnityEngine.Object;

/// <summary>
/// The game's <c>PickupBuffEffectPlayer</c> (one per wizard, on every machine) plays a particle effect when a pickup
/// buff starts, and looks the effect up with <c>First(stat)</c> in its <c>statEffects</c> list. That list only holds the
/// stats the game's own super pickups use, so a Giant Cap (Size) or Mana Spring (XPGain) buff made it throw. The throw
/// happens inside <c>PlayerBuffer.BuffAndRemoveAfterDuration</c> before the removal timer starts, so the buff never
/// ended. Fix (no Harmony): give every effect player a binding for each stat trinkets buff that it lacks, reusing one
/// of its own effects. Runs every 2 s on every machine with the mod, so clients' copies are covered too.
/// </summary>
internal static class EffectBindings
{
    private static float _next;
    private static readonly List<StatType> Needed = new();

    /// <summary>Right before a buff is applied, so a fresh mission's wizards are covered too.</summary>
    public static void Now(float now)
    {
        _next = 0f;
        Update(now);
    }

    public static void Update(float now)
    {
        if (now < _next) return;
        _next = now + 2f;
        if (Needed.Count == 0)
            foreach (var d in Trinkets.All)
                if (d.Effect == TrinketEffect.TimedStat && Enum.TryParse<StatType>(d.Stat, out var s) && !Needed.Contains(s))
                    Needed.Add(s);

        try
        {
            var found = UObject.FindObjectsOfType(Il2CppType.Of<PickupBuffEffectPlayer>());
            foreach (var o in found)
            {
                var p = o?.TryCast<PickupBuffEffectPlayer>();
                if (p == null) continue;
                var list = p.statEffects;
                if (list == null || list.Count == 0) continue;
                var have = new HashSet<StatType>();
                var names = new List<string>();
                for (int i = 0; i < list.Count; i++)
                {
                    have.Add(list[i].StatType);
                    names.Add(list[i].StatType.ToString());
                }

                var donor = list[0];
                for (int i = 0; i < list.Count; i++)
                    if (list[i].StatType == StatType.FireRate) donor = list[i];

                bool missing = false;
                foreach (var stat in Needed) missing |= !have.Contains(stat);
                if (!missing) continue;
                var added = new List<string>();
                foreach (var stat in Needed)
                {
                    if (have.Contains(stat)) continue;
                    var b = new PickupBuffEffectPlayer.StatEffectBinding { StatType = stat, Effect = donor.Effect };
                    list.Add(b);
                    added.Add(stat.ToString());
                }

                ModLog.InfoOnce("bindings-" + string.Join(",", added),
                    $"Buff effects: the game had [{string.Join(", ", names)}]; added [{string.Join(", ", added)}] (reusing the {donor.StatType} effect) so those buffs start and end cleanly.");
            }
        }
        catch (Exception ex)
        {
            _next = now + 30f;
            ModLog.ErrorThrottled("bindings", ex, now, 60f);
        }
    }
}
