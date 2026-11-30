namespace SpellBrigadeTrinkets.Game;

using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// How big the game's own pickups are, so trinkets match them: measures the mesh bounds (world units) of a health
/// potion or magnet lying in the level, the first time one is around. Until then a size close to theirs is used.
/// </summary>
internal static class PickupScale
{
    /// <summary>Longest side used before a real pickup has been measured.</summary>
    private const float Fallback = 0.45f;

    /// <summary>
    /// Trinket longest side relative to the potion's model. Stefan (30 Nov): "half the size would be fine" against
    /// 0.1.10's 1.22 units; the potion bottle alone measures roughly 0.8, so 0.75 of it lands near 0.6 = half.
    /// </summary>
    private const float Relative = 0.75f;

    private const int Samples = 5;

    private static float _measured = -1f;
    private static int _samples;
    private static float _nextTry;

    /// <summary>Longest side (world units) a trinket should have.</summary>
    public static float Size => _measured > 0f ? _measured * Relative : Fallback;

    /// <summary>The potion's/magnet's own longest side, as measured (0 = not yet).</summary>
    public static float PickupLongest => Math.Max(0f, _measured);

    public static bool Measured => _measured > 0f;

    public static void Update(float now)
    {
        // a few samples, keeping the largest: a potion that is still popping in (scaling up) reads too small
        if (_samples >= Samples || now < _nextTry) return;
        _nextTry = now + 3f;
        try
        {
            if (Try(Il2CppType.Of<HealthPickup>(), "health potion") || Try(Il2CppType.Of<MagnetPickup>(), "magnet")) return;
        }
        catch (Exception ex)
        {
            _nextTry = now + 30f;
            ModLog.WarnOnce("pickup-size", $"The game's pickups could not be measured ({ex.Message}); trinkets use {Fallback} units.");
        }
    }

    private static readonly string[] EffectShaderWords = { "glow", "magic", "particle", "additive", "beam", "trail", "fresnel", "outline", "shadow", "sprite" };

    private static bool Try(Il2CppSystem.Type type, string what)
    {
        var found = UObject.FindObjectsOfType(type);
        foreach (var o in found)
        {
            var c = o?.TryCast<Component>();
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            // non-generic lookup: some generic component lookups throw in this game's interop
            var renderers = c.GetComponentsInChildren(Il2CppType.Of<Renderer>(), false);
            var parts = new System.Collections.Generic.List<(string Name, Bounds B, int Verts, bool Used, string Why)>();
            foreach (var comp in renderers)
            {
                var r = comp?.TryCast<Renderer>();
                if (r == null || !r.enabled) continue;
                var mr = r.TryCast<MeshRenderer>();
                var smr = r.TryCast<SkinnedMeshRenderer>();
                if (mr == null && smr == null) continue; // particles, trails, sprites, lines
                var rb = r.bounds;
                string shader = "";
                try { shader = r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : ""; } catch { }
                int verts = 0;
                try
                {
                    Mesh? mesh = smr != null ? smr.sharedMesh : r.GetComponent(Il2CppType.Of<MeshFilter>())?.TryCast<MeshFilter>()?.sharedMesh;
                    verts = mesh != null ? mesh.vertexCount : 0;
                }
                catch { }

                string why = "";
                var low = shader.ToLowerInvariant();
                foreach (var w in EffectShaderWords)
                    if (low.Contains(w)) why = "effect shader";
                if (why == "" && rb.size.y < 0.15f * Mathf.Max(rb.size.x, rb.size.z)) why = "flat";
                parts.Add(($"{r.gameObject.name} ({shader})", rb, verts, why == "", why));
            }

            // The pickup's own model: the solid part with the most vertices, alone. Its other parts are effects (the
            // potion's respawn ring and glow quad made the union 1.22 against a ~0.8 bottle in self-test round 2).
            // Parts the game hasn't drawn yet report empty bounds at the origin: those wait for the next sample.
            int main = -1;
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].Used && Longest(parts[i].B) > 0.01f && (main < 0 || parts[i].Verts > parts[main].Verts)) main = i;
            if (main < 0)
            {
                LogParts(what, parts, null);
                continue;
            }

            var b = parts[main].B;
            float longest = Longest(b);
            LogParts(what, parts, longest);
            if (longest < 0.05f || longest > 2f) continue;
            _samples++;
            if (longest > _measured + 0.01f)
            {
                _measured = longest;
                var size = b.size;
                ModLog.Info(FormattableString.Invariant(
                    $"Trinkets sized like the game's {what} (its model '{parts[main].Name}'): {size.x:0.00} x {size.y:0.00} x {size.z:0.00} units, longest side {longest:0.00}."));
            }

            return true;
        }

        return false;
    }

    private static float Longest(Bounds b) => Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));

    private static readonly System.Collections.Generic.HashSet<string> Logged = new();

    /// <summary>Once per pickup kind: every renderer looked at, with its size and whether it counted.</summary>
    private static void LogParts(string what, System.Collections.Generic.List<(string Name, Bounds B, int Verts, bool Used, string Why)> parts, float? longest)
    {
        // log once per pickup kind, but only a sample that found something (early ones can be undrawn)
        if (longest == null || !Logged.Add(what)) return;
        var sb = new System.Text.StringBuilder($"Measuring the game's {what}: ");
        sb.Append(longest == null ? "no solid model found" : FormattableString.Invariant($"longest side {longest:0.00}"));
        foreach (var p in parts)
            sb.Append(FormattableString.Invariant($"\n    {(p.Used ? "solid" : "skipped")} {p.Name}: {p.B.size.x:0.00} x {p.B.size.y:0.00} x {p.B.size.z:0.00}, {p.Verts} verts{(p.Why != "" ? ", " + p.Why : "")}"));
        ModLog.Info(sb.ToString());
    }
}
