namespace SpellBrigadeTrinkets.Game;

using System;
using Il2CppInterop.Runtime;
using SpellBrigadeTrinkets.Core;
using Unity.Collections;
using Unity.Netcode;

/// <summary>
/// The mod's own Netcode named message (same pattern as Coop Pause and the Minimap): the host decides everything and
/// sends <see cref="Messages"/> to every client. Clients never send anything. Players without the mod never see these.
/// Single player (not networked) skips the network: <see cref="SendToAll"/> hands the message straight to the local handler.
/// </summary>
internal static class Net
{
    public const string MessageName = "SpellBrigadeTrinkets.State";
    public const ulong ServerClientId = 0;

    private static CustomMessagingManager.HandleNamedMessageDelegate? _handler; // kept alive for IL2CPP
    private static IntPtr _registeredOn;

    /// <summary>A message for this machine (from the host, or local in single player).</summary>
    public static Action<TrinketMessage>? Received;

    public static NetworkManager? Manager
    {
        get
        {
            try
            {
                return NetworkManager.Singleton;
            }
            catch
            {
                return null;
            }
        }
    }

    public static bool Connected(NetworkManager? nm) => nm != null && nm.IsListening && nm.CustomMessagingManager != null;

    /// <summary>True when this machine decides: the host, or single player.</summary>
    public static bool IsAuthority(NetworkManager? nm) => !Connected(nm) || nm!.IsServer;

    public static ulong LocalClientId(NetworkManager? nm) => Connected(nm) ? nm!.LocalClientId : ServerClientId;

    public static void EnsureHandler(NetworkManager? nm)
    {
        if (!Connected(nm))
        {
            _registeredOn = IntPtr.Zero;
            return;
        }

        var cmm = nm!.CustomMessagingManager;
        if (_registeredOn == cmm.Pointer) return;
        ModLog.Step("Net: registering the named message handler");
        _handler ??= DelegateSupport.ConvertDelegate<CustomMessagingManager.HandleNamedMessageDelegate>(
            new Action<ulong, FastBufferReader>(OnReceived));
        cmm.RegisterNamedMessageHandler(MessageName, _handler);
        _registeredOn = cmm.Pointer;
        ModLog.Info($"Listening for trinket messages ({(nm.IsServer ? "host" : "client")}, client id {nm.LocalClientId}).");
    }

    /// <summary>Host: send to every client, and handle it here too.</summary>
    public static void SendToAll(string payload)
    {
        var nm = Manager;
        if (Connected(nm) && nm!.IsServer)
        {
            try
            {
                var writer = new FastBufferWriter(payload.Length * 2 + 64, Allocator.Temp, -1);
                try
                {
                    writer.WriteValueSafe(payload, false);
                    // Not to all: the host handles its own copy below, without the round trip.
                    // Every wizard's client (the same identities the rest of the mod uses).
                    foreach (var p in Players.All)
                    {
                        var id = p.Client;
                        if (id == nm.LocalClientId) continue;
                        nm.CustomMessagingManager.SendNamedMessage(MessageName, id, writer, NetworkDelivery.ReliableSequenced);
                    }
                }
                finally
                {
                    writer.Dispose();
                }
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("send", ex, UnityEngine.Time.unscaledTime);
            }
        }

        Deliver(payload);
    }

    private static void OnReceived(ulong sender, FastBufferReader reader)
    {
        try
        {
            reader.ReadValueSafe(out string payload, false);
            if (sender != ServerClientId) return; // only the host decides
            var nm = Manager;
            if (nm != null && nm.IsServer) return; // the host already handled its own copy
            Deliver(payload);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("receive", ex, UnityEngine.Time.unscaledTime);
        }
    }

    private static void Deliver(string payload)
    {
        var m = Messages.Decode(payload);
        if (m == null)
        {
            ModLog.WarnOnce("bad-payload", $"Ignored a trinket message this version doesn't understand: '{payload}'.");
            return;
        }

        Received?.Invoke(m);
    }
}
