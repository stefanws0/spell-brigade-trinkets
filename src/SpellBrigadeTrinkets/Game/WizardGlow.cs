namespace SpellBrigadeTrinkets.Game;

using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// A soft glow on the ground under every wizard with an active trinket buff, in the buff's colour (several buffs take
/// turns), pulsing gently and fading out over the buff's last two seconds. Teammates see it too.
/// </summary>
internal static class WizardGlow
{
    private const float FadeSeconds = 2f;
    private const float TurnSeconds = 0.9f;

    private static readonly Dictionary<ulong, SpriteRenderer> Glows = new();
    private static readonly Dictionary<ulong, SpriteRenderer> Rings = new();
    private static readonly Dictionary<ulong, List<ShownBuff>> ByClient = new();
    private static readonly List<ulong> Unused = new();
    private static GameObject? _root;

    public static void Clear()
    {
        foreach (var g in Glows.Values)
            if (g != null) UObject.Destroy(g.gameObject);
        Glows.Clear();
        foreach (var g in Rings.Values)
            if (g != null) UObject.Destroy(g.gameObject);
        Rings.Clear();
    }

    public static void Render(float now)
    {
        foreach (var list in ByClient.Values) list.Clear();
        if (ModConfig.WizardGlow.Value)
        {
            foreach (var b in ClientView.Buffs)
            {
                if (!ByClient.TryGetValue(b.Client, out var list))
                {
                    list = new List<ShownBuff>();
                    ByClient[b.Client] = list;
                }

                list.Add(b);
            }
        }

        float t = Time.time;
        Unused.Clear();
        foreach (var kv in Glows)
            if (!ByClient.TryGetValue(kv.Key, out var l) || l.Count == 0) Unused.Add(kv.Key);
        foreach (var c in Unused)
        {
            if (Glows[c] != null) UObject.Destroy(Glows[c].gameObject);
            Glows.Remove(c);
            if (Rings.TryGetValue(c, out var r) && r != null) UObject.Destroy(r.gameObject);
            Rings.Remove(c);
        }

        foreach (var kv in ByClient)
        {
            var list = kv.Value;
            if (list.Count == 0) continue;
            var player = Players.Find(kv.Key);
            if (player?.Body == null) continue;
            if (!Glows.TryGetValue(kv.Key, out var sr) || sr == null)
            {
                sr = Create();
                Glows[kv.Key] = sr;
            }

            var shown = list[(int)(now / TurnSeconds) % list.Count];
            var color = Art.ColorOf(shown.Kind);
            float left = shown.End - t;
            float fade = Mathf.Clamp01(left / FadeSeconds);
            float pulse = 0.8f + 0.2f * Mathf.Sin(now * 4f);
            color.a = 0.7f * fade * pulse;
            sr.color = color;
            var tr = sr.transform;
            tr.position = player.Body.position + new Vector3(0f, 0.08f, 0f);
            tr.rotation = Quaternion.Euler(90f, 0f, 0f);
            tr.localScale = Vector3.one * (2.6f + 0.15f * Mathf.Sin(now * 2f));

            // a crisp ring in the buff's colour turning round the wizard's feet, so the buff reads in a crowd
            if (!Rings.TryGetValue(kv.Key, out var ring) || ring == null)
            {
                ring = Create("groundring");
                Rings[kv.Key] = ring;
            }

            var rc = color;
            rc.a = 0.85f * fade * pulse;
            ring.color = rc;
            var rt = ring.transform;
            rt.position = player.Body.position + new Vector3(0f, 0.1f, 0f);
            rt.rotation = Quaternion.Euler(90f, now * 60f, 0f);
            rt.localScale = Vector3.one * (1.7f + 0.06f * Mathf.Sin(now * 4f));
        }
    }

    private static SpriteRenderer Create(string sprite = "glow")
    {
        if (_root == null)
        {
            _root = new GameObject("SpellBrigadeTrinkets.Glows");
            UObject.DontDestroyOnLoad(_root);
        }

        var go = new GameObject("WizardGlow");
        go.transform.SetParent(_root.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art.Get(sprite, sprite == "groundring" ? 256f : 128f);
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
        return sr;
    }
}
