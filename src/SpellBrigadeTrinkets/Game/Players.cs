namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>One wizard in the mission.</summary>
internal sealed class PlayerInfo
{
    public ulong Client;
    public GameplayPlayerIdentity Identity = null!;
    public Transform? Body;
    public bool IsLocal;
    public bool Alive;
}

/// <summary>
/// Every wizard in the mission (identities looked up again at most every second, positions read every frame).
/// The same lookups the other StrayingFox mods use: GameplayPlayerIdentity, its currentGameplayPlayer, OwnerClientId.
/// </summary>
internal static class Players
{
    private const float LookupSeconds = 1f;

    public static readonly List<PlayerInfo> All = new();
    private static float _nextLookup;

    public static PlayerInfo? Local
    {
        get
        {
            foreach (var p in All)
                if (p.IsLocal) return p;
            return null;
        }
    }

    public static PlayerInfo? Find(ulong client)
    {
        foreach (var p in All)
            if (p.Client == client) return p;
        return null;
    }

    public static void Update(float now)
    {
        if (now >= _nextLookup)
        {
            _nextLookup = now + LookupSeconds;
            Lookup();
        }

        for (int i = All.Count - 1; i >= 0; i--)
        {
            var p = All[i];
            try
            {
                if (p.Identity == null || p.Identity.WasCollected)
                {
                    All.RemoveAt(i);
                    continue;
                }

                var body = p.Identity.currentGameplayPlayer;
                p.Body = body != null ? body.transform : null;
                p.Alive = p.Body != null && p.Body.gameObject.activeInHierarchy && !IsDown(body!);
            }
            catch
            {
                All.RemoveAt(i);
            }
        }
    }

    private static bool IsDown(Unity.Netcode.NetworkObject body)
    {
        try
        {
            var gp = body.GetComponent<GameplayPlayer>();
            var health = gp != null ? gp.HealthContainer : null;
            return health != null && health.CurrentHealth <= 0f;
        }
        catch
        {
            return false;
        }
    }

    private static void Lookup()
    {
        try
        {
            ModLog.StepOnce("players", "Players: first GameplayPlayerIdentity lookup");
            All.Clear();
            var found = UObject.FindObjectsOfType(Il2CppType.Of<GameplayPlayerIdentity>());
            if (found == null) return;
            foreach (var obj in found)
            {
                var identity = obj?.TryCast<GameplayPlayerIdentity>();
                if (identity == null) continue;
                All.Add(new PlayerInfo { Client = identity.OwnerClientId, Identity = identity, IsLocal = identity.IsOwner });
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("players", ex, Time.unscaledTime, 30f);
        }
    }

    public static void Clear() => All.Clear();
}
