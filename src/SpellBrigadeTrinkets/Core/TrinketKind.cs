namespace SpellBrigadeTrinkets.Core;

/// <summary>The trinkets. The numbers are part of the network messages: never renumber, only add.</summary>
public enum TrinketKind
{
    SwiftFeather = 0,
    HasteRune = 1,
    GiantCap = 2,
    WardCharm = 3,
    ManaSpring = 4,
    LuckyClover = 5,
    GoldPouch = 6,
    JackpotCoin = 7,
}

/// <summary>What a trinket does when picked up.</summary>
public enum TrinketEffect
{
    /// <summary>A timed percentage buff on one of the wizard's stats (through the game's own buff system).</summary>
    TimedStat,

    /// <summary>The game's own invulnerability buff.</summary>
    Invulnerable,

    /// <summary>A permanent stat bonus for the rest of the mission.</summary>
    PermanentStat,
}

/// <summary>Who gets the effect.</summary>
public enum TrinketTarget
{
    Picker,
    Team,
}

/// <summary>The fixed facts about one trinket. Strengths and durations come from the config (see <see cref="TrinketTuning"/>).</summary>
public sealed class TrinketDef
{
    public TrinketDef(TrinketKind kind, string name, string icon, string color, TrinketEffect effect, TrinketTarget target,
        string stat, string effectText)
    {
        Kind = kind;
        Name = name;
        Icon = icon;
        Color = color;
        Effect = effect;
        Target = target;
        Stat = stat;
        EffectText = effectText;
    }

    public TrinketKind Kind { get; }
    public string Name { get; }

    /// <summary>Embedded PNG name without extension.</summary>
    public string Icon { get; }

    /// <summary>Default orb colour, #RRGGBB.</summary>
    public string Color { get; }

    public TrinketEffect Effect { get; }
    public TrinketTarget Target { get; }

    /// <summary>The game's StatType name (TimedStat / PermanentStat), else empty.</summary>
    public string Stat { get; }

    /// <summary>Banner text with {0} for the strength and {1} for the seconds.</summary>
    public string EffectText { get; }

    public bool IsTimed => Effect != TrinketEffect.PermanentStat;
}

public static class Trinkets
{
    public static readonly TrinketDef[] All =
    {
        new(TrinketKind.SwiftFeather, "Swift Feather", "feather", "#7FD8FF", TrinketEffect.TimedStat, TrinketTarget.Picker,
            "MovementSpeed", "+{0}% move speed for {1} s"),
        new(TrinketKind.HasteRune, "Haste Rune", "rune", "#FF9A3C", TrinketEffect.TimedStat, TrinketTarget.Picker,
            "FireRate", "+{0}% cast speed for {1} s"),
        new(TrinketKind.GiantCap, "Giant Cap", "mushroom", "#E8504A", TrinketEffect.TimedStat, TrinketTarget.Picker,
            "Size", "+{0}% spell size for {1} s"),
        new(TrinketKind.WardCharm, "Ward Charm", "ward", "#D8E2F0", TrinketEffect.Invulnerable, TrinketTarget.Picker,
            "", "Untouchable for {1} s"),
        new(TrinketKind.ManaSpring, "Mana Spring", "spring", "#3CE0C0", TrinketEffect.TimedStat, TrinketTarget.Team,
            "XPGain", "Team: +{0}% mana for {1} s"),
        new(TrinketKind.LuckyClover, "Lucky Clover", "clover", "#5BD65B", TrinketEffect.PermanentStat, TrinketTarget.Picker,
            "Rerolls", "+{0} reroll this mission"),
        new(TrinketKind.GoldPouch, "Gold Pouch", "pouch", "#FFC93C", TrinketEffect.PermanentStat, TrinketTarget.Team,
            "", "Team: +{0} gold"),
        // Arcane Row's Gamble jackpot coin (Stefan's Meshy model): one more pull on the slot machine this mission.
        new(TrinketKind.JackpotCoin, "Jackpot Coin", "coin", "#FF5FA2", TrinketEffect.PermanentStat, TrinketTarget.Picker,
            "", "+{0} Gamble pull"),
    };

    public static TrinketDef Of(TrinketKind kind) => All[(int)kind];

    public static bool IsValid(int kind) => kind >= 0 && kind < All.Length;
}
