namespace SpellBrigadeTrinkets.Game;

using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;
using UnityEngine;

/// <summary>An orb this machine draws.</summary>
internal sealed class ShownOrb
{
    public OrbInfo Info;

    /// <summary>When this machine first heard of it (unscaled time), for the appear flare.</summary>
    public float Since;

    /// <summary>Game time it appeared, for the end-of-life blink.</summary>
    public float BornGameTime;
}

/// <summary>An active timed buff on some wizard (game time).</summary>
internal sealed class ShownBuff
{
    public ulong Client;
    public TrinketKind Kind;
    public float End;
    public float Full;

    /// <summary>Set for a buff shown for another mod (TrinketsBuffApi): its own key, picture and colour.</summary>
    public string? Key;
    public Sprite? Icon;
    public Color Color;
}

/// <summary>
/// Every machine (host included): what the host said is lying around and who has which buff, kept for the orb
/// renderer, the HUD and the wizard glow. Fed by <see cref="Net.Received"/>.
/// </summary>
internal static class ClientView
{
    public static readonly Dictionary<int, ShownOrb> Orbs = new();
    public static readonly List<ShownBuff> Buffs = new();

    /// <summary>Banner text for the local player, with the trinket it is about; consumed by the HUD.</summary>
    public static readonly Queue<(TrinketKind Kind, string Text)> Banners = new();

    private static readonly HashSet<int> Keep = new();
    private static readonly List<int> Drop = new();

    public static void Clear()
    {
        Orbs.Clear();
        Buffs.Clear();
        Banners.Clear();
        TrinketsBuffApi.Shown.Clear();
    }

    public static void Handle(TrinketMessage m)
    {
        float now = Time.unscaledTime;
        ulong local = Net.LocalClientId(Net.Manager);
        switch (m.Type)
        {
            case MessageType.Orbs:
                Keep.Clear();
                foreach (var o in m.Orbs)
                {
                    Keep.Add(o.Id);
                    if (Orbs.TryGetValue(o.Id, out var known)) known.Info = o;
                    else
                    {
                        Orbs[o.Id] = new ShownOrb { Info = o, Since = now, BornGameTime = Time.time };
                        Sounds.Spawned(new Vector3(o.X, o.Y, o.Z), now);
                    }
                }

                Drop.Clear();
                foreach (var id in Orbs.Keys)
                    if (!Keep.Contains(id)) Drop.Add(id);
                foreach (var id in Drop) Orbs.Remove(id);
                break;

            case MessageType.Taken:
            {
                Orbs.Remove(m.OrbId);
                // the game-style effect on the wizard; the old flat flash only if that could not be made
                long tf = Timing.Begin();
                if (!PickupFx.Play(m.Client, m.Kind, Time.time)) OrbRenderer.Burst(m.OrbId, m.Kind);
                Timing.End("view/pickup-fx", tf, UnityEngine.Time.unscaledTime);
                var def = Trinkets.Of(m.Kind);
                if (m.Client == local || def.Target == TrinketTarget.Team)
                    Banners.Enqueue((m.Kind, def.Name + "  " + TrinketRules.EffectLine(def, ModConfig.Tuning(m.Kind))));
                if (m.Client == local) TestHotkeys.ShootSoon(now, 0.5f, "pickup-" + m.Kind);
                break;
            }

            case MessageType.Buff:
            {
                ShownBuff? b = null;
                foreach (var x in Buffs)
                    if (x.Client == m.Client && x.Kind == m.Kind) b = x;
                if (b == null)
                {
                    b = new ShownBuff { Client = m.Client, Kind = m.Kind };
                    Buffs.Add(b);
                }

                b.End = Time.time + m.SecondsLeft;
                b.Full = m.FullSeconds;
                break;
            }

            case MessageType.Permanent:
                if (m.AllClients || m.Client == local) Effects.ApplyPermanentLocal(m.Kind, m.Amount, now);
                break;
        }
    }

    /// <summary>Forgets finished buffs.</summary>
    public static void Update()
    {
        float t = Time.time;
        for (int i = Buffs.Count - 1; i >= 0; i--)
            if (Buffs[i].End <= t) Buffs.RemoveAt(i);
    }
}
