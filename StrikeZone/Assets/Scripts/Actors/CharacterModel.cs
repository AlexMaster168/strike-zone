using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public enum HitPart { Head, Body, Legs }

public class Hitbox : MonoBehaviour
{
    public Character owner;
    public HitPart part;
}

/// <summary>Человечек из боксов + хитбоксы + процедурная анимация.</summary>
public class CharacterModel : MonoBehaviour
{
    static readonly Color[] Skins = { new Color(0.88f, 0.7f, 0.56f), new Color(0.78f, 0.56f, 0.4f), new Color(0.55f, 0.37f, 0.25f), new Color(0.93f, 0.78f, 0.65f) };

    Character ch;
    Transform root, hips, legL, legR, spine, head, armR, armL, gunHolder;
    GameObject vest, helmetGo, capGo, heavyGo, gun, flash;
    public Transform muzzle;
    float walkPhase, deathT, flashT;
    bool dead, fpHidden;
    readonly List<Collider> hitboxes = new List<Collider>();
    WeaponDef curDef;

    public static CharacterModel Build(Character c)
    {
        var m = c.gameObject.AddComponent<CharacterModel>();
        m.Make(c);
        return m;
    }

    void Make(Character c)
    {
        ch = c;
        bool blue = c.team == Team.Blue;
        var uni = Mats.Std(blue ? new Color(0.22f, 0.3f, 0.42f) : new Color(0.5f, 0.42f, 0.28f), null, 0.1f);
        var pants = Mats.Std(blue ? new Color(0.16f, 0.2f, 0.28f) : new Color(0.36f, 0.3f, 0.2f), null, 0.1f);
        var vestM = Mats.Std(blue ? new Color(0.12f, 0.15f, 0.2f) : new Color(0.3f, 0.32f, 0.18f), null, 0.2f);
        var helm = Mats.Std(blue ? new Color(0.14f, 0.17f, 0.22f) : new Color(0.33f, 0.35f, 0.2f), null, 0.35f);
        var band = Mats.Std(blue ? new Color(0.2f, 0.45f, 1f) : new Color(1f, 0.3f, 0.15f), null, 0.2f);
        var skin = Mats.Std(Skins[Random.Range(0, Skins.Length)], null, 0.15f);
        var boots = Mats.Std(new Color(0.1f, 0.09f, 0.08f));
        var black = Mats.Std(new Color(0.05f, 0.05f, 0.06f), null, 0.6f);
        var skinDef = c.isPlayer ? Profile.CharSkin : null;
        Material glowM = null;
        if (skinDef != null)
        {
            uni = Mats.Std(skinDef.a, null, skinDef.gloss, skinDef.metal);
            pants = Mats.Std(skinDef.a * 0.8f, null, skinDef.gloss, skinDef.metal);
            var accent = skinDef.glow ? Mats.Unlit(skinDef.b) : Mats.Std(skinDef.b, null, skinDef.gloss, skinDef.metal);
            vestM = accent; helm = accent;
            if (skinDef.glow) { glowM = accent; vestM = Mats.Std(skinDef.a * 1.4f, null, 0.5f); helm = vestM; }
        }

        root = new GameObject("Model").transform;
        root.SetParent(transform, false);
        hips = Node("Hips", root, new Vector3(0, 0.9f, 0));

        legL = Node("LegL", hips, new Vector3(-0.12f, 0, 0));
        MeshUtil.Part(legL, new Vector3(0, -0.42f, 0), new Vector3(0.18f, 0.84f, 0.22f), pants);
        MeshUtil.Part(legL, new Vector3(0, -0.85f, 0.03f), new Vector3(0.2f, 0.1f, 0.3f), boots);
        legR = Node("LegR", hips, new Vector3(0.12f, 0, 0));
        MeshUtil.Part(legR, new Vector3(0, -0.42f, 0), new Vector3(0.18f, 0.84f, 0.22f), pants);
        MeshUtil.Part(legR, new Vector3(0, -0.85f, 0.03f), new Vector3(0.2f, 0.1f, 0.3f), boots);

        spine = Node("Spine", hips, Vector3.zero);
        MeshUtil.Part(spine, new Vector3(0, 0.31f, 0), new Vector3(0.46f, 0.62f, 0.27f), uni);
        vest = MeshUtil.Part(spine, new Vector3(0, 0.35f, 0), new Vector3(0.52f, 0.46f, 0.34f), vestM).gameObject;
        MeshUtil.Part(vest.transform, new Vector3(0, -0.05f, 0.175f), new Vector3(0.36f, 0.14f, 0.04f), vestM);
        if (glowM != null)
        {
            MeshUtil.Part(spine, new Vector3(0, 0.35f, 0.137f), new Vector3(0.05f, 0.5f, 0.01f), glowM);
            MeshUtil.Part(spine, new Vector3(0, 0.12f, 0.137f), new Vector3(0.44f, 0.03f, 0.01f), glowM);
        }
        heavyGo = new GameObject("heavy");
        heavyGo.transform.SetParent(spine, false);
        var hm = Mats.Std(new Color(0.18f, 0.19f, 0.2f), null, 0.45f, 0.3f);
        MeshUtil.Part(heavyGo.transform, new Vector3(0, 0.33f, 0.02f), new Vector3(0.6f, 0.58f, 0.42f), hm);
        MeshUtil.Part(heavyGo.transform, new Vector3(-0.33f, 0.56f, 0), new Vector3(0.22f, 0.14f, 0.3f), hm);
        MeshUtil.Part(heavyGo.transform, new Vector3(0.33f, 0.56f, 0), new Vector3(0.22f, 0.14f, 0.3f), hm);
        MeshUtil.Part(heavyGo.transform, new Vector3(0, 0.38f, 0.235f), new Vector3(0.3f, 0.06f, 0.01f), Mats.Unlit(new Color(2f, 0.6f, 0.1f)));
        // повязка команды на плечо
        MeshUtil.Part(spine, new Vector3(-0.29f, 0.5f, 0), new Vector3(0.15f, 0.08f, 0.15f), band);

        head = Node("Head", spine, new Vector3(0, 0.64f, 0));
        MeshUtil.Part(head, new Vector3(0, 0.13f, 0), new Vector3(0.24f, 0.26f, 0.26f), skin);
        MeshUtil.Part(head, new Vector3(0, 0.16f, 0.131f), new Vector3(0.2f, 0.05f, 0.012f), black);
        helmetGo = MeshUtil.Part(head, new Vector3(0, 0.255f, -0.01f), new Vector3(0.3f, 0.14f, 0.32f), helm).gameObject;
        MeshUtil.Part(helmetGo.transform, new Vector3(0, -0.07f, -0.1f), new Vector3(0.3f, 0.08f, 0.12f), helm);
        capGo = MeshUtil.Part(head, new Vector3(0, 0.27f, 0), new Vector3(0.26f, 0.07f, 0.28f), pants).gameObject;

        armR = Node("ArmR", spine, new Vector3(0.29f, 0.56f, 0));
        armR.localRotation = Quaternion.Euler(-78, -8, 0);
        MeshUtil.Part(armR, new Vector3(0, -0.26f, 0), new Vector3(0.13f, 0.52f, 0.13f), uni);
        MeshUtil.Part(armR, new Vector3(0, -0.55f, 0), new Vector3(0.11f, 0.09f, 0.11f), skin);
        armL = Node("ArmL", spine, new Vector3(-0.29f, 0.56f, 0));
        armL.localRotation = Quaternion.Euler(-72, 28, 0);
        MeshUtil.Part(armL, new Vector3(0, -0.28f, 0), new Vector3(0.13f, 0.56f, 0.13f), uni);
        MeshUtil.Part(armL, new Vector3(0, -0.59f, 0), new Vector3(0.11f, 0.09f, 0.11f), skin);

        gunHolder = Node("Gun", spine, new Vector3(0.14f, 0.42f, 0.36f));

        // хитбоксы
        AddHit(head, HitPart.Head, sphere: true, new Vector3(0, 0.14f, 0), new Vector3(0.17f, 0, 0));
        AddHit(spine, HitPart.Body, false, new Vector3(0, 0.33f, 0), new Vector3(0.52f, 0.68f, 0.36f));
        AddHit(legL, HitPart.Legs, false, new Vector3(0, -0.45f, 0), new Vector3(0.22f, 0.92f, 0.26f));
        AddHit(legR, HitPart.Legs, false, new Vector3(0, -0.45f, 0), new Vector3(0.22f, 0.92f, 0.26f));

        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<Collider>() == null) t.gameObject.layer = Layers.Character;
        RefreshGear();
    }

    Transform Node(string n, Transform parent, Vector3 pos)
    {
        var t = new GameObject(n).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    void AddHit(Transform t, HitPart part, bool sphere, Vector3 center, Vector3 size)
    {
        var go = new GameObject("hb_" + part);
        go.layer = Layers.Hitbox;
        go.transform.SetParent(t, false);
        Collider c;
        if (sphere) { var s = go.AddComponent<SphereCollider>(); s.center = center; s.radius = size.x; c = s; }
        else { var b = go.AddComponent<BoxCollider>(); b.center = center; b.size = size; c = b; }
        c.isTrigger = true;
        var hb = go.AddComponent<Hitbox>();
        hb.owner = ch;
        hb.part = part;
        hitboxes.Add(c);
    }

    public void RefreshGear()
    {
        vest.SetActive(ch.armor > 0 && !ch.heavy);
        heavyGo.SetActive(ch.heavy);
        helmetGo.SetActive(ch.helmet);
        capGo.SetActive(!ch.helmet);
    }

    public void SetWeapon(WeaponDef d)
    {
        if (d == curDef && gun) return;
        curDef = d;
        if (gun) Destroy(gun);
        gun = null; muzzle = null; flash = null;
        if (d == null) return;
        gun = GunModel.Build(d, Layers.Character, ch.isPlayer ? Profile.GunSkin : null);
        gun.transform.SetParent(gunHolder, false);
        muzzle = gun.transform.Find("Muzzle");
        flash = MakeFlash(muzzle, Layers.Character);
        ApplyFP();
    }

    public static GameObject MakeFlash(Transform parent, int layer)
    {
        var f = new GameObject("flash");
        f.transform.SetParent(parent, false);
        var mat = Mats.Additive(new Color(1f, 0.75f, 0.35f, 0.9f), Tex.Soft());
        for (int i = 0; i < 3; i++)
        {
            var q = new GameObject("q");
            q.transform.SetParent(f.transform, false);
            q.transform.localPosition = new Vector3(0, 0, 0.06f);
            q.transform.localRotation = i == 2 ? Quaternion.identity : Quaternion.Euler(0, 90, i * 90);
            q.transform.localScale = i == 2 ? new Vector3(0.2f, 0.2f, 1) : new Vector3(0.3f, 0.12f, 1);
            q.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Prim(PrimitiveType.Quad);
            var r = q.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        U.SetLayer(f, layer);
        f.SetActive(false);
        return f;
    }

    public void MuzzleFlash()
    {
        flashT = 0.05f;
        if (flash) flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360));
    }

    /// <summary>Скрыть модель для вида от первого лица (тень остаётся).</summary>
    public void SetFirstPersonHidden(bool h)
    {
        fpHidden = h;
        ApplyFP();
    }

    void ApplyFP()
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (flash && r.transform.IsChildOf(flash.transform)) { r.enabled = !fpHidden; continue; }
            r.shadowCastingMode = fpHidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }

    public void Animate(float dt)
    {
        if (dead) return;
        float speed = ch.hVel.magnitude;
        walkPhase += dt * speed * 1.9f;
        float amt = Mathf.Clamp01(speed / 4f);
        float swing = Mathf.Sin(walkPhase) * amt * 32f;
        bool cr = ch.crouch;
        var hp = hips.localPosition;
        hp.y = Mathf.Lerp(hp.y, cr ? 0.55f : 0.9f, 1 - Mathf.Exp(-dt * 14));
        hips.localPosition = hp;
        float bend = Mathf.InverseLerp(0.9f, 0.55f, hp.y);
        legL.localRotation = Quaternion.Euler(-55 * bend + swing * (1 - bend * 0.6f), 0, 0);
        legR.localRotation = Quaternion.Euler(-55 * bend - swing * (1 - bend * 0.6f), 0, 0);
        spine.localRotation = Quaternion.Euler(-ch.pitch * 0.55f + bend * 8f, 0, 0);
        head.localRotation = Quaternion.Euler(-ch.pitch * 0.35f, 0, 0);

        flashT -= dt;
        if (flash) flash.SetActive(flashT > 0);
    }

    public void Die()
    {
        dead = true;
        deathT = 0;
        foreach (var c in hitboxes) c.enabled = false;
        if (flash) flash.SetActive(false);
    }

    public void AnimateDead(float dt)
    {
        deathT += dt;
        float t = Mathf.Clamp01(deathT * 2.2f);
        t = 1 - (1 - t) * (1 - t);
        root.localRotation = Quaternion.Euler(-88 * t, 0, 0);
        root.localPosition = new Vector3(0, 0.14f * t, 0);
        hips.localPosition = new Vector3(0, Mathf.Lerp(hips.localPosition.y, 0.9f, t), 0);
        armR.localRotation = Quaternion.Slerp(armR.localRotation, Quaternion.Euler(-160, -20, 0), dt * 4);
        armL.localRotation = Quaternion.Slerp(armL.localRotation, Quaternion.Euler(-160, 30, 0), dt * 4);
    }

    public void ResetAlive()
    {
        dead = false;
        root.localRotation = Quaternion.identity;
        root.localPosition = Vector3.zero;
        armR.localRotation = Quaternion.Euler(-78, -8, 0);
        armL.localRotation = Quaternion.Euler(-72, 28, 0);
        foreach (var c in hitboxes) c.enabled = true;
    }
}
