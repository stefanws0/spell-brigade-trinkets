namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using System.Linq;
using SpellBrigadeTrinkets.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// The mod's own screen-space canvas: a row of icons for your active trinket buffs, beside the game's health bar (see HudPlacer),
/// each with a ring that empties as the buff runs out and the seconds left; plus a short banner when you (or a
/// teammate, for team trinkets) pick one up. Text uses the font most of the game's own text uses (as Coop Pause does).
/// </summary>
internal static class BuffHud
{
    private const int UiLayer = 5;
    private const int SortingOrder = 2000;
    private const float IconSize = 64f;
    private const float Gap = 14f;
    private const float BannerSeconds = 2.6f;
    private const float PunchSeconds = 0.25f;
    private const float WarnSeconds = 3f;
    private static readonly Dictionary<TrinketKind, float> Started = new();
    private static readonly Dictionary<TrinketKind, float> StartedEnd = new();
    private static readonly List<TrinketKind> Ended = new();

    private sealed class Slot
    {
        public GameObject Root = null!;
        public Image Back = null!;
        public Image Track = null!;
        public Image Ring = null!;
        public Image Icon = null!;
        public Image Tens = null!;
        public Image Ones = null!;
        public TrinketKind Kind = (TrinketKind)(-1);
        public string Shown = "";

    }

    private static GameObject? _root;
    private static RectTransform? _row;
    private static Canvas? _canvas;
    private static Vector2 _at;
    private static bool _placed;
    private static TextMeshProUGUI? _banner;

    /// <summary>Self-test: whether the pickup text is on screen.</summary>
    public static bool BannerShown => _banner != null && _banner.enabled;
    private static readonly List<Slot> Slots = new();
    private static readonly List<ShownBuff> Mine = new();
    private static float _bannerStart = -10f;
    private static Color _bannerColor = Color.white;
    private static Vector2 _bannerBase = new(0f, 80f);
    private static TMP_FontAsset? _font;
    private static float _nextFontTry;
    private static int _fontTries;
    private static int _rowKey;

    /// <summary>Self-test: the counters on screen right now (trinket, digits shown, seconds left).</summary>
    public static List<(TrinketKind Kind, string Shown, float Left)> Counters()
    {
        var list = new List<(TrinketKind, string, float)>();
        float t = Time.time;
        for (int i = 0; i < Math.Min(Mine.Count, Slots.Count); i++)
            if (Slots[i].Root.activeSelf) list.Add((Mine[i].Kind, Slots[i].Shown, Mine[i].End - t));
        return list;
    }

    public static void Clear()
    {
        if (_root != null) _root.SetActive(false);
    }

    public static void Render(float now)
    {
        var local = Players.Local;
        if (!ModConfig.ShowHud.Value || local == null)
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
            ClientView.Banners.Clear();
            return;
        }

        if (!Ensure(now)) return;
        if (!_root!.activeSelf) _root.SetActive(true);
        // a level-wide text search: a few tries only, then the default font stays
        if (_font == null && now >= _nextFontTry && _fontTries < 5) { _fontTries++; TryGameFont(now); }

        float scale = ModConfig.HudScale.Value;
        _row!.localScale = Vector3.one * scale;

        Mine.Clear();
        float t = Time.time;
        foreach (var b in ClientView.Buffs)
            if (b.Client == local.Client && b.End > t) Mine.Add(b);
        TrinketsBuffApi.Expire(t);
        foreach (var b in TrinketsBuffApi.Shown) Mine.Add(b);
        Mine.Sort((a, b) => ((int)a.Kind).CompareTo((int)b.Kind)); // other mods' buffs have kinds from 100 up: last

        float width = Mine.Count * IconSize + Math.Max(0, Mine.Count - 1) * Gap;
        bool bannerUp = now - _bannerStart <= BannerSeconds || ClientView.Banners.Count > 0;
        if (Mine.Count > 0 || bannerUp) Place(now, width, scale);
        for (int i = 0; i < Math.Max(Mine.Count, Slots.Count); i++)
        {
            if (i >= Mine.Count)
            {
                if (Slots[i].Root.activeSelf) Slots[i].Root.SetActive(false);
                continue;
            }

            var slot = i < Slots.Count ? Slots[i] : NewSlot();
            var b = Mine[i];
            var color = b.Key != null ? b.Color : Art.ColorOf(b.Kind);
            if (slot.Kind != b.Kind || (b.Key != null && slot.Icon.sprite != b.Icon))
            {
                slot.Kind = b.Kind;
                slot.Icon.sprite = b.Key != null ? b.Icon : Art.Get("buff_" + Trinkets.Of(b.Kind).Icon) ?? Art.Get(Trinkets.Of(b.Kind).Icon);
            }

            var rt = slot.Root.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(-width / 2f + IconSize / 2f + i * (IconSize + Gap), 0f);
            float left = b.End - t;
            slot.Ring.fillAmount = TrinketRules.Fraction(t, b.End, b.Full);
            slot.Ring.color = color;
            var dim = color * 0.3f;
            dim.a = 0.55f;
            slot.Track.color = dim;
            // Arrives with a punch (1.4 -> 1.0 in a quarter second); in the last 3 seconds it throbs and blinks,
            // faster towards the end, so a buff never runs out unnoticed.
            if (!Started.TryGetValue(b.Kind, out var since) || StartedEnd[b.Kind] < b.End - 0.5f)
            {
                // new buff, or the same trinket picked up again (its end moved later): punch again
                Started[b.Kind] = since = now;
                StartedEnd[b.Kind] = b.End;
            }

            float age = now - since;
            float punch = age < PunchSeconds ? 1f + 0.4f * Mathf.Pow(1f - age / PunchSeconds, 2f) : 1f;
            float a = 1f;
            if (left < WarnSeconds)
            {
                float speed = Mathf.Lerp(10f, 4f, left / WarnSeconds);
                float beat = 0.5f + 0.5f * Mathf.Cos((WarnSeconds - left) * speed);
                punch *= 1f + 0.1f * beat;
                a = 0.45f + 0.55f * beat;
            }

            slot.Root.transform.localScale = Vector3.one * punch;
            var glyph = Color.Lerp(color, Color.white, 0.3f);
            glyph.a = a;
            slot.Icon.color = glyph;
            var text = Mathf.Clamp(Mathf.CeilToInt(left), 0, 99).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (slot.Shown != text)
            {
                slot.Shown = text;
                ShowNumber(slot, text);
            }

            if (!slot.Root.activeSelf) slot.Root.SetActive(true);
        }

        Ended.Clear();
        foreach (var k in Started.Keys)
        {
            bool live = false;
            foreach (var m in Mine) live |= m.Kind == k;
            if (!live) Ended.Add(k);
        }
        foreach (var k in Ended)
        {
            Started.Remove(k);
            StartedEnd.Remove(k);
        }

        Banner(now);
    }

    /// <summary>Puts the row beside the game's health bar, sliding aside smoothly when other HUD art takes the spot.</summary>
    private static void Place(float now, float width, float scale)
    {
        float k = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : Screen.height / 1080f;
        int key = Mine.Count;
        foreach (var m in Mine) key = key * 31 + (int)m.Kind + 1;
        if (key != _rowKey) { _rowKey = key; HudPlacer.Rescan(); }
        HudPlacer.Scan(now, _root!.GetComponent<Canvas>().Pointer);
        float px = k * scale;
        // the row's footprint: icons plus the seconds text under them
        float w = Math.Max(width, IconSize) * px;
        float h = IconSize * px;
        var c = HudPlacer.Place(w, h, px);
        var target = c / k;
        if (!_placed || Mine.Count == 0)
        {
            _placed = true;
            _at = target;
        }
        else
        {
            _at = Vector2.Lerp(_at, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }

        _row!.anchoredPosition = _at;

        // The pickup banner stays centred, just above the bar, clear of the icons.
        var bar = HudPlacer.Bar;
        float by = bar != null ? bar.Value.yMax / k + 190f : 260f;
        _bannerBase = new Vector2(Screen.width / 2f / k, by) - _at;
    }

    private static void Banner(float now)
    {
        if (!ModConfig.ShowPickupText.Value)
        {
            // Stefan (30 Nov): no "+25 gold" style text on pickup
            ClientView.Banners.Clear();
            if (_banner!.enabled) _banner.enabled = false;
            return;
        }

        if (ClientView.Banners.Count > 0 && now - _bannerStart > 0.8f)
        {
            var (kind, text) = ClientView.Banners.Dequeue();
            _banner!.text = text;
            _bannerColor = Color.Lerp(Art.ColorOf(kind), Color.white, 0.35f);
            _bannerStart = now;
        }

        float age = now - _bannerStart;
        if (age > BannerSeconds)
        {
            if (_banner!.enabled) _banner.enabled = false;
            return;
        }

        if (!_banner!.enabled) _banner.enabled = true;
        float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((BannerSeconds - age) / 0.6f);
        var c = _bannerColor;
        c.a = a;
        _banner.color = c;
        // relative to the row, which is scaled; undo the scale so the banner lands where Place wanted it
        float sc = Math.Max(0.01f, ModConfig.HudScale.Value);
        _banner.rectTransform.anchoredPosition = (_bannerBase + new Vector2(0f, 10f * Mathf.Clamp01(age / 0.3f))) / sc;
    }

    private static bool Ensure(float now)
    {
        if (_root != null) return true;
        try
        {
            ModLog.Step("BuffHud: creating the canvas");
            _root = new GameObject("SpellBrigadeTrinkets.Hud");
            _root.layer = UiLayer;
            UObject.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            _canvas = canvas;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var rowGo = new GameObject("Row");
            rowGo.layer = UiLayer;
            rowGo.transform.SetParent(_root.transform, false);
            _row = rowGo.AddComponent<RectTransform>();
            _row.anchorMin = _row.anchorMax = Vector2.zero; // positioned in canvas units from the bottom-left corner
            _row.pivot = new Vector2(0.5f, 0.5f);
            _row.sizeDelta = new Vector2(10f, IconSize);

            _banner = NewText(_row, "Banner", 30f);
            _banner.rectTransform.sizeDelta = new Vector2(900f, 44f);
            _banner.enabled = false;
            TryGameFont(now);
            ModLog.Step("BuffHud: canvas created");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("hud", ex, now, 60f);
            if (_root != null) UObject.Destroy(_root);
            _root = null;
            return false;
        }
    }

    private static Slot NewSlot()
    {
        var go = new GameObject("Buff" + Slots.Count);
        go.layer = UiLayer;
        go.transform.SetParent(_row!, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(IconSize, IconSize);
        var s = new Slot { Root = go };
        // Styled like the game's own spell slots: a black disc, a thin glowing ring in the trinket colour (it empties
        // as the buff runs out) and a single-colour glyph tinted the same colour (tools/make_buff_glyphs.py).
        s.Back = NewImage(go, "Back", "disc", IconSize * 0.86f);
        s.Back.color = new Color(0.02f, 0.02f, 0.03f, 0.96f);
        s.Track = NewImage(go, "Track", "slotring", IconSize);
        s.Ring = NewImage(go, "Ring", "slotring", IconSize);
        s.Ring.type = Image.Type.Filled;
        s.Ring.fillMethod = Image.FillMethod.Radial360;
        s.Ring.fillOrigin = (int)Image.Origin360.Top;
        s.Ring.fillClockwise = false;
        s.Icon = NewImage(go, "Icon", "disc", IconSize * 0.84f);
        // Seconds left in a small dark badge at the lower right, like the level number on the game's spell slots.
        // Drawn with the mod's own digit images (tools/make_digits.py): in 0.1.3-0.1.5 a TextMeshPro counter came out
        // as garbled glyphs once the countdown needed digits the game font's atlas didn't hold yet.
        var badge = NewImage(go, "Badge", "disc", IconSize * 0.5f);
        badge.color = new Color(0.05f, 0.05f, 0.07f, 0.92f);
        badge.rectTransform.anchoredPosition = BadgeAt;
        s.Tens = NewImage(go, "Tens", "digit0", DigitHeight);
        s.Ones = NewImage(go, "Ones", "digit0", DigitHeight);
        s.Tens.rectTransform.sizeDelta = s.Ones.rectTransform.sizeDelta = new Vector2(DigitHeight * 0.75f, DigitHeight);
        Slots.Add(s);
        return s;
    }

    private static Image NewImage(GameObject parent, string name, string sprite, float size)
    {
        var go = new GameObject(name);
        go.layer = UiLayer;
        go.transform.SetParent(parent.transform, false);
        var img = go.AddComponent<Image>();
        img.sprite = Art.Get(sprite, 100f);
        img.raycastTarget = false;
        img.preserveAspect = true;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        return img;
    }

    private const float DigitHeight = 20f;
    private static readonly Vector2 BadgeAt = new(IconSize * 0.36f, -IconSize * 0.34f);

    private static void ShowNumber(Slot slot, string text)
    {
        float step = DigitHeight * 0.58f;
        if (text.Length >= 2)
        {
            slot.Tens.sprite = Art.Get("digit" + text[0], 100f);
            slot.Ones.sprite = Art.Get("digit" + text[1], 100f);
            slot.Tens.enabled = true;
            slot.Tens.rectTransform.anchoredPosition = BadgeAt + new Vector2(-step / 2f, 0f);
            slot.Ones.rectTransform.anchoredPosition = BadgeAt + new Vector2(step / 2f, 0f);
        }
        else
        {
            slot.Ones.sprite = Art.Get("digit" + text[0], 100f);
            slot.Tens.enabled = false;
            slot.Ones.rectTransform.anchoredPosition = BadgeAt;
        }
    }

    /// <summary>Game font with its own material (font and material must match, or glyphs sample the wrong atlas).</summary>
    private static void SetFont(TextMeshProUGUI t, bool outline)
    {
        if (_font == null) return;
        t.font = _font;
        if (_font.material != null) t.fontSharedMaterial = _font.material;
        if (outline)
        {
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(0, 0, 0, 255);
        }
    }

    private static TextMeshProUGUI NewText(RectTransform parent, string name, float size, bool outline = true)
    {
        var go = new GameObject(name);
        go.layer = UiLayer;
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.richText = false;
        t.raycastTarget = false;
        if (_font != null) SetFont(t, outline);
        else if (outline)
        {
            t.outlineWidth = 0.2f;
            t.outlineColor = new Color32(0, 0, 0, 255);
        }
        return t;
    }

    /// <summary>The font most active TextMeshPro texts use right now.</summary>
    private static void TryGameFont(float now)
    {
        _nextFontTry = now + 2f;
        try
        {
            var texts = UObject.FindObjectsOfType<TextMeshProUGUI>();
            var counts = new Dictionary<IntPtr, (TMP_FontAsset font, int n)>();
            foreach (var t in texts)
            {
                if (t == null || !t.isActiveAndEnabled || t == _banner) continue;
                var f = t.font;
                if (f == null) continue;
                counts.TryGetValue(f.Pointer, out var entry);
                counts[f.Pointer] = (f, entry.n + 1);
            }

            if (counts.Count == 0) return;
            _font = counts.Values.OrderByDescending(e => e.n).First().font;
            if (_banner != null) SetFont(_banner, true);
            ModLog.Info($"Trinket HUD uses the game's font '{_font.name}'.");
        }
        catch (Exception ex)
        {
            _nextFontTry = now + 30f;
            ModLog.ErrorThrottled("font", ex, now, 60f);
        }
    }
}
