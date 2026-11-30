namespace SpellBrigadeTrinkets.Game;

using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// How big the game's own pickups are, so trinkets match them: measures the mesh bounds (world units) of a health
/// potion or magnet lying in the level, the first time one is around. Until then a size close to theirs is used.
/// </summary>
internal static class PickupScale
{
    /// <summary>Longest side used before a real pickup has been measured.</summary>
    private const float Fallback = 0.6f;

    private static float _measured = -1f;
    private static float _nextTry;

    /// <summary>Longest side (world units) a trinket should have.</summary>
    public static float Size => _measured > 0f ? _measured : Fallback;

    public static void Update(float now)
    {
        if (_measured > 0f || now < _nextTry) return;
        _nextTry = now + 3f;
        try
        {
            if (Try(Il2CppType.Of<HealthPickup>(), "health potion") || Try(Il2CppType.Of<MagnetPickup>(), "magnet")) return;
        }
        catch (Exception ex)
        {
            _nextTry = now + 30f;
            ModLog.WarnOnce("pickup-size", $"The game's pickups could not be measured ({ex.Message}); trinkets use {Fallback} units.");
        }
    }

    private static bool Try(Il2CppSystem.Type type, string what)
    {
        var found = UObject.FindObjectsOfType(type);
        foreach (var o in found)
        {
            var c = o?.TryCast<Component>();
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            var renderers = c.GetComponentsInChildren<Renderer>(false);
            Bounds? b = null;
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                // only the solid model: no particles, trails, glow sprites or ground decals
                if (r.TryCast<MeshRenderer>() == null && r.TryCast<SkinnedMeshRenderer>() == null) continue;
                if (b == null) b = r.bounds;
                else
                {
                    var bb = b.Value;
                    bb.Encapsulate(r.bounds);
                    b = bb;
                }
            }

            if (b == null) continue;
            var size = b.Value.size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (longest < 0.05f || longest > 5f) continue;
            _measured = longest;
            ModLog.Info(FormattableString.Invariant(
                $"Trinkets sized like the game's {what}: {size.x:0.00} x {size.y:0.00} x {size.z:0.00} units, longest side {longest:0.00}."));
            return true;
        }

        return false;
    }
}
