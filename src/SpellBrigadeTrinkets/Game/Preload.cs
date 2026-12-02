namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;

/// <summary>
/// Builds the trinket models and pictures while no mission runs (menus, the hub, loading), one piece per frame, so the
/// first trinkets dropping in a mission don't stall the frame building eight models at once (self-test round 64b
/// measured a 485 ms frame there). Anything not ready yet still loads on first use, as before.
/// </summary>
internal static class Preload
{
    private static List<Action>? _work;
    private static int _next;

    public static bool Done { get; private set; }

    public static void Step()
    {
        if (Done) return;
        if (_work == null)
        {
            _work = new List<Action>();
            foreach (var d in Trinkets.All)
            {
                var def = d;
                _work.Add(() => Models.Get(def.Kind));
                _work.Add(() => Art.Get("fx_" + def.Icon));
                _work.Add(() => Art.Get("buff_" + def.Icon));
                _work.Add(() => Art.Get(def.Icon));
            }
        }

        if (_next >= _work.Count)
        {
            Done = true;
            ModLog.Info($"Preloaded {_work.Count} trinket models and pictures outside a mission.");
            return;
        }

        try
        {
            _work[_next]();
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("preload", $"Preloading trinket art failed ({ex.Message}); it loads on first use instead.");
        }
        _next++;
    }
}
