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
    private const float ScanSeconds = 0.5f;

    private struct Box
    {
        public Rect R;
        public string Name;
    }

    private static readonly List<Box> Boxes = new();
    private static Rect? _bar;
    private static string _barName = "";
    private static float _nextScan;
    private static bool _loggedLayout;
    private static string _lastSpot = "";

    public static Rect? Bar => _bar;

    public static void Scan(float now, IntPtr ownCanvas)
    {
        if (now < _nextScan) return;
        _nextScan = now + ScanSeconds;
        Boxes.Clear();
        _bar = null;
        float sw = Screen.width, sh = Screen.height;
        try
        {
            var all = UObject.FindObjectsOfType<Graphic>();
            float best = 0f;
            foreach (var g in all)
            {
                if (g == null || !g.isActiveAndEnabled) continue;
                if (g.color.a < 0.05f) continue;
                var canvas = g.canvas;
                if (canvas == null) continue;
                var root = canvas.rootCanvas;
                if (root == null || root.Pointer == ownCanvas || !root.isActiveAndEnabled) continue;
                if (root.renderMode == RenderMode.WorldSpace) continue;
                var cam = root.renderMode == RenderMode.ScreenSpaceCamera ? root.worldCamera : null;
                var rt = g.rectTransform;
                var r = rt.rect;
                Vector2 a = ToScreen(rt.TransformPoint(new Vector3(r.xMin, r.yMin, 0f)), cam);
                Vector2 b = ToScreen(rt.TransformPoint(new Vector3(r.xMax, r.yMax, 0f)), cam);
                var box = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                if (box.width < 4f || box.height < 4f) continue;
                if (box.xMax < 0f || box.yMax < 0f || box.xMin > sw || box.yMin > sh) continue;
                // Full-screen overlays, fades and wide background strips are not "something in the way".
                if (box.width * box.height > sw * sh * 0.25f || box.width > sw * 0.85f) continue;
                Boxes.Add(new Box { R = box, Name = g.gameObject.name });

                // The health bar: long, thin, low, roughly centred.
                if (box.yMax < sh * 0.3f && box.width >= sw * 0.25f && box.height <= sh * 0.12f
                    && Mathf.Abs(box.center.x - sw / 2f) < sw * 0.15f && box.width > best)
                {
                    best = box.width;
                    _bar = box;
                    _barName = g.gameObject.name;
                }
            }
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

        // Beside the bar, preferred side first, then the other side.
        for (int side = 0; side < 2; side++)
        {
            bool r = side == 0 ? right : !right;
            float cy = bar.center.y;
            if (cy - rowH / 2f < 4f * px) cy = rowH / 2f + 4f * px;
            float x = r ? bar.xMax + gap : bar.xMin - gap - rowW;
            for (int i = 0; i < 40; i++)
            {
                if (x < 4f * px || x + rowW > sw - 4f * px) break;
                var want = new Rect(x, cy - rowH / 2f, rowW, rowH);
                var hit = FirstHit(want);
                if (hit == null) return Report(want, r ? "right of the bar" : "left of the bar");
                x = r ? hit.Value.xMax + gap : hit.Value.xMin - gap - rowW;
            }
        }

        // No room beside it: stack upwards above the bar's preferred end.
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
