namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Host only: notices elite kills without patching the game. Four times a second it walks <c>Enemy.AllEnemies</c>
/// for new elites and ones that left the list; every frame it reads only the elites it already knows (their
/// position and health). An elite that drops to 0 health, or leaves the list while nearly dead, counts as killed
/// there. Elite types come from the run's configurations (as in the Health Bars mod).
/// </summary>
internal static class EliteWatcher
{
    private sealed class Seen
    {
        public Vector3 Position;
        public float HealthFraction = 1f;
        public bool Reported;
        public int Frame;
        public Enemy? Enemy;
        public EnemyHealthContainer? Health;
    }

    /// <summary>Seconds between walks of the whole enemy list (hundreds of enemies late in a run).</summary>
    private const float SweepSeconds = 0.25f; // 0.1 s cost a frame spike in big hordes on weak laptops
    private static float _nextSweep;

    private static readonly Dictionary<int, Seen> Tracked = new();
    private static readonly List<int> Gone = new();
    private static readonly HashSet<int> EliteTypes = new();
    private static IntPtr _runPtr;
    private static int _frame;

    /// <summary>An elite died at this position.</summary>
    public static Action<Vector3>? Killed;

    public static void Reset()
    {
        Tracked.Clear();
        EliteTypes.Clear();
        _runPtr = IntPtr.Zero;
        _nextSweep = 0f;
    }

    public static void Update(RunManager rm)
    {
        if (rm.Pointer != _runPtr)
        {
            Reset();
            _runPtr = rm.Pointer;
            AddElites(rm.Configuration);
            AddElites(rm.verdantMeadowsConfiguration);
            AddElites(rm.frozenAncientsConfiguration);
            AddElites(rm.pyrestormPitConfiguration);
            AddElites(rm.astralPlanesConfiguration);
            AddElites(rm.swampConfiguration);
            ModLog.Info($"Run started: {EliteTypes.Count} elite enemy types can drop trinkets.");
        }

        // every frame: only the elites already known
        foreach (var s in Tracked.Values)
        {
            try
            {
                var e = s.Enemy;
                if (e == null || !e.isActiveAndEnabled) continue;
                s.Position = e.transform.position;
                var health = s.Health;
                if (health != null && health.MaxHealth > 0f) s.HealthFraction = health.CurrentHealth / health.MaxHealth;
                if (s.HealthFraction <= 0f && !s.Reported)
                {
                    s.Reported = true;
                    Killed?.Invoke(s.Position);
                }
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("elite", ex, Time.unscaledTime, 30f);
            }
        }

        float real = Time.unscaledTime;
        if (real < _nextSweep) return;
        _nextSweep = real + SweepSeconds;

        var all = Enemy.AllEnemies;
        if (all == null) return;
        _frame++;
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            if (e == null) continue;
            try
            {
                if (!EliteTypes.Contains((int)e.EnemyType)) continue;
                int id = e.GetInstanceID();
                if (!Tracked.TryGetValue(id, out var s))
                {
                    s = new Seen { Enemy = e, Health = e.GetComponent<EnemyHealthContainer>() };
                    Tracked[id] = s;
                    if (e.isActiveAndEnabled)
                    {
                        s.Position = e.transform.position;
                        if (s.Health != null && s.Health.MaxHealth > 0f) s.HealthFraction = s.Health.CurrentHealth / s.Health.MaxHealth;
                    }
                }

                s.Frame = _frame;
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("elite", ex, Time.unscaledTime, 30f);
            }
        }

        Gone.Clear();
        foreach (var kv in Tracked)
            if (kv.Value.Frame != _frame) Gone.Add(kv.Key);
        foreach (var id in Gone)
        {
            var s = Tracked[id];
            Tracked.Remove(id);
            // Left the list without us seeing 0 health: count it when it was nearly dead (killed in one frame).
            if (!s.Reported && s.HealthFraction <= 0.35f) Killed?.Invoke(s.Position);
        }
    }

    private static void AddElites(RunConfiguration? cfg)
    {
        try
        {
            if (cfg == null) return;
            var elites = cfg.EliteEnemies;
            if (elites == null) return;
            for (int i = 0; i < elites.Count; i++)
            {
                var e = elites[i];
                if (e == null) continue;
                AddWeighted(e.weightedEnemies);
                AddWeighted(e.weightedEnemiesAfterFirstCycle);
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("elites", $"Could not read the run's elite enemy types: {ex.Message}");
        }
    }

    private static void AddWeighted(Il2CppSystem.Collections.Generic.List<EliteEnemyConfiguration.WeightedEnemy>? weighted)
    {
        if (weighted == null) return;
        for (int j = 0; j < weighted.Count; j++)
        {
            var w = weighted[j];
            if (w != null) EliteTypes.Add((int)w.Enemy);
        }
    }
}
