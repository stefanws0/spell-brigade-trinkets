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

    // Plain try blocks, not lambdas: a lambda that reads "now" is a new object every frame.
    public void Update()
    {
        var now = Time.unscaledTime;
        try { Players.Update(now); } catch (Exception ex) { ModLog.ErrorThrottled("players", ex, now); }
        try { Net.EnsureHandler(Net.Manager); } catch (Exception ex) { ModLog.ErrorThrottled("net", ex, now); }
        try
        {
            if (Net.IsAuthority(Net.Manager)) HostDirector.Update(Time.time);
            else if (HostDirector.Active) HostDirector.Reset();
        }
        catch (Exception ex) { ModLog.ErrorThrottled("host", ex, now); }

        try
        {
            if (Players.Local == null && (ClientView.Orbs.Count > 0 || ClientView.Buffs.Count > 0)) ClientView.Clear();
            ClientView.Update();
        }
        catch (Exception ex) { ModLog.ErrorThrottled("view", ex, now); }

        try { if (!Preload.Done && Players.Local == null) Preload.Step(); } catch (Exception ex) { ModLog.ErrorThrottled("preload", ex, now); }
        try { EffectBindings.Update(now); } catch (Exception ex) { ModLog.ErrorThrottled("bindings", ex, now); }
        try { PickupScale.Update(now); } catch (Exception ex) { ModLog.ErrorThrottled("pickup-size", ex, now); }
        try { OrbRenderer.Render(now); } catch (Exception ex) { ModLog.ErrorThrottled("orbs", ex, now); }
        try { WizardGlow.Render(now); } catch (Exception ex) { ModLog.ErrorThrottled("glow", ex, now); }
        try { PickupFx.Update(Time.time); } catch (Exception ex) { ModLog.ErrorThrottled("pickup-fx", ex, now); }
        try { BuffHud.Render(now); } catch (Exception ex) { ModLog.ErrorThrottled("hud", ex, now); }
        try { TestHotkeys.Update(now); } catch (Exception ex) { ModLog.ErrorThrottled("hotkeys", ex, now); }
    }

    /// <summary>Marks a normal quit, so the next start can tell a crash from a clean exit.</summary>
    public void OnApplicationQuit() => ModLog.Step(ModLog.CleanExit);
}
