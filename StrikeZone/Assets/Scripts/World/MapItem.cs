using System.Collections.Generic;
using UnityEngine;

public enum ItemKind { Medkit, Armor }

/// <summary>Аптечка или броник на карте. Стационарные респавнятся, выпавшие с трупа — одноразовые.</summary>
public class MapItem : MonoBehaviour
{
    public static readonly List<MapItem> All = new List<MapItem>();
    public const float RespawnTime = 25f;

    public ItemKind kind;
    public float amount;
    public bool helmet, respawns;
    public bool Active { get; private set; } = true;
    float respawnT, t;
    Transform vis;
    float baseY;

    public static MapItem Spawn(ItemKind k, Vector3 p, float amount, bool helmet, bool respawns)
    {
        if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, 4f, Layers.WorldMask)) p = h.point;
        var go = new GameObject(k == ItemKind.Medkit ? "medkit" : "armor");
        if (MapBuilder.root) go.transform.SetParent(MapBuilder.root.transform, true);
        go.transform.position = p;
        var it = go.AddComponent<MapItem>();
        it.kind = k; it.amount = amount; it.helmet = helmet; it.respawns = respawns;
        it.Build();
        return it;
    }

    void Build()
    {
        All.Add(this);
        vis = new GameObject("vis").transform;
        vis.SetParent(transform, false);
        baseY = 0.45f;
        if (kind == ItemKind.Medkit)
        {
            var white = Mats.Std(new Color(0.92f, 0.92f, 0.9f), null, 0.4f);
            var red = Mats.Unlit(new Color(2.2f, 0.15f, 0.12f));
            MeshUtil.Part(vis, Vector3.zero, new Vector3(0.5f, 0.3f, 0.36f), white);
            MeshUtil.Part(vis, new Vector3(0, 0.151f, 0), new Vector3(0.28f, 0.01f, 0.08f), red);
            MeshUtil.Part(vis, new Vector3(0, 0.151f, 0), new Vector3(0.08f, 0.01f, 0.28f), red);
            MeshUtil.Part(vis, new Vector3(0, 0, 0.181f), new Vector3(0.2f, 0.06f, 0.01f), red);
            MeshUtil.Part(vis, new Vector3(0, 0, 0.181f), new Vector3(0.06f, 0.2f, 0.01f), red);
            MeshUtil.Part(vis, new Vector3(0, 0.18f, 0), new Vector3(0.2f, 0.04f, 0.04f), Mats.Std(new Color(0.2f, 0.2f, 0.2f)));
        }
        else
        {
            bool pristine = respawns;
            var plate = Mats.Std(pristine ? new Color(0.2f, 0.3f, 0.45f) : new Color(0.25f, 0.25f, 0.2f), null, 0.3f);
            var glow = Mats.Unlit(pristine ? new Color(0.3f, 1.2f, 2.6f) : new Color(1.6f, 1.2f, 0.3f));
            MeshUtil.Part(vis, Vector3.zero, new Vector3(0.52f, 0.6f, 0.2f), plate);
            MeshUtil.Part(vis, new Vector3(0, 0.05f, 0.105f), new Vector3(0.36f, 0.3f, 0.02f), plate);
            MeshUtil.Part(vis, new Vector3(-0.2f, 0.3f, 0), new Vector3(0.1f, 0.1f, 0.2f), plate);
            MeshUtil.Part(vis, new Vector3(0.2f, 0.3f, 0), new Vector3(0.1f, 0.1f, 0.2f), plate);
            MeshUtil.Part(vis, new Vector3(0, -0.12f, 0.117f), new Vector3(0.3f, 0.03f, 0.01f), glow);
            if (helmet) MeshUtil.Part(vis, new Vector3(0, 0.48f, 0), new Vector3(0.28f, 0.13f, 0.3f), plate);
        }
        // светящийся круг-подложка
        var ring = MeshUtil.PrimPart(transform, PrimitiveType.Quad, new Vector3(0, 0.02f, 0), Vector3.one * 1.3f,
            Mats.Additive(kind == ItemKind.Medkit ? new Color(1f, 0.2f, 0.15f, 0.55f) : new Color(0.2f, 0.6f, 1f, 0.55f), Tex.Soft()), new Vector3(90, 0, 0));
        ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        vis.localPosition = Vector3.up * baseY;
    }

    void OnDestroy() => All.Remove(this);

    public void Reset()
    {
        if (!respawns) { Destroy(gameObject); return; }
        SetActive(true);
    }

    void SetActive(bool a)
    {
        Active = a;
        foreach (Transform c in transform) c.gameObject.SetActive(a);
    }

    public bool Wants(Character c)
    {
        if (kind == ItemKind.Medkit) return c.hp < 100;
        return c.armor < Mathf.Min(amount, c.MaxArmor) - 1 || (helmet && !c.helmet);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;
        if (!Active)
        {
            respawnT -= dt;
            if (respawnT <= 0) SetActive(true);
            return;
        }
        vis.localPosition = Vector3.up * (baseY + Mathf.Sin(t * 2.5f) * 0.07f);
        vis.localRotation = Quaternion.Euler(0, t * 70f, 0);
        var gm = GameManager.I;
        if (gm == null || gm.phase == Phase.Menu) return;
        foreach (var c in gm.chars)
        {
            if (!c.alive) continue;
            if (U.HDist(c.Pos, transform.position) > 1.1f || Mathf.Abs(c.Pos.y - transform.position.y) > 1.6f) continue;
            if (!Wants(c) || !c.TakeItem(kind, amount, helmet)) continue;
            gm.OnItemTaken(c, this);
            if (respawns) { respawnT = RespawnTime; SetActive(false); }
            else Destroy(gameObject);
            break;
        }
    }
}
