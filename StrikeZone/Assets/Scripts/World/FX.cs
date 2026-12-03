using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Пулы визуальных эффектов: трассеры, искры, кровь, дырки, вспышки.</summary>
public class FX : MonoBehaviour
{
    public static FX I;

    class Bit { public Transform t; public MeshRenderer r; public Vector3 v; public float life, max, size; public bool grav, on; }
    class Ballx { public Transform t; public Material m; public Color c; public float life, max, size; }
    class Flash { public Light l; public float life, max, inten; }

    readonly List<Bit> bits = new List<Bit>();
    readonly List<Ballx> balls = new List<Ballx>();
    readonly List<Flash> flashes = new List<Flash>();
    LineRenderer[] tracers;
    float[] tracerT;
    int tracerIdx;
    Transform[] decals;
    int decalIdx;
    Material decalMat, tracerMat;
    readonly Dictionary<string, Material> bitMats = new Dictionary<string, Material>();
    Transform poolRoot;

    void Awake()
    {
        I = this;
        poolRoot = new GameObject("FX").transform;
        DontDestroyOnLoad(poolRoot.gameObject);
        tracerMat = Mats.Additive(new Color(1f, 0.85f, 0.5f, 0.7f));
        tracers = new LineRenderer[32];
        tracerT = new float[32];
        for (int i = 0; i < tracers.Length; i++)
        {
            var go = new GameObject("tracer");
            go.transform.SetParent(poolRoot);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = tracerMat;
            lr.positionCount = 2;
            lr.startWidth = 0.025f; lr.endWidth = 0.01f;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            tracers[i] = lr;
        }
        decalMat = Mats.Alpha(new Color(0.5f, 0.5f, 0.5f, 1f), Tex.Hole());
        decals = new Transform[160];
        var quad = MeshUtil.Prim(PrimitiveType.Quad);
        for (int i = 0; i < decals.Length; i++)
        {
            var go = new GameObject("decal");
            go.transform.SetParent(poolRoot);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = decalMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            decals[i] = go.transform;
        }
        var cube = MeshUtil.Box(Vector3.one);
        for (int i = 0; i < 400; i++)
        {
            var go = new GameObject("bit");
            go.transform.SetParent(poolRoot);
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            bits.Add(new Bit { t = go.transform, r = r });
        }
    }

    Material BitMat(Color c, bool additive)
    {
        string k = c.ToString() + additive;
        if (!bitMats.TryGetValue(k, out var m))
        {
            m = additive ? Mats.Additive(c) : Mats.Unlit(c);
            bitMats[k] = m;
        }
        return m;
    }

    public static void Tracer(Vector3 a, Vector3 b)
    {
        if (!I) return;
        int i = I.tracerIdx++ % I.tracers.Length;
        var lr = I.tracers[i];
        // трассер — короткий отрезок, а не вся линия
        Vector3 d = b - a;
        float len = d.magnitude;
        Vector3 s = a + d * Random.Range(0.05f, 0.3f);
        Vector3 e = s + d.normalized * Mathf.Min(len * 0.6f, 8f);
        if ((e - a).magnitude > len) e = b;
        lr.SetPosition(0, s);
        lr.SetPosition(1, e);
        lr.enabled = true;
        I.tracerT[i] = 0.05f;
    }

    public static void Decal(Vector3 p, Vector3 n, float size = 0.13f)
    {
        if (!I) return;
        var t = I.decals[I.decalIdx++ % I.decals.Length];
        t.gameObject.SetActive(true);
        t.position = p + n * 0.012f;
        t.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0, 0, Random.Range(0, 360));
        t.localScale = Vector3.one * size * Random.Range(0.85f, 1.15f);
    }

    public static void Impact(Vector3 p, Vector3 n)
    {
        Decal(p, n);
        Burst(p + n * 0.03f, new Color(1f, 0.8f, 0.4f), 4, 5f, 0.025f, 0.25f, true, true, n);
        Burst(p + n * 0.05f, new Color(0.55f, 0.52f, 0.48f), 5, 1.6f, 0.07f, 0.5f, false, false, n);
    }

    public static void Blood(Vector3 p, Vector3 dir)
    {
        Burst(p, new Color(0.6f, 0.05f, 0.04f), 9, 2.6f, 0.05f, 0.5f, true, false, dir);
    }

    public static void Burst(Vector3 p, Color c, int n, float speed, float size, float life, bool grav, bool additive, Vector3 bias = default)
    {
        if (!I) return;
        var mat = I.BitMat(c, additive);
        for (int k = 0; k < n; k++)
        {
            Bit b = null;
            foreach (var x in I.bits) if (!x.on) { b = x; break; }
            if (b == null) return;
            b.on = true;
            b.t.gameObject.SetActive(true);
            b.r.sharedMaterial = mat;
            b.t.position = p;
            b.t.rotation = Random.rotation;
            b.size = size * Random.Range(0.6f, 1.4f);
            b.t.localScale = Vector3.one * b.size;
            b.v = (Random.insideUnitSphere + bias * 0.8f).normalized * speed * Random.Range(0.4f, 1.1f);
            if (!grav) b.v += Vector3.up * 0.4f;
            b.life = b.max = life * Random.Range(0.6f, 1.2f);
            b.grav = grav;
        }
    }

    public static void Ball(Vector3 p, Color c, float size, float life)
    {
        if (!I) return;
        var go = new GameObject("ball");
        go.transform.position = p;
        go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Prim(PrimitiveType.Sphere);
        var r = go.AddComponent<MeshRenderer>();
        var m = Mats.Additive(c, Tex.Soft(), false);
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        I.balls.Add(new Ballx { t = go.transform, m = m, c = c, life = life, max = life, size = size });
    }

    public static void LightFlash(Vector3 p, Color c, float intensity, float range, float life)
    {
        if (!I) return;
        var go = new GameObject("flashLight");
        go.transform.position = p + Vector3.up * 0.5f;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;
        l.intensity = intensity;
        I.flashes.Add(new Flash { l = l, life = life, max = life, inten = intensity });
    }

    public static void ClearAll()
    {
        if (!I) return;
        foreach (var d in I.decals) d.gameObject.SetActive(false);
        foreach (var b in I.bits) { b.on = false; b.t.gameObject.SetActive(false); }
        foreach (var b in I.balls) if (b.t) Destroy(b.t.gameObject);
        I.balls.Clear();
        foreach (var f in I.flashes) if (f.l) Destroy(f.l.gameObject);
        I.flashes.Clear();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = 0; i < tracers.Length; i++)
        {
            if (!tracers[i].enabled) continue;
            tracerT[i] -= dt;
            if (tracerT[i] <= 0) tracers[i].enabled = false;
        }
        foreach (var b in bits)
        {
            if (!b.on) continue;
            b.life -= dt;
            if (b.life <= 0) { b.on = false; b.t.gameObject.SetActive(false); continue; }
            if (b.grav) b.v += Physics.gravity * dt;
            else b.v *= Mathf.Exp(-dt * 2f);
            b.t.position += b.v * dt;
            if (b.t.position.y < -4.4f) b.v.y = Mathf.Abs(b.v.y) * 0.2f;
            b.t.localScale = Vector3.one * b.size * (b.grav ? b.life / b.max : 1f + (1 - b.life / b.max) * 1.5f);
        }
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            var b = balls[i];
            b.life -= dt;
            if (b.life <= 0) { Destroy(b.t.gameObject); balls.RemoveAt(i); continue; }
            float k = 1 - b.life / b.max;
            b.t.localScale = Vector3.one * b.size * (0.3f + k);
            var c = b.c; c.a = (1 - k);
            b.m.SetColor("_TintColor", c);
        }
        for (int i = flashes.Count - 1; i >= 0; i--)
        {
            var f = flashes[i];
            f.life -= dt;
            if (f.life <= 0) { Destroy(f.l.gameObject); flashes.RemoveAt(i); continue; }
            f.l.intensity = f.inten * (f.life / f.max);
        }
    }
}
