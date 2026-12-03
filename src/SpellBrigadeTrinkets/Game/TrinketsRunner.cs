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
        try { var t0 = Timing.Begin(); Players.Update(now); Timing.End("players", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("players", ex, now); }
        try { var t0 = Timing.Begin(); Net.EnsureHandler(Net.Manager); Timing.End("net", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("net", ex, now); }
        try
        {
            var t0 = Timing.Begin();
            if (Net.IsAuthority(Net.Manager)) HostDirector.Update(Time.time);
            else if (HostDirector.Active) HostDirector.Reset();
            Timing.End("host", t0, now);
        }
        catch (Exception ex) { ModLog.ErrorThrottled("host", ex, now); }

        try
        {
            var t0 = Timing.Begin();
            if (Players.Local == null && (ClientView.Orbs.Count > 0 || ClientView.Buffs.Count > 0 || TrinketsBuffApi.Shown.Count > 0)) ClientView.Clear();
            ClientView.Update();
            Timing.End("view", t0, now);
        }
        catch (Exception ex) { ModLog.ErrorThrottled("view", ex, now); }

        try { var t0 = Timing.Begin(); if (!Preload.Done && Players.Local == null) Preload.Step(); Timing.End("preload", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("preload", ex, now); }
        try { var t0 = Timing.Begin(); EffectBindings.Update(now); Timing.End("bindings", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("bindings", ex, now); }
        try { var t0 = Timing.Begin(); PickupScale.Update(now); Timing.End("pickup-size", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("pickup-size", ex, now); }
        try { var t0 = Timing.Begin(); OrbRenderer.Render(now); Timing.End("orbs", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("orbs", ex, now); }
        try { var t0 = Timing.Begin(); WizardGlow.Render(now); Timing.End("glow", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("glow", ex, now); }
        try { var t0 = Timing.Begin(); PickupFx.Update(Time.time); Timing.End("pickup-fx", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("pickup-fx", ex, now); }
        try { var t0 = Timing.Begin(); BuffHud.Render(now); Timing.End("hud", t0, now); } catch (Exception ex) { ModLog.ErrorThrottled("hud", ex, now); }
        Timing.Summary(now);
        try { var t0 = Timing.Begin(); TestHotkeys.Update(now); Timing.End("test-hotkeys", t0, now); /* debug captures (ReadPixels + PNG), only with Debug.TestHotkeys on */ } catch (Exception ex) { ModLog.ErrorThrottled("hotkeys", ex, now); }
    }

    /// <summary>Marks a normal quit, so the next start can tell a crash from a clean exit.</summary>
    public void OnApplicationQuit() => ModLog.Step(ModLog.CleanExit);
}
