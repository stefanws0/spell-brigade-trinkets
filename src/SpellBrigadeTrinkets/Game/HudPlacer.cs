namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// Finds where the buff icons can go without covering the game's own HUD. Every half second it reads the screen
/// rectangles of the game's visible UI art (not world-space canvases, not this mod's own canvas), finds the long
/// health bar at the bottom, and puts the icon row next to it on the configured side. If any other HUD art (spell
/// icons, a perk frame, a pop-up) is in that spot, the row slides further out past it; if a side runs out of room it
/// tries the other side, and then above the bar. All maths is in screen pixels.
/// </summary>
internal static class HudPlacer
{
    private const float ScanSeconds = 1f; // was 0.5 s: the perf pass found the re-measure among the >2 ms frames

    private struct Box
    {
        public Rect R;
        public string Name;
    }

    private static readonly List<Box> Boxes = new();
    private static readonly List<Graphic> _graphics = new();
    private static readonly List<Graphic> _candidates = new();
    private static bool _rescan = true;
    private static int _scanW, _scanH;

    /// <summary>The buff row changed (a buff started or ended): look for HUD pieces again on the next scan.</summary>
    public static void Rescan() => _rescan = true;
    private static Rect? _bar;
    private static string _barName = "";
    private static float _nextScan;
    private static bool _loggedLayout;
    private static string _lastSpot = "";

    public static Rect? Bar => _bar;

    /// <summary>Where the icon row went last (screen pixels), for the self-test.</summary>
    public static Rect? LastRow { get; private set; }

    /// <summary>Self-test: the right edge the row was placed after (the bar's tip, or the last HUD piece beside it it slid past).</summary>
    public static float TipEdge { get; private set; }

    /// <summary>Self-test: the first HUD piece (name, box) overlapping a rect, or null.</summary>
    public static (string Name, Rect Box)? Overlapping(Rect r)
    {
        foreach (var b in Boxes)
            if (b.R.Overlaps(r)) return (b.Name, b.R);
        return null;
    }

    private static PlayerHealthDisplay? _health;
    private static float _nextHealthLookup;
    private static int _healthTries;
    private static readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3> Corners = new(4);

    /// <summary>
    /// The game's own health bar (PlayerHealthDisplay: its slider plus the two end caps), measured from its
    /// RectTransform corners the same way the Minimap measures the HUD, so it is exact at any resolution or aspect.
    /// </summary>
    private static Rect? HealthBar(float now)
    {
        try
        {
            if (_health != null && _health.WasCollected) _health = null;
            if (_health != null && !_health.isActiveAndEnabled) return null; // hidden for now: keep it, no new search
            if (_health == null)
            {
                // level-wide search: only until found, backing off (1, 2, 4 ... 30 s) so a missing bar costs nothing
                if (now < _nextHealthLookup) return null;
                _nextHealthLookup = now + Mathf.Min(30f, Mathf.Pow(2f, _healthTries++));
                var found = UObject.FindObjectsOfType(Il2CppInterop.Runtime.Il2CppType.Of<PlayerHealthDisplay>());
                foreach (var o in found)
                {
                    var h = o?.TryCast<PlayerHealthDisplay>();
                    if (h != null && h.isActiveAndEnabled) { _health = h; break; }
                }
                if (_health == null) return null;
                _healthTries = 0;
            }

            Rect? r = null;
            Add(ref r, _health.bar != null ? _health.bar.GetComponent<RectTransform>() : null);
            if (_health.leftCorner != null && _health.leftCorner.activeInHierarchy) Add(ref r, _health.leftCorner.GetComponent<RectTransform>());
            if (_health.rightCorner != null && _health.rightCorner.activeInHierarchy) Add(ref r, _health.rightCorner.GetComponent<RectTransform>());
            if (r == null) Add(ref r, _health.GetComponent<RectTransform>());
            return r;
        }
        catch (Exception ex)
        {
            _health = null;
            _nextHealthLookup = now + 10f;
            ModLog.WarnOnce("health-bar", $"The game's health bar could not be measured ({ex.Message}); guessing its place instead.");
            return null;
        }
    }

    private static void Add(ref Rect? r, RectTransform? rt)
    {
        if (rt == null) return;
        var b = ScreenBox(rt);
        if (b == null) return;
        r = r == null ? b : Rect.MinMaxRect(Mathf.Min(r.Value.xMin, b.Value.xMin), Mathf.Min(r.Value.yMin, b.Value.yMin),
            Mathf.Max(r.Value.xMax, b.Value.xMax), Mathf.Max(r.Value.yMax, b.Value.yMax));
    }

    /// <summary>Screen-pixel box of a UI rect (its world corners; through the canvas camera if it has one).</summary>
    private static Rect? ScreenBox(RectTransform rt)
    {
        // walk up by hand: generic GetComponentInParent<T> throws in this game's interop (found by Hourglass Mage)
        Canvas? canvas = null;
        for (var t = rt.transform; t != null && canvas == null; t = t.parent) canvas = t.GetComponent<Canvas>();
        if (canvas == null) return null;
        var root = canvas.rootCanvas;
        if (root.renderMode == RenderMode.WorldSpace) return null;
        var cam = root.renderMode == RenderMode.ScreenSpaceCamera ? root.worldCamera : null;
        rt.GetWorldCorners(Corners);
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            var p = ToScreen(Corners[i], cam);
            x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
            y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
        }
        return x1 - x0 < 1f || y1 - y0 < 1f ? null : Rect.MinMaxRect(x0, y0, x1, y1);
    }

    /// <summary>Like the Minimap: hidden panels are often faded out with a CanvasGroup instead of switched off.</summary>
    private static bool Visible(Graphic g)
    {
        if (g.color.a < 0.1f) return false;
        var cr = g.canvasRenderer;
        if (cr != null && cr.cull) return false;
        float alpha = 1f;
        for (var t = g.transform; t != null; t = t.parent)
        {
            var cg = t.GetComponent<CanvasGroup>();
            if (cg == null || !cg.enabled) continue;
            alpha *= cg.alpha;
            if (cg.ignoreParentGroups || alpha < 0.1f) break;
        }
        return alpha >= 0.1f;
    }

    public static void Scan(float now, IntPtr ownCanvas)
    {
        if (now < _nextScan) return;
        _nextScan = now + ScanSeconds;
        Boxes.Clear();
        float sw = Screen.width, sh = Screen.height;
        try
        {
            _bar = HealthBar(now);
            _barName = _bar != null ? "PlayerHealthDisplay" : "";
            // The level-wide search for HUD graphics (several ms, a dropped frame on weak laptops) runs only when the
            // buff row changes or the screen size does; in between the cached pieces are just measured again.
            bool full = _rescan || Screen.width != _scanW || Screen.height != _scanH;
            long t0 = Timing.Begin();
            if (full)
            {
                _rescan = false;
                _scanW = Screen.width;
                _scanH = Screen.height;
                _graphics.Clear();
                foreach (var g in UObject.FindObjectsOfType<Graphic>())
                    if (g != null) _graphics.Add(g);
            }

            // after a full pass only the pieces that were in the lower half of the screen are measured again
            // (a few dozen instead of every UI graphic in the level)
            var pass = full ? _graphics : _candidates;
            if (full) _candidates.Clear();
            int failed = 0;
            foreach (var g in pass)
            {
                try
                {
                    if (g == null || g.WasCollected || !g.isActiveAndEnabled) continue;
                    var canvas = g.canvas;
                    if (canvas == null) continue;
                    var root = canvas.rootCanvas;
                    if (root == null || root.Pointer == ownCanvas || !root.isActiveAndEnabled) continue;
                    if (root.renderMode == RenderMode.WorldSpace) continue;
                    var sb = ScreenBox(g.rectTransform);
                    if (sb == null) continue;
                    var box = sb.Value;
                    if (box.width < 4f || box.height < 4f) continue;
                    if (box.xMax < 0f || box.yMax < 0f || box.xMin > sw || box.yMin > sh) continue;
                    // the icons live in the lower part of the screen; nothing higher can be in their way
                    if (box.yMin > sh * 0.5f) continue;
                    // Like the Minimap: anything bigger than 40% of the screen either way is a backdrop or a long bar
                    // (the XP bar along the bottom edge), not a panel in the way.
                    if (box.width > sw * 0.4f || box.height > sh * 0.4f) continue;
                    if (full) _candidates.Add(g);
                    if (!Visible(g)) continue; // last: walks up the hierarchy
                    Boxes.Add(new Box { R = box, Name = g.gameObject.name });
                }
                catch (Exception ex)
                {
                    if (failed++ == 0) ModLog.WarnOnce("hud-scan-item", $"One HUD piece could not be measured ({ex.GetType().Name}: {ex.Message}); skipped.");
                }
            }
            if (full) _graphics.Clear(); // only the candidates are kept
            Timing.End(full ? "hud/full-scan" : "hud/re-measure", t0, now);
        }
        catch (Exception ex)
        {
            _nextScan = now + 10f;
            ModLog.ErrorThrottled("hud-scan", ex, now, 60f);
        }
    }

    private static Vector2 ToScreen(Vector3 world, Camera? cam) =>
        cam == null ? new Vector2(world.x, world.y) : RectTransformUtility.WorldToScreenPoint(cam, world);

    /// <summary>Screen-pixel centre for a row of the given size (pixels).</summary>
    public static Vector2 Place(float rowW, float rowH, float px)
    {
        float sw = Screen.width, sh = Screen.height;
        float gap = 18f * px;
        var bar = _bar ?? new Rect(sw / 2f - 550f * px, ModConfig.HudBottom.Value * px, 1100f * px, 30f * px);
        bool right = !string.Equals(ModConfig.HudSide.Value, "Left", StringComparison.OrdinalIgnoreCase);

        // First choice (Stefan, 30 Nov, with an arrow on a screenshot): right after the bar's right tip, level with
        // the bar. Slides further right past anything in the way.
        if (right)
        {
            // level with the bar, but never lower than the bar's own bottom edge: below it runs the game's thin
            // XP line along the screen bottom, which the counters sat on in self-test round 7
            float cy = bar.center.y - rowH / 2f;
            float yb = Mathf.Max(bar.yMin - 4f * px, cy);
            float x = bar.xMax + gap;
            float edge = bar.xMax;
            for (int i = 0; i < 40 && x + rowW <= sw - 4f * px; i++)
            {
                var want = new Rect(x, yb, rowW, rowH);
                var hit = FirstHit(want);
                if (hit == null) { TipEdge = edge; return Report(want, i == 0 ? "beside the bar's right tip" : "beside the bar's right tip, past other HUD art"); }
                edge = hit.Value.xMax;
                x = hit.Value.xMax + gap;
            }
        }

        // Otherwise just above the bar at its preferred end; when the spell icons (or anything else) are there, slide outward
        // past them along the same line; if that runs off the screen, try the other end, then stack upwards.
        for (int side = 0; side < 2; side++)
        {
            bool r = side == 0 ? right : !right;
            float y0 = bar.yMax + gap * 0.5f;
            float x = r ? bar.xMax - rowW : bar.xMin;
            for (int i = 0; i < 40; i++)
            {
                if (x < 4f * px || x + rowW > sw - 4f * px) break;
                var want = new Rect(x, y0, rowW, rowH);
                var hit = FirstHit(want);
                if (hit == null) return Report(want, r ? "above the bar, right end" : "above the bar, left end");
                x = r ? hit.Value.xMax + gap : hit.Value.xMin - gap - rowW;
            }
        }

        // No room along the bar: stack upwards above its preferred end.
        float ax = right ? bar.xMax - rowW : bar.xMin;
        float y = bar.yMax + gap;
        for (int i = 0; i < 40; i++)
        {
            var want = new Rect(ax, y, rowW, rowH);
            var hit = FirstHit(want);
            if (hit == null || y + rowH > sh * 0.6f) return Report(want, "above the bar");
            y = hit.Value.yMax + gap;
        }

        return Report(new Rect(ax, bar.yMax + gap, rowW, rowH), "above the bar (crowded)");
    }

    private static Rect? FirstHit(Rect want)
    {
        Rect? found = null;
        foreach (var b in Boxes)
        {
            if (!b.R.Overlaps(want)) continue;
            // everything in the way, as one box: the row then slides past all of it in one step
            found = found == null
                ? b.R
                : Rect.MinMaxRect(Mathf.Min(found.Value.xMin, b.R.xMin), Mathf.Min(found.Value.yMin, b.R.yMin),
                    Mathf.Max(found.Value.xMax, b.R.xMax), Mathf.Max(found.Value.yMax, b.R.yMax));
        }

        return found;
    }

    private static Vector2 Report(Rect at, string where)
    {
        LastRow = at;
        var spot = where + (_bar == null ? " (bar not found, fallback)" : "");
        if (spot != _lastSpot)
        {
            _lastSpot = spot;
            ModLog.Info(FormattableString.Invariant(
                $"Buff icons placed {spot} at x {at.xMin:0}-{at.xMax:0}, y {at.yMin:0}-{at.yMax:0} (screen {Screen.width}x{Screen.height}, bar '{_barName}' {Fmt(_bar)})."));
        }

        if (!_loggedLayout)
        {
            _loggedLayout = true;
            LogLayout();
        }

        return at.center;
    }

    /// <summary>Once per game: the game's HUD art in the lower part of the screen, so placement can be checked from the log.</summary>
    private static void LogLayout()
    {
        var sb = new StringBuilder("HUD art in the lower 40% of the screen:");
        int n = 0;
        foreach (var b in Boxes)
        {
            if (b.R.yMin > Screen.height * 0.4f) continue;
            if (++n > 80) break;
            sb.Append("\n    ").Append(b.Name).Append(' ').Append(Fmt(b.R));
        }

        ModLog.Info(sb.ToString());
    }

    private static string Fmt(Rect? r) => r == null
        ? "none"
        : string.Format(CultureInfo.InvariantCulture, "[x {0:0}-{1:0}, y {2:0}-{3:0}]", r.Value.xMin, r.Value.xMax, r.Value.yMin, r.Value.yMax);
}
