namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeTrinkets.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Draws every trinket lying on the ground as a floating, bobbing glowing orb in its colour with its symbol inside,
/// turned to the camera. SpriteRenderers only (the pipeline's default sprite material: no shader lookups, like Loot
/// Beams). Trinkets with a Meshy model (see Models) show that model instead, facing the camera, with the glow behind it.
/// A picked-up orb leaves a short expanding flash.
/// </summary>
internal static class OrbRenderer
{
    private const float AppearSeconds = 0.6f;
    private const float FlashSeconds = 0.45f;
    private const float BlinkSeconds = 5f;

    private sealed class View
    {
        public GameObject Root = null!;
        public SpriteRenderer Halo = null!;
        public SpriteRenderer Ball = null!;
        public SpriteRenderer Icon = null!;
        public Transform Billboard = null!;
        public TrinketKind Kind = (TrinketKind)(-1);

        // the 3D model, when the trinket has one
        public GameObject? Model;
        public Mesh? Mesh;
        public Material? Material;
        public Models.Sorter? Sorter;
        public float Pitch;
    }

    private sealed class Flash
    {
        public Vector3 Position;
        public Color Color;
        public float Start;
        public SpriteRenderer? Renderer;
    }

    private static readonly Dictionary<int, View> Views = new();
    private static readonly List<int> Unused = new();
    private static readonly List<Flash> Flashes = new();
    private static GameObject? _root;

    /// <summary>Self-test: lying trinkets drawn right now, and how many of them as 3D models.</summary>
    public static (int Shown, int Models) Census()
    {
        int shown = 0, models = 0;
        foreach (var v in Views.Values)
        {
            if (v.Root == null || !v.Root.activeSelf) continue;
            shown++;
            if (v.Model != null) models++;
        }

        return (shown, models);
    }

    public static void Clear()
    {
        foreach (var v in Views.Values)
        {
            DropModel(v);
            if (v.Root != null) UObject.Destroy(v.Root);
        }
        Views.Clear();
        foreach (var f in Flashes)
            if (f.Renderer != null) UObject.Destroy(f.Renderer.gameObject);
        Flashes.Clear();
    }

    /// <summary>The host said orb <paramref name="id"/> was picked up: flash where it was drawn.</summary>
    public static void Burst(int id, TrinketKind kind)
    {
        if (!Views.TryGetValue(id, out var v) || v.Root == null) return;
        Flashes.Add(new Flash { Position = v.Root.transform.position, Color = Art.ColorOf(kind), Start = Time.unscaledTime });
    }

    public static void Render(float now)
    {
        if (!EnsureRoot()) return;
        var cam = Camera.main;
        // OrbSize 1 = as big as the game's own potion / magnet (measured in the level, see PickupScale)
        float unit = PickupScale.Size / ModelSize;
        float size = ModConfig.OrbSize.Value * unit, height = ModConfig.OrbHeight.Value * Mathf.Max(unit, 0.5f), life = ModConfig.OrbLifetime.Value;

        foreach (var kv in ClientView.Orbs)
        {
            var o = kv.Value;
            try
            {
                if (!Views.TryGetValue(kv.Key, out var v) || v.Root == null)
                {
                    v = Create(kv.Key);
                    Views[kv.Key] = v;
                }

                if (v.Kind != o.Info.Kind)
                {
                    v.Kind = o.Info.Kind;
                    v.Icon.sprite = Art.Get(Trinkets.Of(o.Info.Kind).Icon);
                    SetModel(v, Models.Get(o.Info.Kind));
                }

                var color = Art.ColorOf(o.Info.Kind);
                float age = now - o.Since;
                float appear = Mathf.Clamp01(age / AppearSeconds);
                // Overshoot a little as it pops in.
                float pop = appear < 1f ? Mathf.Sin(appear * Mathf.PI * 0.5f) * (1f + 0.35f * Mathf.Sin(appear * Mathf.PI)) : 1f;
                float alpha = TrinketRules.OrbAlpha(Time.time - o.BornGameTime, life, BlinkSeconds);
                float phase = o.Info.Id * 1.7f;
                float bob = Mathf.Sin(now * 2.2f + phase) * 0.15f * size;
                float breathe = 1f + Mathf.Sin(now * 3.1f + phase) * 0.06f;

                var tr = v.Root.transform;
                tr.position = new Vector3(o.Info.X, o.Info.Y + height + bob, o.Info.Z);
                tr.localScale = Vector3.one * (size * Mathf.Max(0.01f, pop));
                if (cam != null) v.Billboard.rotation = cam.transform.rotation;

                var halo = color;
                halo.a = (v.Model != null ? 0.45f : 0.55f) * alpha;
                v.Halo.color = halo;
                v.Halo.transform.localScale = Vector3.one * ((v.Model != null ? 1.9f : 2.3f) * breathe);
                if (v.Model != null)
                {
                    PoseModel(v, cam, now, phase, alpha);
                }
                else
                {
                    var ball = Color.Lerp(color, Color.white, 0.15f);
                    ball.a = 0.95f * alpha;
                    v.Ball.color = ball;
                    v.Icon.color = new Color(1f, 1f, 1f, alpha);
                }
                if (!v.Root.activeSelf) v.Root.SetActive(true);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("orb", ex, now);
            }
        }

        Unused.Clear();
        foreach (var id in Views.Keys)
            if (!ClientView.Orbs.ContainsKey(id)) Unused.Add(id);
        foreach (var id in Unused)
        {
            var v = Views[id];
            DropModel(v);
            if (v.Root != null) UObject.Destroy(v.Root);
            Views.Remove(id);
        }

        RenderFlashes(now, cam);
    }

    private static void RenderFlashes(float now, Camera? cam)
    {
        for (int i = Flashes.Count - 1; i >= 0; i--)
        {
            var f = Flashes[i];
            float t = (now - f.Start) / FlashSeconds;
            if (t >= 1f)
            {
                if (f.Renderer != null) UObject.Destroy(f.Renderer.gameObject);
                Flashes.RemoveAt(i);
                continue;
            }

            if (f.Renderer == null)
            {
                var go = new GameObject("TrinketFlash");
                go.transform.SetParent(_root!.transform, false);
                f.Renderer = go.AddComponent<SpriteRenderer>();
                f.Renderer.sprite = Art.Get("glow");
                f.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                f.Renderer.sortingOrder = 3;
            }

            var tr = f.Renderer.transform;
            tr.position = f.Position;
            if (cam != null) tr.rotation = cam.transform.rotation;
            tr.localScale = Vector3.one * (ModConfig.OrbSize.Value * PickupScale.Size / ModelSize * (1.5f + 3.5f * t));
            var c = Color.Lerp(f.Color, Color.white, 0.4f * (1f - t));
            c.a = (1f - t) * (1f - t);
            f.Renderer.color = c;
        }
    }

    private static bool EnsureRoot()
    {
        if (_root != null) return true;
        ModLog.Step("OrbRenderer: creating the root");
        _root = new GameObject("SpellBrigadeTrinkets.Orbs");
        UObject.DontDestroyOnLoad(_root);
        return true;
    }

    private static View Create(int id)
    {
        var go = new GameObject("Trinket" + id);
        go.transform.SetParent(_root!.transform, false);
        var v = new View { Root = go };
        var bb = new GameObject("Billboard");
        bb.transform.SetParent(go.transform, false);
        v.Billboard = bb.transform;
        v.Halo = Layer(bb, "Halo", "glow", 0, 0.02f);
        v.Ball = Layer(bb, "Ball", "orb", 1, 0f);
        v.Icon = Layer(bb, "Icon", "disc", 2, -0.02f);
        v.Icon.transform.localScale = Vector3.one * 0.62f;
        go.SetActive(false);
        return v;
    }

    /// <summary>A model's longest side inside a trinket's root (the root is scaled so this matches a game pickup).</summary>
    private const float ModelSize = 1.35f;

    private static void SetModel(View v, Models.Model? model)
    {
        DropModel(v);
        v.Ball.enabled = v.Icon.enabled = model == null;
        if (model == null) return;
        var (mesh, mat) = model.NewInstance();
        var go = new GameObject("Model");
        go.transform.SetParent(v.Root.transform, false);
        go.transform.localScale = Vector3.one * ModelSize;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        v.Model = go;
        v.Mesh = mesh;
        v.Material = mat;
        v.Sorter = new Models.Sorter(model);
        v.Pitch = model.Pitch;
        // the glow sits a little behind the model, away from the camera
        v.Halo.transform.localPosition = new Vector3(0f, 0f, 0.35f);
    }

    private static void DropModel(View v)
    {
        if (v.Model != null) UObject.Destroy(v.Model);
        if (v.Mesh != null) UObject.Destroy(v.Mesh);
        if (v.Material != null) UObject.Destroy(v.Material);
        v.Model = null;
        v.Mesh = null;
        v.Material = null;
        v.Sorter = null;
    }

    /// <summary>
    /// Front face turned to the camera (so the symbol always reads from the steep top-down view), swaying gently left
    /// and right and leaning with the bob; triangles re-sorted far to near for this view.
    /// </summary>
    private static void PoseModel(View v, Camera? cam, float now, float phase, float alpha)
    {
        var mt = v.Model!.transform;
        var facing = cam != null ? cam.transform.rotation * Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        float sway = Mathf.Sin(now * 1.3f + phase) * 28f;
        float lean = Mathf.Sin(now * 2.2f + phase) * 6f;
        mt.rotation = facing * Quaternion.Euler(lean, sway, Mathf.Sin(now * 0.9f + phase) * 8f) * Quaternion.Euler(v.Pitch, 0f, 0f);
        if (cam != null && v.Sorter != null && v.Mesh != null)
            v.Sorter.Apply(v.Mesh, mt.InverseTransformDirection(cam.transform.forward));
        if (v.Material != null && v.Material.HasProperty("_Color")) v.Material.SetColor("_Color", new Color(1f, 1f, 1f, alpha));
    }

    private static SpriteRenderer Layer(GameObject parent, string name, string sprite, int order, float z)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Art.Get(sprite);
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
        sr.sortingOrder = order;
        return sr;
    }
}
