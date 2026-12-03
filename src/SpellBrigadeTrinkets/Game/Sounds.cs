namespace SpellBrigadeTrinkets.Game;

using System;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using UnityEngine;

/// <summary>
/// Trinket sounds, borrowed from the game (it plays everything through FMOD): a trinket appearing on the ground plays
/// the spawn sound of one of the game's own pickups (config Sound.SpawnFrom: the health potion, the magnet or the
/// artifact chest). The sound player is read once from the loaded prefabs; if anything is missing the mod stays silent.
/// </summary>
internal static class Sounds
{
    private static FMODUnity.EventReference _spawn;
    private static bool _have;
    private static bool _broken;
    private static int _tries;
    private static float _nextTry;
    private static float _lastSpawn = -10f;

    /// <summary>Self-test: spawn sounds played so far, and which pickup lent the sound.</summary>
    public static int Played { get; private set; }
    public static string Source { get; private set; } = "";

    /// <summary>Closer together than this, several trinkets appearing at once (a late join, an elite pack) play one sound.</summary>
    private const float MinGap = 0.2f;

    public static void Spawned(Vector3 at, float now)
    {
        if (_broken || !ModConfig.SpawnSound.Value) return;
        if (now - _lastSpawn < MinGap) return;
        if (!_have && !Find(now)) return;
        _lastSpawn = now;
        try
        {
            FMODUnity.RuntimeManager.PlayOneShot(_spawn, at);
            Played++;
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.WarnOnce("spawn-sound", $"The trinket spawn sound could not be played ({ex.Message}); trinkets stay silent.");
        }
    }

    private static bool Find(float now)
    {
        if (_tries >= 5 || now < _nextTry) return false;
        _tries++;
        _nextTry = now + 10f;
        try
        {
            return FindCore();
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.WarnOnce("spawn-sound-find", $"The game's pickup sounds could not be read ({ex.Message}); trinkets stay silent.");
            return false;
        }
    }

    // separate method: a missing FMOD/interop type surfaces as an exception inside the try above
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool FindCore()
    {
        var from = ModConfig.SpawnSoundFrom.Value.Trim().ToLowerInvariant();
        // includes prefabs that are loaded but not in the level, so it works before any potion has dropped
        if (from.StartsWith("magnet"))
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<MagnetPickupSoundPlayer>()))
            {
                var p = o?.TryCast<MagnetPickupSoundPlayer>();
                if (p == null) continue;
                return Take(p.spawnSound, "magnet");
            }
        }
        else if (from.StartsWith("chest"))
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<ArtifactChestSoundPlayer>()))
            {
                var p = o?.TryCast<ArtifactChestSoundPlayer>();
                if (p == null) continue;
                return Take(p.spawnSound, "artifact chest");
            }
        }
        else
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<HealthPickupSoundPlayer>()))
            {
                var p = o?.TryCast<HealthPickupSoundPlayer>();
                if (p == null) continue;
                return Take(p.spawnSound, "health potion");
            }
        }

        ModLog.Info($"No '{from}' sound player loaded yet; trying again for the trinket spawn sound later.");
        return false;
    }

    private static bool Take(FMODUnity.EventReference e, string what)
    {
        if (e.IsNull)
        {
            ModLog.Info($"The game's {what} has no spawn sound set; trinkets stay silent.");
            _broken = true;
            return false;
        }

        _spawn = e;
        _have = true;
        Source = what;
        ModLog.Info($"Trinkets appear with the game's {what} spawn sound.");
        return true;
    }
}
