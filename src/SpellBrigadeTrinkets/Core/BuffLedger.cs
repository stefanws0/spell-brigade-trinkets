namespace SpellBrigadeTrinkets.Core;

using System.Collections.Generic;

/// <summary>
/// Host side: every timed trinket buff of every wizard. Knows when each buff ends in total (after added time) and
/// when the game buff piece now running ends, and hands out the next piece when one runs out (see
/// <see cref="TrinketRules.NextPiece"/>). Times are game time (they stop while the game is paused, like the game's own buffs).
/// </summary>
public sealed class BuffLedger
{
    public sealed class Entry
    {
        public ulong Client;
        public TrinketKind Kind;
        public float TotalEnd;
        public float PieceEnd;

        /// <summary>The length the timer ring counts down from (the longest stretch left since the last pickup).</summary>
        public float Full;
    }

    /// <summary>A game buff to apply now.</summary>
    public readonly struct Piece
    {
        public Piece(ulong client, TrinketKind kind, float seconds)
        {
            Client = client;
            Kind = kind;
            Seconds = seconds;
        }

        public ulong Client { get; }
        public TrinketKind Kind { get; }
        public float Seconds { get; }
    }

    private readonly Dictionary<(ulong, TrinketKind), Entry> _entries = new();
    private readonly List<(ulong, TrinketKind)> _done = new();

    public IEnumerable<Entry> Entries => _entries.Values;

    public void Clear() => _entries.Clear();

    /// <summary>
    /// A pickup: adds <paramref name="seconds"/> (capped). Returns the entry; <paramref name="pieceNow"/> is the game
    /// buff to apply right away, 0 when a piece is already running (the extra time follows as the next piece).
    /// </summary>
    public Entry Grant(ulong client, TrinketKind kind, float now, float seconds, float cap, out float pieceNow)
    {
        if (!_entries.TryGetValue((client, kind), out var e) || e.TotalEnd <= now)
        {
            e = new Entry { Client = client, Kind = kind, TotalEnd = now, PieceEnd = now };
            _entries[(client, kind)] = e;
        }

        e.TotalEnd = TrinketRules.AddTime(now, e.TotalEnd, seconds, cap);
        e.Full = e.TotalEnd - now;
        if (e.PieceEnd <= now)
        {
            pieceNow = e.TotalEnd - now;
            e.PieceEnd = e.TotalEnd;
        }
        else
        {
            pieceNow = 0f;
        }

        return e;
    }

    /// <summary>Pieces that are due now (a running piece ended but time is still owed). Forgets finished buffs.</summary>
    public List<Piece> Tick(float now)
    {
        var due = new List<Piece>();
        _done.Clear();
        foreach (var kv in _entries)
        {
            var e = kv.Value;
            float next = TrinketRules.NextPiece(now, e.PieceEnd, e.TotalEnd);
            if (next > 0f)
            {
                e.PieceEnd = e.TotalEnd;
                due.Add(new Piece(e.Client, e.Kind, next));
            }
            else if (now >= e.TotalEnd)
            {
                _done.Add(kv.Key);
            }
        }

        foreach (var k in _done) _entries.Remove(k);
        return due;
    }

    public float SecondsLeft(ulong client, TrinketKind kind, float now) =>
        _entries.TryGetValue((client, kind), out var e) ? System.Math.Max(0f, e.TotalEnd - now) : 0f;
}
