namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections;
using System.Linq;
using SpellBrigadeTrinkets.Core;
using UnityEngine;

/// <summary>
/// Steps for the Test Kit's hands-free self-test (Test Kit 0.3.0+, found by reflection; nothing happens without it).
/// Checks what Stefan reported: trinket size against the game's potion/magnet, models on the ground, the buff icons
/// just above the HP bar and clear of other HUD, and a readable, counting-down seconds badge.
/// </summary>
internal static class KitSelfTest
{
    private const string Mod = "Trinkets";
    private static readonly Type? Api = Type.GetType("SpellBrigadeTestKit.SelfTestApi, SpellBrigadeTestKit");

    public static void Register()
    {
        if (Api == null) return;
        try
        {
            Add("pickup size", 700, MeasureSize);
            Add("all seven on the ground", 710, DropAll);
            Add("buff icons and counter", 720, PickUpAndCheckHud);
            ModLog.Info("Self-test steps registered with the Test Kit.");
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("selftest", $"Could not register self-test steps: {ex.Message}");
        }
    }

    private static void Add(string label, int order, Func<IEnumerator> step) =>
        Api!.GetMethod("AddStep")!.Invoke(null, new object[] { Mod, label, order, step });

    private static void Capture(string label) => Api?.GetMethod("Capture")!.Invoke(null, new object[] { Mod, label });
    private static bool Check(bool ok, string what) => (bool)Api!.GetMethod("Check")!.Invoke(null, new object[] { Mod, ok, what })!;
    private static void Mark(string text) => Api?.GetMethod("Mark")!.Invoke(null, new object[] { Mod, text });

    private static IEnumerator MeasureSize()
    {
        // the kit drops a health potion and a magnet at order 300; give the measuring a few samples
        float until = Time.unscaledTime + 15f;
        yield return (Func<bool>)(() => PickupScale.Measured || Time.unscaledTime > until);
        yield return 7f;
        Mark(FormattableString.Invariant($"pickup model longest side = {PickupScale.PickupLongest:0.00}, trinket size = {PickupScale.Size:0.00} units"));
        Check(PickupScale.Measured, "the game's potion or magnet was measured");
        Check(PickupScale.PickupLongest is > 0.2f and < 1.5f, FormattableString.Invariant($"pickup model {PickupScale.PickupLongest:0.00} is bottle-sized (0.2-1.5), no effect meshes"));
        Check(PickupScale.Size is > 0.3f and < 0.8f, FormattableString.Invariant($"trinket size {PickupScale.Size:0.00} is about half of 0.1.10's 1.22 (0.3-0.8)"));
    }

    private static IEnumerator DropAll()
    {
        HostDirector.SpawnTest(true);
        yield return 1.5f;
        Capture("all-seven-on-ground");
        // a second shot later, still next to the kit's potion and magnet if they lie close by
        yield return 2f;
        Capture("all-seven-size-vs-potion");
        var (shown, models) = OrbRenderer.Census();
        Mark($"lying trinkets drawn: {shown}, as 3D models: {models}");
        Check(shown == 7, $"7 trinkets drawn ({shown})");
        Check(models == 6, $"6 of them are models, the Ward Charm an orb ({models})");
    }

    private static IEnumerator PickUpAndCheckHud()
    {
        foreach (var kind in new[] { TrinketKind.SwiftFeather, TrinketKind.GiantCap, TrinketKind.ManaSpring })
            Check(HostDirector.TestTake(kind), $"picked up {Trinkets.Of(kind).Name}");
        var (players, covered) = EffectBindings.Coverage();
        Check(players > 0 && covered == players,
            $"{covered} of {players} wizard buff-effect lists hold real Size and XPGain entries (else Giant Cap / Mana Spring throw)");
        yield return 1.2f; // icons placed, banner showing
        Capture("buff-icons-banner");
        yield return 2.5f; // banner gone
        Capture("buff-icons");

        var bar = HudPlacer.Bar;
        var row = HudPlacer.LastRow;
        Mark($"HP bar {Fmt(bar)}, icon row {Fmt(row)}");
        Check(bar != null, "found the game's HP bar");
        if (bar != null && row != null)
        {
            Check(row.Value.yMin >= bar.Value.yMax, "icon row sits above the HP bar (not on it)");
            Check(row.Value.yMin - bar.Value.yMax < bar.Value.height * 3f, "icon row sits just above the bar, not floating high");
            Check(row.Value.xMax > bar.Value.center.x && row.Value.xMin < bar.Value.xMax + bar.Value.width * 0.5f,
                "icon row is at the bar's right end");
            var hit = HudPlacer.Overlapping(row.Value);
            Check(hit == null, hit == null ? "icon row overlaps no other HUD" : $"icon row overlaps '{hit.Value.Name}' {Fmt(hit.Value.Box)}");
        }

        var first = BuffHud.Counters();
        Mark("counters: " + string.Join(", ", first.Select(c => $"{c.Kind}={c.Shown} ({c.Left:0.0}s left)")));
        Check(first.Count == 3, $"3 buff icons shown ({first.Count})");
        foreach (var c in first)
            Check(int.TryParse(c.Shown, out var n) && Math.Abs(n - Mathf.CeilToInt(c.Left)) <= 1,
                $"{c.Kind} counter shows {c.Shown} for {c.Left:0.0} s left");
        yield return 3f;
        var later = BuffHud.Counters();
        Capture("buff-icons-3s-later");
        foreach (var c in later)
        {
            var before = first.FirstOrDefault(f => f.Kind == c.Kind);
            bool down = before.Shown != null && int.TryParse(c.Shown, out var now) && int.TryParse(before.Shown, out var was) && now < was;
            Check(down, $"{c.Kind} counted down {before.Shown} -> {c.Shown}");
        }
    }

    private static string Fmt(Rect? r) => r == null
        ? "none"
        : FormattableString.Invariant($"[x {r.Value.xMin:0}-{r.Value.xMax:0}, y {r.Value.yMin:0}-{r.Value.yMax:0}]");
}
