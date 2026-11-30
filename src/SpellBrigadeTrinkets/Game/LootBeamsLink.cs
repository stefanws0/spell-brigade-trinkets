namespace SpellBrigadeTrinkets.Game;

using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Loot Beams (0.3.0+) puts a beam on items other mods report through <c>SpellBrigadeLootBeams.LootBeamsApi.Show</c>.
/// Looked up through reflection, so Trinkets works the same with or without Loot Beams installed.
/// </summary>
internal static class LootBeamsLink
{
    private static MethodInfo? _show;
    private static bool _looked;
    private static float _nextLook;
    private static readonly object[] Args = new object[4];

    /// <summary>True once Loot Beams' API was found.</summary>
    public static bool Linked => _show != null;

    public static void Show(int id, Vector3 groundPosition, Color color, float now)
    {
        if (_show == null)
        {
            if (_looked && now < _nextLook) return;
            _looked = true;
            _nextLook = now + 10f;
            Find();
            if (_show == null) return;
        }

        try
        {
            Args[0] = "Trinkets";
            Args[1] = id;
            Args[2] = groundPosition;
            Args[3] = color;
            _show.Invoke(null, Args);
        }
        catch (Exception ex)
        {
            _show = null;
            _nextLook = now + 1e9f;
            ModLog.Warn($"Loot Beams could not show a beam on a trinket; beams on trinkets are off. {ex.GetBaseException().Message}");
        }
    }

    private static void Find()
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.GetName().Name != "SpellBrigadeLootBeams") continue;
            var m = asm.GetType("SpellBrigadeLootBeams.LootBeamsApi")?.GetMethod("Show",
                new[] { typeof(string), typeof(int), typeof(Vector3), typeof(Color) });
            if (m != null)
            {
                _show = m;
                ModLog.Info("Loot Beams found: trinkets on the ground get a beam in their colour.");
            }
            else
            {
                ModLog.InfoOnce("lootbeams-old", "Loot Beams is installed but older than 0.3.0, so trinkets get no beam.");
            }
            return;
        }
    }
}
