namespace SpellBrigadeTrinkets.Game;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeTrinkets.Core;
using UnityEngine;

/// <summary>
/// Meshy models for the trinkets, embedded as a plain OBJ (v / vt / f) plus a 512 px painted texture
/// (tools/prepare_model.py). Built into a Unity mesh once: centred, scaled to 1 unit at its longest side, and flipped
/// from OBJ's right-handed axes to Unity's. Drawn unlit with the always-present, double-sided UI shader (the same one
/// Hourglass Mage uses for its meshes): Meshy textures carry their own painted shading, like the game's props.
/// A trinket without a model keeps the glowing orb with its icon.
/// </summary>
internal static class Models
{
    public sealed class Model
    {
        public Mesh Mesh = null!;
        public Material Material = null!;
        public Vector3[] Vertices = null!;
        public Vector2[] Uvs = null!;
        public int[] Triangles = null!;

        /// <summary>Degrees the top is tipped toward the camera (to look into the spring basin and the pouch).</summary>
        public float Pitch;

        /// <summary>A mesh and material of its own for one lying trinket (own triangle order and fade).</summary>
        public (Mesh Mesh, Material Material) NewInstance()
        {
            var mesh = new Mesh { name = Mesh.name };
            mesh.hideFlags = HideFlags.HideAndDontSave;
            mesh.vertices = Vertices;
            mesh.uv = Uvs;
            var colors = new Color[Vertices.Length];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white; // the UI shader multiplies by vertex colour
            mesh.colors = colors;
            mesh.triangles = Triangles;
            mesh.RecalculateBounds();
            var mat = new Material(Material) { name = Material.name };
            mat.hideFlags = HideFlags.HideAndDontSave;
            return (mesh, mat);
        }
    }

    /// <summary>
    /// The UI shader blends and doesn't write depth, so a solid model would show its far side through its near side.
    /// Instead the triangles are drawn far to near (painter's order) for the current view direction.
    /// </summary>
    public sealed class Sorter
    {
        private readonly Vector3[] _centres;
        private readonly int[] _source;
        private readonly int[] _order;
        private readonly float[] _keys;
        // The sorted triangle list lives in the game's own memory and is reused: handing Unity a managed array
        // every frame made a fresh copy on the game's heap each time (tens of MB a second with trinkets lying around).
        private readonly Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> _sorted;
        private float _nextSort;
        private Vector3 _lastDir;

        /// <summary>Seconds between re-sorts while the view keeps turning (the model spins on the spot).</summary>
        private const float SortSeconds = 0.05f;

        /// <summary>Frame of the last re-sort of any trinket: at most one trinket re-sorts per frame (perf pass 0.1.33:
        /// all lying trinkets re-sorted in the same frame, 84 frames a minute over 2 ms with a handful lying around).</summary>
        private static int _sortFrame = -1;

        /// <summary>Squared change of the view direction below which the old order is kept (about 3 degrees).</summary>
        private const float TurnSq = 0.0025f;

        public Sorter(Model m)
        {
            _source = m.Triangles;
            int n = _source.Length / 3;
            _centres = new Vector3[n];
            _order = new int[n];
            _keys = new float[n];
            _sorted = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(_source.Length);
            for (int i = 0; i < n; i++)
                _centres[i] = (m.Vertices[_source[i * 3]] + m.Vertices[_source[i * 3 + 1]] + m.Vertices[_source[i * 3 + 2]]) / 3f;
        }

        /// <summary><paramref name="viewDir"/>: the camera's forward direction in the model's own space.</summary>
        public void Apply(Mesh mesh, Vector3 viewDir, float now)
        {
            // 20 times a second is plenty for a slow spin, and nothing to do while the view hasn't turned
            if (now < _nextSort || (viewDir - _lastDir).sqrMagnitude < TurnSq) return;
            int frame = Time.frameCount;
            if (frame == _sortFrame) return; // another trinket sorted this frame: try again next frame
            _sortFrame = frame;
            _nextSort = now + SortSeconds;
            _lastDir = viewDir;
            for (int i = 0; i < _order.Length; i++)
            {
                _order[i] = i;
                _keys[i] = -Vector3.Dot(_centres[i], viewDir); // far (large dot) first
            }

            Array.Sort(_keys, _order);
            for (int i = 0; i < _order.Length; i++)
            {
                int t = _order[i] * 3;
                _sorted[i * 3] = _source[t];
                _sorted[i * 3 + 1] = _source[t + 1];
                _sorted[i * 3 + 2] = _source[t + 2];
            }

            mesh.triangles = _sorted;
        }
    }

    private static readonly Dictionary<TrinketKind, Model?> Cache = new();
    private static Shader? _shader;
    private static bool _shaderSearched;

    /// <summary>Embedded model file name per trinket (null = none yet).</summary>
    private static string? FileOf(TrinketKind kind) => kind switch
    {
        TrinketKind.SwiftFeather => "feather",
        TrinketKind.HasteRune => "rune",
        TrinketKind.GiantCap => "cap",
        TrinketKind.LuckyClover => "clover",
        TrinketKind.GoldPouch => "pouch",
        TrinketKind.JackpotCoin => "coin",
        TrinketKind.ManaSpring => "spring",
        TrinketKind.WardCharm => "ward",
        _ => null,
    };

    public static Model? Get(TrinketKind kind)
    {
        if (!ModConfig.UseModels.Value) return null;
        if (Cache.TryGetValue(kind, out var cached) && (cached == null || (cached.Mesh != null && !cached.Mesh.WasCollected))) return cached;
        Model? model = null;
        var file = FileOf(kind);
        if (file != null)
        {
            try
            {
                model = Load(file);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("model-" + file, $"The {file} model could not be loaded ({ex.GetType().Name}: {ex.Message}); the orb is used instead.");
            }
        }

        Cache[kind] = model;
        return model;
    }

    private static byte[]? Resource(string name)
    {
        using var s = typeof(Models).Assembly.GetManifestResourceStream("SpellBrigadeTrinkets.Models." + name);
        if (s == null) return null;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static Model? Load(string file)
    {
        var objBytes = Resource(file + ".obj");
        var pngBytes = Resource(file + ".png");
        if (objBytes == null || pngBytes == null) return null;
        var shader = Shader();
        if (shader == null) return null;

        var (mesh, vertices, uvs, triangles) = BuildMesh(System.Text.Encoding.UTF8.GetString(objBytes), file);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)pngBytes)) throw new InvalidDataException(file + ".png did not decode");
        tex.name = "SpellBrigadeTrinkets." + file;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.anisoLevel = 2;
        tex.hideFlags = HideFlags.HideAndDontSave;

        var mat = new Material(shader) { name = "SpellBrigadeTrinkets." + file };
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.SetTexture("_MainTex", tex); // Material.mainTexture is stripped from the game build
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        mat.renderQueue = 3001; // after the glow sprite behind it
        ModLog.Info($"Loaded the {file} model ({mesh.vertexCount} vertices, {tex.width}px texture, shader '{shader.name}').");
        float pitch = file switch { "spring" => 55f, "pouch" => 30f, _ => 0f };
        return new Model { Mesh = mesh, Material = mat, Vertices = vertices, Uvs = uvs, Triangles = triangles, Pitch = pitch };
    }

    private static Shader? Shader()
    {
        if (_shader != null || _shaderSearched) return _shader;
        _shaderSearched = true;
        foreach (var name in new[] { "UI/Default", "Sprites/Default" })
        {
            var sh = UnityEngine.Shader.Find(name);
            if (sh != null) return _shader = sh;
        }

        ModLog.WarnOnce("model-shader", "No shader found for the trinket models; orbs are used instead.");
        return null;
    }

    private static (Mesh Mesh, Vector3[] Vertices, Vector2[] Uvs, int[] Triangles) BuildMesh(string text, string name)
    {
        var pos = new List<Vector3>();
        var uv = new List<Vector2>();
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        var index = new Dictionary<(int, int), int>();
        var inv = CultureInfo.InvariantCulture;
        foreach (var raw in text.Split('\n'))
        {
            var p = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) continue;
            if (p[0] == "v" && p.Length >= 4)
                pos.Add(new Vector3(-float.Parse(p[1], inv), float.Parse(p[2], inv), float.Parse(p[3], inv)));
            else if (p[0] == "vt" && p.Length >= 3)
                uv.Add(new Vector2(float.Parse(p[1], inv), float.Parse(p[2], inv)));
            else if (p[0] == "f" && p.Length >= 4)
            {
                var face = new int[p.Length - 1];
                for (int i = 1; i < p.Length; i++)
                {
                    var c = p[i].Split('/');
                    int vi = int.Parse(c[0], inv) - 1;
                    int ti = c.Length > 1 && c[1].Length > 0 ? int.Parse(c[1], inv) - 1 : -1;
                    if (!index.TryGetValue((vi, ti), out int at))
                    {
                        at = verts.Count;
                        index[(vi, ti)] = at;
                        verts.Add(pos[vi]);
                        uvs.Add(ti >= 0 ? uv[ti] : Vector2.zero);
                    }

                    face[i - 1] = at;
                }

                // fan, with the winding reversed for the mirrored x
                for (int i = 1; i + 1 < face.Length; i++)
                {
                    tris.Add(face[0]);
                    tris.Add(face[i + 1]);
                    tris.Add(face[i]);
                }
            }
        }

        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (var v in verts)
        {
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }

        var centre = (min + max) * 0.5f;
        var size = max - min;
        float scale = 1f / Mathf.Max(0.0001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
        var colors = new Color[verts.Count];
        var finalVerts = new Vector3[verts.Count];
        for (int i = 0; i < verts.Count; i++)
        {
            finalVerts[i] = (verts[i] - centre) * scale;
            colors[i] = Color.white; // the UI shader multiplies by vertex colour
        }

        var mesh = new Mesh { name = "SpellBrigadeTrinkets." + name };
        mesh.hideFlags = HideFlags.HideAndDontSave;
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = finalVerts;
        mesh.uv = uvs.ToArray();
        mesh.colors = colors;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateBounds();
        return (mesh, finalVerts, uvs.ToArray(), tris.ToArray());
    }
}
