namespace SpellBrigadeTrinkets.Game;

using System;
using System.Reflection;

/// <summary>
/// The Jackpot Coin gives one more pull on Arcane Row's Gamble slot machine through
/// <c>SpellBrigadeArcane.GambleApi</c> (CanGamble / AddPull). Looked up through reflection, so Trinkets works the same
/// with or without Arcane Row; without it (or without Gamble unlocked) the coin does not drop.
/// </summary>
internal static class GambleLink
{
    private static PropertyInfo? _canGamble;
    private static MethodInfo? _addPull;
    private static bool _looked;
    private static float _nextLook;
    private static readonly object[] Args = new object[1];

    /// <summary>True when the local wizard can use a Gamble pull in this mission.</summary>
    public static bool CanGamble(float now)
    {
        if (!Find(now)) return false;
        try
        {
            return _canGamble!.GetValue(null) is true;
        }
        catch (Exception ex)
        {
            Broken(ex);
            return false;
        }
    }

    /// <summary>Gives the local wizard one more Gamble pull; false when that was not possible.</summary>
    public static bool AddPull(float now)
    {
        if (!Find(now)) return false;
        try
        {
            Args[0] = "Jackpot Coin";
            return _addPull!.Invoke(null, Args) is true;
        }
        catch (Exception ex)
        {
            Broken(ex);
            return false;
        }
    }

    private static void Broken(Exception ex)
    {
        _canGamble = null;
        _addPull = null;
        _nextLook = float.MaxValue;
        ModLog.Warn($"Arcane Row's Gamble could not be reached; the Jackpot Coin is off. {ex.GetBaseException().Message}");
    }

    private static bool Find(float now)
    {
        if (_canGamble != null && _addPull != null) return true;
        if (_looked && now < _nextLook) return false;
        _looked = true;
        _nextLook = now + 10f;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.GetName().Name != "SpellBrigadeArcane") continue;
            var t = asm.GetType("SpellBrigadeArcane.GambleApi");
            var can = t?.GetProperty("CanGamble", BindingFlags.Public | BindingFlags.Static);
            var add = t?.GetMethod("AddPull", new[] { typeof(string) });
            if (can != null && add != null)
            {
                _canGamble = can;
                _addPull = add;
                ModLog.Info("Arcane Row's Gamble found: the Jackpot Coin can drop for wizards with Gamble.");
                return true;
            }

            ModLog.InfoOnce("gamble-old", "Arcane Row is installed but has no GambleApi yet, so the Jackpot Coin does not drop.");
            return false;
        }

        return false;
    }
}
