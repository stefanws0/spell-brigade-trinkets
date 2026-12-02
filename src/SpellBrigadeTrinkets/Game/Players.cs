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

    // the wizard's buff-effect player (found under its body once, not by a level-wide search)
    internal PickupBuffEffectPlayer? Fx;
    internal IntPtr FxBody;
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

    private static float _nextFallback;
    private static readonly List<PlayerInfo> Fresh = new();

    /// <summary>
    /// The wizards from the game's own player list (GameplayPlayerManager.Identities): no level-wide object search,
    /// which costs several milliseconds (a dropped frame on weaker laptops). Entries are kept between lookups so
    /// cached parts (the buff-effect player) survive. A level-wide search only if the manager is missing, rarely.
    /// </summary>
    private static void Lookup()
    {
        try
        {
            ModLog.StepOnce("players", "Players: first lookup through GameplayPlayerManager");
            Fresh.Clear();
            var manager = Singleton<GameplayPlayerManager>.Instance;
            var list = manager != null ? manager.Identities : null;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++) Keep(list[i]);
            }
            else if (Time.unscaledTime >= _nextFallback)
            {
                _nextFallback = Time.unscaledTime + 15f;
                foreach (var obj in UObject.FindObjectsOfType(Il2CppType.Of<GameplayPlayerIdentity>()))
                    Keep(obj?.TryCast<GameplayPlayerIdentity>());
            }
            else return;

            All.Clear();
            All.AddRange(Fresh);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("players", ex, Time.unscaledTime, 30f);
        }
    }

    private static void Keep(GameplayPlayerIdentity? identity)
    {
        if (identity == null) return;
        PlayerInfo? info = null;
        foreach (var p in All)
            if (p.Identity != null && p.Identity.Pointer == identity.Pointer) { info = p; break; }
        info ??= new PlayerInfo { Identity = identity };
        info.Client = identity.OwnerClientId;
        info.IsLocal = identity.IsOwner;
        Fresh.Add(info);
    }

    /// <summary>The wizard's PickupBuffEffectPlayer, looked up under its body once per body.</summary>
    public static PickupBuffEffectPlayer? EffectPlayer(PlayerInfo p)
    {
        if (p.Body == null) return null;
        if (p.FxBody == p.Body.Pointer && (p.Fx == null || !p.Fx.WasCollected)) return p.Fx; // looked already for this body
        p.Fx = null;
        p.FxBody = p.Body.Pointer;
        var root = p.Body.root != null ? p.Body.root : p.Body;
        var c = root.GetComponentInChildren(Il2CppType.Of<PickupBuffEffectPlayer>(), true);
        p.Fx = c != null ? c.TryCast<PickupBuffEffectPlayer>() : null;
        if (p.Fx == null)
        {
            // not under the body: one level-wide search for this body (nearest one), then cached
            float best = 16f;
            foreach (var o in UObject.FindObjectsOfType<PickupBuffEffectPlayer>())
            {
                if (o == null) continue;
                float d = (o.transform.position - p.Body.position).sqrMagnitude;
                if (d < best) { best = d; p.Fx = o; }
            }
            ModLog.InfoOnce("fx-not-under-body", $"Buff-effect player not under the wizard's body; found by search: {p.Fx != null}.");
        }
        return p.Fx;
    }

    public static void Clear() => All.Clear();
}
