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
            Add("all trinkets on the ground", 710, DropAll);
            Add("buff icons and counter", 720, PickUpAndCheckHud);
            Add("jackpot coin gives a Gamble pull", 730, CoinGivesPull);
            Add("pickup effect on the wizard, close up", 740, PickupEffectCloseUp);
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
    private static void Call(string name, params object[] args)
    {
        try
        {
            Api?.GetMethod(name)?.Invoke(null, args);
        }
        catch (Exception ex)
        {
            Mark($"kit {name} failed: {ex.GetBaseException().Message}");
        }
    }

    private static void Mark(string text) => Api?.GetMethod("Mark")!.Invoke(null, new object[] { Mod, text });

    private static IEnumerator MeasureSize()
    {
        // the kit drops a health potion and a magnet at order 300; give the measuring a few samples
        float until = Time.unscaledTime + 40f; // shops can pause the game first (all-mods round 12-03)
        yield return (Func<bool>)(() => PickupScale.Measured || Time.unscaledTime > until);
        yield return 7f;
        Mark(FormattableString.Invariant($"pickup model longest side = {PickupScale.PickupLongest:0.00}, trinket size = {PickupScale.Size:0.00} units"));
        Check(PickupScale.Measured, "the game's potion or magnet was measured");
        Check(PickupScale.PickupLongest is > 0.2f and < 1.5f, FormattableString.Invariant($"pickup model {PickupScale.PickupLongest:0.00} is bottle-sized (0.2-1.5), no effect meshes"));
        Check(PickupScale.Size is > 0.75f and < 1.1f, FormattableString.Invariant($"trinket size {PickupScale.Size:0.00} is 20% over 0.1.18's 0.76 (0.75-1.1)"));
        Mark(FormattableString.Invariant($"trinkets spin at {PickupScale.SpinSpeed:0} degrees a second"));
    }

    private static IEnumerator DropAll()
    {
        // natural drops may already lie around in an all-mods round: count only what this step adds
        var (shown0, models0) = OrbRenderer.Census();
        int sounds0 = Sounds.Played;
        HostDirector.SpawnTest(true);
        yield return 1.5f;
        Mark($"spawn sound: {(Sounds.Source == "" ? "none found" : "the game's " + Sounds.Source)}, played {Sounds.Played - sounds0}x for this drop");
        Check(Sounds.Played > sounds0, "trinkets appearing played the game's pickup spawn sound");
        Capture("all-seven-on-ground");
        // a second shot later, still next to the kit's potion and magnet if they lie close by
        yield return 2f;
        Capture("all-seven-size-vs-potion");
        var (shownAll, modelsAll) = OrbRenderer.Census();
        int shown = shownAll - shown0, models = modelsAll - models0;
        Mark($"lying trinkets drawn: {shownAll} ({shown0} already there), as 3D models: {modelsAll} ({models0} already there)");
        Check(shown == Trinkets.All.Length, $"{Trinkets.All.Length} trinkets added by the test drop ({shown})");
        Check(models == Trinkets.All.Length, $"all {Trinkets.All.Length} are 3D models, the Jackpot Coin included ({models})");
        bool beams = AppDomain.CurrentDomain.GetAssemblies().Any(x => x.GetName().Name == "SpellBrigadeLootBeams");
        if (beams) Check(LootBeamsLink.Linked, "Loot Beams 0.3.0+ found, trinkets report their beams to it");
        else Mark("Loot Beams not installed, no beam check");
    }

    /// <summary>
    /// Close-up shots of the effect on the wizard at pickup: the game's own super-pickup buff effects for reference,
    /// the old trinket pickup (effect off), then the new one for three trinkets. Also writes every layer of the game's
    /// buff effects to the log and their pictures into the result folder.
    /// </summary>
    private static IEnumerator PickupEffectCloseUp()
    {
        var local = Players.Local;
        if (local?.Body == null) { Check(false, "local wizard found"); yield break; }
        var fx = Players.EffectPlayer(local);
        Check(fx != null, "found the wizard's buff effect player");
        if (fx == null) yield break;

        Call("Quiet", true);
        Call("ClearEnemies");
        Call("HideLootBeams", true);
        Call("CloseUpFollow", local.Body, 7f);
        Call("ClearPlayerSpells"); // kit 0.3.26+: vines, fists and other lasting spells out of the shots
        yield return 3f; // spells cast before Quiet expire
        try
        {
            PickupFx.Dump(fx, Api?.GetProperty("OutputDir")?.GetValue(null) as string);
        }
        catch (Exception ex)
        {
            Mark("buff effect dump failed: " + ex.GetBaseException().Message);
        }

        // lying trinkets up close while they spin: the triangle sort (20 a second since 0.1.27) must never show a
        // model's far side through its near side
        {
            var at = local.Body.position + local.Body.right * 4.5f;
            HostDirector.Spawn(at, TrinketKind.SwiftFeather, "self-test");
            HostDirector.Spawn(at + local.Body.forward * 1.2f, TrinketKind.GoldPouch, "self-test");
            yield return 0.8f;
            Call("CloseUp", at + local.Body.forward * 0.6f, 3.5f);
            yield return 0.6f;
            for (int i = 0; i < 4; i++)
            {
                Capture($"lying-spin-{i}");
                yield return 0.23f;
            }

            HostDirector.TestTake(TrinketKind.SwiftFeather);
            HostDirector.TestTake(TrinketKind.GoldPouch);
            Call("CloseUpFollow", local.Body, 7f);
            yield return 2.5f;
        }

        // the game's own effects, as the reference for style
        foreach (var stat in new[] { StatType.MovementSpeed })
        {
            if (PickupFx.DonorEffect(fx, stat) == null) continue;
            fx.PlayEffectFor(stat);
            yield return 0.12f;
            Capture($"vanilla-{stat}-0.1s");
            yield return 0.25f;
            Capture($"vanilla-{stat}-0.35s");
            yield return 0.4f;
            Capture($"vanilla-{stat}-0.75s");
            yield return 1.6f;
        }

        // before (the old flat flash) and after (the new effect). The kit only waits on numbers and Func<bool>, not on
        // nested enumerators, so this is one flat loop.
        var runs = new[] { (TrinketKind.GiantCap, "before"), (TrinketKind.SwiftFeather, "after"), (TrinketKind.ManaSpring, "after"), (TrinketKind.GoldPouch, "after") };
        foreach (var (kind, tag) in runs)
        {
            PickupFx.Force = tag == "after";
            PickupFx.LastKind = null;
            var body = local.Body!;
            HostDirector.Spawn(body.position + body.right * 3f, kind, "self-test");
            yield return 0.4f;
            Check(HostDirector.TestTake(kind), $"picked up {Trinkets.Of(kind).Name} ({tag})");
            var name = Trinkets.Of(kind).Name.Replace(' ', '-');
            yield return 0.1f;
            Capture($"{tag}-{name}-0.1s");
            yield return 0.25f;
            Capture($"{tag}-{name}-0.35s");
            yield return 0.4f;
            Capture($"{tag}-{name}-0.75s");
            yield return 0.5f;
            Capture($"{tag}-{name}-1.25s");
            if (tag == "after")
            {
                Mark($"{Trinkets.Of(kind).Name}: made from '{PickupFx.LastDonor}', {PickupFx.LastLayers} layers, {PickupFx.LastEmblems} emblem layer(s) with the trinket glyph");
                Check(PickupFx.LastKind == kind && PickupFx.LastLayers > 0, $"{Trinkets.Of(kind).Name} pickup effect copied the game's buff effect");
                Check(PickupFx.LastKind == kind && PickupFx.LastEmblems == 1, $"{Trinkets.Of(kind).Name} pickup effect shows the trinket's symbol on its one icon layer");
            }
            else Check(PickupFx.LastKind == null, "with the effect off, no pickup effect was made");
            yield return 1.6f;
        }

        yield return 1.5f;
        Check(PickupFx.Alive == 0, $"pickup effects cleaned up ({PickupFx.Alive} left)");
        PickupFx.Force = null;
        Call("CloseUpOff");
        Call("HideLootBeams", false);
        Call("Quiet", false);
    }

    /// <summary>Picks up the Jackpot Coin from the test drop and checks Arcane Row's pull count went up by one.</summary>
    private static IEnumerator CoinGivesPull()
    {
        var api = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(x => x.GetName().Name == "SpellBrigadeArcane")?.GetType("SpellBrigadeArcane.GambleApi");
        var pulls = api?.GetProperty("PullsLeft");
        if (pulls == null)
        {
            Mark("Arcane Row with GambleApi not installed, no Jackpot Coin pull check");
            yield break;
        }

        bool can = GambleLink.CanGamble(Time.time);
        int before = pulls.GetValue(null) is int b ? b : -1;
        Check(HostDirector.TestTake(TrinketKind.JackpotCoin), "picked up the Jackpot Coin");
        yield return 0.5f;
        int after = pulls.GetValue(null) is int a ? a : -1;
        Mark($"Gamble pulls left: {before} before the coin, {after} after (CanGamble = {can})");
        if (can) Check(after == before + 1, $"the Jackpot Coin added one Gamble pull ({before} -> {after})");
        else Check(after == before, $"no Gamble yet, so no pull added and 40 gold given instead ({before} -> {after})");
    }

    private static IEnumerator PickUpAndCheckHud()
    {
        foreach (var kind in new[] { TrinketKind.SwiftFeather, TrinketKind.GiantCap, TrinketKind.ManaSpring })
            Check(HostDirector.TestTake(kind), $"picked up {Trinkets.Of(kind).Name}");
        var (players, covered) = EffectBindings.Coverage();
        Check(players > 0 && covered == players,
            $"{covered} of {players} wizard buff-effect lists hold real Size and XPGain entries (else Giant Cap / Mana Spring throw)");
        yield return 0.15f; // ring burst on the ground, icons punching in, ring at the wizard's feet
        Capture("pickup-burst");
        yield return 1.05f; // icons placed
        Capture("buff-icons-banner");
        Check(!BuffHud.BannerShown, "no pickup text (like '+25 gold') on screen");
        yield return 2.5f; // banner gone
        Capture("buff-icons");

        var bar = HudPlacer.Bar;
        var row = HudPlacer.LastRow;
        Mark($"HP bar {Fmt(bar)}, icon row {Fmt(row)}");
        Check(bar != null, "found the game's HP bar");
        if (bar != null && row != null)
        {
            Check(row.Value.xMin >= bar.Value.xMax, "icon row starts right of the HP bar's right tip");
            // measured from the tip, or from the last HUD piece beside it (Elements' stoneskin bar) that the row slid past
            float edge = Mathf.Max(bar.Value.xMax, HudPlacer.TipEdge);
            Mark($"row placed after x {edge:0} (bar tip {bar.Value.xMax:0})");
            Check(row.Value.xMin - edge < bar.Value.height * 2f, "icon row sits right next to the tip (or the HUD piece beside it), not far off");
            Check(Mathf.Abs(row.Value.center.y - bar.Value.center.y) < bar.Value.height, "icon row is level with the bar");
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

        // another mod's buff in the same row (TrinketsBuffApi, used by Arcane Row's Taskmaster frenzy)
        var coin = Art.Get("buff_" + Trinkets.Of(TrinketKind.JackpotCoin).Icon);
        Check(TrinketsBuffApi.ShowBuff("selftest-api", coin, new Color(1f, 0.8f, 0.25f), 6f), "TrinketsBuffApi.ShowBuff accepted a buff");
        yield return 0.6f;
        Capture("buff-api-row");
        var api = BuffHud.Counters().FirstOrDefault(c => (int)c.Kind >= 100);
        Check(api.Shown != null, "the other mod's buff is in the buff row");
        Check(api.Shown == "6" || api.Shown == "5", $"its counter shows {api.Shown ?? "nothing"} for about 5.4 s left");
        var apiRow = HudPlacer.LastRow;
        var apiHit = apiRow != null ? HudPlacer.Overlapping(apiRow.Value) : null;
        Check(apiHit == null, apiHit == null ? "the longer row overlaps no other HUD" : $"the longer row overlaps '{apiHit.Value.Name}'");
        TrinketsBuffApi.HideBuff("selftest-api");
        yield return 0.3f;
        Check(!BuffHud.Counters().Any(c => (int)c.Kind >= 100), "TrinketsBuffApi.HideBuff removed it");

        // wait for Swift Feather's last seconds: its icon throbs and blinks
        var feather = BuffHud.Counters().FirstOrDefault(c => c.Kind == TrinketKind.SwiftFeather);
        yield return Mathf.Max(0.2f, feather.Left - 1.5f);
        var ending = BuffHud.Counters().FirstOrDefault(c => c.Kind == TrinketKind.SwiftFeather);
        Mark(FormattableString.Invariant($"Swift Feather has {ending.Left:0.0} s left"));
        Capture("buff-expiring");
    }

    private static string Fmt(Rect? r) => r == null
        ? "none"
        : FormattableString.Invariant($"[x {r.Value.xMin:0}-{r.Value.xMax:0}, y {r.Value.yMin:0}-{r.Value.yMax:0}]");
}
