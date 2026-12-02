namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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
    /// <summary>Seconds until the next look once every effect player found has its bindings.</summary>
    private const float SettledSeconds = 2f; // cheap now (per wizard, no level-wide search), so no long back-off
    private static int _logs;
    private static readonly List<StatType> Needed = new();

    /// <summary>Right before a buff is applied, so a fresh mission's wizards are covered too.</summary>
    public static void Now(float now)
    {
        _next = 0f;
        Update(now);
    }

    /// <summary>Self-test: how many in-level effect players there are, and how many have every needed stat with an effect.</summary>
    public static (int Players, int Covered) Coverage()
    {
        int players = 0, covered = 0;
        foreach (var info in Players.All)
        {
            var p = Players.EffectPlayer(info);
            var list = p?.statEffects;
            if (list == null) continue;
            players++;
            var ok = new HashSet<StatType>();
            for (int i = 0; i < list.Count; i++)
                if (list[i].Effect != null) ok.Add(list[i].StatType);
            bool all = Needed.Count > 0;
            foreach (var s in Needed) all &= ok.Contains(s);
            if (all) covered++;
        }
        return (players, covered);
    }

    /// <summary>A particle system on the effect player that never shows anything (emission and renderer off).</summary>
    private static UnityEngine.ParticleSystem? QuietEffect(PickupBuffEffectPlayer p)
    {
        try
        {
            var t = p.transform.Find("TrinketsQuietEffect");
            if (t != null)
            {
                var have = t.GetComponent<UnityEngine.ParticleSystem>();
                if (have != null) return have;
            }

            var go = new UnityEngine.GameObject("TrinketsQuietEffect");
            go.transform.SetParent(p.transform, false);
            var ps = go.AddComponent<UnityEngine.ParticleSystem>();
            ps.Stop(true, UnityEngine.ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.maxParticles = 0;
            var emission = ps.emission;
            emission.enabled = false;
            var r = go.GetComponent<UnityEngine.ParticleSystemRenderer>();
            if (r != null) r.enabled = false;
            return ps;
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("quiet-effect", $"Could not make a silent buff effect; reusing the game's. {ex.GetBaseException().Message}");
            return null;
        }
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
            // every wizard's own effect player, found under its body (Players.EffectPlayer), not by a level-wide
            // search: those walk every loaded object and cost a frame on weaker laptops. Now() runs this right
            // before every buff, so a wizard spawned since the last pass is covered before its first trinket buff.
            int checkedPlayers = 0, fixedPlayers = 0;
            foreach (var info in Players.All)
            {
                var p = Players.EffectPlayer(info);
                if (p == null) continue;
                var list = p.statEffects;
                if (list == null || list.Count == 0) continue;
                checkedPlayers++;
                var have = new HashSet<StatType>();
                var names = new List<string>();
                var broken = new List<int>(); // entries an older build wrote wrongly (stat read back as garbage)
                for (int i = 0; i < list.Count; i++)
                {
                    var st = list[i].StatType;
                    names.Add(Enum.IsDefined(typeof(StatType), st) ? st.ToString() : "broken");
                    if (Enum.IsDefined(typeof(StatType), st)) have.Add(st);
                    else broken.Add(i);
                }

                PickupBuffEffectPlayer.StatEffectBinding? donor = null;
                for (int i = 0; i < list.Count; i++)
                    if (Enum.IsDefined(typeof(StatType), list[i].StatType) && list[i].Effect != null
                        && (donor == null || list[i].StatType == StatType.FireRate)) donor = list[i];
                if (donor == null) continue;

                bool missing = false;
                foreach (var stat in Needed) missing |= !have.Contains(stat);
                if (!missing) continue;
                fixedPlayers++;
                var added = new List<string>();
                foreach (var stat in Needed)
                {
                    if (have.Contains(stat)) continue;
                    int index;
                    if (broken.Count > 0) { index = broken[0]; broken.RemoveAt(0); }
                    else
                    {
                        // List<struct>.Add through the interop writes the wrapper's pointer instead of the struct
                        // (0.1.13 read back "-1571616592(no effect)"), so Add only grows the list and the slot is
                        // then written in place with the real struct layout
                        list.Add(donor);
                        index = list.Count - 1;
                    }
                    // The donor's particles carry the game's own buff emblem (cast speed), which read wrong on a Mana
                    // Spring or Giant Cap (Stefan, 30 Nov), so these stats get a silent effect: the trinket's own ring
                    // at the wizard's feet and the pickup burst are the visuals.
                    var quiet = QuietEffect(p);
                    if (!StructSlot.Write(list.Pointer, index, (int)stat, (quiet ?? donor.Effect).Pointer, out var why))
                    {
                        ModLog.Warn($"Could not add the {stat} buff effect: {why}.");
                        _next = now + 1e9f; // never retry a layout we do not understand
                        return;
                    }
                    added.Add(stat.ToString());
                }

                // read the list back: proves the entries really landed in the game's list
                var after = new List<string>();
                var fresh = p.statEffects;
                for (int i = 0; i < fresh.Count; i++) after.Add((Enum.IsDefined(typeof(StatType), fresh[i].StatType) ? fresh[i].StatType.ToString() : "broken") + (fresh[i].Effect != null ? "" : "(no effect)"));
                if (_logs++ < 8)
                    ModLog.Info($"Buff effects on '{p.gameObject.name}' ({(p.gameObject.scene.IsValid() ? "in the level" : "prefab")}): had [{string.Join(", ", names)}], added [{string.Join(", ", added)}] (silent effect, {donor!.StatType} as fallback); list now [{string.Join(", ", after)}].");
            }

            // Everything found already has its bindings (the prefab too, so wizards spawned later come with them):
            // this search walks every loaded object, so it backs off. Now() still runs it right before a buff.
            if (checkedPlayers > 0 && fixedPlayers == 0) _next = now + SettledSeconds;
        }
        catch (Exception ex)
        {
            _next = now + 30f;
            ModLog.ErrorThrottled("bindings", ex, now, 60f);
        }
    }
}

/// <summary>Writes one <c>StatEffectBinding</c> straight into the game's list storage (IL2CPP layout).</summary>
internal static class StructSlot
{
    public static bool Write(IntPtr list, int index, int stat, IntPtr effect, out string why)
    {
        why = "";
        var hdr = (uint)(IntPtr.Size * 2); // Il2CppObject: klass + monitor
        var listClass = IL2CPP.il2cpp_object_get_class(list);
        var itemsField = IL2CPP.il2cpp_class_get_field_from_name(listClass, "_items");
        if (itemsField == IntPtr.Zero) { why = "no _items field"; return false; }
        var items = Marshal.ReadIntPtr(list + (int)IL2CPP.il2cpp_field_get_offset(itemsField));
        if (items == IntPtr.Zero) { why = "no storage"; return false; }

        var klass = Il2CppClassPointerStore<PickupBuffEffectPlayer.StatEffectBinding>.NativeClassPtr;
        uint align = 0;
        int size = IL2CPP.il2cpp_class_value_size(klass, ref align);
        var fs = IL2CPP.il2cpp_class_get_field_from_name(klass, "<StatType>k__BackingField");
        var fe = IL2CPP.il2cpp_class_get_field_from_name(klass, "<Effect>k__BackingField");
        if (fs == IntPtr.Zero || fe == IntPtr.Zero) { why = "struct fields not found"; return false; }
        uint so = IL2CPP.il2cpp_field_get_offset(fs), eo = IL2CPP.il2cpp_field_get_offset(fe);
        if (so >= hdr) so -= hdr; // value type field offsets include the object header
        if (eo >= hdr) eo -= hdr;
        if (size <= 0 || so + 4 > size || eo + IntPtr.Size > size) { why = $"odd layout (size {size}, stat {so}, effect {eo})"; return false; }

        // Il2CppArray: header, bounds pointer, max_length, then the elements
        long length = Marshal.ReadInt64(items + (int)hdr + IntPtr.Size);
        if (index < 0 || index >= length) { why = $"slot {index} outside storage of {length}"; return false; }
        var slot = items + (int)hdr + IntPtr.Size * 2 + index * size;
        for (int b = 0; b < size; b++) Marshal.WriteByte(slot + b, 0);
        Marshal.WriteInt32(slot + (int)so, stat);
        IL2CPP.il2cpp_gc_wbarrier_set_field(items, slot + (int)eo, effect);
        return true;
    }
}
