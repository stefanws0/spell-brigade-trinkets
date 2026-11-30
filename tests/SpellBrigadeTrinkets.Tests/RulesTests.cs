using SpellBrigadeTrinkets.Core;
using Xunit;

public class RulesTests
{
    [Fact]
    public void AddTime_FreshBuffGetsFullDuration() => Assert.Equal(110f, TrinketRules.AddTime(100f, 0f, 10f, 30f));

    [Fact]
    public void AddTime_StacksOnTopOfWhatIsLeft() => Assert.Equal(116f, TrinketRules.AddTime(100f, 106f, 10f, 30f));

    [Fact]
    public void AddTime_CapsAtMax() => Assert.Equal(130f, TrinketRules.AddTime(100f, 125f, 10f, 30f));

    [Fact]
    public void AddTime_CapNeverCutsASinglePickup() => Assert.Equal(140f, TrinketRules.AddTime(100f, 0f, 40f, 30f));

    [Fact]
    public void Pick_FollowsWeights()
    {
        var w = new[] { (TrinketKind.SwiftFeather, 1f), (TrinketKind.GoldPouch, 3f) };
        Assert.Equal(TrinketKind.SwiftFeather, TrinketRules.Pick(w, 0.1));
        Assert.Equal(TrinketKind.GoldPouch, TrinketRules.Pick(w, 0.3));
        Assert.Equal(TrinketKind.GoldPouch, TrinketRules.Pick(w, 0.9999));
    }

    [Fact]
    public void Pick_SkipsZeroWeightsAndAllZeroIsNull()
    {
        var w = new[] { (TrinketKind.SwiftFeather, 0f), (TrinketKind.HasteRune, 2f) };
        Assert.Equal(TrinketKind.HasteRune, TrinketRules.Pick(w, 0.0));
        Assert.Null(TrinketRules.Pick(new[] { (TrinketKind.SwiftFeather, 0f) }, 0.5));
    }

    [Fact]
    public void EffectLine_FillsStrengthAndSeconds() =>
        Assert.Equal("+40% move speed for 10 s", TrinketRules.EffectLine(Trinkets.Of(TrinketKind.SwiftFeather),
            new TrinketTuning { Strength = 40f, Seconds = 10f }));

    [Fact]
    public void OrbAlpha_SolidThenBlinksThenGone()
    {
        Assert.Equal(1f, TrinketRules.OrbAlpha(10f, 90f, 5f));
        var blink = TrinketRules.OrbAlpha(87f, 90f, 5f);
        Assert.InRange(blink, 0.35f, 1f);
        Assert.Equal(0f, TrinketRules.OrbAlpha(91f, 90f, 5f));
    }

    [Fact]
    public void DefsMatchEnumOrder()
    {
        for (int i = 0; i < Trinkets.All.Length; i++) Assert.Equal(i, (int)Trinkets.All[i].Kind);
    }
}

public class LedgerTests
{
    [Fact]
    public void FirstPickupAppliesAtOnce()
    {
        var l = new BuffLedger();
        l.Grant(1, TrinketKind.SwiftFeather, 0f, 10f, 30f, out var piece);
        Assert.Equal(10f, piece);
        Assert.Empty(l.Tick(5f));
    }

    [Fact]
    public void SecondPickupChainsAfterTheRunningPiece()
    {
        var l = new BuffLedger();
        l.Grant(1, TrinketKind.SwiftFeather, 0f, 10f, 30f, out _);
        var e = l.Grant(1, TrinketKind.SwiftFeather, 4f, 10f, 30f, out var piece);
        Assert.Equal(0f, piece);
        Assert.Equal(20f, e.TotalEnd);
        Assert.Empty(l.Tick(9.9f));
        var due = l.Tick(10f);
        Assert.Single(due);
        Assert.Equal(10f, due[0].Seconds, 3);
        Assert.Empty(l.Tick(15f));
        Assert.Empty(l.Tick(21f));
        Assert.Equal(0f, l.SecondsLeft(1, TrinketKind.SwiftFeather, 21f));
    }

    [Fact]
    public void PlayersAndKindsAreSeparate()
    {
        var l = new BuffLedger();
        l.Grant(1, TrinketKind.SwiftFeather, 0f, 10f, 30f, out var a);
        l.Grant(2, TrinketKind.SwiftFeather, 0f, 10f, 30f, out var b);
        l.Grant(1, TrinketKind.HasteRune, 0f, 12f, 30f, out var c);
        Assert.Equal(10f, a);
        Assert.Equal(10f, b);
        Assert.Equal(12f, c);
    }
}

public class MessageTests
{
    [Fact]
    public void OrbsRoundTrip()
    {
        var text = Messages.Orbs(new[] { new OrbInfo { Id = 3, Kind = TrinketKind.GiantCap, X = 1.5f, Y = 0f, Z = -2.25f },
            new OrbInfo { Id = 4, Kind = TrinketKind.GoldPouch, X = 0f, Y = 1f, Z = 2f } });
        var m = Messages.Decode(text)!;
        Assert.Equal(MessageType.Orbs, m.Type);
        Assert.Equal(2, m.Orbs.Count);
        Assert.Equal(TrinketKind.GiantCap, m.Orbs[0].Kind);
        Assert.Equal(-2.25f, m.Orbs[0].Z);
    }

    [Fact]
    public void EmptyOrbList() => Assert.Empty(Messages.Decode(Messages.Orbs(System.Array.Empty<OrbInfo>()))!.Orbs);

    [Fact]
    public void TakenBuffPermanentRoundTrip()
    {
        var t = Messages.Decode(Messages.Taken(7, 3, TrinketKind.WardCharm))!;
        Assert.Equal((7, 3UL, TrinketKind.WardCharm), (t.OrbId, t.Client, t.Kind));
        var b = Messages.Decode(Messages.Buff(2, TrinketKind.ManaSpring, 12.5f, 20f))!;
        Assert.Equal(12.5f, b.SecondsLeft);
        Assert.Equal(20f, b.FullSeconds);
        var all = Messages.Decode(Messages.Permanent(null, TrinketKind.GoldPouch, 25f))!;
        Assert.True(all.AllClients);
        var one = Messages.Decode(Messages.Permanent(5, TrinketKind.LuckyClover, 1f))!;
        Assert.False(one.AllClients);
        Assert.Equal(5UL, one.Client);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("XX;T;1;2;3")]
    [InlineData("TK1;T;1;2;99")]
    [InlineData("TK1;B;1;0;NaN;3")]
    [InlineData("TK1;O;1,2,3")]
    [InlineData("TK1;Z")]
    public void BadTextIsNull(string? text) => Assert.Null(Messages.Decode(text));
}
