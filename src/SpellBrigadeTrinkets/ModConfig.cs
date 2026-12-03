namespace SpellBrigadeTrinkets;

using System.Collections.Generic;
using BepInEx.Configuration;
using SpellBrigadeTrinkets.Core;

/// <summary>BepInEx/config/com.stefanws0.spellbrigadetrinkets.cfg. Only the host's spawn and strength settings count in co-op.</summary>
internal static class ModConfig
{
    public static ConfigEntry<bool> Enabled = null!;
    public static ConfigEntry<float> EliteDropChance = null!;
    public static ConfigEntry<float> MapSpawnSeconds = null!;
    public static ConfigEntry<float> FirstMapSpawnSeconds = null!;
    public static ConfigEntry<int> MaxOnGround = null!;
    public static ConfigEntry<float> OrbLifetime = null!;
    public static ConfigEntry<float> PickupRadius = null!;
    public static ConfigEntry<float> MaxBuffSeconds = null!;
    public static ConfigEntry<float> OrbSize = null!;
    public static ConfigEntry<float> OrbHeight = null!;
    public static ConfigEntry<bool> ShowHud = null!;
    public static ConfigEntry<bool> UseModels = null!;
    public static ConfigEntry<float> HudScale = null!;
    public static ConfigEntry<float> HudBottom = null!;
    public static ConfigEntry<string> HudSide = null!;
    public static ConfigEntry<bool> ShowPickupText = null!;
    public static ConfigEntry<bool> WizardGlow = null!;
    public static ConfigEntry<bool> PickupFx = null!;
    public static ConfigEntry<string> PickupFxDonor = null!;
    public static ConfigEntry<bool> SpawnSound = null!;
    public static ConfigEntry<string> SpawnSoundFrom = null!;
    public static ConfigEntry<bool> LogEffects = null!;
    public static ConfigEntry<bool> TestHotkeys = null!;

    private static readonly Dictionary<TrinketKind, (ConfigEntry<float> Strength, ConfigEntry<float> Seconds, ConfigEntry<float> Weight,
        ConfigEntry<string> Color)> Items = new();

    public static void Init(ConfigFile cfg)
    {
        Enabled = cfg.Bind("General", "Enabled", true, "Trinkets drop from elites and appear on the map. Host setting in co-op.");

        EliteDropChance = cfg.Bind("Spawning", "EliteDropChance", 0.3f,
            new ConfigDescription("Chance (0-1) that a killed elite drops a trinket.", new AcceptableValueRange<float>(0f, 1f)));
        MapSpawnSeconds = cfg.Bind("Spawning", "MapSpawnSeconds", 75f,
            new ConfigDescription("Seconds between trinkets appearing somewhere on the map. 0 = never.", new AcceptableValueRange<float>(0f, 600f)));
        FirstMapSpawnSeconds = cfg.Bind("Spawning", "FirstMapSpawnSeconds", 45f,
            new ConfigDescription("Seconds into a mission before the first map trinket.", new AcceptableValueRange<float>(0f, 600f)));
        MaxOnGround = cfg.Bind("Spawning", "MaxOnGround", 3,
            new ConfigDescription("At most this many trinkets lying around; no new map trinket while there are this many.",
                new AcceptableValueRange<int>(1, 20)));
        OrbLifetime = cfg.Bind("Spawning", "Lifetime", 90f,
            new ConfigDescription("Seconds a trinket stays on the ground before it fades away (it blinks for the last 5). 0 = forever.",
                new AcceptableValueRange<float>(0f, 900f)));
        PickupRadius = cfg.Bind("Spawning", "PickupRadius", 1.6f,
            new ConfigDescription("How close (world units) a wizard has to walk to pick a trinket up.", new AcceptableValueRange<float>(0.5f, 6f)));
        MaxBuffSeconds = cfg.Bind("Buffs", "MaxSeconds", 30f,
            new ConfigDescription("Picking up a buff you already have adds its time, up to this many seconds left.",
                new AcceptableValueRange<float>(5f, 300f)));

        // Balance 1 (Stefan, 30 Nov: "a little stronger than the rest so people play it"): every buff stronger and
        // longer, more gold, elites drop a little more often.
        Item(cfg, TrinketKind.SwiftFeather, 50f, "Percent move speed.", 14f, 10f);
        Item(cfg, TrinketKind.HasteRune, 60f, "Percent cast speed.", 15f, 10f);
        Item(cfg, TrinketKind.GiantCap, 60f, "Percent spell size.", 18f, 10f);
        Item(cfg, TrinketKind.WardCharm, 0f, "Unused (the Ward makes you untouchable).", 6f, 8f);
        Item(cfg, TrinketKind.ManaSpring, 100f, "Percent extra mana (XP) for every wizard.", 25f, 8f);
        Item(cfg, TrinketKind.LuckyClover, 1f, "Extra rerolls, kept for the rest of the mission.", 0f, 5f);
        Item(cfg, TrinketKind.GoldPouch, 40f, "Gold for every wizard, added straight away.", 0f, 5f);
        Item(cfg, TrinketKind.JackpotCoin, 1f,
            "Extra pulls on Arcane Row's Gamble slot machine this mission. Only drops while the host has Gamble; a wizard without Gamble who picks one up gets 40 gold instead.",
            0f, 4f);
        Migrate(cfg);

        OrbSize = cfg.Bind("Look", "OrbSize", 1f,
            new ConfigDescription("Size of a trinket on the ground. 1 = as big as the game's own health potion and magnet (measured in the level).", new AcceptableValueRange<float>(0.3f, 4f)));
        OrbHeight = cfg.Bind("Look", "OrbHeight", 1f,
            new ConfigDescription("How high above the ground the orb floats.", new AcceptableValueRange<float>(0f, 4f)));
        UseModels = cfg.Bind("Look", "UseModels", true, "Show trinkets that have a 3D model as that model (with a soft glow behind it). Off = glowing orbs with icons for all.");
        ShowHud = cfg.Bind("Look", "ShowHud", true, "Icons with a timer ring for your active trinket buffs, plus a short banner on pickup.");
        HudScale = cfg.Bind("Look", "HudScale", 1f,
            new ConfigDescription("Size of the buff icons.", new AcceptableValueRange<float>(0.5f, 3f)));
        ShowPickupText = cfg.Bind("Look", "ShowPickupText", false, "Show a line of text (like \"Gold Pouch  Team: +25 gold\") when a trinket is picked up. Off by default: the buff icon says it.");
        HudSide = cfg.Bind("Look", "HudSide", "Right",
            new ConfigDescription("Which side of the game's health/spell bar the buff icons sit on. They slide further out by themselves when other HUD art is in the way.",
                new AcceptableValueList<string>("Right", "Left")));
        HudBottom = cfg.Bind("Look", "HudBottom", 60f,
            new ConfigDescription("Only used when the game's health bar can't be found: distance of the buff icons from the bottom of the screen (pixels at 1080p).",
                new AcceptableValueRange<float>(0f, 1000f)));
        WizardGlow = cfg.Bind("Look", "WizardGlow", true, "A soft glow in the buff's colour under every buffed wizard (yours and your teammates').");
        PickupFx = cfg.Bind("Look", "PickupEffect", true, "On pickup, the wizard plays the game's own super-pickup buff effect, recoloured to the trinket with the trinket's symbol.");
        PickupFxDonor = cfg.Bind("Look", "PickupEffectFrom", "MovementSpeed", "Which of the game's buff effects the pickup effect is made from: MovementSpeed, FireRate or CriticalChance.");

        SpawnSound = cfg.Bind("Sound", "SpawnSound", true, "Play a sound when a trinket appears on the ground (borrowed from the game).");
        SpawnSoundFrom = cfg.Bind("Sound", "SpawnSoundFrom", "Potion", "Which of the game's pickups lends its spawn sound: Potion, Magnet or Chest.");

        LogEffects = cfg.Bind("Debug", "LogEffects", true, "Write a log line for every spawn, pickup and buff.");
        TestHotkeys = cfg.Bind("Debug", "TestHotkeys", false,
            "For testing, as host inside a mission: Ctrl+T drops the next trinket next to your wizard, Ctrl+Shift+T drops all seven.");
    }

    private static void Item(ConfigFile cfg, TrinketKind kind, float strength, string strengthText, float seconds, float weight)
    {
        var def = Trinkets.Of(kind);
        var section = def.Name.Replace(" ", "");
        var s = cfg.Bind(section, "Strength", strength, strengthText);
        var t = cfg.Bind(section, "Seconds", seconds,
            new ConfigDescription(def.IsTimed ? "How long it lasts." : "Unused (this one lasts the whole mission).",
                new AcceptableValueRange<float>(0f, 300f)));
        var w = cfg.Bind(section, "Weight", weight,
            new ConfigDescription("How often it drops compared to the others. 0 = never.", new AcceptableValueRange<float>(0f, 100f)));
        var c = cfg.Bind(section, "Color", def.Color, "Orb colour, as #RRGGBB.");
        Items[kind] = (s, t, w, c);
    }

    /// <summary>
    /// Existing configs keep their old numbers, so a balance change resets the balance settings to the new defaults
    /// once (Debug.BalanceVersion records it). Looks, colours and weights are left alone.
    /// </summary>
    private static void Migrate(ConfigFile cfg)
    {
        const int Current = 1;
        var version = cfg.Bind("Debug", "BalanceVersion", 0, "Which balance pass this config has; the mod updates it itself.");
        if (version.Value >= Current) return;
        foreach (var e in Items.Values)
        {
            e.Strength.Value = (float)e.Strength.DefaultValue;
            e.Seconds.Value = (float)e.Seconds.DefaultValue;
        }

        EliteDropChance.Value = (float)EliteDropChance.DefaultValue;
        version.Value = Current;
        ModLog.Info("Trinkets balance pass 1: buff strengths, durations and the elite drop chance set to the new defaults.");
    }

    public static TrinketTuning Tuning(TrinketKind kind)
    {
        var e = Items[kind];
        return new TrinketTuning { Strength = e.Strength.Value, Seconds = e.Seconds.Value, Weight = e.Weight.Value };
    }

    public static string ColorText(TrinketKind kind) => Items[kind].Color.Value;
}
