using System.Collections.Generic;
using UnityEngine;

public class Grenade : MonoBehaviour
{
    public static readonly List<Grenade> All = new List<Grenade>();
    static PhysicsMaterial bouncy;

    public NadeKind kind;
    public Character owner;
    float t, fuse, bounceCD;
    bool done;
    Rigidbody rb;

    public static void Spawn(NadeKind k, Vector3 pos, Vector3 vel, Character owner)
    {
        var go = GunModel.Build(WeaponDB.NadeDef(k), Layers.Grenade);
        go.name = "nade_" + k;
        go.transform.position = pos;
        if (bouncy == null) bouncy = new PhysicsMaterial("bouncy") { bounciness = 0.45f, dynamicFriction = 0.6f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
        var col = go.AddComponent<SphereCollider>();
        col.radius = 0.08f;
        col.center = new Vector3(0, 0.05f, 0);
        col.sharedMaterial = bouncy;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.6f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = vel;
        rb.angularVelocity = Random.insideUnitSphere * 12f;
        var g = go.AddComponent<Grenade>();
        g.kind = k; g.owner = owner; g.rb = rb;
        g.fuse = k == NadeKind.HE ? 1.6f : k == NadeKind.Flash ? 1.4f : k == NadeKind.Smoke ? 3f : 2.5f;
        All.Add(g);
    }

    void OnDestroy() => All.Remove(this);

    void Update()
    {
        if (done) return;
        t += Time.deltaTime;
        bounceCD -= Time.deltaTime;
        if (kind == NadeKind.Smoke && t > 1.2f && rb.linearVelocity.magnitude < 0.6f) Detonate();
        else if (t >= fuse) Detonate();
        else if (transform.position.y < -20) Destroy(gameObject);
    }

    void OnCollisionEnter(Collision c)
    {
        if (done) return;
        if (bounceCD <= 0 && c.relativeVelocity.magnitude > 1.5f) { Sfx.Play("bounce", transform.position, 0.5f); bounceCD = 0.1f; }
        if (kind == NadeKind.Molotov && c.contactCount > 0 && c.GetContact(0).normal.y > 0.6f) Detonate();
    }

    void Detonate()
    {
        done = true;
        Vector3 p = transform.position;
        switch (kind)
        {
            case NadeKind.HE: Effects.Explosion(p, owner); break;
            case NadeKind.Flash: Effects.Flashbang(p, owner); break;
            case NadeKind.Smoke: SmokeCloud.Spawn(p); break;
            case NadeKind.Molotov: FireArea.Spawn(p, owner); break;
        }
        Destroy(gameObject);
    }
}

public static class Effects
{
    public static void Explosion(Vector3 p, Character owner)
    {
        Sfx.Play("explode", p, 1.3f, 0.05f, 140f);
        FX.Burst(p, new Color(1f, 0.6f, 0.2f), 26, 9f, 0.12f, 0.6f, true, true);
        FX.Burst(p, new Color(0.25f, 0.23f, 0.2f), 18, 4f, 0.25f, 1.4f, false, false);
        FX.Ball(p, new Color(1f, 0.6f, 0.25f, 1f), 5.5f, 0.35f);
        FX.LightFlash(p, new Color(1f, 0.65f, 0.3f), 8f, 14f, 0.25f);
        var he = WeaponDB.Get("he");
        var gm = GameManager.I;
        foreach (var c in gm.chars)
        {
            if (!c.alive) continue;
            if (owner != null && c != owner && c.team == owner.team) continue;
            float d = Vector3.Distance(p, c.Chest);
            if (d > 8f) continue;
            if (Physics.Linecast(p + Vector3.up * 0.25f, c.Chest, Layers.WorldMask, QueryTriggerInteraction.Ignore) &&
                Physics.Linecast(p + Vector3.up * 0.25f, c.Head, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
            float dmg = he.damage * Mathf.Pow(1f - d / 8f, 1.3f);
            if (c == owner) dmg *= 0.5f;
            c.TakeDamage(dmg, he.armorPen, HitPart.Body, owner, he, (c.Chest - p).normalized);
        }
        if (gm.ViewChar != null)
        {
            float vd = Vector3.Distance(gm.ViewChar.EyePos, p);
            gm.shake = Mathf.Max(gm.shake, Mathf.Clamp01(1f - vd / 25f) * 1.4f);
        }
        // разбросать огонь в стороны? нет. Дым тушить? нет.
        FX.Decal(p + Vector3.up * 0.05f, Vector3.up, 1.6f);
    }

    public static void Flashbang(Vector3 p, Character owner)
    {
        Sfx.Play("flashbang", p, 1.2f, 0.03f, 120f);
        FX.Ball(p, new Color(1f, 1f, 1f, 1f), 3f, 0.15f);
        FX.LightFlash(p, Color.white, 12f, 25f, 0.2f);
        foreach (var c in GameManager.I.chars)
        {
            if (!c.alive) continue;
            Vector3 eye = c.EyePos;
            float d = Vector3.Distance(p, eye);
            if (d > 30f) continue;
            if (Physics.Linecast(p, eye, Layers.SightMask, QueryTriggerInteraction.Collide)) continue;
            Vector3 look = Quaternion.Euler(-c.pitch, c.yaw, 0) * Vector3.forward;
            float dot = Vector3.Dot(look, (p - eye).normalized);
            float f = Mathf.Clamp01((dot + 0.4f) / 1.4f);
            float dur = (0.35f + 3.9f * f * f) * (1f - d / 30f);
            if (d < 4f) dur = Mathf.Max(dur, 1.6f);
            c.Flash(dur);
        }
    }
}

public class SmokeCloud : MonoBehaviour
{
    public static readonly List<SmokeCloud> All = new List<SmokeCloud>();
    const float Life = 15f;
    float t;
    Material mat;
    SphereCollider col;
    readonly List<Transform> puffs = new List<Transform>();
    readonly List<Vector3> targets = new List<Vector3>();

    public static void Spawn(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out var h, 3f, Layers.WorldMask)) p = h.point;
        var go = new GameObject("smoke");
        go.transform.position = p;
        go.AddComponent<SmokeCloud>();
        Sfx.Play("smoke", p, 0.8f, 0.05f, 50f);
    }

    void Start()
    {
        All.Add(this);
        gameObject.layer = Layers.Smoke;
        col = gameObject.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.center = new Vector3(0, 1.6f, 0);
        col.radius = 0.1f;
        mat = Mats.Alpha(new Color(0.62f, 0.64f, 0.66f, 0.95f), Tex.Soft(), false);
        var mesh = MeshUtil.Prim(PrimitiveType.Sphere);
        for (int i = 0; i < 34; i++)
        {
            var q = new GameObject("puff");
            q.layer = Layers.Smoke;
            q.transform.SetParent(transform, false);
            q.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Vector2 c2 = Random.insideUnitCircle * 3.3f;
            targets.Add(new Vector3(c2.x, Random.Range(0.4f, 3.2f), c2.y));
            q.transform.localScale = Vector3.one * 0.2f;
            puffs.Add(q.transform);
        }
    }

    void OnDestroy() => All.Remove(this);

    void Update()
    {
        t += Time.deltaTime;
        float grow = Mathf.Clamp01(t / 1.6f);
        float fade = Mathf.Clamp01((Life + 2f - t) / 2f);
        col.radius = Mathf.Lerp(0.5f, 4.2f, grow) * (fade > 0.4f ? 1 : fade / 0.4f);
        for (int i = 0; i < puffs.Count; i++)
        {
            var p = puffs[i];
            p.localPosition = Vector3.Lerp(Vector3.up * 0.3f, targets[i], grow) + new Vector3(Mathf.Sin(t * 0.3f + i), 0, Mathf.Cos(t * 0.25f + i)) * 0.25f;
            p.localScale = Vector3.one * (2.6f + (i % 4) * 0.35f) * Mathf.Lerp(0.2f, 1f, grow);
        }
        mat.SetColor("_TintColor", new Color(0.62f, 0.64f, 0.66f, 0.95f * fade));
        if (t > Life + 2f) Destroy(gameObject);
    }
}

public class FireArea : MonoBehaviour
{
    public static readonly List<FireArea> All = new List<FireArea>();
    public float radius = 3.2f;
    const float Life = 7f;
    Character owner;
    float t, tick;
    Light lt;
    AudioSource snd;
    readonly List<Transform> flames = new List<Transform>();

    public static void Spawn(Vector3 p, Character owner)
    {
        if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 6f, Layers.WorldMask)) p = h.point;
        foreach (var s in SmokeCloud.All)
            if (s && Vector3.Distance(s.transform.position, p) < 4.5f) { Sfx.Play("smoke", p, 0.5f); return; }
        var go = new GameObject("fire");
        go.transform.position = p;
        var f = go.AddComponent<FireArea>();
        f.owner = owner;
        Sfx.Play("glass", p, 1f, 0.05f, 60f);
    }

    void Start()
    {
        All.Add(this);
        var matA = Mats.Additive(new Color(1f, 0.45f, 0.1f, 0.8f), Tex.Soft());
        var matB = Mats.Additive(new Color(1f, 0.75f, 0.25f, 0.8f), Tex.Soft());
        var mesh = MeshUtil.Prim(PrimitiveType.Sphere);
        for (int i = 0; i < 22; i++)
        {
            var q = new GameObject("flame");
            q.transform.SetParent(transform, false);
            Vector2 c2 = Random.insideUnitCircle * radius * 0.9f;
            q.transform.localPosition = new Vector3(c2.x, 0.3f, c2.y);
            q.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = i % 3 == 0 ? matB : matA;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flames.Add(q.transform);
        }
        // обугленное пятно
        FX.Decal(transform.position + Vector3.up * 0.03f, Vector3.up, radius * 2.2f);
        var lg = new GameObject("fireLight");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = Vector3.up * 1.2f;
        lt = lg.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1f, 0.55f, 0.2f);
        lt.range = 9f;
        snd = gameObject.AddComponent<AudioSource>();
        snd.clip = Sfx.Clip("fire");
        snd.loop = true;
        snd.spatialBlend = 1f;
        snd.maxDistance = 40f;
        snd.rolloffMode = AudioRolloffMode.Linear;
        snd.volume = 0.7f * Sfx.volume;
        snd.Play();
    }

    void OnDestroy() => All.Remove(this);

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        float life = Mathf.Clamp01((Life - t) / 1f);
        for (int i = 0; i < flames.Count; i++)
        {
            var f = flames[i];
            float s = (0.6f + Mathf.PerlinNoise(t * 4f, i * 3.3f) * 1.1f) * life;
            f.localScale = new Vector3(s * 0.8f, s * 1.6f, s * 0.8f);
            var lp = f.localPosition; lp.y = s * 0.6f; f.localPosition = lp;
        }
        lt.intensity = (2.2f + Mathf.PerlinNoise(t * 8f, 0) * 1.5f) * life;
        foreach (var s in SmokeCloud.All)
            if (s && Vector3.Distance(s.transform.position, transform.position) < 4.5f) t = Mathf.Max(t, Life - 0.5f);
        tick -= dt;
        if (tick <= 0)
        {
            tick = 0.25f;
            var def = WeaponDB.Get("molotov");
            foreach (var c in GameManager.I.chars)
            {
                if (!c.alive) continue;
                if (owner != null && c != owner && c.team == owner.team) continue;
                if (U.HDist(c.Pos, transform.position) < radius && Mathf.Abs(c.Pos.y - transform.position.y) < 1.5f)
                    c.TakeDamage(def.damage * (c == owner ? 0.5f : 1f), 1f, HitPart.Body, owner, def, Vector3.down);
            }
        }
        if (t > Life) Destroy(gameObject);
    }
}
