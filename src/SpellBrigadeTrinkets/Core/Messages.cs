namespace SpellBrigadeTrinkets.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>A trinket lying on the ground.</summary>
public struct OrbInfo
{
    public int Id;
    public TrinketKind Kind;
    public float X, Y, Z;
}

public enum MessageType
{
    /// <summary>Host to all: these orbs lie on the ground right now (the full list).</summary>
    Orbs,

    /// <summary>Host to all: an orb was picked up by a client (the picker shows the banner).</summary>
    Taken,

    /// <summary>Host to all: this client's buff of this kind now lasts this many more seconds.</summary>
    Buff,

    /// <summary>Host to all: apply this permanent bonus on that client (or every client).</summary>
    Permanent,
}

/// <summary>One decoded message. Which fields are used depends on <see cref="Type"/>.</summary>
public sealed class TrinketMessage
{
    public MessageType Type;
    public List<OrbInfo> Orbs = new();
    public int OrbId;
    public ulong Client;
    public bool AllClients;
    public TrinketKind Kind;
    public float SecondsLeft;
    public float FullSeconds;
    public float Amount;
}

/// <summary>
/// Plain-text payloads for the mod's Netcode named message, e.g. "TK1;T;12;3;0" (orb 12 taken by client 3, a Swift
/// Feather). Floats use the invariant culture. Unknown or broken text decodes to null.
/// </summary>
public static class Messages
{
    public const string Prefix = "TK1";

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string U(ulong v) => v.ToString(CultureInfo.InvariantCulture);
    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    public static string Orbs(IEnumerable<OrbInfo> orbs)
    {
        var sb = new StringBuilder(Prefix).Append(";O;");
        bool first = true;
        foreach (var o in orbs)
        {
            if (!first) sb.Append('|');
            first = false;
            sb.Append(I(o.Id)).Append(',').Append(I((int)o.Kind)).Append(',').Append(F(o.X)).Append(',').Append(F(o.Y)).Append(',').Append(F(o.Z));
        }

        return sb.ToString();
    }

    public static string Taken(int orbId, ulong client, TrinketKind kind) =>
        $"{Prefix};T;{I(orbId)};{U(client)};{I((int)kind)}";

    public static string Buff(ulong client, TrinketKind kind, float secondsLeft, float fullSeconds) =>
        $"{Prefix};B;{U(client)};{I((int)kind)};{F(secondsLeft)};{F(fullSeconds)}";

    /// <param name="client">null = every client.</param>
    public static string Permanent(ulong? client, TrinketKind kind, float amount) =>
        $"{Prefix};P;{(client == null ? "a" : U(client.Value))};{I((int)kind)};{F(amount)}";

    public static TrinketMessage? Decode(string? payload)
    {
        if (payload == null) return null;
        var parts = payload.Split(';');
        if (parts.Length < 2 || parts[0] != Prefix) return null;
        try
        {
            switch (parts[1])
            {
                case "O":
                {
                    var m = new TrinketMessage { Type = MessageType.Orbs };
                    if (parts.Length < 3) return null;
                    if (parts[2].Length == 0) return m;
                    foreach (var item in parts[2].Split('|'))
                    {
                        var f = item.Split(',');
                        if (f.Length != 5) return null;
                        int kind = ParseInt(f[1]);
                        if (!Trinkets.IsValid(kind)) return null;
                        m.Orbs.Add(new OrbInfo
                        {
                            Id = ParseInt(f[0]), Kind = (TrinketKind)kind, X = ParseFloat(f[2]), Y = ParseFloat(f[3]), Z = ParseFloat(f[4]),
                        });
                    }

                    return m;
                }
                case "T":
                {
                    if (parts.Length != 5) return null;
                    int kind = ParseInt(parts[4]);
                    if (!Trinkets.IsValid(kind)) return null;
                    return new TrinketMessage
                    {
                        Type = MessageType.Taken, OrbId = ParseInt(parts[2]), Client = ParseULong(parts[3]), Kind = (TrinketKind)kind,
                    };
                }
                case "B":
                {
                    if (parts.Length != 6) return null;
                    int kind = ParseInt(parts[3]);
                    if (!Trinkets.IsValid(kind)) return null;
                    return new TrinketMessage
                    {
                        Type = MessageType.Buff, Client = ParseULong(parts[2]), Kind = (TrinketKind)kind,
                        SecondsLeft = ParseFloat(parts[4]), FullSeconds = ParseFloat(parts[5]),
                    };
                }
                case "P":
                {
                    if (parts.Length != 5) return null;
                    int kind = ParseInt(parts[3]);
                    if (!Trinkets.IsValid(kind)) return null;
                    var m = new TrinketMessage { Type = MessageType.Permanent, Kind = (TrinketKind)kind, Amount = ParseFloat(parts[4]) };
                    if (parts[2] == "a") m.AllClients = true;
                    else m.Client = ParseULong(parts[2]);
                    return m;
                }
                default:
                    return null;
            }
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static int ParseInt(string s) => int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
    private static ulong ParseULong(string s) => ulong.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);

    private static float ParseFloat(string s)
    {
        var v = float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (float.IsNaN(v) || float.IsInfinity(v)) throw new FormatException();
        return v;
    }
}
