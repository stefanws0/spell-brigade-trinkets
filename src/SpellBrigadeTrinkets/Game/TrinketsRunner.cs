namespace SpellBrigadeTrinkets.Game;

using System;
using UnityEngine;

/// <summary>
/// The mod's only injected MonoBehaviour (IL2CPP needs the IntPtr constructor). Lives on BepInEx's persistent
/// manager object, so it survives scene changes. Field-free on purpose: all state is in the static classes it calls.
/// </summary>
public class TrinketsRunner : MonoBehaviour
{
    public TrinketsRunner(IntPtr ptr) : base(ptr)
    {
    }

    public void Update()
    {
        var now = Time.unscaledTime;
        Step("players", now, () => Players.Update(now));
        Step("net", now, () => Net.EnsureHandler(Net.Manager));
        Step("host", now, () =>
        {
            if (Net.IsAuthority(Net.Manager)) HostDirector.Update(Time.time);
            else if (HostDirector.Active) HostDirector.Reset();
        });
        Step("view", now, () =>
        {
            if (Players.Local == null && (ClientView.Orbs.Count > 0 || ClientView.Buffs.Count > 0)) ClientView.Clear();
            ClientView.Update();
        });
        Step("bindings", now, () => EffectBindings.Update(now));
        Step("pickup-size", now, () => PickupScale.Update(now));
        Step("orbs", now, () => OrbRenderer.Render(now));
        Step("glow", now, () => WizardGlow.Render(now));
        Step("pickup-fx", now, () => PickupFx.Update(Time.time));
        Step("hud", now, () => BuffHud.Render(now));
        Step("hotkeys", now, () => TestHotkeys.Update(now));
    }

    private static void Step(string key, float now, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled(key, ex, now);
        }
    }

    /// <summary>Marks a normal quit, so the next start can tell a crash from a clean exit.</summary>
    public void OnApplicationQuit() => ModLog.Step(ModLog.CleanExit);
}
