using System.Collections.Generic;
using UnityEngine;

/// <summary>Процедурные меши.</summary>
public static class MeshUtil
{
    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
    static readonly Dictionary<PrimitiveType, Mesh> prims = new Dictionary<PrimitiveType, Mesh>();

    static readonly Vector3[] N = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
    static readonly Vector3[] A = { Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right, Vector3.up };
    static readonly Vector3[] B = { Vector3.forward, Vector3.up, Vector3.right, Vector3.forward, Vector3.up, Vector3.right };

    static float Ext(Vector3 axis, Vector3 h) => Mathf.Abs(axis.x) * h.x + Mathf.Abs(axis.y) * h.y + Mathf.Abs(axis.z) * h.z;

    /// <summary>Бокс с UV в мировых единицах (tile = метров на повтор текстуры; 0 = одна текстура на грань).</summary>
    public static Mesh Box(Vector3 s, float tile = 0f)
    {
        string key = s.x.ToString("F3") + "_" + s.y.ToString("F3") + "_" + s.z.ToString("F3") + "_" + tile.ToString("F2");
        if (cache.TryGetValue(key, out var m)) return m;
        var v = new List<Vector3>(24); var nr = new List<Vector3>(24); var uv = new List<Vector2>(24); var tr = new List<int>(36);
        Vector3 h = s * 0.5f;
        for (int f = 0; f < 6; f++)
        {
            Vector3 n = N[f], a = A[f], b = B[f];
            float hn = Ext(n, h), ha = Ext(a, h), hb = Ext(b, h);
            Vector3 c = n * hn;
            int bi = v.Count;
            Vector3[] ps = { c - a * ha - b * hb, c - a * ha + b * hb, c + a * ha + b * hb, c + a * ha - b * hb };
            foreach (var p in ps)
            {
                v.Add(p); nr.Add(n);
                Vector2 u; Vector2 dims;
                if (Mathf.Abs(n.x) > 0.5f) { u = new Vector2(p.z + h.z, p.y + h.y); dims = new Vector2(s.z, s.y); }
                else if (Mathf.Abs(n.y) > 0.5f) { u = new Vector2(p.x + h.x, p.z + h.z); dims = new Vector2(s.x, s.z); }
                else { u = new Vector2(p.x + h.x, p.y + h.y); dims = new Vector2(s.x, s.y); }
                if (tile > 0) u /= tile;
                else u = new Vector2(dims.x > 0 ? u.x / dims.x : 0, dims.y > 0 ? u.y / dims.y : 0);
                uv.Add(u);
            }
            tr.Add(bi); tr.Add(bi + 2); tr.Add(bi + 1);
            tr.Add(bi); tr.Add(bi + 3); tr.Add(bi + 2);
        }
        m = new Mesh { name = "box" + key };
        m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetTriangles(tr, 0);
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }

    public static Mesh Prim(PrimitiveType t)
    {
        if (prims.TryGetValue(t, out var m)) return m;
        var go = GameObject.CreatePrimitive(t);
        m = go.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(go);
        prims[t] = m;
        return m;
    }

    /// <summary>Создать объект-бокс (без коллайдера) как ребёнка.</summary>
    public static Transform Part(Transform parent, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool shadows = true)
    {
        var go = new GameObject("p");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.AddComponent<MeshFilter>().sharedMesh = Box(size);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    public static Transform PrimPart(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = new GameObject("pp");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = Prim(t);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    /// <summary>Бокс-"конечность" между двумя точками.</summary>
    public static Transform Limb(Transform parent, Vector3 a, Vector3 b, float thick, Material mat)
    {
        var d = b - a;
        var t = Part(parent, (a + b) * 0.5f, new Vector3(thick, thick, d.magnitude), mat);
        t.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        return t;
    }
}

/// <summary>Процедурные текстуры (серые, тонируются цветом материала).</summary>
public static class Tex
{
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    static Texture2D Make(string key, int size, System.Func<int, int, Color> f, bool repeat = true)
    {
        if (cache.TryGetValue(key, out var t)) return t;
        t = new Texture2D(size, size, TextureFormat.RGBA32, true);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = f(x, y);
        t.SetPixels(px);
        t.Apply(true);
        t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.anisoLevel = 4;
        cache[key] = t;
        return t;
    }

    static float Hash(int x, int y) { unchecked { int h = x * 374761393 + y * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
    static float P(float x, float y) => Mathf.PerlinNoise(x, y);
    static Color G(float v) { v = Mathf.Clamp01(v); return new Color(v, v, v, 1); }

    public static Texture2D Concrete() => Make("concrete", 256, (x, y) =>
        G(0.82f + (P(x * 0.04f, y * 0.04f) - 0.5f) * 0.18f + (P(x * 0.2f + 50, y * 0.2f) - 0.5f) * 0.1f + (Hash(x, y) - 0.5f) * 0.07f
          - ((x % 128 < 2 || y % 128 < 2) ? 0.12f : 0)));

    public static Texture2D Ground() => Make("ground", 256, (x, y) =>
        G(0.85f + (P(x * 0.03f, y * 0.03f) - 0.5f) * 0.25f + (P(x * 0.15f + 9, y * 0.15f) - 0.5f) * 0.12f + (Hash(x, y) - 0.5f) * 0.1f));

    public static Texture2D Asphalt() => Make("asphalt", 256, (x, y) =>
        G(0.8f + (P(x * 0.05f, y * 0.05f) - 0.5f) * 0.15f + (Hash(x, y) - 0.5f) * 0.22f
          + ((y % 128 > 60 && y % 128 < 68 && (x / 32) % 2 == 0 && x % 256 > 100 && x % 256 < 156) ? 0.0f : 0)));

    public static Texture2D Tiles() => Make("tiles", 128, (x, y) =>
        G((x % 32 < 2 || y % 32 < 2) ? 0.55f : 0.92f + (Hash(x / 32, y / 32) - 0.5f) * 0.12f + (Hash(x, y) - 0.5f) * 0.04f));

    public static Texture2D Brick() => Make("brick", 128, (x, y) =>
    {
        int row = y / 16; int off = (row % 2) * 16;
        bool mortar = y % 16 < 2 || (x + off) % 32 < 2;
        return G(mortar ? 0.6f : 0.88f + (Hash((x + off) / 32, row) - 0.5f) * 0.2f + (Hash(x, y) - 0.5f) * 0.06f);
    });

    public static Texture2D Planks() => Make("planks", 128, (x, y) =>
    {
        bool frame = x < 10 || x > 117 || y < 10 || y > 117;
        bool diag = Mathf.Abs(x - y) < 7 && !frame;
        float grain = (P(x * 0.03f, y * 0.4f) - 0.5f) * 0.25f;
        bool gap = !frame && !diag && (y % 27 < 2);
        float v = frame || diag ? 0.95f + grain * 0.5f : 0.78f + grain;
        if (gap) v = 0.45f;
        if ((x == 10 || x == 117 || y == 10 || y == 117)) v = 0.5f;
        return G(v + (Hash(x, y) - 0.5f) * 0.05f);
    });

    public static Texture2D Metal() => Make("metal", 128, (x, y) =>
    {
        float ridge = Mathf.Sin(x / 128f * Mathf.PI * 2 * 8);
        float v = 0.8f + ridge * 0.12f + (P(x * 0.05f, y * 0.05f) - 0.5f) * 0.15f + (Hash(x, y) - 0.5f) * 0.05f;
        if (P(x * 0.08f + 20, y * 0.08f) > 0.72f) v -= 0.15f; // ржавчина
        return G(v);
    });

    public static Texture2D Soft() => Make("soft", 64, (x, y) =>
    {
        float dx = (x - 31.5f) / 32f, dy = (y - 31.5f) / 32f;
        float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy));
        a = a * a;
        return new Color(1, 1, 1, a);
    }, false);

    public static Texture2D Hole() => Make("hole", 32, (x, y) =>
    {
        float dx = (x - 15.5f) / 16f, dy = (y - 15.5f) / 16f;
        float d = Mathf.Sqrt(dx * dx + dy * dy);
        float a = d < 0.35f ? 1f : Mathf.Clamp01(1 - (d - 0.35f) / 0.6f) * 0.7f;
        float c = d < 0.3f ? 0.02f : 0.15f;
        return new Color(c, c, c, a);
    }, false);

    public static Texture2D Solid(Color c) => Make("solid" + c, 4, (x, y) => c, false);

    /// <summary>Чёрная маска прицела с прозрачным кругом.</summary>
    public static Texture2D Scope() => Make("scope", 512, (x, y) =>
    {
        float dx = (x - 255.5f) / 256f, dy = (y - 255.5f) / 256f;
        float d = Mathf.Sqrt(dx * dx + dy * dy);
        float a = Mathf.Clamp01((d - 0.96f) / 0.03f);
        return new Color(0, 0, 0, a);
    }, false);

    public static Texture2D Arrow() => Make("arrow", 32, (x, y) =>
    {
        float fx = (x - 15.5f) / 16f, fy = (y - 15.5f) / 16f; // fy>0 = верх
        bool inside = fy < 0.9f && fy > -0.7f && Mathf.Abs(fx) < (0.9f - fy) * 0.5f;
        return new Color(1, 1, 1, inside ? 1 : 0);
    }, false);

    public static Texture2D Circle() => Make("circle", 32, (x, y) =>
    {
        float dx = (x - 15.5f) / 16f, dy = (y - 15.5f) / 16f;
        float d = Mathf.Sqrt(dx * dx + dy * dy);
        return new Color(1, 1, 1, Mathf.Clamp01((0.95f - d) * 12f));
    }, false);
}

/// <summary>Материалы. Базовые лежат в Resources/Mats (чтобы шейдеры попали в билд).</summary>
public static class Mats
{
    static Material std, unlit, add, alpha, sky;
    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    public static void Init()
    {
        std = Load("Std", "Standard");
        unlit = Load("Unlit", "Unlit/Color");
        add = Load("Additive", "Legacy Shaders/Particles/Additive");
        alpha = Load("Alpha", "Legacy Shaders/Particles/Alpha Blended");
        sky = Load("Sky", "Skybox/Procedural");
    }

    static Material Load(string res, string shader)
    {
        var m = Resources.Load<Material>("Mats/" + res);
        if (m == null) m = new Material(Shader.Find(shader));
        return m;
    }

    public static Material Std(Color c, Texture tex = null, float gloss = 0.12f, float metal = 0f)
    {
        string key = "s" + c + (tex ? tex.name + tex.GetInstanceID() : "") + gloss + metal;
        if (cache.TryGetValue(key, out var m)) return m;
        m = new Material(std) { color = c, enableInstancing = true };
        if (tex) m.mainTexture = tex;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metal);
        cache[key] = m;
        return m;
    }

    public static Material Unlit(Color c)
    {
        string key = "u" + c;
        if (cache.TryGetValue(key, out var m)) return m;
        m = new Material(unlit) { color = c };
        cache[key] = m;
        return m;
    }

    public static Material Additive(Color c, Texture tex = null, bool shared = true)
    {
        string key = "a" + c + (tex ? tex.GetInstanceID().ToString() : "");
        if (shared && cache.TryGetValue(key, out var m)) return m;
        m = new Material(add);
        m.SetColor("_TintColor", c);
        if (tex) m.mainTexture = tex;
        if (shared) cache[key] = m;
        return m;
    }

    public static Material Alpha(Color c, Texture tex = null, bool shared = true)
    {
        string key = "b" + c + (tex ? tex.GetInstanceID().ToString() : "");
        if (shared && cache.TryGetValue(key, out var m)) return m;
        m = new Material(alpha);
        m.SetColor("_TintColor", c);
        if (tex) m.mainTexture = tex;
        if (shared) cache[key] = m;
        return m;
    }

    public static Material Sky() => new Material(sky);
}
