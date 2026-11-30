namespace SpellBrigadeTrinkets;

using BepInEx;
using BepInEx.Unity.IL2CPP;
using SpellBrigadeTrinkets.Game;

/// <summary>BepInEx entry point: config, the network message handler and the per-frame runner. No Harmony patches.</summary>
[BepInPlugin(Guid, Name, Version)]
[BepInDependency("com.stefanws0.spellbrigadetestkit", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Guid = "com.stefanws0.spellbrigadetrinkets";
    public const string Name = "SpellBrigadeTrinkets";
    public const string Version = "0.1.23";

    public override void Load()
    {
        ModLog.Init(Log);
        ModLog.Step("Load: config");
        ModConfig.Init(Config);
        Net.Received += ClientView.Handle;
        ModLog.Step("Load: registering TrinketsRunner");
        AddComponent<TrinketsRunner>();
        KitSelfTest.Register();
        ModLog.Step("Load: done");
        var off = ModConfig.Enabled.Value ? "" : " (General.Enabled is off: no trinkets spawn when you host)";
        ModLog.Info($"{Name} {Version} loaded{off}.");
    }
}
