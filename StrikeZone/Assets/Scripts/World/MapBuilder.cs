using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public static class MapBuilder
{
    public static GameObject root;
    public static MapDef cur;
    public static Texture2D radar;
    public const float Cell = 2f, Depth = 4f, Slab = 0.4f;

    static Dictionary<string, (Material m, float tile)> M;
    static NavMeshDataInstance navInst;
    static readonly List<Light> lamps = new List<Light>();

    public static void Build(MapDef m)
    {
        Clear();
        cur = m;
        root = new GameObject("Map");
        SetupTheme(m.theme);
        PostFX.P = PostParams.For(m.theme);

        int nx = Mathf.RoundToInt(m.W / Cell), nz = Mathf.RoundToInt(m.D / Cell);
        float ox = -m.W / 2, oz = -m.D / 2;
        var tun = new bool[nx, nz];
        var hole = new bool[nx, nz];
        var rampOf = new RectDef[nx, nz];
        foreach (var r in m.tunnels) Mark(tun, r, ox, oz, nx, nz, null, null);
        foreach (var r in m.ramps) Mark(hole, r, ox, oz, nx, nz, rampOf, r);

        // ---- верхний пол (полосами, с дырами под рампы) ----
        for (int j = 0; j < nz; j++)
        {
            int i = 0;
            while (i < nx)
            {
                if (hole[i, j]) { i++; continue; }
                int s = i;
                while (i < nx && !hole[i, j]) i++;
                float x0 = ox + s * Cell, x1 = ox + i * Cell;
                AddBox(new Vector3((x0 + x1) / 2, -Slab / 2, oz + (j + 0.5f) * Cell), new Vector3(x1 - x0, Slab, Cell), "ground");
            }
        }
        // земля за стенами (для красоты)
        float big = 120;
        AddBox(new Vector3(0, -0.25f, m.D / 2 + big / 2), new Vector3(m.W + big * 2, 0.5f, big), "ground", false);
        AddBox(new Vector3(0, -0.25f, -m.D / 2 - big / 2), new Vector3(m.W + big * 2, 0.5f, big), "ground", false);
        AddBox(new Vector3(m.W / 2 + big / 2, -0.25f, 0), new Vector3(big, 0.5f, m.D), "ground", false);
        AddBox(new Vector3(-m.W / 2 - big / 2, -0.25f, 0), new Vector3(big, 0.5f, m.D), "ground", false);

        // ---- периметр ----
        float h = m.wallH;
        AddBox(new Vector3(0, h / 2, m.D / 2 + 0.5f), new Vector3(m.W + 2, h, 1), "perim");
        AddBox(new Vector3(0, h / 2, -m.D / 2 - 0.5f), new Vector3(m.W + 2, h, 1), "perim");
        AddBox(new Vector3(m.W / 2 + 0.5f, h / 2, 0), new Vector3(1, h, m.D), "perim");
        AddBox(new Vector3(-m.W / 2 - 0.5f, h / 2, 0), new Vector3(1, h, m.D), "perim");
        // невидимый потолок, чтобы не выпрыгнуть
        var cap = new GameObject("cap");
        cap.transform.SetParent(root.transform);
        cap.transform.position = new Vector3(0, 30, 0);
        cap.AddComponent<BoxCollider>().size = new Vector3(m.W, 1, m.D);

        // ---- подземка ----
        for (int j = 0; j < nz; j++)
        {
            int i = 0;
            while (i < nx)
            {
                if (!tun[i, j]) { i++; continue; }
                int s = i;
                while (i < nx && tun[i, j]) i++;
                float x0 = ox + s * Cell, x1 = ox + i * Cell;
                AddBox(new Vector3((x0 + x1) / 2, -Depth - Slab / 2, oz + (j + 0.5f) * Cell), new Vector3(x1 - x0, Slab, Cell), "ufloor");
            }
        }
        int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (!tun[i, j]) continue;
                float cx = ox + (i + 0.5f) * Cell, cz = oz + (j + 0.5f) * Cell;
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + dx[k], nj = j + dz[k];
                    bool open = ni >= 0 && nj >= 0 && ni < nx && nj < nz && tun[ni, nj];
                    if (open) continue;
                    Vector3 c = new Vector3(cx + dx[k] * (Cell / 2 + 0.2f), -Depth / 2, cz + dz[k] * (Cell / 2 + 0.2f));
                    Vector3 s = dx[k] != 0 ? new Vector3(0.4f, Depth, Cell + 0.4f) : new Vector3(Cell + 0.4f, Depth, 0.4f);
                    AddBox(c, s, "under");
                }
                // лампы
                if (i % 3 == 1 && j % 3 == 1 && !hole[i, j]) AddLamp(new Vector3(cx, -Slab - 0.12f, cz));
            }

        // ---- перила вокруг спусков ----
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (!hole[i, j]) continue;
                var r = rampOf[i, j];
                float cx = ox + (i + 0.5f) * Cell, cz = oz + (j + 0.5f) * Cell;
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + dx[k], nj = j + dz[k];
                    bool inHole = ni >= 0 && nj >= 0 && ni < nx && nj < nz && hole[ni, nj];
                    if (inHole) continue;
                    // вход на рампу (верхний край) — без перил
                    Vector2 desc = DirVec(r.dir);
                    if (dx[k] == -(int)desc.x && dz[k] == -(int)desc.y) continue;
                    Vector3 c = new Vector3(cx + dx[k] * Cell / 2, 0.5f, cz + dz[k] * Cell / 2);
                    Vector3 s = dx[k] != 0 ? new Vector3(0.15f, 1f, Cell + 0.15f) : new Vector3(Cell + 0.15f, 1f, 0.15f);
                    AddBox(c, s, "rail");
                }
            }

        // ---- рампы ----
        foreach (var r in m.ramps) AddRamp(r);

        // ---- объекты ----
        foreach (var b in m.boxes) AddBox(b.pos, b.size, b.mat, true, b.rotY);

        Scatter(m);
        BuildNav(m);
        radar = MakeRadar(m, tun, hole);
    }

    /// <summary>Мелкий декор без коллайдеров: камни, трава, сугробы, мусор.</summary>
    static void Scatter(MapDef m)
    {
        var rnd = new System.Random(m.name.GetHashCode());
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        int th = m.theme;
        Material rock = Mats.Std(th == 2 ? new Color(0.55f, 0.57f, 0.6f) : th == 0 ? new Color(0.72f, 0.6f, 0.45f) : new Color(0.42f, 0.42f, 0.44f));
        Material soft = Mats.Std(th == 2 ? new Color(0.97f, 0.98f, 1f) : th == 0 ? new Color(0.75f, 0.68f, 0.38f) : th == 3 ? new Color(0.85f, 0.82f, 0.75f) : new Color(0.3f, 0.28f, 0.25f), null, th == 2 ? 0.4f : 0.05f);
        Material cone = Mats.Std(new Color(1f, 0.45f, 0.1f));
        int placed = 0;
        for (int k = 0; k < 900 && placed < (th == 3 ? 90 : 200); k++)
        {
            float x = R(-m.W / 2 + 1, m.W / 2 - 1), z = R(-m.D / 2 + 1, m.D / 2 - 1);
            if (!Physics.Raycast(new Vector3(x, 12, z), Vector3.down, out var h, 20, Layers.WorldMask)) continue;
            if (Mathf.Abs(h.point.y) > 0.05f || h.normal.y < 0.95f) continue;
            if (Physics.CheckBox(h.point + Vector3.up * 0.6f, new Vector3(0.6f, 0.5f, 0.6f), Quaternion.identity, Layers.WorldMask)) continue;
            placed++;
            var p = h.point;
            float r = (float)rnd.NextDouble();
            var t = new GameObject("decor").transform;
            t.SetParent(root.transform, false);
            t.position = p;
            t.rotation = Quaternion.Euler(0, R(0, 360), 0);
            if (r < 0.45f)
            {
                for (int i = 0; i < 3; i++)
                {
                    float s = R(0.1f, 0.35f);
                    MeshUtil.Part(t, new Vector3(R(-0.4f, 0.4f), s * 0.35f, R(-0.4f, 0.4f)), new Vector3(s, s * 0.7f, s * R(0.7f, 1.2f)), rock, new Vector3(R(-15, 15), R(0, 90), R(-15, 15)));
                }
            }
            else if (th == 2)
            {
                MeshUtil.PrimPart(t, PrimitiveType.Sphere, Vector3.zero, new Vector3(R(1.2f, 2.4f), R(0.3f, 0.6f), R(1f, 2f)), soft);
            }
            else if (th == 0 || th == 1)
            {
                for (int i = 0; i < 6; i++)
                {
                    float hgt = th == 0 ? R(0.25f, 0.5f) : R(0.04f, 0.1f);
                    MeshUtil.Part(t, new Vector3(R(-0.3f, 0.3f), hgt / 2, R(-0.3f, 0.3f)), th == 0 ? new Vector3(0.025f, hgt, 0.025f) : new Vector3(R(0.1f, 0.4f), hgt, R(0.1f, 0.3f)), soft, new Vector3(R(-25, 25), R(0, 90), R(-25, 25)), false);
                }
            }
            else if (r < 0.7f)
            {
                MeshUtil.Part(t, new Vector3(0, 0.02f, 0), new Vector3(0.35f, 0.04f, 0.35f), cone);
                MeshUtil.Part(t, new Vector3(0, 0.22f, 0), new Vector3(0.18f, 0.36f, 0.18f), cone);
                MeshUtil.Part(t, new Vector3(0, 0.25f, 0), new Vector3(0.19f, 0.06f, 0.19f), Mats.Std(Color.white));
            }
            else
            {
                for (int i = 0; i < 4; i++)
                    MeshUtil.Part(t, new Vector3(R(-0.6f, 0.6f), 0.01f, R(-0.6f, 0.6f)), new Vector3(0.2f, 0.005f, 0.28f), soft, new Vector3(0, R(0, 90), 0), false);
            }
        }
    }

    static Vector2 DirVec(char d) => d == 'N' ? new Vector2(0, 1) : d == 'S' ? new Vector2(0, -1) : d == 'E' ? new Vector2(1, 0) : new Vector2(-1, 0);

    static void Mark(bool[,] g, RectDef r, float ox, float oz, int nx, int nz, RectDef[,] owner, RectDef ow)
    {
        int i0 = Mathf.RoundToInt((r.x0 - ox) / Cell), i1 = Mathf.RoundToInt((r.x1 - ox) / Cell);
        int j0 = Mathf.RoundToInt((r.z0 - oz) / Cell), j1 = Mathf.RoundToInt((r.z1 - oz) / Cell);
        for (int i = Mathf.Max(0, i0); i < Mathf.Min(nx, i1); i++)
            for (int j = Mathf.Max(0, j0); j < Mathf.Min(nz, j1); j++)
            {
                g[i, j] = true;
                if (owner != null) owner[i, j] = ow;
            }
    }

    static void AddRamp(RectDef r)
    {
        bool alongZ = r.dir == 'N' || r.dir == 'S';
        float L = alongZ ? r.z1 - r.z0 : r.x1 - r.x0;
        float w = alongZ ? r.x1 - r.x0 : r.z1 - r.z0;
        float len = Mathf.Sqrt(L * L + Depth * Depth);
        float ang = Mathf.Atan2(Depth, L) * Mathf.Rad2Deg;
        Quaternion rot;
        Vector3 size;
        switch (r.dir)
        {
            case 'N': rot = Quaternion.Euler(ang, 0, 0); size = new Vector3(w, 0.3f, len); break;
            case 'S': rot = Quaternion.Euler(-ang, 0, 0); size = new Vector3(w, 0.3f, len); break;
            case 'E': rot = Quaternion.Euler(0, 0, -ang); size = new Vector3(len, 0.3f, w); break;
            default: rot = Quaternion.Euler(0, 0, ang); size = new Vector3(len, 0.3f, w); break;
        }
        Vector3 mid = new Vector3((r.x0 + r.x1) / 2, -Depth / 2, (r.z0 + r.z1) / 2);
        Vector3 c = mid - rot * Vector3.up * 0.15f;
        var go = AddBox(c, size, "ramp");
        go.transform.rotation = rot;
        // ступеньки-полосы (визуал)
        int n = Mathf.FloorToInt(L / 1.0f);
        for (int k = 1; k < n; k++)
        {
            float t = k / (float)n;
            Vector3 p = Vector3.Lerp(TopEdge(r), BottomEdge(r), t);
            var s = MeshUtil.Part(root.transform, p + Vector3.up * 0.005f, alongZ ? new Vector3(w * 0.96f, 0.02f, 0.08f) : new Vector3(0.08f, 0.02f, w * 0.96f), M["rail"].m);
            s.rotation = rot;
            s.position = p + rot * Vector3.up * 0.01f;
        }
    }

    static Vector3 TopEdge(RectDef r)
    {
        float cx = (r.x0 + r.x1) / 2, cz = (r.z0 + r.z1) / 2;
        switch (r.dir)
        {
            case 'N': return new Vector3(cx, 0, r.z0);
            case 'S': return new Vector3(cx, 0, r.z1);
            case 'E': return new Vector3(r.x0, 0, cz);
            default: return new Vector3(r.x1, 0, cz);
        }
    }

    static Vector3 BottomEdge(RectDef r)
    {
        float cx = (r.x0 + r.x1) / 2, cz = (r.z0 + r.z1) / 2;
        switch (r.dir)
        {
            case 'N': return new Vector3(cx, -Depth, r.z1);
            case 'S': return new Vector3(cx, -Depth, r.z0);
            case 'E': return new Vector3(r.x1, -Depth, cz);
            default: return new Vector3(r.x0, -Depth, cz);
        }
    }

    public static GameObject AddBox(Vector3 c, Vector3 s, string mat, bool collider = true, float rotY = 0)
    {
        if (!M.TryGetValue(mat, out var mm)) mm = M["wall"];
        var go = new GameObject(mat);
        go.transform.SetParent(root.transform, false);
        go.transform.position = c;
        go.transform.rotation = Quaternion.Euler(0, rotY, 0);
        go.AddComponent<MeshFilter>().sharedMesh = MeshUtil.Box(s, mm.tile);
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mm.m;
        go.isStatic = true;
        if (collider) go.AddComponent<BoxCollider>().size = s;
        if (mat == "car") DecorateCar(go.transform, s);
        return go;
    }

    static void AddLamp(Vector3 p)
    {
        if (lamps.Count > 40) return;
        MeshUtil.Part(root.transform, p, new Vector3(0.6f, 0.1f, 0.25f), Mats.Unlit(new Color(3.2f, 2.8f, 2.0f)), default, false);
        var go = new GameObject("lamp");
        go.transform.SetParent(root.transform);
        go.transform.position = p + Vector3.down * 0.4f;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 9f;
        l.intensity = 1.6f;
        l.color = new Color(1f, 0.85f, 0.6f);
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        lamps.Add(l);
    }

    public static void Clear()
    {
        if (root) Object.Destroy(root);
        root = null;
        lamps.Clear();
        if (navInst.valid) NavMesh.RemoveNavMeshData(navInst);
    }

    // ================== ТЕМЫ ==================
    static void SetupTheme(int theme)
    {
        M = new Dictionary<string, (Material, float)>();
        Texture conc = Tex.Concrete(), gr = Tex.Ground(), asph = Tex.Asphalt(), tiles = Tex.Tiles(), brick = Tex.Brick(), plank = Tex.Planks(), metal = Tex.Metal();
        Color sun, fog, aSky, aEq, aGr, skyTint, skyGround; float fogD, sunInt; Vector3 sunRot;
        Color[] cont = { new Color(0.65f, 0.2f, 0.15f), new Color(0.2f, 0.35f, 0.6f), new Color(0.25f, 0.45f, 0.25f), new Color(0.8f, 0.5f, 0.15f) };

        switch (theme)
        {
            default: // пустыня
                sun = new Color(1f, 0.93f, 0.8f); sunInt = 1.25f; sunRot = new Vector3(48, -35, 0);
                fog = new Color(0.86f, 0.78f, 0.66f); fogD = 0.0028f;
                aSky = new Color(0.72f, 0.72f, 0.75f); aEq = new Color(0.62f, 0.56f, 0.48f); aGr = new Color(0.42f, 0.36f, 0.3f);
                skyTint = new Color(0.55f, 0.55f, 0.6f); skyGround = new Color(0.6f, 0.52f, 0.42f);
                M["ground"] = (Mats.Std(new Color(0.86f, 0.75f, 0.56f), gr), 6f);
                M["wall"] = (Mats.Std(new Color(0.85f, 0.76f, 0.6f), conc), 4f);
                M["perim"] = (Mats.Std(new Color(0.78f, 0.68f, 0.52f), brick), 3f);
                M["low"] = (Mats.Std(new Color(0.72f, 0.67f, 0.6f), conc), 2f);
                M["bld"] = (Mats.Std(new Color(0.85f, 0.72f, 0.55f), brick), 3f);
                M["bld2"] = (Mats.Std(new Color(0.8f, 0.7f, 0.6f), conc), 3f);
                break;
            case 1: // промзона
                sun = new Color(1f, 0.96f, 0.9f); sunInt = 1.05f; sunRot = new Vector3(40, 120, 0);
                fog = new Color(0.62f, 0.65f, 0.68f); fogD = 0.004f;
                aSky = new Color(0.6f, 0.64f, 0.7f); aEq = new Color(0.5f, 0.5f, 0.5f); aGr = new Color(0.3f, 0.3f, 0.3f);
                skyTint = new Color(0.45f, 0.48f, 0.52f); skyGround = new Color(0.4f, 0.4f, 0.4f);
                M["ground"] = (Mats.Std(new Color(0.48f, 0.48f, 0.5f), asph), 5f);
                M["wall"] = (Mats.Std(new Color(0.62f, 0.62f, 0.6f), conc), 4f);
                M["perim"] = (Mats.Std(new Color(0.55f, 0.3f, 0.24f), brick), 3f);
                M["low"] = (Mats.Std(new Color(0.75f, 0.65f, 0.2f), metal), 2f);
                M["bld"] = (Mats.Std(new Color(0.62f, 0.32f, 0.24f), brick), 3f);
                M["bld2"] = (Mats.Std(new Color(0.55f, 0.58f, 0.6f), metal), 3f);
                break;
            case 2: // снег
                sun = new Color(0.92f, 0.95f, 1f); sunInt = 1.0f; sunRot = new Vector3(30, 60, 0);
                fog = new Color(0.84f, 0.88f, 0.94f); fogD = 0.0065f;
                aSky = new Color(0.75f, 0.8f, 0.9f); aEq = new Color(0.65f, 0.68f, 0.75f); aGr = new Color(0.55f, 0.58f, 0.62f);
                skyTint = new Color(0.6f, 0.65f, 0.75f); skyGround = new Color(0.8f, 0.82f, 0.86f);
                M["ground"] = (Mats.Std(new Color(0.93f, 0.95f, 0.99f), gr, 0.25f), 6f);
                M["wall"] = (Mats.Std(new Color(0.62f, 0.64f, 0.66f), conc), 4f);
                M["perim"] = (Mats.Std(new Color(0.55f, 0.57f, 0.6f), conc), 4f);
                M["low"] = (Mats.Std(new Color(0.6f, 0.6f, 0.62f), conc), 2f);
                M["bld"] = (Mats.Std(new Color(0.55f, 0.58f, 0.55f), conc), 3f);
                M["bld2"] = M["bld"];
                M["bag"] = (Mats.Std(new Color(0.55f, 0.5f, 0.38f), gr), 1f);
                M["leaf"] = (Mats.Std(new Color(0.2f, 0.36f, 0.28f), gr), 1.5f);
                break;
            case 3: // город / метро
                sun = new Color(1f, 0.78f, 0.6f); sunInt = 1.1f; sunRot = new Vector3(22, -60, 0);
                fog = new Color(0.72f, 0.6f, 0.55f); fogD = 0.0035f;
                aSky = new Color(0.62f, 0.6f, 0.68f); aEq = new Color(0.55f, 0.48f, 0.45f); aGr = new Color(0.3f, 0.28f, 0.28f);
                skyTint = new Color(0.65f, 0.45f, 0.4f); skyGround = new Color(0.35f, 0.3f, 0.3f);
                M["ground"] = (Mats.Std(new Color(0.4f, 0.4f, 0.43f), asph), 5f);
                M["wall"] = (Mats.Std(new Color(0.7f, 0.7f, 0.68f), conc), 4f);
                M["perim"] = (Mats.Std(new Color(0.5f, 0.35f, 0.3f), brick), 3f);
                M["low"] = (Mats.Std(new Color(0.8f, 0.8f, 0.78f), conc), 2f);
                M["bld"] = (Mats.Std(new Color(0.58f, 0.42f, 0.36f), brick), 3f);
                M["bld2"] = (Mats.Std(new Color(0.78f, 0.74f, 0.66f), conc), 3f);
                M["under"] = (Mats.Std(new Color(0.9f, 0.88f, 0.82f), tiles), 2f);
                M["ufloor"] = (Mats.Std(new Color(0.55f, 0.55f, 0.58f), tiles, 0.3f), 2f);
                break;
        }
        // общие
        if (!M.ContainsKey("bag")) M["bag"] = (Mats.Std(new Color(0.62f, 0.56f, 0.42f), gr), 1f);
        if (!M.ContainsKey("leaf")) M["leaf"] = (Mats.Std(new Color(0.3f, 0.45f, 0.22f), gr), 1.5f);
        if (!M.ContainsKey("under")) M["under"] = (Mats.Std(new Color(0.5f, 0.5f, 0.5f), conc), 3f);
        if (!M.ContainsKey("ufloor")) M["ufloor"] = (Mats.Std(new Color(0.42f, 0.41f, 0.4f), tiles), 2f);
        M["crate"] = (Mats.Std(theme == 2 ? new Color(0.62f, 0.52f, 0.4f) : new Color(0.74f, 0.55f, 0.32f), plank), 0f);
        M["roof"] = (Mats.Std(new Color(0.35f, 0.33f, 0.32f), metal), 3f);
        M["rail"] = (Mats.Std(new Color(0.85f, 0.7f, 0.15f), null, 0.4f), 0f);
        M["ramp"] = (Mats.Std(new Color(0.5f, 0.5f, 0.52f), conc), 2f);
        M["metal"] = (Mats.Std(new Color(0.5f, 0.55f, 0.55f), metal, 0.3f), 2f);
        M["trunk"] = (Mats.Std(new Color(0.35f, 0.25f, 0.18f), plank), 1f);
        M["pillar"] = (Mats.Std(new Color(0.75f, 0.72f, 0.65f), conc), 2f);
        M["train"] = (Mats.Std(new Color(0.75f, 0.2f, 0.18f), metal, 0.35f), 3f);
        M["car"] = (Mats.Std(new Color(0.25f, 0.35f, 0.55f), null, 0.5f), 0f);
        M["kiosk"] = (Mats.Std(new Color(0.2f, 0.5f, 0.45f), metal), 2f);
        for (int i = 0; i < 4; i++) M["cont" + i] = (Mats.Std(cont[i], metal, 0.2f), 2.6f);

        // свет
        var sunGo = new GameObject("Sun");
        sunGo.transform.SetParent(root.transform);
        sunGo.transform.eulerAngles = sunRot;
        var l = sunGo.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = sun;
        l.intensity = sunInt;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.85f;
        l.shadowBias = 0.04f;
        l.shadowNormalBias = 0.3f;
        RenderSettings.sun = l;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = aSky;
        RenderSettings.ambientEquatorColor = aEq;
        RenderSettings.ambientGroundColor = aGr;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = fog;
        RenderSettings.fogDensity = fogD;
        var sky = Mats.Sky();
        sky.SetColor("_SkyTint", skyTint);
        sky.SetColor("_GroundColor", skyGround);
        sky.SetFloat("_AtmosphereThickness", theme == 3 ? 1.6f : 1.0f);
        sky.SetFloat("_Exposure", 1.2f);
        RenderSettings.skybox = sky;
    }

    static void DecorateCar(Transform car, Vector3 s)
    {
        bool alongX = s.x > s.z;
        float len = alongX ? s.x : s.z, wid = alongX ? s.z : s.x;
        var glass = Mats.Std(new Color(0.15f, 0.2f, 0.25f), null, 0.9f);
        var tyre = Mats.Std(new Color(0.08f, 0.08f, 0.08f));
        Vector3 cabin = alongX ? new Vector3(len * 0.55f, 0.6f, wid * 0.92f) : new Vector3(wid * 0.92f, 0.6f, len * 0.55f);
        var cb = MeshUtil.Part(car, new Vector3(0, s.y / 2 + 0.3f, 0), cabin, glass);
        cb.gameObject.AddComponent<BoxCollider>().size = cabin;
        for (int a = -1; a <= 1; a += 2)
            for (int b = -1; b <= 1; b += 2)
            {
                Vector3 p = alongX ? new Vector3(a * len * 0.32f, -s.y / 2 + 0.05f, b * wid * 0.5f) : new Vector3(b * wid * 0.5f, -s.y / 2 + 0.05f, a * len * 0.32f);
                MeshUtil.Part(car, p, new Vector3(0.35f, 0.6f, 0.35f) * (alongX ? 1 : 1), tyre);
            }
    }

    // ================== NAVMESH ==================
    static void BuildNav(MapDef m)
    {
        var sources = new List<NavMeshBuildSource>();
        var markups = new List<NavMeshBuildMarkup>();
        var bounds = new Bounds(new Vector3(0, 2, 0), new Vector3(m.W + 2, 16, m.D + 2));
        NavMeshBuilder.CollectSources(bounds, Layers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
        var st = NavMesh.GetSettingsByID(0);
        st.agentRadius = 0.4f;
        st.agentHeight = 1.8f;
        st.agentClimb = 0.5f;
        st.agentSlope = 45f;
        var data = NavMeshBuilder.BuildNavMeshData(st, sources, bounds, Vector3.zero, Quaternion.identity);
        navInst = NavMesh.AddNavMeshData(data);
    }

    // ================== РАДАР ==================
    public static float RadarScale;
    static Texture2D MakeRadar(MapDef m, bool[,] tun, bool[,] hole)
    {
        int size = 256;
        float sc = size / Mathf.Max(m.W, m.D);
        RadarScale = sc;
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[size * size];
        Color bg = new Color(0, 0, 0, 0), floor = new Color(0.32f, 0.34f, 0.36f, 0.85f), tc = new Color(0.22f, 0.3f, 0.42f, 0.9f),
              hc = new Color(0.12f, 0.16f, 0.22f, 0.95f), low = new Color(0.55f, 0.56f, 0.58f, 0.9f), tall = new Color(0.75f, 0.76f, 0.78f, 0.95f);
        int nx = tun.GetLength(0), nz = tun.GetLength(1);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float wx = (x + 0.5f) / sc - Mathf.Max(m.W, m.D) / 2, wz = (y + 0.5f) / sc - Mathf.Max(m.W, m.D) / 2;
                if (Mathf.Abs(wx) > m.W / 2 || Mathf.Abs(wz) > m.D / 2) { px[y * size + x] = bg; continue; }
                int i = Mathf.Clamp((int)((wx + m.W / 2) / Cell), 0, nx - 1), j = Mathf.Clamp((int)((wz + m.D / 2) / Cell), 0, nz - 1);
                Color c = floor;
                if (tun[i, j]) c = Color.Lerp(floor, tc, ((x + y) / 3) % 2 == 0 ? 0.8f : 0.5f);
                if (hole[i, j]) c = hc;
                px[y * size + x] = c;
            }
        foreach (var b in m.boxes)
        {
            if (b.pos.y - b.size.y / 2 < -1f) continue;
            Color c = b.size.y > 1.5f ? tall : low;
            bool rot = Mathf.Abs(Mathf.DeltaAngle(b.rotY, 90)) < 10;
            float w = rot ? b.size.z : b.size.x, d = rot ? b.size.x : b.size.z;
            int x0 = (int)((b.pos.x - w / 2 + Mathf.Max(m.W, m.D) / 2) * sc), x1 = (int)((b.pos.x + w / 2 + Mathf.Max(m.W, m.D) / 2) * sc);
            int y0 = (int)((b.pos.z - d / 2 + Mathf.Max(m.W, m.D) / 2) * sc), y1 = (int)((b.pos.z + d / 2 + Mathf.Max(m.W, m.D) / 2) * sc);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(size - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(size - 1, x1); x++)
                    px[y * size + x] = c;
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }
}
