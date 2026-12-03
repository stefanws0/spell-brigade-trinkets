namespace SpellBrigadeTrinkets.Game;

using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

/// <summary>
/// Finds slow frames: each sub-step of the mod's Update is timed, and any that takes over 2 ms is counted. The first
/// few are logged one by one, then a summary per sub-step (count and worst) every 60 s while there are any.
/// </summary>
internal static class Timing
{
    private const double SlowMs = 2.0;
    private static readonly Dictionary<string, (int Count, double Worst)> Slow = new();
    private static int _logged;
    private static float _nextSummary;

    public static long Begin() => Stopwatch.GetTimestamp();

    public static void End(string key, long start, float now)
    {
        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        if (ms < SlowMs) return;
        Slow.TryGetValue(key, out var s);
        Slow[key] = (s.Count + 1, ms > s.Worst ? ms : s.Worst);
        if (_logged++ < 12) ModLog.Info($"Slow frame part: {key} took {ms:0.0} ms.");
    }

    public static void Summary(float now)
    {
        if (now < _nextSummary) return;
        _nextSummary = now + 60f;
        if (Slow.Count == 0) return;
        var sb = new StringBuilder("Slow frame parts (over 2 ms) in the last minute:");
        foreach (var kv in Slow) sb.Append($" {kv.Key} {kv.Value.Count}x (worst {kv.Value.Worst:0.0} ms);");
        ModLog.Info(sb.ToString());
        Slow.Clear();
    }
}
