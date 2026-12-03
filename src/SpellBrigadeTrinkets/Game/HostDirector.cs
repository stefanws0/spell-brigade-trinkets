namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;
using UnityEngine;

/// <summary>
/// Runs on the host (or in single player) only. Decides where trinkets appear (elite kills, and one on the map every
/// so often), notices when a wizard walks over one, applies the effect and tells every client. Clients only draw.
/// Gameplay times are game time (<c>Time.time</c>), so pausing the game pauses the trinkets too.
/// </summary>
internal static class HostDirector
{
    private const float ResendSeconds = 2f;

    private sealed class LyingOrb
    {
        public OrbInfo Info;
        public float Born;
    }

    private static readonly Dictionary<int, LyingOrb> Orbs = new();
    private static readonly List<int> Expired = new();
    private static readonly BuffLedger Ledger = new();
    private static readonly System.Random Rng = new();
    private static IntPtr _missionPtr;
    private static int _nextId = 1;
    private static float _nextMapSpawn;
    private static float _nextResend;
    private static bool _dirty;
    private static int _cycle;
    private static bool _hooked;
    private static float _checkAt = -1f;
    private static (ulong Client, TrinketKind Kind) _check;

    public static bool Active => _missionPtr != IntPtr.Zero;

    public static void Reset()
    {
        bool had = Orbs.Count > 0;
        Orbs.Clear();
        Ledger.Clear();
        _missionPtr = IntPtr.Zero;
        EliteWatcher.Reset();
        if (had) Net.SendToAll(Messages.Orbs(Array.Empty<OrbInfo>()));
    }

    public static void Update(float now)
    {
        if (!_hooked)
        {
            _hooked = true;
            EliteWatcher.Killed += OnEliteKilled;
        }

        var rm = RunManager.Instance;
        var local = Players.Local;
        if (rm == null || local == null || !ModConfig.Enabled.Value)
        {
            if (Active) Reset();
            return;
        }

        // A new mission = a new local identity object.
        var mission = local.Identity.Pointer;
        if (mission != _missionPtr)
        {
            Reset();
            _missionPtr = mission;
            _nextMapSpawn = now + ModConfig.FirstMapSpawnSeconds.Value;
            _dirty = true;
            ModLog.Info("Mission started: trinkets are on.");
        }

        float un = UnityEngine.Time.unscaledTime;
        var t0 = Timing.Begin();
        EliteWatcher.Update(rm);
        Timing.End("host/elites", t0, un);
        t0 = Timing.Begin();
        MapSpawn(now);
        Expire(now);
        Pickups(now);
        Timing.End("host/spawn-pickups", t0, un);
        foreach (var piece in Ledger.Tick(now)) Effects.ApplyTimed(piece.Client, piece.Kind, piece.Seconds, now);
        if (_checkAt > 0f && now >= _checkAt)
        {
            _checkAt = -1f;
            Effects.CheckStat(_check.Client, _check.Kind);
        }

        if (_dirty || now >= _nextResend)
        {
            _dirty = false;
            _nextResend = now + ResendSeconds;
            var list = new List<OrbInfo>();
            foreach (var o in Orbs.Values) list.Add(o.Info);
            t0 = Timing.Begin();
            Net.SendToAll(Messages.Orbs(list));
            Timing.End("host/send-orbs", t0, un);
        }
    }

    private static void OnEliteKilled(Vector3 position)
    {
        if (!Active) return;
        float chance = ModConfig.EliteDropChance.Value;
        if (Rng.NextDouble() >= chance) return;
        Spawn(position, null, "an elite");
    }

    private static void MapSpawn(float now)
    {
        float every = ModConfig.MapSpawnSeconds.Value;
        if (every <= 0f || now < _nextMapSpawn) return;
        _nextMapSpawn = now + every;
        if (Orbs.Count >= ModConfig.MaxOnGround.Value) return;
        var pos = MapPosition();
        if (pos.HasValue) Spawn(pos.Value, null, "the map");
    }

    /// <summary>A free spot 10-24 units from a random wizard, from the game's own map grid (where it puts potions).</summary>
    private static Vector3? MapPosition()
    {
        var alive = new List<PlayerInfo>();
        foreach (var p in Players.All)
            if (p.Alive && p.Body != null) alive.Add(p);
        if (alive.Count == 0) return null;
        var around = alive[Rng.Next(alive.Count)].Body!.position;
        try
        {
            var spawner = NetworkSingleton<PickupSpawner>.Instance;
            var provider = spawner != null ? spawner.mapPositionProvider : null;
            if (provider != null && provider.IsReady)
            {
                ModLog.StepOnce("map-pos", "HostDirector: first GetRandomPosition");
                var p = provider.GetRandomPosition(around, 10f, 24f);
                p.y = around.y;
                return p;
            }
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("map-pos", $"The map's free spots could not be read ({ex.Message}); trinkets land near a wizard instead.");
        }

        float angle = (float)(Rng.NextDouble() * Math.PI * 2);
        return around + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 8f;
    }

    /// <param name="kind">null = random by weight.</param>
    public static void Spawn(Vector3 position, TrinketKind? kind, string source)
    {
        if (!Active) return;
        if (kind == null)
        {
            var weights = new List<(TrinketKind, float)>();
            bool gamble = GambleLink.CanGamble(Time.time);
            foreach (var d in Trinkets.All)
                if (d.Kind != TrinketKind.JackpotCoin || gamble)
                    weights.Add((d.Kind, ModConfig.Tuning(d.Kind).Weight));
            kind = TrinketRules.Pick(weights, Rng.NextDouble());
            if (kind == null) return;
        }

        var info = new OrbInfo { Id = _nextId++, Kind = kind.Value, X = position.x, Y = position.y, Z = position.z };
        Orbs[info.Id] = new LyingOrb { Info = info, Born = Time.time };
        _dirty = true;
        if (ModConfig.LogEffects.Value)
            ModLog.Info(FormattableString.Invariant($"Spawned {Trinkets.Of(kind.Value).Name} #{info.Id} from {source} at ({position.x:0.#}, {position.z:0.#})."));
    }

    /// <summary>Test hotkey: the next kind in order (or all of them) right next to the local wizard.</summary>
    public static void SpawnTest(bool all)
    {
        var local = Players.Local;
        if (!Active || local?.Body == null) return;
        var at = local.Body.position + local.Body.forward * 2.5f;
        if (all)
        {
            for (int i = 0; i < Trinkets.All.Length; i++)
            {
                float a = i * Mathf.PI * 2f / Trinkets.All.Length;
                Spawn(local.Body.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.5f, Trinkets.All[i].Kind, "Ctrl+Shift+T");
            }

            return;
        }

        Spawn(at, Trinkets.All[_cycle++ % Trinkets.All.Length].Kind, "Ctrl+T");
    }

    /// <summary>Self-test: the local wizard picks up the lying trinket of this kind, as if walking over it.</summary>
    public static bool TestTake(TrinketKind kind)
    {
        var local = Players.Local;
        if (!Active || local == null) return false;
        foreach (var kv in Orbs)
        {
            if (kv.Value.Info.Kind != kind) continue;
            Orbs.Remove(kv.Key);
            _dirty = true;
            Take(kv.Value.Info, local.Client, Time.time);
            return true;
        }

        return false;
    }

    private static void Expire(float now)
    {
        float life = ModConfig.OrbLifetime.Value;
        if (life <= 0f) return;
        Expired.Clear();
        foreach (var kv in Orbs)
            if (now - kv.Value.Born >= life) Expired.Add(kv.Key);
        foreach (var id in Expired) Orbs.Remove(id);
        if (Expired.Count > 0) _dirty = true;
    }

    private static void Pickups(float now)
    {
        if (Orbs.Count == 0) return;
        float r = ModConfig.PickupRadius.Value;
        float r2 = r * r;
        Expired.Clear();
        foreach (var kv in Orbs)
        {
            var o = kv.Value.Info;
            foreach (var p in Players.All)
            {
                if (!p.Alive || p.Body == null) continue;
                var pos = p.Body.position;
                float dx = pos.x - o.X, dz = pos.z - o.Z;
                if (dx * dx + dz * dz > r2) continue;
                Expired.Add(kv.Key);
                Take(o, p.Client, now);
                break;
            }
        }

        foreach (var id in Expired) Orbs.Remove(id);
        if (Expired.Count > 0) _dirty = true;
    }

    private static void Take(OrbInfo orb, ulong picker, float now)
    {
        var def = Trinkets.Of(orb.Kind);
        var tuning = ModConfig.Tuning(orb.Kind);
        if (ModConfig.LogEffects.Value) ModLog.Info($"{def.Name} #{orb.Id} picked up by client {picker}.");
        Net.SendToAll(Messages.Taken(orb.Id, picker, orb.Kind));

        if (def.Effect == TrinketEffect.PermanentStat)
        {
            Net.SendToAll(Messages.Permanent(def.Target == TrinketTarget.Team ? null : picker, orb.Kind, tuning.Strength));
            return;
        }

        var recipients = new List<ulong>();
        if (def.Target == TrinketTarget.Team)
        {
            foreach (var p in Players.All) recipients.Add(p.Client);
        }
        else
        {
            recipients.Add(picker);
        }

        foreach (var client in recipients)
        {
            var entry = Ledger.Grant(client, orb.Kind, now, tuning.Seconds, ModConfig.MaxBuffSeconds.Value, out var pieceNow);
            if (pieceNow > 0f)
            {
                Effects.ApplyTimed(client, orb.Kind, pieceNow, now);
                if (_checkAt < 0f)
                {
                    _checkAt = now + 0.5f;
                    _check = (client, orb.Kind);
                }
            }
            Net.SendToAll(Messages.Buff(client, orb.Kind, entry.TotalEnd - now, entry.Full));
        }
    }
}
