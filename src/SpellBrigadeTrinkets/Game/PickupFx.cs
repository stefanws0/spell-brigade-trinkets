namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Il2CppInterop.Runtime;
using SpellBrigadeTrinkets.Core;
using UnityEngine;
using UnityEngine.Bindings;
using UObject = UnityEngine.Object;

/// <summary>
/// The effect on the wizard when a trinket is picked up: a copy of the game's own super-pickup buff effect (the one
/// <c>PickupBuffEffectPlayer</c> plays for a speed or crit pickup: painted emblem plus its magic layers), every colour
/// moved to the trinket's hue and the emblem swapped for the trinket's own glyph. Seen by everyone, on every wizard.
/// For a Swift Feather or Haste Rune the game would also play its own (blue speed / cast) effect for the same buff;
/// that one is muted for a moment so only the trinket's version shows.
/// </summary>
internal static class PickupFx
{
    private const float MaxSeconds = 3f;
    private const float MuteSeconds = 1.5f;
    private const float IconLift = 0.6f;
    private const float IconScale = 1.25f;

    private sealed class Live
    {
        public GameObject Go = null!;
        public float End;
    }

    private sealed class Mute
    {
        public ParticleSystem Effect = null!;
        public float Until;
    }

    private static readonly List<Live> Lives = new();
    private static readonly List<Mute> Mutes = new();
    private static readonly Dictionary<string, Material> Materials = new();
    private static int _played;

    /// <summary>Self-test: overrides the config (null = use it).</summary>
    public static bool? Force;

    /// <summary>Self-test facts from the last play.</summary>
    public static int LastLayers, LastEmblems;
    public static string LastDonor = "";
    public static TrinketKind? LastKind;

    public static int Alive
    {
        get
        {
            int n = 0;
            foreach (var l in Lives)
                if (l.Go != null) n++;
            return n;
        }
    }

    private static bool Enabled => Force ?? ModConfig.PickupFx.Value;

    public static void Clear()
    {
        foreach (var l in Lives)
            if (l.Go != null) UObject.Destroy(l.Go);
        Lives.Clear();
        Mutes.Clear();
    }

    /// <summary>A wizard (any machine's) picked up a trinket of this kind.</summary>
    public static bool Play(ulong client, TrinketKind kind, float now)
    {
        if (!Enabled) return false;
        try
        {
            var player = Players.Find(client);
            if (player?.Body == null) return false;
            var fx = EffectPlayerOf(player.Body);
            if (fx == null) return false;
            var donor = DonorEffect(fx, DonorStat(kind));
            if (donor == null) return false;

            var src = donor.gameObject;
            var go = UObject.Instantiate(src, src.transform.parent);
            go.name = "TrinketsPickupFx_" + kind;
            go.transform.localPosition = src.transform.localPosition;
            go.transform.localRotation = src.transform.localRotation;
            go.transform.localScale = src.transform.localScale;
            var (layers, emblems) = Restyle(go, kind);
            LastLayers = layers;
            LastEmblems = emblems;
            LastDonor = donor.gameObject.name;
            LastKind = kind;
            var root = go.GetComponent<ParticleSystem>();
            if (root != null) root.Play(true);
            Lives.Add(new Live { Go = go, End = now + MaxSeconds });

            // the game's own effect for the same stat (Feather = speed, Rune = cast speed) would play on top
            var own = OwnEffectFor(fx, kind);
            if (own != null) Mutes.Add(new Mute { Effect = own, Until = now + MuteSeconds });
            if (_played++ < 4)
                ModLog.Info($"Pickup effect: {Trinkets.Of(kind).Name} on wizard {client}, from the game's '{LastDonor}' ({layers} layers, {emblems} emblem layer(s) given the trinket glyph).");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("pickup-fx", ex, now, 30f);
            return false;
        }
    }

    public static void Update(float now)
    {
        for (int i = Lives.Count - 1; i >= 0; i--)
        {
            var l = Lives[i];
            if (l.Go == null) { Lives.RemoveAt(i); continue; }
            if (now < l.End) continue;
            UObject.Destroy(l.Go);
            Lives.RemoveAt(i);
        }

        for (int i = Mutes.Count - 1; i >= 0; i--)
        {
            var m = Mutes[i];
            if (m.Effect == null || now > m.Until) { Mutes.RemoveAt(i); continue; }
            if (m.Effect.isPlaying || m.Effect.particleCount > 0) m.Effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>Which of the game's buff effects the trinket's effect is made from (Look.PickupFxDonor).</summary>
    private static StatType DonorStat(TrinketKind kind) =>
        Enum.TryParse<StatType>(ModConfig.PickupFxDonor.Value, true, out var s) ? s : StatType.MovementSpeed;

    public static PickupBuffEffectPlayer? EffectPlayerOf(Transform body)
    {
        PickupBuffEffectPlayer? best = null;
        float bestD = 4f * 4f;
        foreach (var p in UObject.FindObjectsOfType<PickupBuffEffectPlayer>())
        {
            if (p == null) continue;
            float d = (p.transform.position - body.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = p; }
        }
        return best;
    }

    public static ParticleSystem? DonorEffect(PickupBuffEffectPlayer p, StatType want)
    {
        var list = p.statEffects;
        if (list == null) return null;
        ParticleSystem? any = null;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i].Effect;
            if (e == null || e.gameObject.name == "TrinketsQuietEffect") continue;
            if (list[i].StatType == want) return e;
            any ??= e;
        }
        return any;
    }

    private static ParticleSystem? OwnEffectFor(PickupBuffEffectPlayer p, TrinketKind kind)
    {
        var def = Trinkets.Of(kind);
        if (def.Effect != TrinketEffect.TimedStat || !Enum.TryParse<StatType>(def.Stat, out var stat)) return null;
        var list = p.statEffects;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i].Effect;
            if (list[i].StatType == stat && e != null && e.gameObject.name != "TrinketsQuietEffect") return e;
        }
        return null;
    }

    // ---------------------------------------------------------------- restyle

    private static readonly string[] ColorProps =
        { "_BaseColor", "_Color", "_MainColor", "_TintColor", "_Tint", "_EmissionColor", "_EmissiveColor", "_ColorTint" };
    private static readonly string[] TexProps = { "_BaseMap", "_MainTex" };
    private static int[]? _colorIds, _texIds;

    private static (int Layers, int Emblems) Restyle(GameObject go, TrinketKind kind)
    {
        var target = Art.ColorOf(kind);
        // the symbol in the game's buff-symbol style (bright fill, rim glow, dark halo: tools/make_fx_glyphs.py)
        var glyph = (Art.Get("fx_" + Trinkets.Of(kind).Icon) ?? Art.Get("buff_" + Trinkets.Of(kind).Icon))?.texture;
        _colorIds ??= Array.ConvertAll(ColorProps, Ids.Of);
        _texIds ??= Array.ConvertAll(TexProps, Ids.Of);
        int layers = 0, emblems = 0;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            layers++;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            bool emblem = r != null && IsEmblem(ps, r);
            if (emblem && glyph != null)
            {
                emblems++;
                // the glyph is cream, painted: tint it like the HUD slot's glyph so it reads as the trinket's symbol
                main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(target, Color.white, 0.35f) * Intensity(main.startColor.color));
                var sheet = ps.textureSheetAnimation;
                if (sheet.enabled) sheet.enabled = false;
                // the game's symbol sits at head height and hides in tall hats (Horatio's hourglass): lift it clear
                // and make it a little bigger, the trinket glyphs have finer detail than the game's bold symbols
                ps.transform.localPosition += new Vector3(0f, IconLift, 0f);
                main.startSizeMultiplier *= IconScale;
            }
            else
            {
                main.startColor = Map(main.startColor, target);
            }

            var col = ps.colorOverLifetime;
            if (col.enabled) col.color = emblem ? Desaturate(col.color) : Map(col.color, target);
            var trails = ps.trails;
            if (trails.enabled) trails.colorOverLifetime = Map(trails.colorOverLifetime, target);
            if (r == null) continue;
            var mat = r.sharedMaterial;
            if (mat != null) r.sharedMaterial = MaterialFor(mat, kind, target, emblem ? glyph : null);
            var trail = r.trailMaterial;
            if (trail != null) r.trailMaterial = MaterialFor(trail, kind, target, null);
        }

        foreach (var l in go.GetComponentsInChildren<Light>(true)) l.color = Map(l.color, target);
        return (layers, emblems);
    }

    /// <summary>
    /// The layer that draws the buff's painted symbol: one or two particles at most, with a picture that isn't a
    /// generic glow/ring/spark texture (or a texture named like an icon).
    /// </summary>
    private static bool IsEmblem(ParticleSystem ps, ParticleSystemRenderer r)
    {
        // the game's buff effects (Ps_PickupBuff_*) are a smoke ring (WindCircle), a radial blast (Blast) and the
        // painted symbol (Ps_Icon, texture ps_pickupbuff_icon_*): only the last one gets the trinket's glyph
        if (ps.gameObject.name.ToLowerInvariant().Contains("icon")) return true;
        var tex = MainTexture(r.sharedMaterial);
        return tex != null && tex.name.ToLowerInvariant().Contains("icon");
    }

    private static int BurstTotal(ParticleSystem ps)
    {
        var em = ps.emission;
        int total = 0;
        try
        {
            for (int i = 0; i < em.burstCount; i++) total += (int)em.GetBurst(i).count.constant;
        }
        catch
        {
            return -1;
        }
        return total;
    }

    private static Texture? MainTexture(Material? m)
    {
        if (m == null) return null;
        _texIds ??= Array.ConvertAll(TexProps, Ids.Of);
        foreach (var id in _texIds)
            if (m.HasProperty(id) && m.GetTexture(id) != null) return m.GetTexture(id);
        return null;
    }

    private static Material MaterialFor(Material src, TrinketKind kind, Color target, Texture? glyph)
    {
        var key = $"{src.Pointer}:{kind}:{(glyph != null ? 1 : 0)}";
        if (Materials.TryGetValue(key, out var have) && have != null) return have;
        var m = new Material(src) { name = src.name + "_Trinkets" + kind };
        foreach (var id in _colorIds!)
            if (m.HasProperty(id)) m.SetColor(id, glyph != null ? Color.white * Intensity(m.GetColor(id)) : Map(m.GetColor(id), target));
        if (glyph != null)
            foreach (var id in _texIds!)
                if (m.HasProperty(id)) m.SetTexture(id, glyph);
        m.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Materials[key] = m;
        return m;
    }

    // ---------------------------------------------------------------- colour mapping

    private static float Intensity(Color c) => Mathf.Max(1f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));

    /// <summary>Moves a colour to the trinket's hue, keeping its brightness (HDR glow included) and whiteness.</summary>
    public static Color Map(Color c, Color target)
    {
        float k = Intensity(c);
        Color.RGBToHSV(new Color(c.r / k, c.g / k, c.b / k), out _, out var s, out var v);
        Color.RGBToHSV(target, out var th, out var ts, out _);
        // white-hot cores stay white, coloured parts take the trinket's own saturation
        float ns = ts * Mathf.Clamp01(s / 0.55f);
        var o = Color.HSVToRGB(th, ns, v) * k;
        o.a = c.a;
        return o;
    }

    private static Gradient Map(Gradient src, Color target)
    {
        var keys = src.colorKeys;
        var outKeys = new GradientColorKey[keys.Length];
        for (int i = 0; i < keys.Length; i++) outKeys[i] = new GradientColorKey(Map(keys[i].color, target), keys[i].time);
        var g = new Gradient { mode = src.mode };
        g.SetKeys(outKeys, src.alphaKeys);
        return g;
    }

    private static ParticleSystem.MinMaxGradient Desaturate(ParticleSystem.MinMaxGradient src)
    {
        // the emblem's colour comes from its start colour; its gradient keeps only the fade (alpha) and brightness
        return Map(src, Color.white);
    }

    // The interop only keeps MinMaxGradient's colour constructor, so the other modes are filled in through setters.
    private static ParticleSystem.MinMaxGradient Map(ParticleSystem.MinMaxGradient src, Color target)
    {
        var mode = src.mode;
        var o = new ParticleSystem.MinMaxGradient(Map(src.color, target));
        switch (mode)
        {
            case ParticleSystemGradientMode.Color:
                break;
            case ParticleSystemGradientMode.TwoColors:
                o.colorMin = Map(src.colorMin, target);
                o.colorMax = Map(src.colorMax, target);
                break;
            case ParticleSystemGradientMode.Gradient:
            case ParticleSystemGradientMode.RandomColor:
                if (src.gradient != null) o.gradient = Map(src.gradient, target);
                break;
            case ParticleSystemGradientMode.TwoGradients:
                if (src.gradientMin != null) o.gradientMin = Map(src.gradientMin, target);
                if (src.gradientMax != null) o.gradientMax = Map(src.gradientMax, target);
                break;
            default:
                return src;
        }
        o.mode = mode;
        return o;
    }

    // ---------------------------------------------------------------- self-test dump

    /// <summary>Self-test: describes every layer of the game's buff effects, and saves their pictures as PNGs.</summary>
    public static void Dump(PickupBuffEffectPlayer p, string? dir)
    {
        var list = p.statEffects;
        var seen = new HashSet<IntPtr>();
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i].Effect;
            if (e == null || !seen.Add(e.Pointer)) continue;
            var sb = new StringBuilder();
            sb.Append($"Buff effect for {list[i].StatType}: '{e.gameObject.name}' at local {e.transform.localPosition}, scale {e.transform.localScale}");
            foreach (var ps in e.GetComponentsInChildren<ParticleSystem>(true))
            {
                var m = ps.main;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                var mat = r != null ? r.sharedMaterial : null;
                var tex = MainTexture(mat);
                var sheet = ps.textureSheetAnimation;
                sb.Append($"\n  - {Path(ps.transform, e.transform)}: loop {m.loop}, dur {m.duration:0.##}, life {m.startLifetime.constant:0.##}/{m.startLifetime.constantMax:0.##}, size {m.startSize.constant:0.##}/{m.startSize.constantMax:0.##}, max {m.maxParticles}, bursts {BurstTotal(ps)}, rate {ps.emission.rateOverTime.constant:0.#}, space {m.simulationSpace}, colour {m.startColor.color} ({m.startColor.mode}), col/life {ps.colorOverLifetime.enabled}, size/life {ps.sizeOverLifetime.enabled}, sheet {(sheet.enabled ? sheet.numTilesX + "x" + sheet.numTilesY : "off")}");
                if (r != null)
                    sb.Append($"; render {r.renderMode}, mat '{mat?.name}', shader '{mat?.shader?.name}', tex '{tex?.name}' {(tex != null ? tex.width + "x" + tex.height : "")}, mesh '{(r.renderMode == ParticleSystemRenderMode.Mesh && r.mesh != null ? r.mesh.name : "")}', emblem guess {IsEmblem(ps, r)}");
                if (tex != null && dir != null) SaveTexture(tex, System.IO.Path.Combine(dir, $"fx_{list[i].StatType}_{Safe(tex.name)}.png"));
            }
            ModLog.Info(sb.ToString());
        }
    }

    private static string Path(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (var x = t; x != null && x != root.parent; x = x.parent) parts.Insert(0, x.name);
        return string.Join("/", parts);
    }

    private static string Safe(string s)
    {
        foreach (var c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s;
    }

    private static void SaveTexture(Texture tex, string file)
    {
        if (File.Exists(file)) return;
        try
        {
            int w = Mathf.Min(tex.width, 1024), h = Mathf.Min(tex.height, 1024);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t2.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t2.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(file, ImageConversion.EncodeToPNG(t2));
            UObject.Destroy(t2);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("fx-tex-" + tex.name, $"Could not save texture '{tex.name}': {ex.GetBaseException().Message}");
        }
    }
}

/// <summary>
/// Shader property ids. <c>Shader.PropertyToID(string)</c> marshals the name through a helper that is missing from this
/// game's interop, so the native call is made directly with a hand-built span (same as the Elements mod).
/// </summary>
internal static unsafe class Ids
{
    public static int Of(string name)
    {
        fixed (char* p = name)
        {
            var w = new ManagedSpanWrapper(p, name.Length);
            return Shader.PropertyToID_Injected(ref w);
        }
    }
}
