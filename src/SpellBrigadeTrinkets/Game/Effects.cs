namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SpellBrigadeTrinkets.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// What trinkets actually do, through the game's own systems:
///  * timed buffs (host): <c>BuffApplier.ApplyStatBuff</c> / <c>ApplyInvincibilityBuff</c>, the same networked calls the
///    game's "super pickups" use, so the buff reaches the right wizard in co-op and the game plays its own buff effect;
///  * Lucky Clover (on the picker's machine): a permanent +1 <c>Rerolls</c> stat modifier on the local wizard, added like
///    the Elements mod's Stoneskin armor;
///  * Gold Pouch (on every machine): <c>LocalPlayer.AddGold</c>, the player's own gold.
/// </summary>
internal static class Effects
{
    private static BuffApplier? _applier;
    private static float _nextApplierLookup;
    private static int _applierTries;
    private static readonly List<StaticStatModifier> Permanent = new();
    private static PlayerStats? _permanentOwner;
    private static bool _loggedCheck;

    public static void Reset()
    {
        _applier = null;
        Permanent.Clear();
        _permanentOwner = null;
    }

    private static BuffApplier? Applier(float now)
    {
        try
        {
            if (_applier != null && !_applier.WasCollected) return _applier;
        }
        catch
        {
            _applier = null;
        }

        if (now < _nextApplierLookup) return null;
        // level-wide search, only until found (cached after), backing off while it is missing
        _nextApplierLookup = now + Mathf.Min(4f, Mathf.Pow(2f, _applierTries++));
        ModLog.StepOnce("applier", "Effects: first BuffApplier lookup");
        var found = UObject.FindObjectOfType(Il2CppType.Of<BuffApplier>());
        _applier = found != null ? found.TryCast<BuffApplier>() : null;
        if (_applier != null) _applierTries = 0;
        if (_applier == null) ModLog.WarnOnce("no-applier", "The game's BuffApplier was not found in this mission; timed trinkets do nothing.");
        return _applier;
    }

    /// <summary>Host: apply one piece of a timed buff to a wizard.</summary>
    public static void ApplyTimed(ulong client, TrinketKind kind, float seconds, float now)
    {
        var def = Trinkets.Of(kind);
        var tuning = ModConfig.Tuning(kind);
        var applier = Applier(now);
        if (applier == null) return;
        try
        {
            float before = StatOf(client, def);
            if (def.Effect == TrinketEffect.Invulnerable)
            {
                ModLog.StepOnce("invuln", "Effects: first ApplyInvincibilityBuff");
                applier.ApplyInvincibilityBuff(client, seconds);
            }
            else if (Enum.TryParse<StatType>(def.Stat, out var stat))
            {
                EffectBindings.Now(Time.unscaledTime);
                ModLog.StepOnce("stat-buff", "Effects: first ApplyStatBuff");
                applier.ApplyStatBuff(client, stat, tuning.Strength, seconds);
            }

            if (ModConfig.LogEffects.Value)
                ModLog.Info(FormattableString.Invariant($"{def.Name}: client {client}, {seconds:0.#} s piece (stat before {before:0.##})."));
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("apply-" + kind, ex, now);
        }
    }

    /// <summary>Logs a stat once a moment after the first buff, so the strength's unit can be checked in the log.</summary>
    public static void CheckStat(ulong client, TrinketKind kind)
    {
        if (_loggedCheck || !ModConfig.LogEffects.Value) return;
        var def = Trinkets.Of(kind);
        if (def.Effect != TrinketEffect.TimedStat) return;
        _loggedCheck = true;
        ModLog.Info(FormattableString.Invariant($"{def.Name}: client {client} {def.Stat} with the buff = {StatOf(client, def):0.##}."));
    }

    private static float StatOf(ulong client, TrinketDef def)
    {
        try
        {
            if (!Enum.TryParse<StatType>(def.Stat, out var stat)) return float.NaN;
            var mgr = GameplayPlayerManager.Instance;
            return mgr != null ? mgr.GetStatFor(client, stat) : float.NaN;
        }
        catch
        {
            return float.NaN;
        }
    }

    /// <summary>On the machine the bonus is for: a permanent trinket effect.</summary>
    public static void ApplyPermanentLocal(TrinketKind kind, float amount, float now)
    {
        var def = Trinkets.Of(kind);
        try
        {
            if (kind == TrinketKind.JackpotCoin)
            {
                int pulls = Math.Max(1, (int)Math.Round(amount));
                int given = 0;
                for (int i = 0; i < pulls; i++)
                    if (GambleLink.AddPull(now)) given++;
                if (given > 0)
                {
                    ModLog.Info($"Jackpot Coin: +{given} Gamble pull(s).");
                    return;
                }

                // no Gamble on this wizard: the coin is still worth something
                var me = LocalPlayer.Instance;
                if (me != null)
                {
                    me.AddGold(40);
                    ModLog.Info("Jackpot Coin: no Gamble here, +40 gold instead.");
                }

                return;
            }

            if (kind == TrinketKind.GoldPouch)
            {
                var lp = LocalPlayer.Instance;
                if (lp == null)
                {
                    ModLog.WarnOnce("no-local-player", "LocalPlayer not found; the Gold Pouch gave nothing.");
                    return;
                }

                int gold = Math.Max(0, (int)Math.Round(amount));
                ModLog.StepOnce("gold", "Effects: first LocalPlayer.AddGold");
                lp.AddGold(gold);
                ModLog.Info($"Gold Pouch: +{gold} gold (now {lp.GetGold()}).");
                return;
            }

            if (!Enum.TryParse<StatType>(def.Stat, out var stat)) return;
            var local = Players.Local;
            var stats = local?.Identity.stats;
            if (stats == null) return;
            if (_permanentOwner == null || stats.Pointer != _permanentOwner.Pointer)
            {
                Permanent.Clear(); // a new mission: the old stats object and its modifiers are gone
                _permanentOwner = stats;
            }

            var m = new StaticStatModifier();
            m.StatType = stat;
            m.Value = amount;
            ModLog.StepOnce("permanent", "Effects: first AddCharacterStatModifier");
            stats.AddCharacterStatModifier(m);
            Permanent.Add(m);
            ModLog.Info(FormattableString.Invariant($"{def.Name}: +{amount:0.##} {stat}, now {stats.GetCharacterValue(stat):0.##}."));
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("permanent-" + kind, ex, now);
        }
    }
}
